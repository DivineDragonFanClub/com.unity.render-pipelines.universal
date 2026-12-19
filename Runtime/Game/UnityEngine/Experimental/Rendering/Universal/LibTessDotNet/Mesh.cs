namespace UnityEngine.Experimental.Rendering.Universal.LibTessDotNet
{
	internal class Mesh : MeshUtils.Pooled<Mesh>
	{
		internal MeshUtils.Vertex _vHead;
		internal MeshUtils.Face _fHead;
		internal MeshUtils.Edge _eHead;
		internal MeshUtils.Edge _eHeadSym;
		public Mesh()
		{
			var v = _vHead = MeshUtils.Vertex.Create();
			var f = _fHead = MeshUtils.Face.Create();
			var pair = MeshUtils.EdgePair.Create();
			var e = _eHead = pair._e;
			var eSym = _eHeadSym = pair._eSym;
			v._next = v._prev = v;
			v._anEdge = null;
			f._next = f._prev = f;
			f._anEdge = null;
			f._trail = null;
			f._marked = false;
			f._inside = false;
			e._next = e;
			e._Sym = eSym;
			e._Onext = null;
			e._Lnext = null;
			e._Org = null;
			e._Lface = null;
			e._winding = 0;
			e._activeRegion = null;
			eSym._next = eSym;
			eSym._Sym = e;
			eSym._Onext = null;
			eSym._Lnext = null;
			eSym._Org = null;
			eSym._Lface = null;
			eSym._winding = 0;
			eSym._activeRegion = null;
		}

		public override void Reset()
		{
			_vHead = null;
			_fHead = null;
			_eHead = _eHeadSym = null;
		}

		public override void OnFree()
		{
			for (MeshUtils.Face f = _fHead._next, fNext = _fHead; f != _fHead; f = fNext)
			{
				fNext = f._next;
				f.Free();
			}

			for (MeshUtils.Vertex v = _vHead._next, vNext = _vHead; v != _vHead; v = vNext)
			{
				vNext = v._next;
				v.Free();
			}

			for (MeshUtils.Edge e = _eHead._next, eNext = _eHead; e != _eHead; e = eNext)
			{
				eNext = e._next;
				e.Free();
			}
		}

		public MeshUtils.Edge MakeEdge()
		{
			var e = MeshUtils.MakeEdge(_eHead);

			MeshUtils.MakeVertex(e, _vHead);
			MeshUtils.MakeVertex(e._Sym, _vHead);
			MeshUtils.MakeFace(e, _fHead);

			return e;
		}

		public void Splice(MeshUtils.Edge eOrg, MeshUtils.Edge eDst)
		{
			if (eOrg == eDst)
			{
				return;
			}

			bool joiningVertices = false;
			if (eDst._Org != eOrg._Org)
			{
				joiningVertices = true;
				MeshUtils.KillVertex(eDst._Org, eOrg._Org);
			}

			bool joiningLoops = false;
			if (eDst._Lface != eOrg._Lface)
			{
				joiningLoops = true;
				MeshUtils.KillFace(eDst._Lface, eOrg._Lface);
			}

			MeshUtils.Splice(eDst, eOrg);
			if (!joiningVertices)
			{
				MeshUtils.MakeVertex(eDst, eOrg._Org);
				eOrg._Org._anEdge = eOrg;
			}

			if (!joiningLoops)
			{
				MeshUtils.MakeFace(eDst, eOrg._Lface);
				eOrg._Lface._anEdge = eOrg;
			}
		}

		public void Delete(MeshUtils.Edge eDel)
		{
			var eDelSym = eDel._Sym;
			bool joiningLoops = false;
			if (eDel._Lface != eDel._Rface)
			{
				joiningLoops = true;
				MeshUtils.KillFace(eDel._Lface, eDel._Rface);
			}

			if (eDel._Onext == eDel)
			{
				MeshUtils.KillVertex(eDel._Org, null);
			}
			else
			{
				eDel._Rface._anEdge = eDel._Oprev;
				eDel._Org._anEdge = eDel._Onext;
				MeshUtils.Splice(eDel, eDel._Oprev);
				if (!joiningLoops)
				{
					MeshUtils.MakeFace(eDel, eDel._Lface);
				}
			}

			if (eDelSym._Onext == eDelSym)
			{
				MeshUtils.KillVertex(eDelSym._Org, null);
				MeshUtils.KillFace(eDelSym._Lface, null);
			}
			else
			{
				eDel._Lface._anEdge = eDelSym._Oprev;
				eDelSym._Org._anEdge = eDelSym._Onext;
				MeshUtils.Splice(eDelSym, eDelSym._Oprev);
			}

			MeshUtils.KillEdge(eDel);
		}

		public MeshUtils.Edge AddEdgeVertex(MeshUtils.Edge eOrg)
		{
			var eNew = MeshUtils.MakeEdge(eOrg);
			var eNewSym = eNew._Sym;

			MeshUtils.Splice(eNew, eOrg._Lnext);

			eNew._Org = eOrg._Dst;
			MeshUtils.MakeVertex(eNewSym, eNew._Org);
			eNew._Lface = eNewSym._Lface = eOrg._Lface;

			return eNew;
		}

		public MeshUtils.Edge SplitEdge(MeshUtils.Edge eOrg)
		{
			var eTmp = AddEdgeVertex(eOrg);
			var eNew = eTmp._Sym;

			MeshUtils.Splice(eOrg._Sym, eOrg._Sym._Oprev);
			MeshUtils.Splice(eOrg._Sym, eNew);

			eOrg._Dst = eNew._Org;
			eNew._Dst._anEdge = eNew._Sym;
			eNew._Rface = eOrg._Rface;
			eNew._winding = eOrg._winding;
			eNew._Sym._winding = eOrg._Sym._winding;

			return eNew;
		}

		public MeshUtils.Edge Connect(MeshUtils.Edge eOrg, MeshUtils.Edge eDst)
		{
			var eNew = MeshUtils.MakeEdge(eOrg);
			var eNewSym = eNew._Sym;
			bool joiningLoops = false;
			if (eDst._Lface != eOrg._Lface)
			{
				joiningLoops = true;
				MeshUtils.KillFace(eDst._Lface, eOrg._Lface);
			}

			MeshUtils.Splice(eNew, eOrg._Lnext);
			MeshUtils.Splice(eNewSym, eDst);
			eNew._Org = eOrg._Dst;
			eNewSym._Org = eDst._Org;
			eNew._Lface = eNewSym._Lface = eOrg._Lface;
			eOrg._Lface._anEdge = eNewSym;
			if (!joiningLoops)
			{
				MeshUtils.MakeFace(eNew, eOrg._Lface);
			}

			return eNew;
		}

		public void ZapFace(MeshUtils.Face fZap)
		{
			var eStart = fZap._anEdge;
			var eNext = eStart._Lnext;
			MeshUtils.Edge e, eSym;
			do
			{
				e = eNext;
				eNext = e._Lnext;
				e._Lface = null;
				if (e._Rface == null)
				{
					if (e._Onext == e)
					{
						MeshUtils.KillVertex(e._Org, null);
					}
					else
					{
						e._Org._anEdge = e._Onext;
						MeshUtils.Splice(e, e._Oprev);
					}

					eSym = e._Sym;
					if (eSym._Onext == eSym)
					{
						MeshUtils.KillVertex(eSym._Org, null);
					}
					else
					{
						eSym._Org._anEdge = eSym._Onext;
						MeshUtils.Splice(eSym, eSym._Oprev);
					}

					MeshUtils.KillEdge(e);
				}
			}
			while (e != eStart);
			var fPrev = fZap._prev;
			var fNext = fZap._next;
			fNext._prev = fPrev;
			fPrev._next = fNext;
			fZap.Free();
		}

		public void MergeConvexFaces(int maxVertsPerFace)
		{
			for (var f = _fHead._next; f != _fHead; f = f._next)
			{
				if (!f._inside)
				{
					continue;
				}

				var eCur = f._anEdge;
				var vStart = eCur._Org;

				while (true)
				{
					var eNext = eCur._Lnext;
					var eSym = eCur._Sym;

					if (eSym != null && eSym._Lface != null && eSym._Lface._inside)
					{
						int curNv = f.VertsCount;
						int symNv = eSym._Lface.VertsCount;
						if ((curNv + symNv - 2) <= maxVertsPerFace)
						{
							if (Geom.VertCCW(eCur._Lprev._Org, eCur._Org, eSym._Lnext._Lnext._Org) &&
								Geom.VertCCW(eSym._Lprev._Org, eSym._Org, eCur._Lnext._Lnext._Org))
							{
								eNext = eSym._Lnext;
								Delete(eSym);
								eCur = null;
							}
						}
					}

					if (eCur != null && eCur._Lnext._Org == vStart)
						break;

					eCur = eNext;
				}
			}
		}

		public void Check()
		{
			MeshUtils.Edge e;
			MeshUtils.Face fPrev = _fHead, f;
			for (fPrev = _fHead; (f = fPrev._next) != _fHead; fPrev = f)
			{
				e = f._anEdge;
				do
				{
					e = e._Lnext;
				}
				while (e != f._anEdge);
			}

			MeshUtils.Vertex vPrev = _vHead, v;
			for (vPrev = _vHead; (v = vPrev._next) != _vHead; vPrev = v)
			{
				e = v._anEdge;
				do
				{
					e = e._Onext;
				}
				while (e != v._anEdge);
			}

			MeshUtils.Edge ePrev = _eHead;
			for (ePrev = _eHead; (e = ePrev._next) != _eHead; ePrev = e)
			{
			}
		}
	}
}
