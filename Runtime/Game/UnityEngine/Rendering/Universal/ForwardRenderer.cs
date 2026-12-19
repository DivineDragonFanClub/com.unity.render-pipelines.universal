using System;
using UnityEngine.Rendering.Universal.Internal;

namespace UnityEngine.Rendering.Universal
{
	public sealed class ForwardRenderer : ScriptableRenderer
	{
		private static class Profiling
		{
			private const string k_Name = "ForwardRenderer";
			public static readonly ProfilingSampler createCameraRenderTarget = new ProfilingSampler($"{k_Name}.{nameof(CreateCameraRenderTarget)}");
		}

		private struct RenderPassInputSummary
		{
			internal bool requiresDepthTexture;
			internal bool requiresDepthPrepass;
			internal bool requiresNormalsTexture;
			internal bool requiresColorTexture;
		}

		private const int k_DepthStencilBufferBits = 32;
		private ColorGradingLutPass m_ColorGradingLutPass;
		private DepthOnlyPass m_DepthPrepass;
		private DepthNormalOnlyPass m_DepthNormalPrepass;
		private MainLightShadowCasterPass m_MainLightShadowCasterPass;
		private AdditionalLightsShadowCasterPass m_AdditionalLightsShadowCasterPass;
		private GBufferPass m_GBufferPass;
		private CopyDepthPass m_GBufferCopyDepthPass;
		private TileDepthRangePass m_TileDepthRangePass;
		private TileDepthRangePass m_TileDepthRangeExtraPass;
		private DeferredPass m_DeferredPass;
		private DrawObjectsPass m_RenderOpaqueForwardOnlyPass;
		private DrawObjectsPass m_RenderOpaqueForwardPass;
		private DrawSkyboxPass m_DrawSkyboxPass;
		private CopyDepthPass m_CopyDepthPass;
#if UNITY_EDITOR
		private SceneViewDepthCopyPass m_SceneViewDepthCopyPass;
#endif
		private CopyColorPass m_CopyColorPass;
		private TransparentSettingsPass m_TransparentSettingsPass;
		private DrawObjectsPass m_RenderTransparentForwardPass;
		private InvokeOnRenderObjectCallbackPass m_OnRenderObjectCallbackPass;
		private PostProcessPass m_PostProcessPass;
		private PostProcessPass m_FinalPostProcessPass;
		private FinalBlitPass m_FinalBlitPass;
		private CapturePass m_CapturePass;
		private XROcclusionMeshPass m_XROcclusionMeshPass;
		private CopyDepthPass m_XRCopyDepthPass;
		private RenderTargetHandle m_ActiveCameraColorAttachment;
		private RenderTargetHandle m_ActiveCameraDepthAttachment;
		private RenderTargetHandle m_CameraColorAttachment;
		private RenderTargetHandle m_CameraDepthAttachment;
		private RenderTargetHandle m_DepthTexture;
		private RenderTargetHandle m_NormalsTexture;
		private RenderTargetHandle[] m_GBufferHandles;
		private RenderTargetHandle m_OpaqueColor;
		private RenderTargetHandle m_AfterPostProcessColor;
		private RenderTargetHandle m_ColorGradingLut;
		private RenderTargetHandle m_DepthInfoTexture;
		private RenderTargetHandle m_TileDepthInfoTexture;
		private ForwardLights m_ForwardLights;
		private DeferredLights m_DeferredLights;
		private RenderingMode m_RenderingMode;
		private StencilState m_DefaultStencilState;
		private Material m_BlitMaterial;
		private Material m_CopyDepthMaterial;
		private Material m_SamplingMaterial;
		private Material m_ScreenspaceShadowsMaterial;
		private Material m_TileDepthInfoMaterial;
		private Material m_TileDeferredMaterial;
		private Material m_StencilDeferredMaterial;
		internal RenderingMode renderingMode
		{
			get
			{
				return RenderingMode.Forward;
			}
		}

		internal RenderingMode actualRenderingMode
		{
			get
			{
				return GL.wireframe || m_DeferredLights == null || !m_DeferredLights.IsRuntimeSupportedThisFrame() ? RenderingMode.Forward : this.renderingMode;
			}
		}

		internal bool accurateGbufferNormals
		{
			get
			{
				return m_DeferredLights != null ? m_DeferredLights.AccurateGbufferNormals : false;
			}
		}

		public ForwardRenderer(ForwardRendererData data) : base(data)
		{
			UniversalRenderPipeline.m_XRSystem.InitializeXRSystemData(data.xrSystemData);
			m_BlitMaterial = CoreUtils.CreateEngineMaterial(data.shaders.blitPS);
			m_CopyDepthMaterial = CoreUtils.CreateEngineMaterial(data.shaders.copyDepthPS);
			m_SamplingMaterial = CoreUtils.CreateEngineMaterial(data.shaders.samplingPS);
			m_ScreenspaceShadowsMaterial = CoreUtils.CreateEngineMaterial(data.shaders.screenSpaceShadowPS);
			m_StencilDeferredMaterial = CoreUtils.CreateEngineMaterial(data.shaders.stencilDeferredPS);
			StencilStateData stencilData = data.defaultStencilState;
			m_DefaultStencilState = StencilState.defaultValue;
			m_DefaultStencilState.enabled = stencilData.overrideStencilState;
			m_DefaultStencilState.SetCompareFunction(stencilData.stencilCompareFunction);
			m_DefaultStencilState.SetPassOperation(stencilData.passOperation);
			m_DefaultStencilState.SetFailOperation(stencilData.failOperation);
			m_DefaultStencilState.SetZFailOperation(stencilData.zFailOperation);
			m_ForwardLights = new ForwardLights();
			m_RenderingMode = RenderingMode.Forward;
			m_MainLightShadowCasterPass = new MainLightShadowCasterPass(RenderPassEvent.BeforeRenderingShadows);
			m_AdditionalLightsShadowCasterPass = new AdditionalLightsShadowCasterPass(RenderPassEvent.BeforeRenderingShadows);
			m_XROcclusionMeshPass = new XROcclusionMeshPass(RenderPassEvent.BeforeRenderingOpaques);
			m_XRCopyDepthPass = new CopyDepthPass(RenderPassEvent.AfterRendering + 2, m_CopyDepthMaterial);
			m_DepthPrepass = new DepthOnlyPass(RenderPassEvent.BeforeRenderingPrepasses, RenderQueueRange.opaque, data.opaqueLayerMask);
			m_DepthNormalPrepass = new DepthNormalOnlyPass(RenderPassEvent.BeforeRenderingPrepasses, RenderQueueRange.opaque, data.opaqueLayerMask);
			m_ColorGradingLutPass = new ColorGradingLutPass(RenderPassEvent.BeforeRenderingPrepasses, data.postProcessData);
			m_RenderOpaqueForwardPass = new DrawObjectsPass(URPProfileId.DrawOpaqueObjects, true, RenderPassEvent.BeforeRenderingOpaques, RenderQueueRange.opaque, data.opaqueLayerMask, m_DefaultStencilState, stencilData.stencilReference);
			m_CopyDepthPass = new CopyDepthPass(RenderPassEvent.AfterRenderingSkybox, m_CopyDepthMaterial);
#if UNITY_EDITOR
			m_SceneViewDepthCopyPass = new SceneViewDepthCopyPass(RenderPassEvent.AfterRendering + 9, m_CopyDepthMaterial);
#endif
			m_DrawSkyboxPass = new DrawSkyboxPass(RenderPassEvent.BeforeRenderingSkybox);
			m_CopyColorPass = new CopyColorPass(RenderPassEvent.AfterRenderingSkybox, m_SamplingMaterial, m_BlitMaterial);
			m_TransparentSettingsPass = new TransparentSettingsPass(RenderPassEvent.BeforeRenderingTransparents, data.shadowTransparentReceive);
			m_RenderTransparentForwardPass = new DrawObjectsPass(URPProfileId.DrawTransparentObjects, false, RenderPassEvent.BeforeRenderingTransparents, RenderQueueRange.transparent, data.transparentLayerMask, m_DefaultStencilState, stencilData.stencilReference);
			m_OnRenderObjectCallbackPass = new InvokeOnRenderObjectCallbackPass(RenderPassEvent.BeforeRenderingPostProcessing);
			m_PostProcessPass = new PostProcessPass(RenderPassEvent.BeforeRenderingPostProcessing, data.postProcessData, m_BlitMaterial);
			m_FinalPostProcessPass = new PostProcessPass(RenderPassEvent.AfterRendering + 1, data.postProcessData, m_BlitMaterial);
			m_CapturePass = new CapturePass(RenderPassEvent.AfterRendering);
			m_FinalBlitPass = new FinalBlitPass(RenderPassEvent.AfterRendering + 1, m_BlitMaterial);
			m_CameraColorAttachment.Init("_CameraColorTexture");
			m_CameraDepthAttachment.Init("_CameraDepthAttachment");
			m_DepthTexture.Init("_CameraDepthTexture");
			m_NormalsTexture.Init("_CameraNormalsTexture");
			m_OpaqueColor.Init("_CameraOpaqueTexture");
			m_AfterPostProcessColor.Init("_AfterPostProcessTexture");
			m_ColorGradingLut.Init("_InternalGradingLut");
			m_DepthInfoTexture.Init("_DepthInfoTexture");
			m_TileDepthInfoTexture.Init("_TileDepthInfoTexture");
			supportedRenderingFeatures = new RenderingFeatures()
			{
				cameraStacking = true
			};
		}

		protected override void Dispose(bool disposing)
		{
			m_PostProcessPass.Cleanup();
			m_FinalPostProcessPass.Cleanup();
			m_ColorGradingLutPass.Cleanup();

			CoreUtils.Destroy(m_BlitMaterial);
			CoreUtils.Destroy(m_CopyDepthMaterial);
			CoreUtils.Destroy(m_SamplingMaterial);
			CoreUtils.Destroy(m_ScreenspaceShadowsMaterial);
			CoreUtils.Destroy(m_TileDepthInfoMaterial);
			CoreUtils.Destroy(m_TileDeferredMaterial);
			CoreUtils.Destroy(m_StencilDeferredMaterial);
		}

		public override void Setup(ScriptableRenderContext context, ref RenderingData renderingData)
		{
			Camera camera = renderingData.cameraData.camera;
			ref CameraData cameraData = ref renderingData.cameraData;
			RenderTextureDescriptor cameraTargetDescriptor = renderingData.cameraData.cameraTargetDescriptor;

			bool isOffscreenDepthTexture = cameraData.targetTexture != null && cameraData.targetTexture.format == RenderTextureFormat.Depth;
			if (isOffscreenDepthTexture)
			{
				ConfigureCameraTarget(BuiltinRenderTextureType.CameraTarget, BuiltinRenderTextureType.CameraTarget);
				AddRenderPasses(ref renderingData);
				EnqueuePass(m_RenderOpaqueForwardPass);

				EnqueuePass(m_DrawSkyboxPass);
				EnqueuePass(m_RenderTransparentForwardPass);
				return;
			}

			if (m_DeferredLights != null)
				m_DeferredLights.ResolveMixedLightingMode(ref renderingData);

			bool isPreviewCamera = cameraData.isPreviewCamera;
			var createColorTexture = rendererFeatures.Count != 0 && !isPreviewCamera;
			if (createColorTexture)
			{
				m_ActiveCameraColorAttachment = m_CameraColorAttachment;
				var activeColorRenderTargetId = m_ActiveCameraColorAttachment.Identifier();
				if (cameraData.xr.enabled) activeColorRenderTargetId = new RenderTargetIdentifier(activeColorRenderTargetId, 0, CubemapFace.Unknown, -1);
				ConfigureCameraColorTarget(activeColorRenderTargetId);
			}

			isCameraColorTargetValid = true;
			AddRenderPasses(ref renderingData);
			isCameraColorTargetValid = false;
			RenderPassInputSummary renderPassInputs = GetRenderPassInputs(ref renderingData);

			bool applyPostProcessing = cameraData.postProcessEnabled;

			bool anyPostProcessing = renderingData.postProcessingEnabled;

			bool generateColorGradingLUT = cameraData.postProcessEnabled;
			bool isSceneViewCamera = cameraData.isSceneViewCamera;
			bool requiresDepthTexture = cameraData.requiresDepthTexture || renderPassInputs.requiresDepthTexture || this.actualRenderingMode == RenderingMode.Deferred;

			bool mainLightShadows = m_MainLightShadowCasterPass.Setup(ref renderingData);
			bool additionalLightShadows = m_AdditionalLightsShadowCasterPass.Setup(ref renderingData);
			bool transparentsNeedSettingsPass = m_TransparentSettingsPass.Setup(ref renderingData);

			bool requiresDepthPrepass = requiresDepthTexture && !CanCopyDepth(ref renderingData.cameraData);
			requiresDepthPrepass |= isSceneViewCamera;
			requiresDepthPrepass |= isPreviewCamera;
			requiresDepthPrepass |= renderPassInputs.requiresDepthPrepass;
			requiresDepthPrepass |= renderPassInputs.requiresNormalsTexture;

			m_CopyDepthPass.renderPassEvent = (!requiresDepthTexture && (applyPostProcessing || isSceneViewCamera)) ? RenderPassEvent.AfterRenderingTransparents : RenderPassEvent.AfterRenderingOpaques;
			createColorTexture |= RequiresIntermediateColorTexture(ref cameraData);
			createColorTexture |= renderPassInputs.requiresColorTexture;
			createColorTexture &= !isPreviewCamera;

			bool createDepthTexture = cameraData.requiresDepthTexture && !requiresDepthPrepass;
			createDepthTexture |= (cameraData.renderType == CameraRenderType.Base && !cameraData.resolveFinalTarget);
			createDepthTexture |= this.actualRenderingMode == RenderingMode.Deferred;
			if (cameraData.xr.enabled)
			{
				createDepthTexture |= createColorTexture;
				createColorTexture = createDepthTexture;
			}

			if (cameraData.renderType == CameraRenderType.Base)
			{
				RenderTargetHandle cameraTargetHandle = RenderTargetHandle.GetCameraTarget(cameraData.xr);

				m_ActiveCameraColorAttachment = (createColorTexture) ? m_CameraColorAttachment : cameraTargetHandle;
				m_ActiveCameraDepthAttachment = (createDepthTexture) ? m_CameraDepthAttachment : cameraTargetHandle;

				bool intermediateRenderTexture = createColorTexture || createDepthTexture;

				if (intermediateRenderTexture)
					CreateCameraRenderTarget(context, ref cameraTargetDescriptor, createColorTexture, createDepthTexture);
			}
			else
			{
				m_ActiveCameraColorAttachment = m_CameraColorAttachment;
				m_ActiveCameraDepthAttachment = m_CameraDepthAttachment;
			}

			{
				var activeColorRenderTargetId = m_ActiveCameraColorAttachment.Identifier();
				var activeDepthRenderTargetId = m_ActiveCameraDepthAttachment.Identifier();

				if (cameraData.xr.enabled)
				{
					activeColorRenderTargetId = new RenderTargetIdentifier(activeColorRenderTargetId, 0, CubemapFace.Unknown, -1);
					activeDepthRenderTargetId = new RenderTargetIdentifier(activeDepthRenderTargetId, 0, CubemapFace.Unknown, -1);
				}

				ConfigureCameraTarget(activeColorRenderTargetId, activeDepthRenderTargetId);
			}

			bool hasPassesAfterPostProcessing = activeRenderPassQueue.Find(x => x.renderPassEvent == RenderPassEvent.AfterRendering) != null;

			if (mainLightShadows)
				EnqueuePass(m_MainLightShadowCasterPass);

			if (additionalLightShadows)
				EnqueuePass(m_AdditionalLightsShadowCasterPass);

			if (requiresDepthPrepass)
			{
				if (renderPassInputs.requiresNormalsTexture)
				{
					m_DepthNormalPrepass.Setup(cameraTargetDescriptor, m_DepthTexture, m_NormalsTexture);
					EnqueuePass(m_DepthNormalPrepass);
				}
				else
				{
					m_DepthPrepass.Setup(cameraTargetDescriptor, m_DepthTexture);
					EnqueuePass(m_DepthPrepass);
				}
			}

			if (generateColorGradingLUT)
			{
				m_ColorGradingLutPass.Setup(m_ColorGradingLut);
				EnqueuePass(m_ColorGradingLutPass);
			}

			if (cameraData.xr.hasValidOcclusionMesh)
				EnqueuePass(m_XROcclusionMeshPass);

			if (this.actualRenderingMode == RenderingMode.Deferred)
				EnqueueDeferred(ref renderingData, requiresDepthPrepass, mainLightShadows, additionalLightShadows);
			else
				EnqueuePass(m_RenderOpaqueForwardPass);

			Skybox cameraSkybox;
			cameraData.camera.TryGetComponent<Skybox>(out cameraSkybox);
			bool isOverlayCamera = cameraData.renderType == CameraRenderType.Overlay;
			if (camera.clearFlags == CameraClearFlags.Skybox && (RenderSettings.skybox != null || cameraSkybox?.material != null) && !isOverlayCamera)
				EnqueuePass(m_DrawSkyboxPass);

			bool requiresDepthCopyPass = !requiresDepthPrepass
										 && renderingData.cameraData.requiresDepthTexture
										 && createDepthTexture
										 && this.actualRenderingMode != RenderingMode.Deferred;
			if (requiresDepthCopyPass)
			{
				m_CopyDepthPass.Setup(m_ActiveCameraDepthAttachment, m_DepthTexture);
				EnqueuePass(m_CopyDepthPass);
			}

			if (cameraData.renderType == CameraRenderType.Base && !requiresDepthPrepass && !requiresDepthCopyPass)
			{
				Shader.SetGlobalTexture(m_DepthTexture.id, SystemInfo.usesReversedZBuffer ? Texture2D.blackTexture : Texture2D.whiteTexture);
			}

			if (renderingData.cameraData.requiresOpaqueTexture || renderPassInputs.requiresColorTexture)
			{
				Downsampling downsamplingMethod = UniversalRenderPipeline.asset.opaqueDownsampling;
				m_CopyColorPass.Setup(m_ActiveCameraColorAttachment.Identifier(), m_OpaqueColor, downsamplingMethod);
				EnqueuePass(m_CopyColorPass);
			}
			{
				if (transparentsNeedSettingsPass)
				{
					EnqueuePass(m_TransparentSettingsPass);
				}

				EnqueuePass(m_RenderTransparentForwardPass);
			}
			EnqueuePass(m_OnRenderObjectCallbackPass);

#if UNITY_EDITOR
			if (isSceneViewCamera)
			{
				m_SceneViewDepthCopyPass.Setup(m_DepthTexture);
				EnqueuePass(m_SceneViewDepthCopyPass);
			}
#endif

			bool lastCameraInTheStack = cameraData.resolveFinalTarget;
			bool hasCaptureActions = renderingData.cameraData.captureActions != null && lastCameraInTheStack;
			bool applyFinalPostProcessing = anyPostProcessing && lastCameraInTheStack &&
									 renderingData.cameraData.antialiasing == AntialiasingMode.FastApproximateAntialiasing;

			bool resolvePostProcessingToCameraTarget = !hasCaptureActions && !hasPassesAfterPostProcessing && !applyFinalPostProcessing;

			if (lastCameraInTheStack)
			{
				if (applyPostProcessing)
				{
					var destination = resolvePostProcessingToCameraTarget ? RenderTargetHandle.CameraTarget : m_AfterPostProcessColor;

					bool doSRGBConvertion = resolvePostProcessingToCameraTarget;
					m_PostProcessPass.Setup(cameraTargetDescriptor, m_ActiveCameraColorAttachment, destination, m_ActiveCameraDepthAttachment, m_ColorGradingLut, applyFinalPostProcessing, doSRGBConvertion);
					EnqueuePass(m_PostProcessPass);
				}

				var sourceForFinalPass = (applyPostProcessing) ? m_AfterPostProcessColor : m_ActiveCameraColorAttachment;

				if (applyFinalPostProcessing)
				{
					m_FinalPostProcessPass.SetupFinalPass(sourceForFinalPass);
					EnqueuePass(m_FinalPostProcessPass);
				}

				if (renderingData.cameraData.captureActions != null)
				{
					m_CapturePass.Setup(sourceForFinalPass);
					EnqueuePass(m_CapturePass);
				}

				bool cameraTargetResolved =
					applyFinalPostProcessing ||
					(applyPostProcessing && !hasPassesAfterPostProcessing) ||
					m_ActiveCameraColorAttachment == RenderTargetHandle.GetCameraTarget(cameraData.xr);

				if (!cameraTargetResolved)
				{
					m_FinalBlitPass.Setup(cameraTargetDescriptor, sourceForFinalPass);
					EnqueuePass(m_FinalBlitPass);
				}

				bool depthTargetResolved =
					m_ActiveCameraDepthAttachment == RenderTargetHandle.GetCameraTarget(cameraData.xr);

				if (!depthTargetResolved && cameraData.xr.copyDepth)
				{
					m_XRCopyDepthPass.Setup(m_ActiveCameraDepthAttachment, RenderTargetHandle.GetCameraTarget(cameraData.xr));
					EnqueuePass(m_XRCopyDepthPass);
				}
			}

			else if (applyPostProcessing)
			{
				m_PostProcessPass.Setup(cameraTargetDescriptor, m_ActiveCameraColorAttachment, m_AfterPostProcessColor, m_ActiveCameraDepthAttachment, m_ColorGradingLut, false, false);
				EnqueuePass(m_PostProcessPass);
			}
		}

		public override void SetupLights(ScriptableRenderContext context, ref RenderingData renderingData)
		{
			m_ForwardLights.Setup(context, ref renderingData);

			if (this.actualRenderingMode == RenderingMode.Deferred)
				m_DeferredLights.SetupLights(context, ref renderingData);
		}

		public override void SetupCullingParameters(ref ScriptableCullingParameters cullingParameters, ref CameraData cameraData)
		{
			bool isShadowCastingDisabled = !UniversalRenderPipeline.asset.supportsMainLightShadows && !UniversalRenderPipeline.asset.supportsAdditionalLightShadows;
			bool isShadowDistanceZero = Mathf.Approximately(cameraData.maxShadowDistance, 0.0f);
			if (isShadowCastingDisabled || isShadowDistanceZero)
			{
				cullingParameters.cullingOptions &= ~CullingOptions.ShadowCasters;
			}

			if (this.actualRenderingMode == RenderingMode.Deferred)
				cullingParameters.maximumVisibleLights = 0xFFFF;
			else
			{
				cullingParameters.maximumVisibleLights = UniversalRenderPipeline.maxVisibleAdditionalLights + 1;
			}
			cullingParameters.shadowDistance = cameraData.maxShadowDistance;
		}

		public override void FinishRendering(CommandBuffer cmd)
		{
			if (m_ActiveCameraColorAttachment != RenderTargetHandle.CameraTarget)
			{
				cmd.ReleaseTemporaryRT(m_ActiveCameraColorAttachment.id);
				m_ActiveCameraColorAttachment = RenderTargetHandle.CameraTarget;
			}

			if (m_ActiveCameraDepthAttachment != RenderTargetHandle.CameraTarget)
			{
				cmd.ReleaseTemporaryRT(m_ActiveCameraDepthAttachment.id);
				m_ActiveCameraDepthAttachment = RenderTargetHandle.CameraTarget;
			}
		}

		private void EnqueueDeferred(ref RenderingData renderingData, bool hasDepthPrepass, bool applyMainShadow, bool applyAdditionalShadow)
		{
			m_GBufferHandles[(int)DeferredLights.GBufferHandles.Lighting] = m_ActiveCameraColorAttachment;

			m_DeferredLights.Setup(
				ref renderingData,
				applyAdditionalShadow ? m_AdditionalLightsShadowCasterPass : null,
				hasDepthPrepass,
				renderingData.cameraData.renderType == CameraRenderType.Overlay,
				m_DepthTexture,
				m_DepthInfoTexture,
				m_TileDepthInfoTexture,
				m_ActiveCameraDepthAttachment, m_GBufferHandles
			);

			EnqueuePass(m_GBufferPass);

			EnqueuePass(m_RenderOpaqueForwardOnlyPass);

			if (!hasDepthPrepass)
			{
				m_GBufferCopyDepthPass.Setup(m_CameraDepthAttachment, m_DepthTexture);
				EnqueuePass(m_GBufferCopyDepthPass);
			}

			if (m_DeferredLights.HasTileLights())
			{
				EnqueuePass(m_TileDepthRangePass);

				if (m_DeferredLights.HasTileDepthRangeExtraPass())
					EnqueuePass(m_TileDepthRangeExtraPass);
			}

			EnqueuePass(m_DeferredPass);
		}

		private RenderPassInputSummary GetRenderPassInputs(ref RenderingData renderingData)
		{
			RenderPassInputSummary inputSummary = new RenderPassInputSummary();
			for (int i = 0; i < activeRenderPassQueue.Count; ++i)
			{
				ScriptableRenderPass pass = activeRenderPassQueue[i];
				bool needsDepth = (pass.input & ScriptableRenderPassInput.Depth) != ScriptableRenderPassInput.None;
				bool needsNormals = (pass.input & ScriptableRenderPassInput.Normal) != ScriptableRenderPassInput.None;
				bool needsColor = (pass.input & ScriptableRenderPassInput.Color) != ScriptableRenderPassInput.None;
				bool eventBeforeOpaque = pass.renderPassEvent <= RenderPassEvent.BeforeRenderingOpaques;
				inputSummary.requiresDepthTexture |= needsDepth;
				inputSummary.requiresDepthPrepass |= needsNormals || needsDepth && eventBeforeOpaque;
				inputSummary.requiresNormalsTexture |= needsNormals;
				inputSummary.requiresColorTexture |= needsColor;
			}

			return inputSummary;
		}

		private void CreateCameraRenderTarget(ScriptableRenderContext context, ref RenderTextureDescriptor descriptor, bool createColor, bool createDepth)
		{
			CommandBuffer cmd = CommandBufferPool.Get();
			using (new ProfilingScope(cmd, Profiling.createCameraRenderTarget))
			{
				if (createColor)
				{
					bool useDepthRenderBuffer = m_ActiveCameraDepthAttachment == RenderTargetHandle.CameraTarget;
					var colorDescriptor = descriptor;
					colorDescriptor.depthBufferBits = (useDepthRenderBuffer) ? k_DepthStencilBufferBits : 0;
					cmd.GetTemporaryRT(m_ActiveCameraColorAttachment.id, colorDescriptor, FilterMode.Bilinear);
				}

				if (createDepth)
				{
					var depthDescriptor = descriptor;
					depthDescriptor.bindMS = depthDescriptor.msaaSamples > 1 && !SystemInfo.supportsMultisampleAutoResolve && (SystemInfo.supportsMultisampledTextures != 0);
					depthDescriptor.colorFormat = RenderTextureFormat.Depth;
					depthDescriptor.depthBufferBits = k_DepthStencilBufferBits;
					cmd.GetTemporaryRT(m_ActiveCameraDepthAttachment.id, depthDescriptor, FilterMode.Point);
				}
			}

			context.ExecuteCommandBuffer(cmd);
			CommandBufferPool.Release(cmd);
		}

		private bool PlatformRequiresExplicitMsaaResolve()
		{
			return !SystemInfo.supportsMultisampleAutoResolve && !(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Metal && Application.isMobilePlatform);
		}

		private bool RequiresIntermediateColorTexture(ref CameraData cameraData)
		{
			if (cameraData.renderType == CameraRenderType.Base && !cameraData.resolveFinalTarget)
				return true;

			if (this.actualRenderingMode == RenderingMode.Deferred)
				return true;

			bool isSceneViewCamera = cameraData.isSceneViewCamera;
			var cameraTargetDescriptor = cameraData.cameraTargetDescriptor;
			int msaaSamples = cameraTargetDescriptor.msaaSamples;
			bool isScaledRender = !Mathf.Approximately(cameraData.renderScale, 1.0f);
			bool isCompatibleBackbufferTextureDimension = cameraTargetDescriptor.dimension == TextureDimension.Tex2D;
			bool requiresExplicitMsaaResolve = msaaSamples > 1 && PlatformRequiresExplicitMsaaResolve();
			bool isOffscreenRender = cameraData.targetTexture != null && !isSceneViewCamera;
			bool isCapturing = cameraData.captureActions != null;

			if (cameraData.xr.enabled)
				isCompatibleBackbufferTextureDimension = cameraData.xr.renderTargetDesc.dimension == cameraTargetDescriptor.dimension;

			bool requiresBlitForOffscreenCamera = cameraData.postProcessEnabled || cameraData.requiresOpaqueTexture || requiresExplicitMsaaResolve || !cameraData.isDefaultViewport;
			if (isOffscreenRender)
				return requiresBlitForOffscreenCamera;

			return requiresBlitForOffscreenCamera || isSceneViewCamera || isScaledRender || cameraData.isHdrEnabled ||
				   !isCompatibleBackbufferTextureDimension || isCapturing || cameraData.requireSrgbConversion;
		}

		private bool CanCopyDepth(ref CameraData cameraData)
		{
			bool msaaEnabledForCamera = cameraData.cameraTargetDescriptor.msaaSamples > 1;
			bool supportsTextureCopy = SystemInfo.copyTextureSupport != CopyTextureSupport.None;
			bool supportsDepthTarget = RenderingUtils.SupportsRenderTextureFormat(RenderTextureFormat.Depth);
			bool supportsDepthCopy = !msaaEnabledForCamera && (supportsDepthTarget || supportsTextureCopy);
			bool msaaDepthResolve = false;
			return supportsDepthCopy || msaaDepthResolve;
		}
	}
}
