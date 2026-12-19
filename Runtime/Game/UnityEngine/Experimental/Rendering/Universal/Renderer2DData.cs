using UnityEngine.Scripting.APIUpdating;
using UnityEngine.Serialization;
using System;
using System.Collections.Generic;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace UnityEngine.Experimental.Rendering.Universal
{
	[MovedFrom("UnityEngine.Experimental.Rendering.LWRP")]
	[Serializable]
	[ReloadGroup]
	[ExcludeFromPreset]
	public class Renderer2DData : ScriptableRendererData
	{
		public enum Renderer2DDefaultMaterialType
		{
			Lit,
			Unlit,
			Custom
		}

		[SerializeField]
		private TransparencySortMode m_TransparencySortMode;
		[SerializeField]
		private Vector3 m_TransparencySortAxis = Vector3.up;
		[SerializeField]
		private float m_HDREmulationScale = 1f;
		[FormerlySerializedAs("m_LightOperations")]
		[SerializeField]
		private Light2DBlendStyle[] m_LightBlendStyles;
		[SerializeField]
		private bool m_UseDepthStencilBuffer = true;
		[SerializeField]
		private Shader m_ShapeLightShader;
		[SerializeField]
		private Shader m_ShapeLightVolumeShader;
		[SerializeField]
		private Shader m_PointLightShader;
		[SerializeField]
		private Shader m_PointLightVolumeShader;
		[SerializeField]
		private Shader m_BlitShader;
		[SerializeField]
		private Shader m_ShadowGroupShader;
		[SerializeField]
		private Shader m_RemoveSelfShadowShader;
		[SerializeField]
		private PostProcessData m_PostProcessData;
		internal Dictionary<uint, Material> lightMaterials { get; } = new Dictionary<uint, Material>();
		internal Material[] shadowMaterials { get; private set; }
		internal Material[] removeSelfShadowMaterials { get; private set; }

		internal RenderTargetHandle normalsRenderTarget;
		internal RenderTargetHandle shadowsRenderTarget;
		internal ILight2DCullResult lightCullResult { get; set; }

		public float hdrEmulationScale
		{
			get
			{
				return m_HDREmulationScale;
			}
		}

		public Light2DBlendStyle[] lightBlendStyles
		{
			get
			{
				return m_LightBlendStyles;
			}
		}

		internal bool useDepthStencilBuffer
		{
			get
			{
				return m_UseDepthStencilBuffer;
			}
		}

		internal Shader shapeLightShader
		{
			get
			{
				return m_ShapeLightShader;
			}
		}

		internal Shader shapeLightVolumeShader
		{
			get
			{
				return m_ShapeLightVolumeShader;
			}
		}

		internal Shader pointLightShader
		{
			get
			{
				return m_PointLightShader;
			}
		}

		internal Shader pointLightVolumeShader
		{
			get
			{
				return m_PointLightVolumeShader;
			}
		}

		internal Shader blitShader
		{
			get
			{
				return m_BlitShader;
			}
		}

		internal Shader shadowGroupShader
		{
			get
			{
				return m_ShadowGroupShader;
			}
		}

		internal Shader removeSelfShadowShader
		{
			get
			{
				return m_RemoveSelfShadowShader;
			}
		}

		internal PostProcessData postProcessData
		{
			get
			{
				return m_PostProcessData;
			}
		}

		internal TransparencySortMode transparencySortMode
		{
			get
			{
				return m_TransparencySortMode;
			}
		}

		internal Vector3 transparencySortAxis
		{
			get
			{
				return m_TransparencySortAxis;
			}
		}

		protected override ScriptableRenderer Create()
		{
			return new Renderer2D(this);
		}

		protected override void OnEnable()
		{
			base.OnEnable();
			for (var i = 0; i < m_LightBlendStyles.Length; ++i)
			{
				m_LightBlendStyles[i].renderTargetHandle.Init($"_ShapeLightTexture{i}");
			}

			normalsRenderTarget.Init("_NormalMap");
			shadowsRenderTarget.Init("_ShadowTex");
			const int totalMaterials = 256;
			if (shadowMaterials == null || shadowMaterials.Length == 0)
				shadowMaterials = new Material[totalMaterials];
			if (removeSelfShadowMaterials == null || removeSelfShadowMaterials.Length == 0)
				removeSelfShadowMaterials = new Material[totalMaterials];
		}

		public Renderer2DData()
		{
		}
	}
}
