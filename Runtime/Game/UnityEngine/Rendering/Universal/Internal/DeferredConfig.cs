namespace UnityEngine.Rendering.Universal.Internal
{
	internal static class DeferredConfig
	{
		internal static bool IsOpenGL { get; set; }

		public const int kPreferredCBufferSize = 65536;
		public const int kPreferredStructuredBufferSize = 131072;
		public const int kTilePixelWidth = 16;
		public const int kTilePixelHeight = 16;
		public const int kTilerDepth = 3;
		public const int kTilerSubdivisions = 4;
		public const int kAvgLightPerTile = 32;
		public const int kTileDepthInfoIntermediateLevel = 1;
		public const bool kHasNativeQuadSupport = true;
		internal static bool UseCBufferForDepthRange
		{
			get
			{
				return false;
			}
		}

		internal static bool UseCBufferForTileList
		{
			get
			{
				return false;
			}
		}

		internal static bool UseCBufferForLightData
		{
			get
			{
				return true;
			}
		}

		internal static bool UseCBufferForLightList
		{
			get
			{
				return false;
			}
		}
	}
}
