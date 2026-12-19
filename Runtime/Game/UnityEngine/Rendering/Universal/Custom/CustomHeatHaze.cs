using System;

namespace UnityEngine.Rendering.Universal.Custom
{
	[Serializable]
	public sealed class CustomHeatHaze : VolumeComponent, IPostProcessComponent
	{
		public ClampedFloatParameter intensity = new ClampedFloatParameter(0f, 0f, 10f);
		public ClampedFloatParameter cycle = new ClampedFloatParameter(2f, 0f, 10f);
		public ClampedFloatParameter cycleU = new ClampedFloatParameter(20f, 0f, 100f);
		public ClampedFloatParameter cycleV = new ClampedFloatParameter(10f, 0f, 100f);
		public MinFloatParameter beginToApply = new MinFloatParameter(0f, 0f);
		public MinFloatParameter beginFadeWidth = new MinFloatParameter(0f, 0f);
		public bool IsActive()
		{
			return intensity.value > 0f;
		}

		public bool IsTileCompatible()
		{
			return false;
		}

		public CustomHeatHaze()
		{
		}
	}
}
