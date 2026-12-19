using UnityEngine.Scripting.APIUpdating;
using System;

namespace UnityEngine.Rendering.Universal
{
	[MovedFrom("UnityEngine.Rendering.LWRP")]
	[Serializable]
	public class StencilStateData
	{
		public bool overrideStencilState;
		public int stencilReference;
		public CompareFunction stencilCompareFunction = CompareFunction.Always;
		public StencilOp passOperation;
		public StencilOp failOperation;
		public StencilOp zFailOperation;
		public StencilStateData()
		{
		}
	}
}
