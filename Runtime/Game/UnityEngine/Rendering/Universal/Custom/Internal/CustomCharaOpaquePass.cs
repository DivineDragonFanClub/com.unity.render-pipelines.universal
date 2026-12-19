namespace UnityEngine.Rendering.Universal.Custom.Internal
{
	public sealed class CustomCharaOpaquePass : ScriptableRenderPass
	{
		private const string m_ProfilerTag = "Custom Opaques Chara";
		private const string m_ProfilerTag2 = "Custom Opaques Chara Outline";
		private const string m_ProfilerTag3 = "Custom Opaques Chara Silhouette";
		private const string m_ProfilerTag4 = "Custom Opaques Chara Depth";
		private ProfilingSampler m_ProfilingSampler = new ProfilingSampler(m_ProfilerTag);
		private ProfilingSampler m_ProfilingSampler2 = new ProfilingSampler(m_ProfilerTag2);
		private ProfilingSampler m_ProfilingSampler3 = new ProfilingSampler(m_ProfilerTag3);
		private ProfilingSampler m_ProfilingSampler4 = new ProfilingSampler(m_ProfilerTag4);
		private static readonly int s_DrawObjectPassDataPropID = Shader.PropertyToID("_DrawObjectPassData");
		private FilteringSettings m_FilteringSettings;
		private ShaderTagId m_BaseShaderTagId = new ShaderTagId("CharaForward");
		private ShaderTagId m_HairShaderTagId = new ShaderTagId("CharaHairForward");
		private ShaderTagId m_EyeShaderTagId = new ShaderTagId("CharaEyeForward");
		private ShaderTagId m_BrowShadowShaderTagId = new ShaderTagId("BrowShadow");
		private ShaderTagId m_OpaqueBlendShaderTagId = new ShaderTagId("CharaOpaqueBlend");
		private ShaderTagId m_OutlineShaderTagId = new ShaderTagId("Outline");
		private ShaderTagId m_SilhouetteShaderTagId = new ShaderTagId("CharaSilhouette");
		private ShaderTagId m_DepthOnlyShaderTagId = new ShaderTagId("CharaDepth");
		private RenderStateBlock m_OverrideRenderStateBlock;
		private DepthState m_OverrideDepthState;
		public bool statusRenderingFlag { get; set; }
		public bool silhouetteFlag { get; set; } = true;
		public bool outlineFlag { get; set; } = true;
		public bool zprepassFlag { get; set; }

		private bool m_CustomViewport;
		private Rect m_CustomViewportRect = new Rect(0f, 0f, 1920f, 1080f);
		private Rect m_OriginalViewportRect = new Rect(0f, 0f, 1920f, 1080f);
		public CustomCharaOpaquePass(RenderPassEvent evt, LayerMask layerMask)
		{
			m_FilteringSettings = new FilteringSettings(RenderQueueRange.opaque, layerMask);
			m_OverrideRenderStateBlock = new RenderStateBlock(RenderStateMask.Depth);
			m_OverrideDepthState = DepthState.defaultValue;
			m_OverrideDepthState.compareFunction = CompareFunction.Equal;
			m_OverrideDepthState.writeEnabled = false;
			m_OverrideRenderStateBlock.depthState = m_OverrideDepthState;
			base.renderPassEvent = evt;
		}

		public void EnableCustomViewport(float originalW, float originalH, float customW, float customH)
		{
			m_CustomViewport = true;
			m_OriginalViewportRect.width = originalW;
			m_OriginalViewportRect.height = originalH;
			m_CustomViewportRect.width = customW;
			m_CustomViewportRect.height = customH;
		}

		public void DisableCustomViewport()
		{
			m_CustomViewport = false;
		}

		public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
		{
			if (!DrawObjectCategoryInfo.IsVisible(DrawObjectCategory.Chara))
				return;

			CommandBuffer cmd;
			if (DrawObjectCategoryInfo.IsVisible(DrawObjectCategory.Silhouette) && silhouetteFlag && !statusRenderingFlag)
			{
				cmd = CommandBufferPool.Get();
				using (new ProfilingScope(cmd, m_ProfilingSampler3))
				{
					context.ExecuteCommandBuffer(cmd);
					cmd.Clear();
					DrawingSettings silhouetteSettings = CreateDrawingSettings(m_SilhouetteShaderTagId, ref renderingData, SortingCriteria.CommonOpaque);
					context.DrawRenderers(renderingData.cullResults, ref silhouetteSettings, ref m_FilteringSettings);
				}
				context.ExecuteCommandBuffer(cmd);
				CommandBufferPool.Release(cmd);
			}

			if (zprepassFlag)
			{
				cmd = CommandBufferPool.Get();
				using (new ProfilingScope(cmd, m_ProfilingSampler4))
				{
					if (m_CustomViewport)
						cmd.SetViewport(m_CustomViewportRect);
					context.ExecuteCommandBuffer(cmd);
					cmd.Clear();
					DrawingSettings depthSettings = CreateDrawingSettings(m_DepthOnlyShaderTagId, ref renderingData, SortingCriteria.CommonOpaque);
					context.DrawRenderers(renderingData.cullResults, ref depthSettings, ref m_FilteringSettings);
					if (m_CustomViewport)
						cmd.SetViewport(m_OriginalViewportRect);
				}
				context.ExecuteCommandBuffer(cmd);
				CommandBufferPool.Release(cmd);
			}

			cmd = CommandBufferPool.Get();
			using (new ProfilingScope(cmd, m_ProfilingSampler))
			{
				Vector4 drawObjectPassData = new Vector4(0f, UniversalRenderPipeline.asset.lutPatternV, statusRenderingFlag ? 1f : 0f, 1f);
				cmd.SetGlobalVector(s_DrawObjectPassDataPropID, drawObjectPassData);
				if (m_CustomViewport)
					cmd.SetViewport(m_CustomViewportRect);
				context.ExecuteCommandBuffer(cmd);
				cmd.Clear();

				DrawingSettings drawingSettings = CreateDrawingSettings(m_BaseShaderTagId, ref renderingData, SortingCriteria.CommonOpaque);
				if (!zprepassFlag)
					context.DrawRenderers(renderingData.cullResults, ref drawingSettings, ref m_FilteringSettings);
				else
					context.DrawRenderers(renderingData.cullResults, ref drawingSettings, ref m_FilteringSettings, ref m_OverrideRenderStateBlock);

				drawingSettings.SetShaderPassName(0, m_HairShaderTagId);
				if (!zprepassFlag)
					context.DrawRenderers(renderingData.cullResults, ref drawingSettings, ref m_FilteringSettings);
				else
					context.DrawRenderers(renderingData.cullResults, ref drawingSettings, ref m_FilteringSettings, ref m_OverrideRenderStateBlock);

				drawingSettings.SetShaderPassName(0, m_EyeShaderTagId);
				context.DrawRenderers(renderingData.cullResults, ref drawingSettings, ref m_FilteringSettings);

				drawingSettings.SetShaderPassName(0, m_BrowShadowShaderTagId);
				context.DrawRenderers(renderingData.cullResults, ref drawingSettings, ref m_FilteringSettings);

				drawingSettings.SetShaderPassName(0, m_OpaqueBlendShaderTagId);
				context.DrawRenderers(renderingData.cullResults, ref drawingSettings, ref m_FilteringSettings);

				if (m_CustomViewport)
					cmd.SetViewport(m_OriginalViewportRect);
			}
			context.ExecuteCommandBuffer(cmd);
			CommandBufferPool.Release(cmd);

			if (outlineFlag)
			{
				cmd = CommandBufferPool.Get();
				using (new ProfilingScope(cmd, m_ProfilingSampler2))
				{
					if (m_CustomViewport)
						cmd.SetViewport(m_CustomViewportRect);
					context.ExecuteCommandBuffer(cmd);
					cmd.Clear();
					DrawingSettings outlineSettings = CreateDrawingSettings(m_OutlineShaderTagId, ref renderingData, SortingCriteria.CommonOpaque);
					context.DrawRenderers(renderingData.cullResults, ref outlineSettings, ref m_FilteringSettings);
					if (m_CustomViewport)
						cmd.SetViewport(m_OriginalViewportRect);
				}
				context.ExecuteCommandBuffer(cmd);
				CommandBufferPool.Release(cmd);
			}
		}
	}
}
