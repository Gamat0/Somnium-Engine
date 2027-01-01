// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed record SplineState(SplineCurve Path, int Index, SplinePart Part = SplinePart.Point)
{
    public SplineKnot Knot => Path.Resolve(Index);
    public Vector3 Position => Knot.Position(Part);
    public SplineState Move(Vector3 point) => this with { Path = Path.With(Index, Knot.Move(Part, point)) };
    public SplineState Mode(SplineMode mode) => this with { Path = Path.With(Index, Knot.ChangeMode(mode, Part)) };
    public SplineState Profile(float scale, float roll) => this with { Path = Path.With(Index, Knot with { Scale = scale, Roll = roll }) };
    public SplineState Append(Vector3? position = null) => new(Path.Append(position), Path.Knots.Length);
    public SplineState Split(int segment, float t) => new(Path.Split(segment, t), segment + 1);
    public SplineState Remove() => new(Path.Remove(Index), Math.Min(Index, Path.Knots.Length - 2));
    public SplineState Reverse() => new(Path.Reversed(), Path.Knots.Length - Index - 1);
}

internal sealed class SplineDocument
{
    readonly List<SplineState> undo = [], redo = [];
    readonly SplineCurve loaded;
    SplineState? start;
    SplineMesh? old;
    public SplineState Current { get; private set; }
    public SplineMesh Mesh { get; private set; }
    public SplineCurve Path => Current.Path;
    public string Notice { get; private set; } = "";
    public bool Dragging => start != null;
    public bool Changed => !ReferenceEquals(loaded, Current.Path);
    public bool CanUndo => undo.Count != 0;
    public bool CanRedo => redo.Count != 0;

    public SplineDocument(SplineCurve path)
    {
        loaded = path;
        Current = new(path, 0);
        Mesh = new(path);
    }
    public void Select(int index, SplinePart part)
    {
        if (Dragging || (uint)index >= Path.Knots.Length) return;
        Current = new(Path, index, part);
        Notice = "";
    }

    public void Begin()
    {
        if (Dragging) return;
        start = Current;
        old = Mesh;
        Notice = "";
    }

    public bool Preview(Func<SplineState, SplineState> action)
    {
        if (start == null) return false;
        try
        {
            var candidate = action(start);
            if (ReferenceEquals(candidate.Path, start.Path)) Mesh = old!;
            else if (!ReferenceEquals(candidate.Path, Current.Path)) Mesh = new SplineMesh(candidate.Path);
            Current = candidate;
            Notice = "";
            return true;
        }
        catch (InvalidDataException ex)
        {
            Current = start;
            Mesh = old!;
            Notice = ex.Message;
            return false;
        }
    }

    public void End(bool cancel = false)
    {
        if (start == null) return;
        if (cancel) { Current = start; Mesh = old!; Notice = ""; }
        else if (!ReferenceEquals(start.Path, Current.Path))
        {
            undo.Add(start); redo.Clear();
            while (undo.Count > 1 && (undo.Count > 64 || undo.Select(s => s.Path.Texture).Distinct()
                .Sum(t => (long)(t?.Png.Length ?? 0)) > 48 * 1024 * 1024)) undo.RemoveAt(0);
        }
        start = null;
        old = null;
    }

    public bool Apply(Func<SplineState, SplineState> action)
    {
        if (Dragging) return false;
        Begin();
        bool ok = Preview(action);
        End();
        return ok;
    }

    public void History(bool forward)
    {
        if (Dragging) End(true);
        var (source, dest) = forward ? (redo, undo) : (undo, redo);
        if (source.Count == 0) return;
        dest.Add(Current);
        Current = source[^1]; source.RemoveAt(source.Count - 1);
        Mesh = new(Current.Path);
        Notice = "";
    }
}
