// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class PrefabStageEditor
{
    enum Gesture { None, Orbit, Pan, Transform, Canvas }
    readonly record struct AxisHandle(int Axis, PointF Start, PointF End, float Units, Vector3 Normal);
    static readonly Vector3[] Axis = [Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ];
    static readonly Color[] AxisColor = [Hex("#ff7473"), Hex("#8adf77"), Hex("#68abff")];
    readonly List<AxisHandle> handles = [];
    readonly List<(string Id, RectangleF Bounds)> widgets = [];
    readonly HudLayer hud = new();
    readonly Stopwatch time = Stopwatch.StartNew();
    SceneRenderer? renderer;
    JsonObject? renderCopy;
    bool animateAssets;
    readonly Bitmap?[] overlays = new Bitmap?[2];
    int overlayIndex;
    Gesture gesture;
    int tool;
    bool flatView, cameraDirty = true, gridOn = true, lightOn = true, showHud = true;
    Vector3 centerPoint;
    float yaw = 32, pitch = -21, distance = 7;
    Point startMouse;
    float startYaw, startPitch;
    Vector3 startCenter, startValue, objectCenter, startRotation;
    Matrix4x4 inverseParent;
    AxisHandle? pressedHandle;
    JsonNode? previous;
    string transformKey = "";
    PointF? pivot;
    Quaternion OrbitRotation => flatView ? Quaternion.Identity : Quaternion.CreateFromYawPitchRoll(yaw * MathF.PI / 180, pitch * MathF.PI / 180, 0);
    Vector3 Eye => centerPoint + Vector3.Transform(Vector3.UnitZ * distance, OrbitRotation);
    JsonObject Lens() => new()
    {
        ["position"] = PrefabStageModel.Vec(Eye),
        ["rotation"] = new JsonArray(flatView ? 0 : pitch, flatView ? 0 : yaw, 0),
        ["camera"] = new JsonObject { ["projection"] = flatView ? "orthographic" : "perspective", ["size"] = distance, ["fov"] = 50 }
    };
    void Tool(int index)
    {
        CancelGesture(); tool = index; dirty = true; Buttons();
        view.Focus();
    }
    void SwitchProjection()
    {
        CancelGesture(); flatView = !flatView;
        renderCopy = null;
        cameraDirty = dirty = true;
        Buttons(); view.Focus();
    }
    void Frame(bool selectedOnly)
    {
        CancelGesture();
        var root = Stage.Find(selectedOnly ? Stage.Selected : Stage.RootId);
        var children = Stage.Nodes.ToLookup(n => n.S("parent"));
        var low = new Vector3(float.PositiveInfinity);
        var high = new Vector3(float.NegativeInfinity);
        void Add(JsonObject obj, Matrix4x4 world)
        {
            var p = world.Translation;
            var r = .5f * new Vector3(Math.Abs(world.M11) + Math.Abs(world.M21) + Math.Abs(world.M31),
                Math.Abs(world.M12) + Math.Abs(world.M22) + Math.Abs(world.M32),
                Math.Abs(world.M13) + Math.Abs(world.M23) + Math.Abs(world.M33));
            if (obj["mesh"] == null) r = new Vector3(.18f);
            if (float.IsFinite(p.LengthSquared() + r.LengthSquared()))
            {
                low = Vector3.Min(low, p - r);
                high = Vector3.Max(high, p + r);
            }
            foreach (var childNode in children[obj.S("id")]) Add(childNode, SceneData.Transform(childNode) * world);
        }
        Add(root, Stage.WorldMatrix(root));
        centerPoint = float.IsFinite(low.X) ? (low + high) * .5f : Vector3.Zero;
        float radius = float.IsFinite(low.X) ? (high - low).Length() * .5f : 1;
        float ratio = Math.Max(1, view.Height / (float)Math.Max(1, view.Width));
        distance = Math.Clamp(Math.Max(1, radius) * ratio * 2.92f, .3f, 2600);
        cameraDirty = dirty = true;
    }
    void WireViewport()
    {
        view.MouseDown += (_, e) => BeginGesture(e);
        view.MouseMove += (_, e) => MoveGesture(e.Location);
        view.MouseUp += (_, e) => EndGesture(e.Location);
        view.MouseCaptureChanged += (_, _) => { if (!view.Capture && gesture != Gesture.None) CancelGesture(); };
        view.MouseWheel += (_, e) =>
        {
            if (gesture != Gesture.None) return;
            distance = Math.Clamp(distance * MathF.Pow(.86f, e.Delta / 120f), .3f, 2600);
            cameraDirty = dirty = true;
        };
        view.Paint += (_, _) => dirty = true;
    }
    void StartViewport()
    {
        try
        {
            renderer = new SceneRenderer(view.Handle, view.Width, view.Height, Path.Combine(Root, "Shaders"), warp);
            renderer.Warning += text => { warning = text; Message(); };
            Render();
        }
        catch (Exception ex) { renderError = ex.Message; Message(); }
        timer.Start();
    }
    JsonObject ViewScene()
    {
        if (renderCopy == null)
        {
            renderCopy = Stage.Scene.DeepClone().AsObject();
            renderCopy["mode"] = flatView ? "2D" : "3D";
            // Sem uma luz direcional do próprio prefab, uma fonte de trabalho
            // separa as faces. Ela só existe na cópia entregue ao renderizador.
            if (!flatView && !Stage.Nodes.Any(n => n["light"].S("type") == "sun" && InView(n)))
            {
                renderCopy["power"] = 1.6;
                renderCopy.A("entities").Add(new JsonObject
                {
                    ["id"] = Id(),
                    ["name"] = "Luz de trabalho",
                    ["active"] = true,
                    ["position"] = new JsonArray(5, 8, -3),
                    ["light"] = new JsonObject { ["type"] = "sun", ["power"] = 2.3, ["color"] = "#FFF5E2", ["shadows"] = false }
                });
            }
            animateAssets = Stage.Nodes.Any(n => n["particles"] != null ||
                n["mesh"] is JsonObject mesh && (mesh.S("clip") != "" || mesh.N("frames") > 1 || mesh["sheet"] != null));
        }
        if (gesture is Gesture.Transform or Gesture.Canvas)
            renderCopy.Item("entities", Stage.Selected)![transformKey] = Stage.Current[transformKey]!.DeepClone();
        return renderCopy;
    }
    void Render()
    {
        dirty = false;
        if (renderer == null || view.Width < 2 || view.Height < 2 || WindowState == FormWindowState.Minimized) return;
        try
        {
            if (renderer.Width != view.Width || renderer.Height != view.Height)
            {
                renderer.Resize(view.Width, view.Height);
                cameraDirty = true;
            }
            renderer.Lighting = lightOn;
            renderer.LayerMaskOverride = PreviewMask;
            renderer.ShowGrid = gridOn;
            renderer.SelectedId = Stage.Selected;
            var lens = Lens();
            var scene = ViewScene();
            double seconds = time.Elapsed.TotalSeconds;
            // O passe sem overlay só é necessário quando a câmera muda.
            // As alças usam a própria projeção e a seleção por raio da cena.
            if (cameraDirty)
            {
                renderer.Render(Stage.Project, scene, seconds, null, lens);
                cameraDirty = false;
            }
            overlayIndex = 1 - overlayIndex;
            var overlay = overlays[overlayIndex];
            if (overlay == null || overlay.Size != view.ClientSize)
            {
                overlay?.Dispose();
                overlays[overlayIndex] = overlay = new Bitmap(view.Width, view.Height, PixelFormat.Format32bppArgb);
            }
            using (var g = Graphics.FromImage(overlay)) { g.Clear(Color.Transparent); DrawOverlay(g); }
            renderer.Render(Stage.Project, scene, seconds, overlay, lens);
            int count = Stage.Scene.A("entities").Count;
            stats.Text = $"{count} {(count == 1 ? "objeto" : "objetos")}    ·    {renderer.TriangleCount:N0} triângulos    ·    {(flatView ? "Botão direito move" : "Botão direito orbita")}    ·    Central move    ·    Roda aproxima";
            if (renderError != null) { renderError = null; Message(); }
        }
        catch (Exception ex) { renderError = ex.Message; Message(); }
    }
    static float Length(PointF delta) => MathF.Sqrt(delta.X * delta.X + delta.Y * delta.Y);
    static PointF Difference(PointF a, PointF b) => new(a.X - b.X, a.Y - b.Y);
    static float Dot(PointF a, PointF b) => a.X * b.X + a.Y * b.Y;
    static float Distance(PointF p, AxisHandle h)
    {
        var d = Difference(h.End, h.Start);
        float t = Math.Clamp(Dot(Difference(p, h.Start), d) / Math.Max(.01f, Dot(d, d)), 0, 1);
        return Length(new PointF(p.X - h.Start.X - d.X * t, p.Y - h.Start.Y - d.Y * t));
    }
    PointF? ProjectPoint(Vector3 point)
    {
        if (renderer?.ScreenPoint(point) is not PointF p || !(Math.Abs(p.X) < 1e5f && Math.Abs(p.Y) < 1e5f)) return null;
        return p;
    }
    Matrix4x4 ParentMatrix(JsonObject obj) => obj.S("parent") == "" ? Matrix4x4.Identity : Stage.WorldMatrix(Stage.Find(obj.S("parent")));
    bool InView(JsonObject node)
    {
        for (int i = 0; i <= 64; ++i)
        {
            if (!node.B("active")) return false;
            if (node.S("parent") == "") return true;
            node = Stage.Find(node.S("parent"));
        }
        return false;
    }
    void DrawOverlay(Graphics g)
    {
        handles.Clear(); widgets.Clear(); pivot = null;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (renderer == null) return;
        hud.BeginCanvasPreview();
        if (showHud)
        {
            var size = view.ClientSize;
            foreach (var obj in Stage.Nodes)
            {
                if (obj["ui"] is not JsonObject item || !InView(obj) || !LayerShown(obj)) continue;
                float w = size.Width * (float)Math.Clamp(item.N("width"), 0, 500) / 100;
                float h = size.Height * (float)Math.Clamp(item.N("height"), 0, 500) / 100;
                var rect = new RectangleF(size.Width * (float)item.N("x") / 100 - w * .5f, size.Height * (float)item.N("y") / 100 - h * .5f, w, h);
                widgets.Add((obj.S("id"), rect));
                hud.Component(g, item, Stage.Project, size, Math.Min(size.Width / 1280f, size.Height / 720f));
                if (obj.S("id") == Stage.Selected && rect.IntersectsWith(new RectangleF(Point.Empty, size)))
                {
                    using var accent = new Pen(Color.Orange, 2);
                    g.DrawRectangle(accent, rect);
                }
            }
        }
        var node = Stage.Current;
        var world = Stage.WorldMatrix(node);
        var center = world.Translation;
        if (!InView(node) || !LayerShown(node) || ProjectPoint(center) is not PointF at) return;
        pivot = at;
        DrawBounds(g, node, world);
        if (node.B("locked")) return;
        float unit = (flatView ? distance : Math.Max(.01f, Vector3.Dot(Eye - center, Vector3.Transform(Vector3.UnitZ, OrbitRotation))) * .932615f)
            * 84 / Math.Max(1, view.Height);
        var parent = ParentMatrix(node);
        var angle = SceneData.Vec(node["rotation"]) * (MathF.PI / 180);
        var orientation = Matrix4x4.CreateFromYawPitchRoll(angle.Y, angle.X, angle.Z);
        if (tool == 1)
        {
            for (int i = flatView ? 2 : 0; i < 3; i++)
            {
                var basis = i == 1 ? Matrix4x4.Identity : i == 0 ? Matrix4x4.CreateRotationY(angle.Y) : orientation;
                var axis = Vector3.TransformNormal(Axis[i], basis * parent);
                if (axis.LengthSquared() < 1e-9f) continue;
                var normal = Vector3.Normalize(axis);
                var first = Vector3.Normalize(Vector3.Cross(normal, Math.Abs(normal.Y) < .89f ? Vector3.UnitY : Vector3.UnitX));
                var next = Vector3.Cross(normal, first);
                var tint = pressedHandle?.Axis == i ? Color.Gold : AxisColor[i];
                using var line = new Pen(tint, 2.4f);
                float radius = unit * (1 - i * .055f);
                PointF? previousPoint = null;
                for (int k = 0; k <= 72; ++k)
                {
                    float phi = k * MathF.Tau / 72;
                    var point = ProjectPoint(center + (first * MathF.Cos(phi) + next * MathF.Sin(phi)) * radius);
                    if (previousPoint is PointF a && point is PointF b)
                    {
                        g.DrawLine(line, a, b);
                        handles.Add(new AxisHandle(i, a, b, 0, normal));
                    }
                    previousPoint = point;
                }
            }
        }
        else
        {
            for (int i = 0; i < (flatView ? 2 : 3); ++i)
            {
                var basis = tool == 2 ? orientation * parent : parent;
                var axis = Vector3.TransformNormal(Axis[i], basis);
                if (axis.LengthSquared() < 1e-9f) continue;
                float units = unit / axis.Length();
                if (ProjectPoint(center + axis * units) is not PointF end) continue;
                var v = Difference(end, at);
                float length = Length(v);
                if (length < 9) continue;
                var tint = pressedHandle?.Axis == i ? Color.Gold : AxisColor[i];
                using var pen = new Pen(tint, 2.7f);
                using var brush = new SolidBrush(tint);
                g.DrawLine(pen, at, end);
                if (tool == 2) g.FillRectangle(brush, end.X - 5, end.Y - 5, 10, 10);
                else
                {
                    float x = v.X / length, y = v.Y / length;
                    g.FillPolygon(brush, new[]{new PointF(end.X+5*x,end.Y+5*y),
                        new PointF(end.X-9*x-5*y,end.Y-9*y+5*x),new PointF(end.X-9*x+5*y,end.Y-9*y-5*x)});
                }
                handles.Add(new AxisHandle(i, at, end, units, Vector3.Zero));
            }
        }
        using var centerLine = new Pen(Bar, 1.5f);
        g.FillEllipse(Brushes.WhiteSmoke, at.X - 5.5f, at.Y - 5.5f, 11, 11);
        g.DrawEllipse(centerLine, at.X - 5.5f, at.Y - 5.5f, 11, 11);
    }
    void DrawBounds(Graphics g, JsonObject obj, Matrix4x4 world)
    {
        void Box(Vector3 offset, Vector3 size, Matrix4x4 transform, Color color)
        {
            using var stroke = new Pen(color, 1.3f);
            Span<PointF?> points = stackalloc PointF?[8];
            for (int i = 0; i < 8; ++i)
            {
                var corner = new Vector3((i & 1) == 0 ? -.5f : .5f, (i & 2) == 0 ? -.5f : .5f, (i & 4) == 0 ? -.5f : .5f);
                points[i] = ProjectPoint(Vector3.Transform(offset + corner * size, transform));
            }
            for (int i = 0; i < 8; i++)
                for (int bit = 1; bit <= 4; bit *= 2)
                    if ((i & bit) == 0 && points[i] is PointF a && points[i | bit] is PointF b) g.DrawLine(stroke, a, b);
        }
        if (obj["mesh"] != null && obj["mesh"].S("shape") != "model") Box(Vector3.Zero, Vector3.One, world, Color.FromArgb(162, 255, 191, 87));
        if (obj["collider"] == null) return;
        bool planar = Stage.Scene.S("mode") == "2D";
        var bounds = PhysicsBounds.Read(obj, planar, SceneData.CameraPose(Stage.Scene, obj));
        using var pen = new Pen(bounds.Sensor ? Hex("#6cd2ff") : Hex("#71df88"), 1.3f);
        PhysicsOverlay.Wire(pen, bounds, planar, (stroke, a, b) =>
        {
            if (ProjectPoint(a) is PointF x && ProjectPoint(b) is PointF y) g.DrawLine(stroke, x, y);
        });
    }
    AxisHandle? HitHandle(Point p)
    {
        if (pivot is not PointF center || Length(Difference(p, center)) < 9) return null;
        AxisHandle? hit = null;
        float best = 8;
        foreach (var h in handles)
        {
            float d = Distance(p, h);
            if (d < best) { hit = h; best = d; }
        }
        return hit;
    }
    Vector3 RotationVector(Point p, Vector3 normal)
    {
        var sample = renderer!.WorldPoint(p.X, p.Y, objectCenter);
        var ray = flatView ? -Vector3.UnitZ : Vector3.Normalize(sample - Eye);
        float denom = Vector3.Dot(ray, normal);
        if (Math.Abs(denom) < .04f) return Vector3.Zero;
        var crossing = sample + ray * (Vector3.Dot(objectCenter - sample, normal) / denom);
        var delta = crossing - objectCenter;
        return delta.LengthSquared() < 1e-10f ? Vector3.Zero : Vector3.Normalize(delta);
    }
    void BeginGesture(MouseEventArgs e)
    {
        if (renderer == null || busy || gesture != Gesture.None) return;
        if (dirty) Render();
        view.Focus(); error = null;
        startMouse = e.Location;
        startYaw = yaw; startPitch = pitch; startCenter = centerPoint;
        if (e.Button == MouseButtons.Right && !flatView) gesture = Gesture.Orbit;
        else if (e.Button == MouseButtons.Middle || (e.Button == MouseButtons.Right && flatView)) gesture = Gesture.Pan;
        else if (e.Button == MouseButtons.Left)
        {
            var hit = HitHandle(e.Location);
            bool atPivot = pivot is PointF p && Length(Difference(e.Location, p)) <= 9;
            string? canvas = widgets.LastOrDefault(item => item.Bounds.Contains(e.Location)).Id;
            string? id = canvas ?? (hit != null || atPivot ? Stage.Selected : renderer.Pick(e.X, e.Y, true));
            if (id == null) return;
            Choose(id);
            if (e.Clicks > 1) { Frame(true); return; }
            var obj = Stage.Current;
            if (obj.B("locked")) { error = "Desbloqueie o objeto para movê-lo."; Message(); return; }
            if (canvas != null)
            {
                gesture = Gesture.Canvas;
                var item = obj["ui"]!;
                startValue = new((float)item.N("x"), (float)item.N("y"), 0);
                transformKey = "ui";
            }
            else
            {
                if (!Matrix4x4.Invert(ParentMatrix(obj), out inverseParent))
                { error = "Ajuste a escala do pai para usar as alças."; Message(); return; }
                pressedHandle = hit;
                objectCenter = Stage.WorldMatrix(obj).Translation;
                transformKey = tool == 0 ? "position" : tool == 1 ? "rotation" : "scale";
                startValue = SceneData.Vec(obj[transformKey]);
                if (tool == 1 && hit is AxisHandle ring) startRotation = RotationVector(e.Location, ring.Normal);
                gesture = Gesture.Transform;
            }
            previous = obj[transformKey]!.DeepClone();
        }
        else return;
        view.Capture = true;
        view.Cursor = gesture == Gesture.Pan ? Cursors.Hand : Cursors.SizeAll;
        dirty = true; Message();
    }
    void MoveGesture(Point mouse)
    {
        if (gesture == Gesture.None || renderer == null) return;
        float dx = mouse.X - startMouse.X, dy = mouse.Y - startMouse.Y;
        bool adjust = snap.Checked || ModifierKeys.HasFlag(Keys.Control);
        float Snap(float n, float interval) => adjust ? MathF.Round(n / interval) * interval : n;
        switch (gesture)
        {
            case Gesture.Pan:
                float unit = distance * (flatView ? 1 : .932615f) / Math.Max(1, view.Height);
                centerPoint = startCenter + Vector3.Transform(new Vector3(-dx * unit, dy * unit, 0), OrbitRotation);
                cameraDirty = dirty = true;
                return;
            case Gesture.Orbit:
                yaw = (startYaw - dx * .38f) % 360;
                pitch = Math.Clamp(startPitch - dy * .38f, -89.5f, 89.5f);
                cameraDirty = dirty = true;
                return;
            case Gesture.Canvas:
                var ui = Stage.Current["ui"]!;
                ui["x"] = Math.Clamp(startValue.X + Snap(dx / view.Width * 100, 1), -1e6f, 1e6f);
                ui["y"] = Math.Clamp(startValue.Y + Snap(dy / view.Height * 100, 1), -1e6f, 1e6f);
                dirty = true;
                return;
        }
        Vector3 value = startValue;
        if (pressedHandle is AxisHandle handle)
        {
            if (tool == 1)
            {
                var current = RotationVector(mouse, handle.Normal);
                float amount = startRotation == Vector3.Zero || current == Vector3.Zero ? dx - dy :
                    MathF.Atan2(Vector3.Dot(handle.Normal, Vector3.Cross(startRotation, current)), Vector3.Dot(startRotation, current)) * 180 / MathF.PI;
                value[handle.Axis] += Snap(amount, 15);
            }
            else
            {
                var d = Difference(handle.End, handle.Start);
                float offset = Dot(new PointF(dx, dy), d) / Math.Max(1, Dot(d, d));
                value[handle.Axis] += tool == 0 ? Snap(offset * handle.Units, .25f) : Snap(offset, .1f);
            }
        }
        else if (tool == 0)
        {
            var offset = renderer.WorldPoint(mouse.X, mouse.Y, objectCenter) - renderer.WorldPoint(startMouse.X, startMouse.Y, objectCenter);
            var delta = Vector3.TransformNormal(offset, inverseParent);
            value += new Vector3(Snap(delta.X, .25f), Snap(delta.Y, .25f), Snap(delta.Z, .25f));
        }
        else if (tool == 1) value[flatView ? 2 : 1] += Snap(dx - dy, 15);
        else value *= 1 + Snap((dx - dy) / 145, .1f);
        if (!(Math.Abs(value.X) <= 1e6f && Math.Abs(value.Y) <= 1e6f && Math.Abs(value.Z) <= 1e6f)) return;
        Stage.Current[transformKey] = PrefabStageModel.Vec(value);
        status.Text = $"{tools[tool].Text}     X   {value.X:0.###}      Y   {value.Y:0.###}      Z   {value.Z:0.###}       •       Esc cancela";
        dirty = true;
    }
    void EndGesture(Point p)
    {
        if (gesture == Gesture.None) return;
        MoveGesture(p);
        if (gesture is Gesture.Transform or Gesture.Canvas && previous != null)
        {
            var obj = Stage.Current;
            var next = obj[transformKey]!.DeepClone();
            obj[transformKey] = previous;
            previous = null;
            string key = transformKey;
            bool changed = p != startMouse && !JsonNode.DeepEquals(next, obj[key]);
            FinishGesture();
            if (changed) Run(() => Stage.Edit(e => e[key] = next), true, false, true);
        }
        else FinishGesture();
    }
    void CancelGesture()
    {
        if (gesture == Gesture.None) return;
        if (previous != null) { Stage.Current[transformKey] = previous; previous = null; }
        if (gesture is Gesture.Pan or Gesture.Orbit)
        {
            centerPoint = startCenter; yaw = startYaw; pitch = startPitch; cameraDirty = true;
        }
        FinishGesture();
    }
    void FinishGesture()
    {
        if (gesture is Gesture.Transform or Gesture.Canvas) renderCopy = null;
        gesture = Gesture.None;
        pressedHandle = null;
        view.Capture = false; view.Cursor = Cursors.Default;
        dirty = true; Message();
    }
}

