namespace UnityEngine.Rendering.Universal.Internal
{
	internal class DeferredPass : ScriptableRenderPass
	{
		private DeferredLights m_DeferredLights;
		public DeferredPass(RenderPassEvent evt, DeferredLights deferredLights)
		{
			profilingSampler = new ProfilingSampler("DeferredPass");
			m_DeferredLights = deferredLights;
			renderPassEvent = evt;
		}

		public override void Configure(CommandBuffer cmd, RenderTextureDescriptor cameraTextureDescripor)
		{
			RenderTargetIdentifier lightingAttachmentId = m_DeferredLights.GbufferAttachmentIdentifiers[m_DeferredLights.GBufferLightingIndex];
			RenderTargetIdentifier depthAttachmentId = m_DeferredLights.DepthAttachmentIdentifier;

			ConfigureTarget(lightingAttachmentId, depthAttachmentId);
		}

		public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
		{
			m_DeferredLights.ExecuteDeferredPass(context, ref renderingData);
		}

		public override void OnCameraCleanup(CommandBuffer cmd)
		{
			m_DeferredLights.OnCameraCleanup(cmd);
		}
	}
}
