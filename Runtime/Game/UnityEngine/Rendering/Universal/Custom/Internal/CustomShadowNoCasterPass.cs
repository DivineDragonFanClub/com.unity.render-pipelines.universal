namespace UnityEngine.Rendering.Universal.Custom.Internal
{
	public sealed class CustomShadowNoCasterPass : ScriptableRenderPass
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
		private const int k_ShadowmapWidth = 8;
		private const int k_ShadowmapHeight = 8;
		private RenderTargetHandle m_CustomShadowmap;
		private RenderTexture m_CustomShadowmapTexture;
		private Matrix4x4[] m_CustomShadowMatrices;
		private const string m_ProfilerTag = "Render Custom Shadowmap";
		private ProfilingSampler m_ProfilingSampler = new ProfilingSampler(m_ProfilerTag);
		public CustomShadowNoCasterPass(RenderPassEvent evt)
		{
			renderPassEvent = evt;
			m_CustomShadowMatrices = new Matrix4x4[k_MaxCascades];
			CustomShadowConstantBuffer._WorldToShadow = Shader.PropertyToID("_CustomShadowLightWorldToShadow");
			CustomShadowConstantBuffer._ShadowParams = Shader.PropertyToID("_CustomShadowParams");
			CustomShadowConstantBuffer._ShadowOffset0 = Shader.PropertyToID("_CustomShadowOffset0");
			CustomShadowConstantBuffer._ShadowOffset1 = Shader.PropertyToID("_CustomShadowOffset1");
			CustomShadowConstantBuffer._ShadowOffset2 = Shader.PropertyToID("_CustomShadowOffset2");
			CustomShadowConstantBuffer._ShadowOffset3 = Shader.PropertyToID("_CustomShadowOffset3");
			CustomShadowConstantBuffer._ShadowmapSize = Shader.PropertyToID("_CustomShadowmapSize");
			m_CustomShadowmap.Init("_CustomShadowmapTexture");
		}

		public override void Configure(CommandBuffer cmd, RenderTextureDescriptor cameraTextureDescriptor)
		{
			m_CustomShadowmapTexture = ShadowUtils.GetTemporaryShadowTexture(k_ShadowmapWidth, k_ShadowmapHeight, k_ShadowmapBufferBits);
			ConfigureTarget(new RenderTargetIdentifier(m_CustomShadowmapTexture));
			ConfigureClear(ClearFlag.All, Color.white);
		}

		public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
		{
			int shadowLightIndex = renderingData.lightData.customShadowLightIndex;
			if (shadowLightIndex == -1)
			{
				return;
			}

			VisibleLight shadowLight = renderingData.lightData.visibleLights[shadowLightIndex];
			CommandBuffer cmd = CommandBufferPool.Get();
			using (new ProfilingScope(cmd, m_ProfilingSampler))
			{
				Light light = shadowLight.light;
				m_CustomShadowMatrices[0] = Matrix4x4.identity;
				float invShadowAtlasWidth = 1.0f / k_ShadowmapWidth;
				float invShadowAtlasHeight = 1.0f / k_ShadowmapHeight;
				float invHalfShadowAtlasWidth = 0.5f * invShadowAtlasWidth;
				float invHalfShadowAtlasHeight = 0.5f * invShadowAtlasHeight;
				cmd.SetGlobalTexture(m_CustomShadowmap.id, m_CustomShadowmapTexture);
				cmd.SetGlobalMatrixArray(CustomShadowConstantBuffer._WorldToShadow, m_CustomShadowMatrices);
				cmd.SetGlobalVector(CustomShadowConstantBuffer._ShadowParams, new Vector4(light.shadowStrength, 1.0f, 0.0f, 0.0f));
				cmd.SetGlobalVector(CustomShadowConstantBuffer._ShadowOffset0, new Vector4(-invHalfShadowAtlasWidth, -invHalfShadowAtlasHeight, 0.0f, 0.0f));
				cmd.SetGlobalVector(CustomShadowConstantBuffer._ShadowOffset1, new Vector4(invHalfShadowAtlasWidth, -invHalfShadowAtlasHeight, 0.0f, 0.0f));
				cmd.SetGlobalVector(CustomShadowConstantBuffer._ShadowOffset2, new Vector4(-invHalfShadowAtlasWidth, invHalfShadowAtlasHeight, 0.0f, 0.0f));
				cmd.SetGlobalVector(CustomShadowConstantBuffer._ShadowOffset3, new Vector4(invHalfShadowAtlasWidth, invHalfShadowAtlasHeight, 0.0f, 0.0f));
				cmd.SetGlobalVector(CustomShadowConstantBuffer._ShadowmapSize, new Vector4(invShadowAtlasWidth, invShadowAtlasHeight, k_ShadowmapWidth, k_ShadowmapHeight));
			}

			context.ExecuteCommandBuffer(cmd);
			CommandBufferPool.Release(cmd);
		}

		public override void OnCameraCleanup(CommandBuffer cmd)
		{
			if (cmd == null)
				throw new System.ArgumentNullException("cmd");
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
		}
	}
}
