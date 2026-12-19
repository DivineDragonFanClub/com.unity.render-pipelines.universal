using System;
using System.Collections.Generic;

namespace UnityEngine.Rendering.Universal.Custom
{
	public sealed class CustomEnvSetManager
	{
		private static readonly Lazy<CustomEnvSetManager> s_Instance = new Lazy<CustomEnvSetManager>(() => new CustomEnvSetManager());
		private List<CustomEnvSet> m_EnvSets = new List<CustomEnvSet>();
		public static CustomEnvSetManager instance
		{
			get
			{
				return s_Instance.Value;
			}
		}

		public void Register(CustomEnvSet set)
		{
			m_EnvSets.Add(set);
		}

		public void Unregister(CustomEnvSet set)
		{
			m_EnvSets.Remove(set);
		}

		public bool TryGetReflectionProbe(int index, out ReflectionProbe probe)
		{
			probe = null;
			int offset = 0;
			for (int i = 0; i < m_EnvSets.Count; i++)
			{
				if (m_EnvSets[i].reflectionProbes != null)
				{
					int j;
					for (j = 0; j < m_EnvSets[i].reflectionProbes.Length; j++)
					{
						if (offset + j == index)
						{
							probe = m_EnvSets[i].reflectionProbes[index - offset];
							if (!(probe != null))
								return false;
							if (!probe.isActiveAndEnabled)
								return false;
							return true;
						}
					}
					offset += j;
				}
			}
			return false;
		}

		public CustomEnvSetManager()
		{
		}
	}
}
