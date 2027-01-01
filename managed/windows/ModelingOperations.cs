// SPDX-License-Identifier: MIT
using System.Numerics;
using static System.Numerics.Vector3;

namespace Somnium.Windows;

internal sealed partial record ModelingState
{
    // As paredes são criadas só no contorno. Faces vizinhas conservam o mesmo
    // vértice na tampa, inclusive quando a seleção contorna uma quina.
    public ModelingState Extrude(float distance)
    {
        var selected = RequireFaces();
        if (Math.Abs(distance) < 1e-6f) return this;
        var points = new List<Vector3>(Mesh.Points);
        var next = new List<ModelingFace>(Mesh.Faces);
        var normals = new Dictionary<int, Vector3>();
        foreach (int f in selected)
            foreach (int p in Mesh.Faces[f].Loop)
                normals[p] = normals.GetValueOrDefault(p) + Mesh.Normals[f];
        var raised = new Dictionary<int, int>();
        foreach (var (p, normal) in normals)
        {
            if (normal.LengthSquared() < 1e-10f)
                throw new InvalidDataException("A seleção tem normais opostas. Selecione uma região menor.");
            raised[p] = points.Count;
            points.Add(Mesh.Points[p] + Normalize(normal) * distance);
        }
        int border = 0;
        foreach (int f in selected)
        {
            var face = Mesh.Faces[f];
            next[f] = new(face.Loop.Select(p => raised[p]).ToArray(), face.Rgb);
            foreach (var (a, b) in face.Sides())
            {
                var elsewhere = Mesh.Incidence[ModelingEdge.Pair(a, b)];
                if (elsewhere.Count > 2) throw new InvalidDataException("Uma aresta participa de mais de duas faces.");
                if (elsewhere.Any(k => k != f && selected.Contains(k))) continue;
                next.Add(new([a, b, raised[b], raised[a]], face.Rgb));
                border++;
            }
        }
        if (border == 0) throw new InvalidDataException("Selecione uma região com contorno para extrudar.");
        return this with { Mesh = ModelingMesh.Compact(points, next, Mesh.Smooth) };
    }

    // Recuo e divisão radial precisam de um centro visível de todas as arestas.
    // Para perfis côncavos a triangulação explícita é sempre uma opção segura.
    Vector3 Interior(int id)
    {
        var center = Mesh.FaceCenter(id);
        foreach (var (a, b) in Mesh.Faces[id].Sides())
        {
            var cross = Cross(Mesh.Points[b] - Mesh.Points[a], center - Mesh.Points[a]);
            if (Dot(Mesh.Normals[id], cross) <= 0)
                throw new InvalidDataException("Centro fora do contorno. Triangule as faces antes desta edição.");
        }
        return center;
    }

    public ModelingState Inset(float ratio, float lift = 0)
    {
        var selected = RequireFaces();
        if (ratio == 0) return this;
        if (ratio < .001f || ratio > .999f) throw new InvalidDataException("Use um recuo de 0,1% a 99,9%.");
        var points = new List<Vector3>(Mesh.Points);
        var next = new List<ModelingFace>(Mesh.Faces);
        foreach (int f in selected)
        {
            var face = Mesh.Faces[f];
            var center = Interior(f);
            int first = points.Count;
            foreach (int p in face.Loop)
                points.Add(Lerp(Mesh.Points[p], center, ratio) + lift * Mesh.Normals[f]);
            next[f] = new(Enumerable.Range(first, face.Loop.Length).ToArray(), face.Rgb);
            for (int i = 0; i < face.Loop.Length; i++)
            {
                int j = (i + 1) % face.Loop.Length;
                next.Add(new([face.Loop[i], face.Loop[j], first + j, first + i], face.Rgb));
            }
        }
        return this with { Mesh = new(points.ToArray(), next.ToArray(), Mesh.Smooth) };
    }

    public ModelingState Duplicate()
    {
        var chosen = RequireFaces();
        var points = new List<Vector3>(Mesh.Points);
        var faces = new List<ModelingFace>(Mesh.Faces);
        var map = new Dictionary<int, int>();
        var delta = Normal() * Mesh.Radius * .12f;
        foreach (int p in PointIds())
        {
            map[p] = points.Count;
            points.Add(Mesh.Points[p] + delta);
        }
        foreach (int f in chosen)
        {
            var face = Mesh.Faces[f];
            faces.Add(new(face.Loop.Select(id => map[id]).ToArray(), face.Rgb));
        }
        return new(new(points.ToArray(), faces.ToArray(), Mesh.Smooth), ModelingMode.Face,
            Enumerable.Range(Mesh.Faces.Length, chosen.Count).ToHashSet());
    }

    public ModelingState Flip()
    {
        var ids = RequireFaces();
        var faces = (ModelingFace[])Mesh.Faces.Clone();
        foreach (int f in ids) faces[f] = new(faces[f].Loop.Reverse().ToArray(), faces[f].Rgb);
        return this with { Mesh = new(Mesh.Points, faces, Mesh.Smooth) };
    }

    public ModelingState Triangulate()
    {
        var ids = RequireFaces();
        var faces = new List<ModelingFace>();
        var now = new HashSet<int>();
        int t = 0;
        for (int i = 0; i < Mesh.Faces.Length; i++)
        {
            var original = Mesh.Faces[i];
            if (!ids.Contains(i)) { faces.Add(original); t += original.Loop.Length - 2; continue; }
            while (t < Mesh.Triangles.Length && Mesh.Triangles[t].Face == i)
            {
                var tri = Mesh.Triangles[t++];
                now.Add(faces.Count);
                faces.Add(new([tri.A, tri.B, tri.C], original.Rgb));
            }
        }
        return new(new(Mesh.Points, faces.ToArray(), Mesh.Smooth), ModelingMode.Face, now);
    }

    public ModelingState Remove()
    {
        if (Selected.Count == 0 || Mode == ModelingMode.Object)
            throw new InvalidDataException("Selecione faces, arestas ou vértices para remover.");
        var remove = new HashSet<int>();
        if (Mode == ModelingMode.Face) remove = Selected;
        else if (Mode == ModelingMode.Edge)
            foreach (int i in Selected) remove.UnionWith(Mesh.Incidence[Mesh.Edges[i]]);
        else
            for (int f = 0; f < Mesh.Faces.Length; f++)
                if (Mesh.Faces[f].Loop.Any(Selected.Contains)) remove.Add(f);
        var kept = Mesh.Faces.Where((_, i) => !remove.Contains(i));
        return new(ModelingMesh.Compact(Mesh.Points, kept, Mesh.Smooth), Mode, []);
    }

    public ModelingState Weld()
    {
        if (Mode != ModelingMode.Vertex || Selected.Count < 2) throw new InvalidDataException("Selecione pelo menos dois vértices.");
        var points = (Vector3[])Mesh.Points.Clone();
        int target = Selected.Min();
        points[target] = Selected.Aggregate(Zero, (v, p) => v + points[p]) / Selected.Count;
        var faces = new List<ModelingFace>();
        foreach (var face in Mesh.Faces)
        {
            var ids = new List<int>();
            foreach (int p in face.Loop)
            {
                int id = Selected.Contains(p) ? target : p;
                if (ids.Count == 0 || ids[^1] != id) ids.Add(id);
            }
            if (ids.Count > 1 && ids[0] == ids[^1]) ids.RemoveAt(ids.Count - 1);
            if (ids.Count >= 3) faces.Add(new(ids.ToArray(), face.Rgb));
        }
        var welded = ModelingMesh.Compact(points, faces, Mesh.Smooth);
        int match = Array.IndexOf(welded.Points, points[target]);
        return new(welded, ModelingMode.Vertex, match < 0 ? [] : [match]);
    }

    // Divisão de faces, bipartição de arestas e corte em anel compartilham
    // um único ponto por aresta. O vizinho não selecionado ganha o mesmo ponto.
    public ModelingState Divide(bool ring = false)
    {
        if (Mode == ModelingMode.Object || Selected.Count == 0 || Mode == ModelingMode.Vertex)
            throw new InvalidDataException("Selecione faces ou arestas para dividir.");
        var points = new List<Vector3>(Mesh.Points);
        var faces = new List<ModelingFace>();
        var mid = new Dictionary<ModelingEdge, int>();
        var cuts = new Dictionary<int, int>();
        var now = new HashSet<int>();
        int Mid(int a, int b)
        {
            var edge = ModelingEdge.Pair(a, b);
            if (mid.TryGetValue(edge, out int id)) return id;
            mid[edge] = id = points.Count;
            points.Add((points[a] + points[b]) * .5f);
            return id;
        }
        if (ring)
        {
            if (Mode != ModelingMode.Edge || Selected.Count != 1)
                throw new InvalidDataException("Para o corte em anel, selecione apenas uma aresta.");
            var queue = new Queue<ModelingEdge>();
            queue.Enqueue(Mesh.Edges[Selected.First()]);
            while (queue.TryDequeue(out var edge))
                foreach (int f in Mesh.Incidence[edge])
                {
                    var loop = Mesh.Faces[f].Loop;
                    if (loop.Length != 4 || cuts.ContainsKey(f)) continue;
                    int i = 0;
                    while (ModelingEdge.Pair(loop[i], loop[(i + 1) % 4]) != edge) i++;
                    cuts[f] = i;
                    Mid(edge.A, edge.B);
                    var across = ModelingEdge.Pair(loop[(i + 2) % 4], loop[(i + 3) % 4]);
                    Mid(across.A, across.B);
                    queue.Enqueue(across);
                }
            if (cuts.Count == 0) throw new InvalidDataException("O corte em anel exige uma sequência de quadriláteros.");
        }
        else if (Mode == ModelingMode.Face)
            foreach (int f in Selected) foreach (var (a, b) in Mesh.Faces[f].Sides()) Mid(a, b);
        else foreach (int i in Selected) Mid(Mesh.Edges[i].A, Mesh.Edges[i].B);
        var segments = new HashSet<ModelingEdge>();
        for (int f = 0; f < Mesh.Faces.Length; f++)
        {
            var face = Mesh.Faces[f];
            var loop = face.Loop;
            if (cuts.TryGetValue(f, out int k))
            {
                int a = loop[k], b = loop[(k + 1) % 4], c = loop[(k + 2) % 4], d = loop[(k + 3) % 4];
                int ab = Mid(a, b), cd = Mid(c, d);
                segments.Add(ModelingEdge.Pair(ab, cd));
                faces.Add(new([a, ab, cd, d], face.Rgb));
                faces.Add(new([ab, b, c, cd], face.Rgb));
            }
            else if (Mode == ModelingMode.Face && Selected.Contains(f))
            {
                int center = points.Count;
                points.Add(Interior(f));
                for (int i = 0; i < loop.Length; i++)
                {
                    int a = loop[i], b = loop[(i + 1) % loop.Length], prev = loop[(i + loop.Length - 1) % loop.Length];
                    now.Add(faces.Count);
                    faces.Add(new([a, Mid(a, b), center, Mid(prev, a)], face.Rgb));
                }
            }
            else
            {
                var updated = new List<int>();
                foreach (var (a, b) in face.Sides())
                {
                    updated.Add(a);
                    if (mid.TryGetValue(ModelingEdge.Pair(a, b), out int id)) updated.Add(id);
                }
                faces.Add(updated.Count == loop.Length ? face : new(updated.ToArray(), face.Rgb));
            }
        }
        var result = new ModelingMesh(points.ToArray(), faces.ToArray(), Mesh.Smooth);
        if (ring)
        {
            for (int i = 0; i < result.Edges.Length; i++)
                if (segments.Contains(result.Edges[i])) now.Add(i);
            return new(result, ModelingMode.Edge, now);
        }
        return Mode == ModelingMode.Edge ? new(result, ModelingMode.Vertex, mid.Values.ToHashSet()) : new(result, Mode, now);
    }

    static int[] Cycle(IEnumerable<(int A, int B)> border, int start, bool all)
    {
        InvalidDataException Invalid() => new("O contorno precisa ser fechado, simples e ter uma orientação consistente.");
        var graph = new Dictionary<int, int>();
        foreach (var (a, b) in border)
            if (!graph.TryAdd(a, b)) throw Invalid();
        var loop = new List<int>();
        if (start < 0 && graph.Count > 0) start = graph.Keys.First();
        int p = start;
        do
        {
            loop.Add(p);
            if (!graph.Remove(p, out p)) throw Invalid();
        }
        while (p != start);
        if (all && graph.Count != 0) throw Invalid();
        return loop.ToArray();
    }

    public ModelingState Cap(int rgb)
    {
        if (Mode != ModelingMode.Edge || Selected.Count == 0)
            throw new InvalidDataException("Selecione uma aresta da abertura.");
        var chosen = Selected.Select(id => Mesh.Edges[id]).ToHashSet();
        if (chosen.Any(edge => Mesh.Incidence[edge].Count != 1))
            throw new InvalidDataException("Selecione uma aresta de contorno livre.");
        var border = Mesh.Faces.SelectMany(face => face.Sides())
            .Where(e => Mesh.Incidence[ModelingEdge.Pair(e.A, e.B)].Count == 1).Select(e => (e.B, e.A));
        int[] loop = Cycle(border, chosen.First().A, false);
        var cap = new ModelingFace(loop, rgb & 0xffffff);
        if (!chosen.IsSubsetOf(cap.Sides().Select(e => ModelingEdge.Pair(e.A, e.B))))
            throw new InvalidDataException("Feche uma abertura por vez.");
        return new(new(Mesh.Points, [.. Mesh.Faces, cap], Mesh.Smooth), ModelingMode.Face, [Mesh.Faces.Length]);
    }

    public ModelingState Merge()
    {
        var ids = RequireFaces();
        int first = ids.First();
        var normal = Mesh.Normals[first];
        if (ids.Count < 2 || ids.Any(i => Dot(Mesh.Normals[i], normal) < .99995f))
            throw new InvalidDataException("Selecione faces vizinhas no mesmo plano.");
        var border = ids.SelectMany(f => Mesh.Faces[f].Sides()).Where(e =>
            Mesh.Incidence[ModelingEdge.Pair(e.A, e.B)].Count(ids.Contains) == 1);
        int[] loop = Cycle(border, -1, true);
        var faces = Mesh.Faces.Where((_, i) => !ids.Contains(i)).Append(new(loop, Mesh.Faces[first].Rgb)).ToArray();
        return new(ModelingMesh.Compact(Mesh.Points, faces, Mesh.Smooth), ModelingMode.Face, [faces.Length - 1]);
    }
}
