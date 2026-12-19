namespace UnityEngine.Rendering.Universal
{
	internal class SceneViewDepthCopyPass : ScriptableRenderPass
	{
		private RenderTargetHandle source { get; set; }

		private Material m_CopyDepthMaterial;
		private const string m_ProfilerTag = "Copy Depth for Scene View";
		private static readonly ProfilingSampler m_ProfilingSampler = new ProfilingSampler(m_ProfilerTag);
		public SceneViewDepthCopyPass(RenderPassEvent evt, Material copyDepthMaterial)
		{
			base.profilingSampler = new ProfilingSampler("SceneViewDepthCopyPass");
			m_CopyDepthMaterial = copyDepthMaterial;
			base.renderPassEvent = evt;
		}

		public void Setup(RenderTargetHandle source)
		{
			this.source = source;
		}

		public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
		{
			if (m_CopyDepthMaterial == null)
			{
				Debug.LogErrorFormat("Missing {0}. {1} render pass will not execute. Check for missing reference in the renderer resources.", m_CopyDepthMaterial, GetType().Name);
				return;
			}

			CommandBuffer cmd = CommandBufferPool.Get();
			using (new ProfilingScope(cmd, m_ProfilingSampler))
			{
				CoreUtils.SetRenderTarget(cmd, BuiltinRenderTextureType.CameraTarget, ClearFlag.None);
				cmd.SetGlobalTexture("_CameraDepthAttachment", source.Identifier());
				cmd.EnableShaderKeyword(ShaderKeywordStrings.DepthNoMsaa);
				cmd.DisableShaderKeyword(ShaderKeywordStrings.DepthMsaa2);
				cmd.DisableShaderKeyword(ShaderKeywordStrings.DepthMsaa4);
				cmd.DisableShaderKeyword(ShaderKeywordStrings.DepthMsaa8);
				ref CameraData cameraData = ref renderingData.cameraData;
				float flipSign = (cameraData.IsCameraProjectionMatrixFlipped()) ? -1.0f : 1.0f;
				Vector4 scaleBiasRt = (flipSign < 0.0f)
					? new Vector4(flipSign, 1.0f, -1.0f, 1.0f)
					: new Vector4(flipSign, 0.0f, 1.0f, 1.0f);
				cmd.SetGlobalVector(ShaderPropertyId.scaleBiasRt, scaleBiasRt);

				cmd.DrawMesh(RenderingUtils.fullscreenMesh, Matrix4x4.identity, m_CopyDepthMaterial);
			}

			context.ExecuteCommandBuffer(cmd);
			CommandBufferPool.Release(cmd);
		}
	}
}
