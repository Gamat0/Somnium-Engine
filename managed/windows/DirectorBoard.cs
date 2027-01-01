// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

// Régua de tempo compartilhada por todas as faixas. A seleção e o arraste
// permanecem locais ao controle até a confirmação com o botão do mouse.
internal sealed partial class DirectorBoard : Control
{
    const int LabelWidth = 185, TopBar = 27, RowHeight = 41;
    const double MinDuration = DirectorCompiler.Minimum;
    enum Drag { None, Pan, Seek, Move, Left, Right, Shot }
    readonly DirectorEditor owner;
    readonly DirectorSession session;
    static readonly Color Letters = Hex("#ededed"), Quiet = Hex("#c1c1c1"),
        Head = Hex("#78c4fb"), Bronze = Hex("#c08b56"), Blue = Hex("#4e8abe");
    int first;
    double left, zoom = 1;
    int Count => session.Data.Tracks.Length + (session.Data.Camera != null ? 1 : 0);
    int VisibleRows => Math.Max(1, (Height - TopBar) / RowHeight);
    int PlotWidth => Math.Max(1, Width - LabelWidth - 12);
    double Span => session.Data.Duration / zoom;
    double MaxZoom => Math.Max(1, Math.Min(5000, session.Data.Duration / .08));
    int X(double time) => LabelWidth + (int)Math.Round((time - left) / Span * PlotWidth);
    double Time(int x) => left + (x - LabelWidth) * Span / PlotWidth;
    DirectorTrack? TrackAt(int index)
    {
        if (session.Data.Camera != null) index--;
        return index >= 0 && index < session.Data.Tracks.Length ? session.Data.Tracks[index] : null;
    }
    bool IsCamera(int row) => row == 0 && session.Data.Camera != null;
    Drag drag;
    Point pressed;
    int firstAtPress;
    double leftAtPress;
    DirectorBlock? ghost;
    DirectorShot? pendingShot;
    bool moved;
    public bool Dragging => drag != Drag.None;

    public DirectorBoard(DirectorEditor owner, DirectorSession session)
    {
        this.owner = owner;
        this.session = session;
        DoubleBuffered = ResizeRedraw = TabStop = true;
        BackColor = Hex("#232323");
        AccessibleName = "Sequência de faixas e tomadas";
        SetStyle(ControlStyles.Selectable | ControlStyles.StandardDoubleClick, true);
    }

    void Constrain()
    {
        zoom = Math.Clamp(zoom, 1, MaxZoom);
        left = Math.Clamp(left, 0, Math.Max(0, session.Data.Duration - Span));
        first = Math.Clamp(first, 0, Math.Max(0, Count - VisibleRows));
    }
    public void Fit()
    {
        zoom = 1;
        Reveal(true);
    }
    public void Reveal(bool selection)
    {
        Constrain();
        if (selection)
        {
            int row = session.Camera != null ? 0 : Array.FindIndex(session.Data.Tracks, t => t.Id == session.Lane)
                + (session.Data.Camera == null ? 0 : 1);
            if (row >= 0) first = Math.Clamp(first, Math.Max(0, row - VisibleRows + 1), row);
        }
        if (session.Cursor < left || session.Cursor > left + Span)
            left = session.Cursor - Span * .12;
        Constrain();
        Invalidate();
    }
    public void Magnify(double step, int? focusX = null)
    {
        int focus = focusX ?? Math.Clamp(X(session.Cursor), LabelWidth, LabelWidth + PlotWidth);
        double before = Time(focus);
        zoom = Math.Clamp(zoom * step, 1, MaxZoom);
        left += before - Time(focus);
        Constrain();
        Invalidate();
    }
    public void ScrollTracks(int rows)
    {
        first += rows;
        Constrain();
        Invalidate();
    }
    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (session != null) Constrain();
    }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (drag != Drag.None) return;
        if (e.X < LabelWidth || ModifierKeys.HasFlag(Keys.Shift))
            ScrollTracks(-Math.Sign(e.Delta));
        else Magnify(Math.Pow(1.25, e.Delta / 120.0), e.X);
    }
    static void Fill(Graphics g, Color color, int x, int y, int w, int h)
    {
        if (w < 1 || h < 1) return;
        using var brush = new SolidBrush(color);
        g.FillRectangle(brush, x, y, w, h);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        if (Width < LabelWidth || Height < TopBar) return;
        int rows = Math.Max(0, (Height - TopBar + RowHeight - 1) / RowHeight);
        int last = Math.Min(Count, first + rows);
        Fill(g, Hex("#2e2e2e"), 0, 0, LabelWidth - 1, Height);
        Fill(g, Hex("#353535"), 0, 0, Width, TopBar - 1);
        for (int row = first; row < last; row++)
        {
            int y = TopBar + (row - first) * RowHeight;
            var track = TrackAt(row);
            var id = track?.Id ?? DirectorSession.CameraRow;
            bool selected = session.Lane == id;
            var bg = selected ? Hex("#303c46") : (row & 1) == 1 ? Hex("#2c2c2c") : Hex("#272727");
            Fill(g, bg, LabelWidth, y, Width - LabelWidth, RowHeight - 1);
            Fill(g, selected ? Hex("#2c5d87") : Hex("#383838"), 0, y, LabelWidth - 1, RowHeight - 1);
            bool enabled = track?.Enabled ?? session.Data.Camera!.Enabled;
            var accent = enabled ? (track != null ? Blue : Bronze) : Hex("#808080");
            Fill(g, accent, 0, y, 3, RowHeight - 1);
            using var outline = new Pen(enabled ? Letters : Quiet);
            g.DrawRectangle(outline, 10, y + 14, 11, 11);
            if (enabled) g.DrawLines(outline, new Point[] { new(12, y + 19), new(15, y + 23), new(20, y + 16) });
            string target = track?.Target ?? session.Data.Camera!.Target;
            string label = track?.Label ?? session.Data.Camera!.Label;
            var tint = enabled ? Letters : Quiet;
            string details = track is { } t ? t.Blocks.Length + (t.Blocks.Length == 1 ? " bloco" : " blocos")
                : $"Câmera   ·   {session.Data.Camera!.Shots.Length} tomadas";
            if (session.Entity(target) == null) { details = "Destino ausente"; tint = Hex("#ffb480"); }
            PaintText(g, label, new Rectangle(27, y + 3, LabelWidth - 33, 18), 12.5f, tint, selected);
            PaintText(g, details, new Rectangle(27, y + 20, LabelWidth - 33, 16), 11.5f, selected ? Letters : Quiet);
        }
        DrawGrid(g);
        if (Count == 0)
        {
            PaintText(g, "Adicione uma faixa de objeto ou de câmera para começar.", new Rectangle(LabelWidth + 23, TopBar + 30, PlotWidth - 35, 32), 14, Quiet);
        }
        for (int row = first; row < last; row++)
        {
            int y = TopBar + (row - first) * RowHeight;
            if (TrackAt(row) is { } track)
            {
                foreach (var block in track.Blocks)
                    DrawBlock(g, track, block, y, false);
                if (ghost != null && session.Track == track) DrawBlock(g, track, ghost, y, true);
            }
            else if (IsCamera(row)) DrawShots(g, session.Data.Camera!, y);
        }
        string count = Count > VisibleRows ? $"{first + 1}–{Math.Min(Count, first + VisibleRows)} de {Count}" : $"{Count} {(Count == 1 ? "faixa" : "faixas")}";
        PaintText(g, count, new Rectangle(8, 0, 93, TopBar), 12, Quiet);
        PaintText(g, $"{zoom:0.##}×", new Rectangle(105, 0, 70, TopBar), 11.5f, Quiet, false, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        if (Count > VisibleRows)
        {
            int h = Height - TopBar;
            Fill(g, Hex("#969696"), LabelWidth - 5, TopBar + h * first / Count, 3, Math.Max(4, h * VisibleRows / Count));
        }
        int cursor = X(pendingShot?.Time ?? ghost?.Start ?? session.Cursor);
        if (cursor >= LabelWidth && cursor < Width)
        {
            using var head = new SolidBrush(Head);
            g.FillRectangle(head, cursor, 17, 1, Height - 17);
            g.FillPolygon(head, new Point[] { new(cursor - 5, 2), new(cursor + 5, 2), new(cursor + 5, 15), new(cursor, 20), new(cursor - 5, 15) });
        }
        if (zoom > 1)
            Fill(g, Hex("#759ec1"), LabelWidth + (int)(left / session.Data.Duration * PlotWidth), Height - 3,
                Math.Max(4, (int)(PlotWidth / zoom)), 3);
    }
    void DrawGrid(Graphics g)
    {
        double target = 82 * Span / PlotWidth;
        double basis = Math.Pow(10, Math.Floor(Math.Log10(target)));
        double tick = (target / basis <= 1 ? 1 : target / basis <= 2 ? 2 : target / basis <= 5 ? 5 : 10) * basis;
        int digits = Math.Clamp((int)Math.Ceiling(-Math.Log10(tick)), 0, 5);
        using var line = new Pen(Hex("#464646"));
        using var minor = new Pen(Hex("#575757"));
        for (double t = Math.Floor(left / tick) * tick; t <= left + Span + tick * .001; t += tick)
        {
            int x = X(t);
            if (x >= LabelWidth)
            {
                g.DrawLine(line, x, 17, x, Height);
                if (x < Width - 36)
                    PaintText(g, t.ToString("F" + digits) + " s", new Rectangle(x + 2, 1, 85, 19), 11.5f, Quiet);
            }
            for (int i = 1; i < 5; ++i)
            {
                x = X(t + tick * i / 5);
                if (x >= LabelWidth && x <= Width - 10) g.DrawLine(minor, x, 21, x, 25);
            }
        }
    }
    void DrawBlock(Graphics g, DirectorTrack track, DirectorBlock block, int y, bool dragging)
    {
        int x = X(block.Start), end = Math.Max(x + 3, X(block.End));
        int a = Math.Max(x, LabelWidth), z = Math.Min(end, Width);
        if (z <= a) return;
        bool chosen = session.Item == block.Id;
        bool overlap = dragging && track.Blocks.Any(b => b.Id != block.Id &&
            b.End > block.Start + DirectorCompiler.Epsilon && b.Start < block.End - DirectorCompiler.Epsilon);
        Color color = overlap ? Hex("#a04143") : dragging ? Hex("#5184a7") :
            !track.Enabled ? Hex("#494949") : chosen ? Hex("#345f83") : Hex("#364f65");
        Fill(g, color, a, y + 4, z - a - 1, RowHeight - 9);
        Fill(g, track.Enabled ? Blue : Quiet, a, y + 4, z - a - 1, 3);
        if (block.Passes > 1 && (end - x) / block.Passes > 4)
        {
            using var dash = new Pen(Color.FromArgb(90, Letters)) { DashStyle = DashStyle.Dot };
            for (int r = 1; r < block.Passes; ++r)
            {
                int k = X(block.Start + block.Duration * r / block.Passes);
                if (k > a && k < z) g.DrawLine(dash, k, y + 9, k, y + RowHeight - 7);
            }
        }
        if (z - a > 22)
        {
            string title = dragging ? $"{block.Start:0.000} s   •   {block.Duration:0.000} s" :
                (block.Reverse ? "◀  " : "") + block.Name + (block.Repeats > 1 ? $"   ×{block.Repeats}" : "");
            PaintText(g, title, new Rectangle(a + 5, y + 6, z - a - 11, RowHeight - 11), 12, Letters, chosen);
        }
        if (chosen)
        {
            using var edge = new Pen(overlap ? Color.Salmon : Letters);
            g.DrawRectangle(edge, a, y + 4, Math.Max(1, z - a - 2), RowHeight - 10);
            if (x >= LabelWidth) Fill(g, Letters, x + 2, y + 15, 2, 10);
            if (end < Width && end - x > 10) Fill(g, Letters, end - 5, y + 15, 2, 10);
        }
    }
    void DrawShots(Graphics g, DirectorCamera camera, int y)
    {
        var shots = camera.Shots;
        for (int i = 0; i < shots.Length; ++i)
        {
            var shot = shots[i];
            int x = X(shot.Time), a = Math.Max(x, LabelWidth);
            int z = Math.Min(Width, X(i == shots.Length - 1 ? session.Data.Duration : shots[i + 1].Time));
            bool selected = shot.Id == session.Item;
            if (x > Width || z < LabelWidth) continue;
            if (shot.Ease != "step" && shot.Blend > 0)
            {
                double start = Math.Max(i > 0 ? shots[i - 1].Time : 0, shot.Time - shot.Blend);
                int k = Math.Max(LabelWidth, X(start));
                using var hatch = new HatchBrush(HatchStyle.ForwardDiagonal, Color.FromArgb(100, Bronze), Color.Transparent);
                if (x > k) g.FillRectangle(hatch, k, y + 5, x - k, 30);
            }
            Fill(g, !camera.Enabled ? Hex("#494949") : selected ? Hex("#845933") : Hex("#584737"), a, y + 5, z - a - 1, 30);
            Fill(g, camera.Enabled ? Bronze : Quiet, a, y + 5, z - a - 1, 3);
            if (z - a > 26)
                PaintText(g, shot.Name, new Rectangle(a + 8, y + 5, z - a - 13, 30), 12, Letters, selected);
            if (selected && z > a)
            {
                using var pen = new Pen(Letters);
                g.DrawRectangle(pen, a, y + 5, Math.Max(1, z - a - 2), 29);
            }
            if (x >= LabelWidth) Diamond(g, x, y + 20, selected ? Color.White : Bronze);
        }
        if (pendingShot != null) Diamond(g, X(pendingShot.Time), y + 20, Head);
    }
    static void Diamond(Graphics g, int x, int y, Color color)
    {
        using var brush = new SolidBrush(color);
        g.FillPolygon(brush, new Point[] { new(x, y - 6), new(x + 6, y), new(x, y + 6), new(x - 6, y) });
    }
    double Snap(double value) => owner.Snap && !ModifierKeys.HasFlag(Keys.Shift) ? Math.Round(value * 60) / 60 : value;
    double CursorTime(int x) => Math.Clamp(Snap(Time(x)), 0, session.Data.Duration);
    Drag HitBlock(int x, DirectorBlock block)
    {
        int a = X(block.Start), z = X(block.End);
        if (x < a || x > Math.Max(z, a + 2)) return Drag.None;
        if (z - a > 16)
        {
            if (x - a < 6) return Drag.Left;
            if (z - x <= 6) return Drag.Right;
        }
        return Drag.Move;
    }
    (string lane, string item, Drag mode) Hit(Point point)
    {
        int row = point.Y < TopBar ? -1 : first + (point.Y - TopBar) / RowHeight;
        if (IsCamera(row))
        {
            var shots = session.Data.Camera!.Shots;
            var shot = point.X < LabelWidth ? null : shots.LastOrDefault(s => X(s.Time) <= point.X + 3);
            return (DirectorSession.CameraRow, shot?.Id ?? "", shot == null ? Drag.Seek : Drag.Shot);
        }
        if (TrackAt(row) is { } track)
        {
            if (point.X >= LabelWidth)
                for (int i = track.Blocks.Length - 1; i >= 0; --i)
                {
                    var block = track.Blocks[i];
                    var mode = HitBlock(point.X, block);
                    if (mode != Drag.None) return (track.Id, block.Id, mode);
                }
            return (track.Id, "", Drag.Seek);
        }
        return ("", "", Drag.Seek);
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        pressed = e.Location;
        moved = false;
        if (e.Button == MouseButtons.Middle)
        {
            drag = Drag.Pan;
            firstAtPress = first; leftAtPress = left;
            Cursor = Cursors.SizeAll;
            Capture = true;
            return;
        }
        if (e.Button != MouseButtons.Left && e.Button != MouseButtons.Right) return;
        var (lane, item, mode) = Hit(e.Location);
        if (lane != "")
        {
            double? time = e.X >= LabelWidth ? CursorTime(e.X) : null;
            owner.Choose(lane, item, time);
            if (e.X < LabelWidth)
            {
                if (e.X is >= 6 and <= 25 && e.Button == MouseButtons.Left) owner.ToggleLane();
                return;
            }
        }
        else if (e.X >= LabelWidth) owner.Seek(CursorTime(e.X));
        else return;
        if (e.Button != MouseButtons.Left) return;
        if (e.Clicks > 1)
        {
            if (session.Block != null && lane != "") owner.EditKeys();
            else if (lane != "" && item == "") owner.InsertItem();
            return;
        }
        drag = mode;
        Capture = true;
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (drag == Drag.None)
        {
            Cursor = Hit(e.Location).mode switch
            {
                Drag.Left or Drag.Right => Cursors.SizeWE,
                Drag.Move or Drag.Shot => Cursors.Hand,
                _ => Cursors.Default
            };
            return;
        }
        int dx = e.X - pressed.X;
        if (drag == Drag.Pan)
        {
            first = firstAtPress - (e.Y - pressed.Y) / RowHeight;
            left = leftAtPress - dx * Span / PlotWidth;
            Constrain(); Invalidate(); return;
        }
        if (drag == Drag.Seek) { owner.Seek(CursorTime(e.X)); return; }
        if (!moved && Math.Abs(dx) < 3) return;
        moved = true;
        double delta = dx * Span / PlotWidth;
        if (drag == Drag.Shot && session.Shot is { } shot)
            pendingShot = shot with { Time = Math.Clamp(Snap(shot.Time + delta), 0, session.Data.Duration) };
        else if (session.Block is { } b)
        {
            double start = b.Start, end = b.End;
            if (drag == Drag.Left) start = Math.Clamp(Snap(start + delta), 0, Math.Max(0, end - MinDuration));
            else if (drag == Drag.Right) end = Math.Clamp(Snap(end + delta), start + MinDuration, DirectorCompiler.Maximum);
            else
            {
                start = Math.Clamp(Snap(start + delta), 0, Math.Max(0, session.Data.Duration - b.Duration));
                end = start + b.Duration;
            }
            ghost = b with { Start = start, Duration = Math.Max(MinDuration, end - start) };
        }
        Invalidate();
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        var block = ghost;
        var shot = pendingShot;
        CancelDrag();
        if (block != null) owner.Run(() => session.EditBlock(block));
        else if (shot != null) owner.Run(() => session.PutShot(shot));
        base.OnMouseUp(e);
    }
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        if (!Capture) CancelDrag();
        base.OnMouseCaptureChanged(e);
    }
    public void CancelDrag()
    {
        drag = Drag.None; ghost = null; pendingShot = null;
        if (Capture) Capture = false;
        Cursor = Cursors.Default;
        Invalidate();
    }
}
