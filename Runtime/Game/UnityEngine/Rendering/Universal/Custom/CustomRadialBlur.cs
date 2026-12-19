using System;

namespace UnityEngine.Rendering.Universal.Custom
{
	[Serializable, VolumeComponentMenu("Custom/RadialBlur")]
	public sealed class CustomRadialBlur : VolumeComponent, IPostProcessComponent
	{
		public ClampedFloatParameter intensity = new ClampedFloatParameter(0f, 0f, 1f);
		public ClampedFloatParameter centerU = new ClampedFloatParameter(0.5f, 0f, 1f);
		public ClampedFloatParameter centerV = new ClampedFloatParameter(0.5f, 0f, 1f);
		public ClampedFloatParameter beginAlpha = new ClampedFloatParameter(1f, 0f, 1f);
		public ClampedFloatParameter endAlpha = new ClampedFloatParameter(0f, 0f, 1f);
		public ClampedIntParameter sampleCount = new ClampedIntParameter(4, 2, 16);
		public bool IsActive()
		{
			return intensity.value > 0f;
		}

		public bool IsTileCompatible()
		{
			return false;
		}

		public CustomRadialBlur()
		{
		}
	}
}
