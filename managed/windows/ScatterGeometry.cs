// SPDX-License-Identifier: MIT
using System.Numerics;
using static System.Numerics.Vector3;

namespace Somnium.Windows;

// O pincel lê o mesmo conjunto de triângulos que acabou de ser exibido no
// painel isolado. Não toca nos recursos ou na lista de desenho do editor.
public sealed partial class SceneRenderer
{
    internal ScatterWorld ReadScatterWorld(IReadOnlySet<string> originals)
    {
        var world = new ScatterWorld();
        foreach (var (id, draw) in pickable)
        {
            if (!originals.Contains(id)) continue;
            var node = byId[id];
            if (node.Entity["tiles"] != null && shapes.GetValueOrDefault("tiles:" + id) == draw.Mesh) continue;
            if (failedAssets.ContainsKey(node.Entity["mesh"].S("asset"))) continue;
            world.Add(id, node.World, geometries[draw.Mesh], draw.World);
        }
        return world;
    }

    internal ScatterRay ScatterRayAt(Point pixel)
    {
        var origin = Unproject(pixel.X, pixel.Y, 0);
        return new(origin, Vector3.Normalize(Unproject(pixel.X, pixel.Y, .5f) - origin));
    }
}

internal readonly record struct ScatterRay(Vector3 Origin, Vector3 Direction);
internal readonly record struct ScatterEye(Vector3 Position, Vector3 Facing, bool Orthographic);
internal readonly record struct ScatterHit(string Surface, Vector3 Point, Vector3 Normal)
{
    public float Slope => MathF.Acos(Math.Clamp(Normal.Y, -1, 1)) * (180 / MathF.PI);
    public void Basis(out Vector3 tangent, out Vector3 bitangent)
    {
        tangent = Normalize(Cross(Math.Abs(Normal.Z) < .92f ? UnitZ : UnitX, Normal));
        bitangent = Cross(Normal, tangent);
    }
}

internal readonly record struct ScatterBounds(Vector3 Low, Vector3 High)
{
    public static ScatterBounds Empty => new(new(float.PositiveInfinity), new(float.NegativeInfinity));
    public Vector3 Center => (Low + High) * .5f;
    public float Radius => MathF.Max(.01f, Distance(Low, High) * .5f);
    public ScatterBounds Include(Vector3 p) => new(Min(Low, p), Max(High, p));
    public ScatterBounds Include(ScatterBounds b) => new(Min(Low, b.Low), Max(High, b.High));
    public Vector3 Corner(int index) => new((index & 1) == 0 ? Low.X : High.X,
        (index & 2) == 0 ? Low.Y : High.Y, (index & 4) == 0 ? Low.Z : High.Z);
    public ScatterBounds ToWorld(Matrix4x4 transform)
    {
        var box = Empty;
        for (int k = 0; k < 8; ++k) box = box.Include(Transform(Corner(k), transform));
        return box;
    }

    public bool Intersects(ScatterRay ray, float until)
    {
        float start = 0;
        for (int i = 0; i < 3; ++i)
        {
            float d = ray.Direction[i], p = ray.Origin[i], lo = Low[i], hi = High[i];
            if (MathF.Abs(d) < 1e-15f)
            {
                if (p < lo || p > hi) return false;
                continue;
            }
            float a = (lo - p) / d, b = (hi - p) / d;
            if (a > b) (a, b) = (b, a);
            start = Math.Max(a, start);
            until = Math.Min(b, until);
            if (start > until) return false;
        }
        return true;
    }
}

// Uma árvore de caixas por malha compartilhada, construída somente quando um
// raio atinge sua caixa externa. A árvore permanece no espaço local da malha.
internal sealed class ScatterTree
{
    readonly record struct Branch(ScatterBounds Box, int Start, int Count, int Left, int Right, int Axis);
    readonly List<Branch> nodes = [];
    readonly Geometry mesh;
    int[] faces = [];
    public readonly ScatterBounds Box;

    public ScatterTree(Geometry source)
    {
        mesh = source;
        var bounds = ScatterBounds.Empty;
        foreach (var vertex in source.Vertices) bounds = bounds.Include(vertex.Position);
        Box = bounds;
    }

    Vector3 Point(int face, int corner) => mesh.Vertices[mesh.Indices[face * 3 + corner]].Position;
    float Center(int face, int axis) => (Point(face, 0)[axis] + Point(face, 1)[axis] + Point(face, 2)[axis]) / 3;

    int Build(int start, int count, int depth)
    {
        int id = nodes.Count;
        nodes.Add(default);
        var box = ScatterBounds.Empty;
        int end = start + count;
        for (int i = start; i < end; ++i)
        {
            int f = faces[i];
            box = box.Include(Point(f, 0)).Include(Point(f, 1)).Include(Point(f, 2));
        }
        var extent = box.High - box.Low;
        int axis = extent.X > extent.Y ? 0 : 1;
        if (extent.Z > extent[axis]) axis = 2;
        if (count <= 12 || depth >= 32)
            nodes[id] = new(box, start, count, -1, -1, axis);
        else
        {
            int middle = start;
            float split = box.Center[axis];
            for (int i = start; i < end; ++i)
            {
                if (Center(faces[i], axis) >= split) continue;
                (faces[i], faces[middle]) = (faces[middle], faces[i]);
                ++middle;
            }
            if (middle - start < count / 16 + 1 || end - middle < count / 16 + 1)
                middle = start + count / 2;
            int left = Build(start, middle - start, depth + 1);
            int right = Build(middle, end - middle, depth + 1);
            nodes[id] = new(box, start, 0, left, right, axis);
        }
        return id;
    }

    public bool Trace(ScatterRay ray, ref float nearest, out Vector3 normal)
    {
        normal = Zero;
        if (!Box.Intersects(ray, nearest)) return false;
        if (nodes.Count == 0)
        {
            faces = Enumerable.Range(0, mesh.Indices.Length / 3).ToArray();
            if (faces.Length == 0) return false;
            Build(0, faces.Length, 0);
        }
        float before = nearest;
        Visit(0, ray, ref nearest, ref normal);
        return nearest < before;
    }

    void Visit(int id, ScatterRay ray, ref float nearest, ref Vector3 normal)
    {
        var node = nodes[id];
        if (!node.Box.Intersects(ray, nearest)) return;
        if (node.Left >= 0)
        {
            bool reverse = ray.Direction[node.Axis] < 0;
            Visit(reverse ? node.Right : node.Left, ray, ref nearest, ref normal);
            Visit(reverse ? node.Left : node.Right, ray, ref nearest, ref normal);
            return;
        }
        for (int i = node.Start; i < node.Start + node.Count; ++i)
        {
            int f = faces[i];
            var a = Point(f, 0);
            var ab = Point(f, 1) - a;
            var ac = Point(f, 2) - a;
            var p = Cross(ray.Direction, ac);
            float det = Dot(ab, p);
            if (Math.Abs(det) < 1e-14f) continue;
            var t = ray.Origin - a;
            float u = Dot(t, p) / det;
            if (u is < -1e-6f or > 1.000001f) continue;
            var q = Cross(t, ab);
            float v = Dot(ray.Direction, q) / det;
            if (v < -1e-6f || u + v > 1.000001f) continue;
            float distance = Dot(ac, q) / det;
            if (!(distance >= 0 && distance < nearest)) continue;
            nearest = distance;
            normal = Cross(ab, ac);
        }
    }

    public float Bottom(Matrix4x4 world)
    {
        float bottom = float.PositiveInfinity;
        foreach (var v in mesh.Vertices) bottom = Math.Min(bottom, Transform(v.Position, world).Y);
        return bottom;
    }
}

internal sealed class ScatterWorld
{
    sealed record Part(ScatterTree Tree, Matrix4x4 World, Matrix4x4 Inverse, Matrix4x4 Normal);
    sealed class Surface(string id, Matrix4x4 basis)
    {
        public readonly string Id = id;
        public readonly Matrix4x4 Transform = basis;
        public readonly List<Part> Parts = [];
        public ScatterBounds Bounds = ScatterBounds.Empty;
    }
    readonly Dictionary<string, Surface> surfaces = [];
    readonly Dictionary<Geometry, ScatterTree> trees = [];
    sealed record Group(ScatterBounds Box, int Start, int Count, int Axis, Group? Left, Group? Right);
    Surface[] ordered = [];
    Group? root;
    ScatterBounds total = ScatterBounds.Empty;
    public int Count => surfaces.Count;
    public bool Contains(string id) => surfaces.ContainsKey(id);

    public void Add(string id, Matrix4x4 basis, Geometry mesh, Matrix4x4 transform)
    {
        if (!Matrix4x4.Invert(transform, out var inverse) || mesh.Indices.Length < 3) return;
        if (!trees.TryGetValue(mesh, out var tree)) trees[mesh] = tree = new(mesh);
        var box = tree.Box.ToWorld(transform);
        if (!float.IsFinite(box.Radius + box.Center.Length())) return;
        if (!surfaces.TryGetValue(id, out var surface)) surfaces[id] = surface = new(id, basis);
        root = null;
        surface.Parts.Add(new(tree, transform, inverse, Matrix4x4.Transpose(inverse)));
        surface.Bounds = surface.Bounds.Include(box);
        total = total.Include(box);
    }

    public ScatterBounds Bounds(string id) => surfaces.TryGetValue(id, out var surface) ? surface.Bounds : total;
    public (Matrix4x4 World, float Bottom) Template(string id)
    {
        if (!surfaces.TryGetValue(id, out var source))
            throw new InvalidDataException("O modelo não tem uma malha visível. Escolha outra origem.");
        return (source.Transform, source.Parts.Min(p => p.Tree.Bottom(p.World)) - source.Transform.Translation.Y);
    }

    // Uma segunda hierarquia agrupa as instâncias já presentes na cena.
    // O teste de visibilidade não precisa visitar cada árvore de uma mata.
    Group GroupAt(int start, int count)
    {
        var bounds = ScatterBounds.Empty;
        for (int i = start; i < start + count; ++i) bounds = bounds.Include(ordered[i].Bounds);
        if (count < 8) return new(bounds, start, count, 0, null, null);
        var extent = bounds.High - bounds.Low;
        int axis = extent.X > extent.Y ? 0 : 1;
        if (extent.Z > extent[axis]) axis = 2;
        Array.Sort(ordered, start, count, Comparer<Surface>.Create((a, b) =>
            a.Bounds.Center[axis].CompareTo(b.Bounds.Center[axis])));
        int middle = count / 2;
        return new(bounds, start, count, axis, GroupAt(start, middle), GroupAt(start + middle, count - middle));
    }

    public ScatterHit? Trace(ScatterRay ray, string id, float limit = float.PositiveInfinity)
    {
        ScatterHit? hit = null;
        if (id.Length != 0)
        {
            if (surfaces.TryGetValue(id, out var single)) Test(single);
        }
        else if (surfaces.Count < 16)
        {
            foreach (var surface in surfaces.Values) Test(surface);
        }
        else
        {
            if (root == null)
            {
                ordered = surfaces.Values.ToArray();
                root = GroupAt(0, ordered.Length);
            }
            Visit(root);
        }
        return hit;

        void Visit(Group group)
        {
            if (!group.Box.Intersects(ray, limit)) return;
            if (group.Left == null)
            {
                for (int i = group.Start; i < group.Start + group.Count; ++i) Test(ordered[i]);
                return;
            }
            bool reverse = ray.Direction[group.Axis] < 0;
            Visit(reverse ? group.Right! : group.Left);
            Visit(reverse ? group.Left : group.Right!);
        }

        void Test(Surface surface)
        {
            if (!surface.Bounds.Intersects(ray, limit)) return;
            foreach (var part in surface.Parts)
            {
                // Evite renormalizar a direção local. A distância continua em
                // unidades da cena mesmo sob escala não uniforme do objeto.
                var local = new ScatterRay(Transform(ray.Origin, part.Inverse), TransformNormal(ray.Direction, part.Inverse));
                if (!part.Tree.Trace(local, ref limit, out var normal)) continue;
                normal = Normalize(TransformNormal(normal, part.Normal));
                if (Dot(normal, ray.Direction) > 0) normal = -normal;
                hit = new(surface.Id, ray.Origin + ray.Direction * limit, normal);
            }
        }
    }

    public bool Visible(ScatterHit hit, ScatterEye eye)
    {
        var ray = eye.Position - hit.Point;
        float distance = eye.Orthographic ? Dot(ray, eye.Facing) : ray.Length();
        if (distance < .01f) return false;
        var direction = eye.Orthographic ? eye.Facing : ray / distance;
        float epsilon = Math.Clamp(distance * .00001f, .0001f, .01f);
        return Trace(new(hit.Point + epsilon * direction, direction), "", distance - epsilon) == null;
    }

    // Ajuste normal nos dois sentidos a partir do disco tangente. A face
    // mais próxima vence, inclusive em pontes com mais de um nível.
    public ScatterHit? Project(string id, Vector3 point, Vector3 normal, float reach)
    {
        var below = Trace(new(point, -normal), id, reach);
        var above = Trace(new(point, normal), id, reach);
        var result = below == null || above is { } a && DistanceSquared(point, a.Point) < DistanceSquared(point, below.Value.Point)
            ? above : below;
        if (result is not { } h || Math.Abs(Dot(h.Normal, normal)) < .12f) return null;
        return Dot(h.Normal, normal) < 0 ? h with { Normal = -h.Normal } : h;
    }
}
