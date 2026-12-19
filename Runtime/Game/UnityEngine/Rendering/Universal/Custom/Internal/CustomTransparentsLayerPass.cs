namespace UnityEngine.Rendering.Universal.Custom.Internal
{
	public sealed class CustomTransparentsLayerPass : ScriptableRenderPass
	{
		private FilteringSettings m_FilteringSettings;
		private ShaderTagId m_ShaderTagId;
		private string m_ProfilerTag;
		private ProfilingSampler m_ProfilingSampler;
		private static readonly int s_DrawObjectPassDataPropID = Shader.PropertyToID("_DrawObjectPassData");
		private Vector4 m_DrawObjectPassData = new Vector4(0f, 0f, 0f, 0f);
		public CustomTransparentsLayerPass(string profilerTag, string shaderTag, RenderPassEvent evt, RenderQueueRange renderQueueRange, LayerMask layerMask)
		{
			m_ProfilerTag = profilerTag;
			m_ProfilingSampler = new ProfilingSampler(profilerTag);
			m_ShaderTagId = new ShaderTagId(shaderTag);
			renderPassEvent = evt;
			m_FilteringSettings = new FilteringSettings(renderQueueRange, layerMask);
		}

		public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
		{
			CommandBuffer cmd = CommandBufferPool.Get();
			using (new ProfilingScope(cmd, m_ProfilingSampler))
			{
				if (DrawObjectCategoryInfo.IsVisible(DrawObjectCategory.Others3d))
				{
					cmd.SetGlobalVector(s_DrawObjectPassDataPropID, m_DrawObjectPassData);
					context.ExecuteCommandBuffer(cmd);
					cmd.Clear();
					DrawingSettings drawingSettings = CreateDrawingSettings(m_ShaderTagId, ref renderingData, SortingCriteria.CommonTransparent);
					context.DrawRenderers(renderingData.cullResults, ref drawingSettings, ref m_FilteringSettings);
				}
			}

			context.ExecuteCommandBuffer(cmd);
			CommandBufferPool.Release(cmd);
		}
	}
}
