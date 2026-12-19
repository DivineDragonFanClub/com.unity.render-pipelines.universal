namespace UnityEngine.Rendering.Universal.Custom
{
	public sealed class CustomRPParams
	{
		public bool blurEnabled;
		public int blurLevels;
		public bool captureEnabled;
		public Color finalMonoColor;
		public float finalMonoColorRate;
		public bool specialFilterEnabled;
		public Color specialFilterColor;
		public float specialFilterSaturation;
		public float specialFilterRate;
		public float specialFilterWhiteRate;
		public float specialFilterWhitePoint;
		public Color[] silhouetteColors;
		public float[] exposures;
		public float lodFadeBias;
		public CustomRPParams()
		{
		}
	}
}
