namespace UnityEngine.Rendering.Universal
{
	[RequireComponent(typeof(Light))]
	[DisallowMultipleComponent]
	public class UniversalAdditionalLightData : MonoBehaviour
	{
		[Tooltip("Controls the usage of pipeline settings.")]
		[SerializeField]
		private bool m_UsePipelineSettings = true;
		[SerializeField]
		private float m_CustomIntensity = 1f;
		public static readonly int CustomMode_Default = 0;
		public static readonly int CustomMode_Batch = 1;
		[SerializeField]
		private int m_CustomMode = CustomMode_Default;
		public bool usePipelineSettings
		{
			get
			{
				return m_UsePipelineSettings;
			}

			set
			{
				m_UsePipelineSettings = value;
			}
		}

		public float customIntensity
		{
			get
			{
				return m_CustomIntensity;
			}

			set
			{
				m_CustomIntensity = value;
			}
		}

		public int customMode
		{
			get
			{
				return m_CustomMode;
			}

			set
			{
				m_CustomMode = value;
			}
		}

		public UniversalAdditionalLightData()
		{
		}
	}
}
