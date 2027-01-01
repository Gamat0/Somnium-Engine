// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class AtlasCanvas : Control
{
    readonly Bitmap squares = new(20, 20);
    AtlasGrid? grid;
    Bitmap? sheet;
    int selected = -1, hover = -1, dragging = -1;
    float? zoom;
    PointF pan;
    Point last;
    bool moving;
    [System.ComponentModel.DefaultValue(true)]
    public bool Lines { get; set; } = true;
    [System.ComponentModel.DefaultValue(false)]
    public bool Light { get; set; }
    public event Action<int>? SelectFrame;
    public event Action<int>? MoveFrame;
    public event Action<string>? ScaleChanged;
    public event Action<int>? Hover;
    public AtlasCanvas()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        AccessibleName = "Prévia da folha completa";
        BackColor = Hex("#1b1b1b");
        using var draw = Graphics.FromImage(squares);
        draw.Clear(Hex("#444444"));
        using var fill = new SolidBrush(Hex("#393939"));
        draw.FillRectangle(fill, 0, 0, 10, 10);
        draw.FillRectangle(fill, 10, 10, 10, 10);
    }
    public void Set(AtlasGrid? data, Bitmap? bitmap, int index)
    {
        if (grid?.Size != data?.Size) { zoom = null; pan = default; }
        grid = data; sheet = bitmap; selected = index;
        hover = dragging = -1;
        Changed();
    }
    public void SelectIndex(int index) { selected = index; Invalidate(); }
    float ScaleFactor => zoom ?? (grid == null ? 1 : Math.Min(Math.Max(1, Width - 32) / (float)grid.Size.Width, Math.Max(1, Height - 32) / (float)grid.Size.Height));
    public RectangleF SheetBounds()
    {
        if (grid == null) return RectangleF.Empty;
        float w = ScaleFactor * grid.Size.Width, h = ScaleFactor * grid.Size.Height;
        return new((Width - w) / 2 + pan.X, (Height - h) / 2 + pan.Y, w, h);
    }
    public void Fit(bool actual = false)
    {
        zoom = actual ? 1 : null;
        pan = default; Changed();
    }
    void Changed()
    {
        var bounds = SheetBounds();
        float x = Math.Max(0, (bounds.Width + Width) / 2 - 32), y = Math.Max(0, (bounds.Height + Height) / 2 - 32);
        pan = new(Math.Clamp(pan.X, -x, x), Math.Clamp(pan.Y, -y, y));
        ScaleChanged?.Invoke(grid == null ? "—" : $"{ScaleFactor * 100:0.#}%");
        Invalidate();
    }
    protected override void OnResize(EventArgs e) { base.OnResize(e); Changed(); }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (grid == null) return;
        float before = ScaleFactor;
        float fit = Math.Min(Math.Max(1, Width - 32) / (float)grid.Size.Width, Math.Max(1, Height - 32) / (float)grid.Size.Height);
        zoom = Math.Clamp(before * MathF.Pow(1.25f, e.Delta / 120f), Math.Min(1, fit * .3f), Math.Max(fit, 128f));
        float factor = ScaleFactor / before;
        pan.X = pan.X * factor + (e.X - Width * .5f) * (1 - factor);
        pan.Y = pan.Y * factor + (e.Y - Height * .5f) * (1 - factor);
        Changed();
    }
    int Hit(Point point)
    {
        int index = grid?.Layout.Hit(SheetBounds(), point) ?? -1;
        return grid != null && index >= 0 && index < grid.Frames.Count ? index : -1;
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (grid == null) return;
        Focus();
        if (e.Button == MouseButtons.Middle) { moving = Capture = true; last = e.Location; return; }
        if (e.Button != MouseButtons.Left) return;
        dragging = Hit(e.Location);
        if (dragging < 0) return;
        Capture = true;
        SelectFrame?.Invoke(dragging);
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (moving)
        {
            pan.X += e.X - last.X; pan.Y += e.Y - last.Y; last = e.Location;
            Changed(); return;
        }
        int index = Hit(e.Location);
        Cursor = index >= 0 ? dragging < 0 ? Cursors.Hand : Cursors.SizeAll : Cursors.Default;
        if (hover == index) return;
        hover = index; Hover?.Invoke(index); Invalidate();
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        int to = Hit(e.Location), from = dragging;
        moving = false; dragging = -1; Capture = false;
        if (from >= 0 && to >= 0 && from != to) MoveFrame?.Invoke(to);
        Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e)
    {
        hover = -1; Hover?.Invoke(-1); Invalidate();
        base.OnMouseLeave(e);
    }
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        if (!Capture) { moving = false; dragging = -1; }
        base.OnMouseCaptureChanged(e);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        if (grid == null || sheet == null)
        {
            int x = Width / 2, y = Height / 2 - 22;
            using var ink = new Pen(Hex("#88b3ce"), 2);
            for (int i = 0; i < 6; i++) g.DrawRectangle(ink, x - 34 + 24 * (i % 3), y - 22 + 24 * (i / 3), 19, 19);
            const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter;
            PaintText(g, "Atlas de sprites", new(0, y + 33, Width, 24), 15, Hex("#dedede"), true, flags);
            PaintText(g, "Adicione imagens à esquerda e confira os ajustes da célula.", new(0, y + 59, Width, 24), 12.5f, Hex("#bdbdbd"), false, flags);
            return;
        }
        var view = SheetBounds();
        using var checker = new TextureBrush(squares, WrapMode.Tile);
        g.FillRectangle(Light ? Brushes.White : checker, view);
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.DrawImage(sheet, view, new RectangleF(Point.Empty, sheet.Size), GraphicsUnit.Pixel);
        g.PixelOffsetMode = PixelOffsetMode.Default;
        if (!Lines) return;
        int columns = grid.Layout.Columns, rows = grid.Layout.Rows;
        float cw = view.Width / columns, ch = view.Height / rows;
        int x0 = Math.Clamp((int)Math.Floor(-view.Left / cw), 0, columns - 1), y0 = Math.Clamp((int)Math.Floor(-view.Top / ch), 0, rows - 1);
        using var line = new Pen(Color.FromArgb(195, 15, 15, 15));
        using var active = new Pen(Hex("#79c6ff"), 2);
        using var plate = new SolidBrush(Color.FromArgb(200, 24, 24, 24));
        using var blue = new SolidBrush(Hex("#2c5d87"));
        using var shade = new SolidBrush(Color.FromArgb(125, 18, 18, 18));
        RectangleF Box(int i) => new(view.X + (i % columns) * cw, view.Y + (i / columns) * ch, cw, ch);
        if (cw >= 5 && ch >= 5)
        {
            for (int row = y0; row < rows && view.Top + row * ch < Height; row++)
                for (int col = x0; col < columns && view.Left + col * cw < Width; col++)
                {
                    int i = row * columns + col;
                    var bounds = Box(i);
                    if (i >= grid.Frames.Count) g.FillRectangle(shade, bounds);
                    g.DrawRectangle(line, bounds);
                    if (cw < 40 || ch < 32 || i >= grid.Frames.Count) continue;
                    var tag = new Rectangle((int)bounds.X + 3, (int)bounds.Y + 3, Math.Min((int)cw - 6, i < 100 ? 25 : 42), 17);
                    g.FillRectangle(i == selected ? blue : plate, tag);
                    PaintText(g, i.ToString("00"), tag, 11, Color.White, false, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
        }
        if (hover >= 0 && hover != selected) g.DrawRectangle(Pens.White, Box(hover));
        if (selected >= 0) g.DrawRectangle(active, Box(selected));
    }
    protected override void Dispose(bool disposing) { if (disposing) squares.Dispose(); base.Dispose(disposing); }
}

internal sealed class AtlasSourceList : ListBox
{
    public AtlasSourceList()
    {
        Font = Face(12.5f);
        AccessibleName = "Ordem dos quadros";
        DrawMode = DrawMode.OwnerDrawFixed;
        BorderStyle = BorderStyle.None;
        BackColor = Hex("#303030"); ForeColor = Hex("#dedede");
        ItemHeight = 46; IntegralHeight = false;
    }
    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= Items.Count || Items[e.Index] is not AtlasImage item) return;
        var g = e.Graphics;
        var row = e.Bounds;
        bool active = e.State.HasFlag(DrawItemState.Selected);
        using var bg = new SolidBrush(active ? Hex("#2c5d87") : e.Index % 2 == 0 ? Hex("#333333") : BackColor);
        g.FillRectangle(bg, row);
        var muted = active ? Hex("#d2ecff") : Hex("#b5b5b5");
        PaintText(g, e.Index.ToString("00"), new(3, row.Y, 38, row.Height), 11.5f, muted, false, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
        var source = item.Pixels;
        float scale = 36f / Math.Max(source.Width, source.Height);
        using var edge = new SolidBrush(Hex("#252525"));
        g.FillRectangle(edge, 43, row.Y + 4, 38, 38);
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        float w = source.Width * scale, h = source.Height * scale;
        g.DrawImage(source, new RectangleF(62 - w / 2, row.Y + 23 - h / 2, w, h), new RectangleF(Point.Empty, source.Size), GraphicsUnit.Pixel);
        PaintText(g, item.Name, new(87, row.Y + 4, row.Width - 90, 19), 12.5f, ForeColor);
        PaintText(g, $"{source.Width} × {source.Height}   ·   {(item.PathOnDisk == null ? "Projeto" : "PNG")}", new(87, row.Y + 23, row.Width - 90, 17), 11.5f, muted);
    }
}
