using System;
using UnityEngine.Rendering.Universal.Custom.Internal;
using UnityEngine.Rendering.Universal.Internal;

namespace UnityEngine.Rendering.Universal.Custom
{
	public sealed class CustomForwardRenderer : ScriptableRenderer
	{
		private static class Profiling
		{
			private const string k_Name = "ForwardRenderer";
			public static readonly ProfilingSampler createCameraRenderTarget = new ProfilingSampler($"{k_Name}.{nameof(CreateCameraRenderTarget)}");
		}

		private const int k_DepthStencilBufferBits = 32;
		private const string k_SubLightTag = "CharaLight";
		private const string k_SetupCustomRPConstants = "Setup CustomRP Constants";
		private static readonly int s_CustomExposurePropID = Shader.PropertyToID("_CustomExposure");
		private static readonly int s_CustomLodFadeBiasPropID = Shader.PropertyToID("_CustomLodFadeBias");
		private ColorGradingLutPass m_ColorGradingLutPass;
		private DepthOnlyPass m_DepthPrepass;
		private MainLightShadowCasterPass m_MainLightShadowCasterPass;
		private CustomShadowCasterPass m_CustomShadowCasterPass;
		private CustomShadowNoCasterPass m_CustomShadowNoCasterPass;
		private CustomDecalsPass m_CustomDecalsPass;
		private CustomZPrePass m_CustomZPrePass;
		private CustomBaseOpaquePass m_CustomBaseOpaquePass;
		private CustomCharaOpaquePass m_CustomCharaOpaquePass;
		private DrawSkyboxPass m_DrawSkyboxPass;
		private CopyDepthPass m_CopyDepthPass;
		private CopyColorPass m_CopyColorPass;
		private CustomLightOcclusionPass m_CustomLightOcclusionPass;
		private TransparentSettingsPass m_TransparentSettingsPass;
		private CustomBaseTransparentPass m_RenderFormerTransparentForwardPass;
		private CustomBaseTransparentPass m_RenderLatterTransparentForwardPass;
		private CustomTransparentsLayerPass m_TransparentsLayerPass0;
		private CustomTransparentsLayerPass m_TransparentsLayerPass1;
		private CustomMixedResolutionPass m_CustomMixedResolutionPass;
		private CustomEffectPass m_CustomFullEffectPass;
		private PostProcessPass m_PostProcessPass;
		private PostProcessPass m_FinalPostProcessPass;
		private FinalBlitPass m_FinalBlitPass;
		private CapturePass m_CapturePass;
#if UNITY_EDITOR
        SceneViewDepthCopyPass m_SceneViewDepthCopyPass;
#endif
		private ZPrepassFeatureSet m_ZPrepassFeature = ZPrepassFeatureSet.Enabled_BatchOptsort;
		public ZPrepassSortingCriteria zprepassSortingCriteria = ZPrepassSortingCriteria.CommonOpaque;
		public DecalOcclusionParams decalOcclusionParams { get; private set; }
		public CustomRPParams customRPParams { get; private set; }

		private ForwardRendererData.MixedResolutionFlag m_MixedResolutionFlag;
		private RenderTargetHandle m_ActiveCameraColorAttachment;
		private RenderTargetHandle m_ActiveCameraDepthAttachment;
		private RenderTargetHandle m_CameraColorAttachment;
		private RenderTargetHandle m_CameraDepthAttachment;
		private RenderTargetHandle m_DepthTexture;
		private RenderTargetHandle m_OpaqueColor;
		private RenderTargetHandle m_AfterPostProcessColor;
		private RenderTargetHandle m_ColorGradingLut;
		private ForwardLights m_ForwardLights;
		private Material m_BlitMaterial;
		private Material m_CopyDepthMaterial;
		private Material m_SamplingMaterial;
		private Material m_ScreenspaceShadowsMaterial;
		private Material m_ZPrepassMaterial;
		private Material m_DownsampleDepthMaterial;
		private Material m_HalfResoCompositeMaterial;
		private Material m_LightOcclusionMaterial;
		public bool isZPrepassEnabled
		{
			get
			{
				return m_ZPrepassFeature != 0;
			}
		}

		public ZPrepassFeatureSet zprepassFeature
		{
			get
			{
				return m_ZPrepassFeature;
			}

			set
			{
				m_ZPrepassFeature = value;
			}
		}

		public CustomForwardRenderer(ForwardRendererData data) : base(data)
		{
			m_BlitMaterial = CoreUtils.CreateEngineMaterial(data.shaders.blitPS);
			m_CopyDepthMaterial = CoreUtils.CreateEngineMaterial(data.shaders.copyDepthPS);
			m_SamplingMaterial = CoreUtils.CreateEngineMaterial(data.shaders.samplingPS);
			m_ScreenspaceShadowsMaterial = CoreUtils.CreateEngineMaterial(data.shaders.screenSpaceShadowPS);
			m_ZPrepassMaterial = CoreUtils.CreateEngineMaterial(data.shaders.zprepass);
			m_DownsampleDepthMaterial = CoreUtils.CreateEngineMaterial(data.shaders.downsampleDepth);
			m_HalfResoCompositeMaterial = CoreUtils.CreateEngineMaterial(data.shaders.halfResoComposite);
			m_LightOcclusionMaterial = CoreUtils.CreateEngineMaterial(data.shaders.lightOcclusion);
			m_MainLightShadowCasterPass = new MainLightShadowCasterPass(RenderPassEvent.BeforeRenderingShadows);
			m_DepthPrepass = new DepthOnlyPass(RenderPassEvent.BeforeRenderingPrepasses, RenderQueueRange.opaque, data.opaqueLayerMask);
			m_ColorGradingLutPass = new ColorGradingLutPass(RenderPassEvent.BeforeRenderingPrepasses, data.postProcessData);
			m_CustomShadowCasterPass = new CustomShadowCasterPass(RenderPassEvent.BeforeRenderingShadows);
			m_CustomShadowNoCasterPass = new CustomShadowNoCasterPass(RenderPassEvent.BeforeRenderingShadows);
			m_CustomBaseOpaquePass = new CustomBaseOpaquePass("Custom Opaques Base", RenderPassEvent.BeforeRenderingOpaques + 3, RenderQueueRange.opaque, data.opaqueLayerMask, m_BlitMaterial);
			m_CustomCharaOpaquePass = new CustomCharaOpaquePass(RenderPassEvent.BeforeRenderingOpaques + 2, data.opaqueLayerMask);
			m_CopyDepthPass = new CopyDepthPass(RenderPassEvent.AfterRenderingSkybox, m_CopyDepthMaterial);
			m_DrawSkyboxPass = new DrawSkyboxPass(RenderPassEvent.BeforeRenderingOpaques);
			m_CopyColorPass = new CopyColorPass(RenderPassEvent.BeforeRenderingTransparents, m_SamplingMaterial);
			m_TransparentSettingsPass = new TransparentSettingsPass(RenderPassEvent.BeforeRenderingTransparents, data.shadowTransparentReceive);
			m_CustomLightOcclusionPass = new CustomLightOcclusionPass(RenderPassEvent.BeforeRenderingTransparents, m_LightOcclusionMaterial);
			RenderQueueRange formerTransparentRange = RenderQueueRange.transparent;
			formerTransparentRange.lowerBound = 2501;
			formerTransparentRange.upperBound = 3500;
			RenderQueueRange latterTransparentRange = RenderQueueRange.transparent;
			latterTransparentRange.lowerBound = 3501;
			latterTransparentRange.upperBound = 5000;
			m_RenderFormerTransparentForwardPass = new CustomBaseTransparentPass("Custom Transparents Base0", RenderPassEvent.BeforeRenderingTransparents, formerTransparentRange, data.transparentLayerMask);
			m_RenderLatterTransparentForwardPass = new CustomBaseTransparentPass("Custom Transparents Base1", RenderPassEvent.BeforeRenderingTransparents + 2, latterTransparentRange, data.transparentLayerMask);
			m_TransparentsLayerPass0 = new CustomTransparentsLayerPass("Custom Transparents Layer0", "TransparentLayer", RenderPassEvent.BeforeRenderingTransparents, formerTransparentRange, data.transparentLayerMask);
			m_TransparentsLayerPass1 = new CustomTransparentsLayerPass("Custom Transparents Layer1", "TransparentLayer", RenderPassEvent.BeforeRenderingTransparents + 2, latterTransparentRange, data.transparentLayerMask);
			m_PostProcessPass = new PostProcessPass(RenderPassEvent.BeforeRenderingPostProcessing, data.postProcessData, m_BlitMaterial);
			m_FinalPostProcessPass = new PostProcessPass(RenderPassEvent.AfterRendering + 1, data.postProcessData, m_BlitMaterial);
			m_FinalPostProcessPass.CreateCaptureTexture(960, 540);
			m_CapturePass = new CapturePass(RenderPassEvent.AfterRendering);
			m_FinalBlitPass = new FinalBlitPass(RenderPassEvent.AfterRendering + 1, m_BlitMaterial);
#if UNITY_EDITOR
            m_SceneViewDepthCopyPass = new SceneViewDepthCopyPass(RenderPassEvent.AfterRendering + 9, m_CopyDepthMaterial);
#endif
			m_CustomZPrePass = new CustomZPrePass(RenderPassEvent.BeforeRenderingOpaques, data.opaqueLayerMask, m_ZPrepassMaterial);
			m_MixedResolutionFlag = data.mixedResolutionFlag;
			m_CustomFullEffectPass = new CustomEffectPass(RenderPassEvent.BeforeRenderingTransparents + 1, data.transparentLayerMask);
			m_CustomMixedResolutionPass = new CustomMixedResolutionPass(RenderPassEvent.BeforeRenderingTransparents + 1, data.transparentLayerMask, m_DownsampleDepthMaterial, m_HalfResoCompositeMaterial);
			m_CustomDecalsPass = new CustomDecalsPass(RenderPassEvent.BeforeRenderingOpaques + 1, data.opaqueLayerMask, m_CopyDepthMaterial);
			decalOcclusionParams = new DecalOcclusionParams();
			decalOcclusionParams.isOcclusionCasterEnabled = true;
			decalOcclusionParams.strength = 1f;
			decalOcclusionParams.blackToAlbedo = 0.9f;
			customRPParams = new CustomRPParams();
			customRPParams.blurEnabled = false;
			customRPParams.blurLevels = 1;
			customRPParams.captureEnabled = true;
			customRPParams.finalMonoColor = Color.black;
			customRPParams.finalMonoColorRate = 0f;
			customRPParams.specialFilterEnabled = false;
			customRPParams.specialFilterColor = Color.white;
			customRPParams.specialFilterSaturation = 1f;
			customRPParams.specialFilterRate = 1f;
			customRPParams.specialFilterWhiteRate = 0f;
			customRPParams.specialFilterWhitePoint = 1f;
			customRPParams.silhouetteColors = new Color[CustomRPConstant.SilhouetteCount];
			Color silhouetteColor = Color.black;
			silhouetteColor.a = 0.5f;
			for (int i = 0; i < CustomRPConstant.SilhouetteCount; i++)
				customRPParams.silhouetteColors[i] = silhouetteColor;
			customRPParams.exposures = new float[CustomRPConstant.ExposureCount];
			for (int i = 0; i < CustomRPConstant.ExposureCount; i++)
				customRPParams.exposures[i] = 0f;
			customRPParams.lodFadeBias = 0f;
			DrawObjectCategoryInfo.Initialize();
			m_CameraColorAttachment.Init("_CameraColorTexture");
			m_CameraDepthAttachment.Init("_CameraDepthAttachment");
			m_DepthTexture.Init("_CameraDepthTexture");
			m_OpaqueColor.Init("_CameraOpaqueTexture");
			m_AfterPostProcessColor.Init("_AfterPostProcessTexture");
			m_ColorGradingLut.Init("_InternalGradingLut");
			m_ForwardLights = new ForwardLights();
			supportedRenderingFeatures = new RenderingFeatures()
			{
				cameraStacking = true
			};
		}

		public override string GetSubLightTag()
		{
			return "CharaLight";
		}

		protected override void Dispose(bool disposing)
		{
			m_FinalPostProcessPass.DestroyCaptureTexture();
			m_PostProcessPass.Cleanup();
			m_FinalPostProcessPass.Cleanup();
			m_ColorGradingLutPass.Cleanup();
			CoreUtils.Destroy(m_BlitMaterial);
			CoreUtils.Destroy(m_CopyDepthMaterial);
			CoreUtils.Destroy(m_SamplingMaterial);
			CoreUtils.Destroy(m_ScreenspaceShadowsMaterial);
			CoreUtils.Destroy(m_ZPrepassMaterial);
			CoreUtils.Destroy(m_DownsampleDepthMaterial);
			CoreUtils.Destroy(m_HalfResoCompositeMaterial);
			CoreUtils.Destroy(m_LightOcclusionMaterial);
		}

		public override void Setup(ScriptableRenderContext context, ref RenderingData renderingData)
		{
			Camera camera = renderingData.cameraData.camera;
			ref CameraData cameraData = ref renderingData.cameraData;
			RenderTextureDescriptor cameraTargetDescriptor = renderingData.cameraData.cameraTargetDescriptor;

			if (cameraData.customRenderingFlag == CustomCameraRenderingFlag.SkipRendering)
				return;

			if (cameraData.customRenderingFlag == CustomCameraRenderingFlag.CaptureOnly)
			{
				m_FinalPostProcessPass.SetupFinalPassAsCopyCapture();
				EnqueuePass(m_FinalPostProcessPass);
				return;
			}

			if (m_ZPrepassFeature != 0)
			{
				m_CustomZPrePass.SetOverrideEnabled(m_ZPrepassFeature == ZPrepassFeatureSet.Enabled_Batch || m_ZPrepassFeature == ZPrepassFeatureSet.Enabled_BatchOptsort);
				m_CustomZPrePass.SetSortingCriteria(zprepassSortingCriteria);
				EnqueuePass(m_CustomZPrePass);
			}
			m_CustomBaseOpaquePass.SetZPrepassFlag(m_ZPrepassFeature != 0, m_ZPrepassFeature == ZPrepassFeatureSet.Enabled_BatchOptsort);

			for (int i = 0; i < CustomRPConstant.SilhouetteCount; i++)
				m_CustomBaseOpaquePass.silhouetteColors[i] = customRPParams.silhouetteColors[i].linear;

			if (cameraData.targetTexture != null && cameraData.targetTexture.format == RenderTextureFormat.Depth)
			{
				ConfigureCameraTarget(BuiltinRenderTextureType.CameraTarget, BuiltinRenderTextureType.CameraTarget);
				EnqueuePass(m_CustomBaseOpaquePass);
				EnqueuePass(m_DrawSkyboxPass);
				EnqueuePass(m_RenderFormerTransparentForwardPass);
				EnqueuePass(m_RenderLatterTransparentForwardPass);
				return;
			}

			bool applyPostProcessing = cameraData.postProcessEnabled;
			bool anyPostProcessing = renderingData.postProcessingEnabled;
			CameraType cameraType = cameraData.cameraType;
			bool isSceneViewCamera = cameraType == CameraType.SceneView;
			bool isPreviewCamera = cameraType == CameraType.Preview;
			bool requiresDepthTexture = cameraData.requiresDepthTexture;
			bool mainLightShadows = m_MainLightShadowCasterPass.Setup(ref renderingData);
			bool transparentsNeedSettingsPass = m_TransparentSettingsPass.Setup(ref renderingData);
			bool customShadows = m_CustomShadowCasterPass.Setup(ref renderingData);
			bool requiresDepthPrepass = requiresDepthTexture && !CanCopyDepth(ref cameraData);
			requiresDepthPrepass |= isSceneViewCamera;
			requiresDepthPrepass |= isPreviewCamera;

			m_CopyDepthPass.renderPassEvent = (!requiresDepthTexture && (applyPostProcessing || isSceneViewCamera)) ? RenderPassEvent.AfterRenderingTransparents : RenderPassEvent.AfterRenderingOpaques;

			bool createColorTexture = RequiresIntermediateColorTexture(ref cameraData);
			createColorTexture &= !isPreviewCamera;
			bool createDepthTexture = cameraData.requiresDepthTexture && !requiresDepthPrepass;
			createDepthTexture |= (cameraData.renderType == CameraRenderType.Base && !cameraData.resolveFinalTarget);

			if (cameraData.renderType == CameraRenderType.Base)
			{
				m_ActiveCameraColorAttachment = (createColorTexture) ? m_CameraColorAttachment : RenderTargetHandle.CameraTarget;
				m_ActiveCameraDepthAttachment = (createDepthTexture) ? m_CameraDepthAttachment : RenderTargetHandle.CameraTarget;
				bool intermediateRenderTexture = createColorTexture || createDepthTexture;
				if (intermediateRenderTexture)
					CreateCameraRenderTarget(context, ref cameraTargetDescriptor, createColorTexture, createDepthTexture);
			}
			else
			{
				m_ActiveCameraColorAttachment = m_CameraColorAttachment;
				m_ActiveCameraDepthAttachment = m_CameraDepthAttachment;
			}

			ConfigureCameraTarget(m_ActiveCameraColorAttachment.Identifier(), m_ActiveCameraDepthAttachment.Identifier());

			ForwardRendererData.MixedResolutionFlag mixedResolutionFlag = m_MixedResolutionFlag;
			m_CustomDecalsPass.preColorAttachment = m_ActiveCameraColorAttachment;
			m_CustomDecalsPass.preDepthAttachment = m_ActiveCameraDepthAttachment;
			m_CustomDecalsPass.srcDepth = isSceneViewCamera ? m_DepthTexture.Identifier() : m_ActiveCameraDepthAttachment.Identifier();
			m_CustomDecalsPass.SetOcclusionParams(decalOcclusionParams);
			EnqueuePass(m_CustomDecalsPass);

			if (mixedResolutionFlag != ForwardRendererData.MixedResolutionFlag.Off)
			{
				m_CustomFullEffectPass.forceHalfEffectToDrawFull = m_MixedResolutionFlag == ForwardRendererData.MixedResolutionFlag.EffectFull;
				m_CustomFullEffectPass.SetEffectDepth(m_DepthTexture.id);
				EnqueuePass(m_CustomFullEffectPass);

				if (m_MixedResolutionFlag != ForwardRendererData.MixedResolutionFlag.EffectFull)
				{
					m_CustomMixedResolutionPass.ConfigureTarget(m_ActiveCameraColorAttachment.Identifier(), m_ActiveCameraDepthAttachment.Identifier());
					m_CustomMixedResolutionPass.srcDepth = isSceneViewCamera ? m_DepthTexture.Identifier() : m_ActiveCameraDepthAttachment.Identifier();
					m_CustomMixedResolutionPass.downsampleType = CustomMixedResolutionPass.DownsampleType.Average;
					m_CustomMixedResolutionPass.compositeType = CustomMixedResolutionPass.CompositeType.Bilinear;
					m_CustomMixedResolutionPass.mixHalfAndFull = false;
					switch (m_MixedResolutionFlag)
					{
						case ForwardRendererData.MixedResolutionFlag.EffectHalfBilateral2x:
							m_CustomMixedResolutionPass.downsampleType = CustomMixedResolutionPass.DownsampleType.MinMax;
							m_CustomMixedResolutionPass.compositeType = CustomMixedResolutionPass.CompositeType.Bilateral2x;
							break;
						case ForwardRendererData.MixedResolutionFlag.EffectMixed:
							m_CustomMixedResolutionPass.downsampleType = CustomMixedResolutionPass.DownsampleType.MinMax;
							m_CustomMixedResolutionPass.compositeType = CustomMixedResolutionPass.CompositeType.Bilateral2x;
							m_CustomMixedResolutionPass.mixHalfAndFull = true;
							break;
						case ForwardRendererData.MixedResolutionFlag.EffectHalfBilateral4x:
							m_CustomMixedResolutionPass.downsampleType = CustomMixedResolutionPass.DownsampleType.MinMax;
							m_CustomMixedResolutionPass.compositeType = CustomMixedResolutionPass.CompositeType.Bilateral4x;
							break;
					}
					EnqueuePass(m_CustomMixedResolutionPass);
				}
			}
			m_RenderFormerTransparentForwardPass.SetMixedResolutionEnabled(mixedResolutionFlag != ForwardRendererData.MixedResolutionFlag.Off);
			m_RenderLatterTransparentForwardPass.SetMixedResolutionEnabled(mixedResolutionFlag != ForwardRendererData.MixedResolutionFlag.Off);

			bool hasPassesAfterPostProcessing = activeRenderPassQueue.Find(x => x.renderPassEvent == RenderPassEvent.AfterRendering) != null;

			if (mainLightShadows)
				EnqueuePass(m_MainLightShadowCasterPass);
			if (customShadows)
				EnqueuePass(m_CustomShadowCasterPass);

			if (requiresDepthPrepass)
			{
				m_DepthPrepass.Setup(cameraTargetDescriptor, m_DepthTexture);
				EnqueuePass(m_DepthPrepass);
			}

			if (applyPostProcessing)
			{
				m_ColorGradingLutPass.Setup(m_ColorGradingLut);
				EnqueuePass(m_ColorGradingLutPass);
			}

			EnqueuePass(m_CustomBaseOpaquePass);
			EnqueuePass(m_CustomCharaOpaquePass);

			bool isOverlayCamera = cameraData.renderType == CameraRenderType.Overlay;
			if (camera.clearFlags == CameraClearFlags.Skybox && RenderSettings.skybox != null && !isOverlayCamera)
				EnqueuePass(m_DrawSkyboxPass);

			bool requiresDepthCopyPass = !requiresDepthPrepass && renderingData.cameraData.requiresDepthTexture && createDepthTexture;
			if (requiresDepthCopyPass)
			{
				m_CopyDepthPass.Setup(m_ActiveCameraDepthAttachment, m_DepthTexture);
				EnqueuePass(m_CopyDepthPass);
			}

			if (renderingData.cameraData.requiresOpaqueTexture)
			{
				Downsampling downsamplingMethod = UniversalRenderPipeline.asset.opaqueDownsampling;
				m_CopyColorPass.Setup(m_ActiveCameraColorAttachment.Identifier(), m_OpaqueColor, downsamplingMethod);
				EnqueuePass(m_CopyColorPass);
			}

			if (transparentsNeedSettingsPass)
				EnqueuePass(m_TransparentSettingsPass);

			m_CustomLightOcclusionPass.SetDepthTextureEnabled(requiresDepthCopyPass);
			EnqueuePass(m_CustomLightOcclusionPass);
			EnqueuePass(m_RenderFormerTransparentForwardPass);
			EnqueuePass(m_RenderLatterTransparentForwardPass);
			EnqueuePass(m_TransparentsLayerPass0);
			EnqueuePass(m_TransparentsLayerPass1);

			bool lastCameraInTheStack = cameraData.resolveFinalTarget;
			bool customBlurEnabled;
			int customBlurTimes;
			AcquireCustomBlurParams(ref cameraData, out customBlurEnabled, out customBlurTimes);
			Color finalMonoColor;
			float finalMonoColorRate;
			AcquireFinalMonoColorToResult(ref cameraData, out finalMonoColor, out finalMonoColorRate);

			if (!lastCameraInTheStack)
			{
				if (!applyPostProcessing)
					return;
				bool sharpen = IsEnabledSharpenFilter(ref cameraData);
				m_PostProcessPass.SetupWithExtra(cameraTargetDescriptor, m_ActiveCameraColorAttachment, m_AfterPostProcessColor, m_ActiveCameraDepthAttachment, m_ColorGradingLut, false, false, sharpen, customBlurEnabled, customBlurTimes, finalMonoColor, finalMonoColorRate);
				if (IsSpecialFilterEnabled(ref cameraData))
					m_PostProcessPass.SetupCustomFilterParams(customRPParams.specialFilterColor, customRPParams.specialFilterSaturation, customRPParams.specialFilterRate, customRPParams.specialFilterWhiteRate, customRPParams.specialFilterWhitePoint);
				EnqueuePass(m_PostProcessPass);
				return;
			}

			bool hasCaptureActions = cameraData.captureActions != null;
			AntialiasingMode antialiasing = cameraData.antialiasing;
			bool applyFinalPostProcessing = anyPostProcessing && (antialiasing == AntialiasingMode.FastApproximateAntialiasing || antialiasing == AntialiasingMode.CustomFxaa || antialiasing == AntialiasingMode.CustomFxaa_IgnoreChara || customBlurEnabled);
			bool resolvePostProcessingToCameraTarget = !hasCaptureActions && !hasPassesAfterPostProcessing && !applyFinalPostProcessing;

			if (applyPostProcessing)
			{
				var destination = resolvePostProcessingToCameraTarget ? RenderTargetHandle.CameraTarget : m_AfterPostProcessColor;
				bool doSRGBConvertion = resolvePostProcessingToCameraTarget;
				bool sharpen = IsEnabledSharpenFilter(ref cameraData);
				m_PostProcessPass.SetupWithExtra(cameraTargetDescriptor, m_ActiveCameraColorAttachment, destination, m_ActiveCameraDepthAttachment, m_ColorGradingLut, applyFinalPostProcessing, doSRGBConvertion, sharpen, customBlurEnabled, customBlurTimes, finalMonoColor, finalMonoColorRate);
				if (IsSpecialFilterEnabled(ref cameraData))
					m_PostProcessPass.SetupCustomFilterParams(customRPParams.specialFilterColor, customRPParams.specialFilterSaturation, customRPParams.specialFilterRate, customRPParams.specialFilterWhiteRate, customRPParams.specialFilterWhitePoint);
				EnqueuePass(m_PostProcessPass);
			}

			var sourceForFinalPass = (applyPostProcessing) ? m_AfterPostProcessColor : m_ActiveCameraColorAttachment;
			if (applyFinalPostProcessing)
			{
				m_FinalPostProcessPass.SetupFinalPass(sourceForFinalPass, customRPParams.captureEnabled && customBlurEnabled);
				EnqueuePass(m_FinalPostProcessPass);
				return;
			}

			if (!hasPassesAfterPostProcessing && applyPostProcessing)
				return;

			if (m_ActiveCameraColorAttachment == RenderTargetHandle.CameraTarget)
				return;

			m_FinalBlitPass.Setup(cameraTargetDescriptor, sourceForFinalPass);
			m_FinalBlitPass.SetCustomFinalMonoColorToResult(finalMonoColor, finalMonoColorRate);
			EnqueuePass(m_FinalBlitPass);
#if UNITY_EDITOR
                if (isSceneViewCamera)
                {
                    m_SceneViewDepthCopyPass.Setup(m_DepthTexture);
                    EnqueuePass(m_SceneViewDepthCopyPass);
                }
#endif
		}

		public override void SetupLights(ScriptableRenderContext context, ref RenderingData renderingData)
		{
			m_ForwardLights.Setup(context, ref renderingData);
			CommandBuffer cmd = CommandBufferPool.Get();
			float exposure = Mathf.Pow(2f, customRPParams.exposures[0]);
			cmd.SetGlobalVector(s_CustomExposurePropID, new Vector4(exposure, 1f / exposure, 0f, 0f));
			cmd.SetGlobalFloat(s_CustomLodFadeBiasPropID, customRPParams.lodFadeBias);
			context.ExecuteCommandBuffer(cmd);
			CommandBufferPool.Release(cmd);
		}

		public override void SetupCullingParameters(ref ScriptableCullingParameters cullingParameters, ref CameraData cameraData)
		{
			bool isShadowCastingDisabled = !UniversalRenderPipeline.asset.supportsMainLightShadows && !UniversalRenderPipeline.asset.supportsAdditionalLightShadows;
			bool isShadowDistanceZero = Mathf.Approximately(cameraData.maxShadowDistance, 0f);
			if (isShadowCastingDisabled || isShadowDistanceZero)
			{
				cullingParameters.cullingOptions &= ~CullingOptions.ShadowCasters;
			}

			cullingParameters.maximumVisibleLights = UniversalRenderPipeline.maxVisibleAdditionalLights + 1;
			cullingParameters.shadowDistance = cameraData.maxShadowDistance;

			if (cameraData.customRenderingFlag == CustomCameraRenderingFlag.SkipRendering || cameraData.customRenderingFlag == CustomCameraRenderingFlag.CaptureOnly)
			{
				cullingParameters.cullingOptions &= ~CullingOptions.OcclusionCull;
				cullingParameters.cullingOptions &= ~CullingOptions.ShadowCasters;
				cullingParameters.cullingOptions &= ~CullingOptions.NeedsReflectionProbes;
				cullingParameters.cullingOptions &= ~CullingOptions.NeedsLighting;
				cullingParameters.cullingOptions |= CullingOptions.DisablePerObjectCulling;
				cullingParameters.shadowDistance = 0f;
			}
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

		private bool IsEnabledSharpenFilter(ref CameraData cameraData)
		{
			bool sharpenFilter = UniversalRenderPipeline.asset.sharpenFilter;
			float renderScale = cameraData.renderScale;
			if (cameraData.cameraType != CameraType.SceneView && !(cameraData.targetTexture != null))
			{
				return sharpenFilter && renderScale < 1f;
			}

			return false;
		}

		private void AcquireCustomBlurParams(ref CameraData cameraData, out bool customBlurEnabled, out int customBlurTimes)
		{
			customBlurEnabled = customRPParams.blurEnabled;
			customBlurTimes = customRPParams.blurLevels;
			if (cameraData.cameraType != CameraType.SceneView)
			{
				if (!(cameraData.targetTexture != null))
					return;
			}

			customBlurEnabled = false;
		}

		private void AcquireFinalMonoColorToResult(ref CameraData cameraData, out Color color, out float ratio)
		{
			color = customRPParams.finalMonoColor;
			ratio = customRPParams.finalMonoColorRate;
			if (cameraData.cameraType != CameraType.SceneView)
			{
				if (!(cameraData.targetTexture != null))
					return;
			}

			ratio = 0f;
		}

		private bool IsSpecialFilterEnabled(ref CameraData cameraData)
		{
			if (cameraData.cameraType != CameraType.SceneView && !(cameraData.targetTexture != null) && customRPParams.specialFilterEnabled)
			{
				return 0f < customRPParams.specialFilterRate;
			}

			return false;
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
			if (SystemInfo.supportsMultisampleAutoResolve)
				return false;
			if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Metal)
				return !Application.isMobilePlatform;
			return true;
		}

		private bool RequiresIntermediateColorTexture(ref CameraData cameraData)
		{
			if (cameraData.renderType == CameraRenderType.Base && !cameraData.resolveFinalTarget)
				return true;

			bool isSceneViewCamera = cameraData.cameraType == CameraType.SceneView;
			var cameraTargetDescriptor = cameraData.cameraTargetDescriptor;
			int msaaSamples = cameraTargetDescriptor.msaaSamples;
			bool isScaledRender = !Mathf.Approximately(cameraData.renderScale, 1.0f);
			bool isCompatibleBackbufferTextureDimension = cameraTargetDescriptor.dimension == TextureDimension.Tex2D;
			bool requiresExplicitMsaaResolve = msaaSamples > 1 && PlatformRequiresExplicitMsaaResolve();
			bool isOffscreenRender = cameraData.targetTexture != null && !isSceneViewCamera;
			bool isCapturing = cameraData.captureActions != null;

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
			return supportsDepthCopy;
		}
	}
}
