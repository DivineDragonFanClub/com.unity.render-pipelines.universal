using System;
using Unity.Collections;
using System.Collections.Generic;

namespace UnityEngine.Rendering.Universal.Internal
{
	public class AdditionalLightsShadowCasterPass : ScriptableRenderPass
	{
		private static class AdditionalShadowsConstantBuffer
		{
			public static int _AdditionalLightsWorldToShadow;
			public static int _AdditionalShadowParams;
			public static int _AdditionalShadowOffset0;
			public static int _AdditionalShadowOffset1;
			public static int _AdditionalShadowOffset2;
			public static int _AdditionalShadowOffset3;
			public static int _AdditionalShadowmapSize;
		}

		public static int m_AdditionalShadowsBufferId;
		public static int m_AdditionalShadowsIndicesId;
		private bool m_UseStructuredBuffer;
		private const int k_ShadowmapBufferBits = 16;
		private RenderTargetHandle m_AdditionalLightsShadowmap;
		private RenderTexture m_AdditionalLightsShadowmapTexture;
		private int m_ShadowmapWidth;
		private int m_ShadowmapHeight;
		private ShadowSliceData[] m_AdditionalLightSlices;
		private Matrix4x4[] m_AdditionalLightsWorldToShadow;
		private Vector4[] m_AdditionalLightsShadowParams;
		private ShaderInput.ShadowData[] m_AdditionalLightsShadowData;
		private List<int> m_AdditionalShadowCastingLightIndices = new List<int>();
		private List<int> m_AdditionalShadowCastingLightIndicesMap = new List<int>();
		private List<int> m_ShadowCastingLightIndicesMap = new List<int>();
		private bool m_SupportsBoxFilterForShadows;
		private ProfilingSampler m_ProfilingSetupSampler = new ProfilingSampler("Setup Additional Shadows");
		public AdditionalLightsShadowCasterPass(RenderPassEvent evt)
		{
			profilingSampler = new ProfilingSampler("AdditionalLightsShadowCasterPass");
			renderPassEvent = evt;
			AdditionalShadowsConstantBuffer._AdditionalLightsWorldToShadow = Shader.PropertyToID("_AdditionalLightsWorldToShadow");
			AdditionalShadowsConstantBuffer._AdditionalShadowParams = Shader.PropertyToID("_AdditionalShadowParams");
			AdditionalShadowsConstantBuffer._AdditionalShadowOffset0 = Shader.PropertyToID("_AdditionalShadowOffset0");
			AdditionalShadowsConstantBuffer._AdditionalShadowOffset1 = Shader.PropertyToID("_AdditionalShadowOffset1");
			AdditionalShadowsConstantBuffer._AdditionalShadowOffset2 = Shader.PropertyToID("_AdditionalShadowOffset2");
			AdditionalShadowsConstantBuffer._AdditionalShadowOffset3 = Shader.PropertyToID("_AdditionalShadowOffset3");
			AdditionalShadowsConstantBuffer._AdditionalShadowmapSize = Shader.PropertyToID("_AdditionalShadowmapSize");
			m_AdditionalLightsShadowmap.Init("_AdditionalLightsShadowmapTexture");
			m_AdditionalShadowsBufferId = Shader.PropertyToID("_AdditionalShadowsBuffer");
			m_AdditionalShadowsIndicesId = Shader.PropertyToID("_AdditionalShadowsIndices");
			m_UseStructuredBuffer = RenderingUtils.useStructuredBuffer;
			m_SupportsBoxFilterForShadows = true;
			if (!m_UseStructuredBuffer)
			{
				int maxVisibleAdditionalLights = UniversalRenderPipeline.maxVisibleAdditionalLights;
				m_AdditionalLightsWorldToShadow = new Matrix4x4[maxVisibleAdditionalLights];
				m_AdditionalLightsShadowParams = new Vector4[maxVisibleAdditionalLights];
			}
		}

		public bool Setup(ref RenderingData renderingData)
		{
			using var profScope = new ProfilingScope(null, m_ProfilingSetupSampler);

			Clear();

			m_ShadowmapWidth = renderingData.shadowData.additionalLightsShadowmapWidth;
			m_ShadowmapHeight = renderingData.shadowData.additionalLightsShadowmapHeight;

			var visibleLights = renderingData.lightData.visibleLights;
			int additionalLightsCount = renderingData.lightData.additionalLightsCount;

			if (m_AdditionalLightSlices == null || m_AdditionalLightSlices.Length < additionalLightsCount)
				m_AdditionalLightSlices = new ShadowSliceData[additionalLightsCount];

			if (m_AdditionalLightsShadowData == null || m_AdditionalLightsShadowData.Length < additionalLightsCount)
				m_AdditionalLightsShadowData = new ShaderInput.ShadowData[additionalLightsCount];

			for (int i = 0; i < visibleLights.Length; ++i)
				m_ShadowCastingLightIndicesMap.Add(-1);

			int validShadowCastingLights = 0;
			bool supportsSoftShadows = renderingData.shadowData.supportsSoftShadows;
			for (int i = 0; i < visibleLights.Length && m_AdditionalShadowCastingLightIndices.Count < additionalLightsCount; ++i)
			{
				VisibleLight shadowLight = visibleLights[i];

				if (i == renderingData.lightData.mainLightIndex || i == renderingData.lightData.subLightIndex || i == renderingData.lightData.customShadowLightIndex)
					continue;

				int shadowCastingLightIndex = m_AdditionalShadowCastingLightIndices.Count;
				bool isValidShadowSlice = false;
				if (renderingData.cullResults.GetShadowCasterBounds(i, out var bounds))
				{
					if (!renderingData.shadowData.supportsAdditionalLightShadows)
						continue;

					if (IsValidShadowCastingLight(ref renderingData.lightData, i))
					{
						bool success = ShadowUtils.ExtractSpotLightMatrix(ref renderingData.cullResults,
							ref renderingData.shadowData,
							i,
							out var shadowTransform,
							out m_AdditionalLightSlices[shadowCastingLightIndex].viewMatrix,
							out m_AdditionalLightSlices[shadowCastingLightIndex].projectionMatrix);

						if (success)
						{
							m_AdditionalShadowCastingLightIndices.Add(i);
							var light = shadowLight.light;
							float shadowStrength = light.shadowStrength;
							float softShadows = (supportsSoftShadows && light.shadows == LightShadows.Soft) ? 1.0f : 0.0f;
							Vector4 shadowParams = new Vector4(shadowStrength, softShadows, 0.0f, 0.0f);
							if (m_UseStructuredBuffer)
							{
								m_AdditionalLightsShadowData[shadowCastingLightIndex].worldToShadowMatrix = shadowTransform;
								m_AdditionalLightsShadowData[shadowCastingLightIndex].shadowParams = shadowParams;
							}
							else
							{
								m_AdditionalLightsWorldToShadow[shadowCastingLightIndex] = shadowTransform;
								m_AdditionalLightsShadowParams[shadowCastingLightIndex] = shadowParams;
							}
							isValidShadowSlice = true;
							validShadowCastingLights++;
						}
					}
				}

				if (m_UseStructuredBuffer)
				{
					int indexMap = (isValidShadowSlice) ? shadowCastingLightIndex : -1;
					m_AdditionalShadowCastingLightIndicesMap.Add(indexMap);
				}
				else if (!isValidShadowSlice)
				{
					Matrix4x4 identity = Matrix4x4.identity;
					m_AdditionalShadowCastingLightIndices.Add(i);
					m_AdditionalLightsWorldToShadow[shadowCastingLightIndex] = identity;
					m_AdditionalLightsShadowParams[shadowCastingLightIndex] = Vector4.zero;
					m_AdditionalLightSlices[shadowCastingLightIndex].viewMatrix = identity;
					m_AdditionalLightSlices[shadowCastingLightIndex].projectionMatrix = identity;
				}

				m_ShadowCastingLightIndicesMap[i] = isValidShadowSlice ? shadowCastingLightIndex : -1;
			}

			if (validShadowCastingLights == 0)
				return false;

			int atlasWidth = renderingData.shadowData.additionalLightsShadowmapWidth;
			int atlasHeight = renderingData.shadowData.additionalLightsShadowmapHeight;
			int sliceResolution = ShadowUtils.GetMaxTileResolutionInAtlas(atlasWidth, atlasHeight, validShadowCastingLights);

			int slicesAcross = sliceResolution != 0 ? m_ShadowmapWidth / sliceResolution : 0;
			int slicesDown = sliceResolution != 0 ? m_ShadowmapHeight / sliceResolution : 0;
			int maximumSlices = slicesDown * slicesAcross;
			if (validShadowCastingLights <= (maximumSlices / 2))
				m_ShadowmapHeight /= 2;

			int shadowSlicesPerRow = sliceResolution != 0 ? atlasWidth / sliceResolution : 0;
			float oneOverAtlasWidth = 1.0f / m_ShadowmapWidth;
			float oneOverAtlasHeight = 1.0f / m_ShadowmapHeight;

			int sliceIndex = 0;
			int shadowCastingLightsBufferCount = m_AdditionalShadowCastingLightIndices.Count;
			Matrix4x4 sliceTransform = Matrix4x4.identity;
			sliceTransform.m00 = sliceResolution * oneOverAtlasWidth;
			sliceTransform.m11 = sliceResolution * oneOverAtlasHeight;

			for (int i = 0; i < shadowCastingLightsBufferCount; ++i)
			{
				if (!m_UseStructuredBuffer && Mathf.Approximately(m_AdditionalLightsShadowParams[i].x, 0.0f))
					continue;

				int sliceRow = shadowSlicesPerRow != 0 ? sliceIndex / shadowSlicesPerRow : 0;
			m_AdditionalLightSlices[i].offsetX = (sliceIndex - sliceRow * shadowSlicesPerRow) * sliceResolution;
				m_AdditionalLightSlices[i].offsetY = sliceRow * sliceResolution;
				m_AdditionalLightSlices[i].resolution = sliceResolution;

				sliceTransform.m03 = m_AdditionalLightSlices[i].offsetX * oneOverAtlasWidth;
				sliceTransform.m13 = m_AdditionalLightSlices[i].offsetY * oneOverAtlasHeight;

				if (m_UseStructuredBuffer)
					m_AdditionalLightsShadowData[i].worldToShadowMatrix = sliceTransform * m_AdditionalLightsShadowData[i].worldToShadowMatrix;
				else
					m_AdditionalLightsWorldToShadow[i] = sliceTransform * m_AdditionalLightsWorldToShadow[i];
				sliceIndex++;
			}

			return true;
		}

		public override void Configure(CommandBuffer cmd, RenderTextureDescriptor cameraTextureDescriptor)
		{
			m_AdditionalLightsShadowmapTexture = ShadowUtils.GetTemporaryShadowTexture(m_ShadowmapWidth, m_ShadowmapHeight, k_ShadowmapBufferBits);
			ConfigureTarget(new RenderTargetIdentifier(m_AdditionalLightsShadowmapTexture));
			ConfigureClear(ClearFlag.All, Color.black);
		}

		public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
		{
			if (renderingData.shadowData.supportsAdditionalLightShadows)
				RenderAdditionalShadowmapAtlas(ref context, ref renderingData.cullResults, ref renderingData.lightData, ref renderingData.shadowData);
		}

		public override void OnCameraCleanup(CommandBuffer cmd)
		{
			if (cmd == null)
				throw new ArgumentNullException("cmd");
			if (m_AdditionalLightsShadowmapTexture)
			{
				RenderTexture.ReleaseTemporary(m_AdditionalLightsShadowmapTexture);
				m_AdditionalLightsShadowmapTexture = null;
			}
		}

		public int GetShadowLightIndexFromLightIndex(int visibleLightIndex)
		{
			if (visibleLightIndex < 0 || visibleLightIndex >= m_ShadowCastingLightIndicesMap.Count)
				return -1;
			return m_ShadowCastingLightIndicesMap[visibleLightIndex];
		}

		private void Clear()
		{
			m_AdditionalShadowCastingLightIndices.Clear();
			m_AdditionalShadowCastingLightIndicesMap.Clear();
			m_AdditionalLightsShadowmapTexture = null;
			m_ShadowCastingLightIndicesMap.Clear();
		}

		private void RenderAdditionalShadowmapAtlas(ref ScriptableRenderContext context, ref CullingResults cullResults, ref LightData lightData, ref ShadowData shadowData)
		{
			NativeArray<VisibleLight> visibleLights = lightData.visibleLights;

			CommandBuffer cmd = CommandBufferPool.Get();
			using (new ProfilingScope(cmd, ProfilingSampler.Get(URPProfileId.AdditionalLightsShadow)))
			{
				bool anyShadowSliceRenderer = false;
				int shadowSlicesCount = m_AdditionalShadowCastingLightIndices.Count;
				for (int i = 0; i < shadowSlicesCount; ++i)
				{
					if (!m_UseStructuredBuffer && Mathf.Approximately(m_AdditionalLightsShadowParams[i].x, 0.0f))
						continue;

					int shadowLightIndex = m_AdditionalShadowCastingLightIndices[i];
					VisibleLight shadowLight = visibleLights[shadowLightIndex];

					ShadowSliceData shadowSliceData = m_AdditionalLightSlices[i];

					var settings = new ShadowDrawingSettings(cullResults, shadowLightIndex);
					Vector4 shadowBias = ShadowUtils.GetShadowBias(ref shadowLight, shadowLightIndex,
						ref shadowData, shadowSliceData.projectionMatrix, shadowSliceData.resolution);
					ShadowUtils.SetupShadowCasterConstantBuffer(cmd, ref shadowLight, shadowBias);
					ShadowUtils.RenderShadowSlice(cmd, ref context, ref shadowSliceData, ref settings);
					_ = shadowLight.light.shadows;
					anyShadowSliceRenderer = true;
				}

				if (shadowData.supportsMainLightShadows && lightData.mainLightIndex != -1)
				{
					_ = visibleLights[lightData.mainLightIndex].light.shadows;
				}

				bool softShadows = shadowData.supportsSoftShadows;

				CoreUtils.SetKeyword(cmd, ShaderKeywordStrings.AdditionalLightShadows, anyShadowSliceRenderer);
				CoreUtils.SetKeyword(cmd, ShaderKeywordStrings.SoftShadows, softShadows);

				if (anyShadowSliceRenderer)
					SetupAdditionalLightsShadowReceiverConstants(cmd, ref shadowData, softShadows);
			}

			context.ExecuteCommandBuffer(cmd);
			CommandBufferPool.Release(cmd);
		}

		private void SetupAdditionalLightsShadowReceiverConstants(CommandBuffer cmd, ref ShadowData shadowData, bool softShadows)
		{
			int shadowLightsCount = m_AdditionalShadowCastingLightIndices.Count;

			float invShadowAtlasWidth = 1.0f / shadowData.additionalLightsShadowmapWidth;
			float invShadowAtlasHeight = 1.0f / shadowData.additionalLightsShadowmapHeight;
			float invHalfShadowAtlasWidth = 0.5f * invShadowAtlasWidth;
			float invHalfShadowAtlasHeight = 0.5f * invShadowAtlasHeight;

			cmd.SetGlobalTexture(m_AdditionalLightsShadowmap.id, m_AdditionalLightsShadowmapTexture);

			if (m_UseStructuredBuffer)
			{
				NativeArray<ShaderInput.ShadowData> shadowBufferData = new NativeArray<ShaderInput.ShadowData>(shadowLightsCount, Allocator.Temp);
				for (int i = 0; i < shadowLightsCount; ++i)
				{
					ShaderInput.ShadowData data;
					data.worldToShadowMatrix = m_AdditionalLightsShadowData[i].worldToShadowMatrix;
					data.shadowParams = m_AdditionalLightsShadowData[i].shadowParams;
					shadowBufferData[i] = data;
				}

				var shadowBuffer = ShaderData.instance.GetShadowDataBuffer(shadowLightsCount);
				shadowBuffer.SetData(shadowBufferData);

				var shadowIndicesMapBuffer = ShaderData.instance.GetShadowIndicesBuffer(m_AdditionalShadowCastingLightIndicesMap.Count);
				shadowIndicesMapBuffer.SetData(m_AdditionalShadowCastingLightIndicesMap, 0, 0,
					m_AdditionalShadowCastingLightIndicesMap.Count);

				cmd.SetGlobalBuffer(m_AdditionalShadowsBufferId, shadowBuffer);
				cmd.SetGlobalBuffer(m_AdditionalShadowsIndicesId, shadowIndicesMapBuffer);
				shadowBufferData.Dispose();
			}
			else
			{
				cmd.SetGlobalMatrixArray(AdditionalShadowsConstantBuffer._AdditionalLightsWorldToShadow, m_AdditionalLightsWorldToShadow);
				cmd.SetGlobalVectorArray(AdditionalShadowsConstantBuffer._AdditionalShadowParams, m_AdditionalLightsShadowParams);
			}

			if (softShadows)
			{
				if (m_SupportsBoxFilterForShadows)
				{
					cmd.SetGlobalVector(AdditionalShadowsConstantBuffer._AdditionalShadowOffset0,
						new Vector4(-invHalfShadowAtlasWidth, -invHalfShadowAtlasHeight, 0.0f, 0.0f));
					cmd.SetGlobalVector(AdditionalShadowsConstantBuffer._AdditionalShadowOffset1,
						new Vector4(invHalfShadowAtlasWidth, -invHalfShadowAtlasHeight, 0.0f, 0.0f));
					cmd.SetGlobalVector(AdditionalShadowsConstantBuffer._AdditionalShadowOffset2,
						new Vector4(-invHalfShadowAtlasWidth, invHalfShadowAtlasHeight, 0.0f, 0.0f));
					cmd.SetGlobalVector(AdditionalShadowsConstantBuffer._AdditionalShadowOffset3,
						new Vector4(invHalfShadowAtlasWidth, invHalfShadowAtlasHeight, 0.0f, 0.0f));
				}

				cmd.SetGlobalVector(AdditionalShadowsConstantBuffer._AdditionalShadowmapSize, new Vector4(invShadowAtlasWidth, invShadowAtlasHeight,
					shadowData.additionalLightsShadowmapWidth, shadowData.additionalLightsShadowmapHeight));
			}
		}

		private bool IsValidShadowCastingLight(ref LightData lightData, int i)
		{
			if (i == lightData.mainLightIndex || i == lightData.subLightIndex || i == lightData.customShadowLightIndex)
				return false;

			VisibleLight shadowLight = lightData.visibleLights[i];

			if (shadowLight.lightType == LightType.Point || shadowLight.lightType == LightType.Directional)
				return false;

			Light light = shadowLight.light;
			return light != null && light.shadows != LightShadows.None && !Mathf.Approximately(light.shadowStrength, 0.0f);
		}
	}
}
