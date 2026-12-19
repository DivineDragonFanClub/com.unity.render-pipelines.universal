using UnityEngine.Scripting.APIUpdating;
using System;
using UnityEngine.Rendering.Universal;

namespace UnityEngine.Experimental.Rendering.Universal
{
	[MovedFrom("UnityEngine.Experimental.Rendering.LWRP")]
	[Serializable]
	public struct Light2DBlendStyle
	{
		internal enum TextureChannel
		{
			None,
			R,
			G,
			B,
			A,
			OneMinusR,
			OneMinusG,
			OneMinusB,
			OneMinusA
		}

		internal struct MaskChannelFilter
		{
			public Vector4 mask { readonly get; private set; }
			public Vector4 inverted { readonly get; private set; }

			public MaskChannelFilter(Vector4 m, Vector4 i)
			{
				mask = m;
				inverted = i;
			}
		}

		internal enum BlendMode
		{
			Additive = 0,
			Multiply = 1,
			Subtractive = 2,
			Custom = 99
		}

		[Serializable]
		internal struct BlendFactors
		{
			public float multiplicative;
			public float additive;
		}

		public string name;
		[SerializeField]
		internal TextureChannel maskTextureChannel;
		[Range(0.01f, 1.0f)]
		[SerializeField]
		internal float renderTextureScale;
		[SerializeField]
		internal BlendMode blendMode;
		[SerializeField]
		internal BlendFactors customBlendFactors;
		internal bool isDirty { readonly get; set; }
		internal bool hasRenderTarget { readonly get; set; }

		internal RenderTargetHandle renderTargetHandle;
		internal Vector2 blendFactors
		{
			get
			{
				var result = new Vector2();
				switch (blendMode)
				{
					case BlendMode.Additive:
						result.x = 0.0f;
						result.y = 1.0f;
						break;
					case BlendMode.Multiply:
						result.x = 1.0f;
						result.y = 0.0f;
						break;
					case BlendMode.Subtractive:
						result.x = 0.0f;
						result.y = -1.0f;
						break;
					case BlendMode.Custom:
						result.x = customBlendFactors.multiplicative;
						result.y = customBlendFactors.additive;
						break;
					default:
						result = Vector2.zero;
						break;
				}

				return result;
			}
		}

		internal MaskChannelFilter maskTextureChannelFilter
		{
			get
			{
				switch (maskTextureChannel)
				{
					case TextureChannel.R:
						return new MaskChannelFilter(new Vector4(1, 0, 0, 0), new Vector4(0, 0, 0, 0));
					case TextureChannel.OneMinusR:
						return new MaskChannelFilter(new Vector4(1, 0, 0, 0), new Vector4(1, 0, 0, 0));
					case TextureChannel.G:
						return new MaskChannelFilter(new Vector4(0, 1, 0, 0), new Vector4(0, 0, 0, 0));
					case TextureChannel.OneMinusG:
						return new MaskChannelFilter(new Vector4(0, 1, 0, 0), new Vector4(0, 1, 0, 0));
					case TextureChannel.B:
						return new MaskChannelFilter(new Vector4(0, 0, 1, 0), new Vector4(0, 0, 0, 0));
					case TextureChannel.OneMinusB:
						return new MaskChannelFilter(new Vector4(0, 0, 1, 0), new Vector4(0, 0, 1, 0));
					case TextureChannel.A:
						return new MaskChannelFilter(new Vector4(0, 0, 0, 1), new Vector4(0, 0, 0, 0));
					case TextureChannel.OneMinusA:
						return new MaskChannelFilter(new Vector4(0, 0, 0, 1), new Vector4(0, 0, 0, 1));
					case TextureChannel.None:
					default:
						return new MaskChannelFilter(Vector4.zero, Vector4.zero);
				}
			}
		}
	}
}
