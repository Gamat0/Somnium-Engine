// SPDX-License-Identifier: MIT
using System.Numerics;
using static System.Numerics.Vector3;

namespace Somnium.Windows;

internal enum ScatterTool { Paint, Erase, Pan, SampleSource, SampleSurface }

internal sealed partial class ScatterViewport : Panel
{
    enum Gesture { None, Brush, Orbit, Pan }
    readonly JsonObject project;
    readonly ScatterDocument doc;
    readonly bool warp;
    readonly ModelingCamera camera = new() { Yaw = .60f, Pitch = .76f };
    SceneRenderer? gpu;
    JsonObject? lens;
    Bitmap? overlay;
    ScatterHit? hover;
    Point origin, last;
    Vector3 anchor;
    float yaw, pitch;
    bool dirty = true, cameraChanged = true, shift;
    Gesture gesture;
    string warning = "", failure = "", transient = "";
    internal ScatterBrush Brush;
    internal ScatterTool Tool;
    internal bool Grid, Clean;
    internal SceneShading Shading;
    internal event Action? Changed;
    internal event Action<float>? ChangeRadius;
    internal event Action<int, bool>? Sampled;
    internal bool Ready => gpu != null && failure.Length == 0;
    internal bool InGesture => gesture != Gesture.None;
    internal bool Sampling => Tool is ScatterTool.SampleSource or ScatterTool.SampleSurface;
    internal bool Orthographic => camera.Ortho;
    internal bool Erasing => doc.Busy ? doc.Erasing : Tool == ScatterTool.Erase || shift;
    internal int Batches => gpu?.ColorBatches ?? 0;
    internal int Triangles => gpu?.TriangleCount ?? 0;
    internal string Status
    {
        get
        {
            if (failure != "") return failure;
            if (transient != "") return transient;
            if (doc.Notice != "") return doc.Notice;
            if (warning != "") return warning;
            if (Clean) return "Prévia   •   Pressione P para recuperar as ferramentas.";
            if (Sampling) return "Clique na malha desejada. Esc para sair do conta-gotas.";
            if (hover is { } h)
                return $"{doc.Preview.Item("entities", h.Surface).S("name")}     •     X  {h.Point.X:F2}    Y  {h.Point.Y:F2}    Z  {h.Point.Z:F2}     •     Inclinação  {h.Slope:F1}°";
            return "Pinte sobre a superfície escolhida. A borracha afeta apenas o grupo em edição.";
        }
    }

    public ScatterViewport(JsonObject project, ScatterDocument document, bool warp)
    {
        this.project = project; doc = document; this.warp = warp;
        Brush = doc.Default;
        SetStyle(ControlStyles.Opaque | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        BackColor = Hex("#303234"); TabStop = true;
        Cursor = Cursors.Cross;
    }

    internal void RefreshView()
    {
        doc.DismissNotice();
        hover = null;
        transient = "";
        shift = false;
        if (gpu != null) gpu.SelectedId = null;
        Cursor = Tool == ScatterTool.Pan ? Cursors.SizeAll : Clean ? Cursors.Default : Cursors.Cross;
        Redraw();
    }

    void Redraw(bool updateCamera = false)
    {
        cameraChanged |= updateCamera;
        dirty = true;
        Changed?.Invoke();
        Invalidate();
    }

    void Prepare()
    {
        if (!cameraChanged || gpu == null) return;
        var bounds = doc.World.Bounds(Brush.Target);
        camera.Distance = Math.Clamp(camera.Distance, .14f, 4400);
        camera.Prepare(ClientSize, bounds.Center, bounds.Radius);
        var eye = camera.Ortho ? camera.Target + camera.Facing *
            Math.Clamp(Distance(camera.Eye, camera.Target), .2f, 4400) : camera.Eye;
        doc.Observer = new(eye, camera.Facing, camera.Ortho);
        lens = new JsonObject
        {
            ["position"] = new JsonArray(eye.X, eye.Y, eye.Z),
            ["rotation"] = new JsonArray(-camera.Pitch * 180 / MathF.PI, camera.Yaw * 180 / MathF.PI, 0),
            ["camera"] = new JsonObject
            {
                ["projection"] = camera.Ortho ? "orthographic" : "perspective",
                ["size"] = camera.Distance * 2 * MathF.Tan(21 * MathF.PI / 180),
                ["fov"] = 42
            }
        };
        gpu.PrepareView(project, doc.Preview, lens);
        cameraChanged = false;
    }

    internal void Frame(bool all)
    {
        if (!Ready) return;
        var box = doc.World.Bounds(all ? "" : Brush.Target);
        camera.Target = box.Center;
        camera.Prepare(ClientSize, box.Center, box.Radius);
        // Use os oito cantos projetados para enquadrar também lajes longas.
        float tangent = MathF.Tan(21 * MathF.PI / 180);
        float tx = tangent * Math.Max(1, Width - 104) / Math.Max(1, Height);
        float ty = tangent * Math.Max(1, Height - 100) / Math.Max(1, Height);
        // As faces próximas da câmera ocupam mais pixels. Calcule o centro
        // admissível do frustum em cada eixo, além da distância necessária.
        var low = new Vector2(float.PositiveInfinity);
        var high = new Vector2(float.NegativeInfinity);
        for (int k = 0; k < 8; ++k)
        {
            var p = box.Corner(k) - box.Center;
            float near = camera.Ortho ? 0 : Dot(p, camera.Facing);
            var point = new Vector2(Dot(p, camera.Right), Dot(p, camera.Up));
            var margin = new Vector2(tx, ty) * near;
            low = Vector2.Min(low, point - margin);
            high = Vector2.Max(high, point + margin);
        }
        var center = (low + high) * .5f;
        var radius = (high - low) * .5f;
        camera.Target += center.X * camera.Right + center.Y * camera.Up;
        camera.Distance = Math.Max(radius.X / tx, radius.Y / ty) * 1.02f;
        hover = null;
        Redraw(true);
    }
    internal void Align(int axis, bool reverse = false)
    {
        if (axis < 0) camera.Ortho = !camera.Ortho;
        else camera.Align(axis, reverse);
        hover = null;
        Redraw(true);
    }
    internal void Perspective()
    {
        camera.Ortho = false; camera.Pitch = .76f; camera.Yaw = .60f;
        Frame(false);
    }

    internal PointF? Project(Vector3 position)
    {
        Prepare();
        if (gpu?.ScreenPoint(position) is not { } p || !(Math.Abs(p.X) < 100000 && Math.Abs(p.Y) < 100000)) return null;
        return p;
    }

    internal ScatterHit? Hit(Point p)
    {
        if (!Ready || !ClientRectangle.Contains(p)) return null;
        Prepare();
        var hit = doc.World.Trace(gpu!.ScatterRayAt(p), Brush.Target, camera.Ortho ? 5000 : float.PositiveInfinity);
        return hit is { } h && Project(h.Point) != null ? h : null;
    }

    void Sample(Point p, bool surface)
    {
        if (!ClientRectangle.Contains(p)) return;
        int index = -1;
        if (surface)
        {
            Prepare();
            if (doc.World.Trace(gpu!.ScatterRayAt(p), "") is { } hit)
                index = Array.FindIndex(doc.Library.Targets, t => t.Id == hit.Surface);
        }
        else
        {
            if (dirty || cameraChanged) Render();
            string? id = gpu!.Pick(p.X, p.Y);
            if (id != null)
                index = doc.Marks.FirstOrDefault(m => m.Entity.S("id") == id)?.Source
                    ?? Array.FindIndex(doc.Library.Sources, s => s.Id == id);
        }
        if (index >= 0) Sampled?.Invoke(index, surface);
        else
        {
            transient = surface ? "Escolha um terreno ou outra malha estática." : "Escolha uma cópia ou uma malha 3D estática.";
            Redraw();
        }
    }

    internal void Begin(Point point, MouseButtons button, Keys keys)
    {
        if (!Ready || InGesture) return;
        Focus();
        origin = last = point; anchor = camera.Target; yaw = camera.Yaw; pitch = camera.Pitch;
        transient = "";
        shift = (keys & Keys.Shift) != 0;
        if (button == MouseButtons.Right || button == MouseButtons.Left && (Clean || (keys & Keys.Alt) != 0))
            gesture = Gesture.Orbit;
        else if (button == MouseButtons.Left && (Sampling || (keys & Keys.Control) != 0) && WidgetHit(point) == -2)
        {
            Sample(point, Sampling ? Tool == ScatterTool.SampleSurface : shift);
            return;
        }
        else if (button == MouseButtons.Middle || button == MouseButtons.Left && Tool == ScatterTool.Pan)
            gesture = Gesture.Pan;
        else if (button == MouseButtons.Left)
        {
            int widget = WidgetHit(point);
            if (widget != -2) { Align(widget, (keys & Keys.Control) != 0); return; }
            hover = Hit(point);
            try { doc.Begin(Brush, Erasing, hover); }
            catch (InvalidDataException ex) { transient = ex.Message; Redraw(); return; }
            gesture = Gesture.Brush;
        }
        if (!InGesture) return;
        if (gesture != Gesture.Brush) { hover = null; Cursor = Cursors.SizeAll; }
        Capture = true;
        Redraw();
    }

    internal void Motion(Point p, Keys keys)
    {
        if (!Ready) return;
        last = p;
        var delta = new Vector2(p.X - origin.X, p.Y - origin.Y);
        switch (gesture)
        {
            case Gesture.Orbit:
                camera.Yaw = yaw - delta.X * .008f;
                camera.Pitch = Math.Clamp(pitch + delta.Y * .008f, -1.567f, 1.567f);
                Redraw(true);
                return;
            case Gesture.Pan:
                camera.Target = anchor + camera.Pan(delta);
                Redraw(true);
                return;
            case Gesture.Brush:
                hover = Hit(p);
                doc.Trace(hover);
                Redraw();
                return;
        }
        shift = (keys & Keys.Shift) != 0;
        if (Clean || Tool == ScatterTool.Pan) return;
        doc.DismissNotice();
        if (Sampling)
        {
            Prepare();
            var picked = doc.World.Trace(gpu!.ScatterRayAt(p), "");
            gpu.SelectedId = picked is { } item && (Tool == ScatterTool.SampleSurface ||
                doc.Library.Sources.Any(s => s.Id == item.Surface)) ? item.Surface : null;
            hover = null;
            Redraw();
            return;
        }
        hover = WidgetHit(p) == -2 ? Hit(p) : null;
        Cursor = WidgetHit(p) == -2 ? Cursors.Cross : Cursors.Hand;
        Redraw();
    }

    internal void Finish(Point point, Keys keys, bool cancel = false)
    {
        if (!InGesture) return;
        if (!cancel && point != last) Motion(point, keys);
        if (gesture == Gesture.Brush) doc.End(cancel);
        else if (cancel)
        {
            camera.Target = anchor; camera.Pitch = pitch; camera.Yaw = yaw;
            cameraChanged = true;
        }
        gesture = Gesture.None;
        Capture = false;
        shift = (keys & Keys.Shift) != 0;
        Cursor = Tool == ScatterTool.Pan ? Cursors.SizeAll : Clean ? Cursors.Default : Cursors.Cross;
        Redraw();
    }
    internal void CancelGesture() => Finish(last, Keys.None, true);

    internal void Wheel(Point p, int delta, Keys keys)
    {
        if (!Ready || InGesture) return;
        if ((keys & Keys.Control) != 0)
        {
            ChangeRadius?.Invoke(MathF.Pow(1.15f, delta / 120f));
            Motion(p, keys);
            return;
        }
        Prepare();
        camera.Zoom(p, delta);
        hover = null;
        Redraw(true);
    }

    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Begin(e.Location, e.Button, ModifierKeys); }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Motion(e.Location, ModifierKeys); }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); Finish(e.Location, ModifierKeys); }
    protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); Wheel(e.Location, e.Delta, ModifierKeys); }
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!Capture && InGesture && Control.MouseButtons == MouseButtons.None) CancelGesture();
    }
    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (!InGesture)
        {
            if (gpu != null) gpu.SelectedId = null;
            hover = null; shift = false; Redraw();
        }
    }
    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        dirty = cameraChanged = true;
        hover = null;
    }
    protected override void OnHandleDestroyed(EventArgs e)
    {
        gpu?.Dispose(); gpu = null;
        overlay?.Dispose(); overlay = null;
        dirty = cameraChanged = true;
        base.OnHandleDestroyed(e);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width < 2 || Height < 2) return;
        if (failure == "")
        {
            try { Render(); return; }
            catch (Exception ex) when (ex is InvalidOperationException or InvalidDataException or DllNotFoundException or
                EntryPointNotFoundException or FormatException or ArgumentException or OverflowException or JsonException)
            {
                failure = "Prévia indisponível   •   " + ex.Message;
                Changed?.Invoke();
            }
        }
        e.Graphics.Clear(BackColor);
        PaintText(e.Graphics, failure, ClientRectangle, 13, Ink, false, TextFormatFlags.WordBreak);
    }

    internal Bitmap Snapshot() { Render(); return gpu!.Capture(); }
    void Render()
    {
        if (gpu == null)
        {
            gpu = new SceneRenderer(Handle, Width, Height, Path.Combine(Root, "Shaders"), warp)
            { LayerMaskOverride = doc.Library.Mask, ShowEffects = false };
            gpu.Hidden.UnionWith(doc.Library.Hidden);
            gpu.Warning += message => warning = message;
            gpu.Render(project, doc.Preview, 0);
            doc.Attach(gpu.ReadScatterWorld(doc.Library.Originals));
            Frame(false);
        }
        if (gpu.Width != Width || gpu.Height != Height) { gpu.Resize(Width, Height); cameraChanged = dirty = true; }
        Prepare();
        if (dirty)
        {
            overlay?.Dispose();
            overlay = Clean ? null : DrawOverlay();
            dirty = false;
        }
        gpu.ShowGrid = Grid && !Clean;
        gpu.Shading = Clean ? SceneShading.Shaded : Shading;
        gpu.Render(project, doc.Preview, 0, overlay, lens);
        Changed?.Invoke();
    }
}
