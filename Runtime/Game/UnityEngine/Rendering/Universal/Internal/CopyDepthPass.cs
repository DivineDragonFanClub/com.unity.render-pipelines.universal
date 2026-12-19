using System;

namespace UnityEngine.Rendering.Universal.Internal
{
	public class CopyDepthPass : ScriptableRenderPass
	{
		private RenderTargetHandle source { get; set; }
		private RenderTargetHandle destination { get; set; }
		internal bool AllocateRT { get; set; }

		private Material m_CopyDepthMaterial;
		public CopyDepthPass(RenderPassEvent evt, Material copyDepthMaterial)
		{
			profilingSampler = new ProfilingSampler("CopyDepthPass");
			m_CopyDepthMaterial = copyDepthMaterial;
			AllocateRT = true;
			renderPassEvent = evt;
		}

		public void Setup(RenderTargetHandle source, RenderTargetHandle destination)
		{
			this.source = source;
			this.destination = destination;
			this.AllocateRT = AllocateRT && !destination.HasInternalRenderTargetId();
		}

		public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
		{
			var descriptor = renderingData.cameraData.cameraTargetDescriptor;
			descriptor.colorFormat = RenderTextureFormat.Depth;
			descriptor.depthBufferBits = 32;
			descriptor.msaaSamples = 1;
			if (this.AllocateRT)
			{
				cmd.GetTemporaryRT(destination.id, descriptor, FilterMode.Point);
			}

			ConfigureTarget(new RenderTargetIdentifier(destination.Identifier(), 0, CubemapFace.Unknown, -1));
			ConfigureClear(ClearFlag.Depth, Color.black);
		}

		public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
		{
			if (m_CopyDepthMaterial == null)
			{
				Debug.LogErrorFormat("Missing {0}. {1} render pass will not execute. Check for missing reference in the renderer resources.", m_CopyDepthMaterial, GetType().Name);
				return;
			}

			CommandBuffer cmd = CommandBufferPool.Get();
			using (new ProfilingScope(cmd, ProfilingSampler.Get(URPProfileId.CopyDepth)))
			{
				RenderTextureDescriptor descriptor = renderingData.cameraData.cameraTargetDescriptor;
				int cameraSamples = descriptor.msaaSamples;
				CameraData cameraData = renderingData.cameraData;
				switch (cameraSamples)
				{
					case 8:
						cmd.DisableShaderKeyword(ShaderKeywordStrings.DepthMsaa2);
						cmd.DisableShaderKeyword(ShaderKeywordStrings.DepthMsaa4);
						cmd.EnableShaderKeyword(ShaderKeywordStrings.DepthMsaa8);
						break;
					case 4:
						cmd.DisableShaderKeyword(ShaderKeywordStrings.DepthMsaa2);
						cmd.EnableShaderKeyword(ShaderKeywordStrings.DepthMsaa4);
						cmd.DisableShaderKeyword(ShaderKeywordStrings.DepthMsaa8);
						break;
					case 2:
						cmd.EnableShaderKeyword(ShaderKeywordStrings.DepthMsaa2);
						cmd.DisableShaderKeyword(ShaderKeywordStrings.DepthMsaa4);
						cmd.DisableShaderKeyword(ShaderKeywordStrings.DepthMsaa8);
						break;
					default:
						cmd.DisableShaderKeyword(ShaderKeywordStrings.DepthMsaa2);
						cmd.DisableShaderKeyword(ShaderKeywordStrings.DepthMsaa4);
						cmd.DisableShaderKeyword(ShaderKeywordStrings.DepthMsaa8);
						break;
				}

				cmd.SetGlobalTexture("_CameraDepthAttachment", source.Identifier());
				if (renderingData.cameraData.xr.enabled)
				{
					bool isRenderToBackBufferTarget = destination.Identifier() == cameraData.xr.renderTarget && !cameraData.xr.renderTargetIsRenderTexture;
					bool yflip = isRenderToBackBufferTarget && SystemInfo.graphicsUVStartsAtTop;
					float flipSign = (yflip) ? -1.0f : 1.0f;
					Vector4 scaleBiasRt = (flipSign < 0.0f) ? new Vector4(flipSign, 1.0f, -1.0f, 1.0f) : new Vector4(flipSign, 0.0f, 1.0f, 1.0f);
					cmd.SetGlobalVector(ShaderPropertyId.scaleBiasRt, scaleBiasRt);
					cmd.DrawProcedural(Matrix4x4.identity, m_CopyDepthMaterial, 0, MeshTopology.Quads, 4);
				}
				else
				{
					float flipSign = (cameraData.IsCameraProjectionMatrixFlipped()) ? -1.0f : 1.0f;
					Vector4 scaleBiasRt = (flipSign < 0.0f) ? new Vector4(flipSign, 1.0f, -1.0f, 1.0f) : new Vector4(flipSign, 0.0f, 1.0f, 1.0f);
					cmd.SetGlobalVector(ShaderPropertyId.scaleBiasRt, scaleBiasRt);
					cmd.DrawMesh(RenderingUtils.fullscreenMesh, Matrix4x4.identity, m_CopyDepthMaterial);
				}
			}

			context.ExecuteCommandBuffer(cmd);
			CommandBufferPool.Release(cmd);
		}

		public override void OnCameraCleanup(CommandBuffer cmd)
		{
			if (cmd == null)
				throw new ArgumentNullException("cmd");
			if (this.AllocateRT)
				cmd.ReleaseTemporaryRT(destination.id);
			destination = RenderTargetHandle.CameraTarget;
		}
	}
}
