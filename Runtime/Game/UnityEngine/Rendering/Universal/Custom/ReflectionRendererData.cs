using System;

namespace UnityEngine.Rendering.Universal.Custom
{
	[Serializable]
	[ExcludeFromPreset]
	[ReloadGroup]
	public class ReflectionRendererData : ScriptableRendererData
	{
		[Serializable]
		[ReloadGroup]
		public sealed class ShaderResources
		{
			public Shader blitPS;
			public ShaderResources()
			{
			}
		}

		public enum ReflectionTarget
		{
			Chara,
			Chara_Map,
			Chara_SpecialReflection
		}

		public PostProcessData postProcessData;
		public ShaderResources shaders;
		[SerializeField]
		private LayerMask m_OpaqueLayerMask = -1;
		[SerializeField]
		private LayerMask m_TransparentLayerMask = -1;
		[SerializeField]
		private ReflectionTarget m_ReflectionTarget;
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

		public ReflectionTarget reflectionTarget
		{
			get
			{
				return m_ReflectionTarget;
			}
		}

		protected override ScriptableRenderer Create()
		{
			return new ReflectionRenderer(this);
		}

		protected override void OnEnable()
		{
			base.OnEnable();
		}

		public ReflectionRendererData()
		{
		}
	}
}
