using System.Collections.Generic;
using UnityEngine.XR;

namespace UnityEngine.Rendering.Universal
{
	internal class XRPass
	{
		internal delegate void CustomMirrorView(XRPass pass, CommandBuffer cmd, RenderTexture rt, Rect viewport);
		internal List<XRView> views = new List<XRView>(2);
		internal bool xrSdkEnabled { get; private set; }
		internal bool copyDepth { get; private set; }
		internal int multipassId { get; private set; }
		internal int cullingPassId { get; private set; }
		internal RenderTargetIdentifier renderTarget { get; private set; }
		internal RenderTextureDescriptor renderTargetDesc { get; private set; }

		private static RenderTargetIdentifier invalidRT = -1;
		internal bool renderTargetIsRenderTexture { get; private set; }
		internal ScriptableCullingParameters cullingParams { get; private set; }

		private Material occlusionMeshMaterial;
		private Mesh occlusionMeshCombined;
		private int occlusionMeshCombinedHashCode;
		private CustomMirrorView customMirrorView;
		private const string k_XRCustomMirrorTag = "XR Custom Mirror View";
		private static ProfilingSampler _XRCustomMirrorProfilingSampler = new ProfilingSampler(k_XRCustomMirrorTag);
		private const string k_XROcclusionTag = "XR Occlusion Mesh";
		private static ProfilingSampler _XROcclusionProfilingSampler = new ProfilingSampler(k_XROcclusionTag);
		private Vector4[] stereoEyeIndices = new Vector4[2] { Vector4.zero, Vector4.one };
		private Matrix4x4[] stereoProjectionMatrix = new Matrix4x4[2];
		private Matrix4x4[] stereoViewMatrix = new Matrix4x4[2];
		private Matrix4x4[] stereoCameraProjectionMatrix = new Matrix4x4[2];
		internal bool enabled
		{
			get
			{
				return views.Count > 0;
			}
		}

		internal bool renderTargetValid
		{
			get
			{
				return renderTarget != invalidRT;
			}
		}

		internal int viewCount
		{
			get
			{
				return views.Count;
			}
		}

		internal bool singlePassEnabled
		{
			get
			{
				return viewCount > 1;
			}
		}

		internal bool isOcclusionMeshSupported
		{
			get
			{
				return enabled && xrSdkEnabled && occlusionMeshMaterial != null;
			}
		}

		internal bool hasValidOcclusionMesh
		{
			get
			{
				if (isOcclusionMeshSupported)
				{
					if (singlePassEnabled)
						return occlusionMeshCombined != null;
					else
						return views[0].occlusionMesh != null;
				}

				return false;
			}
		}

		internal Matrix4x4 GetProjMatrix(int viewIndex = 0)
		{
			return views[viewIndex].projMatrix;
		}

		internal Matrix4x4 GetViewMatrix(int viewIndex = 0)
		{
			return views[viewIndex].viewMatrix;
		}

		internal int GetTextureArraySlice(int viewIndex = 0)
		{
			return views[viewIndex].textureArraySlice;
		}

		internal Rect GetViewport(int viewIndex = 0)
		{
			return views[viewIndex].viewport;
		}

		internal void SetCustomMirrorView(CustomMirrorView callback)
		{
			customMirrorView = callback;
		}

		internal static XRPass Create(XRPassCreateInfo createInfo)
		{
			XRPass passInfo = GenericPool<XRPass>.Get();
			passInfo.multipassId = createInfo.multipassId;
			passInfo.cullingPassId = createInfo.cullingPassId;
			passInfo.cullingParams = createInfo.cullingParameters;
			passInfo.customMirrorView = createInfo.customMirrorView;
			passInfo.views.Clear();
			if (createInfo.renderTarget != null)
			{
				passInfo.renderTarget = new RenderTargetIdentifier(createInfo.renderTarget, 0, CubemapFace.Unknown, -1);
				passInfo.renderTargetDesc = createInfo.renderTarget.descriptor;
				passInfo.renderTargetIsRenderTexture = createInfo.renderTargetIsRenderTexture;
			}
			else
			{
				passInfo.renderTarget = invalidRT;
				passInfo.renderTargetDesc = createInfo.renderTargetDesc;
				passInfo.renderTargetIsRenderTexture = createInfo.renderTargetIsRenderTexture;
			}

			passInfo.occlusionMeshMaterial = null;
			passInfo.xrSdkEnabled = false;
			passInfo.copyDepth = false;
			return passInfo;
		}

		internal void UpdateView(int viewId, XRDisplaySubsystem.XRRenderPass xrSdkRenderPass, XRDisplaySubsystem.XRRenderParameter xrSdkRenderParameter)
		{
			if (viewId >= views.Count)
				throw new System.NotImplementedException($"Invalid XR setup to update, trying to update non-existing xr view.");
			views[viewId] = new XRView(xrSdkRenderPass, xrSdkRenderParameter);
		}

		internal void UpdateView(int viewId, Matrix4x4 proj, Matrix4x4 view, Rect vp, int textureArraySlice = -1)
		{
			if (viewId >= views.Count)
				throw new System.NotImplementedException($"Invalid XR setup to update, trying to update non-existing xr view.");
			views[viewId] = new XRView(proj, view, vp, textureArraySlice);
		}

		internal void UpdateCullingParams(int cullingPassId, ScriptableCullingParameters cullingParams)
		{
			this.cullingPassId = cullingPassId;
			this.cullingParams = cullingParams;
		}

		internal void AddView(Matrix4x4 proj, Matrix4x4 view, Rect vp, int textureArraySlice = -1)
		{
			AddViewInternal(new XRView(proj, view, vp, textureArraySlice));
		}

		internal static XRPass Create(XRDisplaySubsystem.XRRenderPass xrRenderPass, int multipassId, ScriptableCullingParameters cullingParameters, Material occlusionMeshMaterial)
		{
			XRPass passInfo = GenericPool<XRPass>.Get();
			passInfo.multipassId = multipassId;
			passInfo.cullingPassId = xrRenderPass.cullingPassIndex;
			passInfo.cullingParams = cullingParameters;
			passInfo.views.Clear();
			passInfo.renderTarget = new RenderTargetIdentifier(xrRenderPass.renderTarget, 0, CubemapFace.Unknown, -1);
			RenderTextureDescriptor xrDesc = xrRenderPass.renderTargetDesc;
			RenderTextureDescriptor rtDesc = new RenderTextureDescriptor(xrDesc.width, xrDesc.height, xrDesc.colorFormat, xrDesc.depthBufferBits, xrDesc.mipCount);
			rtDesc.dimension = xrRenderPass.renderTargetDesc.dimension;
			rtDesc.volumeDepth = xrRenderPass.renderTargetDesc.volumeDepth;
			rtDesc.vrUsage = xrRenderPass.renderTargetDesc.vrUsage;
			rtDesc.sRGB = xrRenderPass.renderTargetDesc.sRGB;
			passInfo.renderTargetDesc = rtDesc;
			passInfo.renderTargetIsRenderTexture = false;
			passInfo.occlusionMeshMaterial = occlusionMeshMaterial;
			passInfo.xrSdkEnabled = true;
			passInfo.copyDepth = xrRenderPass.shouldFillOutDepth;
			passInfo.customMirrorView = null;
			return passInfo;
		}

		internal void AddView(XRDisplaySubsystem.XRRenderPass xrSdkRenderPass, XRDisplaySubsystem.XRRenderParameter xrSdkRenderParameter)
		{
			AddViewInternal(new XRView(xrSdkRenderPass, xrSdkRenderParameter));
		}

		internal static void Release(XRPass xrPass)
		{
			GenericPool<XRPass>.Release(xrPass);
		}

		internal void AddViewInternal(XRView xrView)
		{
			int maxSupportedViews = System.Math.Min(TextureXR.slices, 2);
			if (views.Count < maxSupportedViews)
			{
				views.Add(xrView);
			}
			else
			{
				throw new System.NotImplementedException($"Invalid XR setup for single-pass, trying to add too many views! Max supported: {maxSupportedViews}");
			}
		}

		internal void UpdateOcclusionMesh()
		{
			if (isOcclusionMeshSupported && TryGetOcclusionMeshCombinedHashCode(out var hashCode))
			{
				if (occlusionMeshCombined == null || hashCode != occlusionMeshCombinedHashCode)
				{
					CreateOcclusionMeshCombined();
					occlusionMeshCombinedHashCode = hashCode;
				}
			}
			else
			{
				occlusionMeshCombined = null;
				occlusionMeshCombinedHashCode = 0;
			}
		}

		private bool TryGetOcclusionMeshCombinedHashCode(out int hashCode)
		{
			hashCode = 17;
			for (int viewId = 0; viewId < viewCount; ++viewId)
			{
				if (views[viewId].occlusionMesh != null)
				{
					hashCode = hashCode * 23 + views[viewId].occlusionMesh.GetHashCode();
				}
				else
				{
					hashCode = 0;
					return false;
				}
			}

			return true;
		}

		private void CreateOcclusionMeshCombined()
		{
			occlusionMeshCombined = new Mesh();
			occlusionMeshCombined.indexFormat = IndexFormat.UInt16;
			int combinedVertexCount = 0;
			uint combinedIndexCount = 0;
			for (int viewId = 0; viewId < viewCount; ++viewId)
			{
				Mesh mesh = views[viewId].occlusionMesh;
				combinedVertexCount += mesh.vertexCount;
				combinedIndexCount += mesh.GetIndexCount(0);
			}

			Vector3[] vertices = new Vector3[combinedVertexCount];
			ushort[] indices = new ushort[combinedIndexCount];
			int vertexStart = 0;
			int indexStart = 0;
			for (int viewId = 0; viewId < viewCount; ++viewId)
			{
				Mesh mesh = views[viewId].occlusionMesh;
				var meshIndices = mesh.GetIndices(0);
				{
					mesh.vertices.CopyTo(vertices, vertexStart);
					for (int i = 0; i < mesh.vertices.Length; i++)
						vertices[vertexStart + i].z = viewId;
				}

				for (int i = 0; i < meshIndices.Length; i++)
				{
					int newIndex = vertexStart + meshIndices[i];
					indices[indexStart + i] = (ushort)newIndex;
				}

				vertexStart += mesh.vertexCount;
				indexStart += meshIndices.Length;
			}

			occlusionMeshCombined.vertices = vertices;
			occlusionMeshCombined.SetIndices(indices, MeshTopology.Triangles, 0);
		}

		internal void StartSinglePass(CommandBuffer cmd)
		{
			if (enabled)
			{
				if (singlePassEnabled)
				{
					if (viewCount <= TextureXR.slices)
					{
						if (SystemInfo.supportsMultiview)
						{
							cmd.EnableShaderKeyword("STEREO_MULTIVIEW_ON");
							cmd.SetGlobalVectorArray("unity_StereoEyeIndices", stereoEyeIndices);
						}
						else
						{
							cmd.EnableShaderKeyword("STEREO_INSTANCING_ON");
							cmd.SetInstanceMultiplier((uint)viewCount);
						}
					}
					else
					{
						throw new System.NotImplementedException($"Invalid XR setup for single-pass, trying to render too many views! Max supported: {TextureXR.slices}");
					}
				}
			}
		}

		internal void StopSinglePass(CommandBuffer cmd)
		{
			if (enabled)
			{
				if (singlePassEnabled)
				{
					if (SystemInfo.supportsMultiview)
					{
						cmd.DisableShaderKeyword("STEREO_MULTIVIEW_ON");
					}
					else
					{
						cmd.DisableShaderKeyword("STEREO_INSTANCING_ON");
						cmd.SetInstanceMultiplier(1);
					}
				}
			}
		}

		internal void EndCamera(CommandBuffer cmd, CameraData cameraData)
		{
			if (!enabled)
				return;
			StopSinglePass(cmd);
			if (customMirrorView != null)
			{
				ProfilingScope scope = new ProfilingScope(cmd, _XRCustomMirrorProfilingSampler);
				customMirrorView(this, cmd, cameraData.targetTexture, cameraData.pixelRect);
				scope.Dispose();
			}
		}

		internal void RenderOcclusionMesh(CommandBuffer cmd)
		{
			if (isOcclusionMeshSupported)
			{
				using (new ProfilingScope(cmd, _XROcclusionProfilingSampler))
				{
					if (singlePassEnabled)
					{
						if (occlusionMeshCombined != null && SystemInfo.supportsRenderTargetArrayIndexFromVertexShader)
						{
							StopSinglePass(cmd);
							cmd.EnableShaderKeyword("XR_OCCLUSION_MESH_COMBINED");
							cmd.DrawMesh(occlusionMeshCombined, Matrix4x4.identity, occlusionMeshMaterial);
							cmd.DisableShaderKeyword("XR_OCCLUSION_MESH_COMBINED");
							StartSinglePass(cmd);
						}
					}
					else if (views[0].occlusionMesh != null)
					{
						cmd.DrawMesh(views[0].occlusionMesh, Matrix4x4.identity, occlusionMeshMaterial);
					}
				}
			}
		}

		internal void UpdateGPUViewAndProjectionMatrices(CommandBuffer cmd, ref CameraData cameraData, bool isRenderToTexture)
		{
			Matrix4x4 projectionMatrix = GL.GetGPUProjectionMatrix(cameraData.xr.GetProjMatrix(0), isRenderToTexture);
			RenderingUtils.SetViewAndProjectionMatrices(cmd, cameraData.xr.GetViewMatrix(0), projectionMatrix, true);
			if (cameraData.xr.singlePassEnabled)
			{
				for (int i = 0; i < 2; i++)
				{
					stereoCameraProjectionMatrix[i] = cameraData.xr.GetProjMatrix(i);
					stereoViewMatrix[i] = cameraData.xr.GetViewMatrix(i);
					stereoProjectionMatrix[i] = GL.GetGPUProjectionMatrix(stereoCameraProjectionMatrix[i], isRenderToTexture);
				}

				RenderingUtils.SetStereoViewAndProjectionMatrices(cmd, stereoViewMatrix, stereoProjectionMatrix, stereoCameraProjectionMatrix, true);
			}
		}

		public XRPass()
		{
		}
	}
}
