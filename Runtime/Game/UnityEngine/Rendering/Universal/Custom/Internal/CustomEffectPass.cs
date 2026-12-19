namespace UnityEngine.Rendering.Universal.Custom.Internal
{
	public sealed class CustomEffectPass : ScriptableRenderPass
	{
		private const string m_ProfilerTag = "Custom Effect Pass";
		private ProfilingSampler m_ProfilingSampler = new ProfilingSampler(m_ProfilerTag);
		private FilteringSettings m_FilteringSettings;
		private ShaderTagId m_EffectTagId = new ShaderTagId("EffectForward");
		private ShaderTagId m_EffectFullTagId = new ShaderTagId("EffectFullForward");
		private bool m_ShouldSetEffectDepth;
		private RenderTargetIdentifier m_EffectDepthId;
		public bool forceHalfEffectToDrawFull { get; set; }

		public CustomEffectPass(RenderPassEvent evt, LayerMask layerMask)
		{
			m_FilteringSettings = new FilteringSettings(RenderQueueRange.transparent, layerMask);
			renderPassEvent = evt;
		}

		public void SetEffectDepth(int id)
		{
			m_ShouldSetEffectDepth = true;
			m_EffectDepthId = id;
		}

		public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
		{
			CommandBuffer cmd = CommandBufferPool.Get();
			using (new ProfilingScope(cmd, m_ProfilingSampler))
			{
				if (m_ShouldSetEffectDepth)
				{
					cmd.SetGlobalTexture("_EffectSoftParticleDepth", m_EffectDepthId);
				}

				context.ExecuteCommandBuffer(cmd);
				cmd.Clear();
				DrawingSettings drawingSettings = CreateDrawingSettings(m_EffectTagId, ref renderingData, SortingCriteria.CommonTransparent);
				int index = DrawObjectCategoryInfo.IsVisible(DrawObjectCategory.Effect) ? (forceHalfEffectToDrawFull ? 1 : 0) : 0;
				if (DrawObjectCategoryInfo.IsVisible(DrawObjectCategory.Effect))
				{
					drawingSettings.SetShaderPassName(index, m_EffectFullTagId);
					context.DrawRenderers(renderingData.cullResults, ref drawingSettings, ref m_FilteringSettings);
				}
				else if (index == 1)
				{
					context.DrawRenderers(renderingData.cullResults, ref drawingSettings, ref m_FilteringSettings);
				}
			}

			context.ExecuteCommandBuffer(cmd);
			CommandBufferPool.Release(cmd);
		}
	}
}
