using UnityEngine.Profiling;
using static Unity.Mathematics.math;
using System.Runtime.CompilerServices;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine.Experimental.Rendering;

namespace UnityEngine.Rendering.Universal.Internal
{
	internal class DeferredLights
	{
		internal static class ShaderConstants
		{
			public static readonly int _LitStencilRef = Shader.PropertyToID("_LitStencilRef");
			public static readonly int _LitStencilReadMask = Shader.PropertyToID("_LitStencilReadMask");
			public static readonly int _LitStencilWriteMask = Shader.PropertyToID("_LitStencilWriteMask");
			public static readonly int _SimpleLitStencilRef = Shader.PropertyToID("_SimpleLitStencilRef");
			public static readonly int _SimpleLitStencilReadMask = Shader.PropertyToID("_SimpleLitStencilReadMask");
			public static readonly int _SimpleLitStencilWriteMask = Shader.PropertyToID("_SimpleLitStencilWriteMask");
			public static readonly int _StencilRef = Shader.PropertyToID("_StencilRef");
			public static readonly int _StencilReadMask = Shader.PropertyToID("_StencilReadMask");
			public static readonly int _StencilWriteMask = Shader.PropertyToID("_StencilWriteMask");
			public static readonly int _LitPunctualStencilRef = Shader.PropertyToID("_LitPunctualStencilRef");
			public static readonly int _LitPunctualStencilReadMask = Shader.PropertyToID("_LitPunctualStencilReadMask");
			public static readonly int _LitPunctualStencilWriteMask = Shader.PropertyToID("_LitPunctualStencilWriteMask");
			public static readonly int _SimpleLitPunctualStencilRef = Shader.PropertyToID("_SimpleLitPunctualStencilRef");
			public static readonly int _SimpleLitPunctualStencilReadMask = Shader.PropertyToID("_SimpleLitPunctualStencilReadMask");
			public static readonly int _SimpleLitPunctualStencilWriteMask = Shader.PropertyToID("_SimpleLitPunctualStencilWriteMask");
			public static readonly int _LitDirStencilRef = Shader.PropertyToID("_LitDirStencilRef");
			public static readonly int _LitDirStencilReadMask = Shader.PropertyToID("_LitDirStencilReadMask");
			public static readonly int _LitDirStencilWriteMask = Shader.PropertyToID("_LitDirStencilWriteMask");
			public static readonly int _SimpleLitDirStencilRef = Shader.PropertyToID("_SimpleLitDirStencilRef");
			public static readonly int _SimpleLitDirStencilReadMask = Shader.PropertyToID("_SimpleLitDirStencilReadMask");
			public static readonly int _SimpleLitDirStencilWriteMask = Shader.PropertyToID("_SimpleLitDirStencilWriteMask");
			public static readonly int _ClearStencilRef = Shader.PropertyToID("_ClearStencilRef");
			public static readonly int _ClearStencilReadMask = Shader.PropertyToID("_ClearStencilReadMask");
			public static readonly int _ClearStencilWriteMask = Shader.PropertyToID("_ClearStencilWriteMask");
			public static readonly int UDepthRanges = Shader.PropertyToID("UDepthRanges");
			public static readonly int _DepthRanges = Shader.PropertyToID("_DepthRanges");
			public static readonly int _DownsamplingWidth = Shader.PropertyToID("_DownsamplingWidth");
			public static readonly int _DownsamplingHeight = Shader.PropertyToID("_DownsamplingHeight");
			public static readonly int _SourceShiftX = Shader.PropertyToID("_SourceShiftX");
			public static readonly int _SourceShiftY = Shader.PropertyToID("_SourceShiftY");
			public static readonly int _TileShiftX = Shader.PropertyToID("_TileShiftX");
			public static readonly int _TileShiftY = Shader.PropertyToID("_TileShiftY");
			public static readonly int _tileXCount = Shader.PropertyToID("_tileXCount");
			public static readonly int _DepthRangeOffset = Shader.PropertyToID("_DepthRangeOffset");
			public static readonly int _BitmaskTex = Shader.PropertyToID("_BitmaskTex");
			public static readonly int UTileList = Shader.PropertyToID("UTileList");
			public static readonly int _TileList = Shader.PropertyToID("_TileList");
			public static readonly int UPunctualLightBuffer = Shader.PropertyToID("UPunctualLightBuffer");
			public static readonly int _PunctualLightBuffer = Shader.PropertyToID("_PunctualLightBuffer");
			public static readonly int URelLightList = Shader.PropertyToID("URelLightList");
			public static readonly int _RelLightList = Shader.PropertyToID("_RelLightList");
			public static readonly int _TilePixelWidth = Shader.PropertyToID("_TilePixelWidth");
			public static readonly int _TilePixelHeight = Shader.PropertyToID("_TilePixelHeight");
			public static readonly int _InstanceOffset = Shader.PropertyToID("_InstanceOffset");
			public static readonly int _DepthTex = Shader.PropertyToID("_DepthTex");
			public static readonly int _DepthTexSize = Shader.PropertyToID("_DepthTexSize");
			public static readonly int _ScreenSize = Shader.PropertyToID("_ScreenSize");
			public static readonly int _ScreenToWorld = Shader.PropertyToID("_ScreenToWorld");
			public static readonly int _unproject0 = Shader.PropertyToID("_unproject0");
			public static readonly int _unproject1 = Shader.PropertyToID("_unproject1");
			public static int _MainLightPosition = Shader.PropertyToID("_MainLightPosition");
			public static int _MainLightColor = Shader.PropertyToID("_MainLightColor");
			public static int _SpotLightScale = Shader.PropertyToID("_SpotLightScale");
			public static int _SpotLightBias = Shader.PropertyToID("_SpotLightBias");
			public static int _SpotLightGuard = Shader.PropertyToID("_SpotLightGuard");
			public static int _LightPosWS = Shader.PropertyToID("_LightPosWS");
			public static int _LightColor = Shader.PropertyToID("_LightColor");
			public static int _LightAttenuation = Shader.PropertyToID("_LightAttenuation");
			public static int _LightOcclusionProbInfo = Shader.PropertyToID("_LightOcclusionProbInfo");
			public static int _LightDirection = Shader.PropertyToID("_LightDirection");
			public static int _LightFlags = Shader.PropertyToID("_LightFlags");
			public static int _ShadowLightIndex = Shader.PropertyToID("_ShadowLightIndex");
		}

		private struct CullLightsJob : IJob
		{
			public DeferredTiler tiler;
			[ReadOnly]
			[NativeDisableContainerSafetyRestriction]
			public NativeArray<DeferredTiler.PrePunctualLight> prePunctualLights;
			[NativeDisableContainerSafetyRestriction]
			[ReadOnly]
			public NativeArray<ushort> coarseTiles;
			[ReadOnly]
			[NativeDisableContainerSafetyRestriction]
			public NativeArray<uint> coarseTileHeaders;
			public int coarseHeaderOffset;
			public int istart;
			public int iend;
			public int jstart;
			public int jend;
			public void Execute()
			{
				int coarseTileOffset = (int)coarseTileHeaders[coarseHeaderOffset + 0];
				int coarseVisLightCount = (int)coarseTileHeaders[coarseHeaderOffset + 1];

				if (tiler.TilerLevel != 0)
				{
					tiler.CullIntermediateLights(
						ref prePunctualLights,
						ref coarseTiles, coarseTileOffset, coarseVisLightCount,
						istart, iend, jstart, jend
					);
				}
				else
				{
					tiler.CullFinalLights(
						ref prePunctualLights,
						ref coarseTiles, coarseTileOffset, coarseVisLightCount,
						istart, iend, jstart, jend
					);
				}
			}
		}

		private struct DrawCall
		{
			public ComputeBuffer tileList;
			public ComputeBuffer punctualLightBuffer;
			public ComputeBuffer relLightList;
			public int tileListSize;
			public int punctualLightBufferSize;
			public int relLightListSize;
			public int instanceOffset;
			public int instanceCount;
		}

		internal enum GBufferHandles
		{
			DepthAsColor,
			Albedo,
			SpecularMetallic,
			NormalSmoothness,
			Lighting,
			ShadowMask,
			Count
		}

		private static readonly string k_SetupLights = "SetupLights";
		private static readonly string k_DeferredPass = "Deferred Pass";
		private static readonly string k_TileDepthInfo = "Tile Depth Info";
		private static readonly string k_DeferredTiledPass = "Deferred Shading (Tile-Based)";
		private static readonly string k_DeferredStencilPass = "Deferred Shading (Stencil)";
		private static readonly string k_DeferredFogPass = "Deferred Fog";
		private static readonly string k_ClearStencilPartial = "Clear Stencil Partial";
		private static readonly string k_SetupLightConstants = "Setup Light Constants";
		private static readonly float kStencilShapeGuard = 1.06067f;
		private static readonly ProfilingSampler m_ProfilingSetupLights = new ProfilingSampler(k_SetupLights);
		private static readonly ProfilingSampler m_ProfilingDeferredPass = new ProfilingSampler(k_DeferredPass);
		private static readonly ProfilingSampler m_ProfilingTileDepthInfo = new ProfilingSampler(k_TileDepthInfo);
		private static readonly ProfilingSampler m_ProfilingSetupLightConstants = new ProfilingSampler(k_SetupLightConstants);
		internal bool UseRenderPass { get; set; }
		internal bool HasDepthPrepass { get; set; }
		internal bool IsOverlay { get; set; }
		internal bool AccurateGbufferNormals { get; set; }
		internal bool TiledDeferredShading { get; set; }
		internal MixedLightingSetup MixedLightingSetup { get; set; }
		internal bool UseJobSystem { get; set; }
		internal int RenderWidth { get; set; }
		internal int RenderHeight { get; set; }
		internal RenderTargetHandle[] GbufferAttachments { get; set; }
		internal RenderTargetHandle DepthAttachment { get; set; }
		internal RenderTargetHandle DepthCopyTexture { get; set; }
		internal RenderTargetHandle DepthInfoTexture { get; set; }
		internal RenderTargetHandle TileDepthInfoTexture { get; set; }
		internal RenderTargetIdentifier[] GbufferAttachmentIdentifiers { get; set; }
		internal RenderTargetIdentifier DepthAttachmentIdentifier { get; set; }
		internal RenderTargetIdentifier DepthCopyTextureIdentifier { get; set; }
		internal RenderTargetIdentifier DepthInfoTextureIdentifier { get; set; }
		internal RenderTargetIdentifier TileDepthInfoTextureIdentifier { get; set; }

		private int m_CachedRenderWidth;
		private int m_CachedRenderHeight;
		private Matrix4x4 m_CachedProjectionMatrix;
		private DeferredTiler[] m_Tilers;
		private int[] m_TileDataCapacities;
		private bool m_HasTileVisLights;
		private NativeArray<ushort> m_stencilVisLights;
		private NativeArray<ushort> m_stencilVisLightOffsets;
		private AdditionalLightsShadowCasterPass m_AdditionalLightsShadowCasterPass;
		private Mesh m_SphereMesh;
		private Mesh m_HemisphereMesh;
		private Mesh m_FullscreenMesh;
		private int m_MaxDepthRangePerBatch;
		private int m_MaxTilesPerBatch;
		private int m_MaxPunctualLightPerBatch;
		private int m_MaxRelLightIndicesPerBatch;
		private Material m_TileDepthInfoMaterial;
		private Material m_TileDeferredMaterial;
		private Material m_StencilDeferredMaterial;
		private Matrix4x4[] m_ScreenToWorld = new Matrix4x4[2];
		private ProfilingSampler m_ProfilingSamplerDeferredTiledPass = new ProfilingSampler(k_DeferredTiledPass);
		private ProfilingSampler m_ProfilingSamplerDeferredStencilPass = new ProfilingSampler(k_DeferredStencilPass);
		private ProfilingSampler m_ProfilingSamplerDeferredFogPass = new ProfilingSampler(k_DeferredFogPass);
		private ProfilingSampler m_ProfilingSamplerClearStencilPartialPass = new ProfilingSampler(k_ClearStencilPartial);
		internal int GbufferDepthIndex
		{
			get
			{
				return UseRenderPass ? 0 : -1;
			}
		}

		internal int GBufferAlbedoIndex
		{
			get
			{
				return GbufferDepthIndex + 1;
			}
		}

		internal int GBufferSpecularMetallicIndex
		{
			get
			{
				return GBufferAlbedoIndex + 1;
			}
		}

		internal int GBufferNormalSmoothnessIndex
		{
			get
			{
				return GBufferSpecularMetallicIndex + 1;
			}
		}

		internal int GBufferLightingIndex
		{
			get
			{
				return GBufferNormalSmoothnessIndex + 1;
			}
		}

		internal int GBufferShadowMask
		{
			get
			{
				return UseShadowMask ? GBufferLightingIndex + 1 : -1;
			}
		}

		internal int GBufferSliceCount
		{
			get
			{
				return 4 + (UseRenderPass ? 1 : 0) + (UseShadowMask ? 1 : 0);
			}
		}

		internal bool UseShadowMask
		{
			get
			{
				return this.MixedLightingSetup == MixedLightingSetup.Subtractive;
			}
		}

		internal GraphicsFormat GetGBufferFormat(int index)
		{
			if (index == GBufferAlbedoIndex)
				return QualitySettings.activeColorSpace == ColorSpace.Linear ? GraphicsFormat.R8G8B8A8_SRGB : GraphicsFormat.R8G8B8A8_UNorm;
			else if (index == GBufferSpecularMetallicIndex)
				return QualitySettings.activeColorSpace == ColorSpace.Linear ? GraphicsFormat.R8G8B8A8_SRGB : GraphicsFormat.R8G8B8A8_UNorm;
			else if (index == GBufferNormalSmoothnessIndex)
				return this.AccurateGbufferNormals ? GraphicsFormat.R8G8B8A8_UNorm : GraphicsFormat.R8G8B8A8_SNorm;
			else if (index == GBufferLightingIndex)
				return GraphicsFormat.None;
			else if (index == GbufferDepthIndex)
				return GraphicsFormat.R32_SFloat;
			else if (index == GBufferShadowMask)
				return GraphicsFormat.R8G8B8A8_UNorm;
			else
				return GraphicsFormat.None;
		}

		internal DeferredLights(Material tileDepthInfoMaterial, Material tileDeferredMaterial, Material stencilDeferredMaterial)
		{
			DeferredConfig.IsOpenGL = SystemInfo.graphicsDeviceType == GraphicsDeviceType.OpenGLCore || SystemInfo.graphicsDeviceType == GraphicsDeviceType.OpenGLES2 || SystemInfo.graphicsDeviceType == GraphicsDeviceType.OpenGLES3;
			m_TileDepthInfoMaterial = tileDepthInfoMaterial;
			m_TileDeferredMaterial = tileDeferredMaterial;
			m_StencilDeferredMaterial = stencilDeferredMaterial;
			if (m_TileDeferredMaterial != null)
			{
				m_TileDeferredMaterial.SetInt(ShaderConstants._LitStencilRef, (int)StencilUsage.MaterialLit);
				m_TileDeferredMaterial.SetInt(ShaderConstants._LitStencilReadMask, (int)StencilUsage.MaterialMask);
				m_TileDeferredMaterial.SetInt(ShaderConstants._LitStencilWriteMask, 0);
				m_TileDeferredMaterial.SetInt(ShaderConstants._SimpleLitStencilRef, (int)StencilUsage.MaterialSimpleLit);
				m_TileDeferredMaterial.SetInt(ShaderConstants._SimpleLitStencilReadMask, (int)StencilUsage.MaterialMask);
				m_TileDeferredMaterial.SetInt(ShaderConstants._SimpleLitStencilWriteMask, 0);
			}

			if (m_StencilDeferredMaterial != null)
			{
				m_StencilDeferredMaterial.SetInt(ShaderConstants._StencilRef, (int)StencilUsage.MaterialUnlit);
				m_StencilDeferredMaterial.SetInt(ShaderConstants._StencilReadMask, (int)StencilUsage.MaterialMask);
				m_StencilDeferredMaterial.SetInt(ShaderConstants._StencilWriteMask, (int)StencilUsage.StencilLight);
				m_StencilDeferredMaterial.SetInt(ShaderConstants._LitPunctualStencilRef, (int)(StencilUsage.StencilLight | StencilUsage.MaterialLit));
				m_StencilDeferredMaterial.SetInt(ShaderConstants._LitPunctualStencilReadMask, (int)(StencilUsage.StencilLight | StencilUsage.MaterialMask));
				m_StencilDeferredMaterial.SetInt(ShaderConstants._LitPunctualStencilWriteMask, (int)StencilUsage.StencilLight);
				m_StencilDeferredMaterial.SetInt(ShaderConstants._SimpleLitPunctualStencilRef, (int)(StencilUsage.StencilLight | StencilUsage.MaterialSimpleLit));
				m_StencilDeferredMaterial.SetInt(ShaderConstants._SimpleLitPunctualStencilReadMask, (int)(StencilUsage.StencilLight | StencilUsage.MaterialMask));
				m_StencilDeferredMaterial.SetInt(ShaderConstants._SimpleLitPunctualStencilWriteMask, (int)StencilUsage.StencilLight);
				m_StencilDeferredMaterial.SetInt(ShaderConstants._LitDirStencilRef, (int)StencilUsage.MaterialLit);
				m_StencilDeferredMaterial.SetInt(ShaderConstants._LitDirStencilReadMask, (int)StencilUsage.MaterialMask);
				m_StencilDeferredMaterial.SetInt(ShaderConstants._LitDirStencilWriteMask, 0);
				m_StencilDeferredMaterial.SetInt(ShaderConstants._SimpleLitDirStencilRef, (int)StencilUsage.MaterialSimpleLit);
				m_StencilDeferredMaterial.SetInt(ShaderConstants._SimpleLitDirStencilReadMask, (int)StencilUsage.MaterialMask);
				m_StencilDeferredMaterial.SetInt(ShaderConstants._SimpleLitDirStencilWriteMask, 0);
				m_StencilDeferredMaterial.SetInt(ShaderConstants._ClearStencilRef, (int)StencilUsage.MaterialUnlit);
				m_StencilDeferredMaterial.SetInt(ShaderConstants._ClearStencilReadMask, (int)StencilUsage.MaterialMask);
				m_StencilDeferredMaterial.SetInt(ShaderConstants._ClearStencilWriteMask, (int)StencilUsage.MaterialMask);
			}

			m_MaxDepthRangePerBatch = (DeferredConfig.UseCBufferForDepthRange ? DeferredConfig.kPreferredCBufferSize : DeferredConfig.kPreferredStructuredBufferSize) / sizeof(uint);
			int tileDataSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(TileData));
			m_MaxTilesPerBatch = tileDataSize != 0 ? (DeferredConfig.UseCBufferForTileList ? DeferredConfig.kPreferredCBufferSize : DeferredConfig.kPreferredStructuredBufferSize) / tileDataSize : 0;
			int punctualLightDataSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(PunctualLightData));
			m_MaxPunctualLightPerBatch = punctualLightDataSize != 0 ? (DeferredConfig.UseCBufferForLightData ? DeferredConfig.kPreferredCBufferSize : DeferredConfig.kPreferredStructuredBufferSize) / punctualLightDataSize : 0;
			m_MaxRelLightIndicesPerBatch = (DeferredConfig.UseCBufferForLightList ? DeferredConfig.kPreferredCBufferSize : DeferredConfig.kPreferredStructuredBufferSize) / sizeof(uint);
			m_Tilers = new DeferredTiler[DeferredConfig.kTilerDepth];
			m_TileDataCapacities = new int[DeferredConfig.kTilerDepth];
			m_Tilers[0] = new DeferredTiler(DeferredConfig.kTilePixelWidth, DeferredConfig.kTilePixelHeight, DeferredConfig.kAvgLightPerTile, 0);
			m_TileDataCapacities[0] = 0;
			m_Tilers[1] = new DeferredTiler(DeferredConfig.kTilePixelWidth * DeferredConfig.kTilerSubdivisions, DeferredConfig.kTilePixelHeight * DeferredConfig.kTilerSubdivisions, DeferredConfig.kAvgLightPerTile * DeferredConfig.kTilerSubdivisions * DeferredConfig.kTilerSubdivisions, 1);
			m_TileDataCapacities[1] = 0;
			m_Tilers[2] = new DeferredTiler(DeferredConfig.kTilePixelWidth * DeferredConfig.kTilerSubdivisions * DeferredConfig.kTilerSubdivisions, DeferredConfig.kTilePixelHeight * DeferredConfig.kTilerSubdivisions * DeferredConfig.kTilerSubdivisions, DeferredConfig.kAvgLightPerTile * DeferredConfig.kTilerSubdivisions * DeferredConfig.kTilerSubdivisions * DeferredConfig.kTilerSubdivisions * DeferredConfig.kTilerSubdivisions, 2);
			m_TileDataCapacities[2] = 0;
			AccurateGbufferNormals = true;
			TiledDeferredShading = true;
			UseJobSystem = true;
			m_HasTileVisLights = false;
		}

		internal unsafe ref DeferredTiler GetTiler(int i)
		{
			return ref m_Tilers[i];
		}

		internal void SetupLights(ScriptableRenderContext context, ref RenderingData renderingData)
		{
			DeferredShaderData.instance.ResetBuffers();

			this.RenderWidth = renderingData.cameraData.cameraTargetDescriptor.width;
			this.RenderHeight = renderingData.cameraData.cameraTargetDescriptor.height;

			if (this.TiledDeferredShading)
			{
				if (m_CachedRenderWidth != renderingData.cameraData.cameraTargetDescriptor.width
					|| m_CachedRenderHeight != renderingData.cameraData.cameraTargetDescriptor.height
					|| m_CachedProjectionMatrix != renderingData.cameraData.camera.projectionMatrix)
				{
					m_CachedRenderWidth = renderingData.cameraData.cameraTargetDescriptor.width;
					m_CachedRenderHeight = renderingData.cameraData.cameraTargetDescriptor.height;
					m_CachedProjectionMatrix = renderingData.cameraData.camera.projectionMatrix;

					for (int tilerIndex = 0; tilerIndex < m_Tilers.Length; ++tilerIndex)
					{
						m_Tilers[tilerIndex].PrecomputeTiles(renderingData.cameraData.camera.projectionMatrix,
							renderingData.cameraData.camera.orthographic, m_CachedRenderWidth, m_CachedRenderHeight);
					}
				}

				for (int tilerIndex = 0; tilerIndex < m_Tilers.Length; ++tilerIndex)
					m_Tilers[tilerIndex].Setup(m_TileDataCapacities[tilerIndex]);
			}

			NativeArray<DeferredTiler.PrePunctualLight> prePunctualLights;

			PrecomputeLights(
				out prePunctualLights,
				out m_stencilVisLights,
				out m_stencilVisLightOffsets,
				ref renderingData.lightData.visibleLights,
				renderingData.lightData.additionalLightsCount != 0 || renderingData.lightData.mainLightIndex >= 0,
				renderingData.cameraData.camera.worldToCameraMatrix,
				renderingData.cameraData.camera.orthographic,
				renderingData.cameraData.camera.nearClipPlane
			);

			{
				CommandBuffer cmd = CommandBufferPool.Get();
				using (new ProfilingScope(cmd, m_ProfilingSetupLightConstants))
				{
					SetupShaderLightConstants(cmd, ref renderingData);

					CoreUtils.SetKeyword(cmd, ShaderKeywordStrings._GBUFFER_NORMALS_OCT, this.AccurateGbufferNormals);
					CoreUtils.SetKeyword(cmd, ShaderKeywordStrings.MixedLightingSubtractive, renderingData.lightData.supportsMixedLighting && this.MixedLightingSetup == MixedLightingSetup.Subtractive);
				}

				context.ExecuteCommandBuffer(cmd);
				CommandBufferPool.Release(cmd);
			}

			if (this.TiledDeferredShading)
			{
				SortLights(ref prePunctualLights);

				NativeArray<ushort> defaultIndices = new NativeArray<ushort>(prePunctualLights.Length, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
				for (int i = 0; i < prePunctualLights.Length; ++i)
					defaultIndices[i] = (ushort)i;

				NativeArray<uint> defaultHeaders = new NativeArray<uint>(2, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
				defaultHeaders[0] = 0;
				defaultHeaders[1] = (uint)prePunctualLights.Length;

				ref DeferredTiler coarsestTiler = ref m_Tilers[m_Tilers.Length - 1];
				if (m_Tilers.Length != 1)
				{
					NativeArray<JobHandle> jobHandles = new NativeArray<JobHandle>();
					int jobOffset = 0;
					int jobCount = 0;

					if (this.UseJobSystem)
					{
						int totalJobCount = 1;
						for (int t = m_Tilers.Length - 1; t > 0; --t)
						{
							ref DeferredTiler coarseTiler = ref m_Tilers[t];
							totalJobCount += coarseTiler.TileXCount * coarseTiler.TileYCount;
						}
						jobHandles = new NativeArray<JobHandle>(totalJobCount, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
					}

					CullLightsJob coarsestJob = new CullLightsJob
					{
						tiler = coarsestTiler,
						prePunctualLights = prePunctualLights,
						coarseTiles = defaultIndices,
						coarseTileHeaders = defaultHeaders,
						coarseHeaderOffset = 0,
						istart = 0,
						iend = coarsestTiler.TileXCount,
						jstart = 0,
						jend = coarsestTiler.TileYCount,
					};
					if (this.UseJobSystem)
					{
						jobHandles[jobCount++] = coarsestJob.Schedule();
						JobHandle.ScheduleBatchedJobs();
					}
					else
						coarsestJob.Execute();

					for (int t = m_Tilers.Length - 1; t > 0; --t)
					{
						ref DeferredTiler fineTiler = ref m_Tilers[t - 1];
						ref DeferredTiler coarseTiler = ref m_Tilers[t];
						int fineTileXCount = fineTiler.TileXCount;
						int fineTileYCount = fineTiler.TileYCount;
						int coarseTileXCount = coarseTiler.TileXCount;
						int coarseTileYCount = coarseTiler.TileYCount;
						int subdivX = (t == m_Tilers.Length - 1) ? coarseTileXCount : DeferredConfig.kTilerSubdivisions;
						int subdivY = (t == m_Tilers.Length - 1) ? coarseTileYCount : DeferredConfig.kTilerSubdivisions;
						int superCoarseTileXCount = subdivX != 0 ? (coarseTileXCount + subdivX - 1) / subdivX : 0;
						int superCoarseTileYCount = subdivY != 0 ? (coarseTileYCount + subdivY - 1) / subdivY : 0;
						NativeArray<ushort> coarseTiles = coarseTiler.Tiles;
						NativeArray<uint> coarseTileHeaders = coarseTiler.TileHeaders;
						int fineStepX = fineTiler.TilePixelWidth != 0 ? coarseTiler.TilePixelWidth / fineTiler.TilePixelWidth : 0;
						int fineStepY = fineTiler.TilePixelHeight != 0 ? coarseTiler.TilePixelHeight / fineTiler.TilePixelHeight : 0;

						for (int j = 0; j < coarseTileYCount; ++j)
						for (int i = 0; i < coarseTileXCount; ++i)
						{
							int fine_istart = i * fineStepX;
							int fine_jstart = j * fineStepY;
							int fine_iend = Mathf.Min(fine_istart + fineStepX, fineTileXCount);
							int fine_jend = Mathf.Min(fine_jstart + fineStepY, fineTileYCount);
							int coarseHeaderOffset = coarseTiler.GetTileHeaderOffset(i, j);

							CullLightsJob job = new CullLightsJob
							{
								tiler = m_Tilers[t-1],
								prePunctualLights = prePunctualLights,
								coarseTiles = coarseTiles,
								coarseTileHeaders = coarseTileHeaders,
								coarseHeaderOffset = coarseHeaderOffset,
								istart = fine_istart,
								iend = fine_iend,
								jstart = fine_jstart,
								jend = fine_jend,
							};

							if (this.UseJobSystem)
								jobHandles[jobCount++] = job.Schedule(jobHandles[jobOffset + (subdivX != 0 ? i / subdivX : 0) + (subdivY != 0 ? j / subdivY : 0) * superCoarseTileXCount]);
							else
								job.Execute();
						}

						jobOffset += superCoarseTileXCount * superCoarseTileYCount;
					}

					if (this.UseJobSystem)
					{
						JobHandle.CompleteAll(jobHandles);
						jobHandles.Dispose();
					}
				}
				else
				{
					coarsestTiler.CullFinalLights(
						ref prePunctualLights,
						ref defaultIndices, 0, prePunctualLights.Length,
						0, coarsestTiler.TileXCount, 0, coarsestTiler.TileYCount
					);
				}

				defaultIndices.Dispose();
				defaultHeaders.Dispose();
			}

			if (prePunctualLights.IsCreated)
				prePunctualLights.Dispose();
		}

		public void ResolveMixedLightingMode(ref RenderingData renderingData)
		{
			this.MixedLightingSetup = MixedLightingSetup.None;
			if (!renderingData.lightData.supportsMixedLighting)
				return;
			NativeArray<VisibleLight> visibleLights = renderingData.lightData.visibleLights;
			for (int lightIndex = 0; lightIndex < renderingData.lightData.visibleLights.Length; ++lightIndex)
			{
				Light light = visibleLights[lightIndex].light;
				if (light != null && light.bakingOutput.mixedLightingMode == MixedLightingMode.Subtractive && light.bakingOutput.lightmapBakeType == LightmapBakeType.Mixed && light.shadows != LightShadows.None)
				{
					this.MixedLightingSetup = MixedLightingSetup.Subtractive;
					break;
				}
			}
		}

		public bool IsRuntimeSupportedThisFrame()
		{
			return this.GBufferSliceCount <= SystemInfo.supportedRenderTargetCount && !DeferredConfig.IsOpenGL;
		}

		public void Setup(ref RenderingData renderingData, AdditionalLightsShadowCasterPass additionalLightsShadowCasterPass, bool hasDepthPrepass, bool isOverlay, RenderTargetHandle depthCopyTexture, RenderTargetHandle depthInfoTexture, RenderTargetHandle tileDepthInfoTexture, RenderTargetHandle depthAttachment, RenderTargetHandle[] gbufferHandles)
		{
			m_AdditionalLightsShadowCasterPass = additionalLightsShadowCasterPass;
			this.HasDepthPrepass = hasDepthPrepass;
			this.IsOverlay = isOverlay;
			this.DepthCopyTexture = depthCopyTexture;
			this.DepthInfoTexture = depthInfoTexture;
			this.TileDepthInfoTexture = tileDepthInfoTexture;
			if (this.GbufferAttachments == null || this.GbufferAttachments.Length != this.GBufferSliceCount)
				this.GbufferAttachments = new RenderTargetHandle[this.GBufferSliceCount];
			this.GbufferAttachments[this.GBufferAlbedoIndex] = gbufferHandles[(int)GBufferHandles.Albedo];
			this.GbufferAttachments[this.GBufferSpecularMetallicIndex] = gbufferHandles[(int)GBufferHandles.SpecularMetallic];
			this.GbufferAttachments[this.GBufferNormalSmoothnessIndex] = gbufferHandles[(int)GBufferHandles.NormalSmoothness];
			this.GbufferAttachments[this.GBufferLightingIndex] = gbufferHandles[(int)GBufferHandles.Lighting];
			if (this.GbufferDepthIndex >= 0)
				this.GbufferAttachments[this.GbufferDepthIndex] = gbufferHandles[(int)GBufferHandles.DepthAsColor];
			if (this.GBufferShadowMask >= 0)
				this.GbufferAttachments[this.GBufferShadowMask] = gbufferHandles[(int)GBufferHandles.ShadowMask];
			this.DepthAttachment = depthAttachment;
			this.DepthCopyTextureIdentifier = this.DepthCopyTexture.Identifier();
			this.DepthInfoTextureIdentifier = this.DepthInfoTexture.Identifier();
			this.TileDepthInfoTextureIdentifier = this.TileDepthInfoTexture.Identifier();
			if (this.GbufferAttachmentIdentifiers == null || this.GbufferAttachmentIdentifiers.Length != this.GbufferAttachments.Length)
				this.GbufferAttachmentIdentifiers = new RenderTargetIdentifier[this.GbufferAttachments.Length];
			for (int i = 0; i < this.GbufferAttachments.Length; ++i)
				this.GbufferAttachmentIdentifiers[i] = this.GbufferAttachments[i].Identifier();
			this.DepthAttachmentIdentifier = depthAttachment.Identifier();
			if (renderingData.cameraData.xr.enabled)
			{
				this.DepthCopyTextureIdentifier = new RenderTargetIdentifier(this.DepthCopyTextureIdentifier, 0, CubemapFace.Unknown, -1);
				this.DepthInfoTextureIdentifier = new RenderTargetIdentifier(this.DepthInfoTextureIdentifier, 0, CubemapFace.Unknown, -1);
				this.TileDepthInfoTextureIdentifier = new RenderTargetIdentifier(this.TileDepthInfoTextureIdentifier, 0, CubemapFace.Unknown, -1);
				for (int i = 0; i < this.GbufferAttachmentIdentifiers.Length; ++i)
					this.GbufferAttachmentIdentifiers[i] = new RenderTargetIdentifier(this.GbufferAttachmentIdentifiers[i], 0, CubemapFace.Unknown, -1);
				this.DepthAttachmentIdentifier = new RenderTargetIdentifier(this.DepthAttachmentIdentifier, 0, CubemapFace.Unknown, -1);
			}

			m_HasTileVisLights = this.TiledDeferredShading && CheckHasTileLights(ref renderingData.lightData.visibleLights);
		}

		public void OnCameraCleanup(CommandBuffer cmd)
		{
			CoreUtils.SetKeyword(cmd, ShaderKeywordStrings._GBUFFER_NORMALS_OCT, false);
			CoreUtils.SetKeyword(cmd, ShaderKeywordStrings.MixedLightingSubtractive, false);

			for (int tilerIndex = 0; tilerIndex < m_Tilers.Length; ++ tilerIndex)
			{
				m_TileDataCapacities[tilerIndex] = max(m_TileDataCapacities[tilerIndex], m_Tilers[tilerIndex].TileDataCapacity);
				m_Tilers[tilerIndex].OnCameraCleanup();
			}

			if (m_stencilVisLights.IsCreated)
				m_stencilVisLights.Dispose();
			if (m_stencilVisLightOffsets.IsCreated)
				m_stencilVisLightOffsets.Dispose();
		}

		internal static StencilState OverwriteStencil(StencilState s, int stencilWriteMask)
		{
			if (!s.enabled)
			{
				return new StencilState(true, 0, (byte)stencilWriteMask, CompareFunction.Always, StencilOp.Replace, StencilOp.Keep, StencilOp.Keep, CompareFunction.Always, StencilOp.Replace, StencilOp.Keep, StencilOp.Keep);
			}

			CompareFunction funcFront = s.compareFunctionFront != CompareFunction.Disabled ? s.compareFunctionFront : CompareFunction.Always;
			CompareFunction funcBack = s.compareFunctionBack != CompareFunction.Disabled ? s.compareFunctionBack : CompareFunction.Always;
			StencilOp passFront = s.passOperationFront;
			StencilOp failFront = s.failOperationFront;
			StencilOp zfailFront = s.zFailOperationFront;
			StencilOp passBack = s.passOperationBack;
			StencilOp failBack = s.failOperationBack;
			StencilOp zfailBack = s.zFailOperationBack;
			return new StencilState(true, (byte)(s.readMask & 0x0F), (byte)(s.writeMask | stencilWriteMask), funcFront, passFront, failFront, zfailFront, funcBack, passBack, failBack, zfailBack);
		}

		internal static RenderStateBlock OverwriteStencil(RenderStateBlock block, int stencilWriteMask, int stencilRef)
		{
			if (!block.stencilState.enabled)
			{
				block.stencilState = new StencilState(true, 0, (byte)stencilWriteMask, CompareFunction.Always, StencilOp.Replace, StencilOp.Keep, StencilOp.Keep, CompareFunction.Always, StencilOp.Replace, StencilOp.Keep, StencilOp.Keep);
			}
			else
			{
				StencilState s = block.stencilState;
				CompareFunction funcFront = s.compareFunctionFront != CompareFunction.Disabled ? s.compareFunctionFront : CompareFunction.Always;
				CompareFunction funcBack = s.compareFunctionBack != CompareFunction.Disabled ? s.compareFunctionBack : CompareFunction.Always;
				StencilOp passFront = s.passOperationFront;
				StencilOp failFront = s.failOperationFront;
				StencilOp zfailFront = s.zFailOperationFront;
				StencilOp passBack = s.passOperationBack;
				StencilOp failBack = s.failOperationBack;
				StencilOp zfailBack = s.zFailOperationBack;
				block.stencilState = new StencilState(true, (byte)(s.readMask & 0x0F), (byte)(s.writeMask | stencilWriteMask), funcFront, passFront, failFront, zfailFront, funcBack, passBack, failBack, zfailBack);
			}

			block.mask |= RenderStateMask.Stencil;
			block.stencilReference = (block.stencilReference & (int)StencilUsage.UserMask) | stencilRef;
			return block;
		}

		internal bool HasTileLights()
		{
			return m_HasTileVisLights;
		}

		internal bool HasTileDepthRangeExtraPass()
		{
			ref DeferredTiler tiler = ref m_Tilers[0];
			int tilePixelWidth = tiler.TilePixelWidth;
			int tilePixelHeight = tiler.TilePixelHeight;
			int tileMipLevel = (int)Mathf.Log(Mathf.Min(tilePixelWidth, tilePixelHeight), 2);
			return DeferredConfig.kTileDepthInfoIntermediateLevel >= 0 && DeferredConfig.kTileDepthInfoIntermediateLevel < tileMipLevel;
		}

		internal void ExecuteTileDepthInfoPass(ScriptableRenderContext context, ref RenderingData renderingData)
		{
			if (m_TileDepthInfoMaterial == null)
			{
				Debug.LogErrorFormat("Missing {0}. {1} render pass will not execute. Check for missing reference in the renderer resources.", m_TileDepthInfoMaterial, GetType().Name);
				return;
			}

			uint invalidDepthRange = (uint)Mathf.FloatToHalf(-2.0f) | (((uint)Mathf.FloatToHalf(-1.0f)) << 16);

			ref DeferredTiler tiler = ref m_Tilers[0];
			int tileXCount = tiler.TileXCount;
			int tileYCount = tiler.TileYCount;
			int tilePixelWidth = tiler.TilePixelWidth;
			int tilePixelHeight = tiler.TilePixelHeight;
			int tileMipLevel = (int)Mathf.Log(Mathf.Min(tilePixelWidth, tilePixelHeight), 2);
			int intermediateMipLevel = DeferredConfig.kTileDepthInfoIntermediateLevel >= 0 && DeferredConfig.kTileDepthInfoIntermediateLevel < tileMipLevel ? DeferredConfig.kTileDepthInfoIntermediateLevel : tileMipLevel;
			int tileShiftMipLevel = tileMipLevel - intermediateMipLevel;
			int alignment = 1 << intermediateMipLevel;
			int depthInfoWidth = (this.RenderWidth + alignment - 1) >> intermediateMipLevel;
			int depthInfoHeight = (this.RenderHeight + alignment - 1) >> intermediateMipLevel;
			NativeArray<ushort> tiles = tiler.Tiles;
			NativeArray<uint> tileHeaders = tiler.TileHeaders;

			NativeArray<uint> depthRanges = new NativeArray<uint>(m_MaxDepthRangePerBatch, Allocator.Temp, NativeArrayOptions.UninitializedMemory);

			CommandBuffer cmd = CommandBufferPool.Get();
			using (new ProfilingScope(cmd, m_ProfilingTileDepthInfo))
			{
				RenderTargetIdentifier depthSurface = this.DepthAttachmentIdentifier;
				RenderTargetIdentifier depthInfoSurface = (tileMipLevel == intermediateMipLevel) ? this.TileDepthInfoTextureIdentifier : this.DepthInfoTextureIdentifier;

				cmd.SetGlobalTexture(ShaderConstants._DepthTex, depthSurface);
				cmd.SetGlobalVector(ShaderConstants._DepthTexSize, new Vector4(this.RenderWidth, this.RenderHeight, 1.0f / this.RenderWidth, 1.0f / this.RenderHeight));
				cmd.SetGlobalInt(ShaderConstants._DownsamplingWidth, tilePixelWidth);
				cmd.SetGlobalInt(ShaderConstants._DownsamplingHeight, tilePixelHeight);
				cmd.SetGlobalInt(ShaderConstants._SourceShiftX, intermediateMipLevel);
				cmd.SetGlobalInt(ShaderConstants._SourceShiftY, intermediateMipLevel);
				cmd.SetGlobalInt(ShaderConstants._TileShiftX, tileShiftMipLevel);
				cmd.SetGlobalInt(ShaderConstants._TileShiftY, tileShiftMipLevel);

				Matrix4x4 proj = renderingData.cameraData.camera.projectionMatrix;
				Matrix4x4 clip = new Matrix4x4(new Vector4(1, 0, 0, 0), new Vector4(0, 1, 0, 0), new Vector4(0, 0, 0.5f, 0), new Vector4(0, 0, 0.5f, 1));
				Matrix4x4 projScreenInv = Matrix4x4.Inverse(clip * proj);
				cmd.SetGlobalVector(ShaderConstants._unproject0, projScreenInv.GetRow(2));
				cmd.SetGlobalVector(ShaderConstants._unproject1, projScreenInv.GetRow(3));

				string shaderVariant = null;
				if (tilePixelWidth == tilePixelHeight)
				{
					if (intermediateMipLevel == 1)
						shaderVariant = ShaderKeywordStrings.DOWNSAMPLING_SIZE_2;
					else if (intermediateMipLevel == 2)
						shaderVariant = ShaderKeywordStrings.DOWNSAMPLING_SIZE_4;
					else if (intermediateMipLevel == 3)
						shaderVariant = ShaderKeywordStrings.DOWNSAMPLING_SIZE_8;
					else if (intermediateMipLevel == 4)
						shaderVariant = ShaderKeywordStrings.DOWNSAMPLING_SIZE_16;
				}

				if (shaderVariant != null)
					cmd.EnableShaderKeyword(shaderVariant);

				int tileY = 0;
				int tileYIncrement = tileXCount * 4 != 0 ? (DeferredConfig.UseCBufferForDepthRange ? DeferredConfig.kPreferredCBufferSize : DeferredConfig.kPreferredStructuredBufferSize) / (tileXCount * 4) : 0;

				while (tileY < tileYCount)
				{
					int tileYEnd = Mathf.Min(tileYCount, tileY + tileYIncrement);

					for (int j = tileY; j < tileYEnd; ++j)
					{
						for (int i = 0; i < tileXCount; ++i)
						{
							int headerOffset = tiler.GetTileHeaderOffset(i, j);
							int tileLightCount = (int)tileHeaders[headerOffset + 1];
							uint listDepthRange = tileLightCount == 0 ? invalidDepthRange : tileHeaders[headerOffset + 2];
							depthRanges[i + (j - tileY) * tileXCount] = listDepthRange;
						}
					}

					ComputeBuffer _depthRanges = DeferredShaderData.instance.ReserveBuffer<uint>(m_MaxDepthRangePerBatch, DeferredConfig.UseCBufferForDepthRange);
					_depthRanges.SetData(depthRanges, 0, 0, depthRanges.Length);

					if (DeferredConfig.UseCBufferForDepthRange)
						cmd.SetGlobalConstantBuffer(_depthRanges, ShaderConstants.UDepthRanges, 0, m_MaxDepthRangePerBatch * 4);
					else
						cmd.SetGlobalBuffer(ShaderConstants._DepthRanges, _depthRanges);

					cmd.SetGlobalInt(ShaderConstants._tileXCount, tileXCount);
					cmd.SetGlobalInt(ShaderConstants._DepthRangeOffset, tileY * tileXCount);

					cmd.EnableScissorRect(new Rect(0, tileY << tileShiftMipLevel, depthInfoWidth, (tileYEnd - tileY) << tileShiftMipLevel));
					cmd.Blit(depthSurface, depthInfoSurface, m_TileDepthInfoMaterial, 0);

					tileY = tileYEnd;
				}

				cmd.DisableScissorRect();

				if (shaderVariant != null)
					cmd.DisableShaderKeyword(shaderVariant);
			}

			context.ExecuteCommandBuffer(cmd);
			CommandBufferPool.Release(cmd);

			depthRanges.Dispose();
		}

		internal void ExecuteDownsampleBitmaskPass(ScriptableRenderContext context, ref RenderingData renderingData)
		{
			if (m_TileDepthInfoMaterial == null)
			{
				Debug.LogErrorFormat("Missing {0}. {1} render pass will not execute. Check for missing reference in the renderer resources.", m_TileDepthInfoMaterial, GetType().Name);
				return;
			}

			CommandBuffer cmd = CommandBufferPool.Get();
			using (new ProfilingScope(cmd, m_ProfilingTileDepthInfo))
			{
				RenderTargetIdentifier depthInfoSurface = this.DepthInfoTextureIdentifier;
				RenderTargetIdentifier tileDepthInfoSurface = this.TileDepthInfoTextureIdentifier;

				ref DeferredTiler tiler = ref m_Tilers[0];
				int tilePixelWidth = tiler.TilePixelWidth;
				int tilePixelHeight = tiler.TilePixelHeight;
				int tileWidthLevel = (int)Mathf.Log(tilePixelWidth, 2);
				int tileHeightLevel = (int)Mathf.Log(tilePixelHeight, 2);
				int intermediateMipLevel = DeferredConfig.kTileDepthInfoIntermediateLevel;
				int diffWidthLevel = tileWidthLevel - intermediateMipLevel;
				int diffHeightLevel = tileHeightLevel - intermediateMipLevel;

				cmd.SetGlobalTexture(ShaderConstants._BitmaskTex, depthInfoSurface);
				cmd.SetGlobalInt(ShaderConstants._DownsamplingWidth, tilePixelWidth);
				cmd.SetGlobalInt(ShaderConstants._DownsamplingHeight, tilePixelHeight);

				int alignment = 1 << DeferredConfig.kTileDepthInfoIntermediateLevel;
				int depthInfoWidth = (this.RenderWidth + alignment - 1) >> DeferredConfig.kTileDepthInfoIntermediateLevel;
				int depthInfoHeight = (this.RenderHeight + alignment - 1) >> DeferredConfig.kTileDepthInfoIntermediateLevel;
				cmd.SetGlobalVector("_BitmaskTexSize", new Vector4(depthInfoWidth, depthInfoHeight, 1.0f / depthInfoWidth, 1.0f / depthInfoHeight));

				string shaderVariant = null;
				if (diffWidthLevel == 1 && diffHeightLevel == 1)
					shaderVariant = ShaderKeywordStrings.DOWNSAMPLING_SIZE_2;
				else if (diffWidthLevel == 2 && diffHeightLevel == 2)
					shaderVariant = ShaderKeywordStrings.DOWNSAMPLING_SIZE_4;
				else if (diffWidthLevel == 3 && diffHeightLevel == 3)
					shaderVariant = ShaderKeywordStrings.DOWNSAMPLING_SIZE_8;

				if (shaderVariant != null)
					cmd.EnableShaderKeyword(shaderVariant);

				cmd.Blit(depthInfoSurface, tileDepthInfoSurface, m_TileDepthInfoMaterial, 1);

				if (shaderVariant != null)
					cmd.DisableShaderKeyword(shaderVariant);
			}

			context.ExecuteCommandBuffer(cmd);
			CommandBufferPool.Release(cmd);
		}

		internal void ClearStencilPartial(CommandBuffer cmd)
		{
			if (m_FullscreenMesh == null)
				m_FullscreenMesh = CreateFullscreenMesh();
			ProfilingScope scope = new ProfilingScope(cmd, m_ProfilingSamplerClearStencilPartialPass);
			cmd.DrawMesh(m_FullscreenMesh, Matrix4x4.identity, m_StencilDeferredMaterial, 0, 6);
			scope.Dispose();
		}

		internal void ExecuteDeferredPass(ScriptableRenderContext context, ref RenderingData renderingData)
		{
			CommandBuffer cmd = CommandBufferPool.Get();
			using (new ProfilingScope(cmd, m_ProfilingDeferredPass))
			{
				if (renderingData.lightData.supportsMixedLighting && this.MixedLightingSetup == MixedLightingSetup.Subtractive)
					cmd.EnableShaderKeyword(ShaderKeywordStrings._DEFERRED_SUBTRACTIVE_LIGHTING);

				SetupMatrixConstants(cmd, ref renderingData);

				RenderTileLights(context, cmd, ref renderingData);

				RenderStencilLights(context, cmd, ref renderingData);

				if (renderingData.lightData.supportsMixedLighting && this.MixedLightingSetup == MixedLightingSetup.Subtractive)
					cmd.DisableShaderKeyword(ShaderKeywordStrings._DEFERRED_SUBTRACTIVE_LIGHTING);

				RenderFog(context, cmd, ref renderingData);
			}

			context.ExecuteCommandBuffer(cmd);
			CommandBufferPool.Release(cmd);
		}

		private void SetupShaderLightConstants(CommandBuffer cmd, ref RenderingData renderingData)
		{
			SetupMainLightConstants(cmd, ref renderingData.lightData);
		}

		private void SetupMainLightConstants(CommandBuffer cmd, ref LightData lightData)
		{
			Vector4 lightPos, lightColor, lightAttenuation, lightSpotDir, lightOcclusionChannel;
			UniversalRenderPipeline.InitializeLightConstants_Common(lightData.visibleLights, lightData.mainLightIndex, out lightPos, out lightColor, out lightAttenuation, out lightSpotDir, out lightOcclusionChannel);
			cmd.SetGlobalVector(ShaderConstants._MainLightPosition, lightPos);
			cmd.SetGlobalVector(ShaderConstants._MainLightColor, lightColor);
		}

		private void SetupMatrixConstants(CommandBuffer cmd, ref RenderingData renderingData)
		{
			ref CameraData cameraData = ref renderingData.cameraData;
			int eyeCount = cameraData.xr.enabled && cameraData.xr.singlePassEnabled ? 2 : 1;
			Matrix4x4[] screenToWorld = m_ScreenToWorld;
			for (int eyeIndex = 0; eyeIndex < eyeCount; eyeIndex++)
			{
				Matrix4x4 proj = cameraData.GetProjectionMatrix(eyeIndex);
				Matrix4x4 view = cameraData.GetViewMatrix(eyeIndex);
				Matrix4x4 gpuProj = GL.GetGPUProjectionMatrix(proj, false);
				Matrix4x4 toScreen = new Matrix4x4(new Vector4(0.5f * this.RenderWidth, 0.0f, 0.0f, 0.0f), new Vector4(0.0f, 0.5f * this.RenderHeight, 0.0f, 0.0f), new Vector4(0.0f, 0.0f, 1.0f, 0.0f), new Vector4(0.5f * this.RenderWidth, 0.5f * this.RenderHeight, 0.0f, 1.0f));
				Matrix4x4 zScaleBias = Matrix4x4.identity;
				if (DeferredConfig.IsOpenGL)
				{
					zScaleBias = new Matrix4x4(new Vector4(1.0f, 0.0f, 0.0f, 0.0f), new Vector4(0.0f, 1.0f, 0.0f, 0.0f), new Vector4(0.0f, 0.0f, 0.5f, 0.0f), new Vector4(0.0f, 0.0f, 0.5f, 1.0f));
				}

				screenToWorld[eyeIndex] = Matrix4x4.Inverse(toScreen * zScaleBias * gpuProj * view);
			}

			cmd.SetGlobalMatrixArray(ShaderConstants._ScreenToWorld, screenToWorld);
		}

		private void SortLights(ref NativeArray<DeferredTiler.PrePunctualLight> prePunctualLights)
		{
			DeferredTiler.PrePunctualLight[] array = prePunctualLights.ToArray();
			System.Array.Sort<DeferredTiler.PrePunctualLight>(array, new SortPrePunctualLight());
			prePunctualLights.CopyFrom(array);
		}

		private bool CheckHasTileLights(ref NativeArray<VisibleLight> visibleLights)
		{
			for (int visLightIndex = 0; visLightIndex < visibleLights.Length; ++visLightIndex)
			{
				if (IsTileLight(visibleLights[visLightIndex]))
					return true;
			}

			return false;
		}

		private void PrecomputeLights(out NativeArray<DeferredTiler.PrePunctualLight> prePunctualLights, out NativeArray<ushort> stencilVisLights, out NativeArray<ushort> stencilVisLightOffsets, ref NativeArray<VisibleLight> visibleLights, bool hasAdditionalLights, Matrix4x4 view, bool isOrthographic, float zNear)
		{
			const int lightTypeCount = (int)LightType.Disc + 1;
			if (!hasAdditionalLights)
			{
				prePunctualLights = new NativeArray<DeferredTiler.PrePunctualLight>(0, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
				stencilVisLights = new NativeArray<ushort>(0, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
				stencilVisLightOffsets = new NativeArray<ushort>(lightTypeCount, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
				return;
			}

			NativeArray<int> tileLightOffsets = new NativeArray<int>(lightTypeCount, Allocator.Temp, NativeArrayOptions.ClearMemory);
			NativeArray<int> tileLightCounts = new NativeArray<int>(lightTypeCount, Allocator.Temp, NativeArrayOptions.ClearMemory);
			NativeArray<int> stencilLightCounts = new NativeArray<int>(lightTypeCount, Allocator.Temp, NativeArrayOptions.ClearMemory);
			stencilVisLightOffsets = new NativeArray<ushort>(lightTypeCount, Allocator.Temp, NativeArrayOptions.ClearMemory);
			for (ushort visLightIndex = 0; visLightIndex < visibleLights.Length; ++visLightIndex)
			{
				VisibleLight vl = visibleLights[visLightIndex];
				if (this.TiledDeferredShading && IsTileLight(vl))
					++tileLightOffsets[(int)vl.lightType];
				else
					++stencilVisLightOffsets[(int)vl.lightType];
			}

			int totalTileLightCount = tileLightOffsets[(int)LightType.Point] + tileLightOffsets[(int)LightType.Spot];
			int totalStencilLightCount = stencilVisLightOffsets[(int)LightType.Spot] + stencilVisLightOffsets[(int)LightType.Directional] + stencilVisLightOffsets[(int)LightType.Point];
			prePunctualLights = new NativeArray<DeferredTiler.PrePunctualLight>(totalTileLightCount, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
			stencilVisLights = new NativeArray<ushort>(totalStencilLightCount, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
			for (int i = 0, toffset = 0; i < tileLightOffsets.Length; ++i)
			{
				int c = tileLightOffsets[i];
				tileLightOffsets[i] = toffset;
				toffset += c;
			}

			for (int i = 0, soffset = 0; i < stencilVisLightOffsets.Length; ++i)
			{
				int c = stencilVisLightOffsets[i];
				stencilVisLightOffsets[i] = (ushort)soffset;
				soffset += c;
			}

			for (ushort visLightIndex = 0; visLightIndex < visibleLights.Length; ++visLightIndex)
			{
				VisibleLight vl = visibleLights[visLightIndex];
				if (this.TiledDeferredShading && IsTileLight(vl))
				{
					DeferredTiler.PrePunctualLight ppl;
					ppl.posVS = view.MultiplyPoint(vl.localToWorldMatrix.GetColumn(3));
					ppl.radius = vl.range;
					ppl.minDist = max(0.0f, length(ppl.posVS) - ppl.radius);
					ppl.screenPos = new Vector2(ppl.posVS.x, ppl.posVS.y);
					if (!isOrthographic && ppl.posVS.z <= zNear)
						ppl.screenPos = ppl.screenPos * (-zNear / ppl.posVS.z);
					ppl.visLightIndex = visLightIndex;
					int i = tileLightCounts[(int)vl.lightType]++;
					prePunctualLights[tileLightOffsets[(int)vl.lightType] + i] = ppl;
				}
				else
				{
					int i = stencilLightCounts[(int)vl.lightType]++;
					stencilVisLights[stencilVisLightOffsets[(int)vl.lightType] + i] = visLightIndex;
				}
			}

			tileLightOffsets.Dispose();
			tileLightCounts.Dispose();
			stencilLightCounts.Dispose();
		}

		private void RenderTileLights(ScriptableRenderContext context, CommandBuffer cmd, ref RenderingData renderingData)
		{
			if (!m_HasTileVisLights)
				return;

			if (m_TileDeferredMaterial == null)
			{
				Debug.LogErrorFormat("Missing {0}. {1} render pass will not execute. Check for missing reference in the renderer resources.", m_TileDeferredMaterial, GetType().Name);
				return;
			}

			DrawCall[] drawCalls = new DrawCall[256];
			int drawCallCount = 0;

			{
				ref DeferredTiler tiler = ref m_Tilers[0];

				int sizeof_TileData = 16;
				int sizeof_vec4_TileData = sizeof_TileData >> 4;
				int sizeof_PunctualLightData = System.Runtime.InteropServices.Marshal.SizeOf(typeof(PunctualLightData));
				int sizeof_vec4_PunctualLightData = sizeof_PunctualLightData >> 4;

				int tileXCount = tiler.TileXCount;
				int tileYCount = tiler.TileYCount;
				int maxLightPerTile = tiler.MaxLightPerTile;
				NativeArray<ushort> tiles = tiler.Tiles;
				NativeArray<uint> tileHeaders = tiler.TileHeaders;

				int instanceOffset = 0;
				int tileCount = 0;
				int lightCount = 0;
				int relLightIndices = 0;

				ComputeBuffer _tileList = DeferredShaderData.instance.ReserveBuffer<TileData>(m_MaxTilesPerBatch, DeferredConfig.UseCBufferForTileList);
				ComputeBuffer _punctualLightBuffer = DeferredShaderData.instance.ReserveBuffer<PunctualLightData>(m_MaxPunctualLightPerBatch, DeferredConfig.UseCBufferForLightData);
				ComputeBuffer _relLightList = DeferredShaderData.instance.ReserveBuffer<uint>(m_MaxRelLightIndicesPerBatch, DeferredConfig.UseCBufferForLightList);

				NativeArray<uint4> tileList = new NativeArray<uint4>(m_MaxTilesPerBatch * sizeof_vec4_TileData, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
				NativeArray<uint4> punctualLightBuffer = new NativeArray<uint4>(m_MaxPunctualLightPerBatch * sizeof_vec4_PunctualLightData, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
				NativeArray<uint> relLightList = new NativeArray<uint>(m_MaxRelLightIndicesPerBatch, Allocator.Temp, NativeArrayOptions.UninitializedMemory);

				NativeArray<ushort> trimmedLights = new NativeArray<ushort>(maxLightPerTile, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
				NativeArray<ushort> visLightToRelLights = new NativeArray<ushort>(renderingData.lightData.visibleLights.Length, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
				BitArray usedLights = new BitArray(renderingData.lightData.visibleLights.Length, Allocator.Temp, NativeArrayOptions.ClearMemory);

				for (int j = 0; j < tileYCount; ++j)
				{
					for (int i = 0; i < tileXCount; ++i)
					{
						int tileOffset;
						int tileLightCount;
						tiler.GetTileOffsetAndCount(i, j, out tileOffset, out tileLightCount);
						if (tileLightCount == 0)
							continue;

						int trimmedLightCount = TrimLights(ref trimmedLights, ref tiles, tileOffset, tileLightCount, ref usedLights);

						bool tileListIsFull = (tileCount == m_MaxTilesPerBatch);
						bool lightBufferIsFull = (lightCount + trimmedLightCount > m_MaxPunctualLightPerBatch);
						bool relLightListIsFull = (relLightIndices + tileLightCount > m_MaxRelLightIndicesPerBatch);

						if (tileListIsFull || lightBufferIsFull || relLightListIsFull)
						{
							drawCalls[drawCallCount++] = new DrawCall
							{
								tileList = _tileList,
								punctualLightBuffer = _punctualLightBuffer,
								relLightList = _relLightList,
								tileListSize = tileCount * sizeof_TileData,
								punctualLightBufferSize = lightCount * sizeof_PunctualLightData,
								relLightListSize = Align(relLightIndices, 4) * 4,
								instanceOffset = instanceOffset,
								instanceCount = tileCount - instanceOffset
							};

							if (tileListIsFull)
							{
								_tileList.SetData(tileList, 0, 0, tileList.Length);
								_tileList = DeferredShaderData.instance.ReserveBuffer<TileData>(m_MaxTilesPerBatch, DeferredConfig.UseCBufferForTileList);
								tileCount = 0;
							}

							if (lightBufferIsFull)
							{
								_punctualLightBuffer.SetData(punctualLightBuffer, 0, 0, punctualLightBuffer.Length);
								_punctualLightBuffer = DeferredShaderData.instance.ReserveBuffer<PunctualLightData>(m_MaxPunctualLightPerBatch, DeferredConfig.UseCBufferForLightData);
								lightCount = 0;

								trimmedLightCount = tileLightCount;
								for (int l = 0; l < tileLightCount; ++l)
									trimmedLights[l] = tiles[tileOffset + l];
								usedLights.Clear();
							}

							if (relLightListIsFull)
							{
								_relLightList.SetData(relLightList, 0, 0, relLightList.Length);
								_relLightList = DeferredShaderData.instance.ReserveBuffer<uint>(m_MaxRelLightIndicesPerBatch, DeferredConfig.UseCBufferForLightList);
								relLightIndices = 0;
							}

							instanceOffset = tileCount;
						}

						int headerOffset = tiler.GetTileHeaderOffset(i, j);
						uint listBitMask = tileHeaders[headerOffset + 3];
						StoreTileData(ref tileList, tileCount, PackTileID((uint)i, (uint)j), listBitMask, (ushort)relLightIndices, (ushort)tileLightCount);
						++tileCount;

						for (int l = 0; l < trimmedLightCount; ++l)
						{
							int visLightIndex = trimmedLights[l];
							StorePunctualLightData(ref punctualLightBuffer, lightCount, ref renderingData.lightData.visibleLights, visLightIndex);
							visLightToRelLights[visLightIndex] = (ushort)lightCount;
							++lightCount;
							usedLights.Set(visLightIndex, true);
						}

						for (int l = 0; l < tileLightCount; ++l)
						{
							ushort visLightIndex    = tiles[tileOffset                  + l];
							ushort relLightBitRange = tiles[tileOffset + tileLightCount + l];
							ushort relLightIndex = visLightToRelLights[visLightIndex];
							relLightList[relLightIndices++] = (uint)relLightIndex | (uint)(relLightBitRange << 16);
						}
					}
				}

				int instanceCount = tileCount - instanceOffset;
				if (instanceCount > 0)
				{
					_tileList.SetData(tileList, 0, 0, tileList.Length);
					_punctualLightBuffer.SetData(punctualLightBuffer, 0, 0, punctualLightBuffer.Length);
					_relLightList.SetData(relLightList, 0, 0, relLightList.Length);

					drawCalls[drawCallCount++] = new DrawCall
					{
						tileList = _tileList,
						punctualLightBuffer = _punctualLightBuffer,
						relLightList = _relLightList,
						tileListSize = tileCount * sizeof_TileData,
						punctualLightBufferSize = lightCount * sizeof_PunctualLightData,
						relLightListSize = Align(relLightIndices, 4) * 4,
						instanceOffset = instanceOffset,
						instanceCount = instanceCount
					};
				}

				tileList.Dispose();
				punctualLightBuffer.Dispose();
				relLightList.Dispose();
				trimmedLights.Dispose();
				visLightToRelLights.Dispose();
				usedLights.Dispose();
			}

			using (new ProfilingScope(cmd, m_ProfilingSamplerDeferredTiledPass))
			{
				MeshTopology topology = DeferredConfig.kHasNativeQuadSupport ? MeshTopology.Quads : MeshTopology.Triangles;
				int vertexCount = DeferredConfig.kHasNativeQuadSupport ? 4 : 6;

				Vector4 screenSize = new Vector4(this.RenderWidth, this.RenderHeight, 1.0f / this.RenderWidth, 1.0f / this.RenderHeight);
				cmd.SetGlobalVector(ShaderConstants._ScreenSize, screenSize);

				int tileWidth = m_Tilers[0].TilePixelWidth;
				int tileHeight = m_Tilers[0].TilePixelHeight;
				cmd.SetGlobalInt(ShaderConstants._TilePixelWidth, tileWidth);
				cmd.SetGlobalInt(ShaderConstants._TilePixelHeight, tileHeight);

				cmd.SetGlobalTexture(this.TileDepthInfoTexture.id, this.TileDepthInfoTextureIdentifier);

				for (int i = 0; i < drawCallCount; ++i)
				{
					DrawCall dc = drawCalls[i];

					if (DeferredConfig.UseCBufferForTileList)
						cmd.SetGlobalConstantBuffer(dc.tileList, ShaderConstants.UTileList, 0, dc.tileListSize);
					else
						cmd.SetGlobalBuffer(ShaderConstants._TileList, dc.tileList);

					if (DeferredConfig.UseCBufferForLightData)
						cmd.SetGlobalConstantBuffer(dc.punctualLightBuffer, ShaderConstants.UPunctualLightBuffer, 0, dc.punctualLightBufferSize);
					else
						cmd.SetGlobalBuffer(ShaderConstants._PunctualLightBuffer, dc.punctualLightBuffer);

					if (DeferredConfig.UseCBufferForLightList)
						cmd.SetGlobalConstantBuffer(dc.relLightList, ShaderConstants.URelLightList, 0, dc.relLightListSize);
					else
						cmd.SetGlobalBuffer(ShaderConstants._RelLightList, dc.relLightList);

					cmd.SetGlobalInt(ShaderConstants._InstanceOffset, dc.instanceOffset);
					cmd.DrawProcedural(Matrix4x4.identity, m_TileDeferredMaterial, 0, topology, vertexCount, dc.instanceCount);
					cmd.DrawProcedural(Matrix4x4.identity, m_TileDeferredMaterial, 1, topology, vertexCount, dc.instanceCount);
				}
			}
		}

		private void RenderStencilLights(ScriptableRenderContext context, CommandBuffer cmd, ref RenderingData renderingData)
		{
			if (m_stencilVisLights.Length == 0)
				return;

			if (m_StencilDeferredMaterial == null)
			{
				Debug.LogErrorFormat("Missing {0}. {1} render pass will not execute. Check for missing reference in the renderer resources.", m_StencilDeferredMaterial, GetType().Name);
				return;
			}

			if (m_SphereMesh == null)
				m_SphereMesh = CreateSphereMesh();
			if (m_HemisphereMesh == null)
				m_HemisphereMesh = CreateHemisphereMesh();
			if (m_FullscreenMesh == null)
				m_FullscreenMesh = CreateFullscreenMesh();

			using (new ProfilingScope(cmd, m_ProfilingSamplerDeferredStencilPass))
			{
				NativeArray<VisibleLight> visibleLights = renderingData.lightData.visibleLights;

				RenderStencilDirectionalLights(cmd, ref renderingData, visibleLights, renderingData.lightData.mainLightIndex);
				RenderStencilPointLights(cmd, ref renderingData, visibleLights);
				RenderStencilSpotLights(cmd, ref renderingData, visibleLights);
			}
		}

		private void RenderStencilDirectionalLights(CommandBuffer cmd, ref RenderingData renderingData, NativeArray<VisibleLight> visibleLights, int mainLightIndex)
		{
			cmd.EnableShaderKeyword(ShaderKeywordStrings._DIRECTIONAL);

			for (int soffset = m_stencilVisLightOffsets[(int)LightType.Directional]; soffset < m_stencilVisLights.Length; ++soffset)
			{
				ushort visLightIndex = m_stencilVisLights[soffset];
				VisibleLight vl = visibleLights[visLightIndex];
				if (vl.lightType != LightType.Directional)
					break;

				Vector4 lightDir, lightColor, lightAttenuation, lightSpotDir, lightOcclusionChannel;
				UniversalRenderPipeline.InitializeLightConstants_Common(visibleLights, visLightIndex, out lightDir, out lightColor, out lightAttenuation, out lightSpotDir, out lightOcclusionChannel);

				int lightFlags = 0;
				if (vl.light.bakingOutput.lightmapBakeType == LightmapBakeType.Mixed)
					lightFlags |= (int)LightFlag.SubtractiveMixedLighting;

				bool hasDeferredShadows;
				if (visLightIndex == mainLightIndex)
				{
					hasDeferredShadows = vl.light && vl.light.shadows != LightShadows.None;
					cmd.DisableShaderKeyword(ShaderKeywordStrings._DEFERRED_ADDITIONAL_LIGHT_SHADOWS);
				}
				else
				{
					int shadowLightIndex = m_AdditionalLightsShadowCasterPass != null ? m_AdditionalLightsShadowCasterPass.GetShadowLightIndexFromLightIndex(visLightIndex) : -1;
					hasDeferredShadows = vl.light && vl.light.shadows != LightShadows.None && shadowLightIndex >= 0;
					CoreUtils.SetKeyword(cmd, ShaderKeywordStrings._DEFERRED_ADDITIONAL_LIGHT_SHADOWS, hasDeferredShadows);

					cmd.SetGlobalInt(ShaderConstants._ShadowLightIndex, shadowLightIndex);
				}

				bool hasSoftShadow = hasDeferredShadows && renderingData.shadowData.supportsSoftShadows && vl.light.shadows == LightShadows.Soft;
				CoreUtils.SetKeyword(cmd, ShaderKeywordStrings.SoftShadows, hasSoftShadow);

				cmd.SetGlobalVector(ShaderConstants._LightColor, lightColor);
				cmd.SetGlobalVector(ShaderConstants._LightDirection, lightDir);
				cmd.SetGlobalInt(ShaderConstants._LightFlags, lightFlags);

				cmd.DrawMesh(m_FullscreenMesh, Matrix4x4.identity, m_StencilDeferredMaterial, 0, 3);
				cmd.DrawMesh(m_FullscreenMesh, Matrix4x4.identity, m_StencilDeferredMaterial, 0, 4);
			}

			cmd.DisableShaderKeyword(ShaderKeywordStrings._DEFERRED_ADDITIONAL_LIGHT_SHADOWS);
			cmd.DisableShaderKeyword(ShaderKeywordStrings.SoftShadows);
			cmd.DisableShaderKeyword(ShaderKeywordStrings._DIRECTIONAL);
		}

		private void RenderStencilPointLights(CommandBuffer cmd, ref RenderingData renderingData, NativeArray<VisibleLight> visibleLights)
		{
			cmd.EnableShaderKeyword(ShaderKeywordStrings._POINT);

			for (int soffset = m_stencilVisLightOffsets[(int)LightType.Point]; soffset < m_stencilVisLights.Length; ++soffset)
			{
				ushort visLightIndex = m_stencilVisLights[soffset];
				VisibleLight vl = visibleLights[visLightIndex];
				if (vl.lightType != LightType.Point)
					break;

				Vector3 posWS = vl.localToWorldMatrix.GetColumn(3);

				Matrix4x4 transformMatrix = new Matrix4x4(
					new Vector4(vl.range, 0.0f, 0.0f, 0.0f),
					new Vector4(0.0f, vl.range, 0.0f, 0.0f),
					new Vector4(0.0f, 0.0f, vl.range, 0.0f),
					new Vector4(posWS.x, posWS.y, posWS.z, 1.0f)
				);

				Vector4 lightPos, lightColor, lightAttenuation, lightSpotDir, lightOcclusionChannel;
				UniversalRenderPipeline.InitializeLightConstants_Common(visibleLights, visLightIndex, out lightPos, out lightColor, out lightAttenuation, out lightSpotDir, out lightOcclusionChannel);

				int lightFlags = 0;
				if (vl.light.bakingOutput.lightmapBakeType == LightmapBakeType.Mixed)
					lightFlags |= (int)LightFlag.SubtractiveMixedLighting;

				int shadowLightIndex = m_AdditionalLightsShadowCasterPass != null ? m_AdditionalLightsShadowCasterPass.GetShadowLightIndexFromLightIndex(visLightIndex) : -1;
				bool hasDeferredAdditionalLightShadows = vl.light && vl.light.shadows != LightShadows.None && shadowLightIndex >= 0;
				bool hasSoftShadow = hasDeferredAdditionalLightShadows && renderingData.shadowData.supportsSoftShadows && vl.light.shadows == LightShadows.Soft;

				CoreUtils.SetKeyword(cmd, ShaderKeywordStrings._DEFERRED_ADDITIONAL_LIGHT_SHADOWS, hasDeferredAdditionalLightShadows);
				CoreUtils.SetKeyword(cmd, ShaderKeywordStrings.SoftShadows, hasSoftShadow);

				cmd.SetGlobalVector(ShaderConstants._LightPosWS, lightPos);
				cmd.SetGlobalVector(ShaderConstants._LightColor, lightColor);
				cmd.SetGlobalVector(ShaderConstants._LightAttenuation, lightAttenuation);
				cmd.SetGlobalVector(ShaderConstants._LightOcclusionProbInfo, lightOcclusionChannel);
				cmd.SetGlobalInt(ShaderConstants._LightFlags, lightFlags);
				cmd.SetGlobalInt(ShaderConstants._ShadowLightIndex, shadowLightIndex);

				cmd.DrawMesh(m_SphereMesh, transformMatrix, m_StencilDeferredMaterial, 0, 0);

				cmd.DrawMesh(m_SphereMesh, transformMatrix, m_StencilDeferredMaterial, 0, 1);
				cmd.DrawMesh(m_SphereMesh, transformMatrix, m_StencilDeferredMaterial, 0, 2);
			}

			cmd.DisableShaderKeyword(ShaderKeywordStrings._DEFERRED_ADDITIONAL_LIGHT_SHADOWS);
			cmd.DisableShaderKeyword(ShaderKeywordStrings.SoftShadows);
			cmd.DisableShaderKeyword(ShaderKeywordStrings._POINT);
		}

		private void RenderStencilSpotLights(CommandBuffer cmd, ref RenderingData renderingData, NativeArray<VisibleLight> visibleLights)
		{
			cmd.EnableShaderKeyword(ShaderKeywordStrings._SPOT);

			for (int soffset = m_stencilVisLightOffsets[(int)LightType.Spot]; soffset < m_stencilVisLights.Length; ++soffset)
			{
				ushort visLightIndex = m_stencilVisLights[soffset];
				VisibleLight vl = visibleLights[visLightIndex];
				if (vl.lightType != LightType.Spot)
					break;

				float alpha = 0.017453292f * vl.spotAngle * 0.5f;
				float cosAlpha = Mathf.Cos(alpha);
				float sinAlpha = Mathf.Sin(alpha);
				float guard = Mathf.Lerp(1.0f, kStencilShapeGuard, sinAlpha);

				Vector4 lightPos, lightColor, lightAttenuation, lightSpotDir, lightOcclusionChannel;
				UniversalRenderPipeline.InitializeLightConstants_Common(visibleLights, visLightIndex, out lightPos, out lightColor, out lightAttenuation, out lightSpotDir, out lightOcclusionChannel);

				int lightFlags = 0;
				if (vl.light.bakingOutput.lightmapBakeType == LightmapBakeType.Mixed)
					lightFlags |= (int)LightFlag.SubtractiveMixedLighting;

				int shadowLightIndex = m_AdditionalLightsShadowCasterPass != null ? m_AdditionalLightsShadowCasterPass.GetShadowLightIndexFromLightIndex(visLightIndex) : -1;
				bool hasDeferredAdditionalLightShadows = vl.light && vl.light.shadows != LightShadows.None && shadowLightIndex >= 0;
				bool hasSoftShadow = hasDeferredAdditionalLightShadows && renderingData.shadowData.supportsSoftShadows && vl.light.shadows == LightShadows.Soft;

				CoreUtils.SetKeyword(cmd, ShaderKeywordStrings._DEFERRED_ADDITIONAL_LIGHT_SHADOWS, hasDeferredAdditionalLightShadows);
				CoreUtils.SetKeyword(cmd, ShaderKeywordStrings.SoftShadows, hasSoftShadow);

				cmd.SetGlobalVector(ShaderConstants._SpotLightScale, new Vector4(sinAlpha, sinAlpha, 1.0f - cosAlpha, vl.range));
				cmd.SetGlobalVector(ShaderConstants._SpotLightBias, new Vector4(0.0f, 0.0f, cosAlpha, 0.0f));
				cmd.SetGlobalVector(ShaderConstants._SpotLightGuard, new Vector4(guard, guard, guard, cosAlpha * vl.range));
				cmd.SetGlobalVector(ShaderConstants._LightPosWS, lightPos);
				cmd.SetGlobalVector(ShaderConstants._LightColor, lightColor);
				cmd.SetGlobalVector(ShaderConstants._LightAttenuation, lightAttenuation);
				cmd.SetGlobalVector(ShaderConstants._LightDirection, new Vector3(lightSpotDir.x, lightSpotDir.y, lightSpotDir.z));
				cmd.SetGlobalVector(ShaderConstants._LightOcclusionProbInfo, lightOcclusionChannel);
				cmd.SetGlobalInt(ShaderConstants._LightFlags, lightFlags);
				cmd.SetGlobalInt(ShaderConstants._ShadowLightIndex, shadowLightIndex);

				cmd.DrawMesh(m_HemisphereMesh, vl.localToWorldMatrix, m_StencilDeferredMaterial, 0, 0);

				cmd.DrawMesh(m_HemisphereMesh, vl.localToWorldMatrix, m_StencilDeferredMaterial, 0, 1);
				cmd.DrawMesh(m_HemisphereMesh, vl.localToWorldMatrix, m_StencilDeferredMaterial, 0, 2);
			}

			cmd.DisableShaderKeyword(ShaderKeywordStrings._DEFERRED_ADDITIONAL_LIGHT_SHADOWS);
			cmd.DisableShaderKeyword(ShaderKeywordStrings.SoftShadows);
			cmd.DisableShaderKeyword(ShaderKeywordStrings._SPOT);
		}

		private void RenderFog(ScriptableRenderContext context, CommandBuffer cmd, ref RenderingData renderingData)
		{
			if (!RenderSettings.fog || renderingData.cameraData.camera.orthographic)
				return;
			if (m_FullscreenMesh == null)
				m_FullscreenMesh = CreateFullscreenMesh();
			ProfilingScope scope = new ProfilingScope(cmd, m_ProfilingSamplerDeferredFogPass);
			cmd.DrawMesh(m_FullscreenMesh, Matrix4x4.identity, m_StencilDeferredMaterial, 0, 5);
			scope.Dispose();
		}

		private int TrimLights(ref NativeArray<ushort> trimmedLights, ref NativeArray<ushort> tiles, int offset, int lightCount, ref BitArray usedLights)
		{
			int trimCount = 0;
			for (int i = 0; i < lightCount; ++i)
			{
				ushort visLightIndex = tiles[offset++];
				if (usedLights.IsSet(visLightIndex))
					continue;
				trimmedLights[trimCount++] = visLightIndex;
			}

			return trimCount;
		}

		private void StorePunctualLightData(ref NativeArray<uint4> punctualLightBuffer, int storeIndex, ref NativeArray<VisibleLight> visibleLights, int index)
		{
			int lightFlags = 0;
			if (visibleLights[index].light.bakingOutput.lightmapBakeType == LightmapBakeType.Mixed)
				lightFlags |= (int)LightFlag.SubtractiveMixedLighting;

			Vector4 lightPos, lightColor, lightAttenuation, lightSpotDir, lightOcclusionChannel;
			UniversalRenderPipeline.InitializeLightConstants_Common(visibleLights, index, out lightPos, out lightColor, out lightAttenuation, out lightSpotDir, out lightOcclusionChannel);

			punctualLightBuffer[storeIndex * 5 + 0] = new uint4(FloatToUInt(lightPos.x), FloatToUInt(lightPos.y), FloatToUInt(lightPos.z), FloatToUInt(visibleLights[index].range * visibleLights[index].range));
			punctualLightBuffer[storeIndex * 5 + 1] = new uint4(FloatToUInt(lightColor.x), FloatToUInt(lightColor.y), FloatToUInt(lightColor.z), 0);
			punctualLightBuffer[storeIndex * 5 + 2] = new uint4(FloatToUInt(lightAttenuation.x), FloatToUInt(lightAttenuation.y), FloatToUInt(lightAttenuation.z), FloatToUInt(lightAttenuation.w));
			punctualLightBuffer[storeIndex * 5 + 3] = new uint4(FloatToUInt(lightSpotDir.x), FloatToUInt(lightSpotDir.y), FloatToUInt(lightSpotDir.z), (uint)lightFlags);
			punctualLightBuffer[storeIndex * 5 + 4] = new uint4(FloatToUInt(lightOcclusionChannel.x), FloatToUInt(lightOcclusionChannel.y), FloatToUInt(lightOcclusionChannel.z), FloatToUInt(lightOcclusionChannel.w));
		}

		private void StoreTileData(ref NativeArray<uint4> tileList, int storeIndex, uint tileID, uint listBitMask, ushort relLightOffset, ushort lightCount)
		{
			tileList[storeIndex] = new uint4
			{
				x = tileID,
				y = listBitMask,
				z = relLightOffset | ((uint)lightCount << 16),
				w = 0
			};
		}

		[MethodImpl((MethodImplOptions)256)]
		private bool IsTileLight(VisibleLight visibleLight)
		{
			return (visibleLight.lightType == LightType.Point && (visibleLight.light == null || visibleLight.light.shadows == LightShadows.None)) || (visibleLight.lightType == LightType.Spot && (visibleLight.light == null || visibleLight.light.shadows == LightShadows.None));
		}

		private static Mesh CreateSphereMesh()
		{
			Vector3[] positions =
			{
				new Vector3(0.000f, 0.000f, -1.070f),
				new Vector3(0.174f, -0.535f, -0.910f),
				new Vector3(-0.455f, -0.331f, -0.910f),
				new Vector3(0.562f, 0.000f, -0.910f),
				new Vector3(-0.455f, 0.331f, -0.910f),
				new Vector3(0.174f, 0.535f, -0.910f),
				new Vector3(-0.281f, -0.865f, -0.562f),
				new Vector3(0.736f, -0.535f, -0.562f),
				new Vector3(0.296f, -0.910f, -0.468f),
				new Vector3(-0.910f, 0.000f, -0.562f),
				new Vector3(-0.774f, -0.562f, -0.478f),
				new Vector3(0.000f, -1.070f, 0.000f),
				new Vector3(-0.629f, -0.865f, 0.000f),
				new Vector3(0.629f, -0.865f, 0.000f),
				new Vector3(-1.017f, -0.331f, 0.000f),
				new Vector3(0.957f, 0.000f, -0.478f),
				new Vector3(0.736f, 0.535f, -0.562f),
				new Vector3(1.017f, -0.331f, 0.000f),
				new Vector3(1.017f, 0.331f, 0.000f),
				new Vector3(-0.296f, -0.910f, 0.478f),
				new Vector3(0.281f, -0.865f, 0.562f),
				new Vector3(0.774f, -0.562f, 0.478f),
				new Vector3(-0.736f, -0.535f, 0.562f),
				new Vector3(0.910f, 0.000f, 0.562f),
				new Vector3(0.455f, -0.331f, 0.910f),
				new Vector3(-0.174f, -0.535f, 0.910f),
				new Vector3(0.629f, 0.865f, 0.000f),
				new Vector3(0.774f, 0.562f, 0.478f),
				new Vector3(0.455f, 0.331f, 0.910f),
				new Vector3(0.000f, 0.000f, 1.070f),
				new Vector3(-0.562f, 0.000f, 0.910f),
				new Vector3(-0.957f, 0.000f, 0.478f),
				new Vector3(0.281f, 0.865f, 0.562f),
				new Vector3(-0.174f, 0.535f, 0.910f),
				new Vector3(0.296f, 0.910f, -0.478f),
				new Vector3(-1.017f, 0.331f, 0.000f),
				new Vector3(-0.736f, 0.535f, 0.562f),
				new Vector3(-0.296f, 0.910f, 0.478f),
				new Vector3(0.000f, 1.070f, 0.000f),
				new Vector3(-0.281f, 0.865f, -0.562f),
				new Vector3(-0.774f, 0.562f, -0.478f),
				new Vector3(-0.629f, 0.865f, 0.000f),
			};
			int[] indices =
			{
				0,
				1,
				2,
				0,
				3,
				1,
				2,
				4,
				0,
				0,
				5,
				3,
				0,
				4,
				5,
				1,
				6,
				2,
				3,
				7,
				1,
				1,
				8,
				6,
				1,
				7,
				8,
				9,
				4,
				2,
				2,
				6,
				10,
				10,
				9,
				2,
				8,
				11,
				6,
				6,
				12,
				10,
				11,
				12,
				6,
				7,
				13,
				8,
				8,
				13,
				11,
				10,
				14,
				9,
				10,
				12,
				14,
				3,
				15,
				7,
				5,
				16,
				3,
				3,
				16,
				15,
				15,
				17,
				7,
				17,
				13,
				7,
				16,
				18,
				15,
				15,
				18,
				17,
				11,
				19,
				12,
				13,
				20,
				11,
				11,
				20,
				19,
				17,
				21,
				13,
				13,
				21,
				20,
				12,
				19,
				22,
				12,
				22,
				14,
				17,
				23,
				21,
				18,
				23,
				17,
				21,
				24,
				20,
				23,
				24,
				21,
				20,
				25,
				19,
				19,
				25,
				22,
				24,
				25,
				20,
				26,
				18,
				16,
				18,
				27,
				23,
				26,
				27,
				18,
				28,
				24,
				23,
				27,
				28,
				23,
				24,
				29,
				25,
				28,
				29,
				24,
				25,
				30,
				22,
				25,
				29,
				30,
				14,
				22,
				31,
				22,
				30,
				31,
				32,
				28,
				27,
				26,
				32,
				27,
				33,
				29,
				28,
				30,
				29,
				33,
				33,
				28,
				32,
				34,
				26,
				16,
				5,
				34,
				16,
				14,
				31,
				35,
				14,
				35,
				9,
				31,
				30,
				36,
				30,
				33,
				36,
				35,
				31,
				36,
				37,
				33,
				32,
				36,
				33,
				37,
				38,
				32,
				26,
				34,
				38,
				26,
				38,
				37,
				32,
				5,
				39,
				34,
				39,
				38,
				34,
				4,
				39,
				5,
				9,
				40,
				4,
				9,
				35,
				40,
				4,
				40,
				39,
				35,
				36,
				41,
				41,
				36,
				37,
				41,
				37,
				38,
				40,
				35,
				41,
				40,
				41,
				39,
				41,
				38,
				39,
			};
			Mesh mesh = new Mesh();
			mesh.indexFormat = IndexFormat.UInt16;
			mesh.vertices = positions;
			mesh.triangles = indices;
			return mesh;
		}

		private static Mesh CreateHemisphereMesh()
		{
			Vector3[] positions =
			{
				new Vector3(0.000000f, 0.000000f, 0.000000f),
				new Vector3(1.000000f, 0.000000f, 0.000000f),
				new Vector3(0.923880f, 0.382683f, 0.000000f),
				new Vector3(0.707107f, 0.707107f, 0.000000f),
				new Vector3(0.382683f, 0.923880f, 0.000000f),
				new Vector3(-0.000000f, 1.000000f, 0.000000f),
				new Vector3(-0.382684f, 0.923880f, 0.000000f),
				new Vector3(-0.707107f, 0.707107f, 0.000000f),
				new Vector3(-0.923880f, 0.382683f, 0.000000f),
				new Vector3(-1.000000f, -0.000000f, 0.000000f),
				new Vector3(-0.923880f, -0.382683f, 0.000000f),
				new Vector3(-0.707107f, -0.707107f, 0.000000f),
				new Vector3(-0.382683f, -0.923880f, 0.000000f),
				new Vector3(0.000000f, -1.000000f, 0.000000f),
				new Vector3(0.382684f, -0.923879f, 0.000000f),
				new Vector3(0.707107f, -0.707107f, 0.000000f),
				new Vector3(0.923880f, -0.382683f, 0.000000f),
				new Vector3(0.000000f, 0.000000f, 1.000000f),
				new Vector3(0.707107f, 0.000000f, 0.707107f),
				new Vector3(0.000000f, -0.707107f, 0.707107f),
				new Vector3(0.000000f, 0.707107f, 0.707107f),
				new Vector3(-0.707107f, 0.000000f, 0.707107f),
				new Vector3(0.816497f, -0.408248f, 0.408248f),
				new Vector3(0.408248f, -0.408248f, 0.816497f),
				new Vector3(0.408248f, -0.816497f, 0.408248f),
				new Vector3(0.408248f, 0.816497f, 0.408248f),
				new Vector3(0.408248f, 0.408248f, 0.816497f),
				new Vector3(0.816497f, 0.408248f, 0.408248f),
				new Vector3(-0.816497f, 0.408248f, 0.408248f),
				new Vector3(-0.408248f, 0.408248f, 0.816497f),
				new Vector3(-0.408248f, 0.816497f, 0.408248f),
				new Vector3(-0.408248f, -0.816497f, 0.408248f),
				new Vector3(-0.408248f, -0.408248f, 0.816497f),
				new Vector3(-0.816497f, -0.408248f, 0.408248f),
				new Vector3(0.000000f, -0.923880f, 0.382683f),
				new Vector3(0.923880f, 0.000000f, 0.382683f),
				new Vector3(0.000000f, -0.382683f, 0.923880f),
				new Vector3(0.382683f, 0.000000f, 0.923880f),
				new Vector3(0.000000f, 0.923880f, 0.382683f),
				new Vector3(0.000000f, 0.382683f, 0.923880f),
				new Vector3(-0.923880f, 0.000000f, 0.382683f),
				new Vector3(-0.382683f, 0.000000f, 0.923880f)
			};
			int[] indices =
			{
				0,
				2,
				1,
				0,
				3,
				2,
				0,
				4,
				3,
				0,
				5,
				4,
				0,
				6,
				5,
				0,
				7,
				6,
				0,
				8,
				7,
				0,
				9,
				8,
				0,
				10,
				9,
				0,
				11,
				10,
				0,
				12,
				11,
				0,
				13,
				12,
				0,
				14,
				13,
				0,
				15,
				14,
				0,
				16,
				15,
				0,
				1,
				16,
				22,
				23,
				24,
				25,
				26,
				27,
				28,
				29,
				30,
				31,
				32,
				33,
				14,
				24,
				34,
				35,
				22,
				16,
				36,
				23,
				37,
				2,
				27,
				35,
				38,
				25,
				4,
				37,
				26,
				39,
				6,
				30,
				38,
				40,
				28,
				8,
				39,
				29,
				41,
				10,
				33,
				40,
				34,
				31,
				12,
				41,
				32,
				36,
				15,
				22,
				24,
				18,
				23,
				22,
				19,
				24,
				23,
				3,
				25,
				27,
				20,
				26,
				25,
				18,
				27,
				26,
				7,
				28,
				30,
				21,
				29,
				28,
				20,
				30,
				29,
				11,
				31,
				33,
				19,
				32,
				31,
				21,
				33,
				32,
				13,
				14,
				34,
				15,
				24,
				14,
				19,
				34,
				24,
				1,
				35,
				16,
				18,
				22,
				35,
				15,
				16,
				22,
				17,
				36,
				37,
				19,
				23,
				36,
				18,
				37,
				23,
				1,
				2,
				35,
				3,
				27,
				2,
				18,
				35,
				27,
				5,
				38,
				4,
				20,
				25,
				38,
				3,
				4,
				25,
				17,
				37,
				39,
				18,
				26,
				37,
				20,
				39,
				26,
				5,
				6,
				38,
				7,
				30,
				6,
				20,
				38,
				30,
				9,
				40,
				8,
				21,
				28,
				40,
				7,
				8,
				28,
				17,
				39,
				41,
				20,
				29,
				39,
				21,
				41,
				29,
				9,
				10,
				40,
				11,
				33,
				10,
				21,
				40,
				33,
				13,
				34,
				12,
				19,
				31,
				34,
				11,
				12,
				31,
				17,
				41,
				36,
				21,
				32,
				41,
				19,
				36,
				32
			};
			Mesh mesh = new Mesh();
			mesh.indexFormat = IndexFormat.UInt16;
			mesh.vertices = positions;
			mesh.triangles = indices;
			return mesh;
		}

		private static Mesh CreateFullscreenMesh()
		{
			Vector3[] positions =
			{
				new Vector3(-1.0f, 1.0f, 0.0f),
				new Vector3(-1.0f, -3.0f, 0.0f),
				new Vector3(3.0f, 1.0f, 0.0f)
			};
			int[] indices =
			{
				0,
				1,
				2
			};
			Mesh mesh = new Mesh();
			mesh.indexFormat = IndexFormat.UInt16;
			mesh.vertices = positions;
			mesh.triangles = indices;
			return mesh;
		}

		private static int Align(int s, int alignment)
		{
			return ((s + alignment - 1) / alignment) * alignment;
		}

		private static uint PackTileID(uint i, uint j)
		{
			return i | (j << 16);
		}

		private static uint FloatToUInt(float val)
		{
			byte[] bytes = System.BitConverter.GetBytes(val);
			return bytes[0] | (((uint)bytes[1]) << 8) | (((uint)bytes[2]) << 16) | (((uint)bytes[3]) << 24);
		}

		private static uint Half2ToUInt(float x, float y)
		{
			return (uint)(Mathf.FloatToHalf(x) | (Mathf.FloatToHalf(y) << 16));
		}
	}
}
