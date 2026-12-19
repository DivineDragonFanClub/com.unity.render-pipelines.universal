using System;

namespace UnityEngine.Rendering.Universal.Internal
{
	internal class TileDepthRangePass : ScriptableRenderPass
	{
		private DeferredLights m_DeferredLights;
		private int m_PassIndex;
		public TileDepthRangePass(RenderPassEvent evt, DeferredLights deferredLights, int passIndex)
		{
			profilingSampler = new ProfilingSampler("TileDepthRangePass");
			m_DeferredLights = deferredLights;
			renderPassEvent = evt;
			m_PassIndex = passIndex;
		}

		public override void Configure(CommandBuffer cmd, RenderTextureDescriptor cameraTextureDescriptor)
		{
			RenderTargetHandle outputTex;
			RenderTextureDescriptor desc;

			if (m_PassIndex == 0 && m_DeferredLights.HasTileDepthRangeExtraPass())
			{
				int depthInfoWidth = (m_DeferredLights.RenderWidth + 1) >> 1;
				int depthInfoHeight = (m_DeferredLights.RenderHeight + 1) >> 1;

				outputTex = m_DeferredLights.DepthInfoTexture;
				desc = new RenderTextureDescriptor(depthInfoWidth, depthInfoHeight, UnityEngine.Experimental.Rendering.GraphicsFormat.R32_UInt, 0);
			}
			else
			{
				int tileDepthRangeWidth = m_DeferredLights.GetTiler(0).TileXCount;
				int tileDepthRangeHeight = m_DeferredLights.GetTiler(0).TileYCount;

				outputTex = m_DeferredLights.TileDepthInfoTexture;
				desc = new RenderTextureDescriptor(tileDepthRangeWidth, tileDepthRangeHeight, UnityEngine.Experimental.Rendering.GraphicsFormat.R32_UInt, 0);
			}
			cmd.GetTemporaryRT(outputTex.id, desc, FilterMode.Point);
			base.ConfigureTarget(outputTex.Identifier());
		}

		public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
		{
			if (m_PassIndex == 0)
				m_DeferredLights.ExecuteTileDepthInfoPass(context, ref renderingData);
			else
				m_DeferredLights.ExecuteDownsampleBitmaskPass(context, ref renderingData);
		}

		public override void OnCameraCleanup(CommandBuffer cmd)
		{
			if (cmd == null)
				throw new ArgumentNullException("cmd");
			cmd.ReleaseTemporaryRT(m_DeferredLights.TileDepthInfoTexture.id);
			m_DeferredLights.TileDepthInfoTexture = RenderTargetHandle.CameraTarget;
		}
	}
}
