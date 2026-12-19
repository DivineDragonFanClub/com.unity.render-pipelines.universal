namespace UnityEngine.Rendering.Universal.Custom
{
	[ExecuteAlways]
	public sealed class CustomEnvSet : MonoBehaviour
	{
		public ReflectionProbe[] reflectionProbes;
		private void OnEnable()
		{
			CustomEnvSetManager.instance.Register(this);
		}

		private void OnDisable()
		{
			CustomEnvSetManager.instance.Unregister(this);
		}

		public CustomEnvSet()
		{
		}
	}
}
