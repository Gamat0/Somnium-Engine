// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

// Uma unidade da tela de pintura representa uma célula ou um vértice.
internal sealed class LandscapeCanvas : Surface
{
    readonly LandscapeData data;
    Bitmap? relief;
    bool reliefDirty = true, panning;
    Point last;
    Point? hovered;
    PointF center;
    float zoom = 20;
    internal LandscapeTool Tool;
    internal bool ShowGrid = true;
    public event Action? Edited;
    public event Action<string>? Status;

    public LandscapeCanvas(LandscapeData data)
    {
        this.data = data;
        BackColor = Hex("#242424");
        Cursor = Cursors.Cross;
        SetStyle(ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
        TabStop = true;
        if (data.Terrain) relief = new Bitmap(data.Side, data.Side);
    }

    public void Fit()
    {
        var area = data.Terrain ? new Rectangle(0, 0, data.Side, data.Side) : data.TileBounds();
        if (area.IsEmpty) area = new(-11, -8, 23, 17);
        center = new(area.X + (area.Width - 1) * .5f, area.Y + (area.Height - 1) * .5f);
        zoom = Math.Clamp(Math.Min((Width - 60f) / area.Width, (Height - 60f) / area.Height), .001f, 64);
        Invalidate();
    }

    public PointF ScreenAt(float x, float y) => new(Width * .5f + (x - center.X) * zoom,
        Height * .5f + (y - center.Y) * zoom * (data.Terrain ? 1 : -1));

    PointF WorldAt(Point screen) => new((screen.X - Width * .5f) / zoom + center.X,
        (screen.Y - Height * .5f) / zoom * (data.Terrain ? 1 : -1) + center.Y);

    public Point CellAt(Point screen) => Point.Round(WorldAt(screen));

    public void ModelChanged()
    {
        if (relief != null && relief.Width != data.Side)
        {
            relief.Dispose();
            relief = new Bitmap(data.Side, data.Side);
            Fit();
        }
        reliefDirty = true;
        Invalidate();
    }

    void Notify()
    {
        ModelChanged();
        Edited?.Invoke();
        UpdateStatus();
    }

    void UpdateStatus()
    {
        if (data.Notice.Length > 0) { Status?.Invoke(data.Notice); return; }
        string summary = data.Terrain ? $"{data.Side} × {data.Side} vértices" : $"{data.Tiles.Count:N0} / 32.768 blocos";
        if (hovered is { } p && data.Valid(p))
            summary += data.Terrain
                ? $"      X {p.X}    Z {p.Y}    Elevação {data.At(p.X, p.Y) * data.Height:0.###}"
                : $"      X {p.X}    Y {p.Y}    {data.Tiles.GetValueOrDefault(p)}";
        Status?.Invoke(summary);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (data.InStroke || panning) return;
        var focus = WorldAt(e.Location);
        zoom = Math.Clamp(zoom * MathF.Pow(1.2f, e.Delta / 120f), .001f, 150f);
        var moved = WorldAt(e.Location);
        center = new(center.X + focus.X - moved.X, center.Y + focus.Y - moved.Y);
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (data.InStroke || panning) return;
        if (e.Button == MouseButtons.Middle)
        {
            panning = Capture = true;
            last = e.Location;
            Cursor = Cursors.Hand;
            return;
        }
        if (e.Button is not (MouseButtons.Left or MouseButtons.Right)) return;
        hovered = CellAt(e.Location);
        var selected = Tool;
        if (e.Button == MouseButtons.Right)
            selected = Tool switch
            {
                LandscapeTool.Hole or LandscapeTool.Seal => LandscapeTool.Seal,
                LandscapeTool.Layer or LandscapeTool.ClearLayer => LandscapeTool.ClearLayer,
                _ => data.Terrain ? LandscapeTool.Lower : LandscapeTool.Erase
            };
        else if (ModifierKeys.HasFlag(Keys.Alt))
            selected = data.Terrain ? LandscapeTool.Level : LandscapeTool.Sample;
        else if (data.Terrain && ModifierKeys.HasFlag(Keys.Shift)) selected = LandscapeTool.Smooth;
        data.Begin(selected, hovered.Value);
        Capture = data.InStroke;
        Notify();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (panning)
        {
            center.X -= (e.X - last.X) / zoom;
            center.Y -= (e.Y - last.Y) / zoom * (data.Terrain ? 1 : -1);
            last = e.Location;
        }
        var cell = CellAt(e.Location);
        if (cell == hovered && !panning) return;
        hovered = cell;
        if (data.InStroke)
        {
            data.Continue(cell);
            Notify();
        }
        else { UpdateStatus(); Invalidate(); }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (data.InStroke) data.End(CellAt(e.Location));
        panning = false;
        Capture = false;
        Cursor = Cursors.Cross;
        Notify();
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (Capture) return;
        panning = false;
        Cursor = Cursors.Cross;
        if (data.InStroke) { data.Cancel(); Notify(); }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (Capture) return;
        hovered = null;
        UpdateStatus();
        Invalidate();
    }

    public void CancelStroke()
    {
        data.Cancel();
        panning = Capture = false;
        Notify();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        if (data.Terrain) DrawRelief(g);
        else DrawCells(g);
        if (ShowGrid) DrawGrid(g);
        if (hovered is { } p && data.Valid(p) && !panning) DrawCursor(g, p);
    }

    void DrawCells(Graphics g)
    {
        using var paint = new SolidBrush(Color.White);
        var colors = new Dictionary<string, Color>();
        foreach (var (cell, hex) in data.Tiles)
        {
            var at = ScreenAt(cell.X, cell.Y);
            if (at.X < -zoom || at.Y < -zoom || at.X > Width + zoom || at.Y > Height + zoom) continue;
            if (!colors.TryGetValue(hex, out var tint)) colors[hex] = tint = Hex(hex);
            paint.Color = tint;
            float side = Math.Max(1, zoom);
            g.FillRectangle(paint, at.X - zoom / 2, at.Y - zoom / 2, side + .3f, side + .3f);
        }
    }

    void DrawRelief(Graphics g)
    {
        if (relief == null) return;
        if (reliefDirty)
        {
            var lo = Hex(data.Bottom);
            var hi = Hex(data.Top);
            var layers = data.Surface.Layers.Select(c => Hex(c)).Select(c => new Vector3(c.R, c.G, c.B)).ToArray();
            var sun = Vector3.Normalize(new Vector3(-1, 1, -.7f));
            float vertical = data.Height * data.Scale.Y * data.Detail * .5f;
            for (int y = 0; y < data.Side; y++)
                for (int x = 0; x < data.Side; x++)
                {
                    float h = data.At(x, y);
                    float slopeX = (data.At(x - 1, y) - data.At(x + 1, y)) * vertical / Math.Max(.001f, data.Scale.X);
                    float slopeZ = (data.At(x, y - 1) - data.At(x, y + 1)) * vertical / Math.Max(.001f, data.Scale.Z);
                    var n = Vector3.Normalize(new Vector3(slopeX, 1, slopeZ));
                    float lit = .55f + .7f * Math.Max(0, Vector3.Dot(n, sun));
                    var tint = Vector3.Lerp(new(lo.R, lo.G, lo.B), new(hi.R, hi.G, hi.B), Math.Clamp(h * 2, 0, 1));
                    var mixed = data.Surface.ColorAt(x + y * data.Side, tint, layers) * lit;
                    int Channel(float c) => (int)Math.Clamp(c, 0, 255);
                    relief.SetPixel(x, y, Color.FromArgb(Channel(mixed.X), Channel(mixed.Y), Channel(mixed.Z)));
                }
            reliefDirty = false;
        }
        var at = ScreenAt(-.5f, -.5f);
        float edge = data.Side * zoom;
        using var options = new ImageAttributes();
        options.SetWrapMode(WrapMode.TileFlipXY);
        g.InterpolationMode = InterpolationMode.Bilinear;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.DrawImage(relief, Rectangle.Round(new RectangleF(at.X, at.Y, Math.Max(1, edge), Math.Max(1, edge))),
            0, 0, data.Side, data.Side, GraphicsUnit.Pixel, options);
        g.PixelOffsetMode = PixelOffsetMode.Default;
        if (data.Surface.Holes.Count != 0)
        {
            using var mask = new HatchBrush(HatchStyle.ForwardDiagonal, Hex("#525252"), Hex("#1a1a1a"));
            foreach (int cell in data.Surface.Holes)
            {
                var point = ScreenAt(cell % data.Detail, cell / data.Detail);
                g.FillRectangle(mask, point.X, point.Y, zoom + .5f, zoom + .5f);
            }
        }
    }

    void DrawGrid(Graphics g)
    {
        int step = 1;
        while (zoom * step < 9) step *= 2;
        var a = WorldAt(Point.Empty);
        var b = WorldAt(new Point(Width, Height));
        float offset = data.Terrain ? 0 : -.5f;
        using var thin = new Pen(Color.FromArgb(data.Terrain ? 35 : 27, Color.White));
        using var bold = new Pen(Color.FromArgb(58, Color.White));
        using var red = new Pen(Color.FromArgb(142, 240, 100, 90));
        using var green = new Pen(Color.FromArgb(145, 132, 201, 93));
        void Axis(bool vertical, float from, float to)
        {
            int first = (int)Math.Floor(Math.Min(from, to) / step) * step;
            for (int i = first; i <= Math.Max(from, to) + step; i += step)
            {
                if (data.Terrain && (i < 0 || i > data.Detail)) continue;
                var pen = !data.Terrain && i == 0 ? vertical ? green : red : i % (5 * step) == 0 ? bold : thin;
                var at = ScreenAt(i + offset, i + offset);
                var min = ScreenAt(0, 0);
                var max = ScreenAt(data.Detail, data.Detail);
                if (vertical) g.DrawLine(pen, at.X, data.Terrain ? min.Y : 0, at.X, data.Terrain ? max.Y : Height);
                else g.DrawLine(pen, data.Terrain ? min.X : 0, at.Y, data.Terrain ? max.X : Width, at.Y);
            }
        }
        Axis(true, a.X, b.X);
        Axis(false, a.Y, b.Y);
    }

    void DrawCursor(Graphics g, Point cell)
    {
        var at = ScreenAt(cell.X, cell.Y);
        var tool = data.InStroke ? data.Tool : Tool;
        var color = tool is LandscapeTool.Erase or LandscapeTool.Lower ? Hex("#ff836e") :
            data.Terrain ? Color.White : Hex(data.BrushColor);
        using var pen = new Pen(Color.White, 1.6f);
        using var fill = new SolidBrush(Color.FromArgb(112, color));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (data.InStroke && tool is LandscapeTool.Line or LandscapeTool.Rectangle)
        {
            var start = ScreenAt(data.Start.X, data.Start.Y);
            if (tool == LandscapeTool.Line)
            {
                using var line = new Pen(Color.FromArgb(175, color), Math.Max(2, (data.Radius * 2 + 1) * zoom));
                g.DrawLine(line, start, at);
            }
            else
            {
                var box = new RectangleF(Math.Min(at.X, start.X) - zoom / 2, Math.Min(at.Y, start.Y) - zoom / 2,
                    Math.Abs(at.X - start.X) + zoom, Math.Abs(at.Y - start.Y) + zoom);
                g.FillRectangle(fill, box);
                g.DrawRectangle(pen, box);
            }
            return;
        }
        float r = Math.Max(3, (data.Radius + .5f) * zoom);
        var area = new RectangleF(at.X - r, at.Y - r, r * 2, r * 2);
        if (data.Terrain || data.Radius > 0)
        {
            using var outer = new Pen(Color.FromArgb(92, Color.Black), 3.5f);
            g.DrawEllipse(outer, area);
            g.DrawEllipse(pen, area);
            g.FillEllipse(fill, at.X - 3, at.Y - 3, 6, 6);
        }
        else
        {
            g.FillRectangle(fill, area);
            g.DrawRectangle(pen, area);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) relief?.Dispose();
        base.Dispose(disposing);
    }
}
