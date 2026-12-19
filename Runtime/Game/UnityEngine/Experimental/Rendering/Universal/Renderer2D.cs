using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.Universal.Internal;

namespace UnityEngine.Experimental.Rendering.Universal
{
	internal class Renderer2D : ScriptableRenderer
	{
		private ColorGradingLutPass m_ColorGradingLutPass;
		private Render2DLightingPass m_Render2DLightingPass;
		private PostProcessPass m_PostProcessPass;
		private FinalBlitPass m_FinalBlitPass;
		private PostProcessPass m_FinalPostProcessPass;
		private Light2DCullResult m_LightCullResult;
		private static readonly ProfilingSampler m_ProfilingSampler = new ProfilingSampler("Create Camera Textures");
		private bool m_UseDepthStencilBuffer = true;
		private bool m_CreateColorTexture;
		private bool m_CreateDepthTexture;
		private readonly RenderTargetHandle k_ColorTextureHandle;
		private readonly RenderTargetHandle k_DepthTextureHandle;
		private readonly RenderTargetHandle k_AfterPostProcessColorHandle;
		private readonly RenderTargetHandle k_ColorGradingLutHandle;
		private Material m_BlitMaterial;
		private Renderer2DData m_Renderer2DData;
		internal bool createColorTexture
		{
			get
			{
				return m_CreateColorTexture;
			}
		}

		internal bool createDepthTexture
		{
			get
			{
				return m_CreateDepthTexture;
			}
		}

		public Renderer2D(Renderer2DData data) : base(data)
		{
			m_BlitMaterial = CoreUtils.CreateEngineMaterial(data.blitShader);
			m_ColorGradingLutPass = new ColorGradingLutPass(RenderPassEvent.BeforeRenderingOpaques, data.postProcessData);
			m_Render2DLightingPass = new Render2DLightingPass(data);
			m_PostProcessPass = new PostProcessPass(RenderPassEvent.BeforeRenderingPostProcessing, data.postProcessData, m_BlitMaterial);
			m_FinalPostProcessPass = new PostProcessPass(RenderPassEvent.AfterRenderingPostProcessing, data.postProcessData, m_BlitMaterial);
			m_FinalBlitPass = new FinalBlitPass(RenderPassEvent.AfterRendering + 1, m_BlitMaterial);
			m_UseDepthStencilBuffer = data.useDepthStencilBuffer;
			k_ColorTextureHandle.Init("_CameraColorTexture");
			k_DepthTextureHandle.Init("_CameraDepthAttachment");
			k_AfterPostProcessColorHandle.Init("_AfterPostProcessTexture");
			k_ColorGradingLutHandle.Init("_InternalGradingLut");
			m_Renderer2DData = data;
			supportedRenderingFeatures = new RenderingFeatures()
			{
				cameraStacking = true
			};
			m_LightCullResult = new Light2DCullResult();
			m_Renderer2DData.lightCullResult = m_LightCullResult;
		}

		protected override void Dispose(bool disposing)
		{
			m_PostProcessPass.Cleanup();
			m_FinalPostProcessPass.Cleanup();
			m_ColorGradingLutPass.Cleanup();

			CoreUtils.Destroy(m_BlitMaterial);
		}

		public Renderer2DData GetRenderer2DData()
		{
			return m_Renderer2DData;
		}

		private void CreateRenderTextures(ref CameraData cameraData, bool forceCreateColorTexture, FilterMode colorTextureFilterMode, CommandBuffer cmd, out RenderTargetHandle colorTargetHandle, out RenderTargetHandle depthTargetHandle)
		{
			ref var cameraTargetDescriptor = ref cameraData.cameraTargetDescriptor;

			if (cameraData.renderType == CameraRenderType.Base)
			{
				m_CreateColorTexture = forceCreateColorTexture
					|| cameraData.postProcessEnabled
					|| cameraData.isHdrEnabled
					|| cameraData.isSceneViewCamera
					|| !cameraData.isDefaultViewport
					|| !m_UseDepthStencilBuffer
					|| !cameraData.resolveFinalTarget
					|| !Mathf.Approximately(cameraData.renderScale, 1.0f);

				m_CreateDepthTexture = !cameraData.resolveFinalTarget && m_UseDepthStencilBuffer;

				colorTargetHandle = m_CreateColorTexture ? k_ColorTextureHandle : RenderTargetHandle.CameraTarget;
				depthTargetHandle = m_CreateDepthTexture ? k_DepthTextureHandle : colorTargetHandle;

				if (m_CreateColorTexture)
				{
					var colorDescriptor = cameraTargetDescriptor;
					colorDescriptor.depthBufferBits = m_CreateDepthTexture || !m_UseDepthStencilBuffer ? 0 : 32;
					cmd.GetTemporaryRT(k_ColorTextureHandle.id, colorDescriptor, colorTextureFilterMode);
				}

				if (m_CreateDepthTexture)
				{
					var depthDescriptor = cameraTargetDescriptor;
					depthDescriptor.colorFormat = RenderTextureFormat.Depth;
					depthDescriptor.depthBufferBits = 32;
					depthDescriptor.bindMS = depthDescriptor.msaaSamples > 1 && !SystemInfo.supportsMultisampleAutoResolve && (SystemInfo.supportsMultisampledTextures != 0);
					cmd.GetTemporaryRT(k_DepthTextureHandle.id, depthDescriptor, FilterMode.Point);
				}
			}
			else
			{
				m_CreateColorTexture = true;
				m_CreateDepthTexture = true;

				colorTargetHandle = k_ColorTextureHandle;
				depthTargetHandle = k_DepthTextureHandle;
			}
		}

		public override void Setup(ScriptableRenderContext context, ref RenderingData renderingData)
		{
			ref CameraData cameraData = ref renderingData.cameraData;
			ref var cameraTargetDescriptor = ref cameraData.cameraTargetDescriptor;
			bool stackHasPostProcess = renderingData.postProcessingEnabled;
			bool lastCameraInStack = cameraData.resolveFinalTarget;
			var colorTextureFilterMode = FilterMode.Bilinear;

			PixelPerfectCamera ppc = null;
			bool ppcUsesOffscreenRT = false;
			bool ppcUpscaleRT = false;

			if (cameraData.renderType == CameraRenderType.Base && lastCameraInStack)
			{
				cameraData.camera.TryGetComponent(out ppc);
				if (ppc != null)
				{
					if (ppc.offscreenRTSize != Vector2Int.zero)
					{
						ppcUsesOffscreenRT = true;

						cameraTargetDescriptor.width = ppc.offscreenRTSize.x;
						cameraTargetDescriptor.height = ppc.offscreenRTSize.y;
					}

					colorTextureFilterMode = ppc.finalBlitFilterMode;
					ppcUpscaleRT = ppc.upscaleRT && ppc.isRunning;
				}
			}

			RenderTargetHandle colorTargetHandle;
			RenderTargetHandle depthTargetHandle;

			CommandBuffer cmd = CommandBufferPool.Get();
			using (new ProfilingScope(cmd, m_ProfilingSampler))
			{
				CreateRenderTextures(ref cameraData, ppcUsesOffscreenRT, colorTextureFilterMode, cmd,
					out colorTargetHandle, out depthTargetHandle);
			}
			context.ExecuteCommandBuffer(cmd);
			CommandBufferPool.Release(cmd);

			ConfigureCameraTarget(colorTargetHandle.Identifier(), depthTargetHandle.Identifier());

			if (stackHasPostProcess && cameraData.renderType == CameraRenderType.Base)
			{
				m_ColorGradingLutPass.Setup(k_ColorGradingLutHandle);
				EnqueuePass(m_ColorGradingLutPass);
			}

			m_Render2DLightingPass.ConfigureTarget(colorTargetHandle.Identifier(), depthTargetHandle.Identifier());
			EnqueuePass(m_Render2DLightingPass);

			bool requireFinalPostProcessPass =
				lastCameraInStack && !ppcUpscaleRT && stackHasPostProcess && cameraData.antialiasing == AntialiasingMode.FastApproximateAntialiasing;

			if (cameraData.postProcessEnabled)
			{
				RenderTargetHandle postProcessDestHandle =
					lastCameraInStack && !ppcUpscaleRT && !requireFinalPostProcessPass ? RenderTargetHandle.CameraTarget : k_AfterPostProcessColorHandle;

				m_PostProcessPass.Setup(
					cameraTargetDescriptor,
					colorTargetHandle,
					postProcessDestHandle,
					depthTargetHandle,
					k_ColorGradingLutHandle,
					requireFinalPostProcessPass,
					postProcessDestHandle == RenderTargetHandle.CameraTarget);

				EnqueuePass(m_PostProcessPass);
				colorTargetHandle = postProcessDestHandle;
			}

			if (requireFinalPostProcessPass)
			{
				m_FinalPostProcessPass.SetupFinalPass(colorTargetHandle);
				EnqueuePass(m_FinalPostProcessPass);
			}
			else if (lastCameraInStack && colorTargetHandle != RenderTargetHandle.CameraTarget)
			{
				m_FinalBlitPass.Setup(cameraTargetDescriptor, colorTargetHandle);
				EnqueuePass(m_FinalBlitPass);
			}
		}

		public override void SetupCullingParameters(ref ScriptableCullingParameters cullingParameters, ref CameraData cameraData)
		{
			cullingParameters.cullingOptions = CullingOptions.None;
			cullingParameters.isOrthographic = cameraData.camera.orthographic;
			cullingParameters.shadowDistance = 0.0f;
			m_LightCullResult.SetupCulling(ref cullingParameters, cameraData.camera);
		}

		public override void FinishRendering(CommandBuffer cmd)
		{
			if (m_CreateColorTexture)
				cmd.ReleaseTemporaryRT(k_ColorTextureHandle.id);
			if (m_CreateDepthTexture)
				cmd.ReleaseTemporaryRT(k_DepthTextureHandle.id);
		}
	}
}
