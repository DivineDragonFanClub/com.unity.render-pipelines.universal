namespace UnityEngine.Rendering.Universal
{
	internal class CapturePass : ScriptableRenderPass
	{
		private RenderTargetHandle m_CameraColorHandle;
		private const string m_ProfilerTag = "Capture Pass";
		private static readonly ProfilingSampler m_ProfilingSampler = new ProfilingSampler(m_ProfilerTag);
		public CapturePass(RenderPassEvent evt)
		{
			profilingSampler = new ProfilingSampler("CapturePass");
			renderPassEvent = evt;
		}

		public void Setup(RenderTargetHandle colorHandle)
		{
			m_CameraColorHandle = colorHandle;
		}

		public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
		{
			CommandBuffer cmdBuf = CommandBufferPool.Get();
			using (new ProfilingScope(cmdBuf, m_ProfilingSampler))
			{
				var colorAttachmentIdentifier = m_CameraColorHandle.Identifier();
				var captureActions = renderingData.cameraData.captureActions;
				for (captureActions.Reset(); captureActions.MoveNext();)
					captureActions.Current(colorAttachmentIdentifier, cmdBuf);
			}

			context.ExecuteCommandBuffer(cmdBuf);
			CommandBufferPool.Release(cmdBuf);
		}
	}
}
