// SPDX-License-Identifier: MIT
using System.Numerics;
using static System.Numerics.Vector3;

namespace Somnium.Windows;

internal sealed class SplineMesh
{
    public SplineSamples Samples { get; }
    public Geometry Geometry { get; }
    public Vector3 Center { get; }
    public float Radius { get; }
    internal const int MaxVertices = 250000, MaxTriangles = 420000;

    public SplineMesh(SplineCurve curve)
    {
        Samples = new SplineSamples(curve);
        var frames = Samples.Frames;
        bool tube = curve.Shape == SplineShape.Tube;
        bool road = curve.Shape == SplineShape.Road;
        bool ends = !curve.Closed && curve.Caps;
        int columns = tube ? curve.Sides + 1 : road ? (curve.Stripe ? 16 : 8) : 2;
        int capSize = !ends ? 0 : tube ? (curve.Sides + 1) * 2 : road ? 8 : 0;
        int vertexCount = frames.Length * columns + capSize;
        int triangleCount = (frames.Length - 1) * (tube ? 2 * curve.Sides : columns) +
            (!ends ? 0 : tube ? 2 * curve.Sides : road ? 4 : 0);
        if (vertexCount > MaxVertices || triangleCount > MaxTriangles)
            throw new InvalidDataException("Reduza o número de lados ou a resolução para gerar esta curva.");
        var vertices = new Vertex[vertexCount];
        var indices = new int[triangleCount * 3];
        int v = 0, ix = 0;
        Vector3 lo = new(float.PositiveInfinity), hi = -lo;
        var tint = SceneData.Rgb($"#{curve.Color:X6}");
        var paint = SceneData.Rgb($"#{curve.Border:X6}");
        void Add(Vector3 p, Vector3 n, Vector2 uv, Vector3 color)
        {
            if (!float.IsFinite(p.LengthSquared()) || !float.IsFinite(uv.LengthSquared()))
                throw new InvalidDataException("A malha contém uma coordenada inválida.");
            vertices[v++] = new(p, n, uv, new(color, 1));
            lo = Min(lo, p); hi = Max(hi, p);
        }
        void Triangle(int a, int b, int c)
        {
            indices[ix++] = a; indices[ix++] = b; indices[ix++] = c;
        }
        void Join(int a, int b)
        {
            Triangle(a, a + columns, b);
            Triangle(b, a + columns, b + columns);
        }

        // Uma repetição da textura equivale a Repeat unidades de comprimento,
        // mesmo em trechos que tenham curvatura ou densidade de amostras distintas.
        var circle = new Vector2[curve.Sides + 1];
        for (int j = 0; j < curve.Sides; j++)
        {
            float angle = -MathF.Tau * j / curve.Sides;
            circle[j] = new(MathF.Cos(angle), MathF.Sin(angle));
        }
        circle[^1] = circle[0];
        foreach (var frame in frames)
        {
            float w = curve.Width * frame.Scale, length = (float)(frame.Distance / curve.Repeat);
            bool more = v + columns < vertexCount - capSize;
            if (tube)
            {
                int first = v;
                for (int j = 0; j <= curve.Sides; j++)
                {
                    var side = frame.Right * circle[j].X + frame.Up * circle[j].Y;
                    Add(frame.Point + side * (.5f * w), side, new((float)j / curve.Sides, length), tint);
                    if (j > 0 && more) Join(first + j - 1, first + j);
                }
            }
            else
            {
                void Strip(float x, float y, float u, float limit, float height, float endU, Vector3 normal, Vector3 color)
                {
                    int first = v;
                    Add(frame.Point + frame.Right * (x * w) + frame.Up * y, normal, new(u, length), color);
                    Add(frame.Point + frame.Right * (limit * w) + frame.Up * height, normal, new(endU, length), color);
                    if (more) Join(first, first + 1);
                }
                void Top(float a, float b, Vector3 color) => Strip(a, 0, a + .5f, b, 0, b + .5f, frame.Up, color);
                if (road && curve.Stripe)
                {
                    Top(-.5f, -.464f, paint); Top(-.464f, -.012f, tint); Top(-.012f, .012f, paint);
                    Top(.012f, .464f, tint); Top(.464f, .5f, paint);
                }
                else Top(-.5f, .5f, tint);
                if (road)
                {
                    float h = -curve.Height;
                    Strip(.5f, 0, 0, .5f, h, 1, frame.Right, tint * .73f);
                    Strip(.5f, h, 0, -.5f, h, 1, -frame.Up, tint * .62f);
                    Strip(-.5f, h, 0, -.5f, 0, 1, -frame.Right, tint * .73f);
                }
            }
        }

        // A largura variável e a inclinação alteram a normal efetiva. Estime
        // a derivada longitudinal em cada coluna e mantenha arestas duras.
        for (int k = 0; k < frames.Length; k++)
        {
            int prior = k > 0 ? k - 1 : curve.Closed ? frames.Length - 2 : 0;
            int next = k + 1 < frames.Length ? k + 1 : curve.Closed ? 1 : k;
            for (int j = 0; j < columns; j++)
            {
                int i = k * columns + j;
                var vertex = vertices[i];
                var along = vertices[next * columns + j].Position - vertices[prior * columns + j].Position;
                var tangent = tube ? frames[k].Right * circle[j].Y - frames[k].Up * circle[j].X
                    : vertices[i | 1].Position - vertices[i & ~1].Position;
                var normal = Cross(along, tangent);
                if (normal.LengthSquared() < 1e-18f) continue;
                normal = Normalize(normal);
                if (Dot(normal, vertex.Normal) < 0) normal = -normal;
                vertices[i] = new(vertex.Position, normal, vertex.UV, vertex.Color);
            }
        }

        void Cap(SplineFrame frame, bool start)
        {
            var normal = start ? -frame.Forward : frame.Forward;
            float half = curve.Width * frame.Scale * .5f;
            int first = v;
            void AddFace(int a, int b, int c) { if (start) Triangle(a, b, c); else Triangle(c, b, a); }
            if (tube)
            {
                Add(frame.Point, normal, new(.5f), tint);
                for (int j = 0; j < curve.Sides; j++)
                {
                    var side = frame.Right * circle[j].X + frame.Up * circle[j].Y;
                    Add(frame.Point + side * half, normal, circle[j] * .5f + new Vector2(.5f), tint);
                    AddFace(first, first + 1 + j, first + 1 + (j + 1) % curve.Sides);
                }
            }
            else if (road)
            {
                var left = frame.Point - frame.Right * half;
                var right = frame.Point + frame.Right * half;
                Add(left, normal, new(0, 0), tint);
                Add(right, normal, new(1, 0), tint);
                Add(right - frame.Up * curve.Height, normal, new(1, 1), tint);
                Add(left - frame.Up * curve.Height, normal, new(0, 1), tint);
                AddFace(first, first + 1, first + 2);
                AddFace(first + 2, first + 3, first);
            }
        }
        if (ends) { Cap(frames[0], true); Cap(frames[^1], false); }
        if (ix != indices.Length || v != vertices.Length) throw new InvalidDataException("Contagem de triângulos inconsistente.");
        Geometry = new(vertices, indices);
        Center = (hi + lo) * .5f;
        Radius = Math.Max(.01f, (hi - lo).Length() * .5f);
    }
}
