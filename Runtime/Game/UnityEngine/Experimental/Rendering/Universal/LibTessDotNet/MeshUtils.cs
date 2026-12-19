using System.Collections.Generic;

namespace UnityEngine.Experimental.Rendering.Universal.LibTessDotNet
{
	internal static class MeshUtils
	{
		public abstract class Pooled<T>
			where T : Pooled<T>, new()
		{
			private static Stack<T> _stack;
			public abstract void Reset();
			public virtual void OnFree()
			{
			}

			public static T Create()
			{
				if (_stack != null && _stack.Count > 0)
				{
					return _stack.Pop();
				}

				return new T();
			}

			public void Free()
			{
				OnFree();
				Reset();
				if (_stack == null)
				{
					_stack = new Stack<T>();
				}

				_stack.Push((T)this);
			}

			protected Pooled()
			{
			}
		}

		public class Vertex : Pooled<Vertex>
		{
			internal Vertex _prev;
			internal Vertex _next;
			internal Edge _anEdge;
			internal Vec3 _coords;
			internal float _s;
			internal float _t;
			internal PQHandle _pqHandle;
			internal int _n;
			internal object _data;
			public override void Reset()
			{
				_prev = _next = null;
				_anEdge = null;
				_coords = Vec3.Zero;
				_s = 0;
				_t = 0;
				_pqHandle = new PQHandle();
				_n = 0;
				_data = null;
			}

			public Vertex()
			{
			}
		}

		public class Face : Pooled<Face>
		{
			internal Face _prev;
			internal Face _next;
			internal Edge _anEdge;
			internal Face _trail;
			internal int _n;
			internal bool _marked;
			internal bool _inside;
			internal int VertsCount
			{
				get
				{
					int n = 0;
					var eCur = _anEdge;
					do
					{
						n++;
						eCur = eCur._Lnext;
					}
					while (eCur != _anEdge);
					return n;
				}
			}

			public override void Reset()
			{
				_prev = _next = null;
				_anEdge = null;
				_trail = null;
				_n = 0;
				_marked = false;
				_inside = false;
			}

			public Face()
			{
			}
		}

		public struct EdgePair
		{
			internal Edge _e;
			internal Edge _eSym;
			public static EdgePair Create()
			{
				var pair = new MeshUtils.EdgePair();
				pair._e = MeshUtils.Edge.Create();
				pair._e._pair = pair;
				pair._eSym = MeshUtils.Edge.Create();
				pair._eSym._pair = pair;
				return pair;
			}

			public void Reset()
			{
				_e = _eSym = null;
			}
		}

		public class Edge : Pooled<Edge>
		{
			internal EdgePair _pair;
			internal Edge _next;
			internal Edge _Sym;
			internal Edge _Onext;
			internal Edge _Lnext;
			internal Vertex _Org;
			internal Face _Lface;
			internal Tess.ActiveRegion _activeRegion;
			internal int _winding;
			internal Face _Rface
			{
				get
				{
					return _Sym._Lface;
				}

				set
				{
					_Sym._Lface = value;
				}
			}

			internal Vertex _Dst
			{
				get
				{
					return _Sym._Org;
				}

				set
				{
					_Sym._Org = value;
				}
			}

			internal Edge _Oprev
			{
				get
				{
					return _Sym._Lnext;
				}

				set
				{
					_Sym._Lnext = value;
				}
			}

			internal Edge _Lprev
			{
				get
				{
					return _Onext._Sym;
				}

				set
				{
					_Onext._Sym = value;
				}
			}

			internal Edge _Dprev
			{
				get
				{
					return _Lnext._Sym;
				}

				set
				{
					_Lnext._Sym = value;
				}
			}

			internal Edge _Rprev
			{
				get
				{
					return _Sym._Onext;
				}

				set
				{
					_Sym._Onext = value;
				}
			}

			internal Edge _Dnext
			{
				get
				{
					return _Rprev._Sym;
				}

				set
				{
					_Rprev._Sym = value;
				}
			}

			internal Edge _Rnext
			{
				get
				{
					return _Oprev._Sym;
				}

				set
				{
					_Oprev._Sym = value;
				}
			}

			internal static void EnsureFirst(ref Edge e)
			{
				if (e == e._pair._eSym)
				{
					e = e._Sym;
				}
			}

			public override void Reset()
			{
				_pair.Reset();
				_next = _Sym = _Onext = _Lnext = null;
				_Org = null;
				_Lface = null;
				_activeRegion = null;
				_winding = 0;
			}

			public Edge()
			{
			}
		}

		public const int Undef = -1;
		public static Edge MakeEdge(Edge eNext)
		{
			var pair = EdgePair.Create();
			var e = pair._e;
			var eSym = pair._eSym;
			Edge.EnsureFirst(ref eNext);
			var ePrev = eNext._Sym._next;
			eSym._next = ePrev;
			ePrev._Sym._next = e;
			e._next = eNext;
			eNext._Sym._next = eSym;
			e._Sym = eSym;
			e._Onext = e;
			e._Lnext = eSym;
			e._Org = null;
			e._Lface = null;
			e._winding = 0;
			e._activeRegion = null;
			eSym._Sym = e;
			eSym._Onext = eSym;
			eSym._Lnext = e;
			eSym._Org = null;
			eSym._Lface = null;
			eSym._winding = 0;
			eSym._activeRegion = null;
			return e;
		}

		public static void Splice(Edge a, Edge b)
		{
			var aOnext = a._Onext;
			var bOnext = b._Onext;
			aOnext._Sym._Lnext = b;
			bOnext._Sym._Lnext = a;
			a._Onext = bOnext;
			b._Onext = aOnext;
		}

		public static void MakeVertex(Edge eOrig, Vertex vNext)
		{
			var vNew = MeshUtils.Vertex.Create();
			var vPrev = vNext._prev;
			vNew._prev = vPrev;
			vPrev._next = vNew;
			vNew._next = vNext;
			vNext._prev = vNew;
			vNew._anEdge = eOrig;
			var e = eOrig;
			do
			{
				e._Org = vNew;
				e = e._Onext;
			}
			while (e != eOrig);
		}

		public static void MakeFace(Edge eOrig, Face fNext)
		{
			var fNew = MeshUtils.Face.Create();
			var fPrev = fNext._prev;
			fNew._prev = fPrev;
			fPrev._next = fNew;
			fNew._next = fNext;
			fNext._prev = fNew;
			fNew._anEdge = eOrig;
			fNew._trail = null;
			fNew._marked = false;
			fNew._inside = fNext._inside;
			var e = eOrig;
			do
			{
				e._Lface = fNew;
				e = e._Lnext;
			}
			while (e != eOrig);
		}

		public static void KillEdge(Edge eDel)
		{
			Edge.EnsureFirst(ref eDel);
			var eNext = eDel._next;
			var ePrev = eDel._Sym._next;
			eNext._Sym._next = ePrev;
			ePrev._Sym._next = eNext;
			eDel.Free();
		}

		public static void KillVertex(Vertex vDel, Vertex newOrg)
		{
			var eStart = vDel._anEdge;
			var e = eStart;
			do
			{
				e._Org = newOrg;
				e = e._Onext;
			}
			while (e != eStart);
			var vPrev = vDel._prev;
			var vNext = vDel._next;
			vNext._prev = vPrev;
			vPrev._next = vNext;
			vDel.Free();
		}

		public static void KillFace(Face fDel, Face newLFace)
		{
			var eStart = fDel._anEdge;
			var e = eStart;
			do
			{
				e._Lface = newLFace;
				e = e._Lnext;
			}
			while (e != eStart);
			var fPrev = fDel._prev;
			var fNext = fDel._next;
			fNext._prev = fPrev;
			fPrev._next = fNext;
			fDel.Free();
		}

		public static float FaceArea(Face f)
		{
			float area = 0;
			var e = f._anEdge;
			do
			{
				area += (e._Org._s - e._Dst._s) * (e._Org._t + e._Dst._t);
				e = e._Lnext;
			}
			while (e != f._anEdge);
			return area;
		}
	}
}
