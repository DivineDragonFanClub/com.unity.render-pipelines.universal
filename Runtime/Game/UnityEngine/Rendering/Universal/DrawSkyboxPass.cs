namespace UnityEngine.Rendering.Universal
{
	public class DrawSkyboxPass : ScriptableRenderPass
	{
		public DrawSkyboxPass(RenderPassEvent evt)
		{
			profilingSampler = new ProfilingSampler(nameof(DrawSkyboxPass));
			renderPassEvent = evt;
		}

		public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
		{
			if (renderingData.cameraData.xr.enabled)
			{
				if (renderingData.cameraData.xr.singlePassEnabled)
				{
					renderingData.cameraData.camera.SetStereoProjectionMatrix(Camera.StereoscopicEye.Left, renderingData.cameraData.GetProjectionMatrix(0));
					renderingData.cameraData.camera.SetStereoViewMatrix(Camera.StereoscopicEye.Left, renderingData.cameraData.GetViewMatrix(0));
					renderingData.cameraData.camera.SetStereoProjectionMatrix(Camera.StereoscopicEye.Right, renderingData.cameraData.GetProjectionMatrix(1));
					renderingData.cameraData.camera.SetStereoViewMatrix(Camera.StereoscopicEye.Right, renderingData.cameraData.GetViewMatrix(1));
					CommandBuffer cmd = CommandBufferPool.Get();
					cmd.SetSinglePassStereo(SystemInfo.supportsMultiview ? SinglePassStereoMode.Multiview : SinglePassStereoMode.Instancing);
					context.ExecuteCommandBuffer(cmd);
					cmd.Clear();
					context.DrawSkybox(renderingData.cameraData.camera);
					cmd.SetSinglePassStereo(SinglePassStereoMode.None);
					context.ExecuteCommandBuffer(cmd);
					CommandBufferPool.Release(cmd);
					renderingData.cameraData.camera.ResetStereoProjectionMatrices();
					renderingData.cameraData.camera.ResetStereoViewMatrices();
				}
				else
				{
					renderingData.cameraData.camera.projectionMatrix = renderingData.cameraData.GetProjectionMatrix(0);
					renderingData.cameraData.camera.worldToCameraMatrix = renderingData.cameraData.GetViewMatrix(0);
					context.DrawSkybox(renderingData.cameraData.camera);
					context.Submit();
					renderingData.cameraData.camera.ResetProjectionMatrix();
					renderingData.cameraData.camera.ResetWorldToCameraMatrix();
				}
			}
			else
			{
				context.DrawSkybox(renderingData.cameraData.camera);
			}
		}
	}
}
