// SPDX-License-Identifier: MIT
using System.Numerics;
using static System.Numerics.Vector3;

namespace Somnium.Windows;

internal sealed class ScatterSlider : Control
{
    float value;
    readonly decimal low, high;
    readonly bool logarithmic;
    internal event Action<decimal>? Adjusted;

    public ScatterSlider(string name, decimal minimum, decimal maximum, bool log)
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Selectable, true);
        low = minimum; high = maximum; logarithmic = log;
        Cursor = Cursors.Hand; TabStop = true;
        Size = new(103, 24);
        AccessibleRole = AccessibleRole.Slider; AccessibleName = name;
        Tips.SetToolTip(this, name);
    }
    internal void Display(decimal number)
    {
        value = logarithmic ? MathF.Log((float)(number / low)) / MathF.Log((float)(high / low))
            : (float)((number - low) / (high - low));
        Invalidate();
    }
    void Slide(float amount)
    {
        amount = Math.Clamp(amount, 0, 1);
        var next = logarithmic ? low * (decimal)MathF.Pow((float)(high / low), amount) : low + (high - low) * (decimal)amount;
        Adjusted?.Invoke(Math.Clamp(next, low, high));
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        Capture = true; Focus();
        Slide((e.X - 6f) / (Width - 12));
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (Capture && e.Button == MouseButtons.Left) Slide((e.X - 6f) / (Width - 12));
    }
    protected override void OnMouseUp(MouseEventArgs e) { Capture = false; base.OnMouseUp(e); }
    protected override bool IsInputKey(Keys key) => key is Keys.Left or Keys.Right || base.IsInputKey(key);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Left or Keys.Right)
        {
            Slide(value + (e.KeyCode == Keys.Left ? -1 : 1) / (float)(logarithmic ? 100 : high - low));
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        float x = 6 + (Width - 12) * value;
        using var track = new SolidBrush(Hex("#212121"));
        using var tint = new SolidBrush(Focused || Capture ? Hex("#77c4ff") : Hex("#5389bc"));
        g.FillRectangle(track, 6, 10, Width - 12, 4);
        g.FillRectangle(tint, 6, 10, x - 6, 4);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.FillEllipse(track, x - 6, 6, 12, 12);
        g.FillEllipse(Brushes.Gainsboro, x - 5, 7, 10, 10);
    }
}

// Miniatura de uma única cópia visual, com luz própria e sem comportamentos.
internal sealed class ScatterPreview : Panel
{
    readonly bool warp;
    readonly JsonObject project;
    readonly ScatterDocument doc;
    SceneRenderer? renderer;
    JsonObject? scene;
    int source = -1;
    float yaw = .55f, pitch = .42f;
    Point last;
    string issue = "";
    public ScatterPreview(JsonObject project, ScatterDocument document, bool warp)
    {
        this.project = project; doc = document; this.warp = warp;
        SetStyle(ControlStyles.Opaque | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.ResizeRedraw, true);
        BackColor = Hex("#28292a");
        Size = new(88, 88);
        Cursor = Cursors.SizeAll;
        MouseDown += (_, e) => { last = e.Location; Capture = true; };
        MouseMove += (_, e) =>
        {
            if (!Capture || e.Button == MouseButtons.None) return;
            yaw -= (e.X - last.X) * .025f;
            pitch = Math.Clamp(pitch + (e.Y - last.Y) * .025f, -1.55f, 1.55f);
            last = e.Location;
            Invalidate();
        };
        MouseUp += (_, _) => Capture = false;
        DoubleClick += (_, _) => { yaw = .55f; pitch = .42f; Invalidate(); };
        Tips.SetToolTip(this, "Arraste para examinar a origem. Duplo clique para restaurar.");
    }

    internal void Choose(int index)
    {
        if (source == index) return;
        source = index;
        yaw = .55f; pitch = .42f;
        issue = ""; scene = null;
        try
        {
            var template = doc.Template(index);
            float factor = 1 / template.Extent.Radius;
            var pose = template.Pose(new("", Zero, UnitY), new(index, "", Ground: false), factor, 0);
            JsonArray V(Vector3 v) => new(v.X, v.Y, v.Z);
            var item = new JsonObject
            {
                ["id"] = "amostra",
                ["mesh"] = template.Source.Mesh.DeepClone(),
                ["position"] = V(-template.Extent.Center * factor),
                ["scale"] = V(pose.Scale),
                ["rotation"] = V(pose.Rotation)
            };
            var light = new JsonObject
            {
                ["id"] = "luz",
                ["position"] = new JsonArray(2, 5, 3),
                ["light"] = new JsonObject { ["type"] = "sun", ["color"] = "#fff1df", ["power"] = 2.6f }
            };
            scene = new JsonObject
            {
                ["background"] = "#28292a",
                ["ambient"] = "#e9f1ff",
                ["power"] = 1.15f,
                ["entities"] = new JsonArray(item, light)
            };
            renderer?.ClearResources();
        }
        catch (InvalidDataException ex) { issue = ex.Message; }
        Invalidate();
    }

    internal Bitmap Snapshot() { Render(); return renderer!.Capture(); }
    void Render()
    {
        renderer ??= new SceneRenderer(Handle, Width, Height, Path.Combine(Root, "Shaders"), warp) { ShowEffects = false };
        var eye = 3 * new Vector3(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch));
        var lens = new JsonObject
        {
            ["position"] = new JsonArray(eye.X, eye.Y, eye.Z),
            ["rotation"] = new JsonArray(-pitch * 180 / MathF.PI, yaw * 180 / MathF.PI, 0),
            ["camera"] = new JsonObject { ["projection"] = "orthographic", ["size"] = 2.05f }
        };
        renderer.Render(project, scene!, 0, null, lens);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        if (scene != null && issue == "")
        {
            try { Render(); return; }
            catch (Exception ex) when (ex is GraphicsException or InvalidDataException or DllNotFoundException)
            { issue = ex.Message; }
        }
        e.Graphics.Clear(BackColor);
        if (issue != "") PaintText(e.Graphics, "Sem prévia", ClientRectangle, 12, Warn);
    }
    protected override void OnHandleDestroyed(EventArgs e)
    {
        renderer?.Dispose(); renderer = null;
        base.OnHandleDestroyed(e);
    }
}
