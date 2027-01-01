// SPDX-License-Identifier: MIT
using System.Drawing.Text;

namespace Somnium.Windows;

internal sealed class CanvasSurface : Surface
{
    static readonly Color Highlight = Hex("#71b8ff");
    readonly CanvasDocument doc;
    readonly JsonObject project;
    readonly HudLayer hud = new();
    Bitmap? background;
    float zoom = 1;
    PointF pan;
    bool panning;
    Point origin, last;
    internal bool Grid = true, SceneVisible = true, Preview;
    internal bool HasBackground => background != null;
    public event Action<bool>? Edited;
    public event Action<string>? Status;

    public CanvasSurface(CanvasDocument doc, JsonObject project)
    {
        this.doc = doc;
        this.project = project;
        SetStyle(ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
        BackColor = Hex("#232323");
        TabStop = true;
    }

    public void CaptureScene(JsonObject scene, bool warp)
    {
        float scale = Math.Min(1, Math.Min(1920f / doc.Resolution.Width, 1080f / doc.Resolution.Height));
        int w = (int)(doc.Resolution.Width * scale), h = (int)(doc.Resolution.Height * scale);
        // A captura usa a câmera de jogo, sem grade ou gizmos da vista de cena.
        using var view = new DirectView { Size = new(w, h), Visible = false };
        using var gpu = new SceneRenderer(view.Handle, w, h, Path.Combine(Root, "Shaders"), warp);
        gpu.Render(project, scene, 0, null);
        background?.Dispose();
        background = gpu.Capture();
        Invalidate();
    }

    public void Fit()
    {
        zoom = 1;
        pan = PointF.Empty;
        Invalidate();
    }

    float ScaleFactor => Math.Max(.001f, Math.Min((Width - 52f) / doc.Resolution.Width,
        (Height - 54f) / doc.Resolution.Height)) * zoom;

    RectangleF ScreenArea
    {
        get
        {
            float w = doc.Resolution.Width * ScaleFactor, h = doc.Resolution.Height * ScaleFactor;
            return new((Width - w) * .5f + pan.X, (Height - h) * .5f + pan.Y, w, h);
        }
    }

    public PointF ProjectPoint(Point p) => new((p.X - ScreenArea.Left) / ScaleFactor, (p.Y - ScreenArea.Top) / ScaleFactor);

    public RectangleF ToScreen(RectangleF box) => new(ScreenArea.Left + box.X * ScaleFactor,
        ScreenArea.Top + box.Y * ScaleFactor, box.Width * ScaleFactor, box.Height * ScaleFactor);

    IEnumerable<(Point Handle, PointF Position)> Grips()
    {
        if (Preview || !doc.Editable.Any()) yield break;
        var area = ToScreen(CanvasDocument.Group(doc.Editable.Select(doc.Bounds)));
        for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
            {
                if (x == 0 && y == 0 || x == 0 && area.Width < 22 || y == 0 && area.Height < 22) continue;
                yield return (new(x, y), new(area.X + area.Width * (x + 1) / 2, area.Y + area.Height * (y + 1) / 2));
            }
    }

    Point GripAt(Point at)
    {
        foreach (var (handle, pos) in Grips())
            if (Math.Abs(at.X - pos.X) <= 6 && Math.Abs(at.Y - pos.Y) <= 6) return handle;
        return Point.Empty;
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (doc.InGesture || panning) return;
        var anchor = ProjectPoint(e.Location);
        zoom = Math.Clamp(zoom * MathF.Pow(1.15f, e.Delta / 120f), .2f, 10);
        var moved = ProjectPoint(e.Location);
        pan.X += (moved.X - anchor.X) * ScaleFactor;
        pan.Y += (moved.Y - anchor.Y) * ScaleFactor;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (doc.InGesture || panning) return;
        origin = last = e.Location;
        if (e.Button == MouseButtons.Middle)
        {
            panning = Capture = true;
            Cursor = Cursors.Hand;
            return;
        }
        if (Preview || e.Button != MouseButtons.Left) return;
        var handle = GripAt(e.Location);
        if (handle == Point.Empty)
        {
            var item = doc.Hit(ProjectPoint(e.Location));
            bool toggle = (ModifierKeys & (Keys.Control | Keys.Shift)) != 0;
            if (item == null || toggle || !doc.Selection.Contains(item.Id))
            {
                doc.Select(item?.Id ?? "", toggle);
                Edited?.Invoke(true);
                Invalidate();
            }
            if (item == null || toggle) return;
        }
        doc.Begin(handle);
        Capture = doc.InGesture;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (panning)
        {
            pan.X += e.X - last.X;
            pan.Y += e.Y - last.Y;
            last = e.Location;
            Invalidate();
            return;
        }
        var p = ProjectPoint(e.Location);
        Status?.Invoke($"{doc.Resolution.Width} × {doc.Resolution.Height}    ·    {ScaleFactor:P0}    ·    X {p.X:0}   Y {p.Y:0}");
        if (Preview) return;
        if (doc.InGesture)
        {
            if (last == origin && Math.Abs(e.X - origin.X) + Math.Abs(e.Y - origin.Y) < 3) return;
            last = e.Location;
            doc.Drag((e.X - origin.X) / ScaleFactor, (e.Y - origin.Y) / ScaleFactor,
                5 / ScaleFactor, ModifierKeys.HasFlag(Keys.Control), ModifierKeys.HasFlag(Keys.Shift));
            Edited?.Invoke(false);
            Invalidate();
            return;
        }
        var grip = GripAt(e.Location);
        Cursor = grip == Point.Empty ? doc.Hit(p) != null ? Cursors.SizeAll : Cursors.Default :
            grip.Y == 0 ? Cursors.SizeWE : grip.X == 0 ? Cursors.SizeNS :
            grip.X == grip.Y ? Cursors.SizeNWSE : Cursors.SizeNESW;
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (doc.InGesture)
        {
            doc.Finish();
            Edited?.Invoke(true);
        }
        panning = false;
        Capture = false;
        Cursor = Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (Capture) return;
        panning = false;
        if (doc.InGesture) Cancel();
    }

    public void Cancel()
    {
        doc.Finish(true);
        Capture = false;
        Edited?.Invoke(true);
        Invalidate();
    }

    // Renderiza em coordenadas do projeto para preservar as métricas de texto
    // e as proporções das barras, inclusive em retrato ou fora de 16:9.
    internal void PaintInterface(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        float scale = Math.Min(doc.Resolution.Width / 1280f, doc.Resolution.Height / 720f);
        hud.BeginCanvasPreview();
        foreach (var item in doc.Items)
            if (item.Active) hud.Component(g, item.Data, project, doc.Resolution, scale);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var area = ScreenArea;
        using var dark = new SolidBrush(Hex("#151515"));
        g.FillRectangle(dark, area.X - 3, area.Y - 3, area.Width + 6, area.Height + 6);
        var save = g.Save();
        g.SetClip(area);
        if (SceneVisible && background != null) g.DrawImage(background, area);
        else
        {
            using var check = new HatchBrush(HatchStyle.LargeCheckerBoard, Hex("#373737"), Hex("#414141"));
            g.FillRectangle(check, area);
        }
        if (Grid && !Preview)
        {
            float size = doc.Step * ScaleFactor;
            while (size < 8) size *= 2;
            using var faint = new Pen(Color.FromArgb(36, Color.White));
            using var mid = new Pen(Color.FromArgb(127, Highlight));
            for (float x = area.X; x < area.Right; x += size) g.DrawLine(faint, x, area.Y, x, area.Bottom);
            for (float y = area.Y; y < area.Bottom; y += size) g.DrawLine(faint, area.X, y, area.Right, y);
            g.DrawLine(mid, area.X + area.Width / 2, area.Y, area.X + area.Width / 2, area.Bottom);
            g.DrawLine(mid, area.X, area.Y + area.Height / 2, area.Right, area.Y + area.Height / 2);
        }
        var container = g.BeginContainer();
        g.TranslateTransform(area.X, area.Y);
        g.ScaleTransform(ScaleFactor, ScaleFactor);
        PaintInterface(g);
        g.EndContainer(container);
        g.Restore(save);
        if (Preview) return;

        using var frame = new Pen(Highlight, 1.5f);
        using var inactive = new Pen(Hex("#ffaa65")) { DashStyle = DashStyle.Dash };
        using var shadow = new Pen(Color.FromArgb(132, Color.Black), 3);
        foreach (var item in doc.Items)
        {
            if (!doc.Selection.Contains(item.Id)) continue;
            var box = ToScreen(doc.Bounds(item));
            g.DrawRectangle(shadow, box);
            g.DrawRectangle(item.Locked || !item.Active ? inactive : frame, box);
        }
        if (doc.Editable.Count() > 1)
        {
            using var group = new Pen(Highlight) { DashStyle = DashStyle.Dot };
            g.DrawRectangle(group, ToScreen(CanvasDocument.Group(doc.Editable.Select(doc.Bounds))));
        }
        using var marker = new Pen(Hex("#ff89ca"));
        if (doc.GuideX is { } gx) g.DrawLine(marker, area.X + gx * ScaleFactor, 0, area.X + gx * ScaleFactor, Height);
        if (doc.GuideY is { } gy) g.DrawLine(marker, 0, area.Y + gy * ScaleFactor, Width, area.Y + gy * ScaleFactor);
        foreach (var (_, pos) in Grips())
        {
            var box = new RectangleF(pos.X - 3.5f, pos.Y - 3.5f, 7, 7);
            g.FillRectangle(Brushes.White, box);
            g.DrawRectangle(frame, box);
        }
        string dimensions = $"{doc.Resolution.Width} × {doc.Resolution.Height}    ·    {ScaleFactor:P0}";
        PaintText(g, dimensions, new Rectangle((int)area.X, (int)area.Y - 25, Width - 16, 21), 12, Hex("#bdbdbd"));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { hud.Dispose(); background?.Dispose(); }
        base.Dispose(disposing);
    }
}
