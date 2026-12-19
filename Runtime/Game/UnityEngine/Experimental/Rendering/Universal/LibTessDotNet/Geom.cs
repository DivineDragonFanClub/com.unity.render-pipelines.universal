using System;
using System.Diagnostics;

namespace UnityEngine.Experimental.Rendering.Universal.LibTessDotNet
{
	internal static class Geom
	{
		public static bool IsWindingInside(WindingRule rule, int n)
		{
			switch (rule)
			{
				case WindingRule.EvenOdd:
					return (n & 1) == 1;
				case WindingRule.NonZero:
					return n != 0;
				case WindingRule.Positive:
					return n > 0;
				case WindingRule.Negative:
					return n < 0;
				case WindingRule.AbsGeqTwo:
					return n >= 2 || n <= -2;
			}

			throw new Exception("Wrong winding rule");
		}

		public static bool VertCCW(MeshUtils.Vertex u, MeshUtils.Vertex v, MeshUtils.Vertex w)
		{
			return (u._s * (v._t - w._t) + v._s * (w._t - u._t) + w._s * (u._t - v._t)) >= 0.0f;
		}

		public static bool VertEq(MeshUtils.Vertex lhs, MeshUtils.Vertex rhs)
		{
			return lhs._s == rhs._s && lhs._t == rhs._t;
		}

		public static bool VertLeq(MeshUtils.Vertex lhs, MeshUtils.Vertex rhs)
		{
			return (lhs._s < rhs._s) || (lhs._s == rhs._s && lhs._t <= rhs._t);
		}

		public static float EdgeEval(MeshUtils.Vertex u, MeshUtils.Vertex v, MeshUtils.Vertex w)
		{
			var gapL = v._s - u._s;
			var gapR = w._s - v._s;
			if (gapL + gapR > 0.0f)
			{
				if (gapL < gapR)
				{
					return (v._t - u._t) + (u._t - w._t) * (gapL / (gapL + gapR));
				}
				else
				{
					return (v._t - w._t) + (w._t - u._t) * (gapR / (gapL + gapR));
				}
			}

			return 0;
		}

		public static float EdgeSign(MeshUtils.Vertex u, MeshUtils.Vertex v, MeshUtils.Vertex w)
		{
			var gapL = v._s - u._s;
			var gapR = w._s - v._s;
			if (gapL + gapR > 0.0f)
			{
				return (v._t - w._t) * gapL + (v._t - u._t) * gapR;
			}

			return 0;
		}

		public static bool TransLeq(MeshUtils.Vertex lhs, MeshUtils.Vertex rhs)
		{
			return (lhs._t < rhs._t) || (lhs._t == rhs._t && lhs._s <= rhs._s);
		}

		public static float TransEval(MeshUtils.Vertex u, MeshUtils.Vertex v, MeshUtils.Vertex w)
		{
			var gapL = v._t - u._t;
			var gapR = w._t - v._t;
			if (gapL + gapR > 0.0f)
			{
				if (gapL < gapR)
				{
					return (v._s - u._s) + (u._s - w._s) * (gapL / (gapL + gapR));
				}
				else
				{
					return (v._s - w._s) + (w._s - u._s) * (gapR / (gapL + gapR));
				}
			}

			return 0;
		}

		public static float TransSign(MeshUtils.Vertex u, MeshUtils.Vertex v, MeshUtils.Vertex w)
		{
			var gapL = v._t - u._t;
			var gapR = w._t - v._t;
			if (gapL + gapR > 0.0f)
			{
				return (v._s - w._s) * gapL + (v._s - u._s) * gapR;
			}

			return 0;
		}

		public static bool EdgeGoesLeft(MeshUtils.Edge e)
		{
			return VertLeq(e._Dst, e._Org);
		}

		public static bool EdgeGoesRight(MeshUtils.Edge e)
		{
			return VertLeq(e._Org, e._Dst);
		}

		public static float VertL1dist(MeshUtils.Vertex u, MeshUtils.Vertex v)
		{
			return Math.Abs(u._s - v._s) + Math.Abs(u._t - v._t);
		}

		public static void AddWinding(MeshUtils.Edge eDst, MeshUtils.Edge eSrc)
		{
			eDst._winding += eSrc._winding;
			eDst._Sym._winding += eSrc._Sym._winding;
		}

		public static float Interpolate(float a, float x, float b, float y)
		{
			if (a < 0.0f)
			{
				a = 0.0f;
			}

			if (b < 0.0f)
			{
				b = 0.0f;
			}

			return ((a <= b) ? ((b == 0.0f) ? ((x + y) / 2.0f) : (x + (y - x) * (a / (a + b)))) : (y + (x - y) * (b / (a + b))));
		}

		private static void Swap(ref MeshUtils.Vertex a, ref MeshUtils.Vertex b)
		{
			var tmp = a;
			a = b;
			b = tmp;
		}

		public static void EdgeIntersect(MeshUtils.Vertex o1, MeshUtils.Vertex d1, MeshUtils.Vertex o2, MeshUtils.Vertex d2, MeshUtils.Vertex v)
		{
			if (!VertLeq(o1, d1))
			{
				Swap(ref o1, ref d1);
			}

			if (!VertLeq(o2, d2))
			{
				Swap(ref o2, ref d2);
			}

			if (!VertLeq(o1, o2))
			{
				Swap(ref o1, ref o2);
				Swap(ref d1, ref d2);
			}

			if (!VertLeq(o2, d1))
			{
				v._s = (o2._s + d1._s) / 2.0f;
			}
			else if (VertLeq(d1, d2))
			{
				var z1 = EdgeEval(o1, o2, d1);
				var z2 = EdgeEval(o2, d1, d2);
				if (z1 + z2 < 0.0f)
				{
					z1 = -z1;
					z2 = -z2;
				}

				v._s = Interpolate(z1, o2._s, z2, d1._s);
			}
			else
			{
				var z1 = EdgeSign(o1, o2, d1);
				var z2 = -EdgeSign(o1, d2, d1);
				if (z1 + z2 < 0.0f)
				{
					z1 = -z1;
					z2 = -z2;
				}

				v._s = Interpolate(z1, o2._s, z2, d2._s);
			}

			if (!TransLeq(o1, d1))
			{
				Swap(ref o1, ref d1);
			}

			if (!TransLeq(o2, d2))
			{
				Swap(ref o2, ref d2);
			}

			if (!TransLeq(o1, o2))
			{
				Swap(ref o1, ref o2);
				Swap(ref d1, ref d2);
			}

			if (!TransLeq(o2, d1))
			{
				v._t = (o2._t + d1._t) / 2.0f;
			}
			else if (TransLeq(d1, d2))
			{
				var z1 = TransEval(o1, o2, d1);
				var z2 = TransEval(o2, d1, d2);
				if (z1 + z2 < 0.0f)
				{
					z1 = -z1;
					z2 = -z2;
				}

				v._t = Interpolate(z1, o2._t, z2, d1._t);
			}
			else
			{
				var z1 = TransSign(o1, o2, d1);
				var z2 = -TransSign(o1, d2, d1);
				if (z1 + z2 < 0.0f)
				{
					z1 = -z1;
					z2 = -z2;
				}

				v._t = Interpolate(z1, o2._t, z2, d2._t);
			}
		}
	}
}
