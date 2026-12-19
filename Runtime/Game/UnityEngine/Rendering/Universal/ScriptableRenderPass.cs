using UnityEngine.Scripting.APIUpdating;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace UnityEngine.Rendering.Universal
{
	[MovedFrom("UnityEngine.Rendering.LWRP")]
	public abstract class ScriptableRenderPass
	{
		public RenderPassEvent renderPassEvent { get; set; }
		protected internal ProfilingSampler profilingSampler { get; set; }
		internal bool overrideCameraTarget { get; set; }
		internal bool isBlitRenderPass { get; set; }

		private RenderTargetIdentifier[] m_ColorAttachments = new RenderTargetIdentifier[]{BuiltinRenderTextureType.CameraTarget};
		private RenderTargetIdentifier m_DepthAttachment = BuiltinRenderTextureType.CameraTarget;
		private ScriptableRenderPassInput m_Input;
		private ClearFlag m_ClearFlag;
		private Color m_ClearColor = Color.black;
		public RenderTargetIdentifier[] colorAttachments
		{
			get
			{
				return m_ColorAttachments;
			}
		}

		public RenderTargetIdentifier colorAttachment
		{
			get
			{
				return m_ColorAttachments[0];
			}
		}

		public RenderTargetIdentifier depthAttachment
		{
			get
			{
				return m_DepthAttachment;
			}
		}

		public ScriptableRenderPassInput input
		{
			get
			{
				return m_Input;
			}
		}

		public ClearFlag clearFlag
		{
			get
			{
				return m_ClearFlag;
			}
		}

		public Color clearColor
		{
			get
			{
				return m_ClearColor;
			}
		}

		public virtual void FrameCleanup(CommandBuffer cmd)
		{
			OnCameraCleanup(cmd);
		}

		public ScriptableRenderPass()
		{
			renderPassEvent = RenderPassEvent.AfterRenderingOpaques;
			m_ColorAttachments = new RenderTargetIdentifier[]
			{
				BuiltinRenderTextureType.CameraTarget,
				0, 0, 0, 0, 0, 0, 0
			};
			m_DepthAttachment = BuiltinRenderTextureType.CameraTarget;
			m_ClearFlag = ClearFlag.None;
			m_ClearColor = Color.black;
			overrideCameraTarget = false;
			isBlitRenderPass = false;
			profilingSampler = new ProfilingSampler(nameof(ScriptableRenderPass));
		}

		public void ConfigureInput(ScriptableRenderPassInput passInput)
		{
			m_Input = passInput;
		}

		public void ConfigureTarget(RenderTargetIdentifier colorAttachment, RenderTargetIdentifier depthAttachment)
		{
			m_DepthAttachment = depthAttachment;
			ConfigureTarget(colorAttachment);
		}

		public void ConfigureTarget(RenderTargetIdentifier[] colorAttachments, RenderTargetIdentifier depthAttachment)
		{
			overrideCameraTarget = true;

			uint nonNullColorBuffers = (uint)(colorAttachments != null ? 1 : 0);
			if( nonNullColorBuffers > SystemInfo.supportedRenderTargetCount)
				Debug.LogError("Trying to set " + nonNullColorBuffers + " renderTargets, which is more than the maximum supported:" + SystemInfo.supportedRenderTargetCount);

			m_ColorAttachments = colorAttachments;
			m_DepthAttachment = depthAttachment;
		}

		public void ConfigureTarget(RenderTargetIdentifier colorAttachment)
		{
			overrideCameraTarget = true;
			m_ColorAttachments[0] = colorAttachment;
			for (int i = 1; i < m_ColorAttachments.Length; ++i)
				m_ColorAttachments[i] = 0;
		}

		public void ConfigureTarget(RenderTargetIdentifier[] colorAttachments)
		{
			ConfigureTarget(colorAttachments, BuiltinRenderTextureType.CameraTarget);
		}

		public void ConfigureClear(ClearFlag clearFlag, Color clearColor)
		{
			m_ClearFlag = clearFlag;
			m_ClearColor = clearColor;
		}

		public virtual void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
		{
		}

		public virtual void Configure(CommandBuffer cmd, RenderTextureDescriptor cameraTextureDescriptor)
		{
		}

		public virtual void OnCameraCleanup(CommandBuffer cmd)
		{
		}

		public virtual void OnFinishCameraStackRendering(CommandBuffer cmd)
		{
		}

		public abstract void Execute(ScriptableRenderContext context, ref RenderingData renderingData);
		public void Blit(CommandBuffer cmd, RenderTargetIdentifier source, RenderTargetIdentifier destination, [Optional] Material material, int passIndex = 0)
		{
			ScriptableRenderer.SetRenderTarget(cmd, destination, BuiltinRenderTextureType.CameraTarget, clearFlag, clearColor);
			cmd.Blit(source, destination, material, passIndex);
		}

		public DrawingSettings CreateDrawingSettings(ShaderTagId shaderTagId, ref RenderingData renderingData, SortingCriteria sortingCriteria)
		{
			Camera camera = renderingData.cameraData.camera;
			SortingSettings sortingSettings = new SortingSettings(camera) { criteria = sortingCriteria };
			DrawingSettings settings = new DrawingSettings(shaderTagId, sortingSettings)
			{
				perObjectData = renderingData.perObjectData,
				mainLightIndex = renderingData.lightData.mainLightIndex,
				enableDynamicBatching = renderingData.supportsDynamicBatching,

				enableInstancing = camera.cameraType == CameraType.Preview ? false : true,
			};
			return settings;
		}

		public DrawingSettings CreateDrawingSettings(List<ShaderTagId> shaderTagIdList, ref RenderingData renderingData, SortingCriteria sortingCriteria)
		{
			if (shaderTagIdList == null || shaderTagIdList.Count == 0)
			{
				Debug.LogWarning("ShaderTagId list is invalid. DrawingSettings is created with default pipeline ShaderTagId");
				return CreateDrawingSettings(new ShaderTagId("UniversalPipeline"), ref renderingData, sortingCriteria);
			}

			DrawingSettings settings = CreateDrawingSettings(shaderTagIdList[0], ref renderingData, sortingCriteria);
			for (int i = 1; i < shaderTagIdList.Count; ++i)
				settings.SetShaderPassName(i, shaderTagIdList[i]);
			return settings;
		}

		public static bool operator <(ScriptableRenderPass lhs, ScriptableRenderPass rhs)
		{
			return lhs.renderPassEvent < rhs.renderPassEvent;
		}

		public static bool operator>(ScriptableRenderPass lhs, ScriptableRenderPass rhs)
		{
			return lhs.renderPassEvent > rhs.renderPassEvent;
		}
	}
}
