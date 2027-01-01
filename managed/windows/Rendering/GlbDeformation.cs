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
        sealed record Skin(int[] Joints, Matrix4x4[] InverseBind)
        {
            public readonly Matrix4x4[] Palette = new Matrix4x4[Joints.Length];

            public static Skin Read(JsonObject source, Buffers buffers)
            {
                var bones = source["joints"]?.AsArray() ?? throw Invalid();
                if (bones.Count is < 1 or > 65536) throw Invalid();
                var ids = bones.Select(v => Int(v)).ToArray();
                if (ids.Distinct().Count() != ids.Length) throw Invalid();
                var matrices = new Matrix4x4[ids.Length];
                if (source["inverseBindMatrices"] == null) Array.Fill(matrices, Matrix4x4.Identity);
                else
                {
                    var access = buffers.Values(source["inverseBindMatrices"]);
                    if (access.Count < ids.Length) throw Invalid();
                    for (int i = 0; i < ids.Length; i++) matrices[i] = access.Matrix(i);
                }
                return new(ids, matrices);
            }

            public void Update(Matrix4x4[] world)
            {
                for (int i = 0; i < Palette.Length; i++)
                    Palette[i] = InverseBind[i] * world[Joints[i]];
            }
        }

        readonly record struct Influence(int Joint, float Weight);

        // Compacta apenas os pesos positivos. Um vértice pode ter mais de quatro
        // influências, distribuídas entre JOINTS_n e WEIGHTS_n do mesmo índice.
        sealed record Binding(int[] Offsets, Influence[] Weights, int HighestJoint)
        {
            public static Binding? Read(JsonObject attributes, Buffers buffers, int count)
            {
                var sets = new List<(Accessor indices, Accessor weights)>();
                for (int i = 0; ; i++)
                {
                    var joints = attributes["JOINTS_" + i];
                    var factors = attributes["WEIGHTS_" + i];
                    if (joints == null && factors == null) break;
                    if (joints == null || factors == null || i >= 16) throw Invalid();
                    var ids = buffers.Values(joints);
                    var weights = buffers.Values(factors);
                    if (ids.Count != count || ids.Channels != 4 || ids.Normalized || ids.Component is not (5121 or 5123) ||
                        weights.Count != count || weights.Channels != 4 ||
                        !(weights.Component == 5126 || weights.Normalized && weights.Component is 5121 or 5123)) throw Invalid();
                    sets.Add((ids, weights));
                }
                if (sets.Count == 0) return null;
                if ((long)count * sets.Count > 4_000_000) throw Invalid();
                var offsets = new int[count + 1];
                var packed = new List<Influence>(count);
                int highest = -1;
                for (int i = 0; i < count; i++)
                {
                    float total = 0;
                    foreach (var (joints, weights) in sets)
                    {
                        var ids = joints[i];
                        var strength = weights[i];
                        for (int k = 0; k < 4; k++)
                        {
                            float w = strength[k];
                            if (w < 0) throw Invalid();
                            if (w == 0) continue;
                            int bone = (int)ids[k];
                            highest = Math.Max(highest, bone);
                            packed.Add(new(bone, w));
                            total += w;
                        }
                    }
                    if (!float.IsFinite(total)) throw Invalid();
                    for (int k = offsets[i]; k < packed.Count; k++)
                    {
                        var weight = packed[k];
                        packed[k] = new(weight.Joint, weight.Weight / total);
                    }
                    offsets[i + 1] = packed.Count;
                }
                return new(offsets, packed.ToArray(), highest);
            }

            public Matrix4x4 Blend(int vertex, Matrix4x4[] palette, Matrix4x4 fallback)
            {
                int begin = Offsets[vertex], end = Offsets[vertex + 1];
                if (begin == end) return fallback;
                var first = Weights[begin];
                var pose = palette[first.Joint];
                if (begin + 1 == end) return pose;
                pose *= first.Weight;
                for (int i = begin + 1; i < end; i++)
                {
                    var pair = Weights[i];
                    pose += palette[pair.Joint] * pair.Weight;
                }
                return pose;
            }
        }

        sealed record Morph(Accessor? Position, Accessor? Normal)
        {
            public static Morph[] Read(JsonNode? targets, Buffers buffers, int vertices)
            {
                if (targets == null) return [];
                var array = targets.AsArray();
                if (array.Count is < 1 or > 256 || (long)array.Count * vertices > 32_000_000) throw Invalid();
                var output = new Morph[array.Count];
                for (int i = 0; i < output.Length; i++)
                {
                    var target = array[i] ?? throw Invalid();
                    Accessor? Delta(string key)
                    {
                        if (target[key] == null) return null;
                        var source = buffers.Values(target[key]);
                        if (source.Count != vertices || source.Channels != 3 || source.Component != 5126) throw Invalid();
                        return source;
                    }
                    output[i] = new(Delta("POSITION"), Delta("NORMAL"));
                }
                return output;
            }
        }

        sealed class Primitive(Geometry geometry, DrawData draw, Binding? binding, Morph[] targets, bool generatedNormals, bool doubleSided)
        {
            public readonly Geometry Geometry = geometry;
            public DrawData Draw = draw;
            public readonly Binding? Binding = binding;
            public readonly Morph[] Targets = targets;
            public readonly bool GeneratedNormals = generatedNormals;
            public readonly bool DoubleSided = doubleSided;
        }

        static Vector3 Unit(Vector3 v)
        {
            float squared = v.LengthSquared();
            return squared > 1e-18f && float.IsFinite(squared) ? v / MathF.Sqrt(squared) : Vector3.UnitY;
        }

        static Vector3 SkinNormal(Vector3 normal, in Matrix4x4 pose)
        {
            // Cofatores da parte linear, equivalentes à inversa transposta após
            // normalização. Funciona com articulações escaladas e espelhadas.
            Vector3 a = new(pose.M11, pose.M12, pose.M13);
            Vector3 b = new(pose.M21, pose.M22, pose.M23);
            Vector3 c = new(pose.M31, pose.M32, pose.M33);
            var first = Vector3.Cross(b, c);
            float determinant = Vector3.Dot(a, first);
            if (Math.Abs(determinant) < 1e-12f) return Unit(Vector3.TransformNormal(normal, pose));
            var n = first * normal.X + Vector3.Cross(c, a) * normal.Y + Vector3.Cross(a, b) * normal.Z;
            return Unit(determinant < 0 ? -n : n);
        }

        // A geometria original é imutável. Cada par instância/primitiva conserva o
        // próprio buffer de saída enquanto a pose muda. O picking usa esse mesmo buffer.
        sealed class DeformedMesh
        {
            Geometry? result;
            Vector3[]? normals;
            Matrix4x4[] priorPalette = [];
            float[] priorWeights = [];
            Matrix4x4 priorLocal;
            int id;

            public int Update(SceneRenderer renderer, Primitive input, Skin? skin, float[] weights, Matrix4x4 local)
            {
                Matrix4x4[] palette = skin?.Palette ?? [];
                if (id != 0 && (skin == null || local == priorLocal) &&
                    priorPalette.AsSpan().SequenceEqual(palette) && priorWeights.AsSpan().SequenceEqual(weights)) return id;

                id = renderer.Upload(Evaluate(input, skin, weights, local), id);
                if (priorWeights.Length != weights.Length) priorWeights = new float[weights.Length];
                if (priorPalette.Length != palette.Length) priorPalette = new Matrix4x4[palette.Length];
                weights.CopyTo(priorWeights, 0);
                palette.CopyTo(priorPalette, 0);
                priorLocal = local;
                return id;
            }

            public Geometry Evaluate(Primitive input, Skin? skin, float[] weights, Matrix4x4 local)
            {
                Matrix4x4[] palette = skin?.Palette ?? [];
                var source = input.Geometry.Vertices;
                result ??= new Geometry(new Vertex[source.Length], input.Geometry.Indices);
                var output = result.Vertices;
                for (int i = 0; i < source.Length; i++)
                {
                    ref readonly var original = ref source[i];
                    var position = original.Position;
                    var normal = original.Normal;
                    // As deformações relativas precedem a transformação pelos ossos.
                    for (int k = 0; k < weights.Length; k++)
                    {
                        float w = weights[k];
                        if (w == 0) continue;
                        var target = input.Targets[k];
                        if (target.Position != null) position += target.Position.V3(i) * w;
                        if (target.Normal != null) normal += target.Normal.V3(i) * w;
                    }
                    if (skin != null)
                    {
                        var blended = input.Binding!.Blend(i, palette, local);
                        position = Vector3.Transform(position, blended);
                        if (!input.GeneratedNormals) normal = SkinNormal(normal, blended);
                    }
                    else normal = Unit(normal);
                    if (!float.IsFinite(position.LengthSquared())) throw Invalid();
                    output[i] = new(position, normal, original.UV, original.Color);
                }
                if (input.GeneratedNormals)
                {
                    normals ??= new Vector3[output.Length];
                    Array.Clear(normals);
                    var indices = result.Indices;
                    for (int j = 0; j < indices.Length; j += 3)
                    {
                        int a = indices[j], b = indices[j + 1], c = indices[j + 2];
                        var face = Vector3.Cross(output[b].Position - output[a].Position, output[c].Position - output[a].Position);
                        normals[a] += face; normals[b] += face; normals[c] += face;
                    }
                    for (int i = 0; i < output.Length; i++)
                    {
                        var v = output[i];
                        output[i] = new(v.Position, Unit(normals[i]), v.UV, v.Color);
                    }
                }
                return result;
            }
        }
    }
}
