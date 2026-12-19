using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering.Universal.Custom;

namespace UnityEngine.Rendering.Universal.Internal
{
	public class PostProcessPass : ScriptableRenderPass
	{
		private enum CaptureMode
		{
			None,
			Capture,
			Copy
		}

		private class MaterialLibrary
		{
			public readonly Material stopNaN;
			public readonly Material subpixelMorphologicalAntialiasing;
			public readonly Material gaussianDepthOfField;
			public readonly Material bokehDepthOfField;
			public readonly Material cameraMotionBlur;
			public readonly Material paniniProjection;
			public readonly Material bloom;
			public readonly Material uber;
			public readonly Material finalPass;
			public readonly Material customBlur;
			public readonly Material customRadialBlur;
			public readonly Material customFilter;
			public readonly Material customUber;
			public MaterialLibrary(PostProcessData data)
			{
				stopNaN = Load(data.shaders.stopNanPS);
				subpixelMorphologicalAntialiasing = Load(data.shaders.subpixelMorphologicalAntialiasingPS);
				gaussianDepthOfField = Load(data.shaders.gaussianDepthOfFieldPS);
				bokehDepthOfField = Load(data.shaders.bokehDepthOfFieldPS);
				cameraMotionBlur = Load(data.shaders.cameraMotionBlurPS);
				paniniProjection = Load(data.shaders.paniniProjectionPS);
				bloom = Load(data.shaders.bloomPS);
				uber = Load(data.shaders.uberPostPS);
				finalPass = Load(data.shaders.finalPostPassPS);
				customBlur = Load(data.shaders.customBlurPS);
				customRadialBlur = Load(data.shaders.customBlurPS);
				customFilter = Load(data.shaders.customFilterPS);
				customUber = Load(data.shaders.customUberPostPS);
			}

			private Material Load(Shader shader)
			{
				if (shader == null)
				{
					Debug.LogErrorFormat($"Missing shader. {GetType().DeclaringType.Name} render pass will not execute. Check for missing reference in the renderer resources.");
					return null;
				}
				else if (shader.isSupported)
				{
					return CoreUtils.CreateEngineMaterial(shader);
				}
				return null;
			}

			internal void Cleanup()
			{
				CoreUtils.Destroy(stopNaN);
				CoreUtils.Destroy(subpixelMorphologicalAntialiasing);
				CoreUtils.Destroy(gaussianDepthOfField);
				CoreUtils.Destroy(bokehDepthOfField);
				CoreUtils.Destroy(cameraMotionBlur);
				CoreUtils.Destroy(paniniProjection);
				CoreUtils.Destroy(bloom);
				CoreUtils.Destroy(uber);
				CoreUtils.Destroy(finalPass);
				CoreUtils.Destroy(customBlur);
				CoreUtils.Destroy(customRadialBlur);
				CoreUtils.Destroy(customFilter);
				CoreUtils.Destroy(customUber);
			}
		}

		private static class ShaderConstants
		{
			public static readonly int _TempTarget = Shader.PropertyToID("_TempTarget");
			public static readonly int _TempTarget2 = Shader.PropertyToID("_TempTarget2");
			public static readonly int _StencilRef = Shader.PropertyToID("_StencilRef");
			public static readonly int _StencilMask = Shader.PropertyToID("_StencilMask");
			public static readonly int _FullCoCTexture = Shader.PropertyToID("_FullCoCTexture");
			public static readonly int _HalfCoCTexture = Shader.PropertyToID("_HalfCoCTexture");
			public static readonly int _DofTexture = Shader.PropertyToID("_DofTexture");
			public static readonly int _CoCParams = Shader.PropertyToID("_CoCParams");
			public static readonly int _BokehKernel = Shader.PropertyToID("_BokehKernel");
			public static readonly int _PongTexture = Shader.PropertyToID("_PongTexture");
			public static readonly int _PingTexture = Shader.PropertyToID("_PingTexture");
			public static readonly int _Metrics = Shader.PropertyToID("_Metrics");
			public static readonly int _AreaTexture = Shader.PropertyToID("_AreaTexture");
			public static readonly int _SearchTexture = Shader.PropertyToID("_SearchTexture");
			public static readonly int _EdgeTexture = Shader.PropertyToID("_EdgeTexture");
			public static readonly int _BlendTexture = Shader.PropertyToID("_BlendTexture");
			public static readonly int _ColorTexture = Shader.PropertyToID("_ColorTexture");
			public static readonly int _Params = Shader.PropertyToID("_Params");
			public static readonly int _SourceTexLowMip = Shader.PropertyToID("_SourceTexLowMip");
			public static readonly int _Bloom_Params = Shader.PropertyToID("_Bloom_Params");
			public static readonly int _Bloom_RGBM = Shader.PropertyToID("_Bloom_RGBM");
			public static readonly int _Bloom_Texture = Shader.PropertyToID("_Bloom_Texture");
			public static readonly int _LensDirt_Texture = Shader.PropertyToID("_LensDirt_Texture");
			public static readonly int _LensDirt_Params = Shader.PropertyToID("_LensDirt_Params");
			public static readonly int _LensDirt_Intensity = Shader.PropertyToID("_LensDirt_Intensity");
			public static readonly int _Distortion_Params1 = Shader.PropertyToID("_Distortion_Params1");
			public static readonly int _Distortion_Params2 = Shader.PropertyToID("_Distortion_Params2");
			public static readonly int _Chroma_Params = Shader.PropertyToID("_Chroma_Params");
			public static readonly int _Vignette_Params1 = Shader.PropertyToID("_Vignette_Params1");
			public static readonly int _Vignette_Params2 = Shader.PropertyToID("_Vignette_Params2");
			public static readonly int _Lut_Params = Shader.PropertyToID("_Lut_Params");
			public static readonly int _UserLut_Params = Shader.PropertyToID("_UserLut_Params");
			public static readonly int _InternalLut = Shader.PropertyToID("_InternalLut");
			public static readonly int _UserLut = Shader.PropertyToID("_UserLut");
			public static readonly int _DownSampleScaleFactor = Shader.PropertyToID("_DownSampleScaleFactor");
			public static readonly int _FullscreenProjMat = Shader.PropertyToID("_FullscreenProjMat");
			public static int[] _BloomMipUp;
			public static int[] _BloomMipDown;
			public static readonly int _CustomPPCharaMask = Shader.PropertyToID("_CustomPPCharaMask");
			public static readonly int _CustomColorGrading_Params = Shader.PropertyToID("_CustomColorGrading_Params");
			public static readonly int _CustomBlurTempTexture = Shader.PropertyToID("_CustomBlurTemp");
			public static readonly int _CustomBlur_Params = Shader.PropertyToID("_CustomBlurParams");
			public static readonly int _CustomBlur_Params2 = Shader.PropertyToID("_CustomBlurParams2");
			public static readonly int _CustomFinalMonoColor = Shader.PropertyToID("_CustomFinalMonoColor");
			public static readonly int _CustomFilterParams0 = Shader.PropertyToID("_CustomFilterParams0");
			public static readonly int _CustomFilterParams1 = Shader.PropertyToID("_CustomFilterParams1");
			public static readonly int _CustomGradationFilter_Params1 = Shader.PropertyToID("_CustomGradationFilter_Params1");
			public static readonly int _CustomGradationFilter_Params2 = Shader.PropertyToID("_CustomGradationFilter_Params2");
		}

		private RenderTextureDescriptor m_Descriptor;
		private RenderTargetHandle m_Source;
		private RenderTargetHandle m_Destination;
		private RenderTargetHandle m_Depth;
		private RenderTargetHandle m_InternalLut;
		private const string k_RenderPostProcessingTag = "Render PostProcessing Effects";
		private const string k_RenderFinalPostProcessingTag = "Render Final PostProcessing Pass";
		private static readonly ProfilingSampler m_ProfilingRenderPostProcessing = new ProfilingSampler(k_RenderPostProcessingTag);
		private static readonly ProfilingSampler m_ProfilingRenderFinalPostProcessing = new ProfilingSampler(k_RenderFinalPostProcessingTag);
		private MaterialLibrary m_Materials;
		private PostProcessData m_Data;
		private DepthOfField m_DepthOfField;
		private MotionBlur m_MotionBlur;
		private PaniniProjection m_PaniniProjection;
		private Bloom m_Bloom;
		private LensDistortion m_LensDistortion;
		private ChromaticAberration m_ChromaticAberration;
		private Vignette m_Vignette;
		private ColorLookup m_ColorLookup;
		private ColorAdjustments m_ColorAdjustments;
		private Tonemapping m_Tonemapping;
		private FilmGrain m_FilmGrain;
		private CustomColorGrading m_CustomColorGrading;
		private CustomRadialBlur m_CustomRadialBlur;
		private CustomHeatHaze m_CustomHeatHaze;
		private CustomGradationFilter m_CustomGradationFilter;
		private bool m_Sharpen;
		private bool m_CustomBlur;
		private int m_CustomBlurTimes;
		private Vector4 m_CustomFinalMonoColor = Vector4.zero;
		private bool m_CustomFilterEnabled;
		private Vector4 m_CustomFilterParam0 = Vector4.zero;
		private Vector4 m_CustomFilterParam1 = Vector4.zero;
		private RenderTexture m_CaptureTexture;
		private Rect m_CaptureTextureRect;
		private CaptureMode m_CaptureMode;
		private bool m_CaptureTextureHasBeenRendered;
		public bool simplePassFlag { get; set; }

		private const int k_MaxPyramidSize = 16;
		private readonly GraphicsFormat m_DefaultHDRFormat;
		private bool m_UseRGBM;
		private readonly GraphicsFormat m_SMAAEdgeFormat;
		private readonly GraphicsFormat m_GaussianCoCFormat;
		private Matrix4x4[] m_PrevViewProjM = new Matrix4x4[2];
		private bool m_ResetHistory;
		private int m_DitheringTextureIndex;
		private RenderTargetIdentifier[] m_MRT2;
		private Vector4[] m_BokehKernel;
		private int m_BokehHash;
		private bool m_IsFinalPass;
		private bool m_HasFinalPass;
		private bool m_EnableSRGBConversionIfNeeded;
		private bool m_UseDrawProcedural;
		private Material m_BlitMaterial;
		private readonly HableCurve m_HableCurve = new HableCurve();
		internal static readonly Matrix4x4[] viewProjMatrixStereo = new Matrix4x4[2];
		public PostProcessPass(RenderPassEvent evt, PostProcessData data, Material blitMaterial)
		{
			base.profilingSampler = new ProfilingSampler("PostProcessPass");
			base.renderPassEvent = evt;
			m_Data = data;
			m_Materials = new MaterialLibrary(data);
			m_BlitMaterial = blitMaterial;
			if (SystemInfo.IsFormatSupported(GraphicsFormat.B10G11R11_UFloatPack32, FormatUsage.Linear | FormatUsage.Render))
			{
				m_DefaultHDRFormat = GraphicsFormat.B10G11R11_UFloatPack32;
				m_UseRGBM = false;
			}
			else
			{
				m_DefaultHDRFormat = ((QualitySettings.activeColorSpace == ColorSpace.Linear) ? GraphicsFormat.R8G8B8A8_SRGB : GraphicsFormat.R8G8B8A8_UNorm);
				m_UseRGBM = true;
			}
			if (SystemInfo.IsFormatSupported(GraphicsFormat.R8G8_UNorm, FormatUsage.Render) && SystemInfo.graphicsDeviceVendor.ToLowerInvariant().Contains("arm"))
			{
				m_SMAAEdgeFormat = GraphicsFormat.R8G8_UNorm;
			}
			else
			{
				m_SMAAEdgeFormat = GraphicsFormat.R8G8B8A8_UNorm;
			}
			if (SystemInfo.IsFormatSupported(GraphicsFormat.R16_UNorm, FormatUsage.Linear | FormatUsage.Render))
			{
				m_GaussianCoCFormat = GraphicsFormat.R16_UNorm;
			}
			else if (SystemInfo.IsFormatSupported(GraphicsFormat.R16_SFloat, FormatUsage.Linear | FormatUsage.Render))
			{
				m_GaussianCoCFormat = GraphicsFormat.R16_SFloat;
			}
			else
			{
				m_GaussianCoCFormat = GraphicsFormat.R8_UNorm;
			}
			ShaderConstants._BloomMipUp = new int[16];
			ShaderConstants._BloomMipDown = new int[16];
			for (int i = 0; i < 16; i++)
			{
				ShaderConstants._BloomMipUp[i] = Shader.PropertyToID("_BloomMipUp" + i);
				ShaderConstants._BloomMipDown[i] = Shader.PropertyToID("_BloomMipDown" + i);
			}
			m_MRT2 = new RenderTargetIdentifier[2];
			m_ResetHistory = true;
		}

		public void Cleanup()
		{
			m_Materials.Cleanup();
		}

		public void Setup(in RenderTextureDescriptor baseDescriptor, in RenderTargetHandle source, in RenderTargetHandle destination, in RenderTargetHandle depth, in RenderTargetHandle internalLut, bool hasFinalPass, bool enableSRGBConversion)
		{
			m_Descriptor = baseDescriptor;
			m_Source = source;
			m_Destination = destination;
			m_Depth = depth;
			m_InternalLut = internalLut;
			m_HasFinalPass = hasFinalPass;
			m_IsFinalPass = false;
			m_EnableSRGBConversionIfNeeded = enableSRGBConversion;
		}

		public void SetupWithExtra(in RenderTextureDescriptor baseDescriptor, in RenderTargetHandle source, in RenderTargetHandle destination, in RenderTargetHandle depth, in RenderTargetHandle internalLut, bool hasFinalPass, bool enableSRGBConversion, bool sharpen, bool customBlurEnabled, int customBlurTimes, Color customFinalMonoColor, float customFinalMonoColorRate)
		{
			m_Descriptor = baseDescriptor;
			m_Source = source;
			m_Destination = destination;
			m_Depth = depth;
			m_InternalLut = internalLut;
			m_HasFinalPass = hasFinalPass;
			m_EnableSRGBConversionIfNeeded = enableSRGBConversion;
			m_Sharpen = sharpen;
			m_IsFinalPass = false;
			m_CustomBlur = customBlurEnabled;
			m_CustomBlurTimes = customBlurTimes;
			Vector4 linearColor = customFinalMonoColor.linear;
			m_CustomFinalMonoColor = new Vector4(linearColor.x, linearColor.y, linearColor.z, customFinalMonoColorRate);
			m_CustomFilterEnabled = false;
			m_CustomFilterParam0 = Vector4.zero;
			m_CustomFilterParam1 = Vector4.zero;
		}

		public void SetupCustomFilterParams(Color color, float sat, float ratio, float whiteRatio, float whitePoint)
		{
			m_CustomFilterEnabled = true;
			m_CustomFilterParam0 = color.linear;
			m_CustomFilterParam1.x = sat;
			m_CustomFilterParam1.y = whiteRatio;
			m_CustomFilterParam1.z = whitePoint;
			m_CustomFilterParam1.w = ratio;
		}

		public void CreateCaptureTexture(int width, int height)
		{
			m_CaptureTexture = RenderTexture.GetTemporary(width, height, 0);
			m_CaptureTextureRect = Rect.MinMaxRect(0f, 0f, (float)width, (float)height);
			m_CaptureTextureHasBeenRendered = false;
		}

		public void DestroyCaptureTexture()
		{
			if (m_CaptureTexture)
			{
				RenderTexture.ReleaseTemporary(m_CaptureTexture);
				m_CaptureTexture = null;
				m_CaptureTextureHasBeenRendered = false;
			}
		}

		public void SetupFinalPass(in RenderTargetHandle source, bool needCapture = false)
		{
			m_Source = source;
			m_Destination = RenderTargetHandle.CameraTarget;
			m_IsFinalPass = true;
			m_HasFinalPass = false;
			m_EnableSRGBConversionIfNeeded = true;
			m_CaptureMode = needCapture ? CaptureMode.Capture : CaptureMode.None;
		}

		public void SetupFinalPassAsCopyCapture()
		{
			m_Destination = RenderTargetHandle.CameraTarget;
			m_IsFinalPass = true;
			m_HasFinalPass = false;
			m_EnableSRGBConversionIfNeeded = true;
			m_CaptureMode = CaptureMode.Copy;
		}

		public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
		{
			if (m_Destination != RenderTargetHandle.CameraTarget && m_Destination.id != -2)
			{
				var desc = GetCompatibleDescriptor();
				desc.depthBufferBits = 0;
				cmd.GetTemporaryRT(m_Destination.id, desc, FilterMode.Point);
			}
		}

		public override void OnCameraCleanup(CommandBuffer cmd)
		{
			if (m_Destination != RenderTargetHandle.CameraTarget && m_Destination.id != -2)
			{
				cmd.ReleaseTemporaryRT(m_Destination.id);
			}
		}

		public void ResetHistory()
		{
			m_ResetHistory = true;
		}

		public bool CanRunOnTile()
		{
			return false;
		}

		public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
		{
			var stack = VolumeManager.instance.stack;
			m_DepthOfField = stack.GetComponent<DepthOfField>();
			m_MotionBlur = stack.GetComponent<MotionBlur>();
			m_PaniniProjection = stack.GetComponent<PaniniProjection>();
			m_Bloom = stack.GetComponent<Bloom>();
			m_LensDistortion = stack.GetComponent<LensDistortion>();
			m_ChromaticAberration = stack.GetComponent<ChromaticAberration>();
			m_Vignette = stack.GetComponent<Vignette>();
			m_ColorLookup = stack.GetComponent<ColorLookup>();
			m_ColorAdjustments = stack.GetComponent<ColorAdjustments>();
			m_Tonemapping = stack.GetComponent<Tonemapping>();
			m_FilmGrain = stack.GetComponent<FilmGrain>();
			m_UseDrawProcedural = renderingData.cameraData.xr.enabled;
			m_CustomColorGrading = stack.GetComponent<CustomColorGrading>();
			m_CustomRadialBlur = stack.GetComponent<CustomRadialBlur>();
			m_CustomHeatHaze = stack.GetComponent<CustomHeatHaze>();
			m_CustomGradationFilter = stack.GetComponent<CustomGradationFilter>();
			if (m_IsFinalPass)
			{
				var cmd = CommandBufferPool.Get();
				using (new ProfilingScope(cmd, m_ProfilingRenderFinalPostProcessing))
				{
					if (m_CaptureMode == CaptureMode.Copy)
					{
						RenderFinalPassAsCopyCapture(cmd, ref renderingData);
					}
					else
					{
						RenderFinalPass(cmd, ref renderingData);
					}
				}
				context.ExecuteCommandBuffer(cmd);
				CommandBufferPool.Release(cmd);
			}
			else if (simplePassFlag)
			{
				var cmd = CommandBufferPool.Get();
				RenderSimplePass(cmd, ref renderingData);
				context.ExecuteCommandBuffer(cmd);
				CommandBufferPool.Release(cmd);
			}
			else
			{
				var cmd = CommandBufferPool.Get();
				using (new ProfilingScope(cmd, m_ProfilingRenderPostProcessing))
				{
					Render(cmd, ref renderingData);
				}
				context.ExecuteCommandBuffer(cmd);
				CommandBufferPool.Release(cmd);
			}
			m_ResetHistory = false;
		}

		private RenderTextureDescriptor GetCompatibleDescriptor()
		{
			return GetCompatibleDescriptor(m_Descriptor.width, m_Descriptor.height, m_Descriptor.graphicsFormat, m_Descriptor.depthBufferBits);
		}

		private RenderTextureDescriptor GetCompatibleDescriptor(int width, int height, GraphicsFormat format, int depthBufferBits = 0)
		{
			var desc = m_Descriptor;
			desc.depthBufferBits = depthBufferBits;
			desc.msaaSamples = 1;
			desc.width = width;
			desc.height = height;
			desc.graphicsFormat = format;
			return desc;
		}

		private bool RequireSRGBConversionBlitToBackBuffer(CameraData cameraData)
		{
			return cameraData.requireSrgbConversion && m_EnableSRGBConversionIfNeeded;
		}

		private new void Blit(CommandBuffer cmd, RenderTargetIdentifier source, RenderTargetIdentifier destination, Material material, int passIndex = 0)
		{
			cmd.SetGlobalTexture(ShaderPropertyId.sourceTex, source);
			if (m_UseDrawProcedural)
			{
				Vector4 scaleBias = new Vector4(1, 1, 0, 0);
				cmd.SetGlobalVector(ShaderPropertyId.scaleBias, scaleBias);
				cmd.SetRenderTarget(new RenderTargetIdentifier(destination, 0, CubemapFace.Unknown, -1), RenderBufferLoadAction.Load, RenderBufferStoreAction.Store, RenderBufferLoadAction.Load, RenderBufferStoreAction.Store);
				cmd.DrawProcedural(Matrix4x4.identity, material, passIndex, MeshTopology.Quads, 4, 1, null);
			}
			else
			{
				cmd.Blit(source, destination, material, passIndex);
			}
		}

		private void DrawFullscreenMesh(CommandBuffer cmd, Material material, int passIndex)
		{
			if (m_UseDrawProcedural)
			{
				Vector4 scaleBias = new Vector4(1, 1, 0, 0);
				cmd.SetGlobalVector(ShaderPropertyId.scaleBias, scaleBias);
				cmd.DrawProcedural(Matrix4x4.identity, material, passIndex, MeshTopology.Quads, 4, 1, null);
			}
			else
			{
				cmd.DrawMesh(RenderingUtils.fullscreenMesh, Matrix4x4.identity, material, 0, passIndex);
			}
		}

		private void Render(CommandBuffer cmd, ref RenderingData renderingData)
		{
			ref var cameraData = ref renderingData.cameraData;
			bool tempTargetUsed = false;
			bool tempTarget2Used = false;
			int source = m_Source.id;
			int destination = -1;
			bool isSceneViewCamera = cameraData.isSceneViewCamera;

			int GetSource() => source;

			int GetDestination()
			{
				if (destination == -1)
				{
					cmd.GetTemporaryRT(ShaderConstants._TempTarget, GetCompatibleDescriptor(), FilterMode.Bilinear);
					destination = ShaderConstants._TempTarget;
					tempTargetUsed = true;
				}
				else if (destination == m_Source.id && m_Descriptor.msaaSamples > 1)
				{
					cmd.GetTemporaryRT(ShaderConstants._TempTarget2, GetCompatibleDescriptor(), FilterMode.Bilinear);
					destination = ShaderConstants._TempTarget2;
					tempTarget2Used = true;
				}
				return destination;
			}

			void Swap() => CoreUtils.Swap(ref source, ref destination);

			cmd.SetGlobalMatrix(ShaderConstants._FullscreenProjMat, GL.GetGPUProjectionMatrix(Matrix4x4.identity, true));

			if (cameraData.isStopNaNEnabled && m_Materials.stopNaN != null)
			{
				using (new ProfilingScope(cmd, ProfilingSampler.Get(URPProfileId.StopNaNs)))
				{
					RenderingUtils.Blit(cmd, GetSource(), GetDestination(), m_Materials.stopNaN, 0, m_UseDrawProcedural, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.DontCare);
					Swap();
				}
			}

			int charaMaskId = -1;
			if (cameraData.antialiasing == AntialiasingMode.CustomFxaa_IgnoreChara)
			{
				var maskDesc = m_Descriptor;
				maskDesc.depthBufferBits = 0;
				maskDesc.msaaSamples = 1;
				maskDesc.graphicsFormat = GraphicsFormat.R8_UNorm;
				cmd.GetTemporaryRT(ShaderConstants._CustomPPCharaMask, maskDesc, FilterMode.Bilinear);
				charaMaskId = ShaderConstants._CustomPPCharaMask;
				cmd.SetRenderTarget(charaMaskId, m_Depth.Identifier());
				cmd.ClearRenderTarget(false, true, Color.black);
				cmd.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.identity);
				cmd.DrawMesh(RenderingUtils.fullscreenMesh, Matrix4x4.identity, m_Materials.customFilter, 0, 4);
				cmd.SetViewProjectionMatrices(cameraData.camera.worldToCameraMatrix, cameraData.camera.projectionMatrix);
			}

			if (m_CustomFilterEnabled)
			{
				using (new ProfilingScope(cmd, ProfilingSampler.Get(URPProfileId.CustomFilter)))
				{
					cmd.SetRenderTarget(GetDestination(), m_Depth.Identifier());
					cmd.SetGlobalTexture(ShaderPropertyId.sourceTex, GetSource());
					cmd.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.identity);
					m_Materials.customFilter.shaderKeywords = null;
					m_Materials.customFilter.SetVector(ShaderConstants._CustomFilterParams0, m_CustomFilterParam0);
					m_Materials.customFilter.SetVector(ShaderConstants._CustomFilterParams1, m_CustomFilterParam1);
					cmd.DrawMesh(RenderingUtils.fullscreenMesh, Matrix4x4.identity, m_Materials.customFilter, 0, 2);
					cmd.DrawMesh(RenderingUtils.fullscreenMesh, Matrix4x4.identity, m_Materials.customFilter, 0, 3);
					cmd.SetViewProjectionMatrices(cameraData.camera.worldToCameraMatrix, cameraData.camera.projectionMatrix);
					Swap();
				}
			}

			if (cameraData.antialiasing == AntialiasingMode.SubpixelMorphologicalAntiAliasing && SystemInfo.graphicsDeviceType != GraphicsDeviceType.OpenGLES2)
			{
				using (new ProfilingScope(cmd, ProfilingSampler.Get(URPProfileId.SMAA)))
				{
					DoSubpixelMorphologicalAntialiasing(ref cameraData, cmd, GetSource(), GetDestination());
					Swap();
				}
			}

			if (m_DepthOfField.IsActive() && !isSceneViewCamera)
			{
				var markerName = m_DepthOfField.mode.value == DepthOfFieldMode.Gaussian ? URPProfileId.GaussianDepthOfField : URPProfileId.BokehDepthOfField;
				using (new ProfilingScope(cmd, ProfilingSampler.Get(markerName)))
				{
					DoDepthOfField(cameraData.camera, cmd, GetSource(), GetDestination(), cameraData.pixelRect);
					Swap();
				}
			}

			if (m_MotionBlur.IsActive() && !isSceneViewCamera)
			{
				using (new ProfilingScope(cmd, ProfilingSampler.Get(URPProfileId.MotionBlur)))
				{
					DoMotionBlur(cameraData, cmd, GetSource(), GetDestination());
					Swap();
				}
			}

			if (m_PaniniProjection.IsActive() && !isSceneViewCamera)
			{
				using (new ProfilingScope(cmd, ProfilingSampler.Get(URPProfileId.PaniniProjection)))
				{
					DoPaniniProjection(cameraData.camera, cmd, GetSource(), GetDestination());
					Swap();
				}
			}

			using (new ProfilingScope(cmd, ProfilingSampler.Get(URPProfileId.UberPostProcess)))
			{
				m_Materials.uber.shaderKeywords = null;

				if (m_CustomHeatHaze.IsActive())
				{
					using (new ProfilingScope(cmd, ProfilingSampler.Get(URPProfileId.CustomHeatHaze)))
						SetupCustomHeatHaze(cmd, GetSource(), m_Materials.uber);
				}

				if (m_CustomRadialBlur.IsActive())
				{
					using (new ProfilingScope(cmd, ProfilingSampler.Get(URPProfileId.CustomRadialBlur)))
						SetupCustomRadialBlur(cmd, GetSource(), m_Materials.uber);
				}

				bool bloomActive = m_Bloom.IsActive();
				if (bloomActive)
				{
					using (new ProfilingScope(cmd, ProfilingSampler.Get(URPProfileId.Bloom)))
						SetupBloom(cmd, GetSource(), m_Materials.uber);
				}

				if (m_CustomBlur && m_CustomBlurTimes > 0)
				{
					using (new ProfilingScope(cmd, ProfilingSampler.Get(URPProfileId.CustomSystemBlur)))
						SetupCustomSystemBlur(cmd, GetSource(), m_Materials.uber, bloomActive);
				}

				m_Materials.uber.SetVector(ShaderConstants._CustomFinalMonoColor, m_CustomFinalMonoColor);

				SetupLensDistortion(m_Materials.uber, isSceneViewCamera);
				SetupChromaticAberration(m_Materials.uber);
				SetupVignette(m_Materials.uber);
				SetupCustomGradationFilter(m_Materials.uber);
				SetupColorGrading(cmd, ref renderingData, m_Materials.uber);

				SetupGrain(cameraData, m_Materials.uber);
				SetupDithering(cameraData, m_Materials.uber);

				if (RequireSRGBConversionBlitToBackBuffer(cameraData))
					m_Materials.uber.EnableKeyword(ShaderKeywordStrings.LinearToSRGBConversion);

				if (m_Sharpen)
					m_Materials.uber.EnableKeyword(ShaderKeywordStrings.Sharpen);

				cmd.SetGlobalTexture(ShaderPropertyId.sourceTex, GetSource());

				var colorLoadAction = RenderBufferLoadAction.DontCare;
				if (m_Destination == RenderTargetHandle.CameraTarget && !cameraData.isDefaultViewport)
					colorLoadAction = RenderBufferLoadAction.Load;

				RenderTargetHandle cameraTargetHandle = RenderTargetHandle.GetCameraTarget(cameraData.xr);
				RenderTargetIdentifier cameraTarget = (cameraData.targetTexture != null && !cameraData.xr.enabled) ? new RenderTargetIdentifier(cameraData.targetTexture) : cameraTargetHandle.Identifier();
				cameraTarget = (m_Destination == RenderTargetHandle.CameraTarget) ? cameraTarget : m_Destination.Identifier();

				bool finishPostProcessOnScreen = cameraData.resolveFinalTarget || (m_Destination == cameraTargetHandle || m_HasFinalPass == true);

				if (cameraData.xr.enabled)
				{
					cmd.SetRenderTarget(new RenderTargetIdentifier(cameraTarget, 0, CubemapFace.Unknown, -1), colorLoadAction, RenderBufferStoreAction.Store, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.DontCare);

					bool isRenderToBackBufferTarget = cameraTarget == cameraData.xr.renderTarget && !cameraData.xr.renderTargetIsRenderTexture;
					if (isRenderToBackBufferTarget)
						cmd.SetViewport(cameraData.pixelRect);
					bool yflip = isRenderToBackBufferTarget && SystemInfo.graphicsUVStartsAtTop;
					Vector4 scaleBias = yflip ? new Vector4(1, -1, 0, 1) : new Vector4(1, 1, 0, 0);
					cmd.SetGlobalVector(ShaderPropertyId.scaleBias, scaleBias);
					cmd.DrawProcedural(Matrix4x4.identity, m_Materials.uber, 0, MeshTopology.Quads, 4, 1, null);

					if (!finishPostProcessOnScreen)
					{
						cmd.SetGlobalTexture(ShaderPropertyId.sourceTex, cameraTarget);
						cmd.SetRenderTarget(new RenderTargetIdentifier(m_Source.id, 0, CubemapFace.Unknown, -1), colorLoadAction, RenderBufferStoreAction.Store, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.DontCare);
						scaleBias = new Vector4(1, 1, 0, 0);
						cmd.SetGlobalVector(ShaderPropertyId.scaleBias, scaleBias);
						cmd.DrawProcedural(Matrix4x4.identity, m_BlitMaterial, 0, MeshTopology.Quads, 4, 1, null);
					}
				}
				else
				{
					cmd.SetRenderTarget(cameraTarget, colorLoadAction, RenderBufferStoreAction.Store, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.DontCare);
					cmd.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.identity);

					bool clearForGpuSave = renderingData.gpuSaveMode && cameraData.targetTexture != null && cameraData.isAutoReduction;
					if (clearForGpuSave)
						cmd.ClearRenderTarget(false, true, Color.clear);

					if (clearForGpuSave || m_Destination == RenderTargetHandle.CameraTarget)
						cmd.SetViewport(cameraData.pixelRect);

					cmd.DrawMesh(RenderingUtils.fullscreenMesh, Matrix4x4.identity, m_Materials.uber);

					if (!finishPostProcessOnScreen)
					{
						cmd.SetGlobalTexture(ShaderPropertyId.sourceTex, cameraTarget);
						cmd.SetRenderTarget(m_Source.id, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.DontCare);
						cmd.DrawMesh(RenderingUtils.fullscreenMesh, Matrix4x4.identity, m_BlitMaterial);
					}

					cmd.SetViewProjectionMatrices(cameraData.camera.worldToCameraMatrix, cameraData.camera.projectionMatrix);
				}

				if (charaMaskId != -1)
					cmd.ReleaseTemporaryRT(charaMaskId);

				if (bloomActive)
					cmd.ReleaseTemporaryRT(ShaderConstants._BloomMipUp[0]);

				if (tempTargetUsed)
					cmd.ReleaseTemporaryRT(ShaderConstants._TempTarget);

				if (tempTarget2Used)
					cmd.ReleaseTemporaryRT(ShaderConstants._TempTarget2);
			}
		}

		private void RenderSimplePass(CommandBuffer cmd, ref RenderingData renderingData)
		{
			ref var cameraData = ref renderingData.cameraData;
			bool tempTargetUsed = false;
			bool tempTarget2Used = false;
			int source = m_Source.id;
			int destination = -1;
			bool isSceneViewCamera = cameraData.isSceneViewCamera;

			int GetSource() => source;

			int GetDestination()
			{
				if (destination == -1)
				{
					cmd.GetTemporaryRT(ShaderConstants._TempTarget, GetCompatibleDescriptor(), FilterMode.Bilinear);
					destination = ShaderConstants._TempTarget;
					tempTargetUsed = true;
				}
				else if (destination == m_Source.id && m_Descriptor.msaaSamples > 1)
				{
					cmd.GetTemporaryRT(ShaderConstants._TempTarget2, GetCompatibleDescriptor(), FilterMode.Bilinear);
					destination = ShaderConstants._TempTarget2;
					tempTarget2Used = true;
				}
				return destination;
			}

			void Swap() => CoreUtils.Swap(ref source, ref destination);

			cmd.SetGlobalMatrix(ShaderConstants._FullscreenProjMat, GL.GetGPUProjectionMatrix(Matrix4x4.identity, true));

			if (cameraData.isStopNaNEnabled && m_Materials.stopNaN != null)
			{
				using (new ProfilingScope(cmd, ProfilingSampler.Get(URPProfileId.StopNaNs)))
				{
					Blit(cmd, GetSource(), BlitDstDiscardContent(cmd, GetDestination()), m_Materials.stopNaN);
					Swap();
				}
			}

			if (cameraData.antialiasing == AntialiasingMode.SubpixelMorphologicalAntiAliasing && SystemInfo.graphicsDeviceType != GraphicsDeviceType.OpenGLES2)
			{
				using (new ProfilingScope(cmd, ProfilingSampler.Get(URPProfileId.SMAA)))
				{
					DoSubpixelMorphologicalAntialiasing(ref cameraData, cmd, GetSource(), GetDestination());
					Swap();
				}
			}

			using (new ProfilingScope(cmd, ProfilingSampler.Get(URPProfileId.UberPostProcess)))
			{
				m_Materials.customUber.shaderKeywords = null;

				bool bloomActive = m_Bloom.IsActive();
				if (bloomActive)
				{
					using (new ProfilingScope(cmd, ProfilingSampler.Get(URPProfileId.Bloom)))
						SetupBloom(cmd, GetSource(), m_Materials.customUber);
				}

				cmd.SetGlobalTexture(ShaderPropertyId.sourceTex, GetSource());

				var colorLoadAction = RenderBufferLoadAction.DontCare;
				if (m_Destination == RenderTargetHandle.CameraTarget && !cameraData.isDefaultViewport)
					colorLoadAction = RenderBufferLoadAction.Load;

				RenderTargetIdentifier cameraTarget = (cameraData.targetTexture != null) ? new RenderTargetIdentifier(cameraData.targetTexture) : (RenderTargetIdentifier)BuiltinRenderTextureType.CameraTarget;
				cameraTarget = (m_Destination == RenderTargetHandle.CameraTarget) ? cameraTarget : m_Destination.Identifier();

				cmd.SetRenderTarget(cameraTarget, colorLoadAction, RenderBufferStoreAction.Store, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.DontCare);

				bool finishPostProcessOnScreen = cameraData.resolveFinalTarget || (m_Destination == RenderTargetHandle.CameraTarget || m_HasFinalPass == true);

				cmd.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.identity);

				bool clearForGpuSave = renderingData.gpuSaveMode && cameraData.targetTexture != null && cameraData.isAutoReduction;
				if (clearForGpuSave)
					cmd.ClearRenderTarget(false, true, Color.clear);

				if (clearForGpuSave || m_Destination == RenderTargetHandle.CameraTarget)
					cmd.SetViewport(cameraData.pixelRect);

				cmd.DrawMesh(RenderingUtils.fullscreenMesh, Matrix4x4.identity, m_Materials.customUber);

				if (!finishPostProcessOnScreen)
				{
					cmd.SetGlobalTexture(ShaderPropertyId.sourceTex, cameraTarget);
					cmd.SetRenderTarget(m_Source.id, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.DontCare);
					cmd.DrawMesh(RenderingUtils.fullscreenMesh, Matrix4x4.identity, m_BlitMaterial);
				}

				cmd.SetViewProjectionMatrices(cameraData.camera.worldToCameraMatrix, cameraData.camera.projectionMatrix);

				if (bloomActive)
					cmd.ReleaseTemporaryRT(ShaderConstants._BloomMipUp[0]);

				if (tempTargetUsed)
					cmd.ReleaseTemporaryRT(ShaderConstants._TempTarget);

				if (tempTarget2Used)
					cmd.ReleaseTemporaryRT(ShaderConstants._TempTarget2);
			}
		}

		private BuiltinRenderTextureType BlitDstDiscardContent(CommandBuffer cmd, RenderTargetIdentifier rt)
		{
			cmd.SetRenderTarget(new RenderTargetIdentifier(rt, 0, CubemapFace.Unknown, -1), RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.DontCare);
			return BuiltinRenderTextureType.CurrentActive;
		}

		private void DoSubpixelMorphologicalAntialiasing(ref CameraData cameraData, CommandBuffer cmd, int source, int destination)
		{
			var camera = cameraData.camera;
			var pixelRect = cameraData.pixelRect;
			var material = m_Materials.subpixelMorphologicalAntialiasing;
			const int kStencilBit = 64;

			material.SetVector(ShaderConstants._Metrics, new Vector4(1f / m_Descriptor.width, 1f / m_Descriptor.height, m_Descriptor.width, m_Descriptor.height));
			material.SetTexture(ShaderConstants._AreaTexture, m_Data.textures.smaaAreaTex);
			material.SetTexture(ShaderConstants._SearchTexture, m_Data.textures.smaaSearchTex);
			material.SetInt(ShaderConstants._StencilRef, kStencilBit);
			material.SetInt(ShaderConstants._StencilMask, kStencilBit);

			material.shaderKeywords = null;

			switch (cameraData.antialiasingQuality)
			{
				case AntialiasingQuality.Low: material.EnableKeyword(ShaderKeywordStrings.SmaaLow);
					break;
				case AntialiasingQuality.Medium: material.EnableKeyword(ShaderKeywordStrings.SmaaMedium);
					break;
				case AntialiasingQuality.High: material.EnableKeyword(ShaderKeywordStrings.SmaaHigh);
					break;
				case AntialiasingQuality.CustomLow: material.EnableKeyword(ShaderKeywordStrings.SmaaCustomLow);
					break;
			}

			RenderTargetIdentifier stencil;
			int tempDepthBits;
			if (m_Depth == RenderTargetHandle.CameraTarget || m_Descriptor.msaaSamples > 1)
			{
				stencil = ShaderConstants._EdgeTexture;
				tempDepthBits = 24;
			}
			else
			{
				stencil = m_Depth.Identifier();
				tempDepthBits = 0;
			}
			cmd.GetTemporaryRT(ShaderConstants._EdgeTexture, GetCompatibleDescriptor(m_Descriptor.width, m_Descriptor.height, m_SMAAEdgeFormat, tempDepthBits), FilterMode.Point);
			cmd.GetTemporaryRT(ShaderConstants._BlendTexture, GetCompatibleDescriptor(m_Descriptor.width, m_Descriptor.height, GraphicsFormat.R8G8B8A8_UNorm), FilterMode.Point);

			cmd.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.identity);
			cmd.SetViewport(pixelRect);

			cmd.SetRenderTarget(new RenderTargetIdentifier(ShaderConstants._EdgeTexture, 0, CubemapFace.Unknown, -1),
				RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store, stencil,
				RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store);
			cmd.ClearRenderTarget(true, true, Color.clear);
			cmd.SetGlobalTexture(ShaderConstants._ColorTexture, source);
			DrawFullscreenMesh(cmd, material, 0);

			cmd.SetRenderTarget(new RenderTargetIdentifier(ShaderConstants._BlendTexture, 0, CubemapFace.Unknown, -1),
				RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store, stencil,
				RenderBufferLoadAction.Load, RenderBufferStoreAction.DontCare);
			cmd.ClearRenderTarget(false, true, Color.clear);
			cmd.SetGlobalTexture(ShaderConstants._ColorTexture, ShaderConstants._EdgeTexture);
			DrawFullscreenMesh(cmd, material, 1);

			cmd.SetRenderTarget(new RenderTargetIdentifier(destination, 0, CubemapFace.Unknown, -1),
				RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store,
				RenderBufferLoadAction.DontCare, RenderBufferStoreAction.DontCare);
			cmd.SetGlobalTexture(ShaderConstants._ColorTexture, source);
			cmd.SetGlobalTexture(ShaderConstants._BlendTexture, ShaderConstants._BlendTexture);
			DrawFullscreenMesh(cmd, material, 2);

			cmd.ReleaseTemporaryRT(ShaderConstants._EdgeTexture);
			cmd.ReleaseTemporaryRT(ShaderConstants._BlendTexture);
			cmd.SetViewProjectionMatrices(camera.worldToCameraMatrix, camera.projectionMatrix);
		}

		private void DoDepthOfField(Camera camera, CommandBuffer cmd, int source, int destination, Rect pixelRect)
		{
			if (m_DepthOfField.mode.value == DepthOfFieldMode.Gaussian)
				DoGaussianDepthOfField(camera, cmd, source, destination, pixelRect);
			else if (m_DepthOfField.mode.value == DepthOfFieldMode.Bokeh)
				DoBokehDepthOfField(cmd, source, destination, pixelRect);
		}

		private void DoGaussianDepthOfField(Camera camera, CommandBuffer cmd, int source, int destination, Rect pixelRect)
		{
			int downSample = 2;
			var material = m_Materials.gaussianDepthOfField;
			int wh = m_Descriptor.width / downSample;
			int hh = m_Descriptor.height / downSample;
			float farStart = m_DepthOfField.gaussianStart.value;
			float farEnd = Mathf.Max(farStart, m_DepthOfField.gaussianEnd.value);

			float maxRadius = m_DepthOfField.gaussianMaxRadius.value * (wh / 1080f);
			maxRadius = Mathf.Min(maxRadius, 2f);

			CoreUtils.SetKeyword(material, ShaderKeywordStrings.HighQualitySampling, m_DepthOfField.highQualitySampling.value);
			material.SetVector(ShaderConstants._CoCParams, new Vector3(farStart, farEnd, maxRadius));

			cmd.GetTemporaryRT(ShaderConstants._FullCoCTexture, GetCompatibleDescriptor(m_Descriptor.width, m_Descriptor.height, m_GaussianCoCFormat), FilterMode.Bilinear);
			cmd.GetTemporaryRT(ShaderConstants._HalfCoCTexture, GetCompatibleDescriptor(wh, hh, m_GaussianCoCFormat), FilterMode.Bilinear);
			cmd.GetTemporaryRT(ShaderConstants._PingTexture, GetCompatibleDescriptor(wh, hh, m_DefaultHDRFormat), FilterMode.Bilinear);
			cmd.GetTemporaryRT(ShaderConstants._PongTexture, GetCompatibleDescriptor(wh, hh, m_DefaultHDRFormat), FilterMode.Bilinear);

			PostProcessUtils.SetSourceSize(cmd, m_Descriptor);
			cmd.SetGlobalVector(ShaderConstants._DownSampleScaleFactor, new Vector4(1.0f / downSample, 1.0f / downSample, downSample, downSample));

			Blit(cmd, source, ShaderConstants._FullCoCTexture, material, 0);

			m_MRT2[0] = ShaderConstants._HalfCoCTexture;
			m_MRT2[1] = ShaderConstants._PingTexture;

			cmd.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.identity);
			cmd.SetViewport(pixelRect);
			cmd.SetGlobalTexture(ShaderConstants._ColorTexture, source);
			cmd.SetGlobalTexture(ShaderConstants._FullCoCTexture, ShaderConstants._FullCoCTexture);
			cmd.SetRenderTarget(m_MRT2, ShaderConstants._HalfCoCTexture, 0, CubemapFace.Unknown, -1);
			DrawFullscreenMesh(cmd, material, 1);

			cmd.SetViewProjectionMatrices(camera.worldToCameraMatrix, camera.projectionMatrix);

			cmd.SetGlobalTexture(ShaderConstants._HalfCoCTexture, ShaderConstants._HalfCoCTexture);
			Blit(cmd, ShaderConstants._PingTexture, ShaderConstants._PongTexture, material, 2);
			Blit(cmd, ShaderConstants._PongTexture, BlitDstDiscardContent(cmd, ShaderConstants._PingTexture), material, 3);

			cmd.SetGlobalTexture(ShaderConstants._ColorTexture, ShaderConstants._PingTexture);
			cmd.SetGlobalTexture(ShaderConstants._FullCoCTexture, ShaderConstants._FullCoCTexture);
			Blit(cmd, source, BlitDstDiscardContent(cmd, destination), material, 4);

			cmd.ReleaseTemporaryRT(ShaderConstants._FullCoCTexture);
			cmd.ReleaseTemporaryRT(ShaderConstants._HalfCoCTexture);
			cmd.ReleaseTemporaryRT(ShaderConstants._PingTexture);
			cmd.ReleaseTemporaryRT(ShaderConstants._PongTexture);
		}

		private void PrepareBokehKernel()
		{
			const int kRings = 4;
			const int kPointsPerRing = 7;

			if (m_BokehKernel == null)
				m_BokehKernel = new Vector4[42];

			int idx = 0;
			float bladeCount = m_DepthOfField.bladeCount.value;
			float curvature = 1f - m_DepthOfField.bladeCurvature.value;
			float rotation = m_DepthOfField.bladeRotation.value * 0.017453292f;
			const float PI = 3.14159274f;
			const float TWO_PI = 3.14159274f * 2f;

			for (int ring = 1; ring < kRings; ring++)
			{
				float bias = 1f / kPointsPerRing;
				float radius = (ring + bias) / (kRings - 1f + bias);
				int points = ring * kPointsPerRing;

				for (int point = 0; point < points; point++)
				{
					float phi = 2f * PI * point / points;

					float nt = Mathf.Cos(PI / bladeCount);
					float dt = Mathf.Cos(phi - (TWO_PI / bladeCount) * Mathf.Floor((bladeCount * phi + 3.14159274f) / TWO_PI));
					float r = radius * Mathf.Pow(nt / dt, curvature);
					float u = r * Mathf.Cos(phi - rotation);
					float v = r * Mathf.Sin(phi - rotation);

					m_BokehKernel[idx] = new Vector4(u, v);
					idx++;
				}
			}
		}

		[MethodImpl((MethodImplOptions)256)]
		private static float GetMaxBokehRadiusInPixels(float viewportHeight)
		{
			const float kRadiusInPixels = 14f;
			return Mathf.Min(0.05f, kRadiusInPixels / viewportHeight);
		}

		private void DoBokehDepthOfField(CommandBuffer cmd, int source, int destination, Rect pixelRect)
		{
			int downSample = 2;
			var material = m_Materials.bokehDepthOfField;
			int wh = m_Descriptor.width / downSample;
			int hh = m_Descriptor.height / downSample;

			float F = m_DepthOfField.focalLength.value / 1000f;
			float A = m_DepthOfField.focalLength.value / m_DepthOfField.aperture.value;
			float P = m_DepthOfField.focusDistance.value;
			float maxCoC = (A * F) / (P - F);
			float maxRadius = GetMaxBokehRadiusInPixels(m_Descriptor.height);
			float rcpAspect = 1f / (wh / (float)hh);

			cmd.SetGlobalVector(ShaderConstants._CoCParams, new Vector4(P, maxCoC, maxRadius, rcpAspect));

			int hash = m_DepthOfField.GetHashCode();
			if (hash != m_BokehHash)
			{
				m_BokehHash = hash;
				PrepareBokehKernel();
			}

			cmd.SetGlobalVectorArray(ShaderConstants._BokehKernel, m_BokehKernel);

			cmd.GetTemporaryRT(ShaderConstants._FullCoCTexture, GetCompatibleDescriptor(m_Descriptor.width, m_Descriptor.height, GraphicsFormat.R8_UNorm), FilterMode.Bilinear);
			cmd.GetTemporaryRT(ShaderConstants._PingTexture, GetCompatibleDescriptor(wh, hh, GraphicsFormat.R16G16B16A16_SFloat), FilterMode.Bilinear);
			cmd.GetTemporaryRT(ShaderConstants._PongTexture, GetCompatibleDescriptor(wh, hh, GraphicsFormat.R16G16B16A16_SFloat), FilterMode.Bilinear);

			PostProcessUtils.SetSourceSize(cmd, m_Descriptor);
			cmd.SetGlobalVector(ShaderConstants._DownSampleScaleFactor, new Vector4(1.0f / downSample, 1.0f / downSample, downSample, downSample));

			Blit(cmd, source, ShaderConstants._FullCoCTexture, material, 0);
			cmd.SetGlobalTexture(ShaderConstants._FullCoCTexture, ShaderConstants._FullCoCTexture);

			Blit(cmd, source, ShaderConstants._PingTexture, material, 1);

			Blit(cmd, ShaderConstants._PingTexture, ShaderConstants._PongTexture, material, 2);

			Blit(cmd, ShaderConstants._PongTexture, BlitDstDiscardContent(cmd, ShaderConstants._PingTexture), material, 3);

			cmd.SetGlobalTexture(ShaderConstants._DofTexture, ShaderConstants._PingTexture);
			Blit(cmd, source, BlitDstDiscardContent(cmd, destination), material, 4);

			cmd.ReleaseTemporaryRT(ShaderConstants._FullCoCTexture);
			cmd.ReleaseTemporaryRT(ShaderConstants._PingTexture);
			cmd.ReleaseTemporaryRT(ShaderConstants._PongTexture);
		}

		private void DoMotionBlur(CameraData cameraData, CommandBuffer cmd, int source, int destination)
		{
			var material = m_Materials.cameraMotionBlur;

			if (cameraData.xr.enabled && cameraData.xr.singlePassEnabled)
			{
				var viewProj0 = GL.GetGPUProjectionMatrix(cameraData.GetProjectionMatrix(0), true) * cameraData.GetViewMatrix(0);
				var viewProj1 = GL.GetGPUProjectionMatrix(cameraData.GetProjectionMatrix(1), true) * cameraData.GetViewMatrix(1);
				if (m_ResetHistory)
				{
					viewProjMatrixStereo[0] = viewProj0;
					viewProjMatrixStereo[1] = viewProj1;
					material.SetMatrixArray("_PrevViewProjMStereo", viewProjMatrixStereo);
				}
				else
					material.SetMatrixArray("_PrevViewProjMStereo", m_PrevViewProjM);

				m_PrevViewProjM[0] = viewProj0;
				m_PrevViewProjM[1] = viewProj1;
			}
			else
			{
				int prevViewProjMIdx = 0;
				if (cameraData.xr.enabled)
					prevViewProjMIdx = cameraData.xr.multipassId;
				var proj = cameraData.GetProjectionMatrix();
				var view = cameraData.GetViewMatrix();
				var viewProj = proj * view;

				material.SetMatrix("_ViewProjM", viewProj);

				if (m_ResetHistory)
					material.SetMatrix("_PrevViewProjM", viewProj);
				else
					material.SetMatrix("_PrevViewProjM", m_PrevViewProjM[prevViewProjMIdx]);

				m_PrevViewProjM[prevViewProjMIdx] = viewProj;
			}

			material.SetFloat("_Intensity", m_MotionBlur.intensity.value);
			material.SetFloat("_Clamp", m_MotionBlur.clamp.value);

			PostProcessUtils.SetSourceSize(cmd, m_Descriptor);

			Blit(cmd, source, BlitDstDiscardContent(cmd, destination), material, (int)m_MotionBlur.quality.value);
		}

		private void DoPaniniProjection(Camera camera, CommandBuffer cmd, int source, int destination)
		{
			float distance = m_PaniniProjection.distance.value;
			var viewExtents = CalcViewExtents(camera);
			var cropExtents = CalcCropExtents(camera, distance);

			float scaleX = cropExtents.x / viewExtents.x;
			float scaleY = cropExtents.y / viewExtents.y;
			float scaleF = Mathf.Min(scaleX, scaleY);

			float paniniD = distance;
			float paniniS = Mathf.Lerp(1f, Mathf.Clamp01(scaleF), m_PaniniProjection.cropToFit.value);

			var material = m_Materials.paniniProjection;
			material.SetVector(ShaderConstants._Params, new Vector4(viewExtents.x, viewExtents.y, paniniD, paniniS));
			material.EnableKeyword(
				1f - Mathf.Abs(paniniD) > float.Epsilon
				? ShaderKeywordStrings.PaniniGeneric : ShaderKeywordStrings.PaniniUnitDistance
			);

			Blit(cmd, source, BlitDstDiscardContent(cmd, destination), material);
		}

		private Vector2 CalcViewExtents(Camera camera)
		{
			float fovY = camera.fieldOfView * 0.017453292f;
			float aspect = m_Descriptor.width / (float)m_Descriptor.height;
			float viewExtY = Mathf.Tan(0.5f * fovY);
			float viewExtX = aspect * viewExtY;
			return new Vector2(viewExtX, viewExtY);
		}

		private Vector2 CalcCropExtents(Camera camera, float d)
		{
			float viewDist = 1f + d;

			var projPos = CalcViewExtents(camera);
			var projHyp = Mathf.Sqrt(projPos.x * projPos.x + 1f);

			float cylDistMinusD = 1f / projHyp;
			float cylDist = cylDistMinusD + d;
			var cylPos = projPos * cylDistMinusD;

			return cylPos * (viewDist / cylDist);
		}

		private void SetupBloom(CommandBuffer cmd, int source, Material uberMaterial)
		{
			int tw = m_Descriptor.width >> 1;
			int th = m_Descriptor.height >> 1;

			int maxSize = Mathf.Max(tw, th);
			int iterations = Mathf.FloorToInt(Mathf.Log(maxSize, 2f) - 1);
			iterations -= m_Bloom.skipIterations.value;
			int mipCount = Mathf.Clamp(iterations, 1, k_MaxPyramidSize);

			float clamp = m_Bloom.clamp.value;
			float threshold = Mathf.GammaToLinearSpace(m_Bloom.threshold.value);
			float thresholdKnee = threshold * 0.5f;

			float scatter = Mathf.Lerp(0.05f, 0.95f, m_Bloom.scatter.value);
			var bloomMaterial = m_Materials.bloom;
			bloomMaterial.SetVector(ShaderConstants._Params, new Vector4(scatter, clamp, threshold, thresholdKnee));
			CoreUtils.SetKeyword(bloomMaterial, ShaderKeywordStrings.BloomHQ, m_Bloom.highQualityFiltering.value);
			CoreUtils.SetKeyword(bloomMaterial, ShaderKeywordStrings.UseRGBM, m_UseRGBM);

			var desc = GetCompatibleDescriptor(tw, th, m_DefaultHDRFormat);
			cmd.GetTemporaryRT(ShaderConstants._BloomMipDown[0], desc, FilterMode.Bilinear);
			cmd.GetTemporaryRT(ShaderConstants._BloomMipUp[0], desc, FilterMode.Bilinear);
			Blit(cmd, source, ShaderConstants._BloomMipDown[0], bloomMaterial, 0);

			int lastDown = ShaderConstants._BloomMipDown[0];
			for (int i = 1; i < mipCount; i++)
			{
				tw = Mathf.Max(1, tw >> 1);
				th = Mathf.Max(1, th >> 1);
				int mipDown = ShaderConstants._BloomMipDown[i];
				int mipUp = ShaderConstants._BloomMipUp[i];

				desc.width = tw;
				desc.height = th;

				cmd.GetTemporaryRT(mipDown, desc, FilterMode.Bilinear);
				cmd.GetTemporaryRT(mipUp, desc, FilterMode.Bilinear);

				Blit(cmd, lastDown, mipUp, bloomMaterial, 1);
				Blit(cmd, mipUp, mipDown, bloomMaterial, 2);

				lastDown = mipDown;
			}

			for (int i = mipCount - 2; i >= 0; i--)
			{
				int lowMip = (i == mipCount - 2) ? ShaderConstants._BloomMipDown[i + 1] : ShaderConstants._BloomMipUp[i + 1];
				int highMip = ShaderConstants._BloomMipDown[i];
				int dst = ShaderConstants._BloomMipUp[i];

				cmd.SetGlobalTexture(ShaderConstants._SourceTexLowMip, lowMip);
				Blit(cmd, highMip, BlitDstDiscardContent(cmd, dst), bloomMaterial, 3);
			}

			for (int i = 0; i < mipCount; i++)
			{
				cmd.ReleaseTemporaryRT(ShaderConstants._BloomMipDown[i]);
				if (i > 0) cmd.ReleaseTemporaryRT(ShaderConstants._BloomMipUp[i]);
			}

			var tint = m_Bloom.tint.value.linear;
			var luma = ColorUtils.Luminance(tint);
			tint = luma > 0f ? tint * (1f / luma) : Color.white;

			var bloomParams = new Vector4(m_Bloom.intensity.value, tint.r, tint.g, tint.b);
			uberMaterial.SetVector(ShaderConstants._Bloom_Params, bloomParams);
			uberMaterial.SetFloat(ShaderConstants._Bloom_RGBM, m_UseRGBM ? 1f : 0f);

			cmd.SetGlobalTexture(ShaderConstants._Bloom_Texture, ShaderConstants._BloomMipUp[0]);

			var dirtTexture = m_Bloom.dirtTexture.value == null ? Texture2D.blackTexture : m_Bloom.dirtTexture.value;
			float dirtRatio = dirtTexture.width / (float)dirtTexture.height;
			float screenRatio = m_Descriptor.width / (float)m_Descriptor.height;
			var dirtScaleOffset = new Vector4(1f, 1f, 0f, 0f);
			float dirtIntensity = m_Bloom.dirtIntensity.value;

			if (dirtRatio > screenRatio)
			{
				dirtScaleOffset.x = screenRatio / dirtRatio;
				dirtScaleOffset.z = (1f - dirtScaleOffset.x) * 0.5f;
			}
			else if (screenRatio > dirtRatio)
			{
				dirtScaleOffset.y = dirtRatio / screenRatio;
				dirtScaleOffset.w = (1f - dirtScaleOffset.y) * 0.5f;
			}

			uberMaterial.SetVector(ShaderConstants._LensDirt_Params, dirtScaleOffset);
			uberMaterial.SetFloat(ShaderConstants._LensDirt_Intensity, dirtIntensity);
			uberMaterial.SetTexture(ShaderConstants._LensDirt_Texture, dirtTexture);

			if (m_Bloom.highQualityFiltering.value)
				uberMaterial.EnableKeyword(dirtIntensity > 0f ? ShaderKeywordStrings.BloomHQDirt : ShaderKeywordStrings.BloomHQ);
			else
				uberMaterial.EnableKeyword(dirtIntensity > 0f ? ShaderKeywordStrings.BloomLQDirt : ShaderKeywordStrings.BloomLQ);
		}

		private void SetupLensDistortion(Material material, bool isSceneView)
		{
			float amount = 1.6f * Mathf.Max(Mathf.Abs(m_LensDistortion.intensity.value * 100f), 1f);
			float theta = 0.017453292f * Mathf.Min(160f, amount);
			float sigma = 2f * Mathf.Tan(theta * 0.5f);
			var center = m_LensDistortion.center.value * 2f - Vector2.one;
			var p1 = new Vector4(
				center.x,
				center.y,
				Mathf.Max(m_LensDistortion.xMultiplier.value, 1e-4f),
				Mathf.Max(m_LensDistortion.yMultiplier.value, 1e-4f)
			);
			var p2 = new Vector4(
				m_LensDistortion.intensity.value >= 0f ? theta : 1f / theta,
				sigma,
				1f / m_LensDistortion.scale.value,
				m_LensDistortion.intensity.value * 100f
			);

			material.SetVector(ShaderConstants._Distortion_Params1, p1);
			material.SetVector(ShaderConstants._Distortion_Params2, p2);

			if (m_LensDistortion.IsActive() && !isSceneView)
				material.EnableKeyword(ShaderKeywordStrings.Distortion);
		}

		private void SetupChromaticAberration(Material material)
		{
			material.SetFloat(ShaderConstants._Chroma_Params, m_ChromaticAberration.intensity.value * 0.05f);

			if (m_ChromaticAberration.IsActive())
				material.EnableKeyword(ShaderKeywordStrings.ChromaticAberration);
		}

		private void SetupVignette(Material material)
		{
			var color = m_Vignette.color.value;
			var center = m_Vignette.center.value;
			var aspectRatio = m_Descriptor.width / (float)m_Descriptor.height;
			var v1 = new Vector4(color.r, color.g, color.b, m_Vignette.rounded.value ? aspectRatio : 1f);
			var v2 = new Vector4(center.x, center.y, m_Vignette.intensity.value * 3f, m_Vignette.smoothness.value * 5f);
			material.SetVector(ShaderConstants._Vignette_Params1, v1);
			material.SetVector(ShaderConstants._Vignette_Params2, v2);
		}

		private void SetupColorGrading(CommandBuffer cmd, ref RenderingData renderingData, Material material)
		{
			ref var postProcessingData = ref renderingData.postProcessingData;
			bool hdr = postProcessingData.gradingMode == ColorGradingMode.HighDynamicRange;
			int lutHeight = postProcessingData.lutSize;
			int lutWidth = lutHeight * lutHeight;

			float postExposureLinear = Mathf.Pow(2f, m_ColorAdjustments.postExposure.value);
			cmd.SetGlobalTexture(ShaderConstants._InternalLut, m_InternalLut.Identifier());
			material.SetVector(ShaderConstants._Lut_Params, new Vector4(1f / lutWidth, 1f / lutHeight, lutHeight - 1f, postExposureLinear));
			material.SetTexture(ShaderConstants._UserLut, m_ColorLookup.texture.value);
			material.SetVector(ShaderConstants._UserLut_Params, !m_ColorLookup.IsActive()
				? Vector4.zero
				: new Vector4(1f / m_ColorLookup.texture.value.width,
							  1f / m_ColorLookup.texture.value.height,
							  m_ColorLookup.texture.value.height - 1f,
							  m_ColorLookup.contribution.value)
			);

			var customParams = new Vector4(m_CustomColorGrading.end.value, 0f, Mathf.Pow(2f, m_CustomColorGrading.expLevel.value), 0f);
			if (m_CustomColorGrading.IsActive())
			{
				customParams.y = 1f / (m_CustomColorGrading.end.value - m_CustomColorGrading.begin.value);
				if (m_CustomColorGrading.debugFlag.value)
				{
					customParams.w = 1f;
				}
			}
			material.SetVector(ShaderConstants._CustomColorGrading_Params, customParams);

			if (hdr)
			{
				material.EnableKeyword(ShaderKeywordStrings.HDRGrading);
			}
			else
			{
				switch (m_Tonemapping.mode.value)
				{
					case TonemappingMode.CustomRP_Compatible:
						material.EnableKeyword(ShaderKeywordStrings.TonemapCustom);
						m_HableCurve.Init(m_Tonemapping.toeStrength.value, m_Tonemapping.toeLength.value, m_Tonemapping.shoulderStrength.value, m_Tonemapping.shoulderLength.value, m_Tonemapping.shoulderAngle.value, m_Tonemapping.gamma.value);
						material.SetVector("_CustomToneCurve", m_HableCurve.uniforms.curve);
						material.SetVector("_ToeSegmentA", m_HableCurve.uniforms.toeSegmentA);
						material.SetVector("_ToeSegmentB", m_HableCurve.uniforms.toeSegmentB);
						material.SetVector("_MidSegmentA", m_HableCurve.uniforms.midSegmentA);
						material.SetVector("_MidSegmentB", m_HableCurve.uniforms.midSegmentB);
						material.SetVector("_ShoSegmentA", m_HableCurve.uniforms.shoSegmentA);
						material.SetVector("_ShoSegmentB", m_HableCurve.uniforms.shoSegmentB);
						break;
					case TonemappingMode.ACES:
						material.EnableKeyword(ShaderKeywordStrings.TonemapACES);
						break;
					case TonemappingMode.Neutral:
						material.EnableKeyword(ShaderKeywordStrings.TonemapNeutral);
						break;
				}
			}
		}

		private void SetupGrain(in CameraData cameraData, Material material)
		{
			if (!m_HasFinalPass && m_FilmGrain.IsActive())
			{
				material.EnableKeyword(ShaderKeywordStrings.FilmGrain);
				PostProcessUtils.ConfigureFilmGrain(
					m_Data,
					m_FilmGrain,
					cameraData.pixelWidth, cameraData.pixelHeight,
					material
				);
			}
		}

		private void SetupDithering(in CameraData cameraData, Material material)
		{
			if (!m_HasFinalPass && cameraData.isDitheringEnabled)
			{
				material.EnableKeyword(ShaderKeywordStrings.Dithering);
				m_DitheringTextureIndex = PostProcessUtils.ConfigureDithering(
					m_Data,
					m_DitheringTextureIndex,
					cameraData.pixelWidth, cameraData.pixelHeight,
					material
				);
			}
		}

		private void SetupCustomHeatHaze(CommandBuffer cmd, int source, Material uberMaterial)
		{
			var desc = m_Descriptor;
			desc.depthBufferBits = 0;
			desc.msaaSamples = 1;
			desc.graphicsFormat = m_DefaultHDRFormat;
			int temp = ShaderConstants._CustomBlurTempTexture;
			cmd.GetTemporaryRT(temp, desc, FilterMode.Bilinear);
			cmd.Blit(source, temp);
			m_Materials.customBlur.SetVector(ShaderConstants._CustomBlur_Params, new Vector4(m_CustomHeatHaze.cycleU.value, m_CustomHeatHaze.cycleV.value, m_CustomHeatHaze.cycle.value, m_CustomHeatHaze.intensity.value));
			m_Materials.customBlur.SetVector(ShaderConstants._CustomBlur_Params2, new Vector4(m_CustomHeatHaze.beginToApply.value, 1f / Mathf.Max(m_CustomHeatHaze.beginFadeWidth.value, 0.01f), 0f, 0f));
			Blit(cmd, temp, source, m_Materials.customBlur, 2);
			cmd.ReleaseTemporaryRT(temp);
		}

		private void SetupCustomRadialBlur(CommandBuffer cmd, int source, Material uberMaterial)
		{
			var desc = m_Descriptor;
			desc.depthBufferBits = 0;
			desc.msaaSamples = 1;
			desc.graphicsFormat = m_DefaultHDRFormat;
			int temp = ShaderConstants._CustomBlurTempTexture;
			cmd.GetTemporaryRT(temp, desc, FilterMode.Bilinear);
			cmd.Blit(source, temp);
			m_Materials.customRadialBlur.SetVector(ShaderConstants._CustomBlur_Params, new Vector4(m_CustomRadialBlur.centerU.value, m_CustomRadialBlur.centerV.value, 0f, m_CustomRadialBlur.intensity.value));
			m_Materials.customRadialBlur.SetVector(ShaderConstants._CustomBlur_Params2, new Vector4(m_CustomRadialBlur.beginAlpha.value, m_CustomRadialBlur.endAlpha.value, m_CustomRadialBlur.sampleCount.value, 1f / (m_CustomRadialBlur.sampleCount.value - 1f)));
			Blit(cmd, temp, source, m_Materials.customRadialBlur, 3);
			cmd.ReleaseTemporaryRT(temp);
		}

		private void SetupCustomSystemBlur(CommandBuffer cmd, int source, Material uberMaterial, bool bloomActive)
		{
			var material = m_Materials.customBlur;
			var desc = m_Descriptor;
			desc.depthBufferBits = 0;
			desc.msaaSamples = 1;
			desc.graphicsFormat = m_DefaultHDRFormat;
			int temp = ShaderConstants._CustomBlurTempTexture;
			cmd.GetTemporaryRT(temp, desc, FilterMode.Bilinear);
			for (int i = m_CustomBlurTimes; i > 0; i--)
			{
				Blit(cmd, source, temp, material, 0);
				Blit(cmd, temp, source, material, 1);
			}
			cmd.ReleaseTemporaryRT(temp);
			if (bloomActive)
			{
				var bloomDesc = m_Descriptor;
				bloomDesc.depthBufferBits = 0;
				bloomDesc.msaaSamples = 1;
				bloomDesc.width = m_Descriptor.width >> 1;
				bloomDesc.height = m_Descriptor.height >> 1;
				bloomDesc.graphicsFormat = m_DefaultHDRFormat;
				cmd.GetTemporaryRT(temp, bloomDesc, FilterMode.Bilinear);
				for (int j = m_CustomBlurTimes; j > 0; j--)
				{
					Blit(cmd, ShaderConstants._BloomMipUp[0], temp, material, 0);
					Blit(cmd, temp, ShaderConstants._BloomMipUp[0], material, 1);
				}
			}
		}

		private void SetupCustomGradationFilter(Material material)
		{
			Color color = m_CustomGradationFilter.color.value.linear;
			Vector2 center = m_CustomGradationFilter.vignetteCenter.value;
			Vector4 v1 = new Vector4(color.r, color.g, color.b, m_CustomGradationFilter.alpha.value);
			Vector4 v2 = new Vector4(center.x, center.y, m_CustomGradationFilter.vignetteIntensity.value * 3f, m_CustomGradationFilter.vignetteSmoothness.value * 5f);
			material.SetVector(ShaderConstants._CustomGradationFilter_Params1, v1);
			material.SetVector(ShaderConstants._CustomGradationFilter_Params2, v2);
		}

		private void RenderFinalPass(CommandBuffer cmd, ref RenderingData renderingData)
		{
			ref var cameraData = ref renderingData.cameraData;
			var material = m_Materials.finalPass;
			material.shaderKeywords = null;

			if (cameraData.antialiasing == AntialiasingMode.FastApproximateAntialiasing)
				material.EnableKeyword(ShaderKeywordStrings.Fxaa);

			if (cameraData.antialiasing == AntialiasingMode.CustomFxaa)
			{
				material.EnableKeyword(ShaderKeywordStrings.Fxaa);
				material.EnableKeyword("_CUSTOM_FXAA");
			}

			if (cameraData.antialiasing == AntialiasingMode.CustomFxaa_IgnoreChara)
			{
				material.EnableKeyword(ShaderKeywordStrings.Fxaa);
				material.EnableKeyword("_CUSTOM_FXAA");
				material.EnableKeyword("_USE_CHARA_MASK");
			}

			PostProcessUtils.SetSourceSize(cmd, cameraData.cameraTargetDescriptor);

			SetupGrain(cameraData, material);
			SetupDithering(cameraData, material);

			if (RequireSRGBConversionBlitToBackBuffer(cameraData))
				material.EnableKeyword(ShaderKeywordStrings.LinearToSRGBConversion);

			cmd.SetGlobalTexture(ShaderPropertyId.sourceTex, m_Source.Identifier());

			var colorLoadAction = cameraData.isDefaultViewport ? RenderBufferLoadAction.DontCare : RenderBufferLoadAction.Load;

			RenderTargetHandle cameraTargetHandle = RenderTargetHandle.GetCameraTarget(cameraData.xr);

			if (m_CaptureMode == CaptureMode.Capture)
			{
				if (m_CaptureTexture != null)
				{
					cmd.SetRenderTarget(m_CaptureTexture, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.DontCare);
					cmd.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.identity);
					cmd.SetViewport(m_CaptureTextureRect);
					cmd.DrawMesh(RenderingUtils.fullscreenMesh, Matrix4x4.identity, material);
					m_CaptureTextureHasBeenRendered = true;
				}
			}

			if (cameraData.xr.enabled)
			{
				RenderTargetIdentifier cameraTarget = cameraTargetHandle.Identifier();
				bool isRenderToBackBufferTarget = cameraTarget == cameraData.xr.renderTarget && !cameraData.xr.renderTargetIsRenderTexture;
				bool yflip = isRenderToBackBufferTarget && SystemInfo.graphicsUVStartsAtTop;
				Vector4 scaleBias = yflip ? new Vector4(1, -1, 0, 1) : new Vector4(1, 1, 0, 0);
				cmd.SetRenderTarget(new RenderTargetIdentifier(cameraTarget, 0, CubemapFace.Unknown, -1), colorLoadAction, RenderBufferStoreAction.Store, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.DontCare);
				cmd.SetViewport(cameraData.pixelRect);
				cmd.SetGlobalVector(ShaderPropertyId.scaleBias, scaleBias);
				cmd.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Quads, 4, 1, null);
			}
			else
			{
				RenderTargetIdentifier cameraTarget = (cameraData.targetTexture != null) ? new RenderTargetIdentifier(cameraData.targetTexture) : cameraTargetHandle.Identifier();
				cmd.SetRenderTarget(cameraTarget, colorLoadAction, RenderBufferStoreAction.Store, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.DontCare);
				cmd.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.identity);
				cmd.SetViewport(cameraData.pixelRect);
				cmd.DrawMesh(RenderingUtils.fullscreenMesh, Matrix4x4.identity, material);
				cmd.SetViewProjectionMatrices(cameraData.camera.worldToCameraMatrix, cameraData.camera.projectionMatrix);
			}
		}

		private void RenderFinalPassAsCopyCapture(CommandBuffer cmd, ref RenderingData renderingData)
		{
			if (m_CaptureTexture != null)
			{
				var material = m_Materials.finalPass;
				material.shaderKeywords = null;
				var colorLoadAction = renderingData.cameraData.isDefaultViewport ? RenderBufferLoadAction.DontCare : RenderBufferLoadAction.Load;
				RenderTargetIdentifier cameraTarget = (renderingData.cameraData.targetTexture != null) ? new RenderTargetIdentifier(renderingData.cameraData.targetTexture) : (RenderTargetIdentifier)BuiltinRenderTextureType.CameraTarget;
				cmd.SetRenderTarget(cameraTarget, colorLoadAction, RenderBufferStoreAction.Store, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.DontCare);
				if (!m_CaptureTextureHasBeenRendered)
				{
					cmd.ClearRenderTarget(false, true, Color.black);
				}
				else
				{
					cmd.SetGlobalTexture(ShaderPropertyId.sourceTex, m_CaptureTexture);
					cmd.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.identity);
					cmd.SetViewport(renderingData.cameraData.pixelRect);
					cmd.DrawMesh(RenderingUtils.fullscreenMesh, Matrix4x4.identity, material);
					cmd.SetViewProjectionMatrices(renderingData.cameraData.camera.worldToCameraMatrix, renderingData.cameraData.camera.projectionMatrix);
				}
			}
		}
	}
}
