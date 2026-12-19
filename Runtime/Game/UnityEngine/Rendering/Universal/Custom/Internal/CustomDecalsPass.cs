namespace UnityEngine.Rendering.Universal.Custom.Internal
{
	public sealed class CustomDecalsPass : ScriptableRenderPass
	{
		private const string m_ProfilerTag = "Custom Decals";
		private ProfilingSampler m_ProfilingSampler = new ProfilingSampler("Custom Decals");
		private RenderTargetHandle m_DecalShadowHandle;
		private RenderTargetHandle m_DepthHandle;
		private FilteringSettings m_FilteringSettings;
		private ShaderTagId m_DecalShaderTagId = new ShaderTagId("Decal");
		private int m_ScaleBiasId = Shader.PropertyToID("_ScaleBiasRT");
		private Material m_CopyDepthMaterial;
		public RenderTargetHandle preColorAttachment { get; set; }
		public RenderTargetHandle preDepthAttachment { get; set; }
		public RenderTargetIdentifier srcDepth { get; set; }

		private bool m_IsOcclusionCasterEnabled = true;
		private float m_OcclusionStrength = 1f;
		private float m_OcclusionBlackToAlbedo = 1f;
		public CustomDecalsPass(RenderPassEvent evt, LayerMask layerMask, Material copyDepthMaterial)
		{
			m_CopyDepthMaterial = copyDepthMaterial;
			m_FilteringSettings = new FilteringSettings(RenderQueueRange.opaque, layerMask);
			renderPassEvent = evt;
			m_DecalShadowHandle.Init("_DecalOcclusionBuffer");
			m_DepthHandle.Init("_DepthBuffer");
		}

		public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
		{
			CommandBuffer cmd = CommandBufferPool.Get();
			using (new ProfilingScope(cmd, m_ProfilingSampler))
			{
				context.ExecuteCommandBuffer(cmd);
				cmd.Clear();
				int width = renderingData.cameraData.pixelWidth;
				int height = renderingData.cameraData.pixelHeight;
				if (!Mathf.Approximately(renderingData.cameraData.renderScale, 1.0f) && renderingData.cameraData.targetTexture == null)
				{
					width = (int)(renderingData.cameraData.renderScale * (float)width);
					height = (int)(renderingData.cameraData.renderScale * (float)height);
				}

				cmd.GetTemporaryRT(m_DecalShadowHandle.id, width, height, 0, FilterMode.Bilinear, RenderTextureFormat.R8, RenderTextureReadWrite.Linear);
				cmd.GetTemporaryRT(m_DepthHandle.id, width, height, 32, FilterMode.Point, RenderTextureFormat.Depth, RenderTextureReadWrite.Linear);
				if (!m_IsOcclusionCasterEnabled)
				{
					if (preDepthAttachment.id == -1)
					{
						cmd.SetRenderTarget(m_DecalShadowHandle.Identifier(), preColorAttachment.Identifier());
					}
					else
					{
						cmd.SetRenderTarget(m_DecalShadowHandle.Identifier(), preDepthAttachment.Identifier());
					}

					cmd.ClearRenderTarget(false, true, Color.white);
					context.ExecuteCommandBuffer(cmd);
					cmd.Clear();
				}
				else
				{
					cmd.SetRenderTarget(m_DepthHandle.Identifier());
					cmd.DisableShaderKeyword(ShaderKeywordStrings.DepthMsaa2);
					cmd.DisableShaderKeyword(ShaderKeywordStrings.DepthMsaa4);
					cmd.DisableShaderKeyword(ShaderKeywordStrings.DepthMsaa8);
					cmd.SetGlobalTexture("_CameraDepthAttachment", srcDepth);
					float flipSign = (renderingData.cameraData.IsCameraProjectionMatrixFlipped()) ? -1.0f : 1.0f;
					Vector4 scaleBias = (flipSign < 0.0f) ? new Vector4(flipSign, 1.0f, -1.0f, 1.0f) : new Vector4(flipSign, 0.0f, 1.0f, 1.0f);
					cmd.SetGlobalVector(m_ScaleBiasId, scaleBias);
					cmd.DrawMesh(RenderingUtils.fullscreenMesh, Matrix4x4.identity, m_CopyDepthMaterial);
					context.ExecuteCommandBuffer(cmd);
					cmd.Clear();
					cmd.SetGlobalTexture("__Depth", m_DepthHandle.Identifier());
					if (preDepthAttachment.id == -1)
					{
						cmd.SetRenderTarget(m_DecalShadowHandle.Identifier(), preColorAttachment.Identifier());
					}
					else
					{
						cmd.SetRenderTarget(m_DecalShadowHandle.Identifier(), preDepthAttachment.Identifier());
					}

					cmd.ClearRenderTarget(false, true, Color.white);
					context.ExecuteCommandBuffer(cmd);
					cmd.Clear();
					DrawingSettings drawingSettings = CreateDrawingSettings(m_DecalShaderTagId, ref renderingData, SortingCriteria.CommonOpaque);
					context.DrawRenderers(renderingData.cullResults, ref drawingSettings, ref m_FilteringSettings);
				}

				cmd.SetGlobalTexture("_DecalOcclusionBuffer", m_DecalShadowHandle.Identifier());
				cmd.SetGlobalVector("__DecalOcclusionParams", new Vector4(m_OcclusionBlackToAlbedo, m_OcclusionStrength, 0f, 0f));
				if (preDepthAttachment.id == -1)
				{
					cmd.SetRenderTarget(preColorAttachment.Identifier());
				}
				else
				{
					cmd.SetRenderTarget(preColorAttachment.Identifier(), preDepthAttachment.Identifier());
				}
			}

			context.ExecuteCommandBuffer(cmd);
			CommandBufferPool.Release(cmd);
		}

		public override void OnCameraCleanup(CommandBuffer cmd)
		{
			if (cmd == null)
				throw new System.ArgumentNullException("cmd");
			cmd.ReleaseTemporaryRT(m_DecalShadowHandle.id);
			cmd.ReleaseTemporaryRT(m_DepthHandle.id);
		}

		public void SetOcclusionParams(DecalOcclusionParams p)
		{
			m_IsOcclusionCasterEnabled = p.isOcclusionCasterEnabled;
			m_OcclusionStrength = p.strength;
			m_OcclusionBlackToAlbedo = p.blackToAlbedo;
		}
	}
}
