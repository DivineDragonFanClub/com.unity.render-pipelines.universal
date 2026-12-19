using System;

namespace UnityEngine.Experimental.Rendering.Universal.LibTessDotNet
{
	internal class Tess
	{
		internal class ActiveRegion
		{
			internal MeshUtils.Edge _eUp;
			internal Dict<ActiveRegion>.Node _nodeUp;
			internal int _windingNumber;
			internal bool _inside;
			internal bool _sentinel;
			internal bool _dirty;
			internal bool _fixUpperEdge;
			public ActiveRegion()
			{
			}
		}

		private Mesh _mesh;
		private Vec3 _normal;
		private Vec3 _sUnit;
		private Vec3 _tUnit;
		private float _bminX;
		private float _bminY;
		private float _bmaxX;
		private float _bmaxY;
		private WindingRule _windingRule;
		private Dict<ActiveRegion> _dict;
		private PriorityQueue<MeshUtils.Vertex> _pq;
		private MeshUtils.Vertex _event;
		private CombineCallback _combineCallback;
		private ContourVertex[] _vertices;
		private int _vertexCount;
		private int[] _elements;
		private int _elementCount;
		public float SUnitX = 1;
		public float SUnitY = 0;
		public float SentinelCoord = 4e30f;
		public bool NoEmptyPolygons = false;
		public bool UsePooling = false;
		public Vec3 Normal
		{
			get
			{
				return _normal;
			}

			set
			{
				_normal = value;
			}
		}

		public ContourVertex[] Vertices
		{
			get
			{
				return _vertices;
			}
		}

		public int VertexCount
		{
			get
			{
				return _vertexCount;
			}
		}

		public int[] Elements
		{
			get
			{
				return _elements;
			}
		}

		public int ElementCount
		{
			get
			{
				return _elementCount;
			}
		}

		private ActiveRegion RegionBelow(ActiveRegion reg)
		{
			return reg._nodeUp._prev._key;
		}

		private ActiveRegion RegionAbove(ActiveRegion reg)
		{
			return reg._nodeUp._next._key;
		}

		private bool EdgeLeq(ActiveRegion reg1, ActiveRegion reg2)
		{
			var e1 = reg1._eUp;
			var e2 = reg2._eUp;
			if (e1._Dst == _event)
			{
				if (e2._Dst == _event)
				{
					if (Geom.VertLeq(e1._Org, e2._Org))
					{
						return Geom.EdgeSign(e2._Dst, e1._Org, e2._Org) <= 0.0f;
					}

					return Geom.EdgeSign(e1._Dst, e2._Org, e1._Org) >= 0.0f;
				}

				return Geom.EdgeSign(e2._Dst, _event, e2._Org) <= 0.0f;
			}

			if (e2._Dst == _event)
			{
				return Geom.EdgeSign(e1._Dst, _event, e1._Org) >= 0.0f;
			}

			var t1 = Geom.EdgeEval(e1._Dst, _event, e1._Org);
			var t2 = Geom.EdgeEval(e2._Dst, _event, e2._Org);
			return (t1 >= t2);
		}

		private void DeleteRegion(ActiveRegion reg)
		{
			if (reg._fixUpperEdge)
			{
			}

			reg._eUp._activeRegion = null;
			_dict.Remove(reg._nodeUp);
		}

		private void FixUpperEdge(ActiveRegion reg, MeshUtils.Edge newEdge)
		{
			_mesh.Delete(reg._eUp);
			reg._fixUpperEdge = false;
			reg._eUp = newEdge;
			newEdge._activeRegion = reg;
		}

		private ActiveRegion TopLeftRegion(ActiveRegion reg)
		{
			var org = reg._eUp._Org;
			do
			{
				reg = RegionAbove(reg);
			}
			while (reg._eUp._Org == org);
			if (reg._fixUpperEdge)
			{
				var e = _mesh.Connect(RegionBelow(reg)._eUp._Sym, reg._eUp._Lnext);
				FixUpperEdge(reg, e);
				reg = RegionAbove(reg);
			}

			return reg;
		}

		private ActiveRegion TopRightRegion(ActiveRegion reg)
		{
			var dst = reg._eUp._Dst;
			do
			{
				reg = RegionAbove(reg);
			}
			while (reg._eUp._Dst == dst);
			return reg;
		}

		private ActiveRegion AddRegionBelow(ActiveRegion regAbove, MeshUtils.Edge eNewUp)
		{
			var regNew = new ActiveRegion();
			regNew._eUp = eNewUp;
			regNew._nodeUp = _dict.InsertBefore(regAbove._nodeUp, regNew);
			regNew._fixUpperEdge = false;
			regNew._sentinel = false;
			regNew._dirty = false;
			eNewUp._activeRegion = regNew;
			return regNew;
		}

		private void ComputeWinding(ActiveRegion reg)
		{
			reg._windingNumber = RegionAbove(reg)._windingNumber + reg._eUp._winding;
			reg._inside = Geom.IsWindingInside(_windingRule, reg._windingNumber);
		}

		private void FinishRegion(ActiveRegion reg)
		{
			var e = reg._eUp;
			var f = e._Lface;
			f._inside = reg._inside;
			f._anEdge = e;
			DeleteRegion(reg);
		}

		private MeshUtils.Edge FinishLeftRegions(ActiveRegion regFirst, ActiveRegion regLast)
		{
			var regPrev = regFirst;
			var ePrev = regFirst._eUp;
			while (regPrev != regLast)
			{
				regPrev._fixUpperEdge = false;
				var reg = RegionBelow(regPrev);
				var e = reg._eUp;
				if (e._Org != ePrev._Org)
				{
					if (!reg._fixUpperEdge)
					{
						FinishRegion(regPrev);
						break;
					}

					e = _mesh.Connect(ePrev._Lprev, e._Sym);
					FixUpperEdge(reg, e);
				}

				if (ePrev._Onext != e)
				{
					_mesh.Splice(e._Oprev, e);
					_mesh.Splice(ePrev, e);
				}

				FinishRegion(regPrev);
				ePrev = reg._eUp;
				regPrev = reg;
			}

			return ePrev;
		}

		private void AddRightEdges(ActiveRegion regUp, MeshUtils.Edge eFirst, MeshUtils.Edge eLast, MeshUtils.Edge eTopLeft, bool cleanUp)
		{
			bool firstTime = true;
			var e = eFirst;
			do
			{
				AddRegionBelow(regUp, e._Sym);
				e = e._Onext;
			}
			while (e != eLast);
			if (eTopLeft == null)
			{
				eTopLeft = RegionBelow(regUp)._eUp._Rprev;
			}

			ActiveRegion regPrev = regUp, reg;
			var ePrev = eTopLeft;
			while (true)
			{
				reg = RegionBelow(regPrev);
				e = reg._eUp._Sym;
				if (e._Org != ePrev._Org)
					break;
				if (e._Onext != ePrev)
				{
					_mesh.Splice(e._Oprev, e);
					_mesh.Splice(ePrev._Oprev, e);
				}

				reg._windingNumber = regPrev._windingNumber - e._winding;
				reg._inside = Geom.IsWindingInside(_windingRule, reg._windingNumber);
				regPrev._dirty = true;
				if (!firstTime && CheckForRightSplice(regPrev))
				{
					Geom.AddWinding(e, ePrev);
					DeleteRegion(regPrev);
					_mesh.Delete(ePrev);
				}

				firstTime = false;
				regPrev = reg;
				ePrev = e;
			}

			regPrev._dirty = true;
			if (cleanUp)
			{
				WalkDirtyRegions(regPrev);
			}
		}

		private void SpliceMergeVertices(MeshUtils.Edge e1, MeshUtils.Edge e2)
		{
			_mesh.Splice(e1, e2);
		}

		private void VertexWeights(MeshUtils.Vertex isect, MeshUtils.Vertex org, MeshUtils.Vertex dst, out float w0, out float w1)
		{
			var t1 = Geom.VertL1dist(org, isect);
			var t2 = Geom.VertL1dist(dst, isect);
			w0 = (t2 / (t1 + t2)) / 2.0f;
			w1 = (t1 / (t1 + t2)) / 2.0f;
			isect._coords.X += w0 * org._coords.X + w1 * dst._coords.X;
			isect._coords.Y += w0 * org._coords.Y + w1 * dst._coords.Y;
			isect._coords.Z += w0 * org._coords.Z + w1 * dst._coords.Z;
		}

		private void GetIntersectData(MeshUtils.Vertex isect, MeshUtils.Vertex orgUp, MeshUtils.Vertex dstUp, MeshUtils.Vertex orgLo, MeshUtils.Vertex dstLo)
		{
			isect._coords = Vec3.Zero;
			float w0, w1, w2, w3;
			VertexWeights(isect, orgUp, dstUp, out w0, out w1);
			VertexWeights(isect, orgLo, dstLo, out w2, out w3);
			if (_combineCallback != null)
			{
				isect._data = _combineCallback(isect._coords, new object[] { orgUp._data, dstUp._data, orgLo._data, dstLo._data }, new float[] { w0, w1, w2, w3 });
			}
		}

		private bool CheckForRightSplice(ActiveRegion regUp)
		{
			var regLo = RegionBelow(regUp);
			var eUp = regUp._eUp;
			var eLo = regLo._eUp;
			if (Geom.VertLeq(eUp._Org, eLo._Org))
			{
				if (Geom.EdgeSign(eLo._Dst, eUp._Org, eLo._Org) > 0.0f)
				{
					return false;
				}

				if (!Geom.VertEq(eUp._Org, eLo._Org))
				{
					_mesh.SplitEdge(eLo._Sym);
					_mesh.Splice(eUp, eLo._Oprev);
					regUp._dirty = regLo._dirty = true;
				}
				else if (eUp._Org != eLo._Org)
				{
					_pq.Remove(eUp._Org._pqHandle);
					SpliceMergeVertices(eLo._Oprev, eUp);
				}
			}
			else
			{
				if (Geom.EdgeSign(eUp._Dst, eLo._Org, eUp._Org) < 0.0f)
				{
					return false;
				}

				RegionAbove(regUp)._dirty = regUp._dirty = true;
				_mesh.SplitEdge(eUp._Sym);
				_mesh.Splice(eLo._Oprev, eUp);
			}

			return true;
		}

		private bool CheckForLeftSplice(ActiveRegion regUp)
		{
			var regLo = RegionBelow(regUp);
			var eUp = regUp._eUp;
			var eLo = regLo._eUp;
			if (Geom.VertLeq(eUp._Dst, eLo._Dst))
			{
				if (Geom.EdgeSign(eUp._Dst, eLo._Dst, eUp._Org) < 0.0f)
				{
					return false;
				}

				RegionAbove(regUp)._dirty = regUp._dirty = true;
				var e = _mesh.SplitEdge(eUp);
				_mesh.Splice(eLo._Sym, e);
				e._Lface._inside = regUp._inside;
			}
			else
			{
				if (Geom.EdgeSign(eLo._Dst, eUp._Dst, eLo._Org) > 0.0f)
				{
					return false;
				}

				regUp._dirty = regLo._dirty = true;
				var e = _mesh.SplitEdge(eLo);
				_mesh.Splice(eUp._Lnext, eLo._Sym);
				e._Rface._inside = regUp._inside;
			}

			return true;
		}

		private bool CheckForIntersect(ActiveRegion regUp)
		{
			var regLo = RegionBelow(regUp);
			var eUp = regUp._eUp;
			var eLo = regLo._eUp;
			var orgUp = eUp._Org;
			var orgLo = eLo._Org;
			var dstUp = eUp._Dst;
			var dstLo = eLo._Dst;
			if (orgUp == orgLo)
			{
				return false;
			}

			var tMinUp = Math.Min(orgUp._t, dstUp._t);
			var tMaxLo = Math.Max(orgLo._t, dstLo._t);
			if (tMinUp > tMaxLo)
			{
				return false;
			}

			if (Geom.VertLeq(orgUp, orgLo))
			{
				if (Geom.EdgeSign(dstLo, orgUp, orgLo) > 0.0f)
				{
					return false;
				}
			}
			else
			{
				if (Geom.EdgeSign(dstUp, orgLo, orgUp) < 0.0f)
				{
					return false;
				}
			}

			var isect = MeshUtils.Vertex.Create();
			Geom.EdgeIntersect(dstUp, orgUp, dstLo, orgLo, isect);
			if (Geom.VertLeq(isect, _event))
			{
				isect._s = _event._s;
				isect._t = _event._t;
			}

			var orgMin = Geom.VertLeq(orgUp, orgLo) ? orgUp : orgLo;
			if (Geom.VertLeq(orgMin, isect))
			{
				isect._s = orgMin._s;
				isect._t = orgMin._t;
			}

			if (Geom.VertEq(isect, orgUp) || Geom.VertEq(isect, orgLo))
			{
				CheckForRightSplice(regUp);
				return false;
			}

			if ((!Geom.VertEq(dstUp, _event) && Geom.EdgeSign(dstUp, _event, isect) >= 0.0f) || (!Geom.VertEq(dstLo, _event) && Geom.EdgeSign(dstLo, _event, isect) <= 0.0f))
			{
				if (dstLo == _event)
				{
					_mesh.SplitEdge(eUp._Sym);
					_mesh.Splice(eLo._Sym, eUp);
					regUp = TopLeftRegion(regUp);
					eUp = RegionBelow(regUp)._eUp;
					FinishLeftRegions(RegionBelow(regUp), regLo);
					AddRightEdges(regUp, eUp._Oprev, eUp, eUp, true);
					return true;
				}

				if (dstUp == _event)
				{
					_mesh.SplitEdge(eLo._Sym);
					_mesh.Splice(eUp._Lnext, eLo._Oprev);
					regLo = regUp;
					regUp = TopRightRegion(regUp);
					var e = RegionBelow(regUp)._eUp._Rprev;
					regLo._eUp = eLo._Oprev;
					eLo = FinishLeftRegions(regLo, null);
					AddRightEdges(regUp, eLo._Onext, eUp._Rprev, e, true);
					return true;
				}

				if (Geom.EdgeSign(dstUp, _event, isect) >= 0.0f)
				{
					RegionAbove(regUp)._dirty = regUp._dirty = true;
					_mesh.SplitEdge(eUp._Sym);
					eUp._Org._s = _event._s;
					eUp._Org._t = _event._t;
				}

				if (Geom.EdgeSign(dstLo, _event, isect) <= 0.0f)
				{
					regUp._dirty = regLo._dirty = true;
					_mesh.SplitEdge(eLo._Sym);
					eLo._Org._s = _event._s;
					eLo._Org._t = _event._t;
				}

				return false;
			}

			_mesh.SplitEdge(eUp._Sym);
			_mesh.SplitEdge(eLo._Sym);
			_mesh.Splice(eLo._Oprev, eUp);
			eUp._Org._s = isect._s;
			eUp._Org._t = isect._t;
			eUp._Org._pqHandle = _pq.Insert(eUp._Org);
			if (eUp._Org._pqHandle._handle == PQHandle.Invalid)
			{
				throw new InvalidOperationException("PQHandle should not be invalid");
			}

			GetIntersectData(eUp._Org, orgUp, dstUp, orgLo, dstLo);
			RegionAbove(regUp)._dirty = regUp._dirty = regLo._dirty = true;
			return false;
		}

		private void WalkDirtyRegions(ActiveRegion regUp)
		{
			var regLo = RegionBelow(regUp);
			MeshUtils.Edge eUp, eLo;
			while (true)
			{
				while (regLo._dirty)
				{
					regUp = regLo;
					regLo = RegionBelow(regLo);
				}

				if (!regUp._dirty)
				{
					regLo = regUp;
					regUp = RegionAbove(regUp);
					if (regUp == null || !regUp._dirty)
					{
						return;
					}
				}

				regUp._dirty = false;
				eUp = regUp._eUp;
				eLo = regLo._eUp;
				if (eUp._Dst != eLo._Dst)
				{
					if (CheckForLeftSplice(regUp))
					{
						if (regLo._fixUpperEdge)
						{
							DeleteRegion(regLo);
							_mesh.Delete(eLo);
							regLo = RegionBelow(regUp);
							eLo = regLo._eUp;
						}
						else if (regUp._fixUpperEdge)
						{
							DeleteRegion(regUp);
							_mesh.Delete(eUp);
							regUp = RegionAbove(regLo);
							eUp = regUp._eUp;
						}
					}
				}

				if (eUp._Org != eLo._Org)
				{
					if (eUp._Dst != eLo._Dst && !regUp._fixUpperEdge && !regLo._fixUpperEdge && (eUp._Dst == _event || eLo._Dst == _event))
					{
						if (CheckForIntersect(regUp))
						{
							return;
						}
					}
					else
					{
						CheckForRightSplice(regUp);
					}
				}

				if (eUp._Org == eLo._Org && eUp._Dst == eLo._Dst)
				{
					Geom.AddWinding(eLo, eUp);
					DeleteRegion(regUp);
					_mesh.Delete(eUp);
					regUp = RegionAbove(regLo);
				}
			}
		}

		private void ConnectRightVertex(ActiveRegion regUp, MeshUtils.Edge eBottomLeft)
		{
			var eTopLeft = eBottomLeft._Onext;
			var regLo = RegionBelow(regUp);
			var eUp = regUp._eUp;
			var eLo = regLo._eUp;
			bool degenerate = false;
			if (eUp._Dst != eLo._Dst)
			{
				CheckForIntersect(regUp);
			}

			if (Geom.VertEq(eUp._Org, _event))
			{
				_mesh.Splice(eTopLeft._Oprev, eUp);
				regUp = TopLeftRegion(regUp);
				eTopLeft = RegionBelow(regUp)._eUp;
				FinishLeftRegions(RegionBelow(regUp), regLo);
				degenerate = true;
			}

			if (Geom.VertEq(eLo._Org, _event))
			{
				_mesh.Splice(eBottomLeft, eLo._Oprev);
				eBottomLeft = FinishLeftRegions(regLo, null);
				degenerate = true;
			}

			if (degenerate)
			{
				AddRightEdges(regUp, eBottomLeft._Onext, eTopLeft, eTopLeft, true);
				return;
			}

			MeshUtils.Edge eNew;
			if (Geom.VertLeq(eLo._Org, eUp._Org))
			{
				eNew = eLo._Oprev;
			}
			else
			{
				eNew = eUp;
			}

			eNew = _mesh.Connect(eBottomLeft._Lprev, eNew);
			AddRightEdges(regUp, eNew, eNew._Onext, eNew._Onext, false);
			eNew._Sym._activeRegion._fixUpperEdge = true;
			WalkDirtyRegions(regUp);
		}

		private void ConnectLeftDegenerate(ActiveRegion regUp, MeshUtils.Vertex vEvent)
		{
			var e = regUp._eUp;
			if (Geom.VertEq(e._Org, vEvent))
			{
				throw new InvalidOperationException("Vertices should have been merged before");
			}

			if (!Geom.VertEq(e._Dst, vEvent))
			{
				_mesh.SplitEdge(e._Sym);
				if (regUp._fixUpperEdge)
				{
					_mesh.Delete(e._Onext);
					regUp._fixUpperEdge = false;
				}

				_mesh.Splice(vEvent._anEdge, e);
				SweepEvent(vEvent);
				return;
			}

			throw new InvalidOperationException("Vertices should have been merged before");
		}

		private void ConnectLeftVertex(MeshUtils.Vertex vEvent)
		{
			var tmp = new ActiveRegion();
			tmp._eUp = vEvent._anEdge._Sym;
			var regUp = _dict.Find(tmp).Key;
			var regLo = RegionBelow(regUp);
			if (regLo == null)
			{
				return;
			}

			var eUp = regUp._eUp;
			var eLo = regLo._eUp;
			if (Geom.EdgeSign(eUp._Dst, vEvent, eUp._Org) == 0.0f)
			{
				ConnectLeftDegenerate(regUp, vEvent);
				return;
			}

			var reg = Geom.VertLeq(eLo._Dst, eUp._Dst) ? regUp : regLo;
			if (regUp._inside || reg._fixUpperEdge)
			{
				MeshUtils.Edge eNew;
				if (reg == regUp)
				{
					eNew = _mesh.Connect(vEvent._anEdge._Sym, eUp._Lnext);
				}
				else
				{
					eNew = _mesh.Connect(eLo._Dnext, vEvent._anEdge)._Sym;
				}

				if (reg._fixUpperEdge)
				{
					FixUpperEdge(reg, eNew);
				}
				else
				{
					ComputeWinding(AddRegionBelow(regUp, eNew));
				}

				SweepEvent(vEvent);
			}
			else
			{
				AddRightEdges(regUp, vEvent._anEdge, vEvent._anEdge, null, true);
			}
		}

		private void SweepEvent(MeshUtils.Vertex vEvent)
		{
			_event = vEvent;
			var e = vEvent._anEdge;
			while (e._activeRegion == null)
			{
				e = e._Onext;
				if (e == vEvent._anEdge)
				{
					ConnectLeftVertex(vEvent);
					return;
				}
			}

			var regUp = TopLeftRegion(e._activeRegion);
			var reg = RegionBelow(regUp);
			var eTopLeft = reg._eUp;
			var eBottomLeft = FinishLeftRegions(reg, null);
			if (eBottomLeft._Onext == eTopLeft)
			{
				ConnectRightVertex(regUp, eBottomLeft);
			}
			else
			{
				AddRightEdges(regUp, eBottomLeft._Onext, eTopLeft, eTopLeft, true);
			}
		}

		private void AddSentinel(float smin, float smax, float t)
		{
			var e = _mesh.MakeEdge();
			e._Org._s = smax;
			e._Org._t = t;
			e._Dst._s = smin;
			e._Dst._t = t;
			_event = e._Dst;
			var reg = new ActiveRegion();
			reg._eUp = e;
			reg._windingNumber = 0;
			reg._inside = false;
			reg._fixUpperEdge = false;
			reg._sentinel = true;
			reg._dirty = false;
			reg._nodeUp = _dict.Insert(reg);
		}

		private void InitEdgeDict()
		{
			_dict = new Dict<ActiveRegion>(EdgeLeq);
			AddSentinel(-SentinelCoord, SentinelCoord, -SentinelCoord);
			AddSentinel(-SentinelCoord, SentinelCoord, +SentinelCoord);
		}

		private void DoneEdgeDict()
		{
			ActiveRegion reg;
			while ((reg = _dict.Min().Key) != null)
			{
				reg._eUp._activeRegion = null;
				_dict.Remove(reg._nodeUp);
			}

			_dict = null;
		}

		private void RemoveDegenerateEdges()
		{
			MeshUtils.Edge eHead = _mesh._eHead, e, eNext, eLnext;
			for (e = eHead._next; e != eHead; e = eNext)
			{
				eNext = e._next;
				eLnext = e._Lnext;
				if (Geom.VertEq(e._Org, e._Dst) && e._Lnext._Lnext != e)
				{
					SpliceMergeVertices(eLnext, e);
					_mesh.Delete(e);
					e = eLnext;
					eLnext = e._Lnext;
				}

				if (eLnext._Lnext == e)
				{
					if (eLnext != e)
					{
						if (eLnext == eNext || eLnext == eNext._Sym)
						{
							eNext = eNext._next;
						}

						_mesh.Delete(eLnext);
					}

					if (e == eNext || e == eNext._Sym)
					{
						eNext = eNext._next;
					}

					_mesh.Delete(e);
				}
			}
		}

		private void InitPriorityQ()
		{
			MeshUtils.Vertex vHead = _mesh._vHead, v;
			int vertexCount = 0;
			for (v = vHead._next; v != vHead; v = v._next)
			{
				vertexCount++;
			}

			vertexCount += 8;
			_pq = new PriorityQueue<MeshUtils.Vertex>(vertexCount, Geom.VertLeq);
			vHead = _mesh._vHead;
			for (v = vHead._next; v != vHead; v = v._next)
			{
				v._pqHandle = _pq.Insert(v);
				if (v._pqHandle._handle == PQHandle.Invalid)
				{
					throw new InvalidOperationException("PQHandle should not be invalid");
				}
			}

			_pq.Init();
		}

		private void DonePriorityQ()
		{
			_pq = null;
		}

		private void RemoveDegenerateFaces()
		{
			MeshUtils.Face f, fNext;
			MeshUtils.Edge e;
			for (f = _mesh._fHead._next; f != _mesh._fHead; f = fNext)
			{
				fNext = f._next;
				e = f._anEdge;
				if (e._Lnext._Lnext == e)
				{
					Geom.AddWinding(e._Onext, e);
					_mesh.Delete(e);
				}
			}
		}

		protected void ComputeInterior()
		{
			RemoveDegenerateEdges();
			InitPriorityQ();
			RemoveDegenerateFaces();
			InitEdgeDict();
			MeshUtils.Vertex v, vNext;
			while ((v = _pq.ExtractMin()) != null)
			{
				while (true)
				{
					vNext = _pq.Minimum();
					if (vNext == null || !Geom.VertEq(vNext, v))
					{
						break;
					}

					vNext = _pq.ExtractMin();
					SpliceMergeVertices(v._anEdge, vNext._anEdge);
				}

				SweepEvent(v);
			}

			DoneEdgeDict();
			DonePriorityQ();
			RemoveDegenerateFaces();
		}

		public Tess()
		{
			_normal = Vec3.Zero;
			_mesh = null;
			_bminX = 0;
			_bminY = 0;
			_bmaxX = 0;
			_bmaxY = 0;
			_windingRule = WindingRule.EvenOdd;
			_vertices = null;
			_elements = null;
			_vertexCount = 0;
			_elementCount = 0;
		}

		private void ComputeNormal(ref Vec3 norm)
		{
			var v = _mesh._vHead._next;
			var minVal = new float[3]
			{
				v._coords.X,
				v._coords.Y,
				v._coords.Z
			};
			var minVert = new MeshUtils.Vertex[3]
			{
				v,
				v,
				v
			};
			var maxVal = new float[3]
			{
				v._coords.X,
				v._coords.Y,
				v._coords.Z
			};
			var maxVert = new MeshUtils.Vertex[3]
			{
				v,
				v,
				v
			};
			for (; v != _mesh._vHead; v = v._next)
			{
				if (v._coords.X < minVal[0])
				{
					minVal[0] = v._coords.X;
					minVert[0] = v;
				}

				if (v._coords.Y < minVal[1])
				{
					minVal[1] = v._coords.Y;
					minVert[1] = v;
				}

				if (v._coords.Z < minVal[2])
				{
					minVal[2] = v._coords.Z;
					minVert[2] = v;
				}

				if (v._coords.X > maxVal[0])
				{
					maxVal[0] = v._coords.X;
					maxVert[0] = v;
				}

				if (v._coords.Y > maxVal[1])
				{
					maxVal[1] = v._coords.Y;
					maxVert[1] = v;
				}

				if (v._coords.Z > maxVal[2])
				{
					maxVal[2] = v._coords.Z;
					maxVert[2] = v;
				}
			}

			int i = 0;
			if (maxVal[1] - minVal[1] > maxVal[0] - minVal[0])
			{
				i = 1;
			}

			if (maxVal[2] - minVal[2] > maxVal[i] - minVal[i])
			{
				i = 2;
			}

			if (minVal[i] >= maxVal[i])
			{
				norm = new Vec3
				{
					X = 0,
					Y = 0,
					Z = 1
				};
				return;
			}

			float maxLen2 = 0, tLen2;
			var v1 = minVert[i];
			var v2 = maxVert[i];
			Vec3 d1, d2, tNorm;
			Vec3.Sub(ref v1._coords, ref v2._coords, out d1);
			for (v = _mesh._vHead._next; v != _mesh._vHead; v = v._next)
			{
				Vec3.Sub(ref v._coords, ref v2._coords, out d2);
				tNorm.X = d1.Y * d2.Z - d1.Z * d2.Y;
				tNorm.Y = d1.Z * d2.X - d1.X * d2.Z;
				tNorm.Z = d1.X * d2.Y - d1.Y * d2.X;
				tLen2 = tNorm.X * tNorm.X + tNorm.Y * tNorm.Y + tNorm.Z * tNorm.Z;
				if (tLen2 > maxLen2)
				{
					maxLen2 = tLen2;
					norm = tNorm;
				}
			}

			if (maxLen2 <= 0.0f)
			{
				norm = Vec3.Zero;
				i = Vec3.LongAxis(ref d1);
				norm[i] = 1;
			}
		}

		private void CheckOrientation()
		{
			float area = 0.0f;
			for (var f = _mesh._fHead._next; f != _mesh._fHead; f = f._next)
			{
				if (f._anEdge._winding <= 0)
				{
					continue;
				}

				area += MeshUtils.FaceArea(f);
			}

			if (area < 0.0f)
			{
				for (var v = _mesh._vHead._next; v != _mesh._vHead; v = v._next)
				{
					v._t = -v._t;
				}

				Vec3.Neg(ref _tUnit);
			}
		}

		private void ProjectPolygon()
		{
			var norm = _normal;
			bool computedNormal = false;
			if (norm.X == 0.0f && norm.Y == 0.0f && norm.Z == 0.0f)
			{
				ComputeNormal(ref norm);
				_normal = norm;
				computedNormal = true;
			}

			int i = Vec3.LongAxis(ref norm);
			_sUnit[i] = 0;
			_sUnit[(i + 1) % 3] = SUnitX;
			_sUnit[(i + 2) % 3] = SUnitY;
			_tUnit[i] = 0;
			_tUnit[(i + 1) % 3] = norm[i] > 0.0f ? -SUnitY : SUnitY;
			_tUnit[(i + 2) % 3] = norm[i] > 0.0f ? SUnitX : -SUnitX;
			for (var v = _mesh._vHead._next; v != _mesh._vHead; v = v._next)
			{
				Vec3.Dot(ref v._coords, ref _sUnit, out v._s);
				Vec3.Dot(ref v._coords, ref _tUnit, out v._t);
			}

			if (computedNormal)
			{
				CheckOrientation();
			}

			bool first = true;
			for (var v = _mesh._vHead._next; v != _mesh._vHead; v = v._next)
			{
				if (first)
				{
					_bminX = _bmaxX = v._s;
					_bminY = _bmaxY = v._t;
					first = false;
				}
				else
				{
					if (v._s < _bminX)
						_bminX = v._s;
					if (v._s > _bmaxX)
						_bmaxX = v._s;
					if (v._t < _bminY)
						_bminY = v._t;
					if (v._t > _bmaxY)
						_bmaxY = v._t;
				}
			}
		}

		private void TessellateMonoRegion(MeshUtils.Face face)
		{
			var up = face._anEdge;
			while (Geom.VertLeq(up._Dst, up._Org))
			{
				up = up._Lprev;
			}

			while (Geom.VertLeq(up._Org, up._Dst))
			{
				up = up._Lnext;
			}

			var lo = up._Lprev;
			while (up._Lnext != lo)
			{
				if (Geom.VertLeq(up._Dst, lo._Org))
				{
					while (lo._Lnext != up && (Geom.EdgeGoesLeft(lo._Lnext) || Geom.EdgeSign(lo._Org, lo._Dst, lo._Lnext._Dst) <= 0.0f))
					{
						lo = _mesh.Connect(lo._Lnext, lo)._Sym;
					}

					lo = lo._Lprev;
				}
				else
				{
					while (lo._Lnext != up && (Geom.EdgeGoesRight(up._Lprev) || Geom.EdgeSign(up._Dst, up._Org, up._Lprev._Org) >= 0.0f))
					{
						up = _mesh.Connect(up, up._Lprev)._Sym;
					}

					up = up._Lnext;
				}
			}

			while (lo._Lnext._Lnext != up)
			{
				lo = _mesh.Connect(lo._Lnext, lo)._Sym;
			}
		}

		private void TessellateInterior()
		{
			MeshUtils.Face f, next;
			for (f = _mesh._fHead._next; f != _mesh._fHead; f = next)
			{
				next = f._next;
				if (f._inside)
				{
					TessellateMonoRegion(f);
				}
			}
		}

		private void DiscardExterior()
		{
			MeshUtils.Face f, next;
			for (f = _mesh._fHead._next; f != _mesh._fHead; f = next)
			{
				next = f._next;
				if (!f._inside)
				{
					_mesh.ZapFace(f);
				}
			}
		}

		private void SetWindingNumber(int value, bool keepOnlyBoundary)
		{
			MeshUtils.Edge e, eNext;
			for (e = _mesh._eHead._next; e != _mesh._eHead; e = eNext)
			{
				eNext = e._next;
				if (e._Rface._inside != e._Lface._inside)
				{
					e._winding = (e._Lface._inside) ? value : -value;
				}
				else
				{
					if (!keepOnlyBoundary)
					{
						e._winding = 0;
					}
					else
					{
						_mesh.Delete(e);
					}
				}
			}
		}

		private int GetNeighbourFace(MeshUtils.Edge edge)
		{
			if (edge._Rface == null)
			{
				return MeshUtils.Undef;
			}

			if (!edge._Rface._inside)
			{
				return MeshUtils.Undef;
			}

			return edge._Rface._n;
		}

		private void OutputPolymesh(ElementType elementType, int polySize)
		{
			MeshUtils.Vertex v;
			MeshUtils.Face f;
			MeshUtils.Edge edge;
			int maxFaceCount = 0;
			int maxVertexCount = 0;
			int faceVerts, i;
			if (polySize < 3)
			{
				polySize = 3;
			}

			if (polySize > 3)
			{
				_mesh.MergeConvexFaces(polySize);
			}

			for (v = _mesh._vHead._next; v != _mesh._vHead; v = v._next)
			{
				v._n = MeshUtils.Undef;
			}

			for (f = _mesh._fHead._next; f != _mesh._fHead; f = f._next)
			{
				f._n = MeshUtils.Undef;
				if (!f._inside)
				{
					continue;
				}

				if (NoEmptyPolygons)
				{
					var area = MeshUtils.FaceArea(f);
					if (Math.Abs(area) < float.Epsilon)
					{
						continue;
					}
				}

				edge = f._anEdge;
				faceVerts = 0;
				do
				{
					v = edge._Org;
					if (v._n == MeshUtils.Undef)
					{
						v._n = maxVertexCount;
						maxVertexCount++;
					}

					faceVerts++;
					edge = edge._Lnext;
				}
				while (edge != f._anEdge);
				f._n = maxFaceCount;
				++maxFaceCount;
			}

			_elementCount = maxFaceCount;
			if (elementType == ElementType.ConnectedPolygons)
			{
				maxFaceCount *= 2;
			}

			_elements = new int[maxFaceCount * polySize];
			_vertexCount = maxVertexCount;
			_vertices = new ContourVertex[_vertexCount];
			for (v = _mesh._vHead._next; v != _mesh._vHead; v = v._next)
			{
				if (v._n != MeshUtils.Undef)
				{
					_vertices[v._n].Position = v._coords;
					_vertices[v._n].Data = v._data;
				}
			}

			int elementIndex = 0;
			for (f = _mesh._fHead._next; f != _mesh._fHead; f = f._next)
			{
				if (!f._inside)
				{
					continue;
				}

				if (NoEmptyPolygons)
				{
					var area = MeshUtils.FaceArea(f);
					if (Math.Abs(area) < float.Epsilon)
					{
						continue;
					}
				}

				edge = f._anEdge;
				faceVerts = 0;
				do
				{
					v = edge._Org;
					_elements[elementIndex++] = v._n;
					faceVerts++;
					edge = edge._Lnext;
				}
				while (edge != f._anEdge);
				for (i = faceVerts; i < polySize; ++i)
				{
					_elements[elementIndex++] = MeshUtils.Undef;
				}

				if (elementType == ElementType.ConnectedPolygons)
				{
					edge = f._anEdge;
					do
					{
						_elements[elementIndex++] = GetNeighbourFace(edge);
						edge = edge._Lnext;
					}
					while (edge != f._anEdge);
					for (i = faceVerts; i < polySize; ++i)
					{
						_elements[elementIndex++] = MeshUtils.Undef;
					}
				}
			}
		}

		private void OutputContours()
		{
			MeshUtils.Face f;
			MeshUtils.Edge edge, start;
			int startVert = 0;
			int vertCount = 0;
			_vertexCount = 0;
			_elementCount = 0;
			for (f = _mesh._fHead._next; f != _mesh._fHead; f = f._next)
			{
				if (!f._inside)
				{
					continue;
				}

				start = edge = f._anEdge;
				do
				{
					++_vertexCount;
					edge = edge._Lnext;
				}
				while (edge != start);
				++_elementCount;
			}

			_elements = new int[_elementCount * 2];
			_vertices = new ContourVertex[_vertexCount];
			int vertIndex = 0;
			int elementIndex = 0;
			startVert = 0;
			for (f = _mesh._fHead._next; f != _mesh._fHead; f = f._next)
			{
				if (!f._inside)
				{
					continue;
				}

				vertCount = 0;
				start = edge = f._anEdge;
				do
				{
					_vertices[vertIndex + vertCount].Position = edge._Org._coords;
					_vertices[vertIndex + vertCount].Data = edge._Org._data;
					++vertCount;
					edge = edge._Lnext;
				}
				while (edge != start);
				_elements[elementIndex++] = startVert;
				_elements[elementIndex++] = vertCount;
				vertIndex += vertCount;
				startVert += vertCount;
			}
		}

		private float SignedArea(ContourVertex[] vertices)
		{
			float area = 0.0f;
			for (int i = 0; i < vertices.Length; i++)
			{
				area += vertices[i].Position.X * vertices[(i + 1) % vertices.Length].Position.Y;
				area -= vertices[i].Position.Y * vertices[(i + 1) % vertices.Length].Position.X;
			}

			return 0.5f * area;
		}

		public void AddContour(ContourVertex[] vertices)
		{
			AddContour(vertices, ContourOrientation.Original);
		}

		public void AddContour(ContourVertex[] vertices, ContourOrientation forceOrientation)
		{
			if (_mesh == null)
			{
				_mesh = new Mesh();
			}

			bool reverse = false;
			if (forceOrientation != ContourOrientation.Original)
			{
				var area = SignedArea(vertices);
				reverse = (forceOrientation == ContourOrientation.Clockwise && area < 0.0f) || (forceOrientation == ContourOrientation.CounterClockwise && area > 0.0f);
			}

			MeshUtils.Edge e = null;
			for (int i = 0; i < vertices.Length; ++i)
			{
				if (e == null)
				{
					e = _mesh.MakeEdge();
					_mesh.Splice(e, e._Sym);
				}
				else
				{
					_mesh.SplitEdge(e);
					e = e._Lnext;
				}

				int index = reverse ? vertices.Length - 1 - i : i;
				e._Org._coords = vertices[index].Position;
				e._Org._data = vertices[index].Data;
				e._winding = 1;
				e._Sym._winding = -1;
			}
		}

		public void Tessellate(WindingRule windingRule, ElementType elementType, int polySize)
		{
			Tessellate(windingRule, elementType, polySize, null);
		}

		public void Tessellate(WindingRule windingRule, ElementType elementType, int polySize, CombineCallback combineCallback)
		{
			_normal = Vec3.Zero;
			_vertices = null;
			_elements = null;
			_windingRule = windingRule;
			_combineCallback = combineCallback;
			if (_mesh == null)
			{
				return;
			}

			ProjectPolygon();
			ComputeInterior();
			if (elementType == ElementType.BoundaryContours)
			{
				SetWindingNumber(1, true);
			}
			else
			{
				TessellateInterior();
			}

			if (elementType == ElementType.BoundaryContours)
			{
				OutputContours();
			}
			else
			{
				OutputPolymesh(elementType, polySize);
			}

			if (UsePooling)
			{
				_mesh.Free();
			}

			_mesh = null;
		}
	}
}
