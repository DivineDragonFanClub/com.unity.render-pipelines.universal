using System.Runtime.CompilerServices;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace UnityEngine.Rendering.Universal.Internal
{
	internal struct DeferredTiler
	{
		internal struct PrePunctualLight
		{
			public float3 posVS;
			public float radius;
			public float minDist;
			public float2 screenPos;
			public ushort visLightIndex;
		}

		private enum ClipResult
		{
			Unknown,
			In,
			Out
		}

		private int m_TilePixelWidth;
		private int m_TilePixelHeight;
		private int m_TileXCount;
		private int m_TileYCount;
		private int m_TileHeaderSize;
		private int m_AvgLightPerTile;
		private int m_TilerLevel;
		private FrustumPlanes m_FrustumPlanes;
		private bool m_IsOrthographic;
		[NativeDisableContainerSafetyRestriction]
		private NativeArray<int> m_Counters;
		[NativeDisableContainerSafetyRestriction]
		private NativeArray<ushort> m_TileData;
		[NativeDisableContainerSafetyRestriction]
		private NativeArray<uint> m_TileHeaders;
		[NativeDisableContainerSafetyRestriction]
		private NativeArray<PreTile> m_PreTiles;
		public int TilerLevel
		{
			get
			{
				return m_TilerLevel;
			}
		}

		public int TileXCount
		{
			get
			{
				return m_TileXCount;
			}
		}

		public int TileYCount
		{
			get
			{
				return m_TileYCount;
			}
		}

		public int TilePixelWidth
		{
			get
			{
				return m_TilePixelWidth;
			}
		}

		public int TilePixelHeight
		{
			get
			{
				return m_TilePixelHeight;
			}
		}

		public int TileHeaderSize
		{
			get
			{
				return m_TileHeaderSize;
			}
		}

		public int MaxLightPerTile
		{
			get
			{
				return m_Counters.IsCreated ? m_Counters[0] : 0;
			}
		}

		public int TileDataCapacity
		{
			get
			{
				return m_Counters.IsCreated ? m_Counters[2] : 0;
			}
		}

		public NativeArray<ushort> Tiles
		{
			get
			{
				return m_TileData;
			}
		}

		public NativeArray<uint> TileHeaders
		{
			get
			{
				return m_TileHeaders;
			}
		}

		public DeferredTiler(int tilePixelWidth, int tilePixelHeight, int avgLightPerTile, int tilerLevel)
		{
			m_TilePixelWidth = tilePixelWidth;
			m_TilePixelHeight = tilePixelHeight;
			m_TileXCount = 0;
			m_TileYCount = 0;
			m_TileHeaderSize = tilerLevel == 0 ? 4 : 2;
			m_AvgLightPerTile = avgLightPerTile;
			m_TilerLevel = tilerLevel;
			m_FrustumPlanes = new FrustumPlanes
			{
				left = 0,
				right = 0,
				bottom = 0,
				top = 0,
				zNear = 0,
				zFar = 0
			};
			m_IsOrthographic = false;
			m_Counters = new NativeArray<int>();
			m_TileData = new NativeArray<ushort>();
			m_TileHeaders = new NativeArray<uint>();
			m_PreTiles = new NativeArray<PreTile>();
		}

		[MethodImpl((MethodImplOptions)256)]
		public void GetTileOffsetAndCount(int i, int j, out int offset, out int count)
		{
			int headerOffset = GetTileHeaderOffset(i, j);
			offset = (int)m_TileHeaders[headerOffset + 0];
			count = (int)m_TileHeaders[headerOffset + 1];
		}

		[MethodImpl((MethodImplOptions)256)]
		public int GetTileHeaderOffset(int i, int j)
		{
			return (i + j * m_TileXCount) * m_TileHeaderSize;
		}

		public void Setup(int tileDataCapacity)
		{
			if (tileDataCapacity <= 0)
				tileDataCapacity = m_TileXCount * m_TileYCount * m_AvgLightPerTile;
			m_Counters = new NativeArray<int>(3, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
			m_TileData = new NativeArray<ushort>(tileDataCapacity, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
			m_TileHeaders = new NativeArray<uint>(m_TileXCount * m_TileYCount * m_TileHeaderSize, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
			m_Counters[0] = 0;
			m_Counters[1] = 0;
			m_Counters[2] = tileDataCapacity;
		}

		public void OnCameraCleanup()
		{
			if (m_TileHeaders.IsCreated)
				m_TileHeaders.Dispose();
			if (m_TileData.IsCreated)
				m_TileData.Dispose();
			if (m_Counters.IsCreated)
				m_Counters.Dispose();
		}

		public void PrecomputeTiles(Matrix4x4 proj, bool isOrthographic, int renderWidth, int renderHeight)
		{
			m_TileXCount = m_TilePixelWidth != 0 ? (renderWidth + m_TilePixelWidth - 1) / m_TilePixelWidth : 0;
			m_TileYCount = m_TilePixelHeight != 0 ? (renderHeight + m_TilePixelHeight - 1) / m_TilePixelHeight : 0;
			m_PreTiles = DeferredShaderData.instance.GetPreTiles(m_TilerLevel, m_TileXCount * m_TileYCount);
			int adjustedRenderWidth = Align(renderWidth, m_TilePixelWidth);
			int adjustedRenderHeight = Align(renderHeight, m_TilePixelHeight);
			m_FrustumPlanes = proj.decomposeProjection;
			m_FrustumPlanes.right = m_FrustumPlanes.left + (m_FrustumPlanes.right - m_FrustumPlanes.left) * (adjustedRenderWidth / (float)renderWidth);
			m_FrustumPlanes.bottom = m_FrustumPlanes.top + (m_FrustumPlanes.bottom - m_FrustumPlanes.top) * (adjustedRenderHeight / (float)renderHeight);
			m_IsOrthographic = isOrthographic;
			float tileWidthWS = (m_FrustumPlanes.right - m_FrustumPlanes.left) / m_TileXCount;
			float tileHeightWS = (m_FrustumPlanes.top - m_FrustumPlanes.bottom) / m_TileYCount;
			if (!isOrthographic)
			{
				for (int j = 0; j < m_TileYCount; ++j)
				{
					float tileTop = m_FrustumPlanes.top - tileHeightWS * j;
					float tileBottom = tileTop - tileHeightWS;
					for (int i = 0; i < m_TileXCount; ++i)
					{
						float tileLeft = m_FrustumPlanes.left + tileWidthWS * i;
						float tileRight = tileLeft + tileWidthWS;
						PreTile preTile;
						preTile.planeLeft = MakePlane(new float3(tileLeft, tileBottom, -m_FrustumPlanes.zNear), new float3(tileLeft, tileTop, -m_FrustumPlanes.zNear));
						preTile.planeRight = MakePlane(new float3(tileRight, tileTop, -m_FrustumPlanes.zNear), new float3(tileRight, tileBottom, -m_FrustumPlanes.zNear));
						preTile.planeBottom = MakePlane(new float3(tileRight, tileBottom, -m_FrustumPlanes.zNear), new float3(tileLeft, tileBottom, -m_FrustumPlanes.zNear));
						preTile.planeTop = MakePlane(new float3(tileLeft, tileTop, -m_FrustumPlanes.zNear), new float3(tileRight, tileTop, -m_FrustumPlanes.zNear));
						m_PreTiles[i + j * m_TileXCount] = preTile;
					}
				}
			}
			else
			{
				for (int j = 0; j < m_TileYCount; ++j)
				{
					float tileTop = m_FrustumPlanes.top - tileHeightWS * j;
					float tileBottom = tileTop - tileHeightWS;
					for (int i = 0; i < m_TileXCount; ++i)
					{
						float tileLeft = m_FrustumPlanes.left + tileWidthWS * i;
						float tileRight = tileLeft + tileWidthWS;
						PreTile preTile;
						preTile.planeLeft = MakePlane(new float3(tileLeft, tileBottom, -m_FrustumPlanes.zNear), new float3(tileLeft, tileBottom, -m_FrustumPlanes.zNear - 1.0f), new float3(tileLeft, tileTop, -m_FrustumPlanes.zNear));
						preTile.planeRight = MakePlane(new float3(tileRight, tileTop, -m_FrustumPlanes.zNear), new float3(tileRight, tileTop, -m_FrustumPlanes.zNear - 1.0f), new float3(tileRight, tileBottom, -m_FrustumPlanes.zNear));
						preTile.planeBottom = MakePlane(new float3(tileRight, tileBottom, -m_FrustumPlanes.zNear), new float3(tileRight, tileBottom, -m_FrustumPlanes.zNear - 1.0f), new float3(tileLeft, tileBottom, -m_FrustumPlanes.zNear));
						preTile.planeTop = MakePlane(new float3(tileLeft, tileTop, -m_FrustumPlanes.zNear), new float3(tileLeft, tileTop, -m_FrustumPlanes.zNear - 1.0f), new float3(tileRight, tileTop, -m_FrustumPlanes.zNear));
						m_PreTiles[i + j * m_TileXCount] = preTile;
					}
				}
			}
		}

		public unsafe void CullFinalLights(ref NativeArray<PrePunctualLight> punctualLights, ref NativeArray<ushort> lightIndices, int lightStartIndex, int lightCount, int istart, int iend, int jstart, int jend)
		{
			unsafe
			{
			PrePunctualLight* _punctualLights = (PrePunctualLight*)NativeArrayUnsafeUtility.GetUnsafeBufferPointerWithoutChecks(punctualLights);
			ushort* _lightIndices = (ushort*)NativeArrayUnsafeUtility.GetUnsafeBufferPointerWithoutChecks(lightIndices);
			uint* _tileHeaders = (uint*)NativeArrayUnsafeUtility.GetUnsafeBufferPointerWithoutChecks(m_TileHeaders);

			if (lightCount == 0)
			{
				for (int j = jstart; j < jend; ++j)
				for (int i = istart; i < iend; ++i)
				{
					int headerOffset = GetTileHeaderOffset(i, j);
					_tileHeaders[headerOffset + 0] = 0;
					_tileHeaders[headerOffset + 1] = 0;
					_tileHeaders[headerOffset + 2] = 0;
					_tileHeaders[headerOffset + 3] = 0;
				}
				return;
			}

			ushort* tiles = stackalloc ushort[lightCount*2];
			float2* depthRanges = stackalloc float2[lightCount];

			int maxLightPerTile = 0;
			int lightEndIndex = lightStartIndex + lightCount;
			float2 tileSize = new float2((m_FrustumPlanes.right - m_FrustumPlanes.left) / m_TileXCount, (m_FrustumPlanes.top - m_FrustumPlanes.bottom) / m_TileYCount);
			float2 tileExtents = tileSize * 0.5f;
			float2 tileExtentsInv = new float2(1.0f / tileExtents.x, 1.0f / tileExtents.y);

			for (int j = jstart; j < jend; ++j)
			{
				float tileYCentre = m_FrustumPlanes.top - (tileExtents.y + j * tileSize.y);

				for (int i = istart; i < iend; ++i)
				{
					float tileXCentre = m_FrustumPlanes.left + (tileExtents.x + i * tileSize.x);

					int culledLightCount = 0;

					float listMinDepth = float.MaxValue;
					float listMaxDepth = -float.MaxValue;

					if (!m_IsOrthographic)
					{
						for (int vi = lightStartIndex; vi < lightEndIndex; ++vi)
						{
							ushort lightIndex = _lightIndices[vi];
							PrePunctualLight ppl = _punctualLights[lightIndex];

							float2 tileCentre = new float2(tileXCentre, tileYCentre);
							float2 dir = ppl.screenPos - tileCentre;
							float2 d = math.abs(dir * tileExtentsInv);

							float sInv = 1.0f / max3(d.x, d.y, 1.0f);
							float3 tileOffCentre = new float3(tileCentre.x + dir.x * sInv, tileCentre.y + dir.y * sInv, -m_FrustumPlanes.zNear);
							float3 tileOrigin = new float3(0.0f);

							float t0, t1;
							if (!IntersectionLineSphere(ppl.posVS, ppl.radius, tileOrigin, tileOffCentre, out t0, out t1))
								continue;

							listMinDepth = listMinDepth < t0 ? listMinDepth : t0;
							listMaxDepth = listMaxDepth > t1 ? listMaxDepth : t1;
							depthRanges[culledLightCount] = new float2(t0, t1);
							tiles[culledLightCount] = ppl.visLightIndex;
							++culledLightCount;
						}
					}
					else
					{
						for (int vi = lightStartIndex; vi < lightEndIndex; ++vi)
						{
							ushort lightIndex = _lightIndices[vi];
							PrePunctualLight ppl = _punctualLights[lightIndex];

							float2 tileCentre = new float2(tileXCentre, tileYCentre);
							float2 dir = ppl.screenPos - tileCentre;
							float2 d = math.abs(dir * tileExtentsInv);

							float sInv = 1.0f / max3(d.x, d.y, 1.0f);
							float3 tileOffCentre = new float3(0, 0, -m_FrustumPlanes.zNear);
							float3 tileOrigin = new float3(tileCentre.x + dir.x * sInv, tileCentre.y + dir.y * sInv, 0.0f);

							float t0, t1;
							if (!IntersectionLineSphere(ppl.posVS, ppl.radius, tileOrigin, tileOffCentre, out t0, out t1))
								continue;

							listMinDepth = listMinDepth < t0 ? listMinDepth : t0;
							listMaxDepth = listMaxDepth > t1 ? listMaxDepth : t1;
							depthRanges[culledLightCount] = new float2(t0, t1);
							tiles[culledLightCount] = ppl.visLightIndex;
							++culledLightCount;
						}
					}

					listMinDepth = max2(listMinDepth * m_FrustumPlanes.zNear, m_FrustumPlanes.zNear);
					listMaxDepth = min2(listMaxDepth * m_FrustumPlanes.zNear, m_FrustumPlanes.zFar);

					uint bitMask = 0;
					float depthRangeInv = 1.0f / (listMaxDepth - listMinDepth);
					for (int culledLightIndex = 0; culledLightIndex < culledLightCount; ++culledLightIndex)
					{
						float lightMinDepth = max2(depthRanges[culledLightIndex].x * m_FrustumPlanes.zNear, m_FrustumPlanes.zNear);
						float lightMaxDepth = min2(depthRanges[culledLightIndex].y * m_FrustumPlanes.zNear, m_FrustumPlanes.zFar);
						int firstBit = (int)((lightMinDepth - listMinDepth) * 32.0f * depthRangeInv);
						int lastBit = (int)((lightMaxDepth - listMinDepth) * 32.0f * depthRangeInv);
						int bitCount = math.min(lastBit - firstBit + 1, 32 - firstBit);
						bitMask |= (uint)((0xFFFFFFFF >> (32 - bitCount)) << firstBit);

						tiles[culledLightCount + culledLightIndex] = (ushort)((uint)firstBit | (uint)(bitCount << 8));
					}

					float a = 32.0f * depthRangeInv;
					float b = -listMinDepth * a;

					int tileDataSize = culledLightCount * 2;
					int tileOffset = culledLightCount > 0 ? AddTileData(tiles, ref tileDataSize) : 0;

					int headerOffset = GetTileHeaderOffset(i, j);
					_tileHeaders[headerOffset + 0] = (uint)tileOffset;
					_tileHeaders[headerOffset + 1] = (uint)(tileDataSize == 0 ? 0 : culledLightCount);
					_tileHeaders[headerOffset + 2] = _f32tof16(a) | (_f32tof16(b) << 16);
					_tileHeaders[headerOffset + 3] = bitMask;

					maxLightPerTile = math.max(maxLightPerTile, culledLightCount);
				}
			}

			m_Counters[0] = math.max(m_Counters[0], maxLightPerTile);
			}
		}

		public unsafe void CullIntermediateLights(ref NativeArray<PrePunctualLight> punctualLights, ref NativeArray<ushort> lightIndices, int lightStartIndex, int lightCount, int istart, int iend, int jstart, int jend)
		{
			unsafe
			{
			PrePunctualLight* _punctualLights = (PrePunctualLight*)NativeArrayUnsafeUtility.GetUnsafeBufferPointerWithoutChecks(punctualLights);
			ushort* _lightIndices = (ushort*)NativeArrayUnsafeUtility.GetUnsafeBufferPointerWithoutChecks(lightIndices);
			uint* _tileHeaders = (uint*)NativeArrayUnsafeUtility.GetUnsafeBufferPointerWithoutChecks(m_TileHeaders);

			if (lightCount == 0)
			{
				for (int j = jstart; j < jend; ++j)
				for (int i = istart; i < iend; ++i)
				{
					int headerOffset = GetTileHeaderOffset(i, j);
					_tileHeaders[headerOffset + 0] = 0;
					_tileHeaders[headerOffset + 1] = 0;
				}
				return;
			}

			ushort* tiles = stackalloc ushort[lightCount];

			int lightEndIndex = lightStartIndex + lightCount;

			for (int j = jstart; j < jend; ++j)
			{
				for (int i = istart; i < iend; ++i)
				{
					PreTile preTile = m_PreTiles[i + j * m_TileXCount];
					int culledLightCount = 0;

					for (int vi = lightStartIndex; vi < lightEndIndex; ++vi)
					{
						ushort lightIndex = _lightIndices[vi];
						PrePunctualLight ppl = _punctualLights[lightIndex];

						if (!Clip(ref preTile, ppl.posVS, ppl.radius))
							continue;

						tiles[culledLightCount] = lightIndex;
						++culledLightCount;
					}

					int tileOffset = culledLightCount > 0 ? AddTileData(tiles, ref culledLightCount) : 0;

					int headerOffset = GetTileHeaderOffset(i, j);
					_tileHeaders[headerOffset + 0] = (uint)tileOffset;
					_tileHeaders[headerOffset + 1] = (uint)culledLightCount;
				}
			}
			}
		}

		[MethodImpl((MethodImplOptions)256)]
		private unsafe int AddTileData(ushort* lightData, ref int size)
		{
			int* _Counters = (int*)m_Counters.GetUnsafePtr();
			int tileDataSize = System.Threading.Interlocked.Add(ref _Counters[1], size);
			int offset = tileDataSize - size;

			if (tileDataSize <= m_TileData.Length)
			{
				ushort* _TileData = (ushort*)m_TileData.GetUnsafePtr();
				UnsafeUtility.MemCpy(_TileData + offset, lightData, size * 2);
				return offset;
			}
			else
			{

				m_Counters[2] = math.max(m_Counters[2], tileDataSize);
				size = 0;
				return 0;
			}

		}

		[MethodImpl((MethodImplOptions)256)]
		private static bool IntersectionLineSphere(float3 centre, float radius, float3 raySource, float3 rayDirection, out float t0, out float t1)
		{
			float A = math.dot(rayDirection, rayDirection);
			float B = math.dot(raySource - centre, rayDirection);
			float C = math.dot(raySource, raySource)
					+ math.dot(centre, centre)
					- (radius * radius)
					- 2 * math.dot(raySource, centre);
			float discriminant = (B * B) - A * C;
			if (discriminant > 0)
			{
				float sqrt_discriminant = math.sqrt(discriminant);
				float A_inv = 1.0f / A;
				t0 = (-B - sqrt_discriminant) * A_inv;
				t1 = (-B + sqrt_discriminant) * A_inv;
				return true;
			}
			else
			{
				t0 = 0.0f;
				t1 = 0.0f;
				return false;
			}
		}

		[MethodImpl((MethodImplOptions)256)]
		private static bool Clip(ref PreTile tile, float3 posVS, float radius)
		{
			float radiusSq = radius * radius;
			int insideCount = 0;
			ClipResult res;

			res = ClipPartial(tile.planeLeft, tile.planeBottom, tile.planeTop, posVS, radius, radiusSq, ref insideCount);
			if (res != ClipResult.Unknown)
				return res == ClipResult.In;

			res = ClipPartial(tile.planeRight, tile.planeBottom, tile.planeTop, posVS, radius, radiusSq, ref insideCount);
			if (res != ClipResult.Unknown)
				return res == ClipResult.In;

			res = ClipPartial(tile.planeTop, tile.planeLeft, tile.planeRight, posVS, radius, radiusSq, ref insideCount);
			if (res != ClipResult.Unknown)
				return res == ClipResult.In;

			res = ClipPartial(tile.planeBottom, tile.planeLeft, tile.planeRight, posVS, radius, radiusSq, ref insideCount);
			if (res != ClipResult.Unknown)
				return res == ClipResult.In;

			return insideCount == 4;
		}

		[MethodImpl((MethodImplOptions)256)]
		private static ClipResult ClipPartial(float4 plane, float4 sidePlaneA, float4 sidePlaneB, float3 posVS, float radius, float radiusSq, ref int insideCount)
		{
			float d = DistanceToPlane(plane, posVS);
			if (d + radius <= 0.0f)
				return ClipResult.Out;
			else if (d < 0.0f)
			{
				float3 p = posVS - plane.xyz * d;
				float rSq = radiusSq - d * d;
				if (SignedSq(DistanceToPlane(sidePlaneA, p)) >= -rSq
				 && SignedSq(DistanceToPlane(sidePlaneB, p)) >= -rSq)
					return ClipResult.In;
			}
			else
				++insideCount;

			return ClipResult.Unknown;
		}

		[MethodImpl((MethodImplOptions)256)]
		private static float4 MakePlane(float3 pb, float3 pc)
		{
			float3 v0 = pb;
			float3 v1 = pc;
			float3 n = math.cross(v0, v1);
			n = math.normalize(n);

			return new float4(n.x, n.y, n.z, 0.0f);
		}

		[MethodImpl((MethodImplOptions)256)]
		private static float4 MakePlane(float3 pa, float3 pb, float3 pc)
		{
			float3 v0 = pb - pa;
			float3 v1 = pc - pa;
			float3 n = math.cross(v0, v1);
			n = math.normalize(n);

			return new float4(n.x, n.y, n.z, -math.dot(n, pa));
		}

		[MethodImpl((MethodImplOptions)256)]
		private static float DistanceToPlane(float4 plane, float3 p)
		{
			return plane.x * p.x + plane.y * p.y + plane.z * p.z + plane.w;
		}

		[MethodImpl((MethodImplOptions)256)]
		private static float SignedSq(float f)
		{
			return f < 0.0f ? -(f * f) : f * f;
		}

		[MethodImpl((MethodImplOptions)256)]
		private static float min2(float a, float b)
		{
			return a < b ? a : b;
		}

		[MethodImpl((MethodImplOptions)256)]
		private static float max2(float a, float b)
		{
			return a > b ? a : b;
		}

		[MethodImpl((MethodImplOptions)256)]
		private static float max3(float a, float b, float c)
		{
			return a > b ? (a > c ? a : c) : (b > c ? b : c);
		}

		[MethodImpl((MethodImplOptions)256)]
		public static uint _f32tof16(float x)
		{
			const int infinity_32 = 255 << 23;
			const uint msk = 0x7FFFF000u;
			uint ux;
			unsafe
			{
				ux = *(uint*)&x;
			}

			uint uux = ux & msk;
			float scaled;
			unsafe
			{
				scaled = *(float*)&uux;
			}

			scaled = scaled * 1.92592994e-34f;
			float clamped = min2(scaled, 260042752.0f);
			uint bits;
			unsafe
			{
				bits = *(uint*)&clamped;
			}

			uint h = (int)uux >= infinity_32 ? ((int)uux > infinity_32 ? 0x7e00u : 0x7c00u) : (bits + 0x1000) >> 13;
			return h | (ux & ~msk) >> 16;
		}

		[MethodImpl((MethodImplOptions)256)]
		private static int Align(int s, int alignment)
		{
			return (alignment != 0 ? (s + alignment - 1) / alignment : 0) * alignment;
		}
	}
}
