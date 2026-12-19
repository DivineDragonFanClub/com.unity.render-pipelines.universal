using System.Collections.Generic;

namespace UnityEngine.Rendering.Universal.Custom.Internal
{
	public sealed class CustomBaseOpaquePass : ScriptableRenderPass
	{
		private FilteringSettings m_FilteringSettings;
		private RenderStateBlock m_RenderStateBlock;
		private ShaderTagId m_DefaultShaderTagId;
		private List<ShaderTagId> m_ShaderTagIdList = new List<ShaderTagId>();
		private string m_ProfilerTag;
		private ProfilingSampler m_ProfilingSampler;
		private static readonly int s_DrawObjectPassDataPropID = Shader.PropertyToID("_DrawObjectPassData");
		private ShaderTagId m_NoOverrideStateShaderTagId;
		private List<ShaderTagId> m_NoOverrideStateShaderTagIdList = new List<ShaderTagId>();
		private DepthState m_DepthState;
		private bool m_ZPrepassEnabled;
		private bool m_ZPrepassOptimizedSort;
		private Material m_BlitMaterial;
		private int[] m_SilhouetteColorPropID;
		public Vector4[] silhouetteColors { get; set; }
		public bool statusRenderingFlag { get; set; }
		public bool silhouetteEnabled { get; set; } = true;

		private bool m_CustomViewport;
		private Rect m_CustomViewportRect = new Rect(0f, 0f, 1920f, 1080f);
		private Rect m_OriginalViewportRect = new Rect(0f, 0f, 1920f, 1080f);
		public CustomBaseOpaquePass(string profilerTag, RenderPassEvent evt, RenderQueueRange renderQueueRange, LayerMask layerMask, Material blitMaterial)
		{
			m_ProfilerTag = profilerTag;
			m_ProfilingSampler = new ProfilingSampler(profilerTag);
			m_DefaultShaderTagId = new ShaderTagId("UniversalForward");
			m_ShaderTagIdList.Add(new ShaderTagId("MapForward"));
			m_ShaderTagIdList.Add(new ShaderTagId("GrassForward"));
			m_ShaderTagIdList.Add(new ShaderTagId("MapLeafForward"));
			renderPassEvent = evt;
			m_FilteringSettings = new FilteringSettings(renderQueueRange, layerMask);
			m_RenderStateBlock = new RenderStateBlock(RenderStateMask.Nothing);
			m_DepthState = DepthState.defaultValue;
			m_ZPrepassEnabled = false;
			m_DepthState.compareFunction = CompareFunction.LessEqual;
			m_DepthState.writeEnabled = true;
			m_RenderStateBlock.mask = RenderStateMask.Depth;
			m_RenderStateBlock.depthState = m_DepthState;
			m_NoOverrideStateShaderTagId = new ShaderTagId("SRPDefaultUnlit");
			m_NoOverrideStateShaderTagIdList.Add(new ShaderTagId("EffectForward"));
			m_NoOverrideStateShaderTagIdList.Add(new ShaderTagId("ShadowModel"));
			m_BlitMaterial = blitMaterial;
			m_SilhouetteColorPropID = new int[CustomRPConstant.SilhouetteCount];
			silhouetteColors = new Vector4[CustomRPConstant.SilhouetteCount];
			for (int i = 0; i < CustomRPConstant.SilhouetteCount; i++)
			{
				m_SilhouetteColorPropID[i] = Shader.PropertyToID("_Color" + i.ToString());
				silhouetteColors[i] = Vector4.zero;
			}
		}

		public void SetZPrepassFlag(bool zprepassEnabled)
		{
			SetZPrepassFlag(zprepassEnabled, false);
		}

		public void SetZPrepassFlag(bool zprepassEnabled, bool zprepassOptimizedSort)
		{
			m_ZPrepassOptimizedSort = zprepassOptimizedSort;
			if (m_ZPrepassEnabled == zprepassEnabled)
				return;
			InternalSetZPrepassFlag(zprepassEnabled);
		}

		private void InternalSetZPrepassFlag(bool zprepassEnabled)
		{
			m_ZPrepassEnabled = zprepassEnabled;
			m_DepthState.compareFunction = zprepassEnabled ? CompareFunction.Equal : CompareFunction.LessEqual;
			m_DepthState.writeEnabled = !zprepassEnabled;
			m_RenderStateBlock.mask = RenderStateMask.Depth;
			m_RenderStateBlock.depthState = m_DepthState;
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
			CommandBuffer cmd = CommandBufferPool.Get();
			using (new ProfilingScope(cmd, m_ProfilingSampler))
			{
				if (m_CustomViewport)
					cmd.SetViewport(m_CustomViewportRect);

				Vector4 drawObjectPassData = new Vector4(0f, UniversalRenderPipeline.asset.lutPatternV, statusRenderingFlag ? 1f : 0f, 1f);
				cmd.SetGlobalVector(s_DrawObjectPassDataPropID, drawObjectPassData);

				context.ExecuteCommandBuffer(cmd);
				cmd.Clear();

				SortingCriteria sortFlags = renderingData.cameraData.defaultOpaqueSortFlags;
				if (m_ZPrepassOptimizedSort)
					sortFlags = SortingCriteria.OptimizeStateChanges;
				DrawingSettings drawingSettings = CreateDrawingSettings(m_DefaultShaderTagId, ref renderingData, sortFlags);
				if (m_ShaderTagIdList.Count > 0)
				{
					int passIndex = 0;
					for (int i = 0; i < m_ShaderTagIdList.Count; i++)
					{
						if (DrawObjectCategoryInfo.IsVisible((DrawObjectCategory)i))
						{
							drawingSettings.SetShaderPassName(passIndex, m_ShaderTagIdList[i]);
							passIndex++;
						}
					}
					if (passIndex > 0)
						context.DrawRenderers(renderingData.cullResults, ref drawingSettings, ref m_FilteringSettings, ref m_RenderStateBlock);
				}

				if (renderingData.cameraData.cameraType != CameraType.Preview && DrawObjectCategoryInfo.IsVisible(DrawObjectCategory.Silhouette) && silhouetteEnabled && !statusRenderingFlag)
				{
					for (int i = 0; i < CustomRPConstant.SilhouetteCount; i++)
						m_BlitMaterial.SetVector(m_SilhouetteColorPropID[i], silhouetteColors[i]);
					for (int i = 1; i - 1 < CustomRPConstant.SilhouetteCount; i++)
						cmd.DrawMesh(RenderingUtils.fullscreenMesh, Matrix4x4.identity, m_BlitMaterial, 0, i);
				}

				drawingSettings = CreateDrawingSettings(m_DefaultShaderTagId, ref renderingData, renderingData.cameraData.defaultOpaqueSortFlags);
				int noOverrideIndex = 0;
				if (DrawObjectCategoryInfo.IsVisible(DrawObjectCategory.Others3d))
				{
					drawingSettings.SetShaderPassName(1, m_NoOverrideStateShaderTagId);
					noOverrideIndex = 2;
				}
				for (int i = 0; i < m_NoOverrideStateShaderTagIdList.Count; i++)
				{
					if (DrawObjectCategoryInfo.IsVisible((DrawObjectCategory)(i + DrawObjectCategoryInfo.GetNoOverrideStateIndexBegin())))
					{
						drawingSettings.SetShaderPassName(noOverrideIndex, m_NoOverrideStateShaderTagIdList[i]);
						noOverrideIndex++;
					}
				}
				if (noOverrideIndex > 0)
					context.DrawRenderers(renderingData.cullResults, ref drawingSettings, ref m_FilteringSettings);

				if (m_CustomViewport)
					cmd.SetViewport(m_OriginalViewportRect);
			}

			context.ExecuteCommandBuffer(cmd);
			CommandBufferPool.Release(cmd);
		}
	}
}
