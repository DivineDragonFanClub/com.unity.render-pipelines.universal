namespace UnityEngine.Rendering.Universal.Custom.Internal
{
	public sealed class CustomSpecialReflectionPass : ScriptableRenderPass
	{
		private FilteringSettings m_FilteringSettings;
		private ShaderTagId m_ShaderTagId;
		private ProfilingSampler m_ProfilingSampler;
		private static readonly int s_DrawObjectPassDataPropID = Shader.PropertyToID("_DrawObjectPassData");
		private bool m_CustomViewport;
		private Rect m_CustomViewportRect = new Rect(0f, 0f, 1920f, 1080f);
		private Rect m_OriginalViewportRect = new Rect(0f, 0f, 1920f, 1080f);
		public CustomSpecialReflectionPass(string profilerTag, RenderPassEvent evt, RenderQueueRange renderQueueRange, LayerMask layerMask)
		{
			m_ProfilingSampler = new ProfilingSampler(profilerTag);
			m_ShaderTagId = new ShaderTagId("SpecialReflection");
			renderPassEvent = evt;
			m_FilteringSettings = new FilteringSettings(renderQueueRange, layerMask);
		}

		public void EnableCustomViewport(float originalW, float originalH, float customW, float customH)
		{
			m_CustomViewport = true;
			m_OriginalViewportRect.width = originalW;
			m_OriginalViewportRect.height = originalH;
			m_CustomViewportRect.width = customW;
			m_CustomViewportRect.height = customH;
		}

		public void DisableCustomViewport()
		{
			m_CustomViewport = false;
		}

		public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
		{
			CommandBuffer cmd = CommandBufferPool.Get();
			using (new ProfilingScope(cmd, m_ProfilingSampler))
			{
				if (m_CustomViewport)
				{
					cmd.SetViewport(m_CustomViewportRect);
				}

				Vector4 drawObjectPassData = new Vector4(0.0f, 0.0f, 0.0f, 1.0f);
				drawObjectPassData.y = UniversalRenderPipeline.asset.lutPatternV;
				cmd.SetGlobalVector(s_DrawObjectPassDataPropID, drawObjectPassData);
				context.ExecuteCommandBuffer(cmd);
				cmd.Clear();
				DrawingSettings drawingSettings = CreateDrawingSettings(m_ShaderTagId, ref renderingData, SortingCriteria.CommonOpaque);
				context.DrawRenderers(renderingData.cullResults, ref drawingSettings, ref m_FilteringSettings);
				if (m_CustomViewport)
				{
					cmd.SetViewport(m_OriginalViewportRect);
				}
			}

			context.ExecuteCommandBuffer(cmd);
			CommandBufferPool.Release(cmd);
		}
	}
}
