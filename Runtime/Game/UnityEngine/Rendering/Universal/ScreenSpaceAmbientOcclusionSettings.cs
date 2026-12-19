using System;

namespace UnityEngine.Rendering.Universal
{
	[Serializable]
	internal class ScreenSpaceAmbientOcclusionSettings
	{
		internal enum DepthSource
		{
			Depth,
			DepthNormals
		}

		internal enum NormalQuality
		{
			Low,
			Medium,
			High
		}

		[SerializeField]
		internal bool Downsample;
		[SerializeField]
		internal DepthSource Source = DepthSource.DepthNormals;
		[SerializeField]
		internal NormalQuality NormalSamples = NormalQuality.Medium;
		[SerializeField]
		internal float Intensity = 3f;
		[SerializeField]
		internal float DirectLightingStrength = 0.25f;
		[SerializeField]
		internal float Radius = 0.035f;
		[SerializeField]
		internal int SampleCount = 6;
		public ScreenSpaceAmbientOcclusionSettings()
		{
		}
	}
}
