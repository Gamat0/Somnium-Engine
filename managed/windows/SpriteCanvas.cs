// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

// Um único bitmap decodificado alimenta as vistas da folha e do quadro.
// O controle não é dono dessa imagem e nunca modifica o arquivo de origem.
internal sealed class SpriteCanvas : Control
{
    readonly bool preview;
    SpriteLayout layout = SpriteLayout.From(null);
    Bitmap? image;
    int frame, anchor = -1, hover = -1;
    float zoom = 1;
    PointF pan;
    Point last;
    bool moving;
    readonly Bitmap checks = new(20, 20);
    public event Action<int>? Pick;
    public event Action<int, int>? Range;
    public event Action<int>? Fix;
    public event Action<float>? ScaleChanged;
    public event Action<int>? HoverCell;

    public SpriteCanvas(bool preview)
    {
        this.preview = preview;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = !preview;
        BackColor = Hex("#202020");
        AccessibleName = preview ? "Prévia do quadro" : "Grade da folha de sprites";
        using var g = Graphics.FromImage(checks);
        g.Clear(Hex("#454545"));
        using var fill = new SolidBrush(Hex("#3a3a3a"));
        g.FillRectangle(fill, 0, 0, 10, 10);
        g.FillRectangle(fill, 10, 10, 10, 10);
        if (preview) return;
        MouseWheel += (_, e) => Zoom(e.Location, MathF.Pow(1.25f, e.Delta / 120f));
        MouseDown += Begin;
        MouseMove += Motion;
        MouseUp += End;
        MouseCaptureChanged += (_, _) => { if (!Capture) { moving = false; anchor = -1; } };
        MouseLeave += (_, _) => { hover = -1; HoverCell?.Invoke(-1); Invalidate(); };
    }
    public void Set(Bitmap? sheet, SpriteLayout config, int index)
    {
        if (image != sheet) Fit();
        frame = index;
        image = sheet;
        layout = config;
        Invalidate();
    }
    public void Fit()
    {
        zoom = 1;
        pan = PointF.Empty;
        ScaleChanged?.Invoke(zoom);
        Invalidate();
    }
    public void ActualSize()
    {
        if (image == null) return;
        Fit();
        var box = View();
        Zoom(new Point(Width / 2, Height / 2), image.Width / Math.Max(.01f, box.Width));
    }
    RectangleF Source() => image == null ? RectangleF.Empty :
        preview ? layout.Region(image.Size, frame) : new RectangleF(PointF.Empty, image.Size);
    internal RectangleF View()
    {
        if (image == null) return RectangleF.Empty;
        var source = Source();
        float scale = zoom * Math.Min(Math.Max(1, Width - 28) / source.Width, Math.Max(1, Height - 28) / source.Height);
        float w = source.Width * scale, h = source.Height * scale;
        return new((Width - w) * .5f + pan.X, (Height - h) * .5f + pan.Y, w, h);
    }
    void Zoom(Point point, float factor)
    {
        if (image == null) return;
        float before = zoom;
        zoom = Math.Clamp(zoom * factor, .05f, 128);
        float scale = zoom / before;
        pan.X = pan.X * scale + (point.X - Width * .5f) * (1 - scale);
        pan.Y = pan.Y * scale + (point.Y - Height * .5f) * (1 - scale);
        LimitPan();
        ScaleChanged?.Invoke(zoom);
        Invalidate();
    }
    void LimitPan()
    {
        var area = View();
        float dx = Math.Max(0, (area.Width + Width) * .5f - 24);
        float dy = Math.Max(0, (area.Height + Height) * .5f - 24);
        pan.X = Math.Clamp(pan.X, -dx, dx);
        pan.Y = Math.Clamp(pan.Y, -dy, dy);
    }
    void Begin(object? sender, MouseEventArgs e)
    {
        Focus();
        if (image == null) return;
        if (e.Button == MouseButtons.Middle)
        {
            last = e.Location;
            moving = Capture = true;
            return;
        }
        var index = layout.Hit(View(), e.Location);
        if (index < 0) return;
        if (e.Button == MouseButtons.Right)
        {
            var menu = new ContextMenuStrip { Font = Face(12.5f), ShowImageMargin = false };
            menu.Items.Add($"Iniciar no quadro {index}", null, (_, _) => Range?.Invoke(index, Math.Max(index, layout.End)));
            menu.Items.Add($"Terminar no quadro {index}", null, (_, _) => Range?.Invoke(Math.Min(index, layout.Start), index));
            menu.Items.Add($"Fixar quadro {index}", null, (_, _) => Fix?.Invoke(index));
            menu.Closed += (_, _) => BeginInvoke(menu.Dispose);
            menu.Show(this, e.Location);
            return;
        }
        if (e.Button != MouseButtons.Left) return;
        if (e.Clicks >= 2) { Fix?.Invoke(index); return; }
        if (ModifierKeys.HasFlag(Keys.Control)) { Range?.Invoke(index, Math.Max(index, layout.End)); return; }
        if (ModifierKeys.HasFlag(Keys.Shift)) { Range?.Invoke(Math.Min(index, layout.Start), index); return; }
        anchor = index;
        Capture = true;
        Pick?.Invoke(index);
    }
    void Motion(object? sender, MouseEventArgs e)
    {
        if (image == null) return;
        if (moving)
        {
            pan.X += e.X - last.X;
            pan.Y += e.Y - last.Y;
            last = e.Location;
            LimitPan();
            Invalidate();
            return;
        }
        int index = layout.Hit(View(), e.Location);
        if (index == hover) return;
        hover = index;
        HoverCell?.Invoke(index);
        Cursor = index >= 0 ? Cursors.Cross : Cursors.Default;
        Invalidate();
    }
    void End(object? sender, MouseEventArgs e)
    {
        int index = layout.Hit(View(), e.Location);
        int from = anchor;
        moving = false;
        anchor = -1;
        Capture = false;
        if (index >= 0 && from >= 0 && from != index)
            Range?.Invoke(Math.Min(index, from), Math.Max(index, from));
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        if (image == null)
        {
            PaintText(g, preview ? "Prévia do quadro" : "Importe uma imagem ou arraste um arquivo para esta área.",
                ClientRectangle, 13, Hex("#bababa"), false, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }
        var rect = View();
        var src = Source();
        using var checker = new TextureBrush(checks, WrapMode.Tile);
        g.FillRectangle(checker, rect);
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.DrawImage(image, rect, src, GraphicsUnit.Pixel);
        if (preview) return;
        g.PixelOffsetMode = PixelOffsetMode.Default;
        float cw = rect.Width / layout.Columns, ch = rect.Height / layout.Rows;
        RectangleF Cell(int index) => new(rect.Left + index % layout.Columns * cw, rect.Top + index / layout.Columns * ch, cw, ch);
        int a = layout.Start, b = layout.End;
        if (anchor >= 0 && hover >= 0 && anchor != hover) { a = Math.Min(anchor, hover); b = Math.Max(anchor, hover); }
        using var range = new SolidBrush(Color.FromArgb(58, 61, 153, 223));
        using var grid = new Pen(Color.FromArgb(166, 17, 17, 17));
        using var highlight = new Pen(Hex("#73c5ff"), 2);
        using var active = new Pen(Hex("#ffca68"), 2);
        for (int row = a / layout.Columns; row <= b / layout.Columns; row++)
        {
            int first = Math.Max(row * layout.Columns, a), stop = Math.Min((row + 1) * layout.Columns - 1, b);
            var box = Cell(first);
            box.Width = (stop - first + 1) * cw;
            g.FillRectangle(range, box);
        }
        if (cw >= 4)
            for (int i = 0; i <= layout.Columns; i++) g.DrawLine(grid, rect.X + i * cw, rect.Y, rect.X + i * cw, rect.Bottom);
        if (ch >= 4)
            for (int i = 0; i <= layout.Rows; i++) g.DrawLine(grid, rect.X, rect.Y + i * ch, rect.Right, rect.Y + i * ch);
        if (cw >= 40 && ch >= 27)
        {
            using var background = new SolidBrush(Color.FromArgb(175, 15, 15, 15));
            int left = Math.Max(0, (int)(-rect.X / cw)), top = Math.Max(0, (int)(-rect.Y / ch));
            for (int y = top; y < layout.Rows && rect.Top + y * ch < Height; ++y)
                for (int x = left; x < layout.Columns && rect.Left + x * cw < Width; ++x)
                {
                    int i = y * layout.Columns + x;
                    var cell = Cell(i);
                    var label = new Rectangle((int)cell.Left + 2, (int)cell.Top + 2, Math.Min((int)cw - 4, i < 1000 ? 27 : 47), 17);
                    g.FillRectangle(background, label);
                    PaintText(g, i.ToString(), label, 11, i == frame ? active.Color : Color.White);
                }
        }
        g.DrawRectangle(highlight, Cell(a));
        g.DrawRectangle(highlight, Cell(b));
        if (hover >= 0 && hover < layout.Count) g.DrawRectangle(Pens.White, Cell(hover));
        g.DrawRectangle(active, Cell(frame));
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) checks.Dispose();
        base.Dispose(disposing);
    }
}
