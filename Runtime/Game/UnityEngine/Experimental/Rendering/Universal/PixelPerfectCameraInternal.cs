using System;

namespace UnityEngine.Experimental.Rendering.Universal
{
	[Serializable]
	internal class PixelPerfectCameraInternal : ISerializationCallbackReceiver
	{
		[NonSerialized]
		private IPixelPerfectCamera m_Component;
		private PixelPerfectCamera m_SerializableComponent;
		internal float originalOrthoSize;
		internal bool hasPostProcessLayer;
		internal bool cropFrameXAndY = false;
		internal bool cropFrameXOrY = false;
		internal bool useStretchFill = false;
		internal int zoom = 1;
		internal bool useOffscreenRT = false;
		internal int offscreenRTWidth = 0;
		internal int offscreenRTHeight = 0;
		internal Rect pixelRect = Rect.zero;
		internal float orthoSize = 1.0f;
		internal float unitsPerPixel = 0.0f;
		internal int cinemachineVCamZoom = 1;
		internal PixelPerfectCameraInternal(IPixelPerfectCamera component)
		{
			m_Component = component;
		}

		public void OnBeforeSerialize()
		{
			m_SerializableComponent = m_Component as PixelPerfectCamera;
		}

		public void OnAfterDeserialize()
		{
			if (m_SerializableComponent != null)
				m_Component = m_SerializableComponent;
		}

		internal void CalculateCameraProperties(int screenWidth, int screenHeight)
		{
			int assetsPPU = m_Component.assetsPPU;
			int refResolutionX = m_Component.refResolutionX;
			int refResolutionY = m_Component.refResolutionY;
			bool upscaleRT = m_Component.upscaleRT;
			bool pixelSnapping = m_Component.pixelSnapping;
			bool cropFrameX = m_Component.cropFrameX;
			bool cropFrameY = m_Component.cropFrameY;
			bool stretchFill = m_Component.stretchFill;
			cropFrameXAndY = cropFrameY && cropFrameX;
			cropFrameXOrY = cropFrameY || cropFrameX;
			useStretchFill = cropFrameXAndY && stretchFill;
			int verticalZoom = refResolutionY != 0 ? screenHeight / refResolutionY : 0;
			int horizontalZoom = refResolutionX != 0 ? screenWidth / refResolutionX : 0;
			zoom = Math.Max(1, Math.Min(verticalZoom, horizontalZoom));
			useOffscreenRT = false;
			offscreenRTWidth = 0;
			offscreenRTHeight = 0;
			if (cropFrameXOrY)
			{
				useOffscreenRT = true;
				if (!upscaleRT)
				{
					if (cropFrameXAndY)
					{
						offscreenRTWidth = zoom * refResolutionX;
						offscreenRTHeight = zoom * refResolutionY;
					}
					else if (cropFrameY)
					{
						offscreenRTWidth = screenWidth;
						offscreenRTHeight = zoom * refResolutionY;
					}
					else
					{
						offscreenRTWidth = zoom * refResolutionX;
						offscreenRTHeight = screenHeight;
					}
				}
				else
				{
					if (cropFrameXAndY)
					{
						offscreenRTWidth = refResolutionX;
						offscreenRTHeight = refResolutionY;
					}
					else if (cropFrameY)
					{
						offscreenRTWidth = (zoom != 0 ? screenWidth / zoom : 0) / 2 * 2;
						offscreenRTHeight = refResolutionY;
					}
					else
					{
						offscreenRTWidth = refResolutionX;
						offscreenRTHeight = (zoom != 0 ? screenHeight / zoom : 0) / 2 * 2;
					}
				}
			}
			else if (upscaleRT && zoom > 1)
			{
				useOffscreenRT = true;
				offscreenRTWidth = (zoom != 0 ? screenWidth / zoom : 0) / 2 * 2;
				offscreenRTHeight = (zoom != 0 ? screenHeight / zoom : 0) / 2 * 2;
			}

			if (useOffscreenRT)
			{
				pixelRect = new Rect(0.0f, 0.0f, offscreenRTWidth, offscreenRTHeight);
			}
			else
			{
				pixelRect = Rect.zero;
			}

			if (cropFrameY)
			{
				orthoSize = (refResolutionY * 0.5f) / assetsPPU;
			}
			else if (cropFrameX)
			{
				float aspect = (pixelRect == Rect.zero) ? (float)screenWidth / screenHeight : pixelRect.width / pixelRect.height;
				orthoSize = ((refResolutionX / aspect) * 0.5f) / assetsPPU;
			}
			else if (upscaleRT && zoom > 1)
			{
				orthoSize = (offscreenRTHeight * 0.5f) / assetsPPU;
			}
			else
			{
				float pixelHeight = (pixelRect == Rect.zero) ? screenHeight : pixelRect.height;
				orthoSize = (pixelHeight * 0.5f) / (zoom * assetsPPU);
			}

			if (upscaleRT || (!upscaleRT && pixelSnapping))
			{
				unitsPerPixel = 1.0f / assetsPPU;
			}
			else
			{
				unitsPerPixel = 1.0f / (zoom * assetsPPU);
			}
		}

		internal Rect CalculateFinalBlitPixelRect(int screenWidth, int screenHeight)
		{
			Rect pixelRect = new Rect();
			if (useStretchFill)
			{
				float screenAspect = (float)screenWidth / screenHeight;
				float cameraAspect = (float)m_Component.refResolutionX / m_Component.refResolutionY;
				if (screenAspect > cameraAspect)
				{
					pixelRect.height = screenHeight;
					pixelRect.width = screenHeight * cameraAspect;
					pixelRect.x = (screenWidth - (int)pixelRect.width) / 2;
					pixelRect.y = 0;
				}
				else
				{
					pixelRect.width = screenWidth;
					pixelRect.height = screenWidth / cameraAspect;
					pixelRect.y = (screenHeight - (int)pixelRect.height) / 2;
					pixelRect.x = 0;
				}
			}
			else
			{
				if (m_Component.upscaleRT)
				{
					pixelRect.height = zoom * offscreenRTHeight;
					pixelRect.width = zoom * offscreenRTWidth;
				}
				else
				{
					pixelRect.height = offscreenRTHeight;
					pixelRect.width = offscreenRTWidth;
				}

				pixelRect.x = (screenWidth - (int)pixelRect.width) / 2;
				pixelRect.y = (screenHeight - (int)pixelRect.height) / 2;
			}

			return pixelRect;
		}

		internal float CorrectCinemachineOrthoSize(float targetOrthoSize)
		{
			float correctedOrthoSize;
			if (m_Component.upscaleRT)
			{
				cinemachineVCamZoom = Math.Max(1, Mathf.RoundToInt(orthoSize / targetOrthoSize));
				correctedOrthoSize = orthoSize / cinemachineVCamZoom;
			}
			else
			{
				cinemachineVCamZoom = Math.Max(1, Mathf.RoundToInt(zoom * orthoSize / targetOrthoSize));
				correctedOrthoSize = zoom * orthoSize / cinemachineVCamZoom;
			}

			if (!m_Component.upscaleRT && !m_Component.pixelSnapping)
			{
				unitsPerPixel = 1.0f / (cinemachineVCamZoom * m_Component.assetsPPU);
			}

			return correctedOrthoSize;
		}
	}
}
