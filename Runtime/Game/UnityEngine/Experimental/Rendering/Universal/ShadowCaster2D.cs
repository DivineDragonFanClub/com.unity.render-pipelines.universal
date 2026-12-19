using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace UnityEngine.Experimental.Rendering.Universal
{
	[AddComponentMenu("Rendering/2D/Shadow Caster 2D (Experimental)")]
	[ExecuteInEditMode]
	[DisallowMultipleComponent]
	public class ShadowCaster2D : ShadowCasterGroup2D
	{
		[SerializeField]
		private bool m_HasRenderer;
		[SerializeField]
		private bool m_UseRendererSilhouette = true;
		[SerializeField]
		private bool m_CastsShadows = true;
		[SerializeField]
		private bool m_SelfShadows;
		[SerializeField]
		private int[] m_ApplyToSortingLayers;
		[SerializeField]
		private Vector3[] m_ShapePath;
		[SerializeField]
		private int m_ShapePathHash;
		[SerializeField]
		private Mesh m_Mesh;
		[SerializeField]
		private int m_InstanceId;
		internal ShadowCasterGroup2D m_ShadowCasterGroup = null;
		internal ShadowCasterGroup2D m_PreviousShadowCasterGroup = null;
		private int m_PreviousShadowGroup;
		private bool m_PreviousCastsShadows = true;
		private int m_PreviousPathHash;
		internal Mesh mesh
		{
			get
			{
				return m_Mesh;
			}
		}

		internal Vector3[] shapePath
		{
			get
			{
				return m_ShapePath;
			}
		}

		internal int shapePathHash
		{
			get
			{
				return m_ShapePathHash;
			}

			set
			{
				m_ShapePathHash = value;
			}
		}

		public bool useRendererSilhouette
		{
			get
			{
				return m_UseRendererSilhouette && m_HasRenderer;
			}

			set
			{
				m_UseRendererSilhouette = value;
			}
		}

		public bool selfShadows
		{
			get
			{
				return m_SelfShadows;
			}

			set
			{
				m_SelfShadows = value;
			}
		}

		public bool castsShadows
		{
			get
			{
				return m_CastsShadows;
			}

			set
			{
				m_CastsShadows = value;
			}
		}

		private static int[] SetDefaultSortingLayers()
		{
			int layerCount = SortingLayer.layers.Length;
			int[] allLayers = new int[layerCount];

			for(int layerIndex=0;layerIndex < layerCount;layerIndex++)
			{
				allLayers[layerIndex] = SortingLayer.layers[layerIndex].id;
			}

			return allLayers;
		}

		internal bool IsShadowedLayer(int layer)
		{
			return m_ApplyToSortingLayers != null ? Array.IndexOf(m_ApplyToSortingLayers, layer) >= 0 : false;
		}

		private void Awake()
		{
			if (m_ApplyToSortingLayers == null)
				m_ApplyToSortingLayers = SetDefaultSortingLayers();
			Bounds bounds = new Bounds(transform.position, Vector3.one);
			Renderer renderer = GetComponent<Renderer>();
			if (renderer != null)
			{
				bounds = renderer.bounds;
			}
			else
			{
				Collider2D collider = GetComponent<Collider2D>();
				if (collider != null)
					bounds = collider.bounds;
			}

			Vector3 relOffset = bounds.center - transform.position;
			if (m_ShapePath == null || m_ShapePath.Length == 0)
			{
				m_ShapePath = new Vector3[]
				{
					relOffset + new Vector3(-bounds.extents.x, -bounds.extents.y),
					relOffset + new Vector3(bounds.extents.x, -bounds.extents.y),
					relOffset + new Vector3(bounds.extents.x, bounds.extents.y),
					relOffset + new Vector3(-bounds.extents.x, bounds.extents.y)
				};
			}
		}

		protected void OnEnable()
		{
			if (m_Mesh == null || m_InstanceId != GetInstanceID())
			{
				m_Mesh = new Mesh();
				ShadowUtility.GenerateShadowMesh(m_Mesh, m_ShapePath);
				m_InstanceId = GetInstanceID();
			}

			m_ShadowCasterGroup = null;
		}

		protected void OnDisable()
		{
			ShadowCasterGroup2DManager.RemoveFromShadowCasterGroup(this, m_ShadowCasterGroup);
		}

		public void Update()
		{
			Renderer renderer = GetComponent<Renderer>();
			m_HasRenderer = renderer != null;

			bool rebuildMesh = LightUtility.CheckForChange(m_ShapePathHash, ref m_PreviousPathHash);
			if (rebuildMesh)
				ShadowUtility.GenerateShadowMesh(m_Mesh, m_ShapePath);

			m_PreviousShadowCasterGroup = m_ShadowCasterGroup;
			bool addedToNewGroup = ShadowCasterGroup2DManager.AddToShadowCasterGroup(this, ref m_ShadowCasterGroup);
			if (addedToNewGroup && m_ShadowCasterGroup != null)
			{
				if (m_PreviousShadowCasterGroup == this)
					ShadowCasterGroup2DManager.RemoveGroup(this);

				ShadowCasterGroup2DManager.RemoveFromShadowCasterGroup(this, m_PreviousShadowCasterGroup);
				if (m_ShadowCasterGroup == this)
					ShadowCasterGroup2DManager.AddGroup(this);
			}

			if (LightUtility.CheckForChange(m_ShadowGroup, ref m_PreviousShadowGroup))
			{
				ShadowCasterGroup2DManager.RemoveGroup(this);
				ShadowCasterGroup2DManager.AddGroup(this);
			}

			if (LightUtility.CheckForChange(m_CastsShadows, ref m_PreviousCastsShadows))
			{
				if(m_CastsShadows)
					ShadowCasterGroup2DManager.AddGroup(this);
				else
					ShadowCasterGroup2DManager.RemoveGroup(this);
			}
		}

		public ShadowCaster2D()
		{
		}
	}
}
