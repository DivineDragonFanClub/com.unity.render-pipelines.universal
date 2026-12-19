using UnityEngine.Scripting.APIUpdating;
using Unity.Collections;

namespace UnityEngine.Rendering.Universal
{
	[MovedFrom("UnityEngine.Rendering.LWRP")]
	public struct LightData
	{
		public int mainLightIndex;
		public int additionalLightsCount;
		public int maxPerObjectAdditionalLightsCount;
		public NativeArray<VisibleLight> visibleLights;
		public bool shadeAdditionalLightsPerVertex;
		public bool supportsMixedLighting;
		public int subLightIndex;
		public int customShadowLightIndex;
	}
}
