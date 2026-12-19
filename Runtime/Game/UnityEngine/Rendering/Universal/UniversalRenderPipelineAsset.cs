#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.ProjectWindowCallback;
using System.IO;
using UnityEditorInternal;
#endif
using System;
using UnityEngine.Scripting.APIUpdating;
using System.ComponentModel;
using System.Linq;
using UnityEngine.Rendering.Universal.Custom;

namespace UnityEngine.Rendering.Universal
{
	[ExcludeFromPreset]
	public class UniversalRenderPipelineAsset : RenderPipelineAsset, ISerializationCallbackReceiver
	{
		private Shader m_DefaultShader;
		private ScriptableRenderer[] m_Renderers = new ScriptableRenderer[1];
		[SerializeField]
		private int k_AssetVersion = 5;
		[SerializeField]
		private int k_AssetPreviousVersion = 5;
		[SerializeField]
		private RendererType m_RendererType = RendererType.ForwardRenderer;
		[SerializeField]
		internal ScriptableRendererData m_RendererData = null;
		[SerializeField]
		internal ScriptableRendererData[] m_RendererDataList = new ScriptableRendererData[1];
		[SerializeField]
		internal int m_DefaultRendererIndex = 0;
		[SerializeField]
		private bool m_RequireDepthTexture;
		[SerializeField]
		private bool m_RequireOpaqueTexture;
		[SerializeField]
		private Downsampling m_OpaqueDownsampling = Downsampling._2xBilinear;
		[SerializeField]
		private bool m_SupportsTerrainHoles = true;
		[SerializeField]
		private bool m_SupportsHDR = true;
		[SerializeField]
		private MsaaQuality m_MSAA = MsaaQuality.Disabled;
		[SerializeField]
		private float m_RenderScale = 1f;
		[SerializeField]
		private LightRenderingMode m_MainLightRenderingMode = LightRenderingMode.PerPixel;
		[SerializeField]
		private bool m_MainLightShadowsSupported = true;
		[SerializeField]
		private ShadowResolution m_MainLightShadowmapResolution = ShadowResolution._2048;
		[SerializeField]
		private LightRenderingMode m_AdditionalLightsRenderingMode = LightRenderingMode.PerPixel;
		[SerializeField]
		private int m_AdditionalLightsPerObjectLimit = 4;
		[SerializeField]
		private bool m_AdditionalLightShadowsSupported;
		[SerializeField]
		private ShadowResolution m_AdditionalLightsShadowmapResolution = ShadowResolution._512;
		[SerializeField]
		private float m_ShadowDistance = 50f;
		[SerializeField]
		private int m_ShadowCascadeCount = 1;
		[SerializeField]
		private float m_Cascade2Split = 0.25f;
		[SerializeField]
		private Vector2 m_Cascade3Split = new Vector2(0.1f, 0.3f);
		[SerializeField]
		private Vector3 m_Cascade4Split = new Vector3(0.067f, 0.2f, 0.467f);
		[SerializeField]
		private float m_ShadowDepthBias = 1f;
		[SerializeField]
		private float m_ShadowNormalBias = 1f;
		[SerializeField]
		private bool m_SoftShadowsSupported;
		[SerializeField]
		private bool m_UseSRPBatcher = true;
		[SerializeField]
		private bool m_SupportsDynamicBatching;
		[SerializeField]
		private bool m_MixedLightingSupported = true;
		[SerializeField]
		private PipelineDebugLevel m_DebugLevel;
		[SerializeField]
		private bool m_UseAdaptivePerformance = true;
		[SerializeField]
		private ColorGradingMode m_ColorGradingMode;
		[SerializeField]
		private int m_ColorGradingLutSize = 32;
		[SerializeField]
		private ShadowQuality m_ShadowType = ShadowQuality.HardShadows;
		[SerializeField]
		private bool m_LocalShadowsSupported;
		[SerializeField]
		private ShadowResolution m_LocalShadowsAtlasResolution = ShadowResolution._256;
		[SerializeField]
		private int m_MaxPixelLights;
		[SerializeField]
		private ShadowResolution m_ShadowAtlasResolution = ShadowResolution._256;
		[SerializeField]
		private ShaderVariantLogLevel m_ShaderVariantLogLevel;
		[SerializeField]
		private CustomShadowData[] m_CustomShadowDataList = new CustomShadowData[1];
		[SerializeField]
		private bool m_SharpenFilter = true;
		internal float lutPatternV { get; private set; }
		public float customAlphaMapUI { get; set; } = 1f;
		public CustomRenderingFlag customRenderingFlag { get; set; }

		public const int k_MinLutSize = 16;
		public const int k_MaxLutSize = 65;
		internal const int k_ShadowCascadeMinCount = 1;
		internal const int k_ShadowCascadeMaxCount = 4;
		[SerializeField]
		private ShadowCascadesOption m_ShadowCascades;
#if UNITY_EDITOR
        [NonSerialized]
        internal UniversalRenderPipelineEditorResources m_EditorResourcesAsset;

        public static readonly string packagePath = "Packages/com.unity.render-pipelines.universal";
        public static readonly string editorResourcesGUID = "a3d8d823eedde654bb4c11a1cfaf1abb";

        public static UniversalRenderPipelineAsset Create(ScriptableRendererData rendererData = null)
        {
            // Create Universal RP Asset
            var instance = CreateInstance<UniversalRenderPipelineAsset>();
            if (rendererData != null)
                instance.m_RendererDataList[0] = rendererData;
            else
                instance.m_RendererDataList[0] = CreateInstance<ForwardRendererData>();

            // Initialize default Renderer
            instance.m_EditorResourcesAsset = instance.editorResources;

            return instance;
        }

        [System.Diagnostics.CodeAnalysis.SuppressMessage("Microsoft.Performance", "CA1812")]
        internal class CreateUniversalPipelineAsset : EndNameEditAction
        {
            public override void Action(int instanceId, string pathName, string resourceFile)
            {
                //Create asset
                AssetDatabase.CreateAsset(Create(CreateRendererAsset(pathName, RendererType.ForwardRenderer)), pathName);
            }
        }

        [MenuItem("Assets/Create/Rendering/Universal Render Pipeline/Pipeline Asset (Forward Renderer)", priority = CoreUtils.assetCreateMenuPriority1)]
        static void CreateUniversalPipeline()
        {
            ProjectWindowUtil.StartNameEditingIfProjectWindowExists(0, CreateInstance<CreateUniversalPipelineAsset>(),
                "UniversalRenderPipelineAsset.asset", null, null);
        }

        static ScriptableRendererData CreateRendererAsset(string path, RendererType type, bool relativePath = true)
        {
            ScriptableRendererData data = CreateRendererData(type);
            string dataPath;
            if (relativePath)
                dataPath =
                    $"{Path.Combine(Path.GetDirectoryName(path), Path.GetFileNameWithoutExtension(path))}_Renderer{Path.GetExtension(path)}";
            else
                dataPath = path;
            AssetDatabase.CreateAsset(data, dataPath);
            return data;
        }

        static ScriptableRendererData CreateRendererData(RendererType type)
        {
            switch (type)
            {
                case RendererType.ForwardRenderer:
                    return CreateInstance<ForwardRendererData>();
                // 2D renderer is experimental
                case RendererType._2DRenderer:
                    return CreateInstance<Experimental.Rendering.Universal.Renderer2DData>();
                // Forward Renderer is the fallback renderer that works on all platforms
                default:
                    return CreateInstance<ForwardRendererData>();
            }
        }

        //[MenuItem("Assets/Create/Rendering/Universal Pipeline Editor Resources", priority = CoreUtils.assetCreateMenuPriority1)]
        static void CreateUniversalPipelineEditorResources()
        {
            var instance = CreateInstance<UniversalRenderPipelineEditorResources>();
            ResourceReloader.ReloadAllNullIn(instance, packagePath);
            AssetDatabase.CreateAsset(instance, string.Format("Assets/{0}.asset", typeof(UniversalRenderPipelineEditorResources).Name));
        }

        UniversalRenderPipelineEditorResources editorResources
        {
            get
            {
                if (m_EditorResourcesAsset != null && !m_EditorResourcesAsset.Equals(null))
                    return m_EditorResourcesAsset;

                string resourcePath = AssetDatabase.GUIDToAssetPath(editorResourcesGUID);
                var objs = InternalEditorUtility.LoadSerializedFileAndForget(resourcePath);
                m_EditorResourcesAsset = objs != null && objs.Length > 0 ? objs.First() as UniversalRenderPipelineEditorResources : null;
                return m_EditorResourcesAsset;
            }
        }
#endif
		public bool sharpenFilter
		{
			get
			{
				return m_SharpenFilter;
			}

			set
			{
				m_SharpenFilter = value;
			}
		}

#if UNITY_EDITOR
        internal GUIContent[] rendererDisplayList
        {
            get
            {
                GUIContent[] list = new GUIContent[m_RendererDataList.Length + 1];
                list[0] = new GUIContent($"Default Renderer ({RendererDataDisplayName(m_RendererDataList[m_DefaultRendererIndex])})");

                for (var i = 1; i < list.Length; i++)
                {
                    list[i] = new GUIContent($"{(i - 1).ToString()}: {RendererDataDisplayName(m_RendererDataList[i-1])}");
                }
                return list;
            }
        }

        string RendererDataDisplayName(ScriptableRendererData data)
        {
            if (data != null)
                return data.name;

            return "NULL (Missing RendererData)";
        }

#endif
		public ScriptableRenderer scriptableRenderer
		{
			get
			{
				if (m_RendererDataList?.Length > m_DefaultRendererIndex && m_RendererDataList[m_DefaultRendererIndex] == null)
				{
					Debug.LogError("Default renderer is missing from the current Pipeline Asset.", this);
					return null;
				}

				if (scriptableRendererData.isInvalidated || m_Renderers[m_DefaultRendererIndex] == null)
				{
					DestroyRenderer(ref m_Renderers[m_DefaultRendererIndex]);
					m_Renderers[m_DefaultRendererIndex] = scriptableRendererData.InternalCreateRenderer();
				}

				return m_Renderers[m_DefaultRendererIndex];
			}
		}

		internal ScriptableRendererData scriptableRendererData
		{
			get
			{
				if (m_RendererDataList[m_DefaultRendererIndex] == null)
					CreatePipeline();
				return m_RendererDataList[m_DefaultRendererIndex];
			}
		}

		internal int[] rendererIndexList
		{
			get
			{
				int[] list = new int[m_RendererDataList.Length + 1];
				for (int i = 0; i < list.Length; i++)
				{
					list[i] = i - 1;
				}

				return list;
			}
		}

		public bool supportsCameraDepthTexture
		{
			get
			{
				return m_RequireDepthTexture;
			}

			set
			{
				m_RequireDepthTexture = value;
			}
		}

		public bool supportsCameraOpaqueTexture
		{
			get
			{
				return m_RequireOpaqueTexture;
			}

			set
			{
				m_RequireOpaqueTexture = value;
			}
		}

		public Downsampling opaqueDownsampling
		{
			get
			{
				return m_OpaqueDownsampling;
			}
		}

		public bool supportsTerrainHoles
		{
			get
			{
				return m_SupportsTerrainHoles;
			}
		}

		public bool supportsHDR
		{
			get
			{
				return m_SupportsHDR;
			}

			set
			{
				m_SupportsHDR = value;
			}
		}

		public int msaaSampleCount
		{
			get
			{
				return (int)m_MSAA;
			}

			set
			{
				m_MSAA = (MsaaQuality)value;
			}
		}

		public float renderScale
		{
			get
			{
				return m_RenderScale;
			}

			set
			{
				m_RenderScale = ValidateRenderScale(value);
			}
		}

		public LightRenderingMode mainLightRenderingMode
		{
			get
			{
				return m_MainLightRenderingMode;
			}
		}

		public bool supportsMainLightShadows
		{
			get
			{
				return m_MainLightShadowsSupported;
			}
		}

		public int mainLightShadowmapResolution
		{
			get
			{
				return (int)m_MainLightShadowmapResolution;
			}
		}

		public LightRenderingMode additionalLightsRenderingMode
		{
			get
			{
				return m_AdditionalLightsRenderingMode;
			}
		}

		public int maxAdditionalLightsCount
		{
			get
			{
				return m_AdditionalLightsPerObjectLimit;
			}

			set
			{
				m_AdditionalLightsPerObjectLimit = ValidatePerObjectLights(value);
			}
		}

		public bool supportsAdditionalLightShadows
		{
			get
			{
				return m_AdditionalLightShadowsSupported;
			}
		}

		public int additionalLightsShadowmapResolution
		{
			get
			{
				return (int)m_AdditionalLightsShadowmapResolution;
			}
		}

		public float shadowDistance
		{
			get
			{
				return m_ShadowDistance;
			}

			set
			{
				m_ShadowDistance = Mathf.Max(0.0f, value);
			}
		}

		public int shadowCascadeCount
		{
			get
			{
				return m_ShadowCascadeCount;
			}

			set
			{
				if (value < k_ShadowCascadeMinCount || value > k_ShadowCascadeMaxCount)
				{
					throw new ArgumentException($"Value ({value}) needs to be between {k_ShadowCascadeMinCount} and {k_ShadowCascadeMaxCount}.");
				}

				m_ShadowCascadeCount = value;
			}
		}

		public float cascade2Split
		{
			get
			{
				return m_Cascade2Split;
			}
		}

		public Vector2 cascade3Split
		{
			get
			{
				return m_Cascade3Split;
			}
		}

		public Vector3 cascade4Split
		{
			get
			{
				return m_Cascade4Split;
			}
		}

		public float shadowDepthBias
		{
			get
			{
				return m_ShadowDepthBias;
			}

			set
			{
				m_ShadowDepthBias = ValidateShadowBias(value);
			}
		}

		public float shadowNormalBias
		{
			get
			{
				return m_ShadowNormalBias;
			}

			set
			{
				m_ShadowNormalBias = ValidateShadowBias(value);
			}
		}

		public bool supportsSoftShadows
		{
			get
			{
				return m_SoftShadowsSupported;
			}
		}

		public bool supportsDynamicBatching
		{
			get
			{
				return m_SupportsDynamicBatching;
			}

			set
			{
				m_SupportsDynamicBatching = value;
			}
		}

		public bool supportsMixedLighting
		{
			get
			{
				return m_MixedLightingSupported;
			}
		}

		public ShaderVariantLogLevel shaderVariantLogLevel
		{
			get
			{
				return m_ShaderVariantLogLevel;
			}

			set
			{
				m_ShaderVariantLogLevel = value;
			}
		}

		public PipelineDebugLevel debugLevel
		{
			get
			{
				return m_DebugLevel;
			}

			set
			{
				m_DebugLevel = value;
			}
		}

		public bool useSRPBatcher
		{
			get
			{
				return m_UseSRPBatcher;
			}

			set
			{
				m_UseSRPBatcher = value;
			}
		}

		public ColorGradingMode colorGradingMode
		{
			get
			{
				return m_ColorGradingMode;
			}

			set
			{
				m_ColorGradingMode = value;
			}
		}

		public int colorGradingLutSize
		{
			get
			{
				return m_ColorGradingLutSize;
			}

			set
			{
				m_ColorGradingLutSize = Mathf.Clamp(value, k_MinLutSize, k_MaxLutSize);
			}
		}

		public bool useAdaptivePerformance
		{
			get
			{
				return m_UseAdaptivePerformance;
			}

			set
			{
				m_UseAdaptivePerformance = value;
			}
		}

#if UNITY_EDITOR
        public override Shader autodeskInteractiveShader
        {
            get { return editorResources?.shaders.autodeskInteractivePS; }
        }

        public override Shader autodeskInteractiveTransparentShader
        {
            get { return editorResources?.shaders.autodeskInteractiveTransparentPS; }
        }

        public override Shader autodeskInteractiveMaskedShader
        {
            get { return editorResources?.shaders.autodeskInteractiveMaskedPS; }
        }

        public override Shader terrainDetailLitShader
        {
            get { return editorResources?.shaders.terrainDetailLitPS; }
        }

        public override Shader terrainDetailGrassShader
        {
            get { return editorResources?.shaders.terrainDetailGrassPS; }
        }

        public override Shader terrainDetailGrassBillboardShader
        {
            get { return editorResources?.shaders.terrainDetailGrassBillboardPS; }
        }

        public override Shader defaultSpeedTree7Shader
        {
            get { return editorResources?.shaders.defaultSpeedTree7PS; }
        }

        public override Shader defaultSpeedTree8Shader
        {
            get { return editorResources?.shaders.defaultSpeedTree8PS; }
        }
#endif
		public override Material defaultMaterial
		{
			get
			{
				return GetMaterial(DefaultMaterialType.Standard);
			}
		}

		public override Material defaultParticleMaterial
		{
			get
			{
				return GetMaterial(DefaultMaterialType.Particle);
			}
		}

		public override Material defaultLineMaterial
		{
			get
			{
				return GetMaterial(DefaultMaterialType.Particle);
			}
		}

		public override Material defaultTerrainMaterial
		{
			get
			{
				return GetMaterial(DefaultMaterialType.Terrain);
			}
		}

		public override Material defaultUIMaterial
		{
			get
			{
				return GetMaterial(DefaultMaterialType.UnityBuiltinDefault);
			}
		}

		public override Material defaultUIOverdrawMaterial
		{
			get
			{
				return GetMaterial(DefaultMaterialType.UnityBuiltinDefault);
			}
		}

		public override Material defaultUIETC1SupportedMaterial
		{
			get
			{
				return GetMaterial(DefaultMaterialType.UnityBuiltinDefault);
			}
		}

		public override Material default2DMaterial
		{
			get
			{
				return GetMaterial(DefaultMaterialType.Sprite);
			}
		}

		public override Shader defaultShader
		{
			get
			{
#if UNITY_EDITOR
                // TODO: When importing project, AssetPreviewUpdater:CreatePreviewForAsset will be called multiple time
                // which in turns calls this property to get the default shader.
                // The property should never return null as, when null, it loads the data using AssetDatabase.LoadAssetAtPath.
                // However it seems there's an issue that LoadAssetAtPath will not load the asset in some cases. so adding the null check
                // here to fix template tests.
                if (scriptableRendererData != null)
                {
                    Shader defaultShader = scriptableRendererData.GetDefaultShader();
                    if (defaultShader != null)
                        return defaultShader;
                }

                if (m_DefaultShader == null)
                {
                    string path = AssetDatabase.GUIDToAssetPath(ShaderUtils.GetShaderGUID(ShaderPathID.Lit));
                    m_DefaultShader  = AssetDatabase.LoadAssetAtPath<Shader>(path);
                }
#else
				if (m_DefaultShader == null)
					m_DefaultShader = Shader.Find(ShaderUtils.GetShaderPath(ShaderPathID.Lit));
#endif
				return m_DefaultShader;
			}
		}

		public ShadowCascadesOption shadowCascadeOption
		{
			get
			{
				return shadowCascadeCount switch
				{
					1 => ShadowCascadesOption.NoCascades,
					2 => ShadowCascadesOption.TwoCascades,
					4 => ShadowCascadesOption.FourCascades,
					_ => throw new InvalidOperationException("Cascade count is not compatible with obsolete API, please use shadowCascadeCount instead.")};
			}

			set
			{
				switch (value)
				{
					case ShadowCascadesOption.NoCascades:
						shadowCascadeCount = 1;
						break;
					case ShadowCascadesOption.TwoCascades:
						shadowCascadeCount = 2;
						break;
					case ShadowCascadesOption.FourCascades:
						shadowCascadeCount = 4;
						break;
					default:
						throw new InvalidOperationException("Cascade count is not compatible with obsolete API, please use shadowCascadeCount instead.");
				}
			}
		}

		public void CalcLutPatternParams(int patternIndex, int patternCount)
		{
			float inv = 1f / (float)patternCount;
			lutPatternV = 1f - ((float)patternIndex + 0.5f) * inv;
		}

		public ScriptableRendererData LoadBuiltinRendererData(RendererType type = RendererType.ForwardRenderer)
		{
#if UNITY_EDITOR
            EditorUtility.SetDirty(this);
            return m_RendererDataList[0] =
                CreateRendererAsset("Assets/ForwardRenderer.asset", type, false);
#else
            m_RendererDataList[0] = null;
            return m_RendererDataList[0];
#endif
		}

		protected override RenderPipeline CreatePipeline()
		{
			if (m_RendererDataList == null)
			{
				m_RendererDataList = new ScriptableRendererData[1];
			}

			if (m_RendererDataList[0] == null)
			{
				if (k_AssetPreviousVersion == k_AssetVersion)
				{
					Debug.LogError($"Default Renderer is missing, make sure there is a Renderer assigned as the default on the current Universal RP asset:{UniversalRenderPipeline.asset.name}", this);
				}

				return null;
			}

			CreateRenderers();
			return new UniversalRenderPipeline(this);
		}

		private void DestroyRenderers()
		{
			if (m_Renderers == null)
			{
				return;
			}

			for (int i = 0; i < m_Renderers.Length; i++)
			{
				DestroyRenderer(ref m_Renderers[i]);
			}
		}

		private void DestroyRenderer(ref ScriptableRenderer renderer)
		{
			if (renderer != null)
			{
				renderer.Dispose();
				renderer = null;
			}
		}

		protected override void OnValidate()
		{
			DestroyRenderers();
			base.OnValidate();
		}

		protected override void OnDisable()
		{
			DestroyRenderers();
			base.OnDisable();
		}

		private void CreateRenderers()
		{
			DestroyRenderers();
			if (m_Renderers == null || m_Renderers.Length != m_RendererDataList.Length)
			{
				m_Renderers = new ScriptableRenderer[m_RendererDataList.Length];
			}

			for (int i = 0; i < m_RendererDataList.Length; ++i)
			{
				if (m_RendererDataList[i] != null)
				{
					m_Renderers[i] = m_RendererDataList[i].InternalCreateRenderer();
				}
			}
		}

		private Material GetMaterial(DefaultMaterialType materialType)
		{
#if UNITY_EDITOR
            if (scriptableRendererData == null || editorResources == null)
                return null;

            var material = scriptableRendererData.GetDefaultMaterial(materialType);
            if (material != null)
                return material;

            switch (materialType)
            {
                case DefaultMaterialType.Standard:
                    return editorResources.materials.lit;

                case DefaultMaterialType.Particle:
                    return editorResources.materials.particleLit;

                case DefaultMaterialType.Terrain:
                    return editorResources.materials.terrainLit;

                // Unity Builtin Default
                default:
                    return null;
            }
#else
            return null;
#endif
		}

		public ScriptableRenderer GetRenderer(int index)
		{
			if (index == -1)
			{
				index = m_DefaultRendererIndex;
			}

			if (index >= m_RendererDataList.Length || index < 0 || m_RendererDataList[index] == null)
			{
				Debug.LogWarning($"Renderer at index {index.ToString()} is missing, falling back to Default Renderer {m_RendererDataList[m_DefaultRendererIndex].name}", this);
				index = m_DefaultRendererIndex;
			}

			if (m_Renderers == null || m_Renderers.Length < m_RendererDataList.Length)
			{
				CreateRenderers();
			}

			if (m_RendererDataList[index].isInvalidated || m_Renderers[index] == null)
			{
				DestroyRenderer(ref m_Renderers[index]);
				m_Renderers[index] = m_RendererDataList[index].InternalCreateRenderer();
			}

			return m_Renderers[index];
		}

		public void OnBeforeSerialize()
		{
		}

#if UNITY_EDITOR
        static void UpgradeAsset(UniversalRenderPipelineAsset asset)
        {
            if(asset.k_AssetPreviousVersion < 5)
            {
                if (asset.m_RendererType == RendererType.ForwardRenderer)
                {
                    var data = AssetDatabase.LoadAssetAtPath<ForwardRendererData>("Assets/ForwardRenderer.asset");
                    if (data)
                    {
                        asset.m_RendererDataList[0] = data;
                    }
                    else
                    {
                        asset.LoadBuiltinRendererData();
                    }
                    asset.m_RendererData = null; // Clears the old renderer
                }

                asset.k_AssetPreviousVersion = 5;
            }
        }
#endif
		public void OnAfterDeserialize()
		{
#if UNITY_EDITOR
            if (k_AssetPreviousVersion != k_AssetVersion)
            {
                EditorApplication.delayCall += () => UpgradeAsset(this);
            }
#endif
			if (k_AssetVersion < 3)
			{
				m_SoftShadowsSupported = (m_ShadowType == ShadowQuality.SoftShadows);
				k_AssetPreviousVersion = k_AssetVersion;
				k_AssetVersion = 3;
			}

			if (k_AssetVersion < 4)
			{
				m_AdditionalLightShadowsSupported = m_LocalShadowsSupported;
				m_AdditionalLightsShadowmapResolution = m_LocalShadowsAtlasResolution;
				m_AdditionalLightsPerObjectLimit = m_MaxPixelLights;
				m_MainLightShadowmapResolution = m_ShadowAtlasResolution;
				k_AssetPreviousVersion = k_AssetVersion;
				k_AssetVersion = 4;
			}

			if (k_AssetVersion < 5)
			{
				if (m_RendererType == RendererType.Custom)
				{
					m_RendererDataList[0] = m_RendererData;
				}

				k_AssetPreviousVersion = k_AssetVersion;
				k_AssetVersion = 5;
			}

			if (k_AssetVersion < 6)
			{
				int value = (int)m_ShadowCascades;
				if (value == 2)
				{
					m_ShadowCascadeCount = 4;
				}
				else
				{
					m_ShadowCascadeCount = value + 1;
				}

				k_AssetVersion = 6;
			}
		}

		private float ValidateShadowBias(float value)
		{
			return Mathf.Max(0.0f, Mathf.Min(value, UnityEngine.Rendering.Universal.UniversalRenderPipeline.maxShadowBias));
		}

		private int ValidatePerObjectLights(int value)
		{
			return System.Math.Max(0, System.Math.Min(value, UnityEngine.Rendering.Universal.UniversalRenderPipeline.maxPerObjectLights));
		}

		private float ValidateRenderScale(float value)
		{
			return Mathf.Max(UnityEngine.Rendering.Universal.UniversalRenderPipeline.minRenderScale, Mathf.Min(value, UnityEngine.Rendering.Universal.UniversalRenderPipeline.maxRenderScale));
		}

		internal bool ValidateRendererDataList(bool partial = false)
		{
			var emptyEntries = 0;
			for (int i = 0; i < m_RendererDataList.Length; i++)
			{
				emptyEntries += ValidateRendererData(i) ? 0 : 1;
			}

			if (partial)
			{
				return emptyEntries == 0;
			}

			return emptyEntries != m_RendererDataList.Length;
		}

		internal bool ValidateRendererData(int index)
		{
			if (index == -1)
			{
				index = m_DefaultRendererIndex;
			}

			return index < m_RendererDataList.Length ? m_RendererDataList[index] != null : false;
		}

		public CustomShadowData GetCustomShadowData(int index)
		{
			if (index >= 0 && index < m_CustomShadowDataList.Length)
				return m_CustomShadowDataList[index];
			return null;
		}

		public void ApplyCustomShadowData(CustomShadowData data)
		{
			m_ShadowDistance = Mathf.Max(0.0f, data.ShadowDistance);
			m_ShadowDepthBias = ValidateShadowBias(data.ShadowDepthBias);
			m_ShadowNormalBias = ValidateShadowBias(data.ShadowNormalBias);
			m_MainLightShadowmapResolution = data.MainLightShadowmapResolution;
			UpdateShadowCascade2Split(data.CascadeSplit1);
		}

		public void ApplyCustomShadowData(CustomShadowData dataA, CustomShadowData dataB, float t)
		{
			m_ShadowDistance = Mathf.Max(0.0f, Mathf.Lerp(dataA.ShadowDistance, dataB.ShadowDistance, t));
			m_ShadowDepthBias = ValidateShadowBias(Mathf.Lerp(dataA.ShadowDepthBias, dataB.ShadowDepthBias, t));
			m_ShadowNormalBias = ValidateShadowBias(Mathf.Lerp(dataA.ShadowNormalBias, dataB.ShadowNormalBias, t));
			m_MainLightShadowmapResolution = (t >= 0.5f ? dataB : dataA).MainLightShadowmapResolution;
			UpdateShadowCascade2Split(Mathf.Lerp(dataA.CascadeSplit1, dataB.CascadeSplit1, t));
		}

		public void UpdateShadowCascade2Split(float split1)
		{
			if (m_ShadowDistance > 0.0f)
				m_Cascade2Split = Mathf.Clamp01(split1 / m_ShadowDistance);
			else
				m_Cascade2Split = 0.0f;
		}

		public UniversalRenderPipelineAsset()
		{
		}
	}
}
