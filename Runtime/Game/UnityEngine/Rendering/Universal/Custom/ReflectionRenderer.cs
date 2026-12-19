using UnityEngine.Rendering.Universal.Custom.Internal;
using UnityEngine.Rendering.Universal.Internal;

namespace UnityEngine.Rendering.Universal.Custom
{
	public sealed class ReflectionRenderer : ScriptableRenderer
	{
		private const int k_DepthStencilBufferBits = 32;
		private const string k_CreateCameraTextures = "Create Camera Texture";
		private const string k_SubLightTag = "CharaLight";
		private const string k_SetupCustomRPConstants = "Setup CustomRP Constants";
		private static readonly int s_CustomExposurePropID = Shader.PropertyToID("_CustomExposure");
		private static readonly int s_CustomLodFadeBiasPropID = Shader.PropertyToID("_CustomLodFadeBias");
		private static readonly int s_CustomReflectionBaseYPropID = Shader.PropertyToID("_CustomReflectionBaseY");
		private static readonly int s_CustomReflectionBaseYvPropID = Shader.PropertyToID("_CustomReflectionBaseYv");
		public static float reflectionBaseY { get; set; }
		public static float reflectionBaseY_Chara { get; set; }
		public static float reflectionBaseY_Map { get; set; }

		private CustomBaseOpaquePass m_CustomBaseOpaquePass;
		private CustomCharaOpaquePass m_CustomCharaOpaquePass;
		private CustomSpecialReflectionPass m_CustomSpecialReflectionPass;
		private bool m_UseCustomBaseOpaquePass;
		private bool m_UseSpecialReflectionPass;
		private RenderTargetHandle m_ActiveCameraColorAttachment;
		private RenderTargetHandle m_ActiveCameraDepthAttachment;
		private ForwardLights m_ForwardLights;
		public ReflectionRenderer(ReflectionRendererData data) : base(data)
		{
			m_CustomCharaOpaquePass = new CustomCharaOpaquePass((RenderPassEvent)252, data.opaqueLayerMask);
			m_CustomCharaOpaquePass.silhouetteFlag = false;
			m_CustomCharaOpaquePass.outlineFlag = false;
			m_UseCustomBaseOpaquePass = false;
			m_UseSpecialReflectionPass = false;
			if (data.reflectionTarget == ReflectionRendererData.ReflectionTarget.Chara_SpecialReflection)
			{
				m_CustomSpecialReflectionPass = new CustomSpecialReflectionPass("Custom Special Reflection", (RenderPassEvent)253, RenderQueueRange.opaque, data.opaqueLayerMask);
				m_UseSpecialReflectionPass = true;
			}
			else if (data.reflectionTarget == ReflectionRendererData.ReflectionTarget.Chara_Map)
			{
				m_CustomBaseOpaquePass = new CustomBaseOpaquePass("Custom Opaques Base", (RenderPassEvent)253, RenderQueueRange.opaque, data.opaqueLayerMask, null);
				m_CustomBaseOpaquePass.SetZPrepassFlag(false);
				m_CustomBaseOpaquePass.silhouetteEnabled = false;
				m_UseCustomBaseOpaquePass = true;
			}

			m_ForwardLights = new ForwardLights();
			supportedRenderingFeatures = new RenderingFeatures()
			{
				cameraStacking = false
			};
			reflectionBaseY = 0f;
			reflectionBaseY_Chara = 0f;
			reflectionBaseY_Map = 0f;
		}

		public override string GetSubLightTag()
		{
			return "CharaLight";
		}

		protected override void Dispose(bool disposing)
		{
		}

		public override void Setup(ScriptableRenderContext context, ref RenderingData renderingData)
		{
			if (renderingData.cameraData.customRenderingFlag == CustomCameraRenderingFlag.SkipRendering)
				return;
			m_ActiveCameraColorAttachment = RenderTargetHandle.CameraTarget;
			m_ActiveCameraDepthAttachment = RenderTargetHandle.CameraTarget;
			ConfigureCameraTarget(m_ActiveCameraColorAttachment.Identifier(), m_ActiveCameraDepthAttachment.Identifier());
			if (UniversalRenderPipeline.gpuIsSaveMode)
			{
				float w = renderingData.cameraData.pixelWidth;
				float h = renderingData.cameraData.pixelHeight;
				m_CustomCharaOpaquePass.EnableCustomViewport(w, h, w * 0.7f, h * 0.7f);
				if (m_UseCustomBaseOpaquePass)
				{
					w = renderingData.cameraData.pixelWidth;
					h = renderingData.cameraData.pixelHeight;
					m_CustomBaseOpaquePass.EnableCustomViewport(w, h, w * 0.7f, h * 0.7f);
				}

				if (m_UseSpecialReflectionPass)
				{
					w = renderingData.cameraData.pixelWidth;
					h = renderingData.cameraData.pixelHeight;
					m_CustomSpecialReflectionPass.EnableCustomViewport(w, h, w * 0.7f, h * 0.7f);
				}
			}
			else
			{
				m_CustomCharaOpaquePass.DisableCustomViewport();
				if (m_UseCustomBaseOpaquePass)
					m_CustomBaseOpaquePass.DisableCustomViewport();
				if (m_UseSpecialReflectionPass)
					m_CustomSpecialReflectionPass.DisableCustomViewport();
			}

			EnqueuePass(m_CustomCharaOpaquePass);
			if (m_UseCustomBaseOpaquePass)
				EnqueuePass(m_CustomBaseOpaquePass);
			if (m_UseSpecialReflectionPass)
				EnqueuePass(m_CustomSpecialReflectionPass);
		}

		public override void SetupLights(ScriptableRenderContext context, ref RenderingData renderingData)
		{
			m_ForwardLights.Setup(context, ref renderingData);
			CommandBuffer cmd = CommandBufferPool.Get();
			cmd.SetGlobalVector(s_CustomExposurePropID, Vector4.one);
			cmd.SetGlobalFloat(s_CustomLodFadeBiasPropID, 0f);
			cmd.EnableShaderKeyword(ShaderKeywordStrings.SpecialRendering);
			cmd.SetGlobalFloat(s_CustomReflectionBaseYPropID, reflectionBaseY);
			cmd.SetGlobalVector(s_CustomReflectionBaseYvPropID, new Vector4(reflectionBaseY_Map, reflectionBaseY_Chara, 0f, 0f));
			context.ExecuteCommandBuffer(cmd);
			CommandBufferPool.Release(cmd);
		}

		public override void SetupCullingParameters(ref ScriptableCullingParameters cullingParameters, ref CameraData cameraData)
		{
			cullingParameters.shadowDistance = 0f;
			cullingParameters.cullingOptions &= ~CullingOptions.OcclusionCull;
			cullingParameters.cullingOptions &= ~CullingOptions.ShadowCasters;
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
	}
}
