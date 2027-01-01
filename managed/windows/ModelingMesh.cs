// SPDX-License-Identifier: MIT
using System.Numerics;
using static System.Numerics.Vector3;

namespace Somnium.Windows;

internal readonly record struct ModelingFace(int[] Loop, int Rgb)
{
    public IEnumerable<(int A, int B)> Sides()
    {
        for (int i = 0; i < Loop.Length; i++) yield return (Loop[i], Loop[(i + 1) % Loop.Length]);
    }
}

internal readonly record struct ModelingEdge(int A, int B)
{
    public static ModelingEdge Pair(int a, int b) => a < b ? new(a, b) : new(b, a);
}

internal readonly record struct ModelingTriangle(int A, int B, int C, int Face);

// Cada edição produz outra malha. O histórico compartilha os polígonos que não mudam.
// O modelo de edição mantém as faces inteiras, inclusive nos arquivos GLB exportados.
internal sealed class ModelingMesh
{
    internal const int MaxPoints = 100_000, MaxFaces = 60_000, MaxCorners = 300_000, MaxSides = 512;
    internal readonly Vector3[] Points, Normals;
    internal readonly ModelingFace[] Faces;
    internal readonly ModelingTriangle[] Triangles;
    internal readonly ModelingEdge[] Edges;
    internal readonly Dictionary<ModelingEdge, List<int>> Incidence = [];
    internal readonly Vector3 MinPoint, MaxPoint;
    internal readonly int Corners;
    internal readonly bool Smooth;

    public Vector3 Center => (MinPoint + MaxPoint) * .5f;
    public float Radius => Math.Max(.001f, (MaxPoint - MinPoint).Length() * .5f);
    public long Memory => 64L * Faces.Length + 24L * Points.Length + 192L * Edges.Length + 24L * Corners;

    public ModelingMesh(Vector3[] points, ModelingFace[] faces, bool smooth = false)
    {
        if (points.Length < 3 || faces.Length == 0) throw new InvalidDataException("Mantenha pelo menos uma face.");
        if (points.Length > MaxPoints || faces.Length > MaxFaces || faces.Sum(f => (long)f.Loop.Length) > MaxCorners)
            throw new InvalidDataException("A edição admite 100 mil vértices, 60 mil faces e 300 mil cantos.");
        Smooth = smooth;
        Points = points;
        Faces = faces;
        Normals = new Vector3[faces.Length];
        MinPoint = MaxPoint = points[0];
        foreach (var p in points)
        {
            if (!float.IsFinite(p.LengthSquared()) || Abs(p).LengthSquared() > 1e12f)
                throw new InvalidDataException("Coordenadas fora do intervalo da modelagem.");
            MinPoint = Min(MinPoint, p);
            MaxPoint = Max(MaxPoint, p);
        }
        var triangles = new List<ModelingTriangle>();
        var seen = new int[points.Length];
        for (int i = 0; i < faces.Length; ++i)
        {
            var face = faces[i];
            Corners += face.Loop.Length;
            if (face.Loop.Length is < 3 or > MaxSides) throw new InvalidDataException("Cada face deve ter entre 3 e 512 lados.");
            foreach (int p in face.Loop)
            {
                if ((uint)p >= points.Length || seen[p] == i + 1) throw Invalid(i);
                seen[p] = i + 1;
            }
            foreach (var (a, b) in face.Sides())
            {
                if (DistanceSquared(points[a], points[b]) < 1e-16f) throw Invalid(i);
                var edge = ModelingEdge.Pair(a, b);
                if (!Incidence.TryGetValue(edge, out var users)) Incidence[edge] = users = new(2);
                users.Add(i);
            }
            Normals[i] = Triangulate(i, triangles);
        }
        if (Array.IndexOf(seen, 0) >= 0) throw new InvalidDataException("Há vértices sem faces na malha.");
        Edges = Incidence.Keys.ToArray();
        Triangles = triangles.ToArray();
    }

    static InvalidDataException Invalid(int i) =>
        new($"A face {i + 1} ficou degenerada ou cruzada. Tente um deslocamento menor.");

    static Vector2 Plane(Vector3 point, Vector3 normal)
    {
        var a = Abs(normal);
        return a.X > a.Y && a.X > a.Z ? new(point.Z, point.Y)
            : a.Y > a.Z ? new(point.X, point.Z) : new(point.X, point.Y);
    }

    // Corte de orelhas na projeção dominante. Um leque produziria triângulos
    // fora de perfis côncavos como degraus, arcos e contornos importados.
    Vector3 Triangulate(int id, List<ModelingTriangle> output)
    {
        var loop = Faces[id].Loop;
        var origin = Points[loop[0]];
        var n = Zero;
        for (int i = 1; i < loop.Length - 1; ++i)
            n += Cross(Points[loop[i]] - origin, Points[loop[i + 1]] - origin);
        if (!(n.LengthSquared() > 1e-26f)) throw Invalid(id);
        n = Normalize(n);
        if (loop.Length == 3)
        {
            output.Add(new(loop[0], loop[1], loop[2], id));
            return n;
        }
        static double Turn(Vector2 a, Vector2 b, Vector2 c) =>
            (double)(b.X - a.X) * (c.Y - a.Y) - (double)(b.Y - a.Y) * (c.X - a.X);
        var xy = new Vector2[loop.Length];
        var active = new List<int>(loop.Length);
        for (int i = 0; i < loop.Length; i++)
        {
            xy[i] = Plane(Points[loop[i]] - origin, n);
            active.Add(i);
        }
        double area = 0;
        for (int i = 1; i < xy.Length - 1; ++i) area += Turn(xy[0], xy[i], xy[i + 1]);
        if (area == 0) throw Invalid(id);
        int sign = Math.Sign(area);
        for (int i = 0; i < xy.Length; i++)
        {
            var a = xy[i];
            var b = xy[(i + 1) % xy.Length];
            for (int j = i + 2; j < xy.Length; j++)
            {
                if (i == 0 && j == xy.Length - 1) continue;
                var c = xy[j];
                var d = xy[(j + 1) % xy.Length];
                if (Turn(a, b, c) * Turn(a, b, d) < 0 && Turn(c, d, a) * Turn(c, d, b) < 0) throw Invalid(id);
            }
        }
        while (active.Count > 3)
        {
            bool cut = false;
            for (int k = 0; k < active.Count; k++)
            {
                int a = active[(k + active.Count - 1) % active.Count], b = active[k], c = active[(k + 1) % active.Count];
                if (sign * Turn(xy[a], xy[b], xy[c]) <= 0) continue;
                bool blocked = false;
                foreach (int t in active)
                {
                    if (t == a || t == b || t == c) continue;
                    if (sign * Turn(xy[a], xy[b], xy[t]) >= 0 && sign * Turn(xy[b], xy[c], xy[t]) >= 0 &&
                        sign * Turn(xy[c], xy[a], xy[t]) >= 0) { blocked = true; break; }
                }
                if (blocked) continue;
                output.Add(new(loop[a], loop[b], loop[c], id));
                active.RemoveAt(k);
                cut = true;
                break;
            }
            if (!cut) throw Invalid(id);
        }
        if (sign * Turn(xy[active[0]], xy[active[1]], xy[active[2]]) <= 0) throw Invalid(id);
        output.Add(new(loop[active[0]], loop[active[1]], loop[active[2]], id));
        return n;
    }

    internal static ModelingMesh Compact(IReadOnlyList<Vector3> points, IEnumerable<ModelingFace> source, bool smooth)
    {
        var faces = source.ToArray();
        var map = new int[points.Count];
        foreach (var face in faces) foreach (int p in face.Loop) map[p] = 1;
        var kept = new List<Vector3>(points.Count);
        for (int p = 0; p < points.Count; p++)
            if (map[p] == 1) { map[p] = kept.Count; kept.Add(points[p]); }
        if (kept.Count != points.Count)
            for (int i = 0; i < faces.Length; i++)
                faces[i] = new(faces[i].Loop.Select(p => map[p]).ToArray(), faces[i].Rgb);
        return new(kept.ToArray(), faces, smooth);
    }

    public Vector3 FaceCenter(int id)
    {
        var sum = Zero;
        foreach (int p in Faces[id].Loop) sum += Points[p];
        return sum / Faces[id].Loop.Length;
    }

    public Geometry MakeGeometry()
    {
        // Um vértice por canto separa cores, normais planas e costuras UV.
        var vertices = new Vertex[Corners];
        var indices = new int[Triangles.Length * 3];
        var corner = new int[Points.Length];
        var sum = Smooth ? new Vector3[Points.Length] : [];
        if (Smooth)
            foreach (var (a, b, c, _) in Triangles)
            {
                var area = Cross(Points[b] - Points[a], Points[c] - Points[a]);
                sum[a] += area; sum[b] += area; sum[c] += area;
            }
        var colors = new Dictionary<int, Vector4>();
        int at = 0, t = 0;
        var span = Max(new Vector3(.000001f), MaxPoint - MinPoint);
        for (int f = 0; f < Faces.Length; f++)
        {
            var face = Faces[f];
            if (!colors.TryGetValue(face.Rgb, out var color))
                colors[face.Rgb] = color = new(SceneData.Rgb($"#{face.Rgb & 0xffffff:X6}"), 1);
            foreach (int p in face.Loop)
            {
                var uv = Plane((Points[p] - MinPoint) / span, Normals[f]);
                var normal = Smooth && sum[p].LengthSquared() > 1e-20f ? Normalize(sum[p]) : Normals[f];
                corner[p] = at;
                vertices[at++] = new(Points[p], normal, new(uv.X, 1 - uv.Y), color);
            }
            while (t < Triangles.Length && Triangles[t].Face == f)
            {
                var tri = Triangles[t];
                indices[3 * t] = corner[tri.A];
                indices[3 * t + 1] = corner[tri.B];
                indices[3 * t + 2] = corner[tri.C];
                t++;
            }
        }
        return new(vertices, indices);
    }
}
