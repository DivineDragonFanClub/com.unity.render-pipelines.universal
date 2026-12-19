namespace UnityEngine.Rendering.Universal
{
	public static class CameraExtensions
	{
		public static UniversalAdditionalCameraData GetUniversalAdditionalCameraData(this Camera camera)
		{
			var gameObject = camera.gameObject;
			bool componentExists = gameObject.TryGetComponent<UniversalAdditionalCameraData>(out var cameraData);
			if (!componentExists)
				cameraData = gameObject.AddComponent<UniversalAdditionalCameraData>();
			return cameraData;
		}
	}
}
