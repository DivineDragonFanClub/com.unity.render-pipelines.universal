using UnityEngine.Scripting.APIUpdating;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.ProjectWindowCallback;
#endif
using System;

namespace UnityEngine.Rendering.Universal
{
	[MovedFrom("UnityEngine.Rendering.LWRP")]
	[Serializable]
	[ReloadGroup]
	[ExcludeFromPreset]
	public class ForwardRendererData : ScriptableRendererData
	{
#if UNITY_EDITOR
        [System.Diagnostics.CodeAnalysis.SuppressMessage("Microsoft.Performance", "CA1812")]
        internal class CreateForwardRendererAsset : EndNameEditAction
        {
            public override void Action(int instanceId, string pathName, string resourceFile)
            {
                var instance = CreateInstance<ForwardRendererData>();
                AssetDatabase.CreateAsset(instance, pathName);
                ResourceReloader.ReloadAllNullIn(instance, UniversalRenderPipelineAsset.packagePath);
                Selection.activeObject = instance;
            }
        }

        [MenuItem("Assets/Create/Rendering/Universal Render Pipeline/Forward Renderer", priority = CoreUtils.assetCreateMenuPriority2)]
        static void CreateForwardRendererData()
        {
            ProjectWindowUtil.StartNameEditingIfProjectWindowExists(0, CreateInstance<CreateForwardRendererAsset>(), "CustomForwardRendererData.asset", null, null);
        }
#endif
		[Serializable]
		[ReloadGroup]
		public sealed class ShaderResources
		{
			[Reload("Shaders/Custom/CustomBlit.shader")]
			public Shader blitPS;
			[Reload("Shaders/Custom/CustomZPrepass.shader")]
			public Shader zprepass;
			[Reload("Shaders/Custom/CustomDownsampleDepth.shader")]
			public Shader downsampleDepth;
			[Reload("Shaders/Custom/CustomHalfResoComposite.shader")]
			public Shader halfResoComposite;
			[Reload("Shaders/Custom/CustomLightOcclusion.shader")]
			public Shader lightOcclusion;
			[Reload("Shaders/Utils/CopyDepth.shader")]
			public Shader copyDepthPS;
			[Reload("Shaders/Utils/ScreenSpaceShadows.shader")]
			public Shader screenSpaceShadowPS;
			[Reload("Shaders/Utils/Sampling.shader")]
			public Shader samplingPS;
			public Shader tileDepthInfoPS;
			public Shader tileDeferredPS;
			[Reload("Shaders/Utils/StencilDeferred.shader")]
			public Shader stencilDeferredPS;
			[Reload("Shaders/Utils/FallbackError.shader")]
			public Shader fallbackErrorPS;
			[Reload("Shaders/Utils/MaterialError.shader")]
			public Shader materialErrorPS;
			public ShaderResources()
			{
			}
		}

		public enum MixedResolutionFlag
		{
			Off,
			EffectHalfBilinear,
			EffectHalfBilateral2x,
			EffectHalfBilateral4x,
			EffectMixed,
			EffectFull,
			_Count
		}

		[Reload("Runtime/Data/PostProcessData.asset")]
		public PostProcessData postProcessData = null;
		[Reload("Runtime/Data/XRSystemData.asset")]
		public XRSystemData xrSystemData = null;
		public ShaderResources shaders = null;
		[SerializeField]
		private LayerMask m_OpaqueLayerMask = -1;
		[SerializeField]
		private LayerMask m_TransparentLayerMask = -1;
		[SerializeField]
		private StencilStateData m_DefaultStencilState = new StencilStateData()
		{
			passOperation = StencilOp.Replace
		};
		[SerializeField]
		private bool m_ShadowTransparentReceive = true;
		[SerializeField]
		private RenderingMode m_RenderingMode;
		[SerializeField]
		private bool m_AccurateGbufferNormals;
		[SerializeField]
		private MixedResolutionFlag m_MixedResolutionFlag;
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

		public RenderingMode renderingMode
		{
			get
			{
				return m_RenderingMode;
			}

			set
			{
				SetDirty();
				m_RenderingMode = value;
			}
		}

		public bool accurateGbufferNormals
		{
			get
			{
				return m_AccurateGbufferNormals;
			}

			set
			{
				SetDirty();
				m_AccurateGbufferNormals = value;
			}
		}

		public MixedResolutionFlag mixedResolutionFlag
		{
			get
			{
				return m_MixedResolutionFlag;
			}

			set
			{
				SetDirty();
				m_MixedResolutionFlag = value;
			}
		}

		protected override ScriptableRenderer Create()
		{
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                ResourceReloader.TryReloadAllNullIn(this, UniversalRenderPipelineAsset.packagePath);
                ResourceReloader.TryReloadAllNullIn(postProcessData, UniversalRenderPipelineAsset.packagePath);
#if ENABLE_VR && ENABLE_XR_MODULE
                ResourceReloader.TryReloadAllNullIn(xrSystemData, UniversalRenderPipelineAsset.packagePath);
#endif
            }
#endif
			return new UnityEngine.Rendering.Universal.Custom.CustomForwardRenderer(this);
		}

		protected override void OnEnable()
		{
			base.OnEnable();

#if UNITY_EDITOR
            ResourceReloader.TryReloadAllNullIn(this, UniversalRenderPipelineAsset.packagePath);
            ResourceReloader.TryReloadAllNullIn(postProcessData, UniversalRenderPipelineAsset.packagePath);
#if ENABLE_VR && ENABLE_XR_MODULE
            ResourceReloader.TryReloadAllNullIn(xrSystemData, UniversalRenderPipelineAsset.packagePath);
#endif
#endif
			if (shaders == null)
				return;
		}

		public ForwardRendererData()
		{
		}
	}
}
