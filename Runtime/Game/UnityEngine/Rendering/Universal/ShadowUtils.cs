using UnityEngine.Scripting.APIUpdating;
namespace UnityEngine.Rendering.Universal
{
	[MovedFrom("UnityEngine.Rendering.LWRP")]
	public static class ShadowUtils
	{
		private static readonly RenderTextureFormat m_ShadowmapFormat;
		private static readonly bool m_ForceShadowPointSampling;
		static ShadowUtils()
		{
			m_ShadowmapFormat = RenderingUtils.SupportsRenderTextureFormat(RenderTextureFormat.Shadowmap) && SystemInfo.graphicsDeviceType != GraphicsDeviceType.OpenGLES2 ? RenderTextureFormat.Shadowmap : RenderTextureFormat.Depth;
			m_ForceShadowPointSampling = SystemInfo.graphicsDeviceType == GraphicsDeviceType.Metal && GraphicsSettings.HasShaderDefine(Graphics.activeTier, BuiltinShaderDefine.UNITY_METAL_SHADOWS_USE_POINT_FILTERING);
		}

		public static bool ExtractDirectionalLightMatrix(ref CullingResults cullResults, ref ShadowData shadowData, int shadowLightIndex, int cascadeIndex, int shadowmapWidth, int shadowmapHeight, int shadowResolution, float shadowNearPlane, out Vector4 cascadeSplitDistance, out ShadowSliceData shadowSliceData, out Matrix4x4 viewMatrix, out Matrix4x4 projMatrix)
		{
			ShadowSplitData splitData;
			bool success = cullResults.ComputeDirectionalShadowMatricesAndCullingPrimitives(shadowLightIndex, cascadeIndex, shadowData.mainLightShadowCascadesCount, shadowData.mainLightShadowCascadesSplit, shadowResolution, shadowNearPlane, out viewMatrix, out projMatrix, out splitData);
			cascadeSplitDistance = splitData.cullingSphere;
			shadowSliceData.offsetX = (cascadeIndex % 2) * shadowResolution;
			shadowSliceData.offsetY = (cascadeIndex / 2) * shadowResolution;
			shadowSliceData.resolution = shadowResolution;
			shadowSliceData.viewMatrix = viewMatrix;
			shadowSliceData.projectionMatrix = projMatrix;
			shadowSliceData.shadowTransform = GetShadowTransform(projMatrix, viewMatrix);
			if (shadowData.mainLightShadowCascadesCount > 1)
				ApplySliceTransform(ref shadowSliceData, shadowmapWidth, shadowmapHeight);
			return success;
		}

		public static bool ExtractDirectionalLightMatrix_NoCascade(ref CullingResults cullResults, ref ShadowData shadowData, int shadowLightIndex, int shadowmapWidth, int shadowmapHeight, int shadowResolution, float shadowNearPlane, out Vector4 cascadeSplitDistance, out ShadowSliceData shadowSliceData, out Matrix4x4 viewMatrix, out Matrix4x4 projMatrix)
		{
			ShadowSplitData splitData;
			bool success = cullResults.ComputeDirectionalShadowMatricesAndCullingPrimitives(shadowLightIndex, 0, 1, shadowData.mainLightShadowCascadesSplit, shadowResolution, shadowNearPlane, out viewMatrix, out projMatrix, out splitData);
			cascadeSplitDistance = splitData.cullingSphere;
			shadowSliceData.offsetX = 0;
			shadowSliceData.offsetY = 0;
			shadowSliceData.resolution = shadowResolution;
			shadowSliceData.viewMatrix = viewMatrix;
			shadowSliceData.projectionMatrix = projMatrix;
			shadowSliceData.shadowTransform = GetShadowTransform(projMatrix, viewMatrix);
			return success;
		}

		public static bool ExtractSpotLightMatrix(ref CullingResults cullResults, ref ShadowData shadowData, int shadowLightIndex, out Matrix4x4 shadowMatrix, out Matrix4x4 viewMatrix, out Matrix4x4 projMatrix)
		{
			ShadowSplitData splitData;
			bool success = cullResults.ComputeSpotShadowMatricesAndCullingPrimitives(shadowLightIndex, out viewMatrix, out projMatrix, out splitData);
			shadowMatrix = GetShadowTransform(projMatrix, viewMatrix);
			return success;
		}

		public static void RenderShadowSlice(CommandBuffer cmd, ref ScriptableRenderContext context, ref ShadowSliceData shadowSliceData, ref ShadowDrawingSettings settings, Matrix4x4 proj, Matrix4x4 view)
		{
			cmd.SetViewport(new Rect(shadowSliceData.offsetX, shadowSliceData.offsetY, shadowSliceData.resolution, shadowSliceData.resolution));
			cmd.SetViewProjectionMatrices(view, proj);
			context.ExecuteCommandBuffer(cmd);
			cmd.Clear();
			context.DrawShadows(ref settings);
			cmd.DisableScissorRect();
			context.ExecuteCommandBuffer(cmd);
			cmd.Clear();
		}

		public static void RenderShadowSlice(CommandBuffer cmd, ref ScriptableRenderContext context, ref ShadowSliceData shadowSliceData, ref ShadowDrawingSettings settings)
		{
			RenderShadowSlice(cmd, ref context, ref shadowSliceData, ref settings, shadowSliceData.projectionMatrix, shadowSliceData.viewMatrix);
		}

		public static int GetMaxTileResolutionInAtlas(int atlasWidth, int atlasHeight, int tileCount)
		{
			int resolution = Mathf.Min(atlasWidth, atlasHeight);
			int currentTileCount = atlasWidth / resolution * atlasHeight / resolution;
			while (currentTileCount < tileCount)
			{
				resolution = resolution >> 1;
				currentTileCount = atlasWidth / resolution * atlasHeight / resolution;
			}

			return resolution;
		}

		public static void ApplySliceTransform(ref ShadowSliceData shadowSliceData, int atlasWidth, int atlasHeight)
		{
			Matrix4x4 sliceTransform = Matrix4x4.identity;
			float oneOverAtlasWidth = 1.0f / atlasWidth;
			float oneOverAtlasHeight = 1.0f / atlasHeight;
			sliceTransform.m00 = shadowSliceData.resolution * oneOverAtlasWidth;
			sliceTransform.m11 = shadowSliceData.resolution * oneOverAtlasHeight;
			sliceTransform.m03 = shadowSliceData.offsetX * oneOverAtlasWidth;
			sliceTransform.m13 = shadowSliceData.offsetY * oneOverAtlasHeight;
			shadowSliceData.shadowTransform = sliceTransform * shadowSliceData.shadowTransform;
		}

		public static Vector4 GetShadowBias(ref VisibleLight shadowLight, int shadowLightIndex, ref ShadowData shadowData, Matrix4x4 lightProjectionMatrix, float shadowResolution)
		{
			if (shadowLightIndex < 0 || shadowLightIndex >= shadowData.bias.Count)
			{
				Debug.LogWarning(string.Format("{0} is not a valid light index.", shadowLightIndex));
				return Vector4.zero;
			}

			float frustumSize;
			if (shadowLight.lightType == LightType.Directional)
			{
				frustumSize = 2.0f / lightProjectionMatrix.m00;
			}
			else if (shadowLight.lightType == LightType.Spot)
			{
				frustumSize = Mathf.Tan(shadowLight.spotAngle * 0.5f * 0.017453292f) * shadowLight.range;
			}
			else
			{
				Debug.LogWarning("Only spot and directional shadow casters are supported in universal pipeline");
				frustumSize = 0.0f;
			}

			float texelSize = frustumSize / shadowResolution;
			float depthBias = -shadowData.bias[shadowLightIndex].x * texelSize;
			float normalBias = -shadowData.bias[shadowLightIndex].y * texelSize;

			if (shadowData.supportsSoftShadows)
			{
				const float kernelRadius = 2.5f;
				depthBias *= kernelRadius;
				normalBias *= kernelRadius;
			}

			return new Vector4(depthBias, normalBias, 0.0f, 0.0f);
		}

		public static void SetupShadowCasterConstantBuffer(CommandBuffer cmd, ref VisibleLight shadowLight, Vector4 shadowBias)
		{
			Vector4 column = shadowLight.localToWorldMatrix.GetColumn(2);
			Vector3 lightDirection = -column;
			cmd.SetGlobalVector("_ShadowBias", shadowBias);
			cmd.SetGlobalVector("_LightDirection", new Vector4(lightDirection.x, lightDirection.y, lightDirection.z, 0.0f));
		}

		public static RenderTexture GetTemporaryShadowTexture(int width, int height, int bits)
		{
			var shadowTexture = RenderTexture.GetTemporary(width, height, bits, m_ShadowmapFormat);
			shadowTexture.filterMode = m_ForceShadowPointSampling ? FilterMode.Point : FilterMode.Bilinear;
			shadowTexture.wrapMode = TextureWrapMode.Clamp;
			return shadowTexture;
		}

		private static Matrix4x4 GetShadowTransform(Matrix4x4 proj, Matrix4x4 view)
		{
			if (SystemInfo.usesReversedZBuffer)
			{
				proj.m20 = -proj.m20;
				proj.m21 = -proj.m21;
				proj.m22 = -proj.m22;
				proj.m23 = -proj.m23;
			}

			Matrix4x4 worldToShadow = proj * view;
			var textureScaleAndBias = Matrix4x4.identity;
			textureScaleAndBias.m00 = 0.5f;
			textureScaleAndBias.m11 = 0.5f;
			textureScaleAndBias.m22 = 0.5f;
			textureScaleAndBias.m03 = 0.5f;
			textureScaleAndBias.m23 = 0.5f;
			textureScaleAndBias.m13 = 0.5f;
			return textureScaleAndBias * worldToShadow;
		}
	}
}
