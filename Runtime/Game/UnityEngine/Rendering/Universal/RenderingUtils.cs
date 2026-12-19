using UnityEngine.Scripting.APIUpdating;
using System.Collections.Generic;
using UnityEngine.Experimental.Rendering;

namespace UnityEngine.Rendering.Universal
{
	[MovedFrom("UnityEngine.Rendering.LWRP")]
	public static class RenderingUtils
	{
		internal class StereoConstants
		{
			public Matrix4x4[] viewProjMatrix = new Matrix4x4[2];
			public Matrix4x4[] invViewMatrix = new Matrix4x4[2];
			public Matrix4x4[] invProjMatrix = new Matrix4x4[2];
			public Matrix4x4[] invViewProjMatrix = new Matrix4x4[2];
			public Matrix4x4[] invCameraProjMatrix = new Matrix4x4[2];
			public Vector4[] worldSpaceCameraPos = new Vector4[2];
			public StereoConstants()
			{
			}
		}

		private static List<ShaderTagId> m_LegacyShaderPassNames = new List<ShaderTagId>()
		{
			new ShaderTagId("Always"),
			new ShaderTagId("ForwardBase"),
			new ShaderTagId("PrepassBase"),
			new ShaderTagId("Vertex"),
			new ShaderTagId("VertexLMRGBM"),
			new ShaderTagId("VertexLM"),
		};
		private static Mesh s_FullscreenMesh = null;
		private static Material s_ErrorMaterial;
		internal static readonly int UNITY_STEREO_MATRIX_V = Shader.PropertyToID("unity_StereoMatrixV");
		internal static readonly int UNITY_STEREO_MATRIX_IV = Shader.PropertyToID("unity_StereoMatrixInvV");
		internal static readonly int UNITY_STEREO_MATRIX_P = Shader.PropertyToID("unity_StereoMatrixP");
		internal static readonly int UNITY_STEREO_MATRIX_IP = Shader.PropertyToID("unity_StereoMatrixInvP");
		internal static readonly int UNITY_STEREO_MATRIX_VP = Shader.PropertyToID("unity_StereoMatrixVP");
		internal static readonly int UNITY_STEREO_MATRIX_IVP = Shader.PropertyToID("unity_StereoMatrixInvVP");
		internal static readonly int UNITY_STEREO_CAMERA_PROJECTION = Shader.PropertyToID("unity_StereoCameraProjection");
		internal static readonly int UNITY_STEREO_CAMERA_INV_PROJECTION = Shader.PropertyToID("unity_StereoCameraInvProjection");
		internal static readonly int UNITY_STEREO_VECTOR_CAMPOS = Shader.PropertyToID("unity_StereoWorldSpaceCameraPos");
		private static readonly StereoConstants stereoConstants = new StereoConstants();
		private static Dictionary<RenderTextureFormat, bool> m_RenderTextureFormatSupport = new Dictionary<RenderTextureFormat, bool>();
		private static Dictionary<GraphicsFormat, Dictionary<FormatUsage, bool>> m_GraphicsFormatSupport = new Dictionary<GraphicsFormat, Dictionary<FormatUsage, bool>>();
		public static Mesh fullscreenMesh
		{
			get
			{
				if (s_FullscreenMesh != null)
					return s_FullscreenMesh;
				float topV = 1.0f;
				float bottomV = 0.0f;
				s_FullscreenMesh = new Mesh
				{
					name = "Fullscreen Quad"
				};
				s_FullscreenMesh.SetVertices(new List<Vector3> { new Vector3(-1.0f, -1.0f, 0.0f), new Vector3(-1.0f, 1.0f, 0.0f), new Vector3(1.0f, -1.0f, 0.0f), new Vector3(1.0f, 1.0f, 0.0f) });
				s_FullscreenMesh.SetUVs(0, new List<Vector2> { new Vector2(0.0f, bottomV), new Vector2(0.0f, topV), new Vector2(1.0f, bottomV), new Vector2(1.0f, topV) });
				s_FullscreenMesh.SetIndices(new[] { 0, 1, 2, 2, 1, 3 }, MeshTopology.Triangles, 0, false);
				s_FullscreenMesh.UploadMeshData(true);
				return s_FullscreenMesh;
			}
		}

		internal static bool useStructuredBuffer
		{
			get
			{
				return false;
			}
		}

		private static Material errorMaterial
		{
			get
			{
				if (s_ErrorMaterial == null)
				{
					s_ErrorMaterial = new Material(Shader.Find("Hidden/Universal Render Pipeline/FallbackError"));
				}

				return s_ErrorMaterial;
			}
		}

		public static void SetViewAndProjectionMatrices(CommandBuffer cmd, Matrix4x4 viewMatrix, Matrix4x4 projectionMatrix, bool setInverseMatrices)
		{
			Matrix4x4 viewAndProjectionMatrix = projectionMatrix * viewMatrix;
			cmd.SetGlobalMatrix(ShaderPropertyId.viewMatrix, viewMatrix);
			cmd.SetGlobalMatrix(ShaderPropertyId.projectionMatrix, projectionMatrix);
			cmd.SetGlobalMatrix(ShaderPropertyId.viewAndProjectionMatrix, viewAndProjectionMatrix);
			if (setInverseMatrices)
			{
				Matrix4x4 inverseViewMatrix = Matrix4x4.Inverse(viewMatrix);
				Matrix4x4 inverseProjectionMatrix = Matrix4x4.Inverse(projectionMatrix);
				Matrix4x4 inverseViewProjection = inverseViewMatrix * inverseProjectionMatrix;
				cmd.SetGlobalMatrix(ShaderPropertyId.inverseViewMatrix, inverseViewMatrix);
				cmd.SetGlobalMatrix(ShaderPropertyId.inverseProjectionMatrix, inverseProjectionMatrix);
				cmd.SetGlobalMatrix(ShaderPropertyId.inverseViewAndProjectionMatrix, inverseViewProjection);
			}
		}

		internal static void SetStereoViewAndProjectionMatrices(CommandBuffer cmd, Matrix4x4[] viewMatrix, Matrix4x4[] projMatrix, Matrix4x4[] cameraProjMatrix, bool setInverseMatrices)
		{
			for (int i = 0; i < 2; i++)
			{
				stereoConstants.viewProjMatrix[i] = projMatrix[i] * viewMatrix[i];
				stereoConstants.invViewMatrix[i] = Matrix4x4.Inverse(viewMatrix[i]);
				stereoConstants.invProjMatrix[i] = Matrix4x4.Inverse(projMatrix[i]);
				stereoConstants.invViewProjMatrix[i] = Matrix4x4.Inverse(stereoConstants.viewProjMatrix[i]);
				stereoConstants.invCameraProjMatrix[i] = Matrix4x4.Inverse(cameraProjMatrix[i]);
				stereoConstants.worldSpaceCameraPos[i] = stereoConstants.invViewMatrix[i].GetColumn(3);
			}

			cmd.SetGlobalMatrixArray(UNITY_STEREO_MATRIX_V, viewMatrix);
			cmd.SetGlobalMatrixArray(UNITY_STEREO_MATRIX_P, projMatrix);
			cmd.SetGlobalMatrixArray(UNITY_STEREO_MATRIX_VP, stereoConstants.viewProjMatrix);
			cmd.SetGlobalMatrixArray(UNITY_STEREO_CAMERA_PROJECTION, cameraProjMatrix);
			if (setInverseMatrices)
			{
				cmd.SetGlobalMatrixArray(UNITY_STEREO_MATRIX_IV, stereoConstants.invViewMatrix);
				cmd.SetGlobalMatrixArray(UNITY_STEREO_MATRIX_IP, stereoConstants.invProjMatrix);
				cmd.SetGlobalMatrixArray(UNITY_STEREO_MATRIX_IVP, stereoConstants.invViewProjMatrix);
				cmd.SetGlobalMatrixArray(UNITY_STEREO_CAMERA_INV_PROJECTION, stereoConstants.invCameraProjMatrix);
			}

			cmd.SetGlobalVectorArray(UNITY_STEREO_VECTOR_CAMPOS, stereoConstants.worldSpaceCameraPos);
		}

		internal static void Blit(CommandBuffer cmd, RenderTargetIdentifier source, RenderTargetIdentifier destination, Material material, int passIndex = 0, bool useDrawProcedural = false, RenderBufferLoadAction colorLoadAction = RenderBufferLoadAction.Load, RenderBufferStoreAction colorStoreAction = RenderBufferStoreAction.Store, RenderBufferLoadAction depthLoadAction = RenderBufferLoadAction.Load, RenderBufferStoreAction depthStoreAction = RenderBufferStoreAction.Store)
		{
			cmd.SetGlobalTexture(ShaderPropertyId.sourceTex, source);
			if (useDrawProcedural)
			{
				Vector4 scaleBias = new Vector4(1, 1, 0, 0);
				Vector4 scaleBiasRt = new Vector4(1, 1, 0, 0);
				cmd.SetGlobalVector(ShaderPropertyId.scaleBias, scaleBias);
				cmd.SetGlobalVector(ShaderPropertyId.scaleBiasRt, scaleBiasRt);
				cmd.SetRenderTarget(new RenderTargetIdentifier(destination, 0, CubemapFace.Unknown, -1), colorLoadAction, colorStoreAction, depthLoadAction, depthStoreAction);
				cmd.DrawProcedural(Matrix4x4.identity, material, passIndex, MeshTopology.Quads, 4, 1, null);
			}
			else
			{
				cmd.SetRenderTarget(destination, colorLoadAction, colorStoreAction, depthLoadAction, depthStoreAction);
				cmd.Blit(source, BuiltinRenderTextureType.CurrentActive, material, passIndex);
			}
		}

		internal static void RenderObjectsWithError(ScriptableRenderContext context, ref CullingResults cullResults, Camera camera, FilteringSettings filterSettings, SortingCriteria sortFlags)
		{
			if (errorMaterial == null)
			{
				return;
			}

			SortingSettings sortingSettings = new SortingSettings(camera)
			{
				criteria = sortFlags
			};
			DrawingSettings errorSettings = new DrawingSettings(m_LegacyShaderPassNames[0], sortingSettings)
			{
				perObjectData = PerObjectData.None,
				overrideMaterial = errorMaterial,
				overrideMaterialPassIndex = 0
			};
			for (int i = 1; i < m_LegacyShaderPassNames.Count; ++i)
			{
				errorSettings.SetShaderPassName(i, m_LegacyShaderPassNames[i]);
			}

			context.DrawRenderers(cullResults, ref errorSettings, ref filterSettings);
		}

		internal static void ClearSystemInfoCache()
		{
			m_RenderTextureFormatSupport.Clear();
			m_GraphicsFormatSupport.Clear();
		}

		public static bool SupportsRenderTextureFormat(RenderTextureFormat format)
		{
			if (!m_RenderTextureFormatSupport.TryGetValue(format, out var support))
			{
				support = SystemInfo.SupportsRenderTextureFormat(format);
				m_RenderTextureFormatSupport.Add(format, support);
			}

			return support;
		}

		public static bool SupportsGraphicsFormat(GraphicsFormat format, FormatUsage usage)
		{
			bool support = false;
			if (!m_GraphicsFormatSupport.TryGetValue(format, out var uses))
			{
				uses = new Dictionary<FormatUsage, bool>();
				support = SystemInfo.IsFormatSupported(format, usage);
				uses.Add(usage, support);
				m_GraphicsFormatSupport.Add(format, uses);
			}
			else
			{
				if (!uses.TryGetValue(usage, out support))
				{
					support = SystemInfo.IsFormatSupported(format, usage);
					uses.Add(usage, support);
				}
			}

			return support;
		}

		internal static int GetLastValidColorBufferIndex(RenderTargetIdentifier[] colorBuffers)
		{
			int i = colorBuffers.Length - 1;
			for (; i >= 0; --i)
			{
				if (colorBuffers[i] != 0)
				{
					break;
				}
			}

			return i;
		}

		internal static uint GetValidColorBufferCount(RenderTargetIdentifier[] colorBuffers)
		{
			uint nonNullColorBuffers = 0;
			if (colorBuffers != null)
			{
				foreach (var identifier in colorBuffers)
				{
					if (identifier != 0)
						++nonNullColorBuffers;
				}
			}

			return nonNullColorBuffers;
		}

		internal static bool IsMRT(RenderTargetIdentifier[] colorBuffers)
		{
			return GetValidColorBufferCount(colorBuffers) > 1;
		}

		internal static bool Contains(RenderTargetIdentifier[] source, RenderTargetIdentifier value)
		{
			foreach (var identifier in source)
			{
				if (identifier == value)
					return true;
			}

			return false;
		}

		internal static int IndexOf(RenderTargetIdentifier[] source, RenderTargetIdentifier value)
		{
			for (int i = 0; i < source.Length; ++i)
			{
				if (source[i] == value)
					return i;
			}

			return -1;
		}

		internal static uint CountDistinct(RenderTargetIdentifier[] source, RenderTargetIdentifier value)
		{
			uint count = 0;
			for (int i = 0; i < source.Length; ++i)
			{
				if (source[i] != value && source[i] != 0)
					++count;
			}

			return count;
		}

		internal static int LastValid(RenderTargetIdentifier[] source)
		{
			for (int i = source.Length - 1; i >= 0; --i)
			{
				if (source[i] != 0)
				{
					return i;
				}
			}

			return -1;
		}

		internal static bool Contains(ClearFlag a, ClearFlag b)
		{
			return (a & b) == b;
		}

		internal static bool SequenceEqual(RenderTargetIdentifier[] left, RenderTargetIdentifier[] right)
		{
			if (left.Length != right.Length)
				return false;
			for (int i = 0; i < left.Length; ++i)
				if (left[i] != right[i])
					return false;
			return true;
		}
	}
}
