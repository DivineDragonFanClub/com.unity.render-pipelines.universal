using System;
using System.Collections.Generic;

namespace UnityEngine.Rendering.Universal.Internal
{
	public class DepthOnlyPass : ScriptableRenderPass
	{
		private int kDepthBufferBits = 32;
		private RenderTargetHandle depthAttachmentHandle { get; set; }
		internal RenderTextureDescriptor descriptor { get; private set; }

		private FilteringSettings m_FilteringSettings;
		private ShaderTagId m_ShaderTagId = new ShaderTagId("DepthOnly");
		private List<ShaderTagId> m_ShaderTagIdList = new List<ShaderTagId>();
		public DepthOnlyPass(RenderPassEvent evt, RenderQueueRange renderQueueRange, LayerMask layerMask)
		{
			profilingSampler = new ProfilingSampler("DepthOnlyPass");
			m_FilteringSettings = new FilteringSettings(renderQueueRange, layerMask);
			renderPassEvent = evt;
			m_ShaderTagIdList.Add(new ShaderTagId("MapDepth"));
			m_ShaderTagIdList.Add(new ShaderTagId("GrassDepth"));
			m_ShaderTagIdList.Add(new ShaderTagId("MapLeafDepth"));
			m_ShaderTagIdList.Add(new ShaderTagId("CharaDepth"));
			m_ShaderTagIdList.Add(new ShaderTagId("MapCustomDepth"));
		}

		public void Setup(RenderTextureDescriptor baseDescriptor, RenderTargetHandle depthAttachmentHandle)
		{
			this.depthAttachmentHandle = depthAttachmentHandle;
			baseDescriptor.colorFormat = RenderTextureFormat.Depth;
			baseDescriptor.depthBufferBits = kDepthBufferBits;
			baseDescriptor.msaaSamples = 1;
			descriptor = baseDescriptor;
		}

		public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
		{
			cmd.GetTemporaryRT(depthAttachmentHandle.id, descriptor, FilterMode.Point);
			ConfigureTarget(new RenderTargetIdentifier(depthAttachmentHandle.Identifier(), 0, CubemapFace.Unknown, -1));
			ConfigureClear(ClearFlag.All, Color.black);
		}

		public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
		{
											CommandBuffer cmd = CommandBufferPool.Get();
											using (new ProfilingScope(cmd, ProfilingSampler.Get(URPProfileId.DepthPrepass)))
											{
												context.ExecuteCommandBuffer(cmd);
												cmd.Clear();

												var sortFlags = renderingData.cameraData.defaultOpaqueSortFlags;
												var drawSettings = CreateDrawingSettings(m_ShaderTagId, ref renderingData, sortFlags);
												drawSettings.perObjectData = PerObjectData.None;
			for (int i = 0; i < m_ShaderTagIdList.Count; ++i)
			{
				drawSettings.SetShaderPassName(i + 1, m_ShaderTagIdList[i]);
			}

												context.DrawRenderers(renderingData.cullResults, ref drawSettings, ref m_FilteringSettings);

											}
											context.ExecuteCommandBuffer(cmd);
											CommandBufferPool.Release(cmd);
		}

		public override void OnCameraCleanup(CommandBuffer cmd)
		{
			if (cmd == null)
				throw new ArgumentNullException("cmd");
			if (depthAttachmentHandle != RenderTargetHandle.CameraTarget)
			{
				cmd.ReleaseTemporaryRT(depthAttachmentHandle.id);
				depthAttachmentHandle = RenderTargetHandle.CameraTarget;
			}
		}
	}
}
