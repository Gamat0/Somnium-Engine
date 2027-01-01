// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    // A mesma geometria descreve a alça desenhada e sua região interativa.
    sealed record ViewHandle(string Key, string Tip, DragKind Kind, int Axis, Vector2 Direction,
        Vector2 Start, Vector2 End, float Radius)
    {
        public float Distance(Vector2 point)
        {
            Vector2 diff = End - Start;
            float t = diff.LengthSquared() <= .0001f ? 0 : Math.Clamp(Vector2.Dot(point - Start, diff) / diff.LengthSquared(), 0, 1);
            return Vector2.Distance(point, Start + t * diff);
        }
    }
    readonly List<ViewHandle> handles = [];
    ViewHandle? HandleAt(Point point)
    {
        ViewHandle? near = null;
        float best = float.PositiveInfinity;
        foreach (var handle in handles)
        {
            float d = handle.Distance(V2(point));
            if (d <= handle.Radius && d <= best) { best = d; near = handle; }
        }
        return near;
    }

    void DrawSpriteGuide(Graphics g, SpriteLight light, float z)
    {
        var r = light.CenterRadii;
        var a = light.DirectionAngles;
        var center = new Vector3(r.X, r.Y, z);
        var bearing = MathF.Atan2(a.Y, a.X);
        using var rim = new Pen(Hex("#ffd282"), 1.5f);
        using var inner = new Pen(Color.FromArgb(200, 255, 221, 157), 1.25f) { DashStyle = DashStyle.Dash };
        void Line(Pen pen, Vector3 from, Vector3 to)
        {
            if (gpu!.ScreenPoint(from) is { } p && gpu.ScreenPoint(to) is { } q) g.DrawLine(pen, p, q);
        }
        Vector3 At(float radius, float angle) =>
            center + radius * new Vector3(MathF.Cos(bearing + angle), MathF.Sin(bearing + angle), 0);
        void Arc(float radius, Pen pen)
        {
            var from = At(radius, -a.W);
            for (int i = 1; i <= 96; ++i)
            {
                var to = At(radius, a.W * (i / 48f - 1));
                Line(pen, from, to);
                from = to;
            }
        }
        Arc(r.W, rim);
        if (r.Z > 0 && r.Z < r.W) Arc(r.Z, inner);
        if (a.W >= MathF.PI) return;
        for (int side = -1; side <= 1; side += 2)
        {
            Line(rim, center, At(r.W, side * a.W));
            if (a.Z > 0 && a.Z < a.W) Line(inner, center, At(r.W, side * a.Z));
        }
    }

    void DrawGizmos(Graphics g, TransformTarget[] active, SpriteLight? spriteGuide)
    {
        var origin = TransformOrigin(active);
        var projection = gpu!.ScreenPoint(origin);
        if (projection == null) return;
        var screen = V2(projection.Value);
        var eye = EyePose();
        float depth = Vector3.Dot(eye.Translation - origin, Vector3.TransformNormal(Vector3.UnitZ, eye));
        float visibleHeight = IsOrtho ? (float)((lens ?? GameLens())?["camera"]).N("size", 10)
            : 2 * depth * LensTangent((lens ?? GameLens())?["camera"]);
        var units = visibleHeight / Math.Max(1, view.Height);
        var radius = Math.Clamp(view.Height * .12f, 35, 80);
        var yellow = Hex("#ffda4b");
        using var dark = new Pen(Color.FromArgb(132, 17, 21, 24), 3.7f) { LineJoin = LineJoin.Round };
        using var outline = new Pen(Color.FromArgb(168, 250, 170, 48)) { DashStyle = DashStyle.Dot };
        static PointF PointOf(Vector2 pos) => new(pos.X, pos.Y);

        // O centro físico pertence aos eixos locais e não é multiplicado pela escala.
        void MeshOutline(TransformTarget t)
        {
            if (t.Entity["collider"]?["triangleMesh"] is not JsonObject source) return;
            var turn = SceneData.Rotation(t.Entity);
            var center = t.Position + Vector3.Transform(SceneData.Vec(t.Entity["collider"]?["offset"]), turn);
            using var wire = new Pen(t.Entity["collider"].B("sensor") ? Hex("#e5a2ff") : Hex("#78e0ac"), 1.2f);
            PhysicsMesh.Read(source).Draw(center, turn, t.Scale, (a, b) =>
            {
                if (gpu.ScreenPoint(a) is not PointF p || gpu.ScreenPoint(b) is not PointF q ||
                    !(Math.Abs(p.X) < 1e6f && Math.Abs(p.Y) < 1e6f && Math.Abs(q.X) < 1e6f && Math.Abs(q.Y) < 1e6f)) return;
                g.DrawLine(wire, p, q);
            });
        }
        foreach (var target in active.Take(256)) MeshOutline(target);
        // Os contornos de seleção usam as oito extremidades da caixa transformada.
        void Bounds(TransformTarget t)
        {
            if (t.Entity["collider"]?["triangleMesh"] != null) return;
            PointF?[] projected = new PointF?[8];
            for (int i = 0; i < 8; i++)
            {
                var p = new Vector3((i & 1) - .5f, ((i >> 1) & 1) - .5f, ((i >> 2) & 1) - .5f);
                projected[i] = gpu.ScreenPoint(Vector3.Transform(p, t.World));
                if (projected[i] is not { } b) continue;
                for (int bit = 1; bit < 8; bit <<= 1)
                    if ((i & bit) != 0 && projected[i - bit] is { } a) g.DrawLine(outline, a, b);
            }
        }
        if (currentTool == SceneTool.Rect && active.Length == 1)
        {
            var t = active[0];
            List<(Vector2 Side, Vector2 Screen)> points = [];
            foreach (Vector2 side in new Vector2[] { new(-1, -1), new(0, -1), new(1, -1), new(1, 0), new(1, 1), new(0, 1), new(-1, 1), new(-1, 0) })
            {
                var p = gpu.ScreenPoint(Vector3.Transform(new Vector3(side * .5f, 0), t.World));
                if (p != null) points.Add((side, V2(p.Value)));
            }
            if (points.Count == 8)
            {
                using var border = new Pen(Hex("#74ceff"), 1.5f);
                g.DrawPolygon(border, points.Select(item => PointOf(item.Screen)).ToArray());
                using var dot = new SolidBrush(Color.White);
                foreach (var (side, at) in points)
                {
                    string key = $"rect{side.X}:{side.Y}";
                    dot.Color = Hover(key) ? yellow : Color.White;
                    var box = new RectangleF(at.X - 3, at.Y - 3, 6, 6);
                    g.FillEllipse(dot, box);
                    g.DrawEllipse(border, box);
                    handles.Add(new(key, "Ajustar borda", DragKind.Rect, -1, side, at, at, 6));
                }
            }
        }
        else if (active.Length > 1)
        {
            foreach (var t in active.Take(256)) Bounds(t);
        }
        else if (spriteGuide is { } guide) DrawSpriteGuide(g, guide, origin.Z);
        else if (active[0].Entity is { } light && light["light"].S("type") == "sun" &&
            (scene.S("sky") == "skybox" || scene.S("sun") == light.S("id") || light["light"].B("aimFromRotation")))
        {
            // Aro na face emissora e setas no sentido dos raios, apenas na vista Cena.
            var axis = gpu.LightRay(light.S("id"));
            var right = Vector3.Normalize(Vector3.Cross(Math.Abs(axis.Y) > .98f ? Vector3.UnitZ : Vector3.UnitY, axis));
            var up = Vector3.Cross(axis, right);
            var size = units * radius * .42f;
            using var ray = new Pen(Hex("#ffd47a"), 1.45f) { LineJoin = LineJoin.Round };
            void Line(Vector3 a, Vector3 b)
            {
                if (gpu.ScreenPoint(origin + size*a) is not { } p || gpu.ScreenPoint(origin + size*b) is not { } q) return;
                g.DrawLine(dark, p, q);
                g.DrawLine(ray, p, q);
            }
            Vector3 Rim(float a) => right*MathF.Cos(a) + up*MathF.Sin(a);
            for (int i = 0; i < 48; ++i)
            {
                var offset = Rim(i * MathF.Tau / 48);
                Line(offset, Rim((i+1) * MathF.Tau / 48));
                if (i % 8 != 0) continue;
                var arrowTip = offset + axis * 2.7f;
                Line(offset, arrowTip);
                Line(arrowTip, arrowTip - axis*.38f + offset*.14f);
                Line(arrowTip, arrowTip - axis*.38f - offset*.14f);
            }
        }
        else if (currentTool == SceneTool.Hand || active[0].Entity["mesh"] == null) Bounds(active[0]);

        if (currentTool == SceneTool.Hand) return;
        bool combined = currentTool == SceneTool.Transform;
        bool flat = FlatView;
        Color GripColor(string key, DragKind op, int axis) =>
            Hover(key) || viewportDrag == op && dragAxis == axis ? yellow : AxisColors[axis];

        void DrawArrow(int axis, bool scale, float length)
        {
            DragKind op = scale ? DragKind.Scale : DragKind.Move;
            Vector3 unit = SceneAxis(axis, op);
            if (gpu.ScreenPoint(origin + unit * units * length) is not { } tip) return;
            var delta = V2(tip) - screen;
            float projected = delta.Length();
            // Em vistas rasantes (p.ex. a câmera da cena 3D vazia) uma alça
            // encurtada não deve desaparecer atrás do pivô. Quando o eixo
            // aponta para a câmera não há uma direção de arraste estável.
            if (projected < .065f * length) return;
            var dir = delta / projected;
            float minimum = combined ? (scale ? 15 : 32) : 24;
            var target = screen + dir * Math.Max(minimum, projected);
            var normal = new Vector2(-dir.Y, dir.X);
            string key = op.ToString() + axis;
            var color = GripColor(key, op, axis);
            var from = screen + dir * 6;
            var end = target - dir * (scale ? 2 : 7);
            if (!scale || !combined)
            {
                g.DrawLine(dark, PointOf(from), PointOf(end));
                using var pen = new Pen(color, 2);
                g.DrawLine(pen, PointOf(from), PointOf(end));
            }
            using var fill = new SolidBrush(color);
            if (scale)
            {
                var box = new RectangleF(target.X - 4, target.Y - 4, 8, 8);
                g.FillRectangle(fill, box);
                using var pen = new Pen(Color.FromArgb(130, 22, 22, 22));
                g.DrawRectangle(pen, box);
            }
            else
            {
                var poly = new[] { PointOf(target), PointOf(end - dir * 4 + normal * 4.5f), PointOf(end - dir * 4 - normal * 4.5f) };
                g.DrawPolygon(dark, poly);
                g.FillPolygon(fill, poly);
            }
            handles.Add(new(key, (scale ? "Escalar" : "Mover") + " em " + "XYZ"[axis], op, axis, dir,
                combined && scale ? target : from, target, scale ? 7 : 5));
        }

        void Ring(int axis, float length)
        {
            var a = SceneAxis((axis + 1) % 3, DragKind.Rotate);
            var b = SceneAxis((axis + 2) % 3, DragKind.Rotate);
            var label = "XYZ"[axis];
            string key = "ring" + axis;
            var color = GripColor(key, DragKind.Rotate, axis);
            using var strong = new Pen(color, 2f);
            using var faint = new Pen(Color.FromArgb(105, color), 1.4f);
            Vector2? previous = null;
            for (int i = 0; i <= 72; i++)
            {
                float phase = i * MathF.Tau / 72;
                var offset = a * MathF.Cos(phase) + b * MathF.Sin(phase);
                var world = origin + offset * (units * length);
                var point = gpu.ScreenPoint(world);
                if (point == null) { previous = null; continue; }
                var at = V2(point.Value);
                if (previous is { } prev && Vector2.DistanceSquared(at, prev) > .01f)
                {
                    bool behind = Vector3.Dot(offset, Vector3.TransformNormal(Vector3.UnitZ, eye)) < -.02f;
                    if (!behind) g.DrawLine(dark, PointOf(prev), point.Value);
                    g.DrawLine(behind ? faint : strong, PointOf(prev), point.Value);
                    handles.Add(new(key, "Rotacionar em " + label, DragKind.Rotate, axis, Vector2.Normalize(at - prev), prev, at, 5));
                }
                previous = at;
            }
        }

        if (currentTool == SceneTool.Rotate || combined)
        {
            if (!flat) { Ring(0, radius * .8f); Ring(1, radius * .8f); }
            Ring(2, radius * .8f);
        }
        for (int i = 0; i < (flat ? 2 : 3); i++)
        {
            if (currentTool == SceneTool.Move || combined) DrawArrow(i, false, radius);
            if (currentTool == SceneTool.Scale || combined) DrawArrow(i, true, radius * (combined ? .52f : 1));
        }

        var centerKind = currentTool switch { SceneTool.Scale => DragKind.Scale, SceneTool.Rotate => DragKind.Rotate, _ => DragKind.Move };
        string tip = centerKind switch { DragKind.Scale => "Escalar uniformemente", DragKind.Rotate => "Girar no plano da vista", _ => "Mover no plano da vista" };
        handles.Add(new("pivot", tip, centerKind, -1, Vector2.Zero, screen, screen, 6));
        using var centerBrush = new SolidBrush(Hover("pivot") ? yellow : Color.WhiteSmoke);
        var center = new RectangleF(screen.X - 4, screen.Y - 4, 8, 8);
        if (centerKind == DragKind.Scale) { g.DrawRectangle(dark, center); g.FillRectangle(centerBrush, center); }
        else { g.DrawEllipse(dark, center); g.FillEllipse(centerBrush, center); }
    }
}
