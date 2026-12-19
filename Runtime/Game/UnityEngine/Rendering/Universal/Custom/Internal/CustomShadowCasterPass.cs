using System;
using UnityEngine.Rendering;

namespace UnityEngine.Rendering.Universal.Custom.Internal
{
	public sealed class CustomShadowCasterPass : ScriptableRenderPass
	{
		private static class CustomShadowConstantBuffer
		{
			public static int _WorldToShadow;
			public static int _ShadowParams;
			public static int _ShadowOffset0;
			public static int _ShadowOffset1;
			public static int _ShadowOffset2;
			public static int _ShadowOffset3;
			public static int _ShadowmapSize;
		}

		private const int k_MaxCascades = 1;
		private const int k_ShadowmapBufferBits = 16;
		private float m_MaxShadowDistanceSq;
		private int m_ShadowmapWidth;
		private int m_ShadowmapHeight;
		private int m_ShadowCasterCascadesCount;
		private bool m_SupportsBoxFilterForShadows;
		private RenderTargetHandle m_CustomShadowmap;
		private RenderTexture m_CustomShadowmapTexture;
		private Matrix4x4[] m_CustomShadowMatrices;
		private ShadowSliceData[] m_CascadeSlices;
		private Vector4[] m_CascadeSplitDistances;
		private const string m_ProfilerTag = "Render Custom Shadowmap";
		private ProfilingSampler m_ProfilingSampler = new ProfilingSampler("Render Custom Shadowmap");
		public CustomShadowCasterPass(RenderPassEvent evt)
		{
			renderPassEvent = evt;
			m_CustomShadowMatrices = new Matrix4x4[k_MaxCascades];
			m_CascadeSlices = new ShadowSliceData[k_MaxCascades];
			m_CascadeSplitDistances = new Vector4[k_MaxCascades];
			CustomShadowConstantBuffer._WorldToShadow = Shader.PropertyToID("_CustomShadowLightWorldToShadow");
			CustomShadowConstantBuffer._ShadowParams = Shader.PropertyToID("_CustomShadowParams");
			CustomShadowConstantBuffer._ShadowOffset0 = Shader.PropertyToID("_CustomShadowOffset0");
			CustomShadowConstantBuffer._ShadowOffset1 = Shader.PropertyToID("_CustomShadowOffset1");
			CustomShadowConstantBuffer._ShadowOffset2 = Shader.PropertyToID("_CustomShadowOffset2");
			CustomShadowConstantBuffer._ShadowOffset3 = Shader.PropertyToID("_CustomShadowOffset3");
			CustomShadowConstantBuffer._ShadowmapSize = Shader.PropertyToID("_CustomShadowmapSize");
			m_CustomShadowmap.Init("_CustomShadowmapTexture");
			m_SupportsBoxFilterForShadows = true;
		}

		public bool Setup(ref RenderingData renderingData)
		{
			if (!renderingData.shadowData.supportsMainLightShadows)
				return false;

			Clear();
			int shadowLightIndex = renderingData.lightData.customShadowLightIndex;
			if (shadowLightIndex == -1)
				return false;

			VisibleLight shadowLight = renderingData.lightData.visibleLights[shadowLightIndex];
			Light light = shadowLight.light;
			if (light.shadows == LightShadows.None)
				return false;

			if (shadowLight.lightType != LightType.Directional)
				Debug.LogWarning("Only directional lights are supported as main light.");

			Bounds bounds;
			if (!renderingData.cullResults.GetShadowCasterBounds(shadowLightIndex, out bounds))
				return false;

			m_ShadowCasterCascadesCount = 1;
			int tileResolution = ShadowUtils.GetMaxTileResolutionInAtlas(renderingData.shadowData.mainLightShadowmapWidth, renderingData.shadowData.mainLightShadowmapHeight, 1);
			m_ShadowmapWidth = renderingData.shadowData.mainLightShadowmapWidth;
			m_ShadowmapHeight = renderingData.shadowData.mainLightShadowmapHeight >> (m_ShadowCasterCascadesCount == 2 ? 1 : 0);
			for (int i = 0; i < m_ShadowCasterCascadesCount; ++i)
			{
				bool success = ShadowUtils.ExtractDirectionalLightMatrix_NoCascade(ref renderingData.cullResults, ref renderingData.shadowData, shadowLightIndex, m_ShadowmapWidth, m_ShadowmapHeight, tileResolution, light.shadowNearPlane, out m_CascadeSplitDistances[i], out m_CascadeSlices[i], out m_CascadeSlices[i].viewMatrix, out m_CascadeSlices[i].projectionMatrix);
				if (!success)
					return false;
			}

			m_MaxShadowDistanceSq = renderingData.cameraData.maxShadowDistance * renderingData.cameraData.maxShadowDistance;
			return true;
		}

		public override void Configure(CommandBuffer cmd, RenderTextureDescriptor cameraTextureDescriptor)
		{
			m_CustomShadowmapTexture = ShadowUtils.GetTemporaryShadowTexture(m_ShadowmapWidth, m_ShadowmapHeight, k_ShadowmapBufferBits);
			ConfigureTarget(new RenderTargetIdentifier(m_CustomShadowmapTexture));
			ConfigureClear(ClearFlag.Color | ClearFlag.Depth, Color.white);
		}

		public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
		{
			RenderShadowmap(ref context, ref renderingData.cullResults, ref renderingData.lightData, ref renderingData.shadowData);
		}

		public override void OnCameraCleanup(CommandBuffer cmd)
		{
			if (cmd == null)
			{
				throw new ArgumentNullException("cmd");
			}

			if (m_CustomShadowmapTexture)
			{
				RenderTexture.ReleaseTemporary(m_CustomShadowmapTexture);
				m_CustomShadowmapTexture = null;
			}
		}

		private void Clear()
		{
			m_CustomShadowmapTexture = null;
			for (int i = 0; i < m_CustomShadowMatrices.Length; ++i)
				m_CustomShadowMatrices[i] = Matrix4x4.identity;
			for (int i = 0; i < m_CascadeSplitDistances.Length; ++i)
				m_CascadeSplitDistances[i] = new Vector4(0.0f, 0.0f, 0.0f, 0.0f);
			for (int i = 0; i < m_CascadeSlices.Length; ++i)
				m_CascadeSlices[i].Clear();
		}

		private void RenderShadowmap(ref ScriptableRenderContext context, ref CullingResults cullResults, ref LightData lightData, ref ShadowData shadowData)
		{
			int shadowLightIndex = lightData.customShadowLightIndex;
			if (shadowLightIndex == -1)
				return;
			VisibleLight shadowLight = lightData.visibleLights[shadowLightIndex];
			CommandBuffer cmd = CommandBufferPool.Get();
			using (new ProfilingScope(cmd, m_ProfilingSampler))
			{
				var settings = new ShadowDrawingSettings(cullResults, shadowLightIndex);
				for (int cascadeIndex = 0; cascadeIndex < m_ShadowCasterCascadesCount; ++cascadeIndex)
				{
					var splitData = settings.splitData;
					splitData.cullingSphere = m_CascadeSplitDistances[cascadeIndex];
					settings.splitData = splitData;
					Vector4 shadowBias = ShadowUtils.GetShadowBias(ref shadowLight, shadowLightIndex, ref shadowData, m_CascadeSlices[cascadeIndex].projectionMatrix, m_CascadeSlices[cascadeIndex].resolution);
					ShadowUtils.SetupShadowCasterConstantBuffer(cmd, ref shadowLight, shadowBias);
					ShadowUtils.RenderShadowSlice(cmd, ref context, ref m_CascadeSlices[cascadeIndex], ref settings, m_CascadeSlices[cascadeIndex].projectionMatrix, m_CascadeSlices[cascadeIndex].viewMatrix);
				}

				bool softShadows = shadowLight.light.shadows == LightShadows.Soft && shadowData.supportsSoftShadows;
				CoreUtils.SetKeyword(cmd, ShaderKeywordStrings.CustomShadows, true);
				SetupCustomShadowReceiverConstants(cmd, shadowLight, true);
			}

			context.ExecuteCommandBuffer(cmd);
			CommandBufferPool.Release(cmd);
		}

		private void SetupCustomShadowReceiverConstants(CommandBuffer cmd, VisibleLight shadowLight, bool softShadows)
		{
			Light light = shadowLight.light;
			for (int i = 0; i < m_ShadowCasterCascadesCount; ++i)
				m_CustomShadowMatrices[i] = m_CascadeSlices[i].shadowTransform;
			float softShadowsProp = softShadows ? 1.0f : 0.0f;
			float maxShadowDistanceSq = m_MaxShadowDistanceSq;
			int shadowmapWidth = m_ShadowmapWidth;
			int shadowmapHeight = m_ShadowmapHeight;
			float fadeScale = 1.0f / (maxShadowDistanceSq - maxShadowDistanceSq * 0.9f);
			cmd.SetGlobalTexture(m_CustomShadowmap.id, m_CustomShadowmapTexture);
			cmd.SetGlobalMatrixArray(CustomShadowConstantBuffer._WorldToShadow, m_CustomShadowMatrices);
			cmd.SetGlobalVector(CustomShadowConstantBuffer._ShadowParams, new Vector4(light.shadowStrength, softShadowsProp, fadeScale, fadeScale * maxShadowDistanceSq * -0.9f));
			if (softShadows)
			{
				float invShadowmapWidth = 1.0f / shadowmapWidth;
				float invShadowmapHeight = 1.0f / shadowmapHeight;
				if (m_SupportsBoxFilterForShadows)
				{
					float invHalfWidth = invShadowmapWidth * 0.5f;
					float invHalfHeight = invShadowmapHeight * 0.5f;
					cmd.SetGlobalVector(CustomShadowConstantBuffer._ShadowOffset0, new Vector4(-invHalfWidth, -invHalfHeight, 0.0f, 0.0f));
					cmd.SetGlobalVector(CustomShadowConstantBuffer._ShadowOffset1, new Vector4(invHalfWidth, -invHalfHeight, 0.0f, 0.0f));
					cmd.SetGlobalVector(CustomShadowConstantBuffer._ShadowOffset2, new Vector4(-invHalfWidth, invHalfHeight, 0.0f, 0.0f));
					cmd.SetGlobalVector(CustomShadowConstantBuffer._ShadowOffset3, new Vector4(invHalfWidth, invHalfHeight, 0.0f, 0.0f));
				}

				cmd.SetGlobalVector(CustomShadowConstantBuffer._ShadowmapSize, new Vector4(invShadowmapWidth, invShadowmapHeight, m_ShadowmapWidth, m_ShadowmapHeight));
			}
		}
	}
}
