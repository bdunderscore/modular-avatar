using System;
using nadena.dev.modular_avatar.core.editor;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine.Rendering;

// Burst can't discover generic jobs scheduled from within generic methods, so register them explicitly.
[assembly: RegisterGenericJobType(typeof(ConvertVertexStreamData.ConvertJob<ConvertVertexStreamData.ReadFloat32>))]
[assembly: RegisterGenericJobType(typeof(ConvertVertexStreamData.ConvertJob<ConvertVertexStreamData.ReadFloat16>))]
[assembly: RegisterGenericJobType(typeof(ConvertVertexStreamData.ConvertJob<ConvertVertexStreamData.ReadUNorm8>))]
[assembly: RegisterGenericJobType(typeof(ConvertVertexStreamData.ConvertJob<ConvertVertexStreamData.ReadSNorm8>))]
[assembly: RegisterGenericJobType(typeof(ConvertVertexStreamData.ConvertJob<ConvertVertexStreamData.ReadUNorm16>))]
[assembly: RegisterGenericJobType(typeof(ConvertVertexStreamData.ConvertJob<ConvertVertexStreamData.ReadSNorm16>))]
[assembly: RegisterGenericJobType(typeof(ConvertVertexStreamData.ConvertJob<ConvertVertexStreamData.ReadUInt8>))]
[assembly: RegisterGenericJobType(typeof(ConvertVertexStreamData.ConvertJob<ConvertVertexStreamData.ReadSInt8>))]
[assembly: RegisterGenericJobType(typeof(ConvertVertexStreamData.ConvertJob<ConvertVertexStreamData.ReadUInt16>))]
[assembly: RegisterGenericJobType(typeof(ConvertVertexStreamData.ConvertJob<ConvertVertexStreamData.ReadSInt16>))]
[assembly: RegisterGenericJobType(typeof(ConvertVertexStreamData.ConvertJob<ConvertVertexStreamData.ReadUInt32>))]
[assembly: RegisterGenericJobType(typeof(ConvertVertexStreamData.ConvertJob<ConvertVertexStreamData.ReadSInt32>))]

namespace nadena.dev.modular_avatar.core.editor
{
    internal static class ConvertVertexStreamData
    {
        /// <summary>
        /// Extracts a vertex attribute from the given vertex attribute stream. The elements of the vertex attribute
        /// will be placed into a returned float array after being converted to 32-bit floats.
        /// </summary>
        public static NativeArray<float> Convert(
            out JobHandle dependency,
            NativeArray<byte> rawVertexAttributeData,
            int stride,
            int offset,
            int dimension,
            VertexAttributeFormat format
        )
        {
            var elementCount = rawVertexAttributeData.Length / stride * dimension;
            var convertedData = new NativeArray<float>(elementCount, Allocator.TempJob);

            switch (format)
            {
                case VertexAttributeFormat.Float32:
                    dependency = Schedule(new ReadFloat32(), rawVertexAttributeData, convertedData, stride, offset,
                        dimension, elementCount);
                    break;
                case VertexAttributeFormat.Float16:
                    dependency = Schedule(new ReadFloat16(), rawVertexAttributeData, convertedData, stride, offset,
                        dimension, elementCount);
                    break;
                case VertexAttributeFormat.UNorm8:
                    dependency = Schedule(new ReadUNorm8(), rawVertexAttributeData, convertedData, stride, offset,
                        dimension, elementCount);
                    break;
                case VertexAttributeFormat.SNorm8:
                    dependency = Schedule(new ReadSNorm8(), rawVertexAttributeData, convertedData, stride, offset,
                        dimension, elementCount);
                    break;
                case VertexAttributeFormat.UNorm16:
                    dependency = Schedule(new ReadUNorm16(), rawVertexAttributeData, convertedData, stride, offset,
                        dimension, elementCount);
                    break;
                case VertexAttributeFormat.SNorm16:
                    dependency = Schedule(new ReadSNorm16(), rawVertexAttributeData, convertedData, stride, offset,
                        dimension, elementCount);
                    break;
                case VertexAttributeFormat.UInt8:
                    dependency = Schedule(new ReadUInt8(), rawVertexAttributeData, convertedData, stride, offset,
                        dimension, elementCount);
                    break;
                case VertexAttributeFormat.SInt8:
                    dependency = Schedule(new ReadSInt8(), rawVertexAttributeData, convertedData, stride, offset,
                        dimension, elementCount);
                    break;
                case VertexAttributeFormat.UInt16:
                    dependency = Schedule(new ReadUInt16(), rawVertexAttributeData, convertedData, stride, offset,
                        dimension, elementCount);
                    break;
                case VertexAttributeFormat.SInt16:
                    dependency = Schedule(new ReadSInt16(), rawVertexAttributeData, convertedData, stride, offset,
                        dimension, elementCount);
                    break;
                case VertexAttributeFormat.UInt32:
                    dependency = Schedule(new ReadUInt32(), rawVertexAttributeData, convertedData, stride, offset,
                        dimension, elementCount);
                    break;
                case VertexAttributeFormat.SInt32:
                    dependency = Schedule(new ReadSInt32(), rawVertexAttributeData, convertedData, stride, offset,
                        dimension, elementCount);
                    break;
                default:
                    convertedData.Dispose();
                    throw new NotSupportedException($"Unsupported vertex attribute format: {format}");
            }

            return convertedData;
        }

        private static JobHandle Schedule<TReader>(
            TReader reader,
            NativeArray<byte> rawData,
            NativeArray<float> convertedData,
            int stride, int offset, int dimension, int vertexCount
        ) where TReader : struct, IComponentReader
        {
            return new ConvertJob<TReader>
            {
                RawData = rawData,
                ConvertedData = convertedData,
                Stride = stride,
                Offset = offset,
                Dimension = dimension,
                Reader = reader
            }.Schedule(vertexCount, 64);
        }

        internal interface IComponentReader
        {
            int ByteSize { get; }
            float Read(NativeArray<byte> data, int byteOffset);
        }

        [BurstCompile]
        internal struct ConvertJob<TReader> : IJobParallelFor where TReader : struct, IComponentReader
        {
            [ReadOnly] public NativeArray<byte> RawData;
            [WriteOnly] public NativeArray<float> ConvertedData;
            public int Stride, Offset, Dimension;
            public TReader Reader;

            public void Execute(int index)
            {
                var element = index / Dimension;
                var subIndex = index % Dimension;

                var byteInde = element * Stride + Offset + subIndex * Reader.ByteSize;
                ConvertedData[index] = Reader.Read(RawData, byteInde);
            }
        }

        internal struct ReadFloat32 : IComponentReader
        {
            public int ByteSize => 4;
            public float Read(NativeArray<byte> data, int offset) => data.ReinterpretLoad<float>(offset);
        }

        internal struct ReadFloat16 : IComponentReader
        {
            public int ByteSize => 2;
            public float Read(NativeArray<byte> data, int offset) => (float)data.ReinterpretLoad<half>(offset);
        }

        internal struct ReadUNorm8 : IComponentReader
        {
            public int ByteSize => 1;
            public float Read(NativeArray<byte> data, int offset) => data[offset] / 255f;
        }

        internal struct ReadSNorm8 : IComponentReader
        {
            public int ByteSize => 1;
            public float Read(NativeArray<byte> data, int offset) => math.max((sbyte)data[offset] / 127f, -1f);
        }

        internal struct ReadUNorm16 : IComponentReader
        {
            public int ByteSize => 2;
            public float Read(NativeArray<byte> data, int offset) => data.ReinterpretLoad<ushort>(offset) / 65535f;
        }

        internal struct ReadSNorm16 : IComponentReader
        {
            public int ByteSize => 2;
            public float Read(NativeArray<byte> data, int offset) => math.max(data.ReinterpretLoad<short>(offset) / 32767f, -1f);
        }

        internal struct ReadUInt8 : IComponentReader
        {
            public int ByteSize => 1;
            public float Read(NativeArray<byte> data, int offset) => data[offset];
        }

        internal struct ReadSInt8 : IComponentReader
        {
            public int ByteSize => 1;
            public float Read(NativeArray<byte> data, int offset) => (sbyte)data[offset];
        }

        internal struct ReadUInt16 : IComponentReader
        {
            public int ByteSize => 2;
            public float Read(NativeArray<byte> data, int offset) => data.ReinterpretLoad<ushort>(offset);
        }

        internal struct ReadSInt16 : IComponentReader
        {
            public int ByteSize => 2;
            public float Read(NativeArray<byte> data, int offset) => data.ReinterpretLoad<short>(offset);
        }

        internal struct ReadUInt32 : IComponentReader
        {
            public int ByteSize => 4;
            public float Read(NativeArray<byte> data, int offset) => data.ReinterpretLoad<uint>(offset);
        }

        internal struct ReadSInt32 : IComponentReader
        {
            public int ByteSize => 4;
            public float Read(NativeArray<byte> data, int offset) => data.ReinterpretLoad<int>(offset);
        }
    }
}
