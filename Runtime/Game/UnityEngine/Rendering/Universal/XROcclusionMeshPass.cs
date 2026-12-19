namespace UnityEngine.Rendering.Universal
{
	public class XROcclusionMeshPass : ScriptableRenderPass
	{
		public XROcclusionMeshPass(RenderPassEvent evt)
		{
			profilingSampler = new ProfilingSampler(nameof(XROcclusionMeshPass));
			renderPassEvent = evt;
		}

		public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
		{
			if (!renderingData.cameraData.xr.enabled)
				return;

			CommandBuffer cmd = CommandBufferPool.Get();

			renderingData.cameraData.xr.RenderOcclusionMesh(cmd);

			context.ExecuteCommandBuffer(cmd);
			CommandBufferPool.Release(cmd);
		}
	}
}
