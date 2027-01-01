// SPDX-License-Identifier: MIT
using System.Numerics;
using static Somnium.Windows.SceneData;

namespace Somnium.Windows;

// Leitura de uma cópia geométrica de um GLB externo. Os accessors e matrizes
// seguem o mesmo caminho do renderizador. Nunca substitui o recurso original.
public sealed partial class SceneRenderer
{
    internal static ModelingMesh ImportStaticMesh(JsonObject doc, ReadOnlyMemory<byte> bin) => GlbAsset.StaticCopy(doc, bin);

    sealed partial class GlbAsset
    {
        static int FaceRgb(Vector3 linear)
        {
            static int Channel(float c)
            {
                c = Math.Clamp(c, 0, 1);
                return (int)MathF.Round(255 * (c <= .0031308f ? 12.92f * c : 1.055f * MathF.Pow(c, 1 / 2.4f) - .055f));
            }
            return (Channel(linear.X) << 16) | (Channel(linear.Y) << 8) | Channel(linear.Z);
        }

        public static ModelingMesh StaticCopy(JsonObject doc, ReadOnlyMemory<byte> bin)
        {
            static InvalidDataException Animated() => new("A Modelagem aceita apenas GLB estático, sem esqueleto, animação ou morph targets.");
            if (doc.A("skins").Count != 0 || doc.A("animations").Count != 0) throw Animated();
            var buffers = new Buffers(doc, bin);
            List<Vector3> points = [];
            List<ModelingFace> faces = [];
            HashSet<int> visited = [];
            int remaining = ModelingMesh.MaxFaces;
            void Visit(int id, Matrix4x4 parent, int depth)
            {
                if (depth > 128 || !visited.Add(id)) throw Invalid();
                var node = Entry(doc["nodes"], id);
                if (node["skin"] != null || node["weights"] != null) throw Animated();
                Matrix4x4 local;
                if (node["matrix"] is JsonArray { Count: 16 } m)
                {
                    float V(int i) => Number(m[i]);
                    local = new(V(0), V(1), V(2), V(3), V(4), V(5), V(6), V(7),
                        V(8), V(9), V(10), V(11), V(12), V(13), V(14), V(15));
                }
                else local = new Pose(Vec(node["translation"]), Rotation(Vec4(node["rotation"], Vector4.UnitW)),
                    Vec(node["scale"], Vector3.One)).Local;
                var world = local * parent;
                if (node["mesh"] != null)
                {
                    var mesh = Entry(doc["meshes"], Int(node["mesh"]));
                    var welded = new Dictionary<Vector3, int>();
                    bool reverse = world.GetDeterminant() < 0;
                    foreach (var part in mesh.Objects("primitives"))
                    {
                        if (part.A("targets").Count > 0) throw Animated();
                        var attributes = part["attributes"]?.AsObject() ?? throw Invalid();
                        var position = buffers.Values(attributes["POSITION"]);
                        var indices = part["indices"] == null ? null : buffers.Values(part["indices"]);
                        var colors = attributes["COLOR_0"] == null ? null : buffers.Values(attributes["COLOR_0"]);
                        var material = part["material"] == null ? null : Entry(doc["materials"], Int(part["material"]));
                        var baseColor = Vec(material?["pbrMetallicRoughness"]?["baseColorFactor"], Vector3.One);
                        int count = indices?.Count ?? position.Count;
                        if (Int(part["mode"], 4) != 4 || position.Channels != 3 || count % 3 != 0 ||
                            indices != null && (indices.Channels != 1 || indices.Normalized) ||
                            colors != null && (colors.Count != position.Count || colors.Channels is not (3 or 4))) throw Invalid();
                        if ((remaining -= count / 3) < 0) throw new InvalidDataException("O GLB excede 60 mil triângulos para edição.");
                        int Corner(int start, ref Vector3 color)
                        {
                            int index = indices == null ? start : (int)indices[start].X;
                            var p = Vector3.Transform(position.V3(index), world);
                            if (colors != null) color += colors.V3(index);
                            if (welded.TryGetValue(p, out int mapped)) return mapped;
                            if (points.Count == ModelingMesh.MaxPoints)
                                throw new InvalidDataException("O GLB excede 100 mil pontos para edição.");
                            welded[p] = mapped = points.Count; points.Add(p);
                            return mapped;
                        }
                        for (int i = 0; i < count; i += 3)
                        {
                            var color = Vector3.Zero;
                            int a = Corner(i, ref color), b = Corner(i + 1, ref color), c = Corner(i + 2, ref color);
                            if (a == b || b == c || a == c) continue;
                            int rgb = FaceRgb(colors == null ? baseColor : baseColor * color / 3);
                            faces.Add(new(reverse ? [a, c, b] : [a, b, c], rgb));
                        }
                    }
                }
                foreach (var child in node.A("children")) Visit(Int(child), world, depth + 1);
            }

            var scene = Entry(doc["scenes"], Int(doc["scene"], 0));
            foreach (var item in scene.A("nodes")) Visit(Int(item), Matrix4x4.Identity, 0);
            return ModelingMesh.Compact(points, faces, false);
        }
    }
}
