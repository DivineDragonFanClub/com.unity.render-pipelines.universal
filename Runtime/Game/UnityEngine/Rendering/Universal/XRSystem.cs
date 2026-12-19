using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine.XR;

namespace UnityEngine.Rendering.Universal
{
	internal class XRSystem
	{
		internal static class XRShaderIDs
		{
			public static readonly int _SourceTexArraySlice = Shader.PropertyToID("_SourceTexArraySlice");
			public static readonly int _SRGBRead = Shader.PropertyToID("_SRGBRead");
			public static readonly int _SRGBWrite = Shader.PropertyToID("_SRGBWrite");
		}

		internal readonly XRPass emptyPass = new XRPass();
		private List<XRPass> framePasses = new List<XRPass>();
		private static List<XRDisplaySubsystem> displayList = new List<XRDisplaySubsystem>();
		private XRDisplaySubsystem display;
		private static int msaaLevel = 1;
		private Material occlusionMeshMaterial;
		private Material mirrorViewMaterial;
		private MaterialPropertyBlock mirrorViewMaterialProperty = new MaterialPropertyBlock();
		private RenderTexture testRenderTexture;
		private const string k_XRMirrorTag = "XR Mirror View";
		private static ProfilingSampler _XRMirrorProfilingSampler = new ProfilingSampler(k_XRMirrorTag);
		internal XRSystem()
		{
			RefreshXrSdk();
			TextureXR.maxViews = System.Math.Max(TextureXR.slices, GetMaxViews());
		}

		internal void InitializeXRSystemData(XRSystemData data)
		{
			if (data)
			{
				if (occlusionMeshMaterial != null)
					CoreUtils.Destroy(occlusionMeshMaterial);
				if (mirrorViewMaterial != null)
					CoreUtils.Destroy(mirrorViewMaterial);
				occlusionMeshMaterial = CoreUtils.CreateEngineMaterial(data.shaders.xrOcclusionMeshPS);
				mirrorViewMaterial = CoreUtils.CreateEngineMaterial(data.shaders.xrMirrorViewPS);
			}
		}

		private static void GetDisplaySubsystem()
		{
			SubsystemManager.GetInstances(displayList);
		}

		internal static void XRSystemInit()
		{
			if (GraphicsSettings.currentRenderPipeline == null)
			{
				return;
			}

			GetDisplaySubsystem();
			for (int i = 0; i < displayList.Count; i++)
			{
				displayList[i].disableLegacyRenderer = true;
				displayList[i].textureLayout = XRDisplaySubsystem.TextureLayout.Texture2DArray;
				displayList[i].sRGB = QualitySettings.activeColorSpace == ColorSpace.Linear;
			}
		}

		internal static void UpdateMSAALevel(int level)
		{
			if (msaaLevel == level)
			{
				return;
			}

			level = Mathf.NextPowerOfTwo(level);
			level = Mathf.Clamp(level, (int)MsaaQuality.Disabled, (int)MsaaQuality._8x);
			GetDisplaySubsystem();
			for (int i = 0; i < displayList.Count; i++)
			{
				displayList[i].SetMSAALevel(level);
			}

			msaaLevel = level;
		}

		internal static int GetMSAALevel()
		{
			return msaaLevel;
		}

		internal static void UpdateRenderScale(float renderScale)
		{
			GetDisplaySubsystem();
			for (int i = 0; i < displayList.Count; i++)
				displayList[i].scaleOfAllRenderTargets = renderScale;
		}

		internal int GetMaxViews()
		{
			int maxViews = 1;
			if (display != null)
			{
				maxViews = 2;
			}

			return maxViews;
		}

		internal List<XRPass> SetupFrame(CameraData cameraData)
		{
			Camera camera = cameraData.camera;
			bool xrEnabled = RefreshXrSdk();
			if (display != null)
			{
				display.textureLayout = XRDisplaySubsystem.TextureLayout.Texture2DArray;
				display.zNear = camera.nearClipPlane;
				display.zFar = camera.farClipPlane;
				display.sRGB = QualitySettings.activeColorSpace == ColorSpace.Linear;
			}

			if (framePasses.Count > 0)
			{
				Debug.LogWarning("XRSystem.ReleaseFrame() was not called!");
				ReleaseFrame();
			}

			if (camera == null)
				return framePasses;
			bool isGameCamera = (camera.cameraType == CameraType.Game || camera.cameraType == CameraType.VR);
			bool xrSupported = isGameCamera && camera.targetTexture == null && cameraData.xrRendering;
			if (xrEnabled && xrSupported)
			{
				if (Application.platform == RuntimePlatform.Android)
					QualitySettings.vSyncCount = 1;
				else
					QualitySettings.vSyncCount = 0;
				CreateLayoutFromXrSdk(camera, singlePassAllowed: true);
			}
			else
			{
				AddPassToFrame(emptyPass);
			}

			return framePasses;
		}

		internal void ReleaseFrame()
		{
			foreach (XRPass xrPass in framePasses)
			{
				if (xrPass != emptyPass)
				{
					XRPass.Release(xrPass);
				}
			}

			framePasses.Clear();
			if (testRenderTexture)
			{
				RenderTexture.ReleaseTemporary(testRenderTexture);
			}
		}

		internal bool RefreshXrSdk()
		{
			GetDisplaySubsystem();
			if (displayList.Count > 0)
			{
				if (displayList.Count > 1)
				{
					throw new NotImplementedException("Only 1 XR display is supported.");
				}

				display = displayList[0];
				display.disableLegacyRenderer = true;
				TextureXR.maxViews = Math.Max(TextureXR.slices, GetMaxViews());
				return display.running;
			}
			else
			{
				display = null;
			}

			return false;
		}

		internal void UpdateCameraData(ref CameraData baseCameraData, in XRPass xr)
		{
			Rect cameraRect = baseCameraData.camera.rect;
			Rect xrViewport = xr.GetViewport();
			baseCameraData.pixelRect = new Rect(cameraRect.x * xrViewport.width + xrViewport.x, cameraRect.y * xrViewport.height + xrViewport.y, cameraRect.width * xrViewport.width, cameraRect.height * xrViewport.height);
			Rect camPixelRect = baseCameraData.pixelRect;
			baseCameraData.pixelWidth = (int)System.Math.Round(camPixelRect.width + camPixelRect.x) - (int)System.Math.Round(camPixelRect.x);
			baseCameraData.pixelHeight = (int)System.Math.Round(camPixelRect.height + camPixelRect.y) - (int)System.Math.Round(camPixelRect.y);
			baseCameraData.aspectRatio = (float)baseCameraData.pixelWidth / (float)baseCameraData.pixelHeight;
			bool isDefaultXRViewport = (!(Math.Abs(xrViewport.x) > 0.0f || Math.Abs(xrViewport.y) > 0.0f || Math.Abs(xrViewport.width) < xr.renderTargetDesc.width || Math.Abs(xrViewport.height) < xr.renderTargetDesc.height));
			baseCameraData.isDefaultViewport = baseCameraData.isDefaultViewport && isDefaultXRViewport;
			var originalTargetDesc = baseCameraData.cameraTargetDescriptor;
			baseCameraData.cameraTargetDescriptor = xr.renderTargetDesc;
			if (baseCameraData.isHdrEnabled)
			{
				baseCameraData.cameraTargetDescriptor.graphicsFormat = originalTargetDesc.graphicsFormat;
			}

			baseCameraData.cameraTargetDescriptor.msaaSamples = originalTargetDesc.msaaSamples;
			baseCameraData.cameraTargetDescriptor.width = baseCameraData.pixelWidth;
			baseCameraData.cameraTargetDescriptor.height = baseCameraData.pixelHeight;
		}

		internal void UpdateFromCamera(ref XRPass xrPass, CameraData cameraData)
		{
			bool isGameCamera = (cameraData.camera.cameraType == CameraType.Game || cameraData.camera.cameraType == CameraType.VR);
			if (XRGraphicsAutomatedTests.enabled && XRGraphicsAutomatedTests.running && isGameCamera)
			{
				Matrix4x4 projMatrix = cameraData.camera.projectionMatrix;
				Matrix4x4 viewMatrix = cameraData.camera.worldToCameraMatrix;
				Rect viewport = new Rect(0, 0, testRenderTexture.width, testRenderTexture.height);
				int textureArraySlice = -1;
				xrPass.UpdateView(1, projMatrix, viewMatrix, viewport, textureArraySlice);
				cameraData.camera.TryGetCullingParameters(false, out var cullingParams);
				cullingParams.stereoProjectionMatrix = cameraData.camera.projectionMatrix;
				cullingParams.stereoViewMatrix = cameraData.camera.worldToCameraMatrix;
				cullingParams.cullingOptions &= ~CullingOptions.Stereo;
				xrPass.UpdateCullingParams(0, cullingParams);
			}
			else if (xrPass.enabled && display != null)
			{
				display.GetRenderPass(xrPass.multipassId, out var renderPass);
				display.GetCullingParameters(cameraData.camera, renderPass.cullingPassIndex, out var cullingParams);
				cullingParams.cullingOptions &= ~CullingOptions.Stereo;
				xrPass.UpdateCullingParams(cullingPassId: renderPass.cullingPassIndex, cullingParams);
				if (xrPass.singlePassEnabled)
				{
					for (int renderParamIndex = 0; renderParamIndex < renderPass.GetRenderParameterCount(); ++renderParamIndex)
					{
						renderPass.GetRenderParameter(cameraData.camera, renderParamIndex, out var renderParam);
						xrPass.UpdateView(renderParamIndex, renderPass, renderParam);
					}
				}
				else
				{
					renderPass.GetRenderParameter(cameraData.camera, 0, out var renderParam);
					xrPass.UpdateView(0, renderPass, renderParam);
				}
			}
		}

		private void CreateLayoutFromXrSdk(Camera camera, bool singlePassAllowed)
		{
			bool CanUseSinglePass(XRDisplaySubsystem.XRRenderPass renderPass)
			{
				if (renderPass.renderTargetDesc.dimension != TextureDimension.Tex2DArray)
				{
					return false;
				}

				if (renderPass.GetRenderParameterCount() != 2 || renderPass.renderTargetDesc.volumeDepth != 2)
				{
					return false;
				}

				renderPass.GetRenderParameter(camera, 0, out var renderParam0);
				renderPass.GetRenderParameter(camera, 1, out var renderParam1);
				if (renderParam0.textureArraySlice != 0 || renderParam1.textureArraySlice != 1)
				{
					return false;
				}

				if (renderParam0.viewport != renderParam1.viewport)
				{
					return false;
				}

				return true;
			}

			for (int renderPassIndex = 0; renderPassIndex < display.GetRenderPassCount(); ++renderPassIndex)
			{
				display.GetRenderPass(renderPassIndex, out var renderPass);
				display.GetCullingParameters(camera, renderPass.cullingPassIndex, out var cullingParams);
				cullingParams.cullingOptions &= ~CullingOptions.Stereo;
				if (singlePassAllowed && CanUseSinglePass(renderPass))
				{
					var xrPass = XRPass.Create(renderPass, multipassId: framePasses.Count, cullingParams, occlusionMeshMaterial);
					for (int renderParamIndex = 0; renderParamIndex < renderPass.GetRenderParameterCount(); ++renderParamIndex)
					{
						renderPass.GetRenderParameter(camera, renderParamIndex, out var renderParam);
						xrPass.AddView(renderPass, renderParam);
					}

					AddPassToFrame(xrPass);
				}
				else
				{
					for (int renderParamIndex = 0; renderParamIndex < renderPass.GetRenderParameterCount(); ++renderParamIndex)
					{
						renderPass.GetRenderParameter(camera, renderParamIndex, out var renderParam);
						var xrPass = XRPass.Create(renderPass, multipassId: framePasses.Count, cullingParams, occlusionMeshMaterial);
						xrPass.AddView(renderPass, renderParam);
						AddPassToFrame(xrPass);
					}
				}
			}
		}

		internal void Dispose()
		{
			CoreUtils.Destroy(occlusionMeshMaterial);
			CoreUtils.Destroy(mirrorViewMaterial);
		}

		internal void AddPassToFrame(XRPass xrPass)
		{
			xrPass.UpdateOcclusionMesh();
			framePasses.Add(xrPass);
		}

		internal void RenderMirrorView(CommandBuffer cmd, Camera camera)
		{
			if (Application.platform == RuntimePlatform.Android)
			{
				return;
			}

			if (display == null || !display.running || !mirrorViewMaterial)
			{
				return;
			}

			using (new ProfilingScope(cmd, _XRMirrorProfilingSampler))
			{
				cmd.SetRenderTarget(camera.targetTexture != null ? camera.targetTexture : new RenderTargetIdentifier(BuiltinRenderTextureType.CameraTarget));
				bool yflip = camera.targetTexture != null || camera.cameraType == CameraType.SceneView || camera.cameraType == CameraType.Preview;
				int mirrorBlitMode = display.GetPreferredMirrorBlitMode();
				if (display.GetMirrorViewBlitDesc(null, out var blitDesc, mirrorBlitMode))
				{
					if (blitDesc.nativeBlitAvailable)
					{
						display.AddGraphicsThreadMirrorViewBlit(cmd, blitDesc.nativeBlitInvalidStates, mirrorBlitMode);
					}
					else
					{
						for (int i = 0; i < blitDesc.blitParamsCount; ++i)
						{
							blitDesc.GetBlitParameter(i, out var blitParam);
							Vector4 scaleBias = yflip ? new Vector4(blitParam.srcRect.width, -blitParam.srcRect.height, blitParam.srcRect.x, blitParam.srcRect.height + blitParam.srcRect.y) : new Vector4(blitParam.srcRect.width, blitParam.srcRect.height, blitParam.srcRect.x, blitParam.srcRect.y);
							Vector4 scaleBiasRt = new Vector4(blitParam.destRect.width, blitParam.destRect.height, blitParam.destRect.x, blitParam.destRect.y);
							mirrorViewMaterialProperty.SetInt(XRShaderIDs._SRGBRead, (blitParam.srcTex.sRGB) ? 0 : 1);
							mirrorViewMaterialProperty.SetInt(XRShaderIDs._SRGBWrite, (QualitySettings.activeColorSpace == ColorSpace.Linear) ? 0 : 1);
							mirrorViewMaterialProperty.SetTexture(ShaderPropertyId.sourceTex, blitParam.srcTex);
							mirrorViewMaterialProperty.SetVector(ShaderPropertyId.scaleBias, scaleBias);
							mirrorViewMaterialProperty.SetVector(ShaderPropertyId.scaleBiasRt, scaleBiasRt);
							mirrorViewMaterialProperty.SetInt(XRShaderIDs._SourceTexArraySlice, blitParam.srcTexArraySlice);
							int shaderPass = (blitParam.srcTex.dimension == TextureDimension.Tex2DArray) ? 1 : 0;
							cmd.DrawProcedural(Matrix4x4.identity, mirrorViewMaterial, shaderPass, MeshTopology.Quads, 4, 1, mirrorViewMaterialProperty);
						}
					}
				}
				else
				{
					cmd.ClearRenderTarget(true, true, Color.black);
				}
			}
		}
	}
}
