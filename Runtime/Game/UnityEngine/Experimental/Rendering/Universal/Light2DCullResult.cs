using System;
using System.Collections.Generic;
using UnityEngine.Rendering;

namespace UnityEngine.Experimental.Rendering.Universal
{
	internal class Light2DCullResult : ILight2DCullResult
	{
		private List<Light2D> m_VisibleLights = new List<Light2D>();
		public List<Light2D> visibleLights
		{
			get
			{
				return m_VisibleLights;
			}
		}

		public LightStats GetLightStatsByLayer(int layer)
		{
			var returnStats = new LightStats();
			foreach (var light in visibleLights)
			{
				if (!light.IsLitLayer(layer))
					continue;

				returnStats.totalLights++;
				if (light.useNormalMap)
					returnStats.totalNormalMapUsage++;
				if (light.volumeOpacity > 0)
					returnStats.totalVolumetricUsage++;

				returnStats.blendStylesUsed |= (uint)(1 << light.blendStyleIndex);
			}

			return returnStats;
		}

		public bool IsSceneLit()
		{
			if (visibleLights.Count > 0)
				return true;

			foreach (var light in Light2DManager.lights)
			{
				if (light.lightType == Light2D.LightType.Global)
					return true;
			}

			return false;
		}

		public void SetupCulling(ref ScriptableCullingParameters cullingParameters, Camera camera)
		{
			m_VisibleLights.Clear();
			foreach (var light in Light2DManager.lights)
			{
				if ((camera.cullingMask & (1 << light.gameObject.layer)) == 0)
					continue;

				if (light.lightType == Light2D.LightType.Global)
				{
					m_VisibleLights.Add(light);
					continue;
				}

				var position = light.boundingSphere.position;
				var culled = false;
				for (var i = 0; i < cullingParameters.cullingPlaneCount; ++i)
				{
					var plane = cullingParameters.GetCullingPlane(i);
					var distance = Unity.Mathematics.math.dot(position, plane.normal) + plane.distance;
					if (distance < -light.boundingSphere.radius)
					{
						culled = true;
						break;
					}
				}
				if (culled)
					continue;

				m_VisibleLights.Add(light);
			}

			m_VisibleLights.Sort((l1, l2) => l1.lightOrder - l2.lightOrder);
		}

		public Light2DCullResult()
		{
		}
	}
}
