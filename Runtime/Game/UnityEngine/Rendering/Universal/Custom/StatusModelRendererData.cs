using System;

namespace UnityEngine.Rendering.Universal.Custom
{
	[Serializable]
	[ExcludeFromPreset]
	[ReloadGroup]
	public class StatusModelRendererData : ScriptableRendererData
	{
		[Serializable]
		[ReloadGroup]
		public sealed class ShaderResources
		{
			public Shader blitPS;
			public Shader downsampleDepth;
			public Shader halfResoComposite;
			public Shader copyDepthPS;
			public Shader samplingPS;
			public ShaderResources()
			{
			}
		}

		public PostProcessData postProcessData;
		public ShaderResources shaders;
		[SerializeField]
		private LayerMask m_OpaqueLayerMask = -1;
		[SerializeField]
		private LayerMask m_TransparentLayerMask = -1;
		[SerializeField]
		private StencilStateData m_DefaultStencilState = new StencilStateData();
		[SerializeField]
		private bool m_ShadowTransparentReceive = true;
		public LayerMask opaqueLayerMask
		{
			get
			{
				return m_OpaqueLayerMask;
			}

			set
			{
				SetDirty();
				m_OpaqueLayerMask = value;
			}
		}

		public LayerMask transparentLayerMask
		{
			get
			{
				return m_TransparentLayerMask;
			}

			set
			{
				SetDirty();
				m_TransparentLayerMask = value;
			}
		}

		public StencilStateData defaultStencilState
		{
			get
			{
				return m_DefaultStencilState;
			}

			set
			{
				SetDirty();
				m_DefaultStencilState = value;
			}
		}

		public bool shadowTransparentReceive
		{
			get
			{
				return m_ShadowTransparentReceive;
			}

			set
			{
				SetDirty();
				m_ShadowTransparentReceive = value;
			}
		}

		protected override ScriptableRenderer Create()
		{
			return new StatusModelRenderer(this);
		}

		protected override void OnEnable()
		{
			base.OnEnable();
		}

		public StatusModelRendererData()
		{
		}
	}
}
