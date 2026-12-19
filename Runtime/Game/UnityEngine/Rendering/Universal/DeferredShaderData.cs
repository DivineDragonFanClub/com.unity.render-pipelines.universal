using System;
using Unity.Collections;

namespace UnityEngine.Rendering.Universal
{
	internal class DeferredShaderData : IDisposable
	{
		private struct ComputeBufferInfo
		{
			public uint frameUsed;
			public ComputeBufferType type;
		}

		private static DeferredShaderData m_Instance = null;
		private NativeArray<PreTile>[] m_PreTiles;
		private ComputeBuffer[] m_Buffers;
		private ComputeBufferInfo[] m_BufferInfos;
		private int m_BufferCount;
		private int m_CachedBufferIndex;
		private uint m_FrameIndex;
		internal static DeferredShaderData instance
		{
			get
			{
				if (m_Instance == null)
					m_Instance = new DeferredShaderData();
				return m_Instance;
			}
		}

		private DeferredShaderData()
		{
			m_PreTiles = new NativeArray<PreTile>[3];
			m_Buffers = new ComputeBuffer[64];
			m_BufferInfos = new ComputeBufferInfo[64];
		}

		public void Dispose()
		{
			DisposeNativeArrays(ref m_PreTiles);

			for (int i = 0; i < m_Buffers.Length; ++i)
			{
				if (m_Buffers[i] != null)
				{
					m_Buffers[i].Dispose();
					m_Buffers[i] = null;
				}
			}
			m_BufferCount = 0;
		}

		internal void ResetBuffers()
		{
			++m_FrameIndex;
		}

		internal NativeArray<PreTile> GetPreTiles(int level, int count)
		{
			return GetOrUpdateNativeArray<PreTile>(ref m_PreTiles, level, count);
		}

		internal ComputeBuffer ReserveBuffer<T>(int count, bool asCBuffer)
			where T : struct
		{
			int stride = System.Runtime.InteropServices.Marshal.SizeOf<T>();
			int paddedCount = asCBuffer ? Align(stride * count, 16) / stride : count;
			return GetOrUpdateBuffer(paddedCount, stride, asCBuffer);
		}

		private NativeArray<T> GetOrUpdateNativeArray<T>(ref NativeArray<T>[] nativeArrays, int level, int count)
			where T : struct
		{
			if (!nativeArrays[level].IsCreated)
			{
				nativeArrays[level] = new NativeArray<T>(count, Allocator.Persistent);
			}
			else if (count > nativeArrays[level].Length)
			{
				nativeArrays[level].Dispose();
				nativeArrays[level] = new NativeArray<T>(count, Allocator.Persistent);
			}

			return nativeArrays[level];
		}

		private void DisposeNativeArrays<T>(ref NativeArray<T>[] nativeArrays)
			where T : struct
		{
			for (int i = 0; i < nativeArrays.Length; ++i)
			{
				if (nativeArrays[i].IsCreated)
					nativeArrays[i].Dispose();
			}
		}

		private ComputeBuffer GetOrUpdateBuffer(int count, int stride, bool isConstantBuffer)
		{
			ComputeBufferType type = isConstantBuffer ? ComputeBufferType.Constant : ComputeBufferType.Structured;
			int maxQueuedFrames = 3;

			for (int i = 0; i < m_BufferCount; ++i)
			{
				int nextIndex = m_CachedBufferIndex + i + 1;
				int bufferIndex = m_BufferCount != 0 ? nextIndex % m_BufferCount : nextIndex;

				if (IsLessCircular(m_BufferInfos[bufferIndex].frameUsed + (uint)maxQueuedFrames, m_FrameIndex)
					&& m_BufferInfos[bufferIndex].type == type && m_Buffers[bufferIndex].count == count && m_Buffers[bufferIndex].stride == stride)
				{
					m_BufferInfos[bufferIndex].frameUsed = m_FrameIndex;
					m_CachedBufferIndex = bufferIndex;
					return m_Buffers[bufferIndex];
				}
			}

			if (m_BufferCount == m_Buffers.Length)
			{
				ComputeBuffer[] newBuffers = new ComputeBuffer[m_BufferCount * 2];
				for (int i = 0; i < m_BufferCount; ++i)
					newBuffers[i] = m_Buffers[i];
				m_Buffers = newBuffers;

				ComputeBufferInfo[] newBufferInfos = new ComputeBufferInfo[m_BufferCount * 2];
				for (int i = 0; i < m_BufferCount; ++i)
					newBufferInfos[i] = m_BufferInfos[i];
				m_BufferInfos = newBufferInfos;
			}

			m_Buffers[m_BufferCount] = new ComputeBuffer(count, stride, type, ComputeBufferMode.Immutable);
			m_BufferInfos[m_BufferCount].frameUsed = m_FrameIndex;
			m_BufferInfos[m_BufferCount].type = type;
			m_CachedBufferIndex = m_BufferCount;
			return m_Buffers[m_BufferCount++];
		}

		private void DisposeBuffers(ComputeBuffer[, ] buffers)
		{
			for (int i = 0; i < buffers.GetLength(0); ++i)
			{
				for (int j = 0; j < buffers.GetLength(1); ++j)
				{
					if (buffers[i, j] != null)
					{
						buffers[i, j].Dispose();
						buffers[i, j] = null;
					}
				}
			}
		}

		private static bool IsLessCircular(uint a, uint b)
		{
			return 0 < (int)(b - a);
		}

		private static int Align(int s, int alignment)
		{
			return ((s + alignment - 1) / alignment) * alignment;
		}
	}
}
