namespace UnityEngine.Rendering.Universal.Custom
{
	public sealed class DrawObjectCategoryInfo
	{
		private static bool[] s_DrawObjectVisibilities;
		public static int GetNoOverrideStateIndexBegin()
		{
			return 4;
		}

		public static void Initialize()
		{
			if (s_DrawObjectVisibilities == null)
			{
				s_DrawObjectVisibilities = new bool[(int)DrawObjectCategory._Count];
			}

			for (int i = 0; i < s_DrawObjectVisibilities.Length; i++)
			{
				s_DrawObjectVisibilities[i] = true;
			}

			s_DrawObjectVisibilities[(int)DrawObjectCategory.ShadowModel] = false;
			s_DrawObjectVisibilities[(int)DrawObjectCategory.Silhouette] = false;
		}

		public static bool IsVisible(DrawObjectCategory category)
		{
			if (s_DrawObjectVisibilities != null && (int)category < s_DrawObjectVisibilities.Length)
			{
				return s_DrawObjectVisibilities[(int)category];
			}

			return false;
		}

		public static void SetVisibility(DrawObjectCategory category, bool visibility)
		{
			if (s_DrawObjectVisibilities != null && (int)category < s_DrawObjectVisibilities.Length)
			{
				s_DrawObjectVisibilities[(int)category] = visibility;
			}
		}

		public DrawObjectCategoryInfo()
		{
		}
	}
}
