using System.Collections.Generic;

namespace UnityEngine.Rendering.Universal.Custom.Internal
{
	public sealed class CustomZPrePass : ScriptableRenderPass
	{
		private const string m_ProfilerTag = "Custom ZPre";
		private ProfilingSampler m_ProfilingSampler = new ProfilingSampler(m_ProfilerTag);
		private FilteringSettings m_OpaqueFilter;
		private FilteringSettings m_AlphaTestFilter;
		private ShaderTagId m_ShaderTagId = new ShaderTagId("DepthOnly");
		private List<ShaderTagId> m_ShaderTagIdList = new List<ShaderTagId>();
		private ShaderTagId m_MapCustomDepthShaderTagId;
		private ShaderTagId m_MapLeafDepthShaderTagId;
		private Material m_OverrideMaterial;
		private bool m_IsOverrideEnabled;
		private SortingCriteria m_SortingCriteria;
		public CustomZPrePass(RenderPassEvent evt, LayerMask layerMask, Material overrideMaterial)
		{
			RenderQueueRange renderQueueRange = RenderQueueRange.opaque;
			renderQueueRange.upperBound = 2449;
			m_OpaqueFilter = new FilteringSettings(renderQueueRange, layerMask);
			renderQueueRange.lowerBound = 2450;
			renderQueueRange.upperBound = 2500;
			m_AlphaTestFilter = new FilteringSettings(renderQueueRange, layerMask);
			m_ShaderTagIdList.Add(new ShaderTagId("MapDepth"));
			m_ShaderTagIdList.Add(new ShaderTagId("GrassDepth"));
			m_MapCustomDepthShaderTagId = new ShaderTagId("MapCustomDepth");
			m_MapLeafDepthShaderTagId = new ShaderTagId("MapLeafDepth");
			m_OverrideMaterial = overrideMaterial;
			m_SortingCriteria = SortingCriteria.CommonOpaque;
			renderPassEvent = evt;
		}

		public void SetOverrideEnabled(bool isEnabled)
		{
			m_IsOverrideEnabled = isEnabled;
		}

		public void SetSortingCriteria(ZPrepassSortingCriteria criteria)
		{
			switch ((int)criteria)
			{
				case 0:
					m_SortingCriteria = SortingCriteria.None;
					break;
				case 1:
					m_SortingCriteria = SortingCriteria.OptimizeStateChanges;
					break;
				case 2:
					m_SortingCriteria = SortingCriteria.CommonOpaque;
					break;
			}
		}

		public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
		{
			CommandBuffer cmd = CommandBufferPool.Get();
			using (new ProfilingScope(cmd, m_ProfilingSampler))
			{
				context.ExecuteCommandBuffer(cmd);
				cmd.Clear();
				SortingCriteria sortingCriteria = m_SortingCriteria;
				DrawingSettings drawingSettings = CreateDrawingSettings(m_ShaderTagId, ref renderingData, sortingCriteria);
				int index = SetupCommonDrawSettings(ref drawingSettings, DrawObjectCategoryInfo.IsVisible(DrawObjectCategory.Others3d) ? 1 : 0);
				bool customDepthSetupDone;
				if (!m_IsOverrideEnabled)
				{
					index = SetupCustomDepthDrawSettings(ref drawingSettings, index);
					customDepthSetupDone = true;
				}
				else
				{
					drawingSettings.overrideMaterial = m_OverrideMaterial;
					drawingSettings.overrideMaterialPassIndex = 0;
					customDepthSetupDone = false;
				}

				if (index > 0)
				{
					context.DrawRenderers(renderingData.cullResults, ref drawingSettings, ref m_OpaqueFilter);
				}

				if (m_IsOverrideEnabled)
				{
					DrawingSettings customDepthSettings = CreateDrawingSettings(m_ShaderTagId, ref renderingData, m_SortingCriteria);
					int customIndex = SetupCustomDepthDrawSettings(ref customDepthSettings, 0);
					if (customIndex > 0)
					{
						context.DrawRenderers(renderingData.cullResults, ref customDepthSettings, ref m_OpaqueFilter);
					}
				}

				drawingSettings.overrideMaterial = null;
				if (!customDepthSetupDone)
				{
					index = SetupCustomDepthDrawSettings(ref drawingSettings, index);
				}

				if (index > 0)
				{
					context.DrawRenderers(renderingData.cullResults, ref drawingSettings, ref m_AlphaTestFilter);
				}
			}

			context.ExecuteCommandBuffer(cmd);
			CommandBufferPool.Release(cmd);
		}

		private int SetupCommonDrawSettings(ref DrawingSettings drawSettings, int shaderPassIndex)
		{
			drawSettings.perObjectData = PerObjectData.None;
			for (int i = 0; i < m_ShaderTagIdList.Count; i++)
			{
				if (DrawObjectCategoryInfo.IsVisible((DrawObjectCategory)i))
				{
					drawSettings.SetShaderPassName(shaderPassIndex, m_ShaderTagIdList[i]);
					shaderPassIndex++;
				}
			}

			return shaderPassIndex;
		}

		private int SetupCustomDepthDrawSettings(ref DrawingSettings drawSettings, int shaderPassIndex)
		{
			drawSettings.perObjectData = PerObjectData.None;
			if (DrawObjectCategoryInfo.IsVisible(DrawObjectCategory.Map))
			{
				drawSettings.SetShaderPassName(shaderPassIndex, m_MapCustomDepthShaderTagId);
				shaderPassIndex++;
			}

			if (DrawObjectCategoryInfo.IsVisible(DrawObjectCategory.MapLeaf))
			{
				drawSettings.SetShaderPassName(shaderPassIndex, m_MapLeafDepthShaderTagId);
				shaderPassIndex++;
			}

			return shaderPassIndex;
		}
	}
}
