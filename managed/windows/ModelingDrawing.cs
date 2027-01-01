// SPDX-License-Identifier: MIT
using System.Numerics;
using static System.Numerics.Vector3;
using static Somnium.Windows.ModelingDepth;

namespace Somnium.Windows;

internal sealed partial class ModelingViewport
{
    static readonly Color[] AxisColors = [Hex("#ef5653"), Hex("#8acd4f"), Hex("#559bf6")];
    static readonly Color SelectColor = Hex("#ffb041"), Hot = Hex("#ffe977");
    static readonly string[] ModeText = ["Objeto", "Vértice", "Aresta", "Face"];
    GraphicsDevice? device;
    ModelingMesh? uploaded;
    string? failure;

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        overlayDirty = true;
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        device?.Dispose();
        device = null;
        uploaded = null;
        overlayDirty = true;
        base.OnHandleDestroyed(e);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width < 2 || Height < 2) return;
        if (failure == null)
        {
            try { Render(); return; }
            catch (Exception ex) when (ex is GraphicsException or DllNotFoundException or EntryPointNotFoundException)
            {
                failure = "Prévia indisponível   •   " + ex.Message;
            }
        }
        e.Graphics.Clear(BackColor);
        PaintText(e.Graphics, failure, ClientRectangle, 13, Ink, false, TextFormatFlags.WordBreak);
    }

    internal Bitmap Snapshot() { Render(); return device!.Capture(); }

    void Render()
    {
        Prepare();
        if (device == null)
        {
            device = new(Handle, Width, Height, Path.Combine(Root, "Shaders"), warp);
            device.Mesh(2, Geometry.Shape("overlay"));
        }
        device.Resize(Width, Height);
        if (uploaded != State.Mesh)
        {
            device.Mesh(1, State.Mesh.MakeGeometry());
            uploaded = State.Mesh;
            overlayDirty = true;
        }
        var frame = new FrameData
        {
            ViewProjection = Camera.ViewProjection,
            EyeTime = new(Camera.Eye, 0),
            BackgroundFog = new(.038f, .041f, .045f, 0),
            SkyPower = new(1.48f, 1.55f, 1.68f, 1),
            Ground = new(.68f, .65f, .61f, 0),
            SunDirection = new(Normalize(-UnitX + 2 * UnitY + 1.3f * UnitZ), 0),
            SunPower = new(1, .955f, .89f, 2.65f)
        };
        Span<DrawData> draws = stackalloc DrawData[3];
        int count = 0;
        if (Grid && !Clean)
        {
            float grid = Math.Max(Step, .001f);
            while (grid * 48 < Camera.Distance) grid *= 10;
            draws[count++] = new(2, Camera.Basis)
            {
                Flags = DrawFlags.Overlay | DrawFlags.Backdrop | DrawFlags.Grid,
                Surface = new(Camera.Extent, Camera.Ortho ? 1 : 0, Math.Abs(Camera.Facing.Z) > .999f ? 1 : 0),
                VelocityGravity = new(grid, 0, 0, 0)
            };
        }
        draws[count++] = new(1, Matrix4x4.Identity) { Flags = Display, Surface = new(.72f, 0, 0, 0) };
        if (!Clean)
        {
            if (overlayDirty)
            {
                using var image = Overlay();
                device.Texture(1, image);
                overlayDirty = false;
            }
            draws[count++] = new(2, Matrix4x4.Identity)
            { Texture = 1, Flags = DrawFlags.Overlay | DrawFlags.Unlit | DrawFlags.Alpha };
        }
        device.Render(frame, draws[..count], false);
    }

    Bitmap Overlay()
    {
        var image = new Bitmap(Width, Height, PixelFormat.Format32bppArgb);
        if (Tool != ModelingTool.Paint) Depth.Highlight(image, State, hoverId);
        using var g = Graphics.FromImage(image);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        DrawEdges(g);
        if (State.Mode == ModelingMode.Vertex) DrawPoints(g);
        if (Normals) DrawNormals(g);
        DrawHandles(g);
        DrawNavigation(g);
        var mesh = State.Mesh;
        string mode = ModeText[(int)State.Mode];
        string count = State.Selected.Count.ToString(CultureInfo.InvariantCulture);
        Badge(g, $"{mode}   {count} / {State.Count}", 14, 13, true);
        Badge(g, $"{mesh.Points.Length} vértices     {mesh.Edges.Length} arestas     {mesh.Faces.Length} faces", 14, 42);
        if (gesture == Gesture.Box)
        {
            var region = SelectionBox(origin, last);
            using var blue = new SolidBrush(Color.FromArgb(40, 78, 167, 239));
            using var border = new Pen(Hex("#8acaff"));
            g.FillRectangle(blue, region);
            g.DrawRectangle(border, region);
        }
        if (value != "") Badge(g, value, 14, Height - 40, true);
        else if (Width > 500) Badge(g, "Direito  Orbitar       Meio  Pan       Roda  Zoom       F  Focar       Espaço  Prévia", 14, Height - 40);
        return image;
    }

    static Color InkBox => Color.FromArgb(187, 27, 28, 31);
    static PointF P(Vector2 p) => new(p.X, p.Y);
    static void Badge(Graphics g, string text, int x, int y, bool strong = false)
    {
        var font = Face(12, strong);
        var w = g.MeasureString(text, font).Width;
        Round(g, InkBox, new(x, y, w + 17, 24), 4);
        using var color = new SolidBrush(strong ? Hex("#f0f0f0") : Hex("#c5c7ca"));
        g.DrawString(text, font, color, x + 8, y + 4);
    }

    void DrawEdges(Graphics g)
    {
        var mesh = State.Mesh;
        using var basePen = new Pen(Color.FromArgb(185, 28, 32, 36), 1.1f);
        using var rear = new Pen(Color.FromArgb(130, 208, 220, 232), 1) { DashStyle = DashStyle.Dash };
        using var yellow = new Pen(SelectColor, 2.2f);
        using var pale = new Pen(Hot, 2.1f);
        var list = new List<(int Index, Pen Style)>();
        for (int i = 0; i < mesh.Edges.Length; i++)
        {
            var edge = mesh.Edges[i];
            bool selected = State.Mode switch
            {
                ModelingMode.Edge => State.Selected.Contains(i),
                ModelingMode.Face => mesh.Incidence[edge].Any(State.Selected.Contains),
                _ => false
            };
            bool hovered = State.Mode switch
            {
                ModelingMode.Edge => hoverId == i,
                ModelingMode.Face => hoverId >= 0 && mesh.Incidence[edge].Contains(hoverId),
                _ => false
            };
            if (hovered || selected) list.Add((i, hovered ? pale : yellow));
            else if (Wire || State.Mode is ModelingMode.Edge or ModelingMode.Vertex) Edge(edge, basePen);
        }
        foreach (var (i, style) in list) Edge(mesh.Edges[i], style);

        void Edge(ModelingEdge edge, Pen style)
        {
            var a = Depth.Projected[edge.A]; var b = Depth.Projected[edge.B];
            if (a.Z < 0 || b.Z < 0 || Math.Max(a.X, b.X) < 0 || Math.Max(a.Y, b.Y) < 0 ||
                Math.Min(a.X, b.X) >= Width || Math.Min(a.Y, b.Y) >= Height) return;
            float span = Vector2.Distance(XY(a), XY(b));
            int steps = (int)Math.Clamp(MathF.Ceiling(span / 3), 1, 1024);
            int first = 0, previous = -1;
            for (int k = 0; k <= steps; k++)
            {
                var p = Vector3.Lerp(a, b, (k + .5f) / steps);
                int use = k == steps ? -1 : Depth.Visible(p, false) ? 1 : Through && Depth.Visible(p, true) ? 2 : -1;
                if (previous == use) continue;
                if (previous != -1)
                {
                    var start = P(XY(Vector3.Lerp(a, b, first / (float)steps)));
                    var stop = P(XY(Vector3.Lerp(a, b, k / (float)steps)));
                    if (Math.Abs(start.X) < 1e6f && Math.Abs(start.Y) < 1e6f && Math.Abs(stop.X) < 1e6f && Math.Abs(stop.Y) < 1e6f)
                        g.DrawLine(previous == 2 && style == basePen ? rear : style, start, stop);
                }
                previous = use; first = k;
            }
        }
    }

    void DrawPoints(Graphics g)
    {
        using var light = new SolidBrush(Hex("#d6dce3"));
        using var yellow = new SolidBrush(SelectColor);
        for (int i = 0; i < Depth.Projected.Length; i++)
        {
            var p = Depth.Projected[i];
            if (!Depth.Visible(p, Through)) continue;
            bool selected = State.Selected.Contains(i);
            float d = hoverId == i ? 11 : selected ? 9 : 6;
            float x = p.X - d / 2, y = p.Y - d / 2;
            g.FillEllipse(Brushes.Black, x - 1, y - 1, d + 2, d + 2);
            g.FillEllipse(hoverId == i ? Brushes.LightYellow : selected ? yellow : light, x, y, d, d);
        }
    }

    void DrawNormals(Graphics g)
    {
        using var pen = new Pen(Hex("#42dcee"), 1.5f) { EndCap = LineCap.ArrowAnchor };
        var mesh = State.Mesh;
        for (int f = 0; f < mesh.Faces.Length; f++)
        {
            var current = mesh.FaceCenter(f);
            var point = Camera.Screen(current);
            if (!Depth.Visible(point, Through)) continue;
            var p = XY(point);
            g.DrawLine(pen, P(p), P(p + Camera.Pixels(mesh.Normals[f]) * 28));
        }
    }

    Vector2 Widget => new(Width - 73, 69);
    Vector2 WidgetPoint(int id) => Widget + Camera.Pixels(Axes[id % 3]) * (id < 3 ? 41 : -41);
    int ViewAt(Point point)
    {
        var p = V(point);
        if (Vector2.Distance(p, Widget) < 12 || Math.Abs(p.X - Widget.X) < 35 &&
            p.Y > Widget.Y + 55 && p.Y < Widget.Y + 81) return 6;
        for (int k = 0; k < 6; k++) if (Vector2.Distance(WidgetPoint(k), p) < 12) return k;
        return -1;
    }

    void DrawNavigation(Graphics g)
    {
        var c = Widget;
        using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        for (int i = 5; i >= 0; i--)
        {
            var p = WidgetPoint(i);
            if (Vector2.Distance(c, p) < 10) continue;
            Color color = hoverView == i ? Hot : i < 3 ? AxisColors[i] : Hex("#9ea3a9");
            using var pen = new Pen(color, i >= 3 ? 1 : 2);
            g.DrawLine(pen, P(c), P(p));
            if (i >= 3)
            {
                g.FillEllipse(Brushes.DimGray, p.X - 5, p.Y - 5, 10, 10);
                g.DrawEllipse(pen, p.X - 5, p.Y - 5, 10, 10);
                continue;
            }
            using var brush = new SolidBrush(color);
            g.FillEllipse(brush, p.X - 10, p.Y - 10, 20, 20);
            g.DrawString("XYZ"[i].ToString(), Face(12, true), Brushes.Black, P(p), format);
        }
        g.FillEllipse(hoverView == 6 ? Brushes.Gold : Brushes.LightGray, c.X - 8, c.Y - 8, 16, 16);
        Round(g, InkBox, new(c.X - 33, c.Y + 55, 66, 23), 5);
        g.DrawString(Camera.Ortho ? "Orto" : "Persp", Face(12, true), Brushes.WhiteSmoke, P(c + new Vector2(0, 67)), format);
    }

    bool Manipulator(out Vector2 center)
    {
        center = default;
        if (State.Selected.Count == 0 || Tool is ModelingTool.Pan or ModelingTool.Paint) return false;
        var p = Camera.Screen(State.Bounds().Pivot);
        center = XY(p);
        return p.Z is >= 0 and <= 1 && p.X > -80 && p.X < Width + 80 && p.Y > -80 && p.Y < Height + 80;
    }

    Vector2 End(Vector2 center, int id)
    {
        if (id != 4) return center + Camera.Pixels(Axes[id]) * 90;
        var v = Camera.Pixels(State.Normal());
        return center + (v.LengthSquared() < .014f ? new Vector2(0, -1) : Vector2.Normalize(v)) * 77;
    }

    PointF[] Ring(Vector2 center, int id)
    {
        Vector2 a = id == 3 ? Vector2.UnitX : Camera.Pixels(Axes[(id + 1) % 3]);
        Vector2 b = id == 3 ? Vector2.UnitY : Camera.Pixels(Axes[(id + 2) % 3]);
        float radius = id == 3 ? 83 : 68;
        var ring = new PointF[65];
        for (int j = 0; j < ring.Length; j++)
        {
            float angle = MathF.Tau * j / (ring.Length - 1);
            ring[j] = P(center + (a * MathF.Cos(angle) + b * MathF.Sin(angle)) * radius);
        }
        return ring;
    }

    int HandleAt(Point mouse)
    {
        if (!Manipulator(out var center)) return -1;
        var p = V(mouse);
        if (Vector2.Distance(p, center) < 10) return Tool == ModelingTool.Extrude ? 4 : 3;
        if (Vector2.Distance(p, center) > 104) return -1;
        if (Tool == ModelingTool.Inset) return Vector2.Distance(p, center) < 31 ? 3 : -1;
        if (Tool == ModelingTool.Extrude) return Segment(p, center, End(center, 4), out _) < 10 ? 4 : -1;
        float best = 8;
        int choice = -1;
        for (int i = 0; i < (Tool == ModelingTool.Rotate ? 4 : 3); i++)
        {
            if (Tool == ModelingTool.Rotate)
            {
                var line = Ring(center, i);
                for (int j = 1; j < line.Length; j++)
                {
                    float d = Segment(p, line[j - 1].ToVector2(), line[j].ToVector2(), out _);
                    if (d < best) { best = d; choice = i; }
                }
            }
            else
            {
                float d = Segment(p, center, End(center, i), out _);
                if (d < best) { best = d; choice = i; }
            }
        }
        return choice;
    }

    void DrawHandles(Graphics g)
    {
        if (!Manipulator(out var center)) return;
        int highlight = gesture == Gesture.Drag ? axis : hoverAxis;
        using var shade = new Pen(Color.FromArgb(135, 24, 24, 24), 4.4f);
        if (Tool == ModelingTool.Rotate)
        {
            for (int i = 3; i >= 0; --i)
            {
                var path = Ring(center, i);
                using var pen = new Pen(highlight == i ? Hot : i == 3 ? Color.LightGray : AxisColors[i], 2);
                g.DrawLines(shade, path); g.DrawLines(pen, path);
            }
        }
        else if (Tool == ModelingTool.Inset)
        {
            using var pen = new Pen(highlight == 3 ? Hot : SelectColor, 2);
            g.DrawRectangle(pen, center.X - 23, center.Y - 23, 46, 46);
            g.DrawRectangle(pen, center.X - 16, center.Y - 16, 32, 32);
        }
        else
        {
            int first = Tool == ModelingTool.Extrude ? 4 : 0;
            for (int i = first; i < (first == 4 ? 5 : 3); i++)
            {
                var end = End(center, i);
                if (Vector2.Distance(center, end) < 17) continue;
                var delta = Vector2.Normalize(end - center);
                var side = new Vector2(delta.Y, -delta.X);
                var color = highlight == i ? Hot : i == 4 ? SelectColor : AxisColors[i];
                using var pen = new Pen(color, 2.6f);
                using var brush = new SolidBrush(color);
                g.DrawLine(shade, P(center), P(end)); g.DrawLine(pen, P(center), P(end));
                if (Tool == ModelingTool.Scale) g.FillRectangle(brush, end.X - 6, end.Y - 6, 12, 12);
                else g.FillPolygon(brush, new PointF[] { P(end + delta * 5), P(end - delta * 12 + side * 6), P(end - delta * 12 - side * 6) });
            }
        }
        g.FillRectangle(Brushes.Black, center.X - 6, center.Y - 6, 12, 12);
        g.FillRectangle(highlight == 3 ? Brushes.Gold : Brushes.WhiteSmoke, center.X - 5, center.Y - 5, 10, 10);
    }
}
