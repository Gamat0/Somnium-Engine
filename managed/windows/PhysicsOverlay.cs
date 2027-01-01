// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed class PhysicsOverlay : IDisposable
{
    static readonly Color BodyColor = Hex("#78e0ac"), SelectedColor = Hex("#ffce64"),
        SensorColor = Hex("#e5a2ff"), Reach = Hex("#60d9ff"), Route = Hex("#ffe06e");
    readonly Bitmap?[] buffers = new Bitmap?[2];
    readonly PointF?[] handles = new PointF?[5];
    readonly List<(PointF center, string id)> markers = [];
    int index;
    internal PointF? Handle(int i) => handles[i];
    internal void ClearPicking()
    {
        Array.Clear(handles);
        markers.Clear();
    }

    static bool Near(PointF? pos, Point where, int radius) =>
        pos is PointF p && (p.X - where.X) * (p.X - where.X) + (p.Y - where.Y) * (p.Y - where.Y) <= radius * radius;
    public int Hit(Point point)
    {
        for (int i = handles.Length - 1; i >= 0; i--) if (Near(handles[i], point, 9)) return i;
        return -1;
    }
    public string? Pick(Point point)
    {
        foreach (var (center, id) in markers) if (Near(center, point, 10)) return id;
        return null;
    }
    internal static void Wire(Pen pen, PhysicsBounds body, bool flat, Action<Pen, Vector3, Vector3> segment)
    {
        if (body.Mesh != null)
        {
            body.Mesh.Draw(body.Center, body.Turn, body.MeshScale, (a, b) => segment(pen, a, b));
            return;
        }
        var c = body.Center;
        var h = body.Half;
        if (body.CapsuleAxis >= 0)
        {
            int k = body.CapsuleAxis;
            float r = body.Radius;
            Vector3 axis = body.Axis(k);
            Vector3 side = body.Axis(k == 0 ? 1 : 0);
            var shift = axis * (h[k] - r);
            void Outline(Vector3 transverse)
            {
                segment(pen, c - shift + transverse * r, c + shift + transverse * r);
                segment(pen, c - shift - transverse * r, c + shift - transverse * r);
                Vector3 last = shift + transverse * r;
                for (int j = 1; j <= 26; ++j)
                {
                    float angle = MathF.PI * j / 26;
                    var p = shift + (MathF.Cos(angle) * transverse + MathF.Sin(angle) * axis) * r;
                    segment(pen, c + last, c + p);
                    segment(pen, c - last, c - p);
                    last = p;
                }
            }
            Outline(side);
            if (flat) return;
            Vector3 other = Vector3.Cross(axis, side);
            Outline(other);
            Circle(segment, pen, c + shift, side, other, r);
            if (h[k] > r) Circle(segment, pen, c - shift, side, other, r);
            return;
        }
        if (body.Round)
        {
            Circle(segment, pen, c, Vector3.UnitX, Vector3.UnitY, h.X);
            if (flat) return;
            Circle(segment, pen, c, Vector3.UnitX, Vector3.UnitZ, h.X);
            Circle(segment, pen, c, Vector3.UnitY, Vector3.UnitZ, h.X);
            return;
        }
        Span<Vector3> corners = stackalloc Vector3[8];
        int count = flat ? 4 : 8;
        for (int i = 0; i < count; ++i)
            corners[i] = c + body.Rotate(new Vector3((i & 1) == 0 ? -h.X : h.X, (i & 2) == 0 ? -h.Y : h.Y,
                flat ? 0 : (i & 4) == 0 ? -h.Z : h.Z));
        for (int i = 0; i < count; i++)
            for (int axis = 1; axis < count; axis <<= 1)
                if ((i & axis) == 0) segment(pen, corners[i], corners[i | axis]);
    }

    static void Circle(Action<Pen, Vector3, Vector3> segment, Pen pen, Vector3 center, Vector3 u, Vector3 v, float radius)
    {
        if (radius <= 0 || !float.IsFinite(radius)) return;
        Vector3 last = center + u * radius;
        for (int i = 1; i <= 52; i++)
        {
            float angle = 2 * MathF.PI * i / 52;
            var point = center + (MathF.Cos(angle) * u + MathF.Sin(angle) * v) * radius;
            segment(pen, last, point);
            last = point;
        }
    }

    public Bitmap Draw(SceneRenderer renderer, JsonObject scene, string selected, IReadOnlyList<Vector3>? path,
        bool colliders, bool navigation, bool grid, bool editable, bool top)
    {
        // A textura de sobreposição é reutilizada por identidade de Bitmap.
        // Dois buffers alternados permitem atualizar a imagem a cada quadro.
        index = 1 - index;
        var bitmap = buffers[index];
        if (bitmap == null || bitmap.Width != renderer.Width || bitmap.Height != renderer.Height)
        {
            bitmap?.Dispose();
            buffers[index] = bitmap = new Bitmap(renderer.Width, renderer.Height, PixelFormat.Format32bppArgb);
        }
        using var g = Graphics.FromImage(bitmap);
        g.Clear(Color.Transparent);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        bool flat = scene.S("mode") == "2D";
        var entity = scene.Item("entities", selected);
        ClearPicking();

        PointF? Project(Vector3 point)
        {
            if (renderer.ScreenPoint(point) is not PointF p || !(Math.Abs(p.X) < 1e6f && Math.Abs(p.Y) < 1e6f)) return null;
            return p;
        }
        void Segment(Pen pen, Vector3 a, Vector3 b)
        {
            if (Project(a) is PointF p && Project(b) is PointF q) g.DrawLine(pen, p, q);
        }
        void Box(Pen pen, PhysicsBounds body) => Wire(pen, body, flat, Segment);
        PhysicsBounds Bounds(JsonObject obj) => PhysicsBounds.Read(obj, flat, renderer.ResolvedPose(obj.S("id")));

        using var bodyPen = new Pen(BodyColor, 1.45f);
        using var hiddenPen = new Pen(Color.FromArgb(125, 165, 178, 194), 1.1f);
        using var sensorPen = new Pen(SensorColor, 1.6f) { DashStyle = DashStyle.Dash };
        using var selectedPen = new Pen(SelectedColor, 2.1f);
        using var agentPen = new Pen(Reach, 1.45f) { DashStyle = DashStyle.Dash };
        using var marker = new SolidBrush(SelectedColor);
        using var gridPen = new Pen(Color.FromArgb(65, Reach));
        using var routePen = new Pen(Route, 2.2f);
        if (colliders)
        {
            foreach (var obj in scene.Objects("entities"))
            {
                if (obj == entity) continue;
                var collider = obj["collider"] as JsonObject;
                if (collider != null || !flat && PhysicsMesh.SolidTerrain(obj))
                {
                    var body = Bounds(obj);
                    bool accepted = entity?["collider"] is not JsonObject other || (collider == null
                        ? ((int)other.N("mask", 65535) & 1) != 0 : PhysicsBounds.Filters(collider, other));
                    var pen = !obj.B("active") || !accepted ? hiddenPen : body.Sensor ? sensorPen : bodyPen;
                    Box(pen, body);
                    if (Project(body.Focus) is PointF pt)
                    {
                        markers.Add((pt, obj.S("id")));
                        g.DrawEllipse(pen, pt.X - 2, pt.Y - 2, 4, 4);
                    }
                }
                if (obj["tiles"].B("solid"))
                    foreach (var row in PhysicsBounds.SolidTiles(obj)) Box(obj.B("active") ? bodyPen : hiddenPen, row);
            }
        }
        if (navigation && entity?["agent"] is JsonObject agent)
        {
            Vector3 origin = SceneData.Vec(entity["position"]);
            Vector3 axis = flat ? Vector3.UnitY : Vector3.UnitZ;
            float range = SceneData.Number(agent["range"]), stop = SceneData.Number(agent["stop"]);
            float cell = SceneData.Number(agent["grid"], .5f);
            if (grid && cell > 0 && range > 0)
            {
                int steps = Math.Clamp((int)Math.Ceiling(range / cell) + 1, 1, 127);
                float r = (steps + .5f) * cell;
                for (int i = -steps; i <= steps + 1; ++i)
                {
                    var offset = (i - .5f) * cell;
                    var x = origin + Vector3.UnitX * offset;
                    var y = origin + axis * offset;
                    Segment(gridPen, x - r * axis, x + r * axis);
                    Segment(gridPen, y - r * Vector3.UnitX, y + r * Vector3.UnitX);
                }
            }
            Circle(Segment, agentPen, origin, Vector3.UnitX, axis, range);
            Circle(Segment, selectedPen, origin, Vector3.UnitX, axis, stop);
            if (PhysicsBounds.Goal(scene, agent) is { } goal)
            {
                Vector3 end = SceneData.Vec(goal["position"]);
                if (flat) end.Z = origin.Z; else end.Y = origin.Y;
                Segment(agentPen, origin, end);
                if (Project(end) is PointF center)
                {
                    g.DrawEllipse(agentPen, center.X - 9, center.Y - 9, 18, 18);
                    g.DrawLine(agentPen, center.X - 12, center.Y, center.X + 12, center.Y);
                    g.DrawLine(agentPen, center.X, center.Y - 12, center.X, center.Y + 12);
                }
            }
        }
        if (path != null)
            for (int i = 1; i < path.Count; ++i) Segment(routePen, path[i - 1], path[i]);
        if (entity != null && (entity["collider"] != null || !flat && PhysicsMesh.SolidTerrain(entity)))
        {
            var bounds = Bounds(entity);
            selectedPen.DashStyle = bounds.Sensor ? DashStyle.Dash : DashStyle.Solid;
            Box(selectedPen, bounds);
            if (editable && !bounds.Terrain && !entity.B("locked") && entity.S("parent") == "")
            {
                handles[0] = Project(bounds.Focus);
                foreach (int i in new[] { 1, 2, 4 })
                {
                    if (bounds.Mesh != null) break;
                    if (flat && i == 4) continue;
                    int axis = PhysicsBounds.HandleAxis(i, top);
                    if (bounds.ProjectedAxis(axis, top).LengthSquared() < .0025f) continue;
                    var p = Project(bounds.Center + bounds.Axis(axis) * bounds.Half[axis]);
                    if (p is PointF point && !Near(handles[0], Point.Round(point), 10)) handles[i] = p;
                }
                for (int i = 0; i < handles.Length; i++)
                {
                    if (handles[i] is not PointF p) continue;
                    marker.Color = i == 0 ? Color.White : SelectedColor;
                    g.FillRectangle(marker, p.X - 5, p.Y - 5, 10, 10);
                    g.DrawRectangle(Pens.Black, p.X - 5, p.Y - 5, 10, 10);
                }
            }
        }
        if (entity?["collider"]?["joint"] is JsonObject link && entity["collider"].S("type") == "dynamic")
        {
            var from = link.S("kind") == "hinge" ? PhysicsModel.PivotPoint(entity, link, flat) : Bounds(entity).Center;
            var to = PhysicsModel.AnchorPoint(scene, link);
            if (flat) to.Z = from.Z;
            using var cable = new Pen(Hex("#7adeff"), 2) { DashStyle = link.S("kind") == "rope" ? DashStyle.Dash : DashStyle.Solid };
            if (link.S("kind") == "spring" && Project(from) is PointF start && Project(to) is PointF end)
            {
                var a = new Vector2(start.X, start.Y); var b = new Vector2(end.X, end.Y);
                var delta = b - a;
                if (delta.LengthSquared() > 1)
                {
                    var normal = Vector2.Normalize(new Vector2(-delta.Y, delta.X)) * Math.Min(6, delta.Length() / 9);
                    PointF[] points = new PointF[17];
                    for (int i = 0; i < points.Length; i++)
                    {
                        var p = a + delta * (i / 16f) + normal * (i is 0 or 16 ? 0 : i % 2 == 0 ? -1 : 1);
                        points[i] = new PointF(p.X, p.Y);
                    }
                    g.DrawLines(cable, points);
                }
            }
            else Segment(cable, from, to);
            if (Project(to) is PointF anchor)
            {
                g.FillEllipse(Brushes.Black, anchor.X - 6, anchor.Y - 6, 12, 12);
                g.DrawEllipse(cable, anchor.X - 6, anchor.Y - 6, 12, 12);
                if (editable && !entity.B("locked")) handles[3] = anchor;
            }
        }
        if (entity?["tiles"].B("solid") == true)
            foreach (var body in PhysicsBounds.SolidTiles(entity)) Box(selectedPen, body);
        return bitmap;
    }
    public void Dispose()
    {
        foreach (var bitmap in buffers) bitmap?.Dispose();
    }
}
