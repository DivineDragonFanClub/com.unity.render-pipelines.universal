namespace UnityEngine.Rendering.Universal.Custom.Internal
{
	public sealed class CustomMixedResolutionPass : ScriptableRenderPass
	{
		public enum DownsampleType
		{
			Average,
			MinMax
		}

		public enum CompositeType
		{
			Bilinear,
			Bilateral4x,
			Bilateral2x
		}

		private const string m_ProfilerTag = "Custom Mixed Resolution";
		private ProfilingSampler m_ProfilingSampler = new ProfilingSampler(m_ProfilerTag);
		private RenderTargetHandle m_HalfColorHandle;
		private RenderTargetHandle m_HalfDepthHandle;
		private RenderTargetHandle m_EffectSoftParticleDepthHandle;
		private RenderTargetHandle m_EdgeHandle;
		private Material m_CopyDepthMaterial;
		private Material m_CompositeMaterial;
		private Mesh m_FullScreenTriangle;
		private FilteringSettings m_FilteringSettings;
		private ShaderTagId m_EffectTagId = new ShaderTagId("EffectForward");
		private RenderStateBlock m_MixedRenderState;
		public DownsampleType downsampleType { get; set; }
		public CompositeType compositeType { get; set; }
		public bool mixHalfAndFull { get; set; }
		public RenderTargetIdentifier srcDepth { get; set; }

		public CustomMixedResolutionPass(RenderPassEvent evt, LayerMask layerMask, Material copyDepthMaterial, Material compositeMaterial)
		{
			m_FilteringSettings = new FilteringSettings(RenderQueueRange.transparent, layerMask);
			base.renderPassEvent = evt;
			m_HalfColorHandle.Init("_HalfColorBuffer");
			m_HalfDepthHandle.Init("_HalfDepthBuffer");
			m_EffectSoftParticleDepthHandle.Init("_EffectSoftParticleDepth");
			m_EdgeHandle.Init("_EdgeBuffer");
			m_CopyDepthMaterial = copyDepthMaterial;
			m_CompositeMaterial = compositeMaterial;
			m_FullScreenTriangle = new Mesh();
			m_FullScreenTriangle.name = "Full screen Triangle";
			m_FullScreenTriangle.SetVertices(new Vector3[3]
			{
				new Vector3(-1f, -1f, 0f),
				new Vector3(-1f, 3f, 0f),
				new Vector3(3f, -1f, 0f)
			});
			m_FullScreenTriangle.SetIndices(new int[3] { 0, 1, 2 }, MeshTopology.Triangles, 0, false);
			m_FullScreenTriangle.UploadMeshData(true);
			m_MixedRenderState = new RenderStateBlock(RenderStateMask.Stencil);
			StencilState stencilState = StencilState.defaultValue;
			stencilState.enabled = false;
			stencilState.SetCompareFunction(CompareFunction.Disabled);
			m_MixedRenderState.stencilReference = 128;
			m_MixedRenderState.stencilState = stencilState;
		}

		public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
		{
			CommandBuffer cmd = CommandBufferPool.Get();
			using (new ProfilingScope(cmd, m_ProfilingSampler))
			{
				context.ExecuteCommandBuffer(cmd);
				cmd.Clear();

				int width;
				int height;
				if (Mathf.Approximately(renderingData.cameraData.renderScale, 1f))
				{
					width = renderingData.cameraData.pixelWidth / 2;
					height = renderingData.cameraData.pixelHeight / 2;
				}
				else
				{
					float scaledWidth = renderingData.cameraData.pixelWidth;
					float scaledHeight = renderingData.cameraData.pixelHeight;
					if (renderingData.cameraData.targetTexture == null)
					{
						scaledWidth *= renderingData.cameraData.renderScale;
						scaledHeight *= renderingData.cameraData.renderScale;
					}
					width = (int)(scaledWidth * 0.5f);
					height = (int)(scaledHeight * 0.5f);
				}

				cmd.GetTemporaryRT(m_HalfColorHandle.id, width, height, 0, FilterMode.Bilinear, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
				cmd.GetTemporaryRT(m_HalfDepthHandle.id, width, height, 32, FilterMode.Point, RenderTextureFormat.Depth, RenderTextureReadWrite.Linear);
				cmd.GetTemporaryRT(m_EffectSoftParticleDepthHandle.id, width, height, 32, FilterMode.Point, RenderTextureFormat.Depth, RenderTextureReadWrite.Linear);

				m_CopyDepthMaterial.shaderKeywords = null;
				if (downsampleType == DownsampleType.MinMax)
					m_CopyDepthMaterial.EnableKeyword("__MINMAX_DOWNSAMPLE");
				cmd.SetGlobalTexture("_CameraDepthAttachment", srcDepth);
				cmd.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.identity);
				cmd.SetRenderTarget(m_EffectSoftParticleDepthHandle.Identifier());
				cmd.ClearRenderTarget(true, false, Color.black);
				cmd.DrawMesh(RenderingUtils.fullscreenMesh, Matrix4x4.identity, m_CopyDepthMaterial);
				cmd.SetGlobalTexture("_EffectSoftParticleDepth", m_EffectSoftParticleDepthHandle.id);
				cmd.SetRenderTarget(m_HalfDepthHandle.Identifier());
				cmd.ClearRenderTarget(true, false, Color.black);
				cmd.DrawMesh(RenderingUtils.fullscreenMesh, Matrix4x4.identity, m_CopyDepthMaterial);
				cmd.SetViewProjectionMatrices(renderingData.cameraData.camera.worldToCameraMatrix, renderingData.cameraData.camera.projectionMatrix);

				cmd.SetRenderTarget(m_HalfColorHandle.Identifier(), m_HalfDepthHandle.Identifier());
				cmd.ClearRenderTarget(false, true, Color.black);
				context.ExecuteCommandBuffer(cmd);
				cmd.Clear();

				DrawingSettings drawingSettings = CreateDrawingSettings(m_EffectTagId, ref renderingData, (SortingCriteria)23);
				if (DrawObjectCategoryInfo.IsVisible(DrawObjectCategory.Effect))
					context.DrawRenderers(renderingData.cullResults, ref drawingSettings, ref m_FilteringSettings);

				if (mixHalfAndFull)
				{
					m_CompositeMaterial.shaderKeywords = null;
					cmd.GetTemporaryRT(m_EdgeHandle.id, width, height, 0, FilterMode.Bilinear, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
					cmd.Blit(m_HalfColorHandle.id, m_EdgeHandle.id, m_CompositeMaterial, 1);
					context.ExecuteCommandBuffer(cmd);
					cmd.Clear();
				}

				m_CompositeMaterial.shaderKeywords = null;
				if (compositeType == CompositeType.Bilateral4x)
					m_CompositeMaterial.EnableKeyword("__BILATERAL_4X");
				else if (compositeType == CompositeType.Bilateral2x)
					m_CompositeMaterial.EnableKeyword("__BILATERAL_2X");
				if (mixHalfAndFull)
				{
					cmd.SetGlobalTexture("_EdgeTexture", m_EdgeHandle.id);
					m_CompositeMaterial.EnableKeyword("__MIX_HALF_AND_FULL");
				}
				cmd.SetGlobalTexture("__HighDepthTexture", srcDepth);
				cmd.SetGlobalTexture("__LowDepthTexture", m_HalfDepthHandle.id);
				cmd.Blit(m_HalfColorHandle.id, colorAttachment, m_CompositeMaterial, 0);
				context.ExecuteCommandBuffer(cmd);
				cmd.Clear();

				cmd.SetRenderTarget(colorAttachment, depthAttachment);
				if (mixHalfAndFull)
				{
					cmd.SetGlobalTexture("_EdgeTexture", m_EdgeHandle.id);
					cmd.DrawMesh(m_FullScreenTriangle, Matrix4x4.identity, m_CompositeMaterial, 0, 2);
					context.ExecuteCommandBuffer(cmd);
					cmd.Clear();
					if (DrawObjectCategoryInfo.IsVisible(DrawObjectCategory.Effect))
					{
						drawingSettings = CreateDrawingSettings(m_EffectTagId, ref renderingData, (SortingCriteria)23);
						context.DrawRenderers(renderingData.cullResults, ref drawingSettings, ref m_FilteringSettings, ref m_MixedRenderState);
					}
					cmd.ReleaseTemporaryRT(m_EdgeHandle.id);
				}

				cmd.ReleaseTemporaryRT(m_HalfColorHandle.id);
				cmd.ReleaseTemporaryRT(m_HalfDepthHandle.id);
				cmd.ReleaseTemporaryRT(m_EffectSoftParticleDepthHandle.id);
			}
			context.ExecuteCommandBuffer(cmd);
			CommandBufferPool.Release(cmd);
		}
	}
}
