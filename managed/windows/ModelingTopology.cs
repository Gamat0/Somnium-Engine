// SPDX-License-Identifier: MIT
using System.Numerics;
using static System.Numerics.Vector3;

namespace Somnium.Windows;

internal sealed partial record ModelingState
{
    public ModelingState Mirror(int axis)
    {
        var center = Mesh.Center;
        var points = (Vector3[])Mesh.Points.Clone();
        for (int i = 0; i < points.Length; ++i) points[i][axis] = 2 * center[axis] - points[i][axis];
        var faces = Mesh.Faces.Select(f => new ModelingFace(f.Loop.Reverse().ToArray(), f.Rgb));
        return Whole(new(points, faces.ToArray(), Mesh.Smooth));
    }

    (int A, int B) Oriented(ModelingEdge edge, int face)
    {
        foreach (var (a, b) in Mesh.Faces[face].Sides())
            if (ModelingEdge.Pair(a, b) == edge) return (a, b);
        throw new InvalidDataException("Aresta fora da face.");
    }

    public ModelingState Bridge(int rgb, bool rings)
    {
        if (Mode != ModelingMode.Edge || Selected.Count != 2)
            throw new InvalidDataException("Escolha duas arestas livres para criar uma ponte.");
        var edges = Selected.Select(i => Mesh.Edges[i]).ToArray();
        if (edges.Any(e => Mesh.Incidence[e].Count != 1))
            throw new InvalidDataException("A ponte exige arestas de contorno.");
        var (a, b) = Oriented(edges[0], Mesh.Incidence[edges[0]][0]);
        var (c, d) = Oriented(edges[1], Mesh.Incidence[edges[1]][0]);
        int[] first = [a, b], second = [c, d];
        if (rings)
        {
            var boundary = Mesh.Faces.SelectMany(f => f.Sides()).Where(e =>
                Mesh.Incidence[ModelingEdge.Pair(e.A, e.B)].Count == 1).ToArray();
            first = Cycle(boundary, a, false);
            second = Cycle(boundary, c, false);
        }
        if (first.Length != second.Length || first.Intersect(second).Any())
            throw new InvalidDataException("Escolha dois contornos separados com o mesmo número de vértices.");
        int n = first.Length;
        var faces = new List<ModelingFace>(Mesh.Faces);
        var created = new HashSet<int>();
        for (int i = 0; i < (rings ? n : 1); i++)
        {
            created.Add(faces.Count);
            faces.Add(new([first[(i + 1) % n], first[i], second[(1 + n - i) % n], second[(n - i) % n]], rgb));
        }
        var mesh = new ModelingMesh(Mesh.Points, faces.ToArray(), Mesh.Smooth);
        if (mesh.Incidence.Values.Any(users => users.Count > 2))
            throw new InvalidDataException("A ponte criaria uma aresta compartilhada por mais de duas faces.");
        return new(mesh, ModelingMode.Face, created);
    }

    public ModelingState Chamfer(float ratio)
    {
        if (ratio is <= 0 or >= .5f) throw new InvalidDataException("Use uma fração de chanfro entre 0 e 50%.");
        if (Mode == ModelingMode.Face || Selected.Count == 0)
            throw new InvalidDataException("Selecione o objeto, vértices ou arestas.");
        if (Mode == ModelingMode.Object) return BevelAll(ratio);

        var points = new List<Vector3>(Mesh.Points);
        var next = new List<ModelingFace>();
        var chosen = PointIds();
        var valence = new int[Mesh.Points.Length];
        foreach (var e in Mesh.Edges)
        {
            valence[e.A]++; valence[e.B]++;
            if ((chosen.Contains(e.A) || chosen.Contains(e.B)) && Mesh.Incidence[e].Count != 2)
                throw new InvalidDataException("O chanfro exige vértices em superfície fechada.");
        }
        var other = new Dictionary<int, int>();
        if (Mode == ModelingMode.Edge)
            foreach (int i in Selected)
            {
                var (a, b) = Mesh.Edges[i];
                if (valence[a] != 3 || valence[b] != 3 || !other.TryAdd(a, b) || !other.TryAdd(b, a))
                    throw new InvalidDataException("Use arestas separadas com três arestas por extremo, ou chanfre o objeto inteiro.");
            }
        var offsets = new Dictionary<(int, int), int>();
        int Offset(int p, int q)
        {
            if (offsets.TryGetValue((p, q), out int k)) return k;
            offsets[(p, q)] = k = points.Count;
            points.Add(Lerp(Mesh.Points[p], Mesh.Points[q], ratio));
            return k;
        }

        var caps = new Dictionary<int, List<(int, int)>>();
        var color = new Dictionary<int, int>();
        var ends = new Dictionary<(int, int), int>();
        for (int f = 0; f < Mesh.Faces.Length; f++)
        {
            var face = Mesh.Faces[f]; int n = face.Loop.Length;
            var loop = new List<int>();
            for (int i = 0; i < n; i++)
            {
                int p = face.Loop[i], left = face.Loop[(i + n - 1) % n], right = face.Loop[(i + 1) % n];
                if (!chosen.Contains(p)) { loop.Add(p); continue; }
                if (other.TryGetValue(p, out int link) && (link == left || link == right))
                {
                    int k = Offset(p, link == left ? right : left);
                    ends[(f, p)] = k;
                    loop.Add(k);
                }
                else
                {
                    int l = Offset(p, left), r = Offset(p, right);
                    loop.Add(l); loop.Add(r);
                    if (!caps.TryGetValue(p, out var sides)) caps[p] = sides = [];
                    sides.Add((r, l)); color[p] = face.Rgb;
                }
            }
            next.Add(new(loop.ToArray(), face.Rgb));
        }
        if (Mode == ModelingMode.Vertex)
            foreach (var (p, sides) in caps) next.Add(new(Cycle(sides, -1, true), color[p]));
        else
            foreach (int i in Selected)
            {
                var edge = Mesh.Edges[i]; var pair = Mesh.Incidence[edge];
                int l = pair[0], r = pair[1];
                var (a, b) = Oriented(edge, l);
                next.Add(new([ends[(l, b)], ends[(l, a)], ends[(r, a)], ends[(r, b)]], Mesh.Faces[l].Rgb));
            }
        return new(ModelingMesh.Compact(points, next, Mesh.Smooth), ModelingMode.Face,
            Enumerable.Range(Mesh.Faces.Length, next.Count - Mesh.Faces.Length).ToHashSet());
    }

    ModelingState BevelAll(float ratio)
    {
        if (Mesh.Incidence.Values.Any(list => list.Count != 2))
            throw new InvalidDataException("Para chanfrar todo o objeto, use uma superfície fechada.");
        if (Mesh.Faces.Length + Mesh.Edges.Length + Mesh.Points.Length > ModelingMesh.MaxFaces ||
            Mesh.Corners > ModelingMesh.MaxPoints)
            throw new InvalidDataException("O chanfro excederia a capacidade da malha.");
        var points = new List<Vector3>(Mesh.Corners);
        var faces = new List<ModelingFace>();
        var corners = new Dictionary<(int Face, int Vertex), int>();
        var caps = new Dictionary<int, List<(int, int)>>();
        var colors = new Dictionary<int, int>();
        for (int f = 0; f < Mesh.Faces.Length; f++)
        {
            var face = Mesh.Faces[f];
            var center = Interior(f);
            int first = points.Count;
            foreach (int p in face.Loop)
            {
                corners[(f, p)] = points.Count;
                points.Add(Lerp(Mesh.Points[p], center, ratio));
                caps[p] = [];
                colors[p] = face.Rgb;
            }
            faces.Add(new(Enumerable.Range(first, face.Loop.Length).ToArray(), face.Rgb));
        }
        foreach (var edge in Mesh.Edges)
        {
            var users = Mesh.Incidence[edge];
            int l = users[0], r = users[1];
            var (a, b) = Oriented(edge, l);
            int la = corners[(l, a)], lb = corners[(l, b)], ra = corners[(r, a)], rb = corners[(r, b)];
            faces.Add(new([lb, la, ra, rb], Mesh.Faces[l].Rgb));
            caps[a].Add((ra, la)); caps[b].Add((lb, rb));
        }
        foreach (var (p, sides) in caps) faces.Add(new(Cycle(sides, -1, true), colors[p]));
        return Whole(new(points.ToArray(), faces.ToArray(), Mesh.Smooth));
    }

    // Uma iteração de Catmull–Clark. As arestas da borda seguem a regra
    // das curvas B-spline cúbicas. Cores são herdadas da face de origem.
    public ModelingState Refine()
    {
        if (Mesh.Corners > ModelingMesh.MaxFaces || Mesh.Points.Length + Mesh.Edges.Length +
            Mesh.Faces.Length > ModelingMesh.MaxPoints)
            throw new InvalidDataException("A subdivisão excederia a capacidade da malha.");
        int n = Mesh.Points.Length;
        var points = new List<Vector3>(Mesh.Points);
        var sums = new Vector3[n];
        var valence = new int[n];
        var boundaries = new int[n];
        var borders = new Vector3[n];
        for (int f = 0; f < Mesh.Faces.Length; f++)
        {
            var center = Interior(f); points.Add(center);
            foreach (int p in Mesh.Faces[f].Loop) sums[p] += center;
        }
        var mid = new Dictionary<ModelingEdge, int>();
        foreach (var e in Mesh.Edges)
        {
            var adjacent = Mesh.Incidence[e];
            if (adjacent.Count > 2) throw new InvalidDataException("Uma aresta participa de mais de duas faces.");
            var segment = Mesh.Points[e.A] + Mesh.Points[e.B];
            sums[e.A] += segment; sums[e.B] += segment;
            valence[e.A]++; valence[e.B]++;
            mid[e] = points.Count;
            if (adjacent.Count == 2)
                points.Add((segment + points[n + adjacent[0]] + points[n + adjacent[1]]) * .25f);
            else
            {
                points.Add(segment * .5f);
                borders[e.A] += Mesh.Points[e.B]; borders[e.B] += Mesh.Points[e.A];
                boundaries[e.A]++; boundaries[e.B]++;
            }
        }
        for (int p = 0; p < n; p++)
        {
            int k = valence[p];
            points[p] = boundaries[p] switch
            {
                0 => (sums[p] / k + (k - 3) * points[p]) / k,
                2 => (6 * points[p] + borders[p]) / 8,
                _ => throw new InvalidDataException("A borda tem ramificações. Separe os contornos antes de subdividir.")
            };
        }
        var faces = new List<ModelingFace>(Mesh.Corners);
        for (int f = 0; f < Mesh.Faces.Length; f++)
        {
            var loop = Mesh.Faces[f].Loop; int m = loop.Length;
            for (int i = 0; i < m; i++)
            {
                int p = loop[i], a = loop[(i + m - 1) % m], b = loop[(i + 1) % m];
                faces.Add(new([p, mid[ModelingEdge.Pair(p, b)], n + f, mid[ModelingEdge.Pair(a, p)]], Mesh.Faces[f].Rgb));
            }
        }
        return Whole(new(points.ToArray(), faces.ToArray(), true));
    }
}
