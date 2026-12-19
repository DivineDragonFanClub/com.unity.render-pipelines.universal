namespace UnityEngine.Rendering.Universal.Custom.Internal
{
	public sealed class CustomLightOcclusionPass : ScriptableRenderPass
	{
		private static class ShaderConstants
		{
			public static readonly int _MatrixVP = Shader.PropertyToID("_MatrixVP");
			public static readonly int _CameraPositionWS = Shader.PropertyToID("_CameraPositionWS");
			public static readonly int _LightAxisX = Shader.PropertyToID("_LightAxisX");
			public static readonly int _LightAxisY = Shader.PropertyToID("_LightAxisY");
			public static readonly int _LightAxisZ = Shader.PropertyToID("_LightAxisZ");
		}

		private const string k_ProfilerTag = "Custom Light Occlusion";
		private readonly Material m_Material;
		private RenderTargetHandle m_Result;
		private bool m_DepthTextureEnabled;
		public CustomLightOcclusionPass(RenderPassEvent evt, Material material)
		{
			m_Material = material;
			renderPassEvent = evt;
			overrideCameraTarget = true;
			m_Result.Init("_CustomLightOcclusion");
		}

		public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
		{
			CommandBuffer cmd = CommandBufferPool.Get();
			cmd.GetTemporaryRT(m_Result.id, 4, 4, 0, FilterMode.Bilinear, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
			if (!m_DepthTextureEnabled || renderingData.lightData.mainLightIndex == -1)
			{
				cmd.SetRenderTarget(m_Result.id);
				cmd.ClearRenderTarget(false, true, Color.white);
			}
			else
			{
				ref CameraData cameraData = ref renderingData.cameraData;
				Matrix4x4 viewMatrix = cameraData.xr.enabled ? cameraData.xr.GetViewMatrix() : cameraData.GetViewMatrix();
				Matrix4x4 projectionMatrix = cameraData.xr.enabled ? cameraData.xr.GetProjMatrix() : cameraData.GetProjectionMatrix();
				projectionMatrix = GL.GetGPUProjectionMatrix(projectionMatrix, cameraData.IsCameraProjectionMatrixFlipped());
				cmd.SetGlobalMatrix(ShaderConstants._MatrixVP, projectionMatrix * viewMatrix);
				cmd.SetGlobalVector(ShaderConstants._CameraPositionWS, viewMatrix.inverse.GetColumn(3));
				VisibleLight mainLight = renderingData.lightData.visibleLights[renderingData.lightData.mainLightIndex];
				Vector4 axisX = mainLight.localToWorldMatrix.GetColumn(0);
				cmd.SetGlobalVector(ShaderConstants._LightAxisX, new Vector4(-axisX.x, -axisX.y, -axisX.z, -axisX.w));
				Vector4 axisY = mainLight.localToWorldMatrix.GetColumn(1);
				cmd.SetGlobalVector(ShaderConstants._LightAxisY, new Vector4(-axisY.x, -axisY.y, -axisY.z, -axisY.w));
				Vector4 axisZ = mainLight.localToWorldMatrix.GetColumn(2);
				cmd.SetGlobalVector(ShaderConstants._LightAxisZ, new Vector4(-axisZ.x, -axisZ.y, -axisZ.z, -axisZ.w));
				Blit(cmd, m_Result.id, m_Result.id, m_Material, 0);
			}

			cmd.SetGlobalTexture(m_Result.id, m_Result.Identifier());
			context.ExecuteCommandBuffer(cmd);
			CommandBufferPool.Release(cmd);
		}

		public override void OnCameraCleanup(CommandBuffer cmd)
		{
			cmd.ReleaseTemporaryRT(m_Result.id);
		}

		public void SetDepthTextureEnabled(bool flag)
		{
			m_DepthTextureEnabled = flag;
		}
	}
}
