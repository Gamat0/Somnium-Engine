// SPDX-License-Identifier: MIT
using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json.Nodes;
using static Somnium.Windows.SceneData;

namespace Somnium.Windows;

public sealed partial class SceneRenderer
{
    sealed partial class GlbAsset
    {
        // Interpreta os atributos no buffer original. A expansão dos dados
        // esparsos só acontece uma vez por accessor, no carregamento.
        sealed class Buffers(JsonObject doc, ReadOnlyMemory<byte> bin)
        {
            readonly Dictionary<int, Accessor> views = [];
            long expanded;
            public ReadOnlyMemory<byte> View(int index)
            {
                var view = Entry(doc["bufferViews"], index);
                int start = Int(view["byteOffset"], 0), length = Int(view["byteLength"]);
                if (Int(view["buffer"]) != 0 || start < 0 || length < 0 || start > bin.Length - length) throw Invalid();
                return bin.Slice(start, length);
            }

            public Accessor Values(JsonNode? index)
            {
                int id = Int(index);
                if (views.TryGetValue(id, out var existing)) return existing;
                var entry = Entry(doc["accessors"], id);
                int view = Int(entry["bufferView"]);
                int stride = view == -1 ? 0 : Int(Entry(doc["bufferViews"], view)["byteStride"], 0);
                return views[id] = new Accessor(entry, this, stride);
            }

            public byte[] Expand(long bytes)
            {
                expanded += bytes;
                if (bytes < 0 || expanded > 128L * 1024 * 1024)
                    throw new InvalidDataException("Os atributos esparsos do GLB excedem o limite de memória.");
                return new byte[(int)bytes];
            }
        }

        sealed class Accessor
        {
            readonly ReadOnlyMemory<byte> data;
            readonly int size, stride;
            public int Component { get; }
            public int Channels { get; }
            public bool Normalized { get; }
            public int Count { get; }

            public Accessor(JsonObject a, Buffers buffers, int step)
            {
                Component = Int(a["componentType"]);
                Normalized = Flag(a["normalized"]);
                size = Component switch { 5120 or 5121 => 1, 5122 or 5123 => 2, 5125 or 5126 => 4, _ => throw Invalid() };
                Channels = Text(a["type"]) switch
                {
                    "SCALAR" => 1,
                    "VEC2" => 2,
                    "VEC3" => 3,
                    "VEC4" => 4,
                    "MAT4" => 16,
                    _ => throw Invalid()
                };
                int itemSize = size * Channels;
                stride = step == 0 ? itemSize : step;
                Count = Int(a["count"]);
                int offset = Int(a["byteOffset"], 0);
                if (Count is < 1 or > 6_000_000 || offset < 0 || stride < itemSize ||
                    (Normalized && Component is 5125 or 5126)) throw Invalid();
                bool hasBase = a["bufferView"] != null;
                if (hasBase)
                {
                    var view = buffers.View(Int(a["bufferView"]));
                    if (offset + (Count - 1L) * stride + itemSize > view.Length) throw Invalid();
                    data = view[offset..];
                }
                else if (offset != 0) throw Invalid();
                if (a["sparse"] == null && hasBase) return;

                var dense = buffers.Expand(Count * (long)itemSize);
                if (hasBase)
                    for (int i = 0; i < Count; i++)
                        data.Span.Slice(i * stride, itemSize).CopyTo(dense.AsSpan(i * itemSize));
                stride = itemSize;
                data = dense;
                if (a["sparse"] == null) return;
                var sparse = a["sparse"]!;
                int count = Int(sparse["count"]);
                if (count < 1 || count > Count) throw Invalid();

                ReadOnlyMemory<byte> Chunk(JsonNode? part, int width)
                {
                    if (part == null) throw Invalid();
                    int start = Int(part["byteOffset"], 0);
                    var chunk = buffers.View(Int(part["bufferView"]));
                    if (start < 0 || start + (long)width * count > chunk.Length) throw Invalid();
                    return chunk.Slice(start, width * count);
                }
                int indexSize = Int(sparse["indices"]?["componentType"]) switch
                {
                    5121 => 1,
                    5123 => 2,
                    5125 => 4,
                    _ => throw Invalid()
                };
                var indices = Chunk(sparse["indices"], indexSize).Span;
                var values = Chunk(sparse["values"], itemSize).Span;
                int last = -1;
                for (int i = 0; i < count; i++)
                {
                    var p = indices[(i * indexSize)..];
                    int index = indexSize switch
                    {
                        1 => p[0],
                        2 => BinaryPrimitives.ReadUInt16LittleEndian(p),
                        _ => BinaryPrimitives.ReadInt32LittleEndian(p)
                    };
                    if (index <= last || index >= Count) throw Invalid();
                    values.Slice(i * itemSize, itemSize).CopyTo(dense.AsSpan(index * itemSize));
                    last = index;
                }
            }

            float Read(int offset)
            {
                var p = data.Span[offset..];
                float value = Component switch
                {
                    5120 => (sbyte)p[0] / (Normalized ? 127f : 1f),
                    5121 => p[0] / (Normalized ? 255f : 1f),
                    5122 => BinaryPrimitives.ReadInt16LittleEndian(p) / (Normalized ? 32767f : 1f),
                    5123 => BinaryPrimitives.ReadUInt16LittleEndian(p) / (Normalized ? 65535f : 1f),
                    5125 => BinaryPrimitives.ReadUInt32LittleEndian(p),
                    _ => BinaryPrimitives.ReadSingleLittleEndian(p)
                };
                if (!float.IsFinite(value)) throw Invalid();
                return Normalized ? MathF.Max(-1, value) : value;
            }

            public Vector4 this[int i]
            {
                get
                {
                    if ((uint)i >= Count || Channels > 4) throw Invalid();
                    int p = i * stride;
                    return new(Read(p), Channels > 1 ? Read(p + size) : 0, Channels > 2 ? Read(p + 2 * size) : 0,
                               Channels > 3 ? Read(p + 3 * size) : 1);
                }
            }

            public Vector3 V3(int i)
            {
                Vector4 v = this[i];
                return new(v.X, v.Y, v.Z);
            }

            public Matrix4x4 Matrix(int i)
            {
                if (Channels != 16 || Component != 5126 || (uint)i >= Count) throw Invalid();
                int p = i * stride;
                // A ordem linear das colunas glTF representa as linhas equivalentes
                // no System.Numerics, que transforma vetores à esquerda da matriz.
                return new(Read(p), Read(p + 4), Read(p + 8), Read(p + 12),
                    Read(p + 16), Read(p + 20), Read(p + 24), Read(p + 28),
                    Read(p + 32), Read(p + 36), Read(p + 40), Read(p + 44),
                    Read(p + 48), Read(p + 52), Read(p + 56), Read(p + 60));
            }
        }
    }
}
