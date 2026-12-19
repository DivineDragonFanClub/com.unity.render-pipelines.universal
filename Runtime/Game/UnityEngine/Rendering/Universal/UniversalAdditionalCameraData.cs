using UnityEngine.Scripting.APIUpdating;
using UnityEngine.Serialization;
using System;
using System.Collections.Generic;

namespace UnityEngine.Rendering.Universal
{
	[RequireComponent(typeof(Camera))]
	[MovedFrom("UnityEngine.Rendering.LWRP")]
	[ImageEffectAllowedInSceneView]
	[DisallowMultipleComponent]
	public class UniversalAdditionalCameraData : MonoBehaviour, ISerializationCallbackReceiver
	{
		[FormerlySerializedAs("renderShadows")]
		[SerializeField]
		private bool m_RenderShadows = true;
		[SerializeField]
		private CameraOverrideOption m_RequiresDepthTextureOption = CameraOverrideOption.UsePipelineSettings;
		[SerializeField]
		private CameraOverrideOption m_RequiresOpaqueTextureOption = CameraOverrideOption.UsePipelineSettings;
		[SerializeField]
		private CameraRenderType m_CameraType;
		[SerializeField]
		private List<Camera> m_Cameras = new List<Camera>();
		[SerializeField]
		private int m_RendererIndex = -1;
		[SerializeField]
		private LayerMask m_VolumeLayerMask = 1;
		[SerializeField]
		private Transform m_VolumeTrigger;
		[SerializeField]
		private bool m_RenderPostProcessing;
		[SerializeField]
		private AntialiasingMode m_Antialiasing;
		[SerializeField]
		private AntialiasingQuality m_AntialiasingQuality = AntialiasingQuality.High;
		[SerializeField]
		private bool m_StopNaN;
		[SerializeField]
		private bool m_Dithering;
		[SerializeField]
		private bool m_ClearDepth = true;
		[SerializeField]
		private bool m_AllowXRRendering = true;
		[SerializeField]
		private bool m_IsAutoReduction;
		[FormerlySerializedAs("requiresDepthTexture")]
		[SerializeField]
		private bool m_RequiresDepthTexture;
		[FormerlySerializedAs("requiresColorTexture")]
		[SerializeField]
		private bool m_RequiresColorTexture;
		[SerializeField]
		[HideInInspector]
		private float m_Version = 2f;
		private static UniversalAdditionalCameraData s_DefaultAdditionalCameraData = null;
		private CustomCameraRenderingFlag m_CustomRenderingFlag;
		public float version
		{
			get
			{
				return m_Version;
			}
		}

		internal static UniversalAdditionalCameraData defaultAdditionalCameraData
		{
			get
			{
				if (s_DefaultAdditionalCameraData == null)
					s_DefaultAdditionalCameraData = new UniversalAdditionalCameraData();
				return s_DefaultAdditionalCameraData;
			}
		}

		public bool renderShadows
		{
			get
			{
				return m_RenderShadows;
			}

			set
			{
				m_RenderShadows = value;
			}
		}

		public CameraOverrideOption requiresDepthOption
		{
			get
			{
				return m_RequiresDepthTextureOption;
			}

			set
			{
				m_RequiresDepthTextureOption = value;
			}
		}

		public CameraOverrideOption requiresColorOption
		{
			get
			{
				return m_RequiresOpaqueTextureOption;
			}

			set
			{
				m_RequiresOpaqueTextureOption = value;
			}
		}

		public CameraRenderType renderType
		{
			get
			{
				return m_CameraType;
			}

			set
			{
				m_CameraType = value;
			}
		}

		public List<Camera> cameraStack
		{
			get
			{
				if (renderType != CameraRenderType.Base)
				{
					var camera = gameObject.GetComponent<Camera>();
					Debug.LogWarning(string.Format("{0}: This camera is of {1} type. Only Base cameras can have a camera stack.", camera.name, renderType));
					return null;
				}

				if (scriptableRenderer.supportedRenderingFeatures.cameraStacking == false)
				{
					var camera = gameObject.GetComponent<Camera>();
					Debug.LogWarning(string.Format("{0}: This camera has a ScriptableRenderer that doesn't support camera stacking. Camera stack is null.", camera.name));
					return null;
				}

				return m_Cameras;
			}
		}

		public bool clearDepth
		{
			get
			{
				return m_ClearDepth;
			}
		}

		public bool requiresDepthTexture
		{
			get
			{
				if (m_RequiresDepthTextureOption == CameraOverrideOption.UsePipelineSettings)
				{
					return UniversalRenderPipeline.asset.supportsCameraDepthTexture;
				}
				else
				{
					return m_RequiresDepthTextureOption == CameraOverrideOption.On;
				}
			}

			set
			{
				m_RequiresDepthTextureOption = (value) ? CameraOverrideOption.On : CameraOverrideOption.Off;
			}
		}

		public bool requiresColorTexture
		{
			get
			{
				if (m_RequiresOpaqueTextureOption == CameraOverrideOption.UsePipelineSettings)
				{
					return UniversalRenderPipeline.asset.supportsCameraOpaqueTexture;
				}
				else
				{
					return m_RequiresOpaqueTextureOption == CameraOverrideOption.On;
				}
			}

			set
			{
				m_RequiresOpaqueTextureOption = (value) ? CameraOverrideOption.On : CameraOverrideOption.Off;
			}
		}

		public ScriptableRenderer scriptableRenderer
		{
			get
			{
				if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset)
					return asset.GetRenderer(m_RendererIndex);
				return null;
			}
		}

		public LayerMask volumeLayerMask
		{
			get
			{
				return m_VolumeLayerMask;
			}

			set
			{
				m_VolumeLayerMask = value;
			}
		}

		public Transform volumeTrigger
		{
			get
			{
				return m_VolumeTrigger;
			}

			set
			{
				m_VolumeTrigger = value;
			}
		}

		public bool renderPostProcessing
		{
			get
			{
				return m_RenderPostProcessing;
			}

			set
			{
				m_RenderPostProcessing = value;
			}
		}

		public AntialiasingMode antialiasing
		{
			get
			{
				return m_Antialiasing;
			}

			set
			{
				m_Antialiasing = value;
			}
		}

		public AntialiasingQuality antialiasingQuality
		{
			get
			{
				return m_AntialiasingQuality;
			}

			set
			{
				m_AntialiasingQuality = value;
			}
		}

		public bool stopNaN
		{
			get
			{
				return m_StopNaN;
			}

			set
			{
				m_StopNaN = value;
			}
		}

		public bool dithering
		{
			get
			{
				return m_Dithering;
			}

			set
			{
				m_Dithering = value;
			}
		}

		public bool allowXRRendering
		{
			get
			{
				return m_AllowXRRendering;
			}

			set
			{
				m_AllowXRRendering = value;
			}
		}

		public bool isAutoReduction
		{
			get
			{
				return m_IsAutoReduction;
			}

			set
			{
				m_IsAutoReduction = value;
			}
		}

		public bool customFlagRenderingMaster
		{
			get
			{
				return m_CustomRenderingFlag == CustomCameraRenderingFlag.Default;
			}

			set
			{
				m_CustomRenderingFlag = value ? CustomCameraRenderingFlag.Default : CustomCameraRenderingFlag.SkipRendering;
			}
		}

		public CustomCameraRenderingFlag customRenderingFlag
		{
			get
			{
				return m_CustomRenderingFlag;
			}

			set
			{
				m_CustomRenderingFlag = value;
			}
		}

		internal void UpdateCameraStack()
		{
			int prev = m_Cameras.Count;
			m_Cameras.RemoveAll(cam => cam == null);
			int curr = m_Cameras.Count;
			int removedCamsCount = prev - curr;
			if (removedCamsCount != 0)
			{
				Debug.LogWarning(name + ": " + removedCamsCount + " camera overlay" + (removedCamsCount > 1 ? "s" : "") + " no longer exists and will be removed from the camera stack.");
			}
		}

		public void SetRenderer(int index)
		{
			m_RendererIndex = index;
		}

		public void OnBeforeSerialize()
		{
		}

		public void OnAfterDeserialize()
		{
			if (version <= 1)
			{
				m_RequiresDepthTextureOption = (m_RequiresDepthTexture) ? CameraOverrideOption.On : CameraOverrideOption.Off;
				m_RequiresOpaqueTextureOption = (m_RequiresColorTexture) ? CameraOverrideOption.On : CameraOverrideOption.Off;
			}
		}

		public void OnDrawGizmos()
		{
			string path = "Packages/com.unity.render-pipelines.universal/Editor/Gizmos/";
			string gizmoName = "";
			Color tint = Color.white;
			if (m_CameraType == CameraRenderType.Base)
			{
				gizmoName = $"{path}Camera_Base.png";
			}
			else if (m_CameraType == CameraRenderType.Overlay)
			{
				gizmoName = $"{path}Camera_Overlay.png";
			}

			if (!string.IsNullOrEmpty(gizmoName))
			{
				Gizmos.DrawIcon(transform.position, gizmoName, true, tint);
			}

			if (m_RenderPostProcessing)
			{
				Gizmos.DrawIcon(transform.position, $"{path}Camera_PostProcessing.png", true, tint);
			}
		}

		public UniversalAdditionalCameraData()
		{
		}
	}
}
