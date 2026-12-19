using UnityEngine.Scripting.APIUpdating;
using UnityEngine.Rendering;

namespace UnityEngine.Experimental.Rendering.Universal
{
	[AddComponentMenu("Rendering/2D/Pixel Perfect Camera (Experimental)")]
	[RequireComponent(typeof(Camera))]
	[MovedFrom("UnityEngine.Experimental.Rendering.LWRP")]
	[DisallowMultipleComponent]
	public class PixelPerfectCamera : MonoBehaviour, IPixelPerfectCamera
	{
		[SerializeField]
		private int m_AssetsPPU = 100;
		[SerializeField]
		private int m_RefResolutionX = 320;
		[SerializeField]
		private int m_RefResolutionY = 180;
		[SerializeField]
		private bool m_UpscaleRT;
		[SerializeField]
		private bool m_PixelSnapping;
		[SerializeField]
		private bool m_CropFrameX;
		[SerializeField]
		private bool m_CropFrameY;
		[SerializeField]
		private bool m_StretchFill;
		private Camera m_Camera;
		private PixelPerfectCameraInternal m_Internal;
		private bool m_CinemachineCompatibilityMode;
		public int assetsPPU
		{
			get
			{
				return m_AssetsPPU;
			}

			set
			{
				m_AssetsPPU = value > 0 ? value : 1;
			}
		}

		public int refResolutionX
		{
			get
			{
				return m_RefResolutionX;
			}

			set
			{
				m_RefResolutionX = value > 0 ? value : 1;
			}
		}

		public int refResolutionY
		{
			get
			{
				return m_RefResolutionY;
			}

			set
			{
				m_RefResolutionY = value > 0 ? value : 1;
			}
		}

		public bool upscaleRT
		{
			get
			{
				return m_UpscaleRT;
			}

			set
			{
				m_UpscaleRT = value;
			}
		}

		public bool pixelSnapping
		{
			get
			{
				return m_PixelSnapping;
			}

			set
			{
				m_PixelSnapping = value;
			}
		}

		public bool cropFrameX
		{
			get
			{
				return m_CropFrameX;
			}

			set
			{
				m_CropFrameX = value;
			}
		}

		public bool cropFrameY
		{
			get
			{
				return m_CropFrameY;
			}

			set
			{
				m_CropFrameY = value;
			}
		}

		public bool stretchFill
		{
			get
			{
				return m_StretchFill;
			}

			set
			{
				m_StretchFill = value;
			}
		}

		public int pixelRatio
		{
			get
			{
				if (m_CinemachineCompatibilityMode)
				{
					if (m_UpscaleRT)
						return m_Internal.zoom * m_Internal.cinemachineVCamZoom;
					else
						return m_Internal.cinemachineVCamZoom;
				}
				else
				{
					return m_Internal.zoom;
				}
			}
		}

		internal bool isRunning
		{
			get
			{
				return enabled;
			}
		}

		internal FilterMode finalBlitFilterMode
		{
			get
			{
				if (!isRunning)
					return FilterMode.Bilinear;
				else
					return m_Internal.useStretchFill ? FilterMode.Bilinear : FilterMode.Point;
			}
		}

		internal Vector2Int offscreenRTSize
		{
			get
			{
				if (!isRunning)
					return Vector2Int.zero;
				else
					return new Vector2Int(m_Internal.offscreenRTWidth, m_Internal.offscreenRTHeight);
			}
		}

		public Vector3 RoundToPixel(Vector3 position)
		{
			float unitsPerPixel = m_Internal.unitsPerPixel;
			if (unitsPerPixel != 0.0f)
			{
				position.x = Mathf.Round(position.x / unitsPerPixel) * unitsPerPixel;
				position.y = Mathf.Round(position.y / unitsPerPixel) * unitsPerPixel;
				position.z = Mathf.Round(position.z / unitsPerPixel) * unitsPerPixel;
			}

			return position;
		}

		public float CorrectCinemachineOrthoSize(float targetOrthoSize)
		{
			m_CinemachineCompatibilityMode = true;

			if (m_Internal == null)
				return targetOrthoSize;
			else
				return m_Internal.CorrectCinemachineOrthoSize(targetOrthoSize);
		}

		private void PixelSnap()
		{
			Vector3 cameraPosition = m_Camera.transform.position;
			Vector3 roundedCameraPosition = RoundToPixel(cameraPosition);
			Vector3 offset = roundedCameraPosition - cameraPosition;
			offset.z = -offset.z;
			Matrix4x4 offsetMatrix = Matrix4x4.TRS(-offset, Quaternion.identity, new Vector3(1.0f, 1.0f, -1.0f));
			m_Camera.worldToCameraMatrix = offsetMatrix * m_Camera.transform.worldToLocalMatrix;
		}

		private void Awake()
		{
			m_Camera = GetComponent<Camera>();
			m_Internal = new PixelPerfectCameraInternal(this);

			m_Internal.originalOrthoSize = m_Camera.orthographicSize;
		}

		private void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
		{
			if (camera != m_Camera)
				return;

			var targetTexture = m_Camera.targetTexture;
			Vector2Int rtSize = targetTexture == null ? new Vector2Int(Screen.width, Screen.height) : new Vector2Int(targetTexture.width, targetTexture.height);

			m_Internal.CalculateCameraProperties(rtSize.x, rtSize.y);

			PixelSnap();

			if (m_Internal.useOffscreenRT)
				m_Camera.pixelRect = m_Internal.CalculateFinalBlitPixelRect(rtSize.x, rtSize.y);
			else
				m_Camera.rect = new Rect(0.0f, 0.0f, 1.0f, 1.0f);

			if (!m_CinemachineCompatibilityMode)
			{
				m_Camera.orthographicSize = m_Internal.orthoSize;
			}

			UnityEngine.U2D.PixelPerfectRendering.pixelSnapSpacing = m_Internal.unitsPerPixel;
		}

		private void OnEndCameraRendering(ScriptableRenderContext context, Camera camera)
		{
			if (camera == m_Camera)
				UnityEngine.U2D.PixelPerfectRendering.pixelSnapSpacing = 0.0f;
		}

		private void OnEnable()
		{
			m_CinemachineCompatibilityMode = false;
			RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
			RenderPipelineManager.endCameraRendering += OnEndCameraRendering;
		}

		internal void OnDisable()
		{
			RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
			RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
			m_Camera.rect = new Rect(0.0f, 0.0f, 1.0f, 1.0f);
			m_Camera.orthographicSize = m_Internal.originalOrthoSize;
			m_Camera.ResetWorldToCameraMatrix();
		}

		public PixelPerfectCamera()
		{
		}
	}
}
