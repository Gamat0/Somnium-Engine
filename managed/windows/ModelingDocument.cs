// SPDX-License-Identifier: MIT
using System.Numerics;
using static System.Numerics.Vector3;

namespace Somnium.Windows;

internal enum ModelingMode { Object, Vertex, Edge, Face }
internal enum ModelingTool { Pan, Move, Rotate, Scale, Extrude, Inset, Paint }

internal sealed partial record ModelingState(ModelingMesh Mesh, ModelingMode Mode, HashSet<int> Selected)
{
    public int Count => Mode switch
    {
        ModelingMode.Object => 1,
        ModelingMode.Vertex => Mesh.Points.Length,
        ModelingMode.Edge => Mesh.Edges.Length,
        _ => Mesh.Faces.Length
    };
    public static ModelingState Whole(ModelingMesh mesh) => new(mesh, ModelingMode.Object, [0]);
    public static ModelingState Start(ModelingMesh mesh) => new(mesh, ModelingMode.Face,
        [Enumerable.Range(0, mesh.Faces.Length).MaxBy(i => Dot(mesh.Normals[i], UnitY))]);

    public HashSet<int> PointIds()
    {
        if (Mode == ModelingMode.Object) return Selected.Count > 0 ? Enumerable.Range(0, Mesh.Points.Length).ToHashSet() : [];
        if (Mode == ModelingMode.Vertex) return new(Selected);
        var result = new HashSet<int>();
        foreach (int i in Selected)
        {
            if (Mode == ModelingMode.Face) result.UnionWith(Mesh.Faces[i].Loop);
            else { result.Add(Mesh.Edges[i].A); result.Add(Mesh.Edges[i].B); }
        }
        return result;
    }

    public (Vector3 Pivot, float Radius) Bounds()
    {
        if (Selected.Count == 0 || Mode == ModelingMode.Object) return (Mesh.Center, Mesh.Radius);
        var ids = PointIds();
        var lo = new Vector3(float.PositiveInfinity);
        var hi = -lo;
        foreach (int p in ids) { lo = Min(lo, Mesh.Points[p]); hi = Max(hi, Mesh.Points[p]); }
        return ((hi + lo) * .5f, (hi - lo).Length() * .5f);
    }

    public Vector3 Normal()
    {
        var n = Zero;
        if (Mode == ModelingMode.Face) foreach (int f in Selected) n += Mesh.Normals[f];
        return n.LengthSquared() < 1e-10f ? UnitY : Normalize(n);
    }

    public ModelingState Switch(ModelingMode mode)
    {
        if (mode == Mode) return this;
        if (mode == ModelingMode.Object) return Whole(Mesh);
        if (Mode == ModelingMode.Object) return new(Mesh, mode, []);
        var points = PointIds();
        var selection = new HashSet<int>();
        if (mode == ModelingMode.Vertex) selection = points;
        else if (mode == ModelingMode.Edge)
        {
            for (int i = 0; i < Mesh.Edges.Length; i++)
            {
                var edge = Mesh.Edges[i];
                if (Mode == ModelingMode.Face ? Mesh.Incidence[edge].Any(Selected.Contains)
                    : points.Contains(edge.A) && points.Contains(edge.B)) selection.Add(i);
            }
        }
        else
            for (int f = 0; f < Mesh.Faces.Length; ++f)
                if (Mesh.Faces[f].Loop.All(points.Contains)) selection.Add(f);
        return new(Mesh, mode, selection);
    }

    public ModelingState Pick(int id, bool toggle)
    {
        var set = toggle ? new HashSet<int>(Selected) : [];
        if (id >= 0 && id < Count && !set.Add(id)) set.Remove(id);
        return this with { Selected = set };
    }

    public ModelingState Connected(int start, bool planar, bool add)
    {
        if (Mode != ModelingMode.Face || (uint)start >= Mesh.Faces.Length) return Pick(start, add);
        var found = new HashSet<int> { start };
        var queue = new Queue<int>();
        queue.Enqueue(start);
        while (queue.TryDequeue(out int f))
            foreach (var (a, b) in Mesh.Faces[f].Sides())
                foreach (int next in Mesh.Incidence[ModelingEdge.Pair(a, b)])
                    if ((!planar || Dot(Mesh.Normals[next], Mesh.Normals[start]) > .9998f) && found.Add(next))
                        queue.Enqueue(next);
        if (add) found.UnionWith(Selected);
        return this with { Selected = found };
    }

    public ModelingState Grow(bool shrink)
    {
        var faces = RequireFaces();
        var ids = new HashSet<int>(faces);
        foreach (int f in faces)
            foreach (var (a, b) in Mesh.Faces[f].Sides())
            {
                var adjacent = Mesh.Incidence[ModelingEdge.Pair(a, b)];
                if (!shrink) ids.UnionWith(adjacent);
                else if (adjacent.Count == 1 || adjacent.Any(n => !faces.Contains(n))) ids.Remove(f);
            }
        return this with { Selected = ids };
    }

    HashSet<int> RequireFaces()
    {
        if (Mode != ModelingMode.Face || Selected.Count == 0) throw new InvalidDataException("Selecione uma ou mais faces.");
        return Selected;
    }

    public ModelingState Transform(Func<Vector3, Vector3> apply)
    {
        if (Selected.Count == 0) throw new InvalidDataException("Selecione parte da malha antes de transformar.");
        var points = (Vector3[])Mesh.Points.Clone();
        foreach (int i in PointIds()) points[i] = apply(points[i]);
        return this with { Mesh = new(points, Mesh.Faces, Mesh.Smooth) };
    }

    public ModelingState Move(Vector3 delta) => delta.LengthSquared() == 0 ? this : Transform(p => p + delta);
    public ModelingState Scale(Vector3 factor)
    {
        if (factor == One) return this;
        if (Math.Min(factor.X, Math.Min(factor.Y, factor.Z)) <= 0) throw new InvalidDataException("Use uma escala maior que zero.");
        var pivot = Bounds().Pivot;
        return Transform(p => (p - pivot) * factor + pivot);
    }
    public ModelingState Rotate(Vector3 axis, float degrees)
    {
        if (degrees == 0) return this;
        var rotation = Quaternion.CreateFromAxisAngle(Normalize(axis), degrees * MathF.PI / 180);
        var pivot = Bounds().Pivot;
        return Transform(p => Vector3.Transform(p - pivot, rotation) + pivot);
    }

    public ModelingState Center(bool onFloor)
    {
        var delta = -Mesh.Center;
        if (onFloor) delta.Y = -Mesh.MinPoint.Y;
        return Whole(Mesh).Move(delta) with { Mode = Mode, Selected = Selected };
    }

    public ModelingState Append(ModelingMesh addition)
    {
        Vector3 shift = new(Mesh.MaxPoint.X - addition.MinPoint.X + Mesh.Radius * .08f,
            Mesh.MinPoint.Y - addition.MinPoint.Y, Mesh.Center.Z - addition.Center.Z);
        var points = Mesh.Points.Concat(addition.Points.Select(p => p + shift)).ToArray();
        var faces = Mesh.Faces.Concat(addition.Faces.Select(f =>
            new ModelingFace(f.Loop.Select(p => p + Mesh.Points.Length).ToArray(), f.Rgb))).ToArray();
        return new(new(points, faces, Mesh.Smooth), ModelingMode.Face,
            Enumerable.Range(Mesh.Faces.Length, addition.Faces.Length).ToHashSet());
    }

    public ModelingState Smooth() => this with { Mesh = new(Mesh.Points, Mesh.Faces, !Mesh.Smooth) };

    public ModelingState Paint(int rgb)
    {
        var faces = Mode == ModelingMode.Object && Selected.Count > 0 ? Enumerable.Range(0, Mesh.Faces.Length).ToHashSet() : RequireFaces();
        return Paint(faces, rgb);
    }

    public ModelingState Paint(HashSet<int> ids, int rgb)
    {
        rgb &= 0xffffff;
        if (ids.All(i => Mesh.Faces[i].Rgb == rgb)) return this;
        var next = (ModelingFace[])Mesh.Faces.Clone();
        foreach (int i in ids) next[i] = new(next[i].Loop, rgb);
        return this with { Mesh = new(Mesh.Points, next, Mesh.Smooth) };
    }
}

internal sealed class ModelingDocument(ModelingState start)
{
    const long Budget = 96L * 1024 * 1024;
    readonly List<ModelingState> undo = [], redo = [];
    readonly ModelingMesh loaded = start.Mesh;
    ModelingState? initial;
    public ModelingState Current { get; private set; } = start;
    public string Notice { get; private set; } = "";
    public bool CanUndo => undo.Count > 0;
    public bool CanRedo => redo.Count > 0;
    public bool Dragging => initial != null;
    public bool Changed => !ReferenceEquals(Current.Mesh, loaded);

    public void Select(ModelingState state)
    {
        if (Dragging || !ReferenceEquals(Current.Mesh, state.Mesh)) return;
        Current = state;
        Notice = "";
    }
    public void Begin()
    {
        if (Dragging) return;
        initial = Current;
        Notice = "";
    }
    // Cada prévia parte da posição no início do arraste. Uma operação inválida
    // restaura a malha e nunca polui a pilha de desfazer.
    public bool Preview(Func<ModelingState, ModelingState> edit)
    {
        if (initial == null) return false;
        try
        {
            Current = edit(initial);
            Notice = "";
            return true;
        }
        catch (InvalidDataException ex)
        {
            Current = initial;
            Notice = ex.Message;
            return false;
        }
    }
    public void End(bool cancel = false)
    {
        if (initial == null) return;
        if (cancel) { Current = initial; Notice = ""; }
        else if (!ReferenceEquals(initial.Mesh, Current.Mesh))
        {
            redo.Clear();
            undo.Add(initial);
            long weight = undo.Sum(state => state.Mesh.Memory);
            while (undo.Count > 1 && (undo.Count > 48 || weight > Budget))
            {
                weight -= undo[0].Mesh.Memory;
                undo.RemoveAt(0);
            }
        }
        initial = null;
    }

    public bool Apply(Func<ModelingState, ModelingState> edit)
    {
        if (Dragging) return false;
        Begin();
        bool ok = Preview(edit);
        End();
        return ok;
    }

    public void Undo(bool forward = false)
    {
        if (Dragging) End(true);
        var (source, destination) = forward ? (redo, undo) : (undo, redo);
        if (source.Count == 0) return;
        destination.Add(Current);
        Current = source[^1];
        source.RemoveAt(source.Count - 1);
        Notice = "";
    }
}
