using System;

namespace UnityEngine.Rendering.Universal.Custom
{
	[Serializable]
	public class CustomShadowData : ScriptableObject
	{
		public ShadowResolution MainLightShadowmapResolution = ShadowResolution._1024;
		public float ShadowDistance = 50f;
		public float CascadeSplit1 = 15f;
		public float ShadowDepthBias = 1f;
		public float ShadowNormalBias = 1f;
		public CustomShadowData()
		{
		}
	}
}
