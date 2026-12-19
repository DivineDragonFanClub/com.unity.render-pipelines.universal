using UnityEngine.Scripting.APIUpdating;
using System;

namespace UnityEngine.Rendering.Universal
{
	[MovedFrom("UnityEngine.Rendering.LWRP")]
	[ExcludeFromPreset]
	public abstract class ScriptableRendererFeature : ScriptableObject, IDisposable
	{
		[SerializeField]
		[HideInInspector]
		private bool m_Active = true;
		public bool isActive
		{
			get
			{
				return m_Active;
			}
		}

		public void Dispose()
		{
			Dispose(true);
			GC.SuppressFinalize(this);
		}

		public abstract void Create();
		private void OnEnable()
		{
			Create();
		}

		private void OnValidate()
		{
			Create();
		}

		public void SetActive(bool active)
		{
			m_Active = active;
		}

		public abstract void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData);
		protected virtual void Dispose(bool disposing)
		{
		}

		protected ScriptableRendererFeature()
		{
		}
	}
}
