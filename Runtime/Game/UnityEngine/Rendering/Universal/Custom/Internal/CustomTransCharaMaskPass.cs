namespace UnityEngine.Rendering.Universal.Custom.Internal
{
	public sealed class CustomTransCharaMaskPass : ScriptableRenderPass
	{
		private const string m_ProfilerTag = "Custom TransCharaMask Pass";
		private ProfilingSampler m_ProfilingSampler = new ProfilingSampler(m_ProfilerTag);
		private FilteringSettings m_FilteringSettings;
		private ShaderTagId m_ShaderTagId = new ShaderTagId("TransCharaMask");
		private RenderTargetHandle m_DepthDestination;
		public CustomTransCharaMaskPass(RenderPassEvent evt, LayerMask layerMask)
		{
			m_FilteringSettings = new FilteringSettings(RenderQueueRange.transparent, layerMask);
			base.renderPassEvent = evt;
		}

		public void Setup(RenderTargetHandle depthDestination)
		{
			m_DepthDestination = depthDestination;
		}

		public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
		{
			CommandBuffer cmd = CommandBufferPool.Get();
			using (new ProfilingScope(cmd, m_ProfilingSampler))
			{
				context.ExecuteCommandBuffer(cmd);
				cmd.Clear();
				cmd.SetRenderTarget(m_DepthDestination.Identifier());
				context.ExecuteCommandBuffer(cmd);
				cmd.Clear();
				DrawingSettings drawingSettings = CreateDrawingSettings(m_ShaderTagId, ref renderingData, SortingCriteria.OptimizeStateChanges);
				if (DrawObjectCategoryInfo.IsVisible(DrawObjectCategory.Chara))
				{
					context.DrawRenderers(renderingData.cullResults, ref drawingSettings, ref m_FilteringSettings);
				}
			}

			context.ExecuteCommandBuffer(cmd);
			CommandBufferPool.Release(cmd);
		}
	}
}
