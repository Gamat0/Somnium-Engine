// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using static Somnium.Windows.SceneData;

namespace Somnium.Windows;

// A cópia usada pelo motor é independente do material e do arquivo de origem.
// Posição, rotação, escala e deslocamento pertencem ao corpo, não aos vértices.
internal static class PhysicsMesh
{
    const int MaxVertices = 65536, MaxIndices = 393216;
    public const string StaticOnly = "Remova a malha de colisão antes de trocar o tipo do corpo ou a forma.";

    public static bool SolidTerrain(JsonObject entity) =>
        Text(entity["parent"]) == "" && Flag(entity["terrain"]?["solid"]) &&
        (entity["rotation"] is not JsonArray rotation || rotation.All(n => Number(n) % 360 == 0)) &&
        Math.Abs(Number(entity["scale"]?[0], 1)) > 1e-8 && Math.Abs(Number(entity["scale"]?[2], 1)) > 1e-8;

    public static bool Available(JsonObject entity) =>
        Text(entity["parent"]) == "" && !Flag(entity["terrain"]?["solid"]) && !Flag(entity["tiles"]?["solid"]) &&
        Text(entity["collider"]?["type"], "static") == "static" &&
        Text(entity["mesh"]?["shape"]) is "box" or "sphere" or "cylinder" or "cone" or "torus" or "capsule"
            or "crystal" or "plane" or "circle" or "model";

    public static JsonObject Bake(JsonObject entity, JsonObject? project)
    {
        if (!Available(entity))
            throw new InvalidDataException("Escolha uma forma 3D ou modelo GLB na raiz, com corpo estático e sem terreno ou mapa sólido.");
        var mesh = entity["mesh"]!.AsObject();
        string shape = Text(mesh["shape"]);
        if (shape != "model") return Collect([(Geometry.Shape(shape), Matrix4x4.Identity)]);
        var asset = (project?["assets"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(a => Text(a["id"]) == Text(mesh["asset"]));
        if (asset == null || Text(asset["kind"]) != "model")
            throw new InvalidDataException("O modelo GLB do objeto não está disponível no projeto.");
        byte[] bytes;
        try { bytes = SceneData.Decode(Text(asset["data"])); }
        catch (FormatException ex) { throw new InvalidDataException("O arquivo GLB incorporado está corrompido.", ex); }
        return BakeGlb(bytes, Text(mesh["clip"]));
    }

    public static JsonObject BakeGlb(byte[] bytes, string clip = "")
    {
        try { return Collect(SceneRenderer.CollisionGeometry(bytes, clip)); }
        catch (Exception ex) when (ex is ArgumentException or FormatException or System.Text.Json.JsonException
            or InvalidOperationException or NotSupportedException or OverflowException or IndexOutOfRangeException)
        {
            throw new InvalidDataException($"Não foi possível gerar a malha a partir do GLB. {ex.Message}", ex);
        }
    }

    static JsonObject Collect(IEnumerable<(Geometry Mesh, Matrix4x4 Pose)> pieces)
    {
        var points = new JsonArray();
        var indices = new JsonArray();
        var lookup = new Dictionary<Vector3, int>();
        int Append(Vector3 p)
        {
            if (lookup.TryGetValue(p, out int prior)) return prior;
            if (!(MathF.Abs(p.X) <= 1e6f && MathF.Abs(p.Y) <= 1e6f && MathF.Abs(p.Z) <= 1e6f))
                throw new InvalidDataException("A malha contém uma coordenada inválida ou fora do intervalo de ±1.000.000.");
            if (points.Count >= MaxVertices)
                throw new InvalidDataException("A malha excede 65.536 vértices únicos. Simplifique o modelo antes de gerar o colisor.");
            int index = points.Count;
            points.Add(new JsonArray(p.X, p.Y, p.Z));
            lookup.Add(p, index);
            return index;
        }

        bool hasSurface = false;
        foreach (var (mesh, matrix) in pieces)
        {
            if (mesh.Indices.Length > MaxIndices - indices.Count)
                throw new InvalidDataException("A malha excede 131.072 triângulos. Simplifique o modelo antes de gerar o colisor.");
            Vector3 At(int k) => Vector3.Transform(mesh.Vertices[mesh.Indices[k]].Position, matrix);
            for (int i = 0; i < mesh.Indices.Length; i += 3)
            {
                var a = At(i); var b = At(i + 1); var c = At(i + 2);
                // A ordem das faces também é a ordem usada por RaycastHit.triangleIndex.
                indices.Add(Append(a)); indices.Add(Append(b)); indices.Add(Append(c));
                if (!hasSurface)
                {
                    Vector3 x = b - a, y = c - a;
                    hasSurface = Vector3.Cross(x, y).LengthSquared() > 1e-24 * x.LengthSquared() * y.LengthSquared();
                }
            }
        }
        if (!hasSurface) throw new InvalidDataException("O modelo não contém triângulos com área.");
        return new JsonObject { ["vertices"] = points, ["indices"] = indices };
    }

    public static string Summary(JsonNode? data) =>
        data?["indices"] is JsonArray indices && data["vertices"] is JsonArray vertices
            ? $"{indices.Count / 3:N0} triângulos   ·   {vertices.Count:N0} vértices" : "Malha inválida";

    // Uma malha gerada é sempre substituída como um todo. A tabela fraca
    // permite reutilizar as arestas durante edição e simulação sem reter cenas.
    static readonly ConditionalWeakTable<JsonObject, Wireframe> cache = new();
    internal static Wireframe Read(JsonObject data) => cache.GetValue(data, static source => new Wireframe(source));
    internal static Wireframe ReadTerrain(JsonObject terrain) => cache.GetValue(terrain, static source => new Wireframe(source, true));

    internal sealed class Wireframe
    {
        readonly Vector3[] vertices = [];
        readonly (int A, int B)[] edges = [];
        public readonly Vector3 Midpoint, Half;
        public readonly int Triangles;
        public Wireframe(JsonObject data, bool terrain = false)
        {
            int[] indices;
            if (terrain)
            {
                int detail = Math.Clamp((int)Number(data["detail"], 48), 2, 128);
                var surface = new TerrainSurface(detail);
                if (data["holes"] is JsonArray holes)
                    foreach (var hole in holes) surface.Holes.Add((int)Number(hole, -1));
                var geometry = Geometry.Terrain(detail, Number(data["seed"], 4), Number(data["height"], 1),
                    Vector3.One, Vector3.One, Geometry.TerrainSamples(data["heights"]), surface);
                vertices = geometry.Vertices.Select(v => v.Position).ToArray();
                indices = geometry.Indices;
            }
            else
            {
                if (data["vertices"] is not JsonArray { Count: >= 3 and <= MaxVertices } source ||
                    data["indices"] is not JsonArray { Count: >= 3 and <= MaxIndices } faces) return;
                vertices = new Vector3[source.Count];
                for (int i = 0; i < vertices.Length; ++i) vertices[i] = Vec(source[i]);
                indices = new int[faces.Count];
                for (int i = 0; i < indices.Length; ++i) indices[i] = (int)Number(faces[i], -1);
            }
            Triangles = indices.Length / 3;
            var min = new Vector3(float.PositiveInfinity);
            var max = new Vector3(float.NegativeInfinity);
            var unique = new Dictionary<(int, int), (Vector3 Face, bool Visible)>();
            void Side(int a, int b, Vector3 normal)
            {
                var pair = a < b ? (a, b) : (b, a);
                if (unique.TryGetValue(pair, out var first))
                {
                    // Oculte só as diagonais internas de uma superfície plana.
                    if (MathF.Abs(Vector3.Dot(first.Face, normal)) > .999999f)
                        unique[pair] = (first.Face, false);
                }
                else unique.Add(pair, (normal, true));
            }
            for (int i = 0; i + 2 < indices.Length; i += 3)
            {
                int a = indices[i], b = indices[i + 1], c = indices[i + 2];
                if ((uint)a >= vertices.Length || (uint)b >= vertices.Length || (uint)c >= vertices.Length) continue;
                var p = vertices[a]; var q = vertices[b]; var r = vertices[c];
                var n = Vector3.Cross(q - p, r - p);
                if (!(n.LengthSquared() > 0)) continue;
                n = Vector3.Normalize(n);
                min = Vector3.Min(min, Vector3.Min(p, Vector3.Min(q, r)));
                max = Vector3.Max(max, Vector3.Max(p, Vector3.Max(q, r)));
                Side(a, b, n); Side(b, c, n); Side(c, a, n);
            }
            if (unique.Count == 0) return;
            Midpoint = (min + max) / 2;
            Half = (max - min) / 2;
            edges = unique.Where(e => e.Value.Visible).Select(e => e.Key).ToArray();
        }

        public void Draw(Vector3 center, Quaternion turn, Vector3 scale, Action<Vector3, Vector3> segment)
        {
            var points = System.Buffers.ArrayPool<Vector3>.Shared.Rent(vertices.Length);
            try
            {
                for (int i = 0; i < vertices.Length; ++i)
                    points[i] = center + Vector3.Transform(vertices[i] * scale, turn);
                foreach (var (a, b) in edges) segment(points[a], points[b]);
            }
            finally { System.Buffers.ArrayPool<Vector3>.Shared.Return(points); }
        }
    }
}
