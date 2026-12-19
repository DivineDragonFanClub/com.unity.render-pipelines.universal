using System;

namespace UnityEngine.Rendering.Universal.Custom
{
	[Serializable]
	public sealed class CustomColorGrading : VolumeComponent, IPostProcessComponent
	{
		public MinFloatParameter begin = new MinFloatParameter(0f, 0f);
		public MinFloatParameter end = new MinFloatParameter(0f, 0f);
		public ClampedFloatParameter expLevel = new ClampedFloatParameter(0f, -4f, 4f);
		public BoolParameter debugFlag = new BoolParameter(false);
		public bool IsActive()
		{
			return end.value > 0f && end.value > begin.value;
		}

		public bool IsTileCompatible()
		{
			return true;
		}

		public CustomColorGrading()
		{
		}
	}
}
