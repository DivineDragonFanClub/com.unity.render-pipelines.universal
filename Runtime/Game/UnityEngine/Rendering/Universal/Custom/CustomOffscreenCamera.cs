namespace UnityEngine.Rendering.Universal.Custom
{
	public sealed class CustomOffscreenCamera : MonoBehaviour
	{
		[SerializeField]
		private VolumeProfile m_PPVolumeProfile;
		private Camera m_Camera;
		private UniversalAdditionalCameraData m_AdditionalCameraData;
		public VolumeProfile profile
		{
			get
			{
				return m_PPVolumeProfile;
			}
		}

		private void OnEnable()
		{
			if (m_Camera == null)
			{
				m_Camera = GetComponent<Camera>();
				if (m_Camera == null)
					return;
				m_Camera.enabled = false;
				m_Camera.TryGetComponent<UniversalAdditionalCameraData>(out m_AdditionalCameraData);
			}

			UniversalRenderPipeline.customBeginFrameRendering += CustomBeginFrameRendering;
		}

		private void OnDisable()
		{
			UniversalRenderPipeline.customBeginFrameRendering -= CustomBeginFrameRendering;
		}

		private void CustomBeginFrameRendering(ScriptableRenderContext context, Camera[] cameras)
		{
			if (m_Camera == null)
				return;
			for (int i = 0; i < cameras.Length; i++)
			{
				if (cameras[i].cameraType == CameraType.Preview)
					return;
				if (cameras[i].cameraType == CameraType.Reflection)
					return;
			}

			if (m_AdditionalCameraData != null && m_AdditionalCameraData.renderPostProcessing)
			{
				if (m_PPVolumeProfile != null)
					VolumeManager.instance.UpdateByVolumeProfile(m_PPVolumeProfile);
				else
					VolumeManager.instance.Update(m_Camera.transform, m_AdditionalCameraData.volumeLayerMask);
			}

			UniversalRenderPipeline.RenderSingleCamera(context, m_Camera);
		}

		public CustomOffscreenCamera()
		{
		}
	}
}
