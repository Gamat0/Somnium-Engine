// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

// O quadro da prévia usa o mesmo dispositivo D3D12, layout de vértices,
// material e shader que uma cena. Só reenvia a malha ao alterar o relevo.
internal sealed partial class LandscapePreview : Panel
{
    readonly LandscapeData data;
    readonly bool warp;
    GraphicsDevice? device;
    string? failure;
    Point mouse;
    float yaw = -.68f, pitch = .55f, distance = 1;
    bool dirty = true;

    public LandscapePreview(LandscapeData data, bool warp)
    {
        this.data = data;
        this.warp = warp;
        SetStyle(ControlStyles.Opaque | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
        MouseDown += (_, e) =>
        {
            mouse = e.Location;
            if (brush != null && e.Button is MouseButtons.Left or MouseButtons.Right)
            {
                if (FindCell(e.Location) is not Point p) return;
                var tool = brush();
                if (e.Button == MouseButtons.Right)
                    tool = tool == LandscapeTool.Layer ? LandscapeTool.ClearLayer :
                        tool is LandscapeTool.Hole or LandscapeTool.Seal ? LandscapeTool.Seal : LandscapeTool.Lower;
                else if (ModifierKeys.HasFlag(Keys.Alt)) tool = LandscapeTool.Level;
                else if (ModifierKeys.HasFlag(Keys.Shift)) tool = LandscapeTool.Smooth;
                data.Begin(tool, p);
                cursorPoint = p;
                painting = Capture = data.InStroke;
                edited?.Invoke();
                return;
            }
            Capture = true;
        };
        MouseMove += (_, e) =>
        {
            if (brush != null && (painting || !Capture))
            {
                var p = FindCell(e.Location);
                if (p == cursorPoint) return;
                cursorPoint = p;
                if (painting && p.HasValue) { data.Continue(p.Value); edited?.Invoke(); }
                Invalidate();
                return;
            }
            if (!Capture || e.Button == MouseButtons.None) return;
            yaw -= (e.X - mouse.X) * .016f;
            pitch = Math.Clamp(pitch + (e.Y - mouse.Y) * .012f, .06f, 1.52f);
            mouse = e.Location; Invalidate();
        };
        MouseUp += (_, e) =>
        {
            if (painting)
            {
                painting = false;
                data.End(FindCell(e.Location) ?? cursorPoint ?? new Point(-1, -1));
                edited?.Invoke();
            }
            Capture = false;
        };
        MouseCaptureChanged += (_, _) =>
        {
            if (!painting || Capture) return;
            painting = false;
            data.Cancel();
            edited?.Invoke();
        };
        MouseLeave += (_, _) => { if (!Capture) { cursorPoint = null; Invalidate(); } };
        MouseWheel += (_, e) => { distance = Math.Clamp(distance * MathF.Pow(.88f, e.Delta / 120f), .4f, 3); Invalidate(); };
        DoubleClick += (_, _) => { if (brush == null) Fit(); };
    }

    public void UpdateMesh() { dirty = true; Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width < 2 || Height < 2) return;
        if (failure == null)
        {
            try { Render(); return; }
            catch (Exception error) when (error is GraphicsException or DllNotFoundException or EntryPointNotFoundException)
            {
                failure = "Prévia indisponível   •   " + error.Message;
            }
        }
        e.Graphics.Clear(Hex("#242424"));
        PaintText(e.Graphics, failure, ClientRectangle, 12, Ink, false, TextFormatFlags.WordBreak);
    }

    public void Render()
    {
        device ??= new GraphicsDevice(Handle, Width, Height, Path.Combine(Root, "Shaders"), warp);
        device.Resize(Width, Height);
        if (dirty)
        {
            if (!data.Surface.Empty)
                device.Mesh(1, Geometry.Terrain(data.Detail, data.Seed, data.Height,
                    SceneData.Rgb(data.Bottom), SceneData.Rgb(data.Top), data.Elevation, data.Surface));
            dirty = false;
        }
        float min = data.Elevation.Min() * data.Height * data.Scale.Y;
        float max = data.Elevation.Max() * data.Height * data.Scale.Y;
        float span = Math.Max(.001f, Math.Max(MathF.Abs(max - min), Math.Max(data.Scale.X, data.Scale.Z)));
        var size = Vector3.Max(data.Scale / span, new Vector3(.0001f));
        var eye = new Vector3(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch)) * 3;
        float h = 1.42f * distance * MathF.Max(1, (float)Height / Width);
        var frame = new FrameData
        {
            ViewProjection = Matrix4x4.CreateLookAt(eye, Vector3.Zero, Vector3.UnitY)
                * Matrix4x4.CreateOrthographic(h * Width / Height, h, .01f, 100),
            EyeTime = new(eye, 0),
            BackgroundFog = new(.018f, .021f, .023f, 0),
            SkyPower = new(.77f, .86f, 1.0f, 1),
            Ground = new(.53f, .45f, .37f, 0),
            SunDirection = new(Vector3.Normalize(new Vector3(-1, 1, -.7f)), 0),
            SunPower = new(1, .95f, .85f, 2.15f)
        };
        var world = Matrix4x4.CreateScale(size) * Matrix4x4.CreateTranslation(0, -(min + max) / (2 * span), 0);
        transform = world * frame.ViewProjection;
        var draws = new List<DrawData>(2);
        if (!data.Surface.Empty) draws.Add(new DrawData(1, world) { Flags = DrawFlags.CullBack });
        if (cursorPoint is { } p && brush != null)
        {
            device.Mesh(2, BrushOutline(p));
            draws.Add(new DrawData(2, world) { Flags = DrawFlags.Unlit });
        }
        device.Render(frame, draws.ToArray(), false);
    }

    internal Bitmap Snapshot()
    {
        Render();
        return device!.Capture();
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        device?.Dispose();
        device = null;
        dirty = true;
        base.OnHandleDestroyed(e);
    }
}
