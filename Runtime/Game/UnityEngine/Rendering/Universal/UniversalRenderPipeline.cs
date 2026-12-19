#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Rendering.Universal;
#endif
using UnityEngine.Scripting.APIUpdating;
using UnityEngine.Experimental.Rendering;
using Lightmapping = UnityEngine.Experimental.GlobalIllumination.Lightmapping;
using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine.Experimental.GlobalIllumination;

namespace UnityEngine.Rendering.Universal
{
	public sealed class UniversalRenderPipeline : RenderPipeline
	{
		private static class Profiling
		{
			public static class Pipeline
			{
				public static class Renderer
				{
					private const string k_Name = "ScriptableRenderer";
					public static readonly ProfilingSampler setupCullingParameters = new ProfilingSampler("ScriptableRenderer.SetupCullingParameters");
					public static readonly ProfilingSampler setup = new ProfilingSampler("ScriptableRenderer.Setup");
				}

				public static class Context
				{
					private const string k_Name = "Context";
					public static readonly ProfilingSampler submit = new ProfilingSampler("Context.Submit");
				}

				public static class XR
				{
					public static readonly ProfilingSampler mirrorView = new ProfilingSampler("XR Mirror View");
				}

				public static readonly ProfilingSampler beginFrameRendering = new ProfilingSampler("RenderPipeline.BeginFrameRendering");
				public static readonly ProfilingSampler endFrameRendering = new ProfilingSampler("RenderPipeline.EndFrameRendering");
				public static readonly ProfilingSampler beginCameraRendering = new ProfilingSampler("RenderPipeline.BeginCameraRendering");
				public static readonly ProfilingSampler endCameraRendering = new ProfilingSampler("RenderPipeline.EndCameraRendering");
				private const string k_Name = "UniversalRenderPipeline";
				public static readonly ProfilingSampler initializeCameraData = new ProfilingSampler("UniversalRenderPipeline.InitializeCameraData");
				public static readonly ProfilingSampler initializeStackedCameraData = new ProfilingSampler("UniversalRenderPipeline.InitializeStackedCameraData");
				public static readonly ProfilingSampler initializeAdditionalCameraData = new ProfilingSampler("UniversalRenderPipeline.InitializeAdditionalCameraData");
				public static readonly ProfilingSampler initializeRenderingData = new ProfilingSampler("UniversalRenderPipeline.InitializeRenderingData");
				public static readonly ProfilingSampler initializeShadowData = new ProfilingSampler("UniversalRenderPipeline.InitializeShadowData");
				public static readonly ProfilingSampler initializeLightData = new ProfilingSampler("UniversalRenderPipeline.InitializeLightData");
				public static readonly ProfilingSampler getPerObjectLightFlags = new ProfilingSampler("UniversalRenderPipeline.GetPerObjectLightFlags");
				public static readonly ProfilingSampler getMainLightIndex = new ProfilingSampler("UniversalRenderPipeline.GetMainLightIndex");
				public static readonly ProfilingSampler setupPerFrameShaderConstants = new ProfilingSampler("UniversalRenderPipeline.SetupPerFrameShaderConstants");
			}

			private static Dictionary<int, ProfilingSampler> s_HashSamplerCache = new Dictionary<int, ProfilingSampler>();
			public static readonly ProfilingSampler unknownSampler = new ProfilingSampler("UniversalRenderPipeline.RenderSingleCamera: Unknown");
			public static ProfilingSampler TryGetOrAddCameraSampler(Camera camera)
			{
				return unknownSampler;
			}
		}

		public static class CustomRPTime
		{
			public static bool _Enabled = true;
			public static double _Time = 0.0;
			public static double _PrevTime = 0.0;
			public static readonly double _TimeResetValue = 86456.6298267911;
		}

		public const string k_ShaderTagName = "UniversalPipeline";
		public const string k_ProfilingUnknownSamplerName = "UniversalRenderPipeline.RenderSingleCamera: Unknown";
		internal static XRSystem m_XRSystem = new XRSystem();
		public static event Action<ScriptableRenderContext, Camera[]> customBeginFrameRendering;
		private const int k_MaxVisibleAdditionalLightsMobileShaderLevelLessThan45 = 16;
		private const int k_MaxVisibleAdditionalLightsMobile = 32;
		private const int k_MaxVisibleAdditionalLightsNonMobile = 256;
		public static float overwriteShadowDistance { get; set; } = -1f;

		private static Vector4 k_DefaultLightPosition = new Vector4(0.0f, 0.0f, 1.0f, 0.0f);
		private static Vector4 k_DefaultLightColor = Color.black;
		private static Vector4 k_DefaultLightAttenuation = new Vector4(0.0f, 1.0f, 0.0f, 1.0f);
		private static Vector4 k_DefaultLightSpotDirection = new Vector4(0.0f, 0.0f, 1.0f, 0.0f);
		private static Vector4 k_DefaultLightsProbeChannel = new Vector4(0.0f, 0.0f, 0.0f, 0.0f);
		private static List<Vector4> m_ShadowBiasData = new List<Vector4>();
		private Comparison<Camera> cameraComparison = (camera1, camera2) =>
		{
			return (int)camera1.depth - (int)camera2.depth;
		};
		private static Lightmapping.RequestLightsDelegate lightsDelegate = (Light[] requests, NativeArray<LightDataGI> lightsOutput) =>
		{
			LightDataGI lightData = new LightDataGI();
			for (int i = 0; i < requests.Length; i++)
			{
				Light light = requests[i];
				lightData.InitNoBake(light.GetInstanceID());
				lightsOutput[i] = lightData;
			}
		};
		public static bool gpuIsSaveMode { get; set; }

		public static readonly float ResolutionRateScreenOnGpuSaveMode = 0.6666667f;
		public static readonly float ResolutionRateRTOnGpuSaveMode = 0.7f;
		public static float maxShadowBias
		{
			get
			{
				return 10.0f;
			}
		}

		public static float minRenderScale
		{
			get
			{
				return 0.1f;
			}
		}

		public static float maxRenderScale
		{
			get
			{
				return 2.0f;
			}
		}

		public static int maxPerObjectLights
		{
			get
			{
				return (SystemInfo.graphicsDeviceType == GraphicsDeviceType.OpenGLES2) ? 4 : 8;
			}
		}

		public static int maxVisibleAdditionalLights
		{
			get
			{
				bool isMobile = Application.isMobilePlatform;
				if (isMobile && (SystemInfo.graphicsDeviceType == GraphicsDeviceType.OpenGLES2 || (SystemInfo.graphicsDeviceType == GraphicsDeviceType.OpenGLES3 && Graphics.minOpenGLESVersion <= OpenGLESVersion.OpenGLES30)))
					return k_MaxVisibleAdditionalLightsMobileShaderLevelLessThan45;
				return (isMobile || SystemInfo.graphicsDeviceType == GraphicsDeviceType.OpenGLCore || SystemInfo.graphicsDeviceType == GraphicsDeviceType.OpenGLES2 || SystemInfo.graphicsDeviceType == GraphicsDeviceType.OpenGLES3) ? k_MaxVisibleAdditionalLightsMobile : k_MaxVisibleAdditionalLightsNonMobile;
			}
		}

		public static UniversalRenderPipelineAsset asset
		{
			get
			{
				return GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
			}
		}

		public UniversalRenderPipeline(UniversalRenderPipelineAsset asset)
		{
			int currentAA = QualitySettings.antiAliasing < 1 ? 1 : QualitySettings.antiAliasing;
			if (currentAA != asset.msaaSampleCount)
			{
				QualitySettings.antiAliasing = asset.msaaSampleCount;
				XRSystem.UpdateMSAALevel(asset.msaaSampleCount);
			}

			XRSystem.UpdateRenderScale(asset.renderScale);
			Shader.globalRenderPipeline = "UniversalPipeline,LightweightPipeline";
			Lightmapping.SetDelegate(lightsDelegate);
			CameraCaptureBridge.enabled = true;
			RenderingUtils.ClearSystemInfoCache();
			CustomRPTime._Time = 0.0;
			CustomRPTime._PrevTime = Time.timeAsDouble;
			overwriteShadowDistance = -1f;
		}

		protected override void Dispose(bool disposing)
		{
			base.Dispose(disposing);

			Shader.globalRenderPipeline = "";
			SupportedRenderingFeatures.active = new SupportedRenderingFeatures();
			ShaderData.instance.Dispose();
			DeferredShaderData.instance.Dispose();

			m_XRSystem?.Dispose();

#if UNITY_EDITOR
            SceneViewDrawMode.ResetDrawMode();
#endif
			Lightmapping.ResetDelegate();
			CameraCaptureBridge.enabled = false;
		}

		protected override void Render(ScriptableRenderContext renderContext, Camera[] cameras)
		{
			using var profScope = new ProfilingScope(null, ProfilingSampler.Get(URPProfileId.UniversalRenderTotal));

			using(new ProfilingScope(null, Profiling.Pipeline.beginFrameRendering))
			{
				BeginFrameRendering(renderContext, cameras);
			}

			GraphicsSettings.lightsUseLinearIntensity = (QualitySettings.activeColorSpace == ColorSpace.Linear);
			GraphicsSettings.useScriptableRenderPipelineBatching = asset.useSRPBatcher;
			SetupPerFrameShaderConstants();
			XRSystem.UpdateMSAALevel(asset.msaaSampleCount);
			if (customBeginFrameRendering != null)
				customBeginFrameRendering(renderContext, cameras);
			SortCameras(cameras);
			for (int i = 0; i < cameras.Length; ++i)
			{
				var camera = cameras[i];
				if (IsGameCamera(camera))
				{
					RenderCameraStack(renderContext, camera);
				}
				else
				{
					using (new ProfilingScope(null, Profiling.Pipeline.beginCameraRendering))
					{
						BeginCameraRendering(renderContext, camera);
					}
					UpdateVolumeFramework(camera, null);

					RenderSingleCamera(renderContext, camera);

					using (new ProfilingScope(null, Profiling.Pipeline.endCameraRendering))
					{
						EndCameraRendering(renderContext, camera);
					}
				}
			}
			using(new ProfilingScope(null, Profiling.Pipeline.endFrameRendering))
			{
				EndFrameRendering(renderContext, cameras);
			}

			if (CustomRPTime._Enabled)
			{
				double now = Time.timeAsDouble;
				double prev = CustomRPTime._PrevTime;
				CustomRPTime._PrevTime = now;
				CustomRPTime._Time += now - prev;
				if (CustomRPTime._Time >= CustomRPTime._TimeResetValue)
					CustomRPTime._Time -= CustomRPTime._TimeResetValue;
			}
		}

		public static void RenderSingleCamera(ScriptableRenderContext context, Camera camera)
		{
			UniversalAdditionalCameraData additionalCameraData = null;
			if (IsGameCamera(camera))
				camera.gameObject.TryGetComponent(out additionalCameraData);

			if (additionalCameraData != null && additionalCameraData.renderType != CameraRenderType.Base)
			{
				Debug.LogWarning("Only Base cameras can be rendered with standalone RenderSingleCamera. Camera will be skipped.");
				return;
			}

			InitializeCameraData(camera, additionalCameraData, true, out var cameraData);
			RenderSingleCamera(context, cameraData, cameraData.postProcessEnabled);
		}

		private static bool TryGetCullingParameters(CameraData cameraData, out ScriptableCullingParameters cullingParams)
		{
			if (cameraData.xr.enabled)
			{
				cullingParams = cameraData.xr.cullingParams;

				if (!cameraData.camera.usePhysicalProperties)
					cameraData.camera.fieldOfView = 57.29578f * Mathf.Atan(1.0f / cullingParams.stereoProjectionMatrix.m11) * 2.0f;

				return true;
			}

			return cameraData.camera.TryGetCullingParameters(false, out cullingParams);
		}

		private static void RenderSingleCamera(ScriptableRenderContext context, CameraData cameraData, bool anyPostProcessingEnabled)
		{
			Camera camera = cameraData.camera;
			var renderer = cameraData.renderer;
			if (renderer == null)
			{
				Debug.LogWarning(string.Format("Trying to render {0} with an invalid renderer. Camera rendering will be skipped.", camera.name));
				return;
			}

			if (!TryGetCullingParameters(cameraData, out var cullingParameters))
				return;

			ScriptableRenderer.current = renderer;
			bool isSceneViewCamera = cameraData.isSceneViewCamera;

			CommandBuffer cmd = CommandBufferPool.Get();
			ProfilingSampler sampler = Profiling.TryGetOrAddCameraSampler(camera);
			using (new ProfilingScope(cmd, sampler))
			{
				renderer.Clear(cameraData.renderType);

				using (new ProfilingScope( cmd, Profiling.Pipeline.Renderer.setupCullingParameters))
				{
					renderer.SetupCullingParameters(ref cullingParameters, ref cameraData);
				}

				context.ExecuteCommandBuffer(cmd);
				cmd.Clear();

#if UNITY_EDITOR
                // Emit scene view UI
                if (cameraData.cameraType == CameraType.SceneView)
                {
                    ScriptableRenderContext.EmitWorldGeometryForSceneView(camera);
                }
#endif
				var cullResults = context.Cull(ref cullingParameters);
				InitializeRenderingData(asset, ref cameraData, ref cullResults, anyPostProcessingEnabled, out var renderingData);

				using (new ProfilingScope(cmd, Profiling.Pipeline.Renderer.setup))
				{
					renderer.Setup(context, ref renderingData);
				}

				renderer.Execute(context, ref renderingData);

			}

			cameraData.xr.EndCamera(cmd, cameraData);
			context.ExecuteCommandBuffer(cmd);
			CommandBufferPool.Release(cmd);

			using (new ProfilingScope(cmd, Profiling.Pipeline.Context.submit))
			{
				context.Submit();
			}

			ScriptableRenderer.current = null;
		}

		private static void RenderCameraStack(ScriptableRenderContext context, Camera baseCamera)
		{
			using var profScope = new ProfilingScope(null, ProfilingSampler.Get(URPProfileId.RenderCameraStack));

			baseCamera.TryGetComponent<UniversalAdditionalCameraData>(out var baseCameraAdditionalData);

			if (baseCameraAdditionalData != null && baseCameraAdditionalData.renderType == CameraRenderType.Overlay)
				return;

			var renderer = baseCameraAdditionalData?.scriptableRenderer;
			bool supportsCameraStacking = renderer != null && renderer.supportedRenderingFeatures.cameraStacking;
			List<Camera> cameraStack = (supportsCameraStacking) ? baseCameraAdditionalData?.cameraStack : null;

			bool anyPostProcessingEnabled = baseCameraAdditionalData != null && baseCameraAdditionalData.renderPostProcessing;

			int lastActiveOverlayCameraIndex = -1;
			if (cameraStack != null)
			{
				var baseCameraRendererType = baseCameraAdditionalData?.scriptableRenderer.GetType();
				bool shouldUpdateCameraStack = false;

				for (int i = 0; i < cameraStack.Count; ++i)
				{
					Camera currCamera = cameraStack[i];
					if (currCamera == null)
					{
						shouldUpdateCameraStack = true;
						continue;
					}

					if (currCamera.isActiveAndEnabled)
					{
						currCamera.TryGetComponent<UniversalAdditionalCameraData>(out var data);

						if (data == null || data.renderType != CameraRenderType.Overlay)
						{
							Debug.LogWarning(string.Format("Stack can only contain Overlay cameras. {0} will skip rendering.", currCamera.name));
							continue;
						}

						var currCameraRendererType = data?.scriptableRenderer.GetType();
						if (currCameraRendererType != baseCameraRendererType)
						{
							var renderer2DType = typeof(Experimental.Rendering.Universal.Renderer2D);
							if (currCameraRendererType != renderer2DType && baseCameraRendererType != renderer2DType)
							{
								Debug.LogWarning(string.Format("Only cameras with compatible renderer types can be stacked. {0} will skip rendering", currCamera.name));
								continue;
							}
						}

						anyPostProcessingEnabled |= data.renderPostProcessing;
						lastActiveOverlayCameraIndex = i;
					}
				}
				if(shouldUpdateCameraStack)
				{
					baseCameraAdditionalData.UpdateCameraStack();
				}
			}

			anyPostProcessingEnabled &= SystemInfo.graphicsDeviceType != GraphicsDeviceType.OpenGLES2;

			bool isStackedRendering = lastActiveOverlayCameraIndex != -1;

			InitializeCameraData(baseCamera, baseCameraAdditionalData, !isStackedRendering, out var baseCameraData);

			var originalTargetDesc = baseCameraData.cameraTargetDescriptor;
			var xrActive = false;
			var xrPasses = m_XRSystem.SetupFrame(baseCameraData);
			foreach (XRPass xrPass in xrPasses)
			{
				baseCameraData.xr = xrPass;

				baseCameraData.isStereoEnabled = xrPass.enabled;

				if (baseCameraData.xr.enabled)
				{
					xrActive = true;
					m_XRSystem.UpdateCameraData(ref baseCameraData, baseCameraData.xr);
				}
				using(new ProfilingScope(null, Profiling.Pipeline.beginCameraRendering))
				{
					BeginCameraRendering(context, baseCamera);
				}
				UpdateVolumeFramework(baseCamera, baseCameraAdditionalData);
				RenderSingleCamera(context, baseCameraData, anyPostProcessingEnabled);
				using (new ProfilingScope(null, Profiling.Pipeline.endCameraRendering))
				{
					EndCameraRendering(context, baseCamera);
				}

				if (isStackedRendering)
				{
					for (int i = 0; i < cameraStack.Count; ++i)
					{
						var currCamera = cameraStack[i];
						if (!currCamera.isActiveAndEnabled)
							continue;

						currCamera.TryGetComponent<UniversalAdditionalCameraData>(out var currCameraData);
						if (currCameraData != null)
						{
							CameraData overlayCameraData = baseCameraData;
							bool lastCamera = i == lastActiveOverlayCameraIndex;

							using (new ProfilingScope(null, Profiling.Pipeline.beginCameraRendering))
							{
								BeginCameraRendering(context, currCamera);
							}
							UpdateVolumeFramework(currCamera, currCameraData);
							InitializeAdditionalCameraData(currCamera, currCameraData, lastCamera, ref overlayCameraData);
							if (baseCameraData.xr.enabled)
								m_XRSystem.UpdateFromCamera(ref overlayCameraData.xr, overlayCameraData);
							RenderSingleCamera(context, overlayCameraData, anyPostProcessingEnabled);

							using (new ProfilingScope(null, Profiling.Pipeline.endCameraRendering))
							{
								EndCameraRendering(context, currCamera);
							}
						}
					}
				}

				if (baseCameraData.xr.enabled)
					baseCameraData.cameraTargetDescriptor = originalTargetDesc;
			}

			if (xrActive)
			{
				CommandBuffer cmd = CommandBufferPool.Get();
				using (new ProfilingScope(cmd, Profiling.Pipeline.XR.mirrorView))
				{
					m_XRSystem.RenderMirrorView(cmd, baseCamera);
				}

				context.ExecuteCommandBuffer(cmd);
				context.Submit();
				CommandBufferPool.Release(cmd);
			}

			m_XRSystem.ReleaseFrame();
		}

		private static void UpdateVolumeFramework(Camera camera, UniversalAdditionalCameraData additionalCameraData)
		{
			using var profScope = new ProfilingScope(null, ProfilingSampler.Get(URPProfileId.UpdateVolumeFramework));

			LayerMask layerMask = 1;
			Transform trigger = camera.transform;

			if (additionalCameraData != null)
			{
				layerMask = additionalCameraData.volumeLayerMask;
				trigger = additionalCameraData.volumeTrigger != null
					? additionalCameraData.volumeTrigger
					: trigger;
			}
			else if (camera.cameraType == CameraType.SceneView)
			{
				var mainCamera = Camera.main;
				UniversalAdditionalCameraData mainAdditionalCameraData = null;

				if (mainCamera != null && mainCamera.TryGetComponent(out mainAdditionalCameraData))
					layerMask = mainAdditionalCameraData.volumeLayerMask;

				trigger = mainAdditionalCameraData != null && mainAdditionalCameraData.volumeTrigger != null ? mainAdditionalCameraData.volumeTrigger : trigger;
			}

			VolumeManager.instance.Update(trigger, layerMask);
		}

		private static bool CheckPostProcessForDepth(in CameraData cameraData)
		{
			if (!cameraData.postProcessEnabled)
				return false;

			if (cameraData.antialiasing == AntialiasingMode.SubpixelMorphologicalAntiAliasing)
				return true;

			var stack = VolumeManager.instance.stack;

			if (stack.GetComponent<DepthOfField>().IsActive())
				return true;

			if (stack.GetComponent<MotionBlur>().IsActive())
				return true;

			return false;
		}

		private static void SetSupportedRenderingFeatures()
		{
#if UNITY_EDITOR
            SupportedRenderingFeatures.active = new SupportedRenderingFeatures()
            {
                reflectionProbeModes = SupportedRenderingFeatures.ReflectionProbeModes.None,
                defaultMixedLightingModes = SupportedRenderingFeatures.LightmapMixedBakeModes.Subtractive,
                mixedLightingModes = SupportedRenderingFeatures.LightmapMixedBakeModes.Subtractive | SupportedRenderingFeatures.LightmapMixedBakeModes.IndirectOnly | SupportedRenderingFeatures.LightmapMixedBakeModes.Shadowmask,
                lightmapBakeTypes = LightmapBakeType.Baked | LightmapBakeType.Mixed,
                lightmapsModes = LightmapsMode.CombinedDirectional | LightmapsMode.NonDirectional,
                lightProbeProxyVolumes = false,
                motionVectors = false,
                receiveShadows = false,
                reflectionProbes = true,
                particleSystemInstancing = true
            };
            SceneViewDrawMode.SetupDrawMode();
#endif
		}

		private static void InitializeCameraData(Camera camera, UniversalAdditionalCameraData additionalCameraData, bool resolveFinalTarget, out CameraData cameraData)
		{
			using var profScope = new ProfilingScope(null, Profiling.Pipeline.initializeCameraData);

			cameraData = new CameraData();
			InitializeStackedCameraData(camera, additionalCameraData, ref cameraData);
			InitializeAdditionalCameraData(camera, additionalCameraData, resolveFinalTarget, ref cameraData);
		}

		private static void InitializeStackedCameraData(Camera baseCamera, UniversalAdditionalCameraData baseAdditionalCameraData, ref CameraData cameraData)
		{
			using var profScope = new ProfilingScope(null, Profiling.Pipeline.initializeStackedCameraData);

			var settings = asset;
			cameraData.targetTexture = baseCamera.targetTexture;
			cameraData.cameraType = baseCamera.cameraType;
			bool isSceneViewCamera = cameraData.isSceneViewCamera;

			if (isSceneViewCamera)
			{
				cameraData.volumeLayerMask = 1;
				cameraData.volumeTrigger = null;
				cameraData.isStopNaNEnabled = false;
				cameraData.isDitheringEnabled = false;
				cameraData.antialiasing = AntialiasingMode.None;
				cameraData.antialiasingQuality = AntialiasingQuality.High;
				cameraData.xrRendering = false;
				cameraData.isAutoReduction = false;
				cameraData.customRenderingFlag = CustomCameraRenderingFlag.Default;
			}
			else if (baseAdditionalCameraData != null)
			{
				cameraData.volumeLayerMask = baseAdditionalCameraData.volumeLayerMask;
				cameraData.volumeTrigger = baseAdditionalCameraData.volumeTrigger == null ? baseCamera.transform : baseAdditionalCameraData.volumeTrigger;
				cameraData.isStopNaNEnabled = baseAdditionalCameraData.stopNaN && SystemInfo.graphicsShaderLevel >= 35;
				cameraData.isDitheringEnabled = baseAdditionalCameraData.dithering;
				cameraData.antialiasing = baseAdditionalCameraData.antialiasing;
				cameraData.antialiasingQuality = baseAdditionalCameraData.antialiasingQuality;
				cameraData.xrRendering = baseAdditionalCameraData.allowXRRendering && m_XRSystem.RefreshXrSdk();
				cameraData.isAutoReduction = baseAdditionalCameraData.isAutoReduction;
				cameraData.customRenderingFlag = baseAdditionalCameraData.customRenderingFlag;
			}
			else
			{
				cameraData.volumeLayerMask = 1;
				cameraData.volumeTrigger = null;
				cameraData.isStopNaNEnabled = false;
				cameraData.isDitheringEnabled = false;
				cameraData.antialiasing = AntialiasingMode.None;
				cameraData.antialiasingQuality = AntialiasingQuality.High;
				cameraData.xrRendering = m_XRSystem.RefreshXrSdk();
				cameraData.isAutoReduction = false;
				cameraData.customRenderingFlag = CustomCameraRenderingFlag.Default;
			}

			if (settings.customRenderingFlag == CustomRenderingFlag.SkipRendering)
				cameraData.customRenderingFlag = CustomCameraRenderingFlag.SkipRendering;

			var renderer = baseAdditionalCameraData?.scriptableRenderer;
			bool rendererSupportsMSAA = renderer != null && renderer.supportedRenderingFeatures.msaa;

			int msaaSamples = 1;
			if (baseCamera.allowMSAA && settings.msaaSampleCount > 1 && rendererSupportsMSAA)
				msaaSamples = (baseCamera.targetTexture != null) ? baseCamera.targetTexture.antiAliasing : settings.msaaSampleCount;
			if (cameraData.xrRendering)
				msaaSamples = XRSystem.GetMSAALevel();

			cameraData.isHdrEnabled = baseCamera.allowHDR && settings.supportsHDR;

			Rect cameraRect = baseCamera.rect;
			cameraData.pixelRect = baseCamera.pixelRect;
			cameraData.pixelWidth = baseCamera.pixelWidth;
			cameraData.pixelHeight = baseCamera.pixelHeight;
			cameraData.aspectRatio = (float)cameraData.pixelWidth / (float)cameraData.pixelHeight;
			cameraData.isDefaultViewport = (!(Math.Abs(cameraRect.x) > 0.0f || Math.Abs(cameraRect.y) > 0.0f ||
				Math.Abs(cameraRect.width) < 1.0f || Math.Abs(cameraRect.height) < 1.0f));

			if (gpuIsSaveMode)
			{
				if (cameraData.targetTexture != null && cameraData.isAutoReduction)
				{
					int reducedWidth = (baseCamera.pixelWidth / 3) * 2;
					int reducedHeight = (baseCamera.pixelHeight / 3) * 2;
					cameraData.pixelRect = baseCamera.pixelRect;
					cameraData.pixelRect.Set(0f, 0f, reducedWidth, reducedHeight);
					cameraData.pixelWidth = reducedWidth;
					cameraData.pixelHeight = reducedHeight;
					cameraData.isDefaultViewport = false;
					cameraData.aspectRatio = (float)reducedWidth / (float)reducedHeight;
				}
			}

			const float kRenderScaleThreshold = 0.05f;
			cameraData.renderScale = (Mathf.Abs(1.0f - settings.renderScale) < kRenderScaleThreshold) ? 1.0f : settings.renderScale;

			cameraData.xr = m_XRSystem.emptyPass;
			XRSystem.UpdateRenderScale(cameraData.renderScale);

			var commonOpaqueFlags = SortingCriteria.CommonOpaque;
			var noFrontToBackOpaqueFlags = SortingCriteria.SortingLayer | SortingCriteria.RenderQueue | SortingCriteria.OptimizeStateChanges | SortingCriteria.CanvasOrder;
			bool hasHSRGPU = SystemInfo.hasHiddenSurfaceRemovalOnGPU;
			bool canSkipFrontToBackSorting = (baseCamera.opaqueSortMode == OpaqueSortMode.Default && hasHSRGPU) || baseCamera.opaqueSortMode == OpaqueSortMode.NoDistanceSort;

			cameraData.defaultOpaqueSortFlags = canSkipFrontToBackSorting ? noFrontToBackOpaqueFlags : commonOpaqueFlags;
			cameraData.captureActions = CameraCaptureBridge.GetCaptureActions(baseCamera);

			bool needsAlphaChannel = Graphics.preserveFramebufferAlpha;
			cameraData.cameraTargetDescriptor = CreateRenderTextureDescriptor(baseCamera, cameraData.renderScale,
				cameraData.isHdrEnabled, msaaSamples, needsAlphaChannel);

			if (gpuIsSaveMode)
			{
				if (cameraData.targetTexture != null && cameraData.isAutoReduction)
				{
					cameraData.cameraTargetDescriptor.width = (cameraData.cameraTargetDescriptor.width / 3) * 2;
					cameraData.cameraTargetDescriptor.height = (cameraData.cameraTargetDescriptor.height / 3) * 2;
				}
			}
		}

		private static void InitializeAdditionalCameraData(Camera camera, UniversalAdditionalCameraData additionalCameraData, bool resolveFinalTarget, ref CameraData cameraData)
		{
			using var profScope = new ProfilingScope(null, Profiling.Pipeline.initializeAdditionalCameraData);

			var settings = asset;
			cameraData.camera = camera;

			bool anyShadowsEnabled = settings.supportsMainLightShadows || settings.supportsAdditionalLightShadows;
			cameraData.maxShadowDistance = Mathf.Min(settings.shadowDistance, camera.farClipPlane);
			if (overwriteShadowDistance > 0.0f)
				cameraData.maxShadowDistance = 300f;
			cameraData.maxShadowDistance = (anyShadowsEnabled && cameraData.maxShadowDistance >= camera.nearClipPlane) ? cameraData.maxShadowDistance : 0.0f;

			bool isSceneViewCamera = cameraData.isSceneViewCamera;
			if (isSceneViewCamera)
			{
				cameraData.renderType = CameraRenderType.Base;
				cameraData.clearDepth = true;
				cameraData.postProcessEnabled = CoreUtils.ArePostProcessesEnabled(camera);
				cameraData.requiresDepthTexture = settings.supportsCameraDepthTexture;
				cameraData.requiresOpaqueTexture = settings.supportsCameraOpaqueTexture;
				cameraData.renderer = asset.scriptableRenderer;
			}
			else if (additionalCameraData != null)
			{
				cameraData.renderType = additionalCameraData.renderType;
				cameraData.clearDepth = (additionalCameraData.renderType != CameraRenderType.Base) ? additionalCameraData.clearDepth : true;
				cameraData.postProcessEnabled = additionalCameraData.renderPostProcessing;
				cameraData.maxShadowDistance = (additionalCameraData.renderShadows) ? cameraData.maxShadowDistance : 0.0f;
				cameraData.requiresDepthTexture = additionalCameraData.requiresDepthTexture;
				cameraData.requiresOpaqueTexture = additionalCameraData.requiresColorTexture;
				cameraData.renderer = additionalCameraData.scriptableRenderer;
			}
			else
			{
				cameraData.renderType = CameraRenderType.Base;
				cameraData.clearDepth = true;
				cameraData.postProcessEnabled = false;
				cameraData.requiresDepthTexture = settings.supportsCameraDepthTexture;
				cameraData.requiresOpaqueTexture = settings.supportsCameraOpaqueTexture;
				cameraData.renderer = asset.scriptableRenderer;
			}

			cameraData.postProcessEnabled &= SystemInfo.graphicsDeviceType != GraphicsDeviceType.OpenGLES2;

			cameraData.requiresDepthTexture |= isSceneViewCamera || CheckPostProcessForDepth(cameraData);
			cameraData.resolveFinalTarget = resolveFinalTarget;

			bool isOverlayCamera = (cameraData.renderType == CameraRenderType.Overlay);
			if (isOverlayCamera)
			{
				cameraData.requiresDepthTexture = false;
				cameraData.requiresOpaqueTexture = false;
			}

			Matrix4x4 projectionMatrix = camera.projectionMatrix;

			if (isOverlayCamera && !camera.orthographic && cameraData.pixelRect != camera.pixelRect)
			{
				float cotangent = camera.projectionMatrix.m00 * camera.aspect;

				float newCotangent = cotangent / cameraData.aspectRatio;
				projectionMatrix.m00 = newCotangent;
			}

			cameraData.SetViewAndProjectionMatrix(camera.worldToCameraMatrix, projectionMatrix);
		}

		private static void InitializeRenderingData(UniversalRenderPipelineAsset settings, ref CameraData cameraData, ref CullingResults cullResults, bool anyPostProcessingEnabled, out RenderingData renderingData)
		{
			using var profScope = new ProfilingScope(null, Profiling.Pipeline.initializeRenderingData);
			var visibleLights = cullResults.visibleLights;
			int customShadowLightIndex = GetCustomShadowLightIndex(visibleLights);
			string subLightTag = cameraData.renderer.GetSubLightTag();
			int mainLightIndex = GetCustomMainLightIndex(settings, visibleLights, subLightTag, customShadowLightIndex);
			int subLightIndex = GetCustomSubLightIndex(visibleLights, subLightTag);
			bool mainLightCastShadows = false;
			bool additionalLightsCastShadows = false;
			if (cameraData.maxShadowDistance > 0.0f)
			{
				mainLightCastShadows = (mainLightIndex != -1 && visibleLights[mainLightIndex].light != null &&
										visibleLights[mainLightIndex].light.shadows != LightShadows.None);
				if (settings.additionalLightsRenderingMode == LightRenderingMode.PerPixel)
				{
					for (int i = 0; i < visibleLights.Length; ++i)
					{
						if (i == customShadowLightIndex || i == mainLightIndex || i == subLightIndex)
							continue;
						Light light = visibleLights[i].light;
						if (visibleLights[i].lightType == LightType.Spot && light != null && light.shadows != LightShadows.None)
						{
							additionalLightsCastShadows = true;
							break;
						}
					}
				}
			}

			renderingData.cullResults = cullResults;
			renderingData.cameraData = cameraData;
			InitializeLightData(settings, visibleLights, mainLightIndex, subLightIndex, customShadowLightIndex, out renderingData.lightData);
			InitializeShadowData(settings, visibleLights, mainLightCastShadows, additionalLightsCastShadows && !renderingData.lightData.shadeAdditionalLightsPerVertex, out renderingData.shadowData);
			InitializePostProcessingData(settings, out renderingData.postProcessingData);
			renderingData.supportsDynamicBatching = settings.supportsDynamicBatching;
			renderingData.perObjectData = GetPerObjectLightFlags(renderingData.lightData.additionalLightsCount);
			renderingData.postProcessingEnabled = anyPostProcessingEnabled;
			renderingData.gpuSaveMode = gpuIsSaveMode;
		}

		private static void InitializeShadowData(UniversalRenderPipelineAsset settings, NativeArray<VisibleLight> visibleLights, bool mainLightCastShadows, bool additionalLightsCastShadows, out ShadowData shadowData)
		{
			using var profScope = new ProfilingScope(null, Profiling.Pipeline.initializeShadowData);

			m_ShadowBiasData.Clear();

			for (int i = 0; i < visibleLights.Length; ++i)
			{
				Light light = visibleLights[i].light;
				UniversalAdditionalLightData data = null;
				if (light != null)
				{
					light.gameObject.TryGetComponent(out data);
				}

				if (data && !data.usePipelineSettings)
					m_ShadowBiasData.Add(new Vector4(light.shadowBias, light.shadowNormalBias, 0.0f, 0.0f));
				else
					m_ShadowBiasData.Add(new Vector4(settings.shadowDepthBias, settings.shadowNormalBias, 0.0f, 0.0f));
			}

			shadowData.bias = m_ShadowBiasData;
			shadowData.supportsMainLightShadows = SystemInfo.supportsShadows && settings.supportsMainLightShadows && mainLightCastShadows;

			shadowData.requiresScreenSpaceShadowResolve = false;

			shadowData.mainLightShadowCascadesCount = settings.shadowCascadeCount;
			shadowData.mainLightShadowmapWidth = CalcMainLightShadowmapResolution(settings);
			shadowData.mainLightShadowmapHeight = CalcMainLightShadowmapResolution(settings);

			switch (shadowData.mainLightShadowCascadesCount)
			{
				case 1:
					shadowData.mainLightShadowCascadesSplit = new Vector3(1.0f, 0.0f, 0.0f);
					break;

				case 2:
					shadowData.mainLightShadowCascadesSplit = new Vector3(settings.cascade2Split, 1.0f, 0.0f);
					break;

				case 3:
					shadowData.mainLightShadowCascadesSplit = new Vector3(settings.cascade3Split.x, settings.cascade3Split.y, 0.0f);
					break;

				default:
					shadowData.mainLightShadowCascadesSplit = settings.cascade4Split;
					break;
			}

			shadowData.supportsAdditionalLightShadows = SystemInfo.supportsShadows && settings.supportsAdditionalLightShadows && additionalLightsCastShadows;
			shadowData.additionalLightsShadowmapWidth = shadowData.additionalLightsShadowmapHeight = settings.additionalLightsShadowmapResolution;
			shadowData.supportsSoftShadows = settings.supportsSoftShadows && (shadowData.supportsMainLightShadows || shadowData.supportsAdditionalLightShadows);
			shadowData.shadowmapDepthBufferBits = 16;
		}

		private static void InitializePostProcessingData(UniversalRenderPipelineAsset settings, out PostProcessingData postProcessingData)
		{
			postProcessingData.gradingMode = settings.supportsHDR ? settings.colorGradingMode : ColorGradingMode.LowDynamicRange;
			postProcessingData.lutSize = settings.colorGradingLutSize;
		}

		private static void InitializeLightData(UniversalRenderPipelineAsset settings, NativeArray<VisibleLight> visibleLights, int mainLightIndex, int subLightIndex, int customShadowLightIndex, out LightData lightData)
		{
			ProfilingScope profScope = new ProfilingScope(null, Profiling.Pipeline.initializeLightData);
			int maxPerObjectAdditionalLights = UniversalRenderPipeline.maxPerObjectLights;
			int maxVisibleAdditionalLights = UniversalRenderPipeline.maxVisibleAdditionalLights;
			lightData.mainLightIndex = mainLightIndex;
			if (settings.additionalLightsRenderingMode != LightRenderingMode.Disabled)
			{
				lightData.additionalLightsCount = (mainLightIndex != -1) ? visibleLights.Length - 1 : visibleLights.Length;
				if (subLightIndex != -1)
					lightData.additionalLightsCount -= 1;
				if (customShadowLightIndex != -1)
					lightData.additionalLightsCount -= 1;
				lightData.additionalLightsCount = Math.Min(lightData.additionalLightsCount, maxVisibleAdditionalLights);
				lightData.maxPerObjectAdditionalLightsCount = Math.Min(settings.maxAdditionalLightsCount, maxPerObjectAdditionalLights);
			}
			else
			{
				lightData.additionalLightsCount = 0;
				lightData.maxPerObjectAdditionalLightsCount = 0;
			}

			lightData.shadeAdditionalLightsPerVertex = settings.additionalLightsRenderingMode == LightRenderingMode.PerVertex;
			lightData.visibleLights = visibleLights;
			lightData.supportsMixedLighting = settings.supportsMixedLighting;
			lightData.subLightIndex = subLightIndex;
			lightData.customShadowLightIndex = customShadowLightIndex;
			profScope.Dispose();
		}

		private static PerObjectData GetPerObjectLightFlags(int additionalLightsCount)
		{
			using var profScope = new ProfilingScope(null, Profiling.Pipeline.getPerObjectLightFlags);

			var configuration = PerObjectData.ReflectionProbes | PerObjectData.Lightmaps | PerObjectData.LightProbe | PerObjectData.LightData | PerObjectData.OcclusionProbe | PerObjectData.ShadowMask;

			if (additionalLightsCount > 0)
			{
				configuration |= PerObjectData.LightData;

				if (!RenderingUtils.useStructuredBuffer)
					configuration |= PerObjectData.LightIndices;
			}

			return configuration;
		}

		private static int GetMainLightIndex(UniversalRenderPipelineAsset settings, NativeArray<VisibleLight> visibleLights)
		{
			using var profScope = new ProfilingScope(null, Profiling.Pipeline.getMainLightIndex);

			int totalVisibleLights = visibleLights.Length;

			if (totalVisibleLights == 0 || settings.mainLightRenderingMode != LightRenderingMode.PerPixel)
				return -1;

			Light sunLight = RenderSettings.sun;
			int brightestDirectionalLightIndex = -1;
			float brightestLightIntensity = 0.0f;
			for (int i = 0; i < totalVisibleLights; ++i)
			{
				VisibleLight currVisibleLight = visibleLights[i];
				Light currLight = currVisibleLight.light;

				if (currLight == null)
					break;

				if (currVisibleLight.lightType == LightType.Directional)
				{
					if (currLight == sunLight)
						return i;

					if (currLight.intensity > brightestLightIntensity)
					{
						brightestLightIntensity = currLight.intensity;
						brightestDirectionalLightIndex = i;
					}
				}
			}

			return brightestDirectionalLightIndex;
		}

		private static void SetupPerFrameShaderConstants()
		{
			using var profScope = new ProfilingScope(null, Profiling.Pipeline.setupPerFrameShaderConstants);

			SphericalHarmonicsL2 ambientSH = RenderSettings.ambientProbe;
			Color linearGlossyEnvColor = new Color(ambientSH[0, 0], ambientSH[1, 0], ambientSH[2, 0]) * RenderSettings.reflectionIntensity;
			Color glossyEnvColor = CoreUtils.ConvertLinearToActiveColorSpace(linearGlossyEnvColor);
			Shader.SetGlobalVector(ShaderPropertyId.glossyEnvironmentColor, glossyEnvColor);

			Shader.SetGlobalVector(ShaderPropertyId.ambientSkyColor, CoreUtils.ConvertSRGBToActiveColorSpace(RenderSettings.ambientSkyColor));
			Shader.SetGlobalVector(ShaderPropertyId.ambientEquatorColor, CoreUtils.ConvertSRGBToActiveColorSpace(RenderSettings.ambientEquatorColor));
			Shader.SetGlobalVector(ShaderPropertyId.ambientGroundColor, CoreUtils.ConvertSRGBToActiveColorSpace(RenderSettings.ambientGroundColor));

			Shader.SetGlobalVector(ShaderPropertyId.subtractiveShadowColor, CoreUtils.ConvertSRGBToActiveColorSpace(RenderSettings.subtractiveShadowColor));
			Shader.SetGlobalVector(ShaderPropertyId.customAlpha, new Vector4(asset.customAlphaMapUI, 1f, 1f, 1f));
		}

		private static int GetCustomMainLightIndex(UniversalRenderPipelineAsset settings, NativeArray<VisibleLight> visibleLights, string subLightTag, int customShadowLightIndex)
		{
			int totalVisibleLights = visibleLights.Length;
			if (totalVisibleLights == 0 || settings.mainLightRenderingMode != LightRenderingMode.PerPixel)
				return -1;
			Light sunLight = RenderSettings.sun;
			int sunLightIndex = -1;
			int brightestDirectionalLightIndex = -1;
			float brightestLightIntensity = 0.0f;
			for (int i = 0; i < visibleLights.Length; ++i)
			{
				VisibleLight currVisibleLight = visibleLights[i];
				Light currLight = currVisibleLight.light;
				if (currLight == null)
					break;
				LightType lightType = currVisibleLight.lightType;
				if (customShadowLightIndex != i && lightType == LightType.Directional)
				{
					if (!currLight.gameObject.CompareTag(subLightTag))
					{
						if (currLight.gameObject.CompareTag("MainLight"))
							return i;
						if (currLight == sunLight)
							sunLightIndex = i;
						if (currVisibleLight.lightType == LightType.Directional && currLight.intensity > brightestLightIntensity)
						{
							brightestLightIntensity = currLight.intensity;
							brightestDirectionalLightIndex = i;
						}
					}
				}
			}

			if (sunLightIndex < 0)
				sunLightIndex = brightestDirectionalLightIndex;
			return sunLightIndex;
		}

		private static int GetCustomSubLightIndex(NativeArray<VisibleLight> visibleLights, string subLightTag)
		{
			if (subLightTag != null)
			{
				for (int i = 0; i < visibleLights.Length; ++i)
				{
					VisibleLight currVisibleLight = visibleLights[i];
					Light currLight = currVisibleLight.light;
					if (currLight == null)
						return -1;
					if (currVisibleLight.lightType == LightType.Directional)
					{
						if (currLight.gameObject.CompareTag(subLightTag))
							return i;
					}
				}
			}

			return -1;
		}

		private static int GetCustomShadowLightIndex(NativeArray<VisibleLight> visibleLights)
		{
			for (int i = 0; i < visibleLights.Length; ++i)
			{
				VisibleLight currVisibleLight = visibleLights[i];
				Light currLight = currVisibleLight.light;
				if (currLight == null)
					return -1;
				if (currVisibleLight.lightType == LightType.Directional)
				{
					if (currLight.gameObject.CompareTag("CustomShadowLight"))
						return i;
				}
			}

			return -1;
		}

		public static bool IsGameCamera(Camera camera)
		{
			if (camera == null)
				throw new ArgumentNullException("camera");
			return camera.cameraType == CameraType.Game || camera.cameraType == CameraType.VR;
		}

		public static bool IsStereoEnabled(Camera camera)
		{
			if (camera == null)
				throw new ArgumentNullException("camera");
			return IsGameCamera(camera) && (camera.stereoTargetEye == StereoTargetEyeMask.Both);
		}

		private static bool IsMultiPassStereoEnabled(Camera camera)
		{
			if (camera == null)
				throw new ArgumentNullException("camera");
			return false;
		}

		private void SortCameras(Camera[] cameras)
		{
			if (cameras.Length > 1)
				Array.Sort(cameras, cameraComparison);
		}

		private static RenderTextureDescriptor CreateRenderTextureDescriptor(Camera camera, float renderScale, bool isHdrEnabled, int msaaSamples, bool needsAlpha)
		{
			RenderTextureDescriptor desc;
			GraphicsFormat renderTextureFormatDefault = SystemInfo.GetGraphicsFormat(DefaultFormat.LDR);
			if (camera.targetTexture == null)
			{
				desc = new RenderTextureDescriptor(camera.pixelWidth, camera.pixelHeight);
				desc.width = (int)((float)desc.width * renderScale);
				desc.height = (int)((float)desc.height * renderScale);
				GraphicsFormat hdrFormat;
				if (!needsAlpha && RenderingUtils.SupportsGraphicsFormat(GraphicsFormat.B10G11R11_UFloatPack32, FormatUsage.Linear | FormatUsage.Render))
					hdrFormat = GraphicsFormat.B10G11R11_UFloatPack32;
				else if (RenderingUtils.SupportsGraphicsFormat(GraphicsFormat.R16G16B16A16_SFloat, FormatUsage.Linear | FormatUsage.Render))
					hdrFormat = GraphicsFormat.R16G16B16A16_SFloat;
				else
					hdrFormat = SystemInfo.GetGraphicsFormat(DefaultFormat.HDR);
				desc.graphicsFormat = isHdrEnabled ? hdrFormat : renderTextureFormatDefault;
				desc.depthBufferBits = 32;
				desc.msaaSamples = msaaSamples;
				desc.sRGB = (QualitySettings.activeColorSpace == ColorSpace.Linear);
			}
			else
			{
				desc = camera.targetTexture.descriptor;
				desc.width = camera.pixelWidth;
				desc.height = camera.pixelHeight;
				desc.graphicsFormat = isHdrEnabled ? desc.graphicsFormat : renderTextureFormatDefault;
			}

			desc.enableRandomWrite = false;
			desc.bindMS = false;
			desc.useDynamicScale = camera.allowDynamicResolution;
			desc.msaaSamples = SystemInfo.GetRenderTextureSupportedMSAASampleCount(desc);
			return desc;
		}

		public static void GetLightAttenuationAndSpotDirection(LightType lightType, float lightRange, Matrix4x4 lightLocalToWorldMatrix, float spotAngle, float? innerSpotAngle, out Vector4 lightAttenuation, out Vector4 lightSpotDir)
		{
			lightAttenuation = k_DefaultLightAttenuation;
			lightSpotDir = k_DefaultLightSpotDirection;
			if (lightType != LightType.Directional)
			{
				float lightRangeSqr = lightRange * lightRange;
				float fadeStartDistanceSqr = 0.8f * 0.8f * lightRangeSqr;
				float fadeRangeSqr = (fadeStartDistanceSqr - lightRangeSqr);
				float oneOverFadeRangeSqr = 1.0f / fadeRangeSqr;
				float lightRangeSqrOverFadeRangeSqr = -lightRangeSqr / fadeRangeSqr;
				float oneOverLightRangeSqr = 1.0f / Mathf.Max(0.0001f, lightRange * lightRange);
				lightAttenuation.x = Application.isMobilePlatform || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Switch ? oneOverLightRangeSqr : oneOverLightRangeSqr;
				lightAttenuation.y = lightRangeSqrOverFadeRangeSqr;
			}

			if (lightType == LightType.Spot)
			{
				Vector4 dir = lightLocalToWorldMatrix.GetColumn(2);
				lightSpotDir = new Vector4(-dir.x, -dir.y, -dir.z, 0.0f);
				float cosOuterAngle = Mathf.Cos(0.017453292f * spotAngle * 0.5f);
				float cosInnerAngle;
				if (innerSpotAngle.HasValue)
					cosInnerAngle = Mathf.Cos(innerSpotAngle.Value * 0.017453292f * 0.5f);
				else
					cosInnerAngle = Mathf.Cos((2.0f * Mathf.Atan(Mathf.Tan(spotAngle * 0.5f * 0.017453292f) * (64.0f - 18.0f) / 64.0f)) * 0.5f);
				float smoothAngleRange = Mathf.Max(0.001f, cosInnerAngle - cosOuterAngle);
				float invAngleRange = 1.0f / smoothAngleRange;
				float add = -cosOuterAngle * invAngleRange;
				lightAttenuation.z = invAngleRange;
				lightAttenuation.w = add;
			}
		}

		public static void InitializeLightConstants_Common(NativeArray<VisibleLight> lights, int lightIndex, out Vector4 lightPos, out Vector4 lightColor, out Vector4 lightAttenuation, out Vector4 lightSpotDir, out Vector4 lightOcclusionProbeChannel)
		{
			lightPos = k_DefaultLightPosition;
			lightColor = k_DefaultLightColor;
			lightOcclusionProbeChannel = k_DefaultLightsProbeChannel;
			lightAttenuation = k_DefaultLightAttenuation;
			lightSpotDir = k_DefaultLightSpotDirection;
			if (lightIndex < 0)
				return;
			VisibleLight lightData = lights[lightIndex];
			if (lightData.lightType == LightType.Directional)
			{
				Vector4 dir = -lightData.localToWorldMatrix.GetColumn(2);
				lightPos = new Vector4(dir.x, dir.y, dir.z, 0.0f);
			}
			else
			{
				Vector4 pos = lightData.localToWorldMatrix.GetColumn(3);
				lightPos = new Vector4(pos.x, pos.y, pos.z, 1.0f);
			}

			lightColor = lightData.finalColor;
			GetLightAttenuationAndSpotDirection(lightData.lightType, lightData.range, lightData.localToWorldMatrix, lightData.spotAngle, lightData.light?.innerSpotAngle, out lightAttenuation, out lightSpotDir);
			Light light = lightData.light;
			if (light != null && light.bakingOutput.lightmapBakeType == LightmapBakeType.Mixed && 0 <= light.bakingOutput.occlusionMaskChannel && light.bakingOutput.occlusionMaskChannel < 4)
			{
				lightOcclusionProbeChannel[light.bakingOutput.occlusionMaskChannel] = 1.0f;
			}
		}

		private static int CalcResolutionOnGpuSaveMode(int resolution)
		{
			return (resolution / 3) * 2;
		}

		private static int CalcMainLightShadowmapResolution(UniversalRenderPipelineAsset settings)
		{
			int shift = gpuIsSaveMode ? 1 : 0;
			return settings.mainLightShadowmapResolution >> shift;
		}
	}
}
