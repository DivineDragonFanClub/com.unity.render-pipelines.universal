using System.Collections.Generic;

namespace UnityEngine.Rendering.Universal.Custom.Internal
{
	public sealed class CustomBaseTransparentPass : ScriptableRenderPass
	{
		private FilteringSettings m_FilteringSettings;
		private RenderStateBlock m_RenderStateBlock;
		private ShaderTagId m_DefaultShaderTagId;
		private List<ShaderTagId> m_ShaderTagIdList = new List<ShaderTagId>();
		private ShaderTagId m_UnlitShaderTagId;
		private string m_ProfilerTag;
		private ProfilingSampler m_ProfilingSampler;
		private static readonly int s_DrawObjectPassDataPropID = Shader.PropertyToID("_DrawObjectPassData");
		private List<ShaderTagId> m_NoOverrideStateShaderTagIdList = new List<ShaderTagId>();
		private bool m_MixedResolutionEnabled;
		private bool m_ShouldSetEffectDepth;
		private RenderTargetIdentifier m_EffectDepthId;
		public bool statusRenderingFlag { get; set; }

		public CustomBaseTransparentPass(string profilerTag, RenderPassEvent evt, RenderQueueRange renderQueueRange, LayerMask layerMask)
		{
			m_ProfilerTag = profilerTag;
			m_ProfilingSampler = new ProfilingSampler(profilerTag);
			m_DefaultShaderTagId = new ShaderTagId("UniversalForward");
			m_ShaderTagIdList.Add(new ShaderTagId("MapForward"));
			m_ShaderTagIdList.Add(new ShaderTagId("GrassForward"));
			m_ShaderTagIdList.Add(new ShaderTagId("MapLeafForward"));
			m_ShaderTagIdList.Add(new ShaderTagId("CharaForward"));
			m_UnlitShaderTagId = new ShaderTagId("SRPDefaultUnlit");
			renderPassEvent = evt;
			m_FilteringSettings = new FilteringSettings(renderQueueRange, layerMask);
			m_RenderStateBlock = new RenderStateBlock(RenderStateMask.Nothing);
			m_NoOverrideStateShaderTagIdList.Add(new ShaderTagId("EffectForward"));
			m_MixedResolutionEnabled = false;
		}

		public void SetMixedResolutionEnabled(bool enabled)
		{
			m_MixedResolutionEnabled = enabled;
		}

		public void SetEffectDepth(int id)
		{
			m_ShouldSetEffectDepth = true;
			m_EffectDepthId = id;
		}

		public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
		{
			CommandBuffer cmd = CommandBufferPool.Get();
			using (new ProfilingScope(cmd, m_ProfilingSampler))
			{
				Vector4 drawObjectPassData = new Vector4(0f, 0f, 0f, 0f);
				drawObjectPassData.y = UniversalRenderPipeline.asset.lutPatternV;
				if (statusRenderingFlag)
					drawObjectPassData.z = 1f;
				cmd.SetGlobalVector(s_DrawObjectPassDataPropID, drawObjectPassData);
				if (m_ShouldSetEffectDepth)
					cmd.SetGlobalTexture("_EffectSoftParticleDepth", m_EffectDepthId);
				context.ExecuteCommandBuffer(cmd);
				cmd.Clear();
				DrawingSettings drawingSettings = CreateDrawingSettings(m_DefaultShaderTagId, ref renderingData, SortingCriteria.CommonTransparent);
				int index = 0;
				for (int i = 0; i < m_ShaderTagIdList.Count; i++)
				{
					if (DrawObjectCategoryInfo.IsVisible((DrawObjectCategory)i))
					{
						drawingSettings.SetShaderPassName(index, m_ShaderTagIdList[i]);
						index++;
					}
				}

				if (DrawObjectCategoryInfo.IsVisible(DrawObjectCategory.Others3d))
				{
					drawingSettings.SetShaderPassName(index, m_UnlitShaderTagId);
					index++;
				}

				if (index > 0)
					context.DrawRenderers(renderingData.cullResults, ref drawingSettings, ref m_FilteringSettings, ref m_RenderStateBlock);
				drawingSettings = CreateDrawingSettings(m_DefaultShaderTagId, ref renderingData, SortingCriteria.CommonTransparent);
				index = DrawObjectCategoryInfo.IsVisible(DrawObjectCategory.Others3d) ? 1 : 0;
				for (int j = 0; j < m_NoOverrideStateShaderTagIdList.Count; j++)
				{
					int category = j + DrawObjectCategoryInfo.GetNoOverrideStateIndexBegin();
					if ((category != 4 || !m_MixedResolutionEnabled) && DrawObjectCategoryInfo.IsVisible((DrawObjectCategory)category))
					{
						drawingSettings.SetShaderPassName(index, m_NoOverrideStateShaderTagIdList[j]);
						index++;
					}
				}

				if (index > 0)
					context.DrawRenderers(renderingData.cullResults, ref drawingSettings, ref m_FilteringSettings);
			}

			context.ExecuteCommandBuffer(cmd);
			CommandBufferPool.Release(cmd);
		}
	}
}
