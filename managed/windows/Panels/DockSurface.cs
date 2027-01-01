// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

using Cursor = System.Windows.Forms.Cursor;

internal static class Chrome
{
    public static readonly Color Black = Hex("#353535"), Line = Hex("#232323"), Body = Hex("#383838"),
        Row = Hex("#3F3F3F"), Head = Hex("#3C3C3C"), Split = Hex("#242424"), Field = Well,
        Button = Raised, Over = ControlHover, Light = Ink, Text = Hex("#D2D2D2"),
        Quiet = Muted, Dim = Hex("#999999"), Blue = Ui.Blue, Active = Accent,
        Selected = Hex("#4D4D4D"), Highlight = Hex("#3A79BB"), Error = Hex("#FF927C"),
        SecondarySelection = Selected, SelectionMark = Hex("#7BAEFA"),
        Toolbar = Hex("#191919"), Border = Hex("#191919"), TabHover = Hex("#303030"),
        Focus = Hex("#7BAEFA"), Pressed = ControlPressed, ToggleHover = Hex("#4F657F"),
        Thumb = Hex("#5F5F5F"), ThumbHover = Hex("#686868"), ThumbPressed = Hex("#F0F0F0"),
        Title = Hex("#3E3E3E"), TitleHover = Hex("#474747"), TitleBorder = Hex("#1A1A1A"),
        InputBorder = Hex("#212121"), InputHover = Hex("#656565"), Dropdown = Hex("#515151"),
        DropdownText = Hex("#E4E4E4"), DropdownBorder = Hex("#303030"), Label = Hex("#C4C4C4"),
        SliderRail = Hex("#5E5E5E"), SliderHot = Hex("#EAEAEA"), ToolHover = Hex("#424242");
}

internal sealed record Hit(Rectangle Area, string Tip, Action? Click, Action? Double, Action? Context,
    Action<Point, Point, bool>? Slide, Cursor? Pointer, Action? Cancel = null);

// Uma superfície por painel mantém a rolagem sem criar uma janela nativa
// para cada linha da hierarquia ou do inspetor.
internal sealed class DockSurface : Surface
{
    internal readonly List<Hit> Targets = [];
    internal Action<Sheet>? Render = null;
    internal Action? TabDoubleClick = null;
    internal Action<int, Point>? Wheel = null;
    internal Action<Exception>? Report = null;
    internal Point MouseAt { get; private set; } = new(-1, -1);
    Hit? pressed;
    Point anchor;
    bool moved;
    int wheelRemainder;
    string hint = "";
    public int Offset;
    internal bool Pressing(Rectangle area) => pressed != null && !moved && area.Contains(anchor) && area.Contains(MouseAt);
    public DockSurface()
    {
        BackColor = Chrome.Body;
        ResizeRedraw = true;
        SetStyle(ControlStyles.Selectable | ControlStyles.StandardClick | ControlStyles.StandardDoubleClick, true);
        TabStop = true;
        MouseCaptureChanged += (_, _) =>
        {
            if (Capture || pressed == null || CancelSlide()) return;
            // Uma troca de janela não deve acionar o botão sob o ponteiro.
            // Arrastos sem cancelamento ainda precisam finalizar a transação.
            if (moved && pressed.Slide != null) Release(MouseAt);
            pressed = null;
            ClearHover();
        };
    }
    public void ScrollBy(int delta, int content, int viewport)
    {
        Offset = Math.Clamp(Offset + delta, 0, Math.Max(0, content - viewport)); Invalidate();
    }
    public void Clamp(int content, int viewport) => Offset = Math.Clamp(Offset, 0, Math.Max(0, content - viewport));
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e); Targets.Clear();
        if (ClientSize.Width > 0 && ClientSize.Height > 0) Render?.Invoke(new Sheet(e.Graphics, this));
    }
    internal Hit? At(Point p)
    {
        for (int i = Targets.Count - 1; i >= 0; --i) if (Targets[i].Area.Contains(p)) return Targets[i];
        return null;
    }
    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (pressed != null) return;
        ClearHover();
    }
    void ClearHover()
    {
        MouseAt = new(-1, -1);
        Cursor = Cursors.Default;
        if (hint != "") { hint = ""; Tips.SetToolTip(this, null); }
        Invalidate();
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (e.Location == MouseAt) return;
        MouseAt = e.Location;
        var target = At(e.Location);
        if (pressed != null && e.Button.HasFlag(MouseButtons.Left))
        {
            if (!moved) moved = Math.Abs(e.X - anchor.X) > 2 || Math.Abs(e.Y - anchor.Y) > 2;
            if (moved && pressed.Slide != null) Guard(() => pressed.Slide(anchor, e.Location, false));
        }
        else
        {
            string next = target?.Tip ?? "";
            if (next != hint) { hint = next; Tips.SetToolTip(this, hint); }
            Cursor = target?.Pointer ?? Cursors.Default;
        }
        Invalidate();
    }
    internal void Guard(Action? action)
    {
        try { action?.Invoke(); } catch (Exception ex) { if (Report == null) throw; Report(ex); }
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus(); MouseAt = e.Location; var hit = At(e.Location);
        if (e.Button == MouseButtons.Right) { if (!CancelSlide()) Guard(hit?.Context); return; }
        if (hit == null || e.Button != MouseButtons.Left) return;
        if (e.Clicks > 1 && hit.Double != null) { Guard(hit.Double); return; }
        pressed = hit; anchor = e.Location; moved = false; Capture = true; Invalidate();
    }
    internal bool CancelSlide()
    {
        if (pressed?.Cancel is not { } cancel) return false;
        pressed = null;
        Capture = false;
        Guard(cancel);
        Invalidate();
        return true;
    }
    void Release(Point at)
    {
        var hit = pressed;
        pressed = null; Capture = false;
        if (hit == null) return;
        if (moved && hit.Slide != null) Guard(() => hit.Slide(anchor, at, true));
        else if (hit.Area.Contains(at)) Guard(hit.Click);
        Invalidate();
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left) Release(e.Location);
        base.OnMouseUp(e);
    }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (Wheel == null) { base.OnMouseWheel(e); return; }
        // Mantenha os incrementos menores que um entalhe enviados por touchpads.
        int ticks = Math.DivRem(wheelRemainder + e.Delta, SystemInformation.MouseWheelScrollDelta, out wheelRemainder);
        if (ticks != 0) Wheel(-ticks * 54, e.Location);
    }
    // A verificação interna usa as mesmas rotas do ponteiro sem enviar entradas ao desktop.
    internal void ExerciseWheel(int delta) => OnMouseWheel(new MouseEventArgs(MouseButtons.None, 0, 0, 0, delta));
    internal void ExerciseDouble(Point at)
    {
        OnMouseDown(new MouseEventArgs(MouseButtons.Left, 2, at.X, at.Y, 0));
        OnMouseUp(new MouseEventArgs(MouseButtons.Left, 2, at.X, at.Y, 0));
    }
    internal void ExerciseMove(Point at) => OnMouseMove(new MouseEventArgs(MouseButtons.Left, 0, at.X, at.Y, 0));
    internal void Exercise(Point at, Point? drag = null, Action? whileDragging = null)
    {
        OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, at.X, at.Y, 0));
        Point end = drag ?? at;
        if (drag.HasValue)
        {
            ExerciseMove(end);
            whileDragging?.Invoke();
            end = MouseAt;
        }
        OnMouseUp(new MouseEventArgs(MouseButtons.Left, 1, end.X, end.Y, 0));
    }
}

internal sealed class Sheet(Graphics graphics, DockSurface panel)
{
    public readonly Graphics G = graphics;
    public int W => panel.Width;
    public int H => panel.Height;
    public Rectangle Bounds => panel.ClientRectangle;
    public bool Hot(Rectangle r) => r.Contains(panel.MouseAt);
    public bool Down(Rectangle r) => panel.Pressing(r);
    public void Area(Rectangle r, string tip, Action? click, Action? twice = null, Action? context = null,
        Action<Point, Point, bool>? slide = null, Cursor? cursor = null, Action? cancel = null)
    {
        if (r.Width <= 0 || r.Height <= 0) return;
        var bounds = Rectangle.Intersect(r, Rectangle.Truncate(G.ClipBounds));
        if (bounds.Width <= 0 || bounds.Height <= 0) return;
        panel.Targets.Add(new(bounds, tip, click, twice, context, slide, cursor, cancel));
    }
    public void Fill(Rectangle r, Color color, int radius = 0)
    {
        if (r.Width <= 0 || r.Height <= 0) return;
        if (radius > 0) { Round(G, color, r, radius); return; }
        using var brush = new SolidBrush(color); G.FillRectangle(brush, r);
    }
    public void Box(Rectangle r, Color color)
    {
        if (r.Width <= 0 || r.Height <= 0) return;
        using var p = new Pen(color);
        G.DrawRectangle(p, r.X, r.Y, r.Width - 1, r.Height - 1);
    }
    public void Rule(int x, int y, int width, Color? color = null) => Fill(new(x, y, width, 1), color ?? Chrome.Line);
    public void Col(int x, int y, int height, Color? color = null) => Fill(new(x, y, 1, height), color ?? Chrome.Line);
    public void Label(string text, Rectangle r, Color? color = null, float px = 12.5f, bool bold = false, int align = 0)
    {
        if (string.IsNullOrEmpty(text) || r.Width <= 0 || r.Height <= 0) return;
        var flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine |
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.PreserveGraphicsClipping;
        flags |= align == 0 ? TextFormatFlags.Left : align == 1 ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Right;
        TextRenderer.DrawText(G, text, Face(px, bold), r, color ?? Chrome.Text, flags);
    }
    public void Icon(string symbol, int x, int y, int size = 16, Color? color = null) => Symbols.Draw(G, symbol, x, y, size, color);
    public Color ControlFill(Rectangle r, bool on, bool enabled)
    {
        if (!enabled) return on ? Chrome.Blue : Chrome.Head;
        if (Down(r)) return on ? Chrome.Blue : Chrome.Pressed;
        return on ? (Hot(r) ? Chrome.ToggleHover : Chrome.Blue) : Hot(r) ? Chrome.Over : Chrome.Button;
    }
    public void IconButton(string symbol, Rectangle r, string tip, Action? click, bool on = false, bool raised = false, Color? color = null, Action? context = null)
    {
        if (on || raised || (click != null && Hot(r))) Fill(r, ControlFill(r, on, click != null), 2);
        int size = Math.Min(Math.Min(r.Height, r.Width), 16);
        Icon(symbol, r.X + (r.Width - size) / 2, r.Y + (r.Height - size) / 2, size,
            click == null ? Chrome.Dim : color ?? (on || Hot(r) ? Color.White : Chrome.Text));
        Area(r, tip, click, context: context);
    }
    public void Button(string label, Rectangle r, string tip, Action? click, bool on = false, string symbol = "", bool drop = false)
    {
        Fill(r, ControlFill(r, on, click != null), 2);
        Color ink = click == null ? Chrome.Dim : on || Hot(r) ? Color.White : Chrome.Light;
        int start = symbol == "" ? 0 : 20;
        if (symbol != "") Icon(symbol, r.X + 3, r.Y + (r.Height - 16) / 2, 16, ink);
        if (drop) Icon("drop", r.Right - 15, r.Y + (r.Height - 13) / 2, 13, ink);
        Label(label, new(r.X + start + 2, r.Y, r.Width - start - (drop ? 18 : 4), r.Height), ink, 12.5f, false, 1);
        Area(r, tip, click);
    }
    public int Tab(int x, int w, string name, string symbol, bool selected, bool focus, Action? open, string? tip = null)
    {
        Rectangle r = new(x, 0, w, 24);
        bool hot = Hot(r);
        Col(x + w - 1, 0, 24, Chrome.Border);
        if (selected)
        {
            Fill(new(x, 0, w - 1, 24), Chrome.Head);
            Fill(new(x, 0, w - 1, 2), focus ? Chrome.Active : Chrome.Highlight);
        }
        else
        {
            if (hot && open != null) Fill(new(x, 0, w - 1, 23), Chrome.TabHover);
            Rule(x, 23, w, Chrome.Border);
        }
        var ink = open == null ? Chrome.Dim : selected ? Color.White : hot ? Chrome.Light : Chrome.Quiet;
        if (symbol != "") Icon(symbol, x + 6, 5, 15, selected && focus ? Chrome.SelectionMark : ink);
        int offset = symbol == "" ? 9 : 24;
        Label(name, new(x + offset, 1, w - offset - 3, 23), ink, 12.5f, selected);
        Area(r, tip ?? name, open, panel.TabDoubleClick);
        return x + w;
    }
    public void Scrollbar(Rectangle r, int extent, int offset, Action<int> move)
    {
        if (extent <= r.Height || r.Height < 18) return;
        Fill(r, Chrome.Field);
        int height = Math.Clamp((int)((double)r.Height * r.Height / extent), 16, r.Height - 2);
        int travel = r.Height - height - 2;
        double scale = (double)(extent - r.Height) / Math.Max(1, travel);
        int y = r.Top + 1 + (int)Math.Round(offset / scale);
        var grip = new Rectangle(r.Left + 1, y, Math.Max(2, r.Width - 2), height);
        Fill(grip, Down(r) ? Chrome.ThumbPressed : Hot(r) ? Chrome.ThumbHover : Chrome.Thumb, 3);
        Area(r, "", () => move(Math.Clamp((int)((panel.MouseAt.Y - r.Y - height / 2) * scale), 0, extent - r.Height)),
            slide: (a, b, end) => move(Math.Clamp(offset + (int)Math.Round((b.Y - a.Y) * scale), 0, extent - r.Height)));
    }
}
