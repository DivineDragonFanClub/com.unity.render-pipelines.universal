namespace UnityEngine.Rendering.Universal.Internal
{
	public class FinalBlitPass : ScriptableRenderPass
	{
		private RenderTargetHandle m_Source;
		private Material m_BlitMaterial;
		private Vector4 m_CustomFinalMonoColor = Vector4.zero;
		private static readonly int s_CustomFinalMonoColorProp = Shader.PropertyToID("_CustomFinalMonoColor");
		public void SetCustomFinalMonoColorToResult(Color color, float ratio)
		{
			Color linearColor = color.linear;
			Vector4 linear = linearColor;
			m_CustomFinalMonoColor.x = linear.x;
			m_CustomFinalMonoColor.y = linear.y;
			m_CustomFinalMonoColor.z = linear.z;
			m_CustomFinalMonoColor.w = ratio;
		}

		public FinalBlitPass(RenderPassEvent evt, Material blitMaterial)
		{
			profilingSampler = new ProfilingSampler(nameof(FinalBlitPass));
			m_BlitMaterial = blitMaterial;
			renderPassEvent = evt;
		}

		public void Setup(RenderTextureDescriptor baseDescriptor, RenderTargetHandle colorHandle)
		{
			m_Source = colorHandle;
		}

		public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
		{
											if (m_BlitMaterial == null)
											{
												Debug.LogErrorFormat("Missing {0}. {1} render pass will not execute. Check for missing reference in the renderer resources.", m_BlitMaterial, GetType().Name);
												return;
											}

											ref CameraData cameraData = ref renderingData.cameraData;
											RenderTargetIdentifier cameraTarget = (cameraData.targetTexture != null) ? new RenderTargetIdentifier(cameraData.targetTexture) : BuiltinRenderTextureType.CameraTarget;

											bool isSceneViewCamera = cameraData.isSceneViewCamera;
											CommandBuffer cmd = CommandBufferPool.Get();
											using (new ProfilingScope(cmd, ProfilingSampler.Get(URPProfileId.FinalBlit)))
											{

												CoreUtils.SetKeyword(cmd, ShaderKeywordStrings.LinearToSRGBConversion,
													cameraData.requireSrgbConversion);

												cmd.SetGlobalTexture(ShaderPropertyId.sourceTex, m_Source.Identifier());
			if (m_BlitMaterial != null)
			{
				m_BlitMaterial.SetVector(s_CustomFinalMonoColorProp, m_CustomFinalMonoColor);
			}

												if (cameraData.xr.enabled)
												{
													int depthSlice = cameraData.xr.singlePassEnabled ? -1 : cameraData.xr.GetTextureArraySlice();
													cameraTarget =
														new RenderTargetIdentifier(cameraData.xr.renderTarget, 0, CubemapFace.Unknown, depthSlice);

													CoreUtils.SetRenderTarget(
														cmd,
														cameraTarget,
														RenderBufferLoadAction.Load,
														RenderBufferStoreAction.Store,
														ClearFlag.None,
														Color.black);

													cmd.SetViewport(cameraData.pixelRect);

													bool yflip = !cameraData.xr.renderTargetIsRenderTexture && SystemInfo.graphicsUVStartsAtTop;
													Vector4 scaleBias = yflip ? new Vector4(1, -1, 0, 1) : new Vector4(1, 1, 0, 0);
													cmd.SetGlobalVector(ShaderPropertyId.scaleBias, scaleBias);

													cmd.DrawProcedural(Matrix4x4.identity, m_BlitMaterial, 0, MeshTopology.Quads, 4);
												}
												else
												if (isSceneViewCamera || cameraData.isDefaultViewport)
												{
													cmd.SetRenderTarget(BuiltinRenderTextureType.CameraTarget,
														RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store,
														RenderBufferLoadAction.DontCare, RenderBufferStoreAction.DontCare);
													cmd.Blit(m_Source.Identifier(), cameraTarget, m_BlitMaterial, 0);
												}
												else
												{
													CoreUtils.SetRenderTarget(
														cmd,
														cameraTarget,
														RenderBufferLoadAction.Load,
														RenderBufferStoreAction.Store,
														ClearFlag.None,
														Color.black);

													Camera camera = cameraData.camera;
													cmd.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.identity);
													cmd.SetViewport(cameraData.pixelRect);
													cmd.DrawMesh(RenderingUtils.fullscreenMesh, Matrix4x4.identity, m_BlitMaterial, 0, 0);
													cmd.SetViewProjectionMatrices(camera.worldToCameraMatrix, camera.projectionMatrix);
												}
											}

											context.ExecuteCommandBuffer(cmd);
											CommandBufferPool.Release(cmd);
		}
	}
}
