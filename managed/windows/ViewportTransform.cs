// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    // Conservar as referências originais permite cancelar o gesto sem arredondar
    // os números do documento e registrar a edição em um único passo.
    readonly record struct PoseNodes(JsonNode Position, JsonNode Rotation, JsonNode Scale)
    {
        public static PoseNodes Read(JsonObject e) => new(e["position"]!, e["rotation"]!, e["scale"]!);
        public void Apply(JsonObject e)
        {
            if (e["position"] != Position) e["position"] = Position;
            if (e["rotation"] != Rotation) e["rotation"] = Rotation;
            if (e["scale"] != Scale) e["scale"] = Scale;
        }
    }

    sealed record TransformTarget(JsonObject Entity, Matrix4x4 Parent)
    {
        public readonly PoseNodes Initial = PoseNodes.Read(Entity);
        public readonly Vector3 Position = SceneData.Vec(Entity["position"]);
        public readonly Vector3 Rotation = SceneData.Vec(Entity["rotation"]);
        public readonly Vector3 Scale = SceneData.Vec(Entity["scale"], Vector3.One);
        public readonly Matrix4x4 World = SceneData.Transform(Entity) * Parent;
        public readonly Matrix4x4 Inverse = Matrix4x4.Invert(Parent, out var inverse) ? inverse : default;
    }

    readonly List<TransformTarget> targets = [];
    int dragAxis;
    bool transformed;
    float unitsPerPixel;
    Vector2 dragScreenDirection, dragScreenOrigin;
    Vector3 dragPivot, dragAnchor, dragAxisWorld;
    Vector3? lastRingDirection;
    float ringRotation;
    string transformReadout = "";

    static Vector2 V2(PointF p) => new(p.X, p.Y);
    static Matrix4x4 RotationMatrix(Vector3 degrees)
    {
        var r = degrees * (MathF.PI / 180);
        return Matrix4x4.CreateFromYawPitchRoll(r.Y, r.X, r.Z);
    }

    IEnumerable<TransformTarget> ViewportRoots()
    {
        var selectedSet = SelectedIds.ToHashSet();
        if (selectedSet.Count == 0) yield break;
        var map = scene.Objects("entities").ToDictionary(e => e.S("id"));
        foreach (string id in selectedSet)
        {
            if (!map.TryGetValue(id, out var e) || e.B("locked")) continue;
            bool skip = false;
            var parent = e;
            for (int depth = 0; depth < 64; depth++)
            {
                string key = parent.S("id");
                if (!parent.B("active", true) || gpu!.Hidden.Contains(key)
                    || (depth > 0 && selectedSet.Contains(key) && !parent.B("locked")))
                {
                    skip = true;
                    break;
                }
                if (!map.TryGetValue(parent.S("parent"), out var ancestor)) break;
                parent = ancestor;
            }
            if (skip) continue;
            var target = new TransformTarget(DisplayTransform(e), ParentWorld(e, map));
            if (target.Inverse != default) yield return target;
        }
    }

    Vector3 TransformOrigin(IReadOnlyList<TransformTarget> roots)
    {
        if (!centerMode && ActiveEntity is { } primary && !primary.B("locked"))
        {
            primary = DisplayTransform(primary);
            foreach (var root in roots)
                if (ReferenceEquals(root.Entity, primary)) return root.World.Translation;
            var map = scene.Objects("entities").ToDictionary(e => e.S("id"));
            var rootIds = roots.Select(root => root.Entity.S("id")).ToHashSet();
            var node = primary;
            for (int i = 0; i <= 64 && node != null; i++, node = map.GetValueOrDefault(node.S("parent")))
                if (rootIds.Contains(node.S("id")))
                    return Vector3.Transform(SceneData.Vec(primary["position"]), ParentWorld(primary, map));
        }
        var min = roots[0].World.Translation;
        var max = min;
        foreach (var target in roots)
        {
            min = Vector3.Min(min, target.World.Translation);
            max = Vector3.Max(max, target.World.Translation);
        }
        return (min + max) * .5f;
    }

    Vector3 SceneAxis(int axis, DragKind op)
    {
        Vector3 basis = AxisVector(axis);
        if (FlatView && (axis == 2 || op == DragKind.Rotate)) return basis;
        // A escala é sempre definida nos eixos da malha.
        if ((localAxes || op == DragKind.Scale) && ActiveEntity is { } obj)
        {
            var world = SceneData.Transform(DisplayTransform(obj)) * ParentWorld(obj);
            var raw = Vector3.TransformNormal(basis, world);
            if (FlatView) raw.Z = 0;
            if (raw.LengthSquared() > 1e-10f) basis = Vector3.Normalize(raw);
        }
        return basis;
    }

    void BeginTransform(DragKind kind, int axis, Vector2 direction)
    {
        targets.Clear();
        targets.AddRange(ViewportRoots());
        if (targets.Count == 0) return;
        dragPivot = TransformOrigin(targets);
        if (gpu!.ScreenPoint(dragPivot) is not { } screen) { targets.Clear(); return; }
        dragAxis = axis;
        dragAxisWorld = axis >= 0 ? SceneAxis(axis, kind) : Vector3.TransformNormal(Vector3.UnitZ, EyePose());
        dragAnchor = gpu.WorldPoint(dragStart.X, dragStart.Y, dragPivot);
        lastRingDirection = kind == DragKind.Rotate && axis >= 0 ? RingDirection(dragAnchor) : null;
        ringRotation = 0;
        dragScreenOrigin = V2(screen);
        dragScreenDirection = direction;
        float depth = Math.Max(.01f, Vector3.Dot(EyePose().Translation - dragPivot, Vector3.TransformNormal(Vector3.UnitZ, EyePose())));
        var settings = (lens ?? GameLens())?["camera"];
        unitsPerPixel = (IsOrtho ? (float)settings.N("size", 10) : 2 * depth * LensTangent(settings)) / Math.Max(1, view.Height);
        if (kind is DragKind.Move or DragKind.Scale && axis >= 0
            && gpu.ScreenPoint(dragPivot + dragAxisWorld * unitsPerPixel * 8) is { } end)
        {
            var diff = V2(end) - dragScreenOrigin;
            if (diff.LengthSquared() > 1e-4f)
            {
                dragScreenDirection = Vector2.Normalize(diff);
                unitsPerPixel *= 8 / Math.Max(.8f, diff.Length());
            }
        }
        viewportDrag = kind;
        transformed = false;
    }

    // Interseção do raio do ponteiro com o plano da alça. Na vista de perfil
    // o plano degenera em uma linha e o arraste usa a tangente projetada.
    Vector3? RingDirection(Vector3 pointer)
    {
        var eye = EyePose();
        var ray = IsOrtho ? Vector3.TransformNormal(-Vector3.UnitZ, eye) : Vector3.Normalize(pointer - eye.Translation);
        float denominator = Vector3.Dot(ray, dragAxisWorld);
        if (Math.Abs(denominator) < .15f) return null;
        var delta = pointer - dragPivot;
        var radial = delta - ray * (Vector3.Dot(delta, dragAxisWorld) / denominator);
        return radial.LengthSquared() > 1e-10f ? Vector3.Normalize(radial) : null;
    }

    void EndTransform(bool cancel)
    {
        if (transformed && targets.Count > 0)
        {
            var final = targets.Select(t => PoseNodes.Read(t.Entity)).ToArray();
            foreach (var target in targets) target.Initial.Apply(target.Entity);
            bool changed = targets.Where((t, i) => t.Position != SceneData.Vec(final[i].Position)
                || t.Rotation != SceneData.Vec(final[i].Rotation) || t.Scale != SceneData.Vec(final[i].Scale, Vector3.One)).Any();
            if (changed && !cancel && targets.All(t => ReferenceEquals(t.Entity.Parent, scene["entities"])))
            {
                Remember();
                for (int i = 0; i < targets.Count; i++) final[i].Apply(targets[i].Entity);
            }
            if (EditingView) RefreshEditor();
        }
        transformed = false;
        targets.Clear();
        transformReadout = "";
    }

    void TransformSelection(Point point, Keys modifiers)
    {
        if (targets.Count == 0) return;
        Vector2 delta = V2(point) - V2(dragStart);
        if (!transformed && delta.LengthSquared() < 9) return;
        bool snap = snapEnabled ^ modifiers.HasFlag(Keys.Control);
        bool absolute = snapEnabled && absoluteSnap && !localAxes;
        float fine = modifiers.HasFlag(Keys.Shift) ? .1f : 1;
        float Step(float value, float step) => snap ? SnapTo(value, step) : value;
        var pointer = gpu!.WorldPoint(point.X, point.Y, dragPivot);
        var offset = (pointer - dragAnchor) * fine;
        float pixels = Vector2.Dot(delta, dragScreenDirection) * fine;
        var move = Vector3.Zero;
        var factor = Vector3.One;
        float angle = 0;
        if (vertexFrom is Vector3 source)
        {
            vertexTo = ClosestVertex(vertexCandidates, point);
            move = (vertexTo ?? source) - source;
            transformReadout = vertexTo != null ? "Vértice   ·   Solte para alinhar" : "Vértice   ·   Sem destino";
        }
        else if (viewportDrag == DragKind.Move)
        {
            move = MoveOffset(offset, pixels * unitsPerPixel, snap, absolute);
            if (FlatView) move.Z = 0;
            string mode = !snap ? "Livre" : absolute ? "Grade" : "Incremento";
            transformReadout = $"{mode}   Δ  {move.X:0.###}   {move.Y:0.###}   {move.Z:0.###}";
        }
        else if (viewportDrag == DragKind.Rotate)
        {
            var a = V2(dragStart) - dragScreenOrigin;
            var b = V2(point) - dragScreenOrigin;
            var degrees = dragAxis >= 0 ? pixels * .9f :
                a.Length() > 10 && b.Length() > 2 ? MathF.Atan2(a.Y * b.X - a.X * b.Y, Vector2.Dot(a, b)) * 180 / MathF.PI * fine
                : (delta.X - delta.Y) * fine;
            if (lastRingDirection is { } previous)
            {
                if (RingDirection(pointer) is { } next)
                {
                    ringRotation += MathF.Atan2(Vector3.Dot(dragAxisWorld, Vector3.Cross(previous, next)), Vector3.Dot(previous, next));
                    lastRingDirection = next;
                }
                degrees = ringRotation * (180 / MathF.PI) * fine;
            }
            degrees = Step(degrees, rotationStep);
            angle = degrees * MathF.PI / 180;
            transformReadout = $"Δ  {degrees:0.#}°";
        }
        else if (viewportDrag == DragKind.Scale)
        {
            float amount = dragAxis >= 0 ? pixels : (delta.X - delta.Y) * fine;
            float f = Math.Clamp(1 + Step(amount * .01f, scaleStep), .001f, 1000);
            factor = dragAxis < 0 ? new Vector3(f) : Vector3.One + AxisVector(dragAxis) * (f - 1);
            transformReadout = $"×  {f:0.###}";
        }
        else if (viewportDrag == DragKind.Rect)
        {
            // A borda oposta permanece no lugar. As coordenadas de escala e a
            // compensação de posição respeitam os pais e a rotação da malha.
            if (!Matrix4x4.Invert(targets[0].World, out var inverse)) return;
            var d = Vector3.TransformNormal(offset, inverse);
            var side = new Vector3(dragScreenDirection, 0);
            factor.X = Math.Max(.001f, 1 + Step(side.X * d.X, scaleStep));
            factor.Y = Math.Max(.001f, 1 + Step(side.Y * d.Y, scaleStep));
            move = Vector3.TransformNormal((factor - Vector3.One) * side * .5f, targets[0].World);
            transformReadout = $"×  {factor.X:0.##}   {factor.Y:0.##}";
        }
        // Em 2D, inclusive com pais inclinados, o deslocamento é mundial em
        // XY. O pivô de escala uniforme preserva a espessura de cada objeto.
        if (FlatView) { move.Z = 0; factor.Z = 1; }
        var edits = new List<(Vector3 position, Vector3 rotation, Vector3 scale)>(targets.Count);
        foreach (var t in targets)
        {
            Vector3 location = t.World.Translation;
            var rotation = t.Rotation;
            var scale = t.Scale;
            if (viewportDrag == DragKind.Rotate && Math.Abs(angle) > 1e-6f)
            {
                var turn = Matrix4x4.CreateFromAxisAngle(dragAxisWorld, angle);
                location = dragPivot + Vector3.TransformNormal(location - dragPivot, turn);
                var basis = ViewBasis(t.Parent);
                rotation = Euler(RotationMatrix(t.Rotation) * basis * turn * Matrix4x4.Transpose(basis));
            }
            else if (viewportDrag is DragKind.Scale or DragKind.Rect)
            {
                scale *= factor;
                if (targets.Count > 1)
                {
                    var shift = location - dragPivot;
                    if (dragAxis < 0) location = dragPivot + shift * factor;
                    else location += dragAxisWorld * Vector3.Dot(shift, dragAxisWorld) * (factor[dragAxis] - 1);
                }
            }
            var position = t.Position + Vector3.TransformNormal(location - t.World.Translation + move, t.Inverse);
            if (!ValidPlacement(position) || !ValidPlacement(rotation) || !ValidPlacement(scale))
            {
                if (vertexFrom != null)
                {
                    vertexTo = null;
                    foreach (var target in targets) target.Initial.Apply(target.Entity);
                }
                transformReadout = "Fora dos limites da cena";
                return;
            }
            edits.Add((position, rotation, scale));
        }
        for (int i = 0; i < edits.Count; i++)
        {
            var (position, rotation, scale) = edits[i];
            var e = targets[i].Entity;
            e["position"] = Coordinates(position);
            if (viewportDrag == DragKind.Rotate) e["rotation"] = Coordinates(rotation);
            if (viewportDrag == DragKind.Scale || viewportDrag == DragKind.Rect) e["scale"] = Coordinates(scale);
        }
        transformed = true;
    }

    Rectangle SelectionRect() => Rectangle.FromLTRB(Math.Min(dragStart.X, dragPoint.X), Math.Min(dragStart.Y, dragPoint.Y),
        Math.Max(dragStart.X, dragPoint.X), Math.Max(dragStart.Y, dragPoint.Y));

    void CommitMarquee()
    {
        var bounds = SelectionRect();
        if (bounds.Width < 4 || bounds.Height < 4)
        {
            if (!appendSelection) PickFromViewport("", false);
            return;
        }
        var map = scene.Objects("entities").ToDictionary(e => e.S("id"));
        var ids = new List<string>();
        foreach (var (id, e) in map)
        {
            if (e.B("locked") || e["mesh"] == null && e["tiles"] == null && e["particles"] == null) continue;
            var current = e;
            bool skip = false;
            for (int i = 0; i < 64; i++)
            {
                if (!current.B("active", true) || gpu!.Hidden.Contains(current.S("id"))) { skip = true; break; }
                if (!map.TryGetValue(current.S("parent"), out var parent)) break;
                current = parent;
            }
            if (skip) continue;
            var center = Vector3.Transform(SceneData.Vec(e["position"]), ParentWorld(e, map));
            if (gpu!.ScreenPoint(center) is { } at && bounds.Contains(Point.Round(at))) ids.Add(id);
        }
        PickManyFromViewport(ids, appendSelection);
    }
}
