using System;
using UnityEngine.Rendering.Universal.Custom.Internal;
using UnityEngine.Rendering.Universal.Internal;

namespace UnityEngine.Rendering.Universal.Custom
{
	public sealed class StatusModelRenderer : ScriptableRenderer
	{
		private const int k_DepthStencilBufferBits = 32;
		private const string k_CreateCameraTextures = "Create Camera Texture";
		private const string k_SubLightTag = "StatusCharaLight";
		private const string k_SetupCustomRPConstants = "Setup CustomRP Constants";
		private static readonly int s_CustomExposurePropID = Shader.PropertyToID("_CustomExposure");
		private static readonly int s_CustomLodFadeBiasPropID = Shader.PropertyToID("_CustomLodFadeBias");
		private CopyDepthPass m_CopyDepthPass;
		private CopyColorPass m_CopyColorPass;
		private CustomBaseOpaquePass m_CustomBaseOpaquePass;
		private CustomCharaOpaquePass m_CustomCharaOpaquePass;
		private CustomBaseTransparentPass m_RenderTransparentForwardPass;
		private CustomTransCharaMaskPass m_CustomTransCharaMaskPass;
		private PostProcessPass m_PostProcessPass;
		private PostProcessPass m_FinalPostProcessPass;
		private FinalBlitPass m_FinalBlitPass;
		private CustomMixedResolutionPass m_CustomMixedResolutionPass;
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
		private Material m_DownsampleDepthMaterial;
		private Material m_HalfResoCompositeMaterial;
		public StatusModelRenderer(StatusModelRendererData data) : base(data)
		{
			m_BlitMaterial = CoreUtils.CreateEngineMaterial(data.shaders.blitPS);
			m_CopyDepthMaterial = CoreUtils.CreateEngineMaterial(data.shaders.copyDepthPS);
			m_SamplingMaterial = CoreUtils.CreateEngineMaterial(data.shaders.samplingPS);
			m_DownsampleDepthMaterial = CoreUtils.CreateEngineMaterial(data.shaders.downsampleDepth);
			m_HalfResoCompositeMaterial = CoreUtils.CreateEngineMaterial(data.shaders.halfResoComposite);
			m_CopyDepthPass = new CopyDepthPass(RenderPassEvent.AfterRenderingSkybox, m_CopyDepthMaterial);
			m_CopyColorPass = new CopyColorPass((RenderPassEvent)450, m_SamplingMaterial);
			m_CustomBaseOpaquePass = new CustomBaseOpaquePass("Custom Opaques Base", (RenderPassEvent)253, RenderQueueRange.opaque, data.opaqueLayerMask, m_BlitMaterial);
			m_CustomCharaOpaquePass = new CustomCharaOpaquePass((RenderPassEvent)252, data.opaqueLayerMask);
			m_RenderTransparentForwardPass = new CustomBaseTransparentPass("Custom Transparents", (RenderPassEvent)450, RenderQueueRange.transparent, data.transparentLayerMask);
			m_CustomTransCharaMaskPass = new CustomTransCharaMaskPass((RenderPassEvent)500, data.transparentLayerMask);
			m_PostProcessPass = new PostProcessPass((RenderPassEvent)550, data.postProcessData, m_BlitMaterial);
			m_PostProcessPass.simplePassFlag = true;
			m_FinalPostProcessPass = new PostProcessPass((RenderPassEvent)1001, data.postProcessData, m_BlitMaterial);
			m_FinalBlitPass = new FinalBlitPass((RenderPassEvent)1001, m_BlitMaterial);
			m_CustomMixedResolutionPass = new CustomMixedResolutionPass((RenderPassEvent)451, data.transparentLayerMask, m_DownsampleDepthMaterial, m_HalfResoCompositeMaterial);
			m_CustomBaseOpaquePass.statusRenderingFlag = true;
			m_CustomCharaOpaquePass.statusRenderingFlag = true;
			m_RenderTransparentForwardPass.statusRenderingFlag = true;
			m_CameraColorAttachment.Init("_CameraColorTexture");
			m_CameraDepthAttachment.Init("_CameraDepthAttachment");
			m_DepthTexture.Init("_CameraDepthTexture");
			m_OpaqueColor.Init("_CameraOpaqueTexture");
			m_AfterPostProcessColor.Init("_AfterPostProcessTexture");
			m_ColorGradingLut.Init("_InternalGradingLut");
			m_ForwardLights = new ForwardLights();
			base.supportedRenderingFeatures = new RenderingFeatures
			{
				cameraStacking = true
			};
		}

		public override string GetSubLightTag()
		{
			return "StatusCharaLight";
		}

		protected override void Dispose(bool disposing)
		{
			m_PostProcessPass.Cleanup();
			CoreUtils.Destroy(m_BlitMaterial);
			CoreUtils.Destroy(m_CopyDepthMaterial);
			CoreUtils.Destroy(m_SamplingMaterial);
			CoreUtils.Destroy(m_DownsampleDepthMaterial);
			CoreUtils.Destroy(m_HalfResoCompositeMaterial);
		}

		public override void Setup(ScriptableRenderContext context, ref RenderingData renderingData)
		{
			var cameraTargetDescriptor = renderingData.cameraData.cameraTargetDescriptor;
			if (renderingData.cameraData.customRenderingFlag == CustomCameraRenderingFlag.SkipRendering)
			{
				return;
			}

			m_CustomBaseOpaquePass.SetZPrepassFlag(false);
			bool postProcessEnabled = renderingData.cameraData.postProcessEnabled;
			bool applyPostProcessing = renderingData.postProcessingEnabled;
			m_CopyDepthPass.renderPassEvent = (!renderingData.cameraData.requiresDepthTexture && postProcessEnabled) ? RenderPassEvent.AfterRenderingTransparents : RenderPassEvent.AfterRenderingOpaques;
			bool createColorTexture = RequiresIntermediateColorTexture(ref renderingData, cameraTargetDescriptor);
			bool createDepthTexture = renderingData.cameraData.requiresDepthTexture;
			createDepthTexture |= (renderingData.cameraData.renderType == CameraRenderType.Base && !renderingData.cameraData.resolveFinalTarget);
			m_ActiveCameraColorAttachment = (createColorTexture) ? m_CameraColorAttachment : RenderTargetHandle.CameraTarget;
			m_ActiveCameraDepthAttachment = (createDepthTexture) ? m_CameraDepthAttachment : RenderTargetHandle.CameraTarget;
			if (createColorTexture || createDepthTexture)
			{
				CreateCameraRenderTarget(context, ref renderingData.cameraData);
			}

			ConfigureCameraTarget(m_ActiveCameraColorAttachment.Identifier(), m_ActiveCameraDepthAttachment.Identifier());
			m_RenderTransparentForwardPass.SetMixedResolutionEnabled(false);
			m_RenderTransparentForwardPass.SetEffectDepth(m_DepthTexture.id);
			for (int i = activeRenderPassQueue.Count - 1; i >= 0; i--)
			{
				if (activeRenderPassQueue[i] == null)
				{
					activeRenderPassQueue.RemoveAt(i);
				}
			}

			bool hasPassesAfterPostProcessing = activeRenderPassQueue.Find(x => x.renderPassEvent == RenderPassEvent.AfterRendering) != null;
			EnqueuePass(m_CustomBaseOpaquePass);
			m_CustomCharaOpaquePass.zprepassFlag = false;
			m_CustomCharaOpaquePass.zprepassFlag = true;
			EnqueuePass(m_CustomCharaOpaquePass);
			if (createDepthTexture && renderingData.cameraData.requiresDepthTexture)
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

			EnqueuePass(m_RenderTransparentForwardPass);
			m_CustomTransCharaMaskPass.Setup(m_ActiveCameraDepthAttachment);
			EnqueuePass(m_CustomTransCharaMaskPass);
			bool applyFinalPostProcessing = applyPostProcessing && renderingData.cameraData.antialiasing == AntialiasingMode.FastApproximateAntialiasing;
			var sourceForFinalPass = m_ActiveCameraColorAttachment;
			if (postProcessEnabled)
			{
				RenderTargetHandle destination;
				bool doSRGBConvertion;
				if (applyFinalPostProcessing || hasPassesAfterPostProcessing)
				{
					destination = m_AfterPostProcessColor;
					doSRGBConvertion = false;
				}
				else
				{
					destination = RenderTargetHandle.CameraTarget;
					doSRGBConvertion = m_ActiveCameraColorAttachment == RenderTargetHandle.CameraTarget;
				}

				m_PostProcessPass.Setup(cameraTargetDescriptor, m_ActiveCameraColorAttachment, destination, m_ActiveCameraDepthAttachment, m_ColorGradingLut, applyFinalPostProcessing, doSRGBConvertion);
				EnqueuePass(m_PostProcessPass);
			}

			if (applyFinalPostProcessing)
			{
				m_FinalPostProcessPass.SetupFinalPass(sourceForFinalPass);
				EnqueuePass(m_FinalPostProcessPass);
			}
			else
			{
				if (!hasPassesAfterPostProcessing && postProcessEnabled)
				{
					return;
				}

				if (m_ActiveCameraColorAttachment == RenderTargetHandle.CameraTarget)
				{
					return;
				}

				m_FinalBlitPass.Setup(cameraTargetDescriptor, sourceForFinalPass);
				EnqueuePass(m_FinalBlitPass);
			}
		}

		public override void SetupLights(ScriptableRenderContext context, ref RenderingData renderingData)
		{
			m_ForwardLights.Setup(context, ref renderingData);
			CommandBuffer cmd = CommandBufferPool.Get();
			cmd.SetGlobalVector(s_CustomExposurePropID, Vector4.one);
			cmd.SetGlobalFloat(s_CustomLodFadeBiasPropID, 0f);
			context.ExecuteCommandBuffer(cmd);
			CommandBufferPool.Release(cmd);
		}

		public override void SetupCullingParameters(ref ScriptableCullingParameters cullingParameters, ref CameraData cameraData)
		{
			bool isShadowCastingDisabled = !UniversalRenderPipeline.asset.supportsMainLightShadows && !UniversalRenderPipeline.asset.supportsAdditionalLightShadows;
			bool isShadowDistanceZero = Mathf.Approximately(cameraData.maxShadowDistance, 0.0f);
			if (isShadowCastingDisabled || isShadowDistanceZero)
			{
				cullingParameters.cullingOptions &= ~CullingOptions.ShadowCasters;
			}

			cullingParameters.shadowDistance = cameraData.maxShadowDistance;
			cullingParameters.cullingOptions &= ~CullingOptions.OcclusionCull;
			cullingParameters.cullingOptions &= ~CullingOptions.ShadowCasters;
			cullingParameters.cullingOptions &= ~CullingOptions.NeedsReflectionProbes;
			cullingParameters.cullingOptions |= CullingOptions.DisablePerObjectCulling;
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

		private void CreateCameraRenderTarget(ScriptableRenderContext context, ref CameraData cameraData)
		{
			CommandBuffer cmd = CommandBufferPool.Get();
			var descriptor = cameraData.cameraTargetDescriptor;
			int msaaSamples = descriptor.msaaSamples;
			if (m_ActiveCameraColorAttachment != RenderTargetHandle.CameraTarget)
			{
				bool useDepthRenderBuffer = m_ActiveCameraDepthAttachment == RenderTargetHandle.CameraTarget;
				var colorDescriptor = descriptor;
				colorDescriptor.depthBufferBits = (useDepthRenderBuffer) ? k_DepthStencilBufferBits : 0;
				if (colorDescriptor.colorFormat == RenderTextureFormat.ARGBHalf)
				{
					colorDescriptor.colorFormat = RenderTextureFormat.RGB111110Float;
				}

				cmd.GetTemporaryRT(m_ActiveCameraColorAttachment.id, colorDescriptor, FilterMode.Bilinear);
			}

			if (m_ActiveCameraDepthAttachment != RenderTargetHandle.CameraTarget)
			{
				var depthDescriptor = descriptor;
				depthDescriptor.colorFormat = RenderTextureFormat.Depth;
				depthDescriptor.depthBufferBits = k_DepthStencilBufferBits;
				depthDescriptor.bindMS = msaaSamples > 1 && !SystemInfo.supportsMultisampleAutoResolve && (SystemInfo.supportsMultisampledTextures != 0);
				cmd.GetTemporaryRT(m_ActiveCameraDepthAttachment.id, depthDescriptor, FilterMode.Point);
			}

			context.ExecuteCommandBuffer(cmd);
			CommandBufferPool.Release(cmd);
		}

		private bool RequiresIntermediateColorTexture(ref RenderingData renderingData, RenderTextureDescriptor baseDescriptor)
		{
			bool needsMsaaResolve = renderingData.cameraData.cameraTargetDescriptor.msaaSamples > 1 && !SystemInfo.supportsMultisampleAutoResolve;
			return renderingData.cameraData.postProcessEnabled || renderingData.cameraData.requiresOpaqueTexture || needsMsaaResolve;
		}
	}
}
