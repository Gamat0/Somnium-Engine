// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json.Nodes;
using static Somnium.Windows.SceneData;
using static System.Numerics.Vector3;

namespace Somnium.Windows;

internal sealed class Geometry(Vertex[] vertices, int[] indices)
{
    public Vertex[] Vertices { get; } = vertices;
    public int[] Indices { get; } = indices;

    // Os triângulos usam ordem anti-horária vistos pela face externa. A origem
    // das texturas está no canto superior esquerdo, inclusive nos sprites.
    private sealed class Builder
    {
        readonly List<Vertex> vertices = [];
        readonly List<int> indices = [];

        public void Quad(Vector3 center, Vector3 right, Vector3 up, Vector3 normal, Vector4 tint)
        {
            int i = vertices.Count;
            vertices.Add(new(center - right - up, normal, new(0, 1), tint));
            vertices.Add(new(center + right - up, normal, new(1, 1), tint));
            vertices.Add(new(center + right + up, normal, new(1, 0), tint));
            vertices.Add(new(center - right + up, normal, new(0, 0), tint));
            indices.AddRange([i, i + 1, i + 2, i, i + 2, i + 3]);
        }

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector2 ta, Vector2 tb, Vector2 tc)
        {
            Vector3 n = Normalize(Cross(b - a, c - a));
            int i = vertices.Count;
            vertices.Add(new(a, n, ta, Vector4.One));
            vertices.Add(new(b, n, tb, Vector4.One));
            vertices.Add(new(c, n, tc, Vector4.One));
            indices.AddRange([i, i + 1, i + 2]);
        }

        public void Grid(int w, int h, Func<float, float, Vertex> vertex, HashSet<int>? holes = null)
        {
            int start = vertices.Count;
            for (int j = 0; j <= h; ++j)
                for (int i = 0; i <= w; ++i)
                {
                    vertices.Add(vertex(i / (float)w, j / (float)h));
                    if (i == w || j == h || holes?.Contains((h - 1 - j) * w + i) == true) continue;
                    int a = start + j * (w + 1) + i;
                    int b = a + w + 1;
                    indices.AddRange([a, a + 1, b, b, a + 1, b + 1]);
                }
        }

        public Geometry Build() => new(vertices.ToArray(), indices.ToArray());
    }

    public static Geometry Shape(string shape)
    {
        var g = new Builder();
        var x = UnitX * 0.5f;
        var y = UnitY * 0.5f;
        var z = UnitZ * 0.5f;
        switch (shape)
        {
            case "overlay":
            case "sprite":
            case "plane":
            case "text":
                float half = shape == "overlay" ? 1 : 0.5f;
                g.Quad(Zero, UnitX * half, UnitY * half, UnitZ, Vector4.One);
                break;
            case "circle":
                Disc(g, Zero, UnitX, UnitY, 40);
                break;
            case "box":
                g.Quad(z, x, y, UnitZ, Vector4.One);
                g.Quad(-z, -x, y, -UnitZ, Vector4.One);
                g.Quad(x, -z, y, UnitX, Vector4.One);
                g.Quad(-x, z, y, -UnitX, Vector4.One);
                g.Quad(y, x, -z, UnitY, Vector4.One);
                g.Quad(-y, x, z, -UnitY, Vector4.One);
                break;
            case "crystal":
                {
                    Vector3[] belt = [z, x, -z, -x, z];
                    for (int i = 0; i < 4; i++)
                    {
                        var a = belt[i];
                        var b = belt[i + 1];
                        g.Triangle(a, b, y, new(i / 4f, .5f), new((i + 1) / 4f, .5f), new((i + .5f) / 4f, 0));
                        g.Triangle(b, a, -y, new((i + 1) / 4f, .5f), new(i / 4f, .5f), new((i + .5f) / 4f, 1));
                    }
                    break;
                }
            case "torus":
                g.Grid(48, 10, (u, v) =>
                {
                    var ring = new Vector3(MathF.Cos(u * MathF.Tau), MathF.Sin(u * MathF.Tau), 0);
                    var n = ring * MathF.Cos(v * MathF.Tau) + UnitZ * MathF.Sin(v * MathF.Tau);
                    return new(ring * .455f + n * .045f, n, new(u, 1 - v), Vector4.One);
                });
                break;
            case "cylinder":
                g.Grid(24, 1, (u, v) =>
                {
                    var n = Around(u);
                    return new(n * .5f + UnitY * (v - .5f), n, new(u, 1 - v), Vector4.One);
                });
                Disc(g, y, UnitX, -UnitZ, 24);
                Disc(g, -y, UnitX, UnitZ, 24);
                break;
            case "cone":
                for (int i = 0; i < 9; i++)
                    g.Triangle(Around(i / 9f) * .5f - y, Around((i + 1) / 9f) * .5f - y, y,
                               new(i / 9f, 1), new((i + 1) / 9f, 1), new((i + .5f) / 9f, 0));
                Disc(g, -y, UnitX, UnitZ, 9);
                break;
            case "capsule":
            case "sphere":
                bool capsule = shape == "capsule";
                g.Grid(capsule ? 18 : 32, capsule ? 17 : 18, (u, v) =>
                {
                    float latitude = capsule ? (v < .5f ? v * 17 / 16 : (v * 17 - 1) / 16) : v;
                    float theta = (latitude - .5f) * MathF.PI;
                    var n = Around(u - .25f) * MathF.Cos(theta) + UnitY * MathF.Sin(theta);
                    var p = n * .5f;
                    if (capsule)
                    {
                        p.Y = (p.Y + (v < .5f ? -.365f : .365f)) / 1.73f;
                        n.Y *= 1.73f;
                        n = Normalize(n);
                    }
                    return new(p, n, new(u, 1 - v), Vector4.One);
                });
                break;
            default:
                return Shape("box");
        }
        return g.Build();
    }

    private static Vector3 Around(float u) => new(MathF.Sin(u * MathF.Tau), 0, MathF.Cos(u * MathF.Tau));

    private static void Disc(Builder g, Vector3 center, Vector3 x, Vector3 y, int count)
    {
        Vector2 At(int i) => new(MathF.Cos(i * MathF.Tau / count) * .5f, MathF.Sin(i * MathF.Tau / count) * .5f);
        Vector3 Position(Vector2 p) => center + p.X * x + p.Y * y;
        Vector2 Uv(Vector2 p) => new(.5f + p.X, .5f - p.Y);
        for (int i = 0; i < count; ++i)
        {
            var a = At(i);
            var b = At(i + 1);
            g.Triangle(center, Position(a), Position(b), new(.5f), Uv(a), Uv(b));
        }
    }

    public static Geometry Tiles(JsonObject tiles)
    {
        var g = new Builder();
        float size = Number(tiles["cell"], 1);
        if (tiles["data"] is JsonObject cells)
            foreach (var (key, value) in cells)
            {
                var pair = key.Split(',');
                if (pair.Length == 2 && int.TryParse(pair[0], out var x) && int.TryParse(pair[1], out var y))
                    g.Quad(new(x * size, y * size, 0), UnitX * size / 2, UnitY * size / 2,
                           UnitZ, new(Rgb(value), 1));
            }
        return g.Build();
    }

    public static float[]? TerrainSamples(JsonNode? values)
    {
        if (values is not JsonArray { Count: >= 9 and <= 16641 } list) return null;
        int side = (int)Math.Sqrt(list.Count);
        if (side * side != list.Count) return null;
        var data = new float[list.Count];
        for (int i = 0; i < data.Length; i++) data[i] = Number(list[i]);
        return data;
    }

    // A malha pode usar detalhe diferente do mapa de alturas salvo no projeto.
    public static float TerrainSample(float x, float z, float seed, float[]? samples)
    {
        if (samples == null)
            return (MathF.Sin(x * 9 + seed) * MathF.Cos(z * 11 - seed) + .4f * MathF.Sin((x + z) * 18 - seed) +
                .16f * MathF.Sin(x * 34) * MathF.Sin(z * 34 + seed)) * .32f;
        int side = (int)Math.Sqrt(samples.Length);
        float u = Math.Clamp(x + .5f, 0, 1) * (side - 1);
        float v = Math.Clamp(z + .5f, 0, 1) * (side - 1);
        int a = Math.Min((int)u, side - 2), b = Math.Min((int)v, side - 2);
        int i = a + b * side;
        return float.Lerp(float.Lerp(samples[i], samples[i + 1], u - a),
            float.Lerp(samples[i + side], samples[i + side + 1], u - a), v - b);
    }

    public static Geometry Terrain(int detail, float seed, float height, Vector3 bottom, Vector3 top, float[]? samples = null,
        TerrainSurface? surface = null)
    {
        var g = new Builder();
        var palette = surface?.Layers.Select(color => Rgb(color)).ToArray();
        float H(float x, float z) => TerrainSample(x, z, seed, samples);
        g.Grid(detail, detail, (u, v) =>
        {
            float x = u - .5f, z = .5f - v, h = H(x, z), step = .5f / detail;
            var normal = new Vector3((H(x - step, z) - H(x + step, z)) * height, 2 * step,
                                     (H(x, z - step) - H(x, z + step)) * height);
            var tint = Lerp(bottom, top, Math.Clamp(h * 2, 0, 1));
            if (surface?.Paint != null)
            {
                int i = (int)MathF.Round((1 - v) * detail) * (detail + 1) + (int)MathF.Round(u * detail);
                tint = surface.ColorAt(i, tint, palette!);
            }
            return new(new(x, h * height, z), Normalize(normal), new(u, 1 - v), new(tint, 1));
        }, surface?.Holes);
        return g.Build();
    }

    public static Geometry Emitter(int count, float spread)
    {
        // A geometria é invariável. Cada vértice envia a origem e a fase ao
        // shader, que calcula a trajetória e orienta o quadrado para a câmera.
        static float Seed(int i)
        {
            double f = Math.Sin(i * 91.115 + 3.25) * 423.84;
            return (float)(f - Math.Floor(f));
        }
        var g = new Builder();
        for (int i = 0; i < count; ++i)
        {
            var p = new Vector3(Seed(i * 3), Seed(i * 3 + 1), Seed(i * 3 + 2)) - new Vector3(.5f);
            g.Quad(p * spread, Zero, Zero, new(Seed(i * 6 + 1), 0, 0), Vector4.One);
        }
        return g.Build();
    }
}
