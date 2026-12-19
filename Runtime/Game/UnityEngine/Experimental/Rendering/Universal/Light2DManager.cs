using System.Collections.Generic;

namespace UnityEngine.Experimental.Rendering.Universal
{
	internal static class Light2DManager
	{
		private static SortingLayer[] s_SortingLayers;
		public static List<Light2D> lights { get; } = new List<Light2D>();

		public static void RegisterLight(Light2D light)
		{
			lights.Add(light);
			ErrorIfDuplicateGlobalLight(light);
		}

		public static void DeregisterLight(Light2D light)
		{
			lights.Remove(light);
		}

		public static void ErrorIfDuplicateGlobalLight(Light2D light)
		{
			if (light.lightType != Light2D.LightType.Global)
				return;

			foreach (var sortingLayer in light.affectedSortingLayers)
			{
				if(ContainsDuplicateGlobalLight(sortingLayer, light.blendStyleIndex))
					Debug.LogError("More than one global light on layer " + SortingLayer.IDToName(sortingLayer) + " for light blend style index " + light.blendStyleIndex);
			}
		}

		public static bool GetGlobalColor(int sortingLayerIndex, int blendStyleIndex, out Color color)
		{
			var  foundGlobalColor = false;
			color = Color.black;

			foreach(var light in lights)
			{
				if (light.lightType != Light2D.LightType.Global ||
					light.blendStyleIndex != blendStyleIndex ||
					!light.IsLitLayer(sortingLayerIndex))
					continue;

				var inCurrentPrefabStage = true;

				if (inCurrentPrefabStage)
				{
					color = light.color * light.intensity;
					return true;
				}
				else
				{
					if (!foundGlobalColor)
					{
						color = light.color * light.intensity;
						foundGlobalColor = true;
					}
				}
			}

			return foundGlobalColor;
		}

		private static bool ContainsDuplicateGlobalLight(int sortingLayerIndex, int blendStyleIndex)
		{
			var globalLightCount = 0;

			foreach(var light in lights)
			{
				if (light.lightType == Light2D.LightType.Global &&
					light.blendStyleIndex == blendStyleIndex &&
					light.IsLitLayer(sortingLayerIndex))
				{
					{
						if (globalLightCount > 0)
							return true;

						globalLightCount++;
					}
				}
			}

			return false;
		}

		public static SortingLayer[] GetCachedSortingLayer()
		{
			s_SortingLayers ??= SortingLayer.layers;
			return s_SortingLayers;
		}
	}
}
