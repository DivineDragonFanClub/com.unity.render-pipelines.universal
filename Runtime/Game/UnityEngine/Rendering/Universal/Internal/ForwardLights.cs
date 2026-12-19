using Unity.Collections;

namespace UnityEngine.Rendering.Universal.Internal
{
	public class ForwardLights
	{
		private static class LightConstantBuffer
		{
			public static int _MainLightPosition;
			public static int _MainLightColor;
			public static int _MainLightOcclusionProbesChannel;
			public static int _CharaLightPosition;
			public static int _CharaLightColor;
			public static int _AdditionalLightsCount;
			public static int _AdditionalLightsPosition;
			public static int _AdditionalLightsColor;
			public static int _AdditionalLightsAttenuation;
			public static int _AdditionalLightsSpotDir;
			public static int _AdditionalLightOcclusionProbeChannel;
			public static int _BatchSimpleLightsPosition;
			public static int _BatchSimpleLightsColor;
			public static int _BatchSimpleLightsAttenuation;
			public static int[] _SpecCubeBoxMax;
			public static int[] _SpecCubeBoxMin;
			public static int[] _SpecCubePos;
			public static int[] _SpecCubeTex;
		}

		private const int k_CustomSpecCubeCount = 2;
		private int m_AdditionalLightsBufferId;
		private int m_AdditionalLightsIndicesId;
		private const string k_SetupLightConstants = "Setup Light Constants";
		private static readonly ProfilingSampler m_ProfilingSampler = new ProfilingSampler(k_SetupLightConstants);
		private MixedLightingSetup m_MixedLightingSetup;
		private Vector4[] m_AdditionalLightPositions;
		private Vector4[] m_AdditionalLightColors;
		private Vector4[] m_AdditionalLightAttenuations;
		private Vector4[] m_AdditionalLightSpotDirections;
		private Vector4[] m_AdditionalLightOcclusionProbeChannels;
		private bool m_UseStructuredBuffer;
		private const int k_BatchSimpleLightMaxCount = 16;
		private Vector4[] m_BatchSimpleLightPositions;
		private Vector4[] m_BatchSimpleLightColors;
		private Vector4[] m_BatchSimpleLightAttenuations;
		public ForwardLights()
		{
			m_UseStructuredBuffer = RenderingUtils.useStructuredBuffer;
			LightConstantBuffer._MainLightPosition = Shader.PropertyToID("_MainLightPosition");
			LightConstantBuffer._MainLightColor = Shader.PropertyToID("_MainLightColor");
			LightConstantBuffer._MainLightOcclusionProbesChannel = Shader.PropertyToID("_MainLightOcclusionProbes");
			LightConstantBuffer._AdditionalLightsCount = Shader.PropertyToID("_AdditionalLightsCount");
			LightConstantBuffer._CharaLightPosition = Shader.PropertyToID("_CharaLightPosition");
			LightConstantBuffer._CharaLightColor = Shader.PropertyToID("_CharaLightColor");
			if (!m_UseStructuredBuffer)
			{
				LightConstantBuffer._AdditionalLightsPosition = Shader.PropertyToID("_AdditionalLightsPosition");
				LightConstantBuffer._AdditionalLightsColor = Shader.PropertyToID("_AdditionalLightsColor");
				LightConstantBuffer._AdditionalLightsAttenuation = Shader.PropertyToID("_AdditionalLightsAttenuation");
				LightConstantBuffer._AdditionalLightsSpotDir = Shader.PropertyToID("_AdditionalLightsSpotDir");
				LightConstantBuffer._AdditionalLightOcclusionProbeChannel = Shader.PropertyToID("_AdditionalLightsOcclusionProbes");
				int maxLights = UniversalRenderPipeline.maxVisibleAdditionalLights;
				m_AdditionalLightPositions = new Vector4[maxLights];
				m_AdditionalLightColors = new Vector4[maxLights];
				m_AdditionalLightAttenuations = new Vector4[maxLights];
				m_AdditionalLightSpotDirections = new Vector4[maxLights];
				m_AdditionalLightOcclusionProbeChannels = new Vector4[maxLights];
			}
			else
			{
				m_AdditionalLightsBufferId = Shader.PropertyToID("_AdditionalLightsBuffer");
				m_AdditionalLightsIndicesId = Shader.PropertyToID("_AdditionalLightsIndices");
			}

			m_BatchSimpleLightPositions = new Vector4[k_BatchSimpleLightMaxCount];
			m_BatchSimpleLightColors = new Vector4[k_BatchSimpleLightMaxCount];
			m_BatchSimpleLightAttenuations = new Vector4[k_BatchSimpleLightMaxCount];
			LightConstantBuffer._BatchSimpleLightsPosition = Shader.PropertyToID("_BatchSimpleLightsPosition");
			LightConstantBuffer._BatchSimpleLightsColor = Shader.PropertyToID("_BatchSimpleLightsColor");
			LightConstantBuffer._BatchSimpleLightsAttenuation = Shader.PropertyToID("_BatchSimpleLightsAttenuation");
			LightConstantBuffer._SpecCubeBoxMax = new int[k_CustomSpecCubeCount];
			LightConstantBuffer._SpecCubeBoxMin = new int[k_CustomSpecCubeCount];
			LightConstantBuffer._SpecCubePos = new int[k_CustomSpecCubeCount];
			LightConstantBuffer._SpecCubeTex = new int[k_CustomSpecCubeCount];
			for (int i = 0; i < k_CustomSpecCubeCount; i++)
			{
				LightConstantBuffer._SpecCubeBoxMax[i] = Shader.PropertyToID("_Custom_SpecCube_BoxMax" + i);
				LightConstantBuffer._SpecCubeBoxMin[i] = Shader.PropertyToID("_Custom_SpecCube_BoxMin" + i);
				LightConstantBuffer._SpecCubePos[i] = Shader.PropertyToID("_Custom_SpecCube_Pos" + i);
				LightConstantBuffer._SpecCubeTex[i] = Shader.PropertyToID("_Custom_SpecCube" + i);
			}
		}

		public void Setup(ScriptableRenderContext context, ref RenderingData renderingData)
		{
			int additionalLightsCount = renderingData.lightData.additionalLightsCount;
			bool additionalLightsPerVertex = renderingData.lightData.shadeAdditionalLightsPerVertex;
			CommandBuffer cmd = CommandBufferPool.Get();
			using (new ProfilingScope(cmd, m_ProfilingSampler))
			{
				SetupShaderLightConstants(cmd, ref renderingData);

				CoreUtils.SetKeyword(cmd, ShaderKeywordStrings.AdditionalLightsVertex, additionalLightsCount > 0 && additionalLightsPerVertex);
				CoreUtils.SetKeyword(cmd, ShaderKeywordStrings.AdditionalLightsPixel, additionalLightsCount > 0 && !additionalLightsPerVertex);

				bool isShadowMask = renderingData.lightData.supportsMixedLighting && m_MixedLightingSetup == MixedLightingSetup.ShadowMask;
				bool isShadowMaskAlways = isShadowMask && QualitySettings.shadowmaskMode == ShadowmaskMode.Shadowmask;
				bool isSubtractive = renderingData.lightData.supportsMixedLighting && m_MixedLightingSetup == MixedLightingSetup.Subtractive;
				CoreUtils.SetKeyword(cmd, ShaderKeywordStrings.LightmapShadowMixing, isSubtractive || isShadowMaskAlways);
				CoreUtils.SetKeyword(cmd, ShaderKeywordStrings.ShadowsShadowMask, isShadowMask);
				CoreUtils.SetKeyword(cmd, ShaderKeywordStrings.MixedLightingSubtractive, isSubtractive);
				CoreUtils.SetKeyword(cmd, ShaderKeywordStrings.CustomRPShadowMask, isShadowMask);
			}
			context.ExecuteCommandBuffer(cmd);
			CommandBufferPool.Release(cmd);
		}

		private void InitializeLightConstants(NativeArray<VisibleLight> lights, int lightIndex, out Vector4 lightPos, out Vector4 lightColor, out Vector4 lightAttenuation, out Vector4 lightSpotDir, out Vector4 lightOcclusionProbeChannel)
		{
			UniversalRenderPipeline.InitializeLightConstants_Common(lights, lightIndex, out lightPos, out lightColor, out lightAttenuation, out lightSpotDir, out lightOcclusionProbeChannel);
			if (lightIndex < 0)
				return;
			VisibleLight lightData = lights[lightIndex];
			Light light = lightData.light;
			if (light == null)
				return;
			if (light.bakingOutput.lightmapBakeType == LightmapBakeType.Mixed && lightData.light.shadows != LightShadows.None && m_MixedLightingSetup == MixedLightingSetup.None)
			{
				switch (light.bakingOutput.mixedLightingMode)
				{
					case MixedLightingMode.Subtractive:
						m_MixedLightingSetup = MixedLightingSetup.Subtractive;
						break;
					case MixedLightingMode.Shadowmask:
						m_MixedLightingSetup = MixedLightingSetup.ShadowMask;
						break;
				}
			}
		}

		private void SetupShaderLightConstants(CommandBuffer cmd, ref RenderingData renderingData)
		{
			m_MixedLightingSetup = MixedLightingSetup.None;
			SetupMainLightConstants(cmd, ref renderingData.lightData);
			SetupCharaLightConstants(cmd, ref renderingData.lightData, ref renderingData.cameraData);
			SetupAdditionalLightConstants(cmd, ref renderingData);
			for (int i = 0; i < k_CustomSpecCubeCount; i++)
			{
				Vector4 probePos = Vector4.zero;
				Texture tex = Texture2D.blackTexture;
				Vector3 boxMax = Vector3.one;
				Vector3 boxMin = -Vector3.one;
				ReflectionProbe probe;
				if (UnityEngine.Rendering.Universal.Custom.CustomEnvSetManager.instance.TryGetReflectionProbe(i, out probe))
				{
					boxMax = probe.bounds.max;
					boxMin = probe.bounds.min;
					probePos = probe.transform.localToWorldMatrix.GetColumn(3);
					probePos.w = probe.boxProjection ? 1f : 0f;
					tex = probe.texture;
				}
				cmd.SetGlobalVector(LightConstantBuffer._SpecCubeBoxMax[i], new Vector4(boxMax.x, boxMax.y, boxMax.z, 0f));
				cmd.SetGlobalVector(LightConstantBuffer._SpecCubeBoxMin[i], new Vector4(boxMin.x, boxMin.y, boxMin.z, 0f));
				cmd.SetGlobalVector(LightConstantBuffer._SpecCubePos[i], probePos);
				cmd.SetGlobalTexture(LightConstantBuffer._SpecCubeTex[i], tex);
			}
		}

		private void SetupMainLightConstants(CommandBuffer cmd, ref LightData lightData)
		{
			Vector4 lightPos, lightColor, lightAttenuation, lightSpotDir, lightOcclusionChannel;
			InitializeLightConstants(lightData.visibleLights, lightData.mainLightIndex, out lightPos, out lightColor, out lightAttenuation, out lightSpotDir, out lightOcclusionChannel);
			cmd.SetGlobalVector(LightConstantBuffer._MainLightPosition, lightPos);
			cmd.SetGlobalVector(LightConstantBuffer._MainLightColor, lightColor);
			cmd.SetGlobalVector(LightConstantBuffer._MainLightOcclusionProbesChannel, lightOcclusionChannel);
		}

		private void SetupCharaLightConstants(CommandBuffer cmd, ref LightData lightData, ref CameraData cameraData)
		{
			Vector4 charaLightPos = new Vector4(0f, 0f, 1f, 0f);
			Vector4 charaLightColor = Color.white;
			int lightIndex = lightData.subLightIndex;
			if (lightIndex < 0)
				lightIndex = lightData.mainLightIndex;
			if (lightIndex >= 0)
			{
				VisibleLight lightVisible = lightData.visibleLights[lightIndex];
				charaLightColor = lightVisible.finalColor;
				Light light = lightVisible.light;
				if (light != null)
				{
					UniversalAdditionalLightData additionalLightData;
					light.gameObject.TryGetComponent(out additionalLightData);
					if (additionalLightData != null)
					{
						charaLightColor.w = additionalLightData.customIntensity;
					}
				}
				Vector4 dir = -lightVisible.localToWorldMatrix.GetColumn(2);
				charaLightPos = new Vector4(dir.x, dir.y, dir.z, 0f);
			}
			cmd.SetGlobalVector(LightConstantBuffer._CharaLightPosition, charaLightPos);
			cmd.SetGlobalVector(LightConstantBuffer._CharaLightColor, charaLightColor);
		}

		private void SetupAdditionalLightConstants(CommandBuffer cmd, ref RenderingData renderingData)
		{
			ref LightData lightData = ref renderingData.lightData;
			var cullResults = renderingData.cullResults;
			var lights = lightData.visibleLights;
			int maxAdditionalLightsCount = UniversalRenderPipeline.maxVisibleAdditionalLights;
			int additionalLightsCount = SetupPerObjectLightIndices(cullResults, ref lightData);
			if (additionalLightsCount < 1)
			{
				cmd.SetGlobalVector(LightConstantBuffer._AdditionalLightsCount, Vector4.zero);
				return;
			}

			if (m_UseStructuredBuffer)
			{
				NativeArray<ShaderInput.LightData> additionalLightsData = new NativeArray<ShaderInput.LightData>(additionalLightsCount, Allocator.Temp);
				for (int i = 0, lightIter = 0; i < lights.Length && lightIter < maxAdditionalLightsCount; ++i)
				{
					if (i != lightData.mainLightIndex && i != lightData.subLightIndex && i != lightData.customShadowLightIndex)
					{
						ShaderInput.LightData data;
						InitializeLightConstants(lights, i, out data.position, out data.color, out data.attenuation, out data.spotDirection, out data.occlusionProbeChannels);
						additionalLightsData[lightIter] = data;
						lightIter++;
					}
				}

				var lightDataBuffer = ShaderData.instance.GetLightDataBuffer(additionalLightsCount);
				lightDataBuffer.SetData(additionalLightsData);

				int lightIndices = cullResults.lightAndReflectionProbeIndexCount;
				var lightIndicesBuffer = ShaderData.instance.GetLightIndicesBuffer(lightIndices);

				cmd.SetGlobalBuffer(m_AdditionalLightsBufferId, lightDataBuffer);
				cmd.SetGlobalBuffer(m_AdditionalLightsIndicesId, lightIndicesBuffer);

				additionalLightsData.Dispose();
			}
			else
			{
				for (int i = 0, lightIter = 0; i < lights.Length && lightIter < maxAdditionalLightsCount; ++i)
				{
					if (i != lightData.mainLightIndex && i != lightData.subLightIndex && i != lightData.customShadowLightIndex)
					{
						InitializeLightConstants(lights, i, out m_AdditionalLightPositions[lightIter], out m_AdditionalLightColors[lightIter], out m_AdditionalLightAttenuations[lightIter], out m_AdditionalLightSpotDirections[lightIter], out m_AdditionalLightOcclusionProbeChannels[lightIter]);
						lightIter++;
					}
				}

				cmd.SetGlobalVectorArray(LightConstantBuffer._AdditionalLightsPosition, m_AdditionalLightPositions);
				cmd.SetGlobalVectorArray(LightConstantBuffer._AdditionalLightsColor, m_AdditionalLightColors);
				cmd.SetGlobalVectorArray(LightConstantBuffer._AdditionalLightsAttenuation, m_AdditionalLightAttenuations);
				cmd.SetGlobalVectorArray(LightConstantBuffer._AdditionalLightsSpotDir, m_AdditionalLightSpotDirections);
				cmd.SetGlobalVectorArray(LightConstantBuffer._AdditionalLightOcclusionProbeChannel, m_AdditionalLightOcclusionProbeChannels);
			}

			int batchLightCount = 0;
			for (int i = 0; i < lights.Length; i++)
			{
				VisibleLight visibleLight = lights[i];
				if (visibleLight.lightType == LightType.Point)
				{
					UniversalAdditionalLightData additionalLightData;
					visibleLight.light.gameObject.TryGetComponent(out additionalLightData);
					if (!(additionalLightData == null) && additionalLightData.customMode == UniversalAdditionalLightData.CustomMode_Batch)
					{
						Vector4 spotDir;
						Vector4 occlusion;
						InitializeLightConstants(lights, i, out m_BatchSimpleLightPositions[batchLightCount], out m_BatchSimpleLightColors[batchLightCount], out m_BatchSimpleLightAttenuations[batchLightCount], out spotDir, out occlusion);
						m_BatchSimpleLightAttenuations[batchLightCount].z = 1f / m_BatchSimpleLightAttenuations[batchLightCount].x;
						batchLightCount++;
						if (batchLightCount == k_BatchSimpleLightMaxCount)
							break;
					}
				}
			}

			cmd.SetGlobalVectorArray(LightConstantBuffer._BatchSimpleLightsPosition, m_BatchSimpleLightPositions);
			cmd.SetGlobalVectorArray(LightConstantBuffer._BatchSimpleLightsColor, m_BatchSimpleLightColors);
			cmd.SetGlobalVectorArray(LightConstantBuffer._BatchSimpleLightsAttenuation, m_BatchSimpleLightAttenuations);
			cmd.SetGlobalVector(LightConstantBuffer._AdditionalLightsCount, new Vector4(lightData.maxPerObjectAdditionalLightsCount, System.Math.Min(lights.Length, UniversalRenderPipeline.maxVisibleAdditionalLights), batchLightCount, 0f));
		}

		private int SetupPerObjectLightIndices(CullingResults cullResults, ref LightData lightData)
		{
			if (lightData.additionalLightsCount == 0)
				return 0;

			var visibleLights = lightData.visibleLights;
			var perObjectLightIndexMap = cullResults.GetLightIndexMap(Allocator.Temp);
			int globalDirectionalLightsCount = 0;
			int additionalLightsCount = 0;

			for (int i = 0; i < visibleLights.Length; ++i)
			{
				if (additionalLightsCount >= UniversalRenderPipeline.maxVisibleAdditionalLights)
					break;

				if (i == lightData.mainLightIndex || i == lightData.subLightIndex || i == lightData.customShadowLightIndex)
				{
					perObjectLightIndexMap[i] = -1;
					++globalDirectionalLightsCount;
				}
				else
				{
					perObjectLightIndexMap[i] -= globalDirectionalLightsCount;
					++additionalLightsCount;
				}
			}

			for (int i = globalDirectionalLightsCount + additionalLightsCount; i < perObjectLightIndexMap.Length; ++i)
				perObjectLightIndexMap[i] = -1;

			cullResults.SetLightIndexMap(perObjectLightIndexMap);

			if (additionalLightsCount > 0 && m_UseStructuredBuffer)
			{
				int lightAndReflectionProbeIndices = cullResults.lightAndReflectionProbeIndexCount;
				cullResults.FillLightAndReflectionProbeIndices(ShaderData.instance.GetLightIndicesBuffer(lightAndReflectionProbeIndices));
			}

			perObjectLightIndexMap.Dispose();
			return additionalLightsCount;
		}
	}
}
