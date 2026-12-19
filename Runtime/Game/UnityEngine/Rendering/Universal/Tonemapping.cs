using System;

namespace UnityEngine.Rendering.Universal
{
	[VolumeComponentMenu("Post-processing/Tonemapping")]
	[Serializable]
	public sealed class Tonemapping : VolumeComponent, IPostProcessComponent
	{
		[Tooltip("Select a tonemapping algorithm to use for the color grading process.")]
		public TonemappingModeParameter mode = new TonemappingModeParameter(TonemappingMode.None);
		public ClampedFloatParameter toeStrength = new ClampedFloatParameter(0f, 0f, 1f);
		public ClampedFloatParameter toeLength = new ClampedFloatParameter(0.5f, 0f, 1f);
		public ClampedFloatParameter shoulderStrength = new ClampedFloatParameter(0f, 0f, 1f);
		public MinFloatParameter shoulderLength = new MinFloatParameter(0.5f, 0f);
		public ClampedFloatParameter shoulderAngle = new ClampedFloatParameter(0f, 0f, 1f);
		public MinFloatParameter gamma = new MinFloatParameter(1f, 0.001f);
		public bool IsActive()
		{
			return mode.value != TonemappingMode.None;
		}

		public bool IsTileCompatible()
		{
			return true;
		}

		public Tonemapping()
		{
		}
	}
}
