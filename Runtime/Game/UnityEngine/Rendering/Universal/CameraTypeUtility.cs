namespace UnityEngine.Rendering.Universal
{
	internal static class CameraTypeUtility
	{
		private static string[] s_CameraTypeNames = System.Linq.Enumerable.ToArray<string>(System.Enum.GetNames(typeof(CameraRenderType)));
		public static string GetName(this CameraRenderType type)
		{
			int typeInt = (int)type;
			if (typeInt < 0 || typeInt >= s_CameraTypeNames.Length)
				typeInt = (int)CameraRenderType.Base;
			return s_CameraTypeNames[typeInt];
		}
	}
}
