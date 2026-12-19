namespace UnityEngine.Rendering.Universal
{
	public static class PostProcessUtils
	{
		private static class ShaderConstants
		{
			public static readonly int _Grain_Texture = Shader.PropertyToID("_Grain_Texture");
			public static readonly int _Grain_Params = Shader.PropertyToID("_Grain_Params");
			public static readonly int _Grain_TilingParams = Shader.PropertyToID("_Grain_TilingParams");
			public static readonly int _BlueNoise_Texture = Shader.PropertyToID("_BlueNoise_Texture");
			public static readonly int _Dithering_Params = Shader.PropertyToID("_Dithering_Params");
			public static readonly int _SourceSize = Shader.PropertyToID("_SourceSize");
		}

		public static int ConfigureDithering(PostProcessData data, int index, Camera camera, Material material)
		{
			return ConfigureDithering(data, index, camera.pixelWidth, camera.pixelHeight, material);
		}

		public static int ConfigureDithering(PostProcessData data, int index, int cameraPixelWidth, int cameraPixelHeight, Material material)
		{
			var blueNoise = data.textures.blueNoise16LTex;
			if (blueNoise == null || blueNoise.Length == 0)
				return 0;
			if (++index >= blueNoise.Length)
				index = 0;
			float rndOffsetX = Random.value;
			float rndOffsetY = Random.value;
			var noiseTex = blueNoise[index];
			material.SetTexture(ShaderConstants._BlueNoise_Texture, noiseTex);
			material.SetVector(ShaderConstants._Dithering_Params, new Vector4(cameraPixelWidth / (float)noiseTex.width, cameraPixelHeight / (float)noiseTex.height, rndOffsetX, rndOffsetY));
			return index;
		}

		public static void ConfigureFilmGrain(PostProcessData data, FilmGrain settings, Camera camera, Material material)
		{
			ConfigureFilmGrain(data, settings, camera.pixelWidth, camera.pixelHeight, material);
		}

		public static void ConfigureFilmGrain(PostProcessData data, FilmGrain settings, int cameraPixelWidth, int cameraPixelHeight, Material material)
		{
			var texture = settings.texture.value;
			if (settings.type.value != FilmGrainLookup.Custom)
				texture = data.textures.filmGrainTex[(int)settings.type.value];
			float offsetX = Random.value;
			float offsetY = Random.value;
			var tilingParams = texture == null ? Vector4.zero : new Vector4(cameraPixelWidth / (float)texture.width, cameraPixelHeight / (float)texture.height, offsetX, offsetY);
			material.SetTexture(ShaderConstants._Grain_Texture, texture);
			material.SetVector(ShaderConstants._Grain_Params, new Vector2(settings.intensity.value * 4f, settings.response.value));
			material.SetVector(ShaderConstants._Grain_TilingParams, tilingParams);
		}

		internal static void SetSourceSize(CommandBuffer cmd, RenderTextureDescriptor desc)
		{
			float width = desc.width;
			float height = desc.height;
			if (desc.useDynamicScale)
			{
				width *= ScalableBufferManager.widthScaleFactor;
				height *= ScalableBufferManager.heightScaleFactor;
			}

			cmd.SetGlobalVector(ShaderConstants._SourceSize, new Vector4(width, height, 1.0f / width, 1.0f / height));
		}
	}
}
