using System;

namespace UnityEngine.Rendering.Universal.Custom
{
	[Serializable, VolumeComponentMenu("Custom/GradationFilter")]
	public sealed class CustomGradationFilter : VolumeComponent, IPostProcessComponent
	{
		public ColorParameter color = new ColorParameter(Color.white, false, false, true, false);
		public ClampedFloatParameter alpha = new ClampedFloatParameter(0f, 0f, 1f, false);
		public Vector2Parameter vignetteCenter = new Vector2Parameter(new Vector2(0.5f, 0.5f), false);
		public ClampedFloatParameter vignetteIntensity = new ClampedFloatParameter(0f, 0f, 1f, false);
		public ClampedFloatParameter vignetteSmoothness = new ClampedFloatParameter(0.2f, 0.01f, 1f, false);
		public bool IsActive()
		{
			return alpha.value > 0f && vignetteIntensity.value > 0f;
		}

		public bool IsTileCompatible()
		{
			return true;
		}

		public CustomGradationFilter()
		{
		}
	}
}
