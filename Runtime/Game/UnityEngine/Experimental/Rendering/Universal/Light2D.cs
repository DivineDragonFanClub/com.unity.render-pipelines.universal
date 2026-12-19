using System;
using System.Collections.Generic;
using UnityEngine.PlayerLoop;
using UnityEngine.Serialization;
using UnityEngine.Rendering;
using UnityEngine.Animations;

namespace UnityEngine.Experimental.Rendering.Universal
{
	[DisallowMultipleComponent]
	[ExecuteAlways]
	public sealed class Light2D : MonoBehaviour
	{
		public enum LightType
		{
			Parametric,
			Freeform,
			Sprite,
			Point,
			Global
		}

		public enum PointLightQuality
		{
			Fast,
			Accurate
		}

		[NotKeyable]
		[SerializeField]
		private LightType m_LightType;
		[SerializeField]
		private int m_BlendStyleIndex;
		[SerializeField]
		private float m_FalloffIntensity = 0.5f;
		[SerializeField]
		private Color m_Color = Color.white;
		[SerializeField]
		private float m_Intensity = 1f;
		[SerializeField]
		private float m_LightVolumeOpacity;
		[SerializeField]
		private int[] m_ApplyToSortingLayers = new int[1];
		[SerializeField]
		private Sprite m_LightCookieSprite;
		[SerializeField]
		private bool m_UseNormalMap;
		[SerializeField]
		private int m_LightOrder;
		[SerializeField]
		private bool m_AlphaBlendOnOverlap;
		[SerializeField]
		private float m_ShadowIntensity;
		[SerializeField]
		private float m_ShadowVolumeIntensity;
		private int m_PreviousLightCookieSprite;
		private Mesh m_Mesh;
		private Bounds m_LocalBounds;
		internal BoundingSphere boundingSphere { get; private set; }

		[SerializeField]
		private float m_PointLightInnerAngle = 360f;
		[SerializeField]
		private float m_PointLightOuterAngle = 360f;
		[SerializeField]
		private float m_PointLightInnerRadius;
		[SerializeField]
		private float m_PointLightOuterRadius = 1f;
		[SerializeField]
		private float m_PointLightDistance = 3f;
		[SerializeField]
		[NotKeyable]
		private PointLightQuality m_PointLightQuality = PointLightQuality.Accurate;
		[SerializeField]
		private int m_ShapeLightParametricSides = 5;
		[SerializeField]
		private float m_ShapeLightParametricAngleOffset;
		[SerializeField]
		private float m_ShapeLightParametricRadius = 1f;
		[SerializeField]
		private float m_ShapeLightFalloffSize = 0.5f;
		[SerializeField]
		private Vector2 m_ShapeLightFalloffOffset = Vector2.zero;
		[SerializeField]
		private Vector3[] m_ShapePath;
		private float m_PreviousShapeLightFalloffSize = -1f;
		private int m_PreviousShapeLightParametricSides = -1;
		private float m_PreviousShapeLightParametricAngleOffset = -1f;
		private float m_PreviousShapeLightParametricRadius = -1f;
		internal int[] affectedSortingLayers
		{
			get
			{
				return m_ApplyToSortingLayers;
			}
		}

		private int lightCookieSpriteInstanceID
		{
			get
			{
				return m_LightCookieSprite?.GetInstanceID() ?? 0;
			}
		}

		internal Mesh lightMesh
		{
			get
			{
				return m_Mesh;
			}
		}

		public LightType lightType
		{
			get
			{
				return m_LightType;
			}

			set
			{
				if (m_LightType != value)
					UpdateMesh();
				m_LightType = value;
				Light2DManager.ErrorIfDuplicateGlobalLight(this);
			}
		}

		public int blendStyleIndex
		{
			get
			{
				return m_BlendStyleIndex;
			}

			set
			{
				m_BlendStyleIndex = value;
			}
		}

		public float shadowIntensity
		{
			get
			{
				return m_ShadowIntensity;
			}

			set
			{
				m_ShadowIntensity = Mathf.Clamp01(value);
			}
		}

		public float shadowVolumeIntensity
		{
			get
			{
				return m_ShadowVolumeIntensity;
			}

			set
			{
				m_ShadowVolumeIntensity = Mathf.Clamp01(value);
			}
		}

		public Color color
		{
			get
			{
				return m_Color;
			}

			set
			{
				m_Color = value;
			}
		}

		public float intensity
		{
			get
			{
				return m_Intensity;
			}

			set
			{
				m_Intensity = value;
			}
		}

		public float volumeOpacity
		{
			get
			{
				return m_LightVolumeOpacity;
			}
		}

		public Sprite lightCookieSprite
		{
			get
			{
				return m_LightCookieSprite;
			}
		}

		public float falloffIntensity
		{
			get
			{
				return m_FalloffIntensity;
			}
		}

		public bool useNormalMap
		{
			get
			{
				return m_UseNormalMap;
			}
		}

		public bool alphaBlendOnOverlap
		{
			get
			{
				return m_AlphaBlendOnOverlap;
			}
		}

		public int lightOrder
		{
			get
			{
				return m_LightOrder;
			}

			set
			{
				m_LightOrder = value;
			}
		}

		public float pointLightInnerAngle
		{
			get
			{
				return m_PointLightInnerAngle;
			}

			set
			{
				m_PointLightInnerAngle = value;
			}
		}

		public float pointLightOuterAngle
		{
			get
			{
				return m_PointLightOuterAngle;
			}

			set
			{
				m_PointLightOuterAngle = value;
			}
		}

		public float pointLightInnerRadius
		{
			get
			{
				return m_PointLightInnerRadius;
			}

			set
			{
				m_PointLightInnerRadius = value;
			}
		}

		public float pointLightOuterRadius
		{
			get
			{
				return m_PointLightOuterRadius;
			}

			set
			{
				m_PointLightOuterRadius = value;
			}
		}

		public float pointLightDistance
		{
			get
			{
				return m_PointLightDistance;
			}
		}

		public PointLightQuality pointLightQuality
		{
			get
			{
				return m_PointLightQuality;
			}
		}

		internal bool isPointLight
		{
			get
			{
				return m_LightType == LightType.Point;
			}
		}

		public int shapeLightParametricSides
		{
			get
			{
				return m_ShapeLightParametricSides;
			}
		}

		public float shapeLightParametricAngleOffset
		{
			get
			{
				return m_ShapeLightParametricAngleOffset;
			}
		}

		public float shapeLightParametricRadius
		{
			get
			{
				return m_ShapeLightParametricRadius;
			}
		}

		public float shapeLightFalloffSize
		{
			get
			{
				return m_ShapeLightFalloffSize;
			}
		}

		public Vector2 shapeLightFalloffOffset
		{
			get
			{
				return m_ShapeLightFalloffOffset;
			}
		}

		public Vector3[] shapePath
		{
			get
			{
				return m_ShapePath;
			}
		}

		internal int GetTopMostLitLayer()
		{
			var largestIndex = -1;
			var largestLayer = 0;
			var layers = Light2DManager.GetCachedSortingLayer();
			for (var i = 0; i < m_ApplyToSortingLayers.Length; ++i)
			{
				for (var layer = layers.Length - 1; layer >= largestLayer; --layer)
				{
					if (layers[layer].id == m_ApplyToSortingLayers[i])
					{
						largestIndex = i;
						largestLayer = layer;
					}
				}
			}

			if (largestIndex >= 0)
				return m_ApplyToSortingLayers[largestIndex];
			else
				return -1;
		}

		internal void UpdateMesh()
		{
			switch (m_LightType)
			{
				case LightType.Freeform:
					m_LocalBounds = LightUtility.GenerateShapeMesh(m_Mesh, m_ShapePath, m_ShapeLightFalloffSize);
					break;
				case LightType.Parametric:
					m_LocalBounds = LightUtility.GenerateParametricMesh(m_Mesh, m_ShapeLightParametricRadius, m_ShapeLightFalloffSize, m_ShapeLightParametricAngleOffset, m_ShapeLightParametricSides);
					break;
				case LightType.Sprite:
					m_LocalBounds = LightUtility.GenerateSpriteMesh(m_Mesh, m_LightCookieSprite);
					break;
				case LightType.Point:
					m_LocalBounds = LightUtility.GenerateParametricMesh(m_Mesh, 1.412135f, 0, 0, 4);
					break;
			}
		}

		internal void UpdateBoundingSphere()
		{
			if (isPointLight)
			{
				boundingSphere = new BoundingSphere(transform.position, m_PointLightOuterRadius);
				return;
			}

			var maxBound = transform.TransformPoint(Vector3.Max(m_LocalBounds.max, m_LocalBounds.max + (Vector3)m_ShapeLightFalloffOffset));
			var minBound = transform.TransformPoint(Vector3.Min(m_LocalBounds.min, m_LocalBounds.min + (Vector3)m_ShapeLightFalloffOffset));
			var center = 0.5f * (maxBound + minBound);
			var radius = Vector3.Magnitude(maxBound - center);
			boundingSphere = new BoundingSphere(center, radius);
		}

		internal bool IsLitLayer(int layer)
		{
			return m_ApplyToSortingLayers != null ? Array.IndexOf(m_ApplyToSortingLayers, layer) >= 0 : false;
		}

		private void Awake()
		{
			m_Mesh = new Mesh();
			UpdateMesh();
		}

		private void OnEnable()
		{
			m_PreviousLightCookieSprite = lightCookieSpriteInstanceID;
			Light2DManager.RegisterLight(this);
		}

		private void OnDisable()
		{
			Light2DManager.DeregisterLight(this);
		}

		private void LateUpdate()
		{
			if (m_LightType == LightType.Global)
				return;
			if (LightUtility.CheckForChange(m_ShapeLightFalloffSize, ref m_PreviousShapeLightFalloffSize) ||
				LightUtility.CheckForChange(m_ShapeLightParametricRadius, ref m_PreviousShapeLightParametricRadius) ||
				LightUtility.CheckForChange(m_ShapeLightParametricSides, ref m_PreviousShapeLightParametricSides) ||
				LightUtility.CheckForChange(m_ShapeLightParametricAngleOffset, ref m_PreviousShapeLightParametricAngleOffset) ||
				LightUtility.CheckForChange(lightCookieSpriteInstanceID, ref m_PreviousLightCookieSprite))
			{
				UpdateMesh();
			}

			UpdateBoundingSphere();
		}

		public Light2D()
		{
		}
#if UNITY_EDITOR
        internal List<Vector2> GetFalloffShape()
        {
            var shape = new List<Vector2>();
            var extrusionDir = LightUtility.GetFalloffShape(m_ShapePath);
            for (var i = 0; i < m_ShapePath.Length; i++)
            {
                shape.Add(new Vector2
                {
                    x = m_ShapePath[i].x + this.shapeLightFalloffSize * extrusionDir[i].x,
                    y = m_ShapePath[i].y + this.shapeLightFalloffSize * extrusionDir[i].y
                });
            }
            return shape;
        }
#endif
	}
}
