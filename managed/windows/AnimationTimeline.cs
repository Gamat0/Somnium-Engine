// SPDX-License-Identifier: MIT
using System.ComponentModel;

namespace Somnium.Windows;

// Trilhas e curvas são duas vistas sobre as mesmas chaves. A escala horizontal
// é sempre em segundos. A régua usa o passo fixo de 60 Hz do núcleo.
internal sealed class AnimationTimeline : Control
{
    const int LabelWidth = 158, Ruler = 27, Row = 21;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public AnimationClip Clip { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Curves { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Snap { get; set; } = true;
    public int Track { get; private set; }
    public int Selected { get; private set; } = -1;
    public double Time { get; private set; }
    public event Action<int, double, int>? Seek;
    public event Action? AddKey, RemoveKey, BeginDrag;
    public event Action<int, double, double?>? DragKey;
    public event Action<string>? Hint;
    double start, zoom = 1;
    double low, high = 1;
    int firstRow, dragging = -1;
    bool editing, scrubbing, panning;
    Point anchor;
    double originalOffset, originalValue;
    static readonly Color[] colors = [Hex("#fa8072"), Hex("#8ccf7a"), Hex("#75baff")];
    static Color Axis(int index) => index < 9 ? colors[index % 3] : Hex("#ddb876");

    public AnimationTimeline(AnimationClip clip)
    {
        Clip = clip;
        Font = Face(12);
        TabStop = true;
        DoubleBuffered = true;
        BackColor = Hex("#282828");
        ForeColor = Hex("#c4c4c4");
        AccessibleName = "Linha do tempo da animação";
        SetStyle(ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
        MouseDown += Press;
        MouseMove += MovePointer;
        MouseUp += (_, _) => EndDrag();
        MouseCaptureChanged += (_, _) => { if (!Capture) EndDrag(); };
        MouseWheel += Wheel;
        MouseLeave += (_, _) => { if (!Capture) Hint?.Invoke(""); };
    }

    int Rows => Math.Max(1, (Height - Ruler) / Row);
    double Span => Clip.Duration / zoom;
    int GraphWidth => Math.Max(1, Width - LabelWidth - 18);
    int X(double time) => LabelWidth + 9 + (int)Math.Clamp(Math.Round(GraphWidth * (time - start) / Span), -100000, 100000);
    int Y(double value) => Ruler + 15 + (int)Math.Clamp(Math.Round((high - value) / (high - low) * Math.Max(1, Height - Ruler - 35)), -100000, 100000);
    int RowY(int track) => Ruler + (Array.IndexOf(Clip.EnabledTracks, track) - firstRow) * Row + Row / 2;
    public double SnapTime(double time, bool bypass = false)
    {
        time = Math.Clamp(time, 0, Clip.Duration);
        if (!Snap || bypass || time <= 0 || time >= Clip.Duration) return time;
        return Math.Min(Clip.Duration, Math.Round(time * 60) / 60);
    }
    double AtX(int x) => start + (x - LabelWidth - 9) * Span / GraphWidth;
    double ClampOffset(double t) => Math.Clamp(t, 0, Math.Max(0, Clip.Duration - Span));
    int TrackAt(int y)
    {
        if (Curves || y < Ruler) return Track;
        int row = firstRow + (y - Ruler) / Row;
        return row < Clip.EnabledTracks.Length ? Clip.EnabledTracks[row] : -1;
    }

    public void SetPosition(int track, double time, int selected, bool reveal = true)
    {
        Track = track; Time = time; Selected = selected;
        start = ClampOffset(start);
        if (reveal && !editing)
        {
            if (time < start || time > start + Span) start = ClampOffset(time - Span * .2);
            int index = Array.IndexOf(Clip.EnabledTracks, track);
            firstRow = Math.Clamp(firstRow, Math.Max(0, index - Rows + 1), Math.Max(0, index));
            firstRow = Math.Min(firstRow, Math.Max(0, Clip.EnabledTracks.Length - Rows));
        }
        Invalidate();
    }

    public void Fit()
    {
        start = 0;
        zoom = 1;
        SetPosition(Track, Time, Selected);
    }

    void Wheel(object? sender, MouseEventArgs e)
    {
        if (e.X < LabelWidth && !Curves)
        {
            firstRow = Math.Clamp(firstRow - Math.Sign(e.Delta) * 2, 0, Math.Max(0, Clip.EnabledTracks.Length - Rows));
        }
        else
        {
            double at = AtX(e.X);
            zoom = Math.Clamp(zoom * Math.Pow(1.25, e.Delta / 120.0), 1, Math.Max(1, Math.Min(10000, Clip.Duration * 60)));
            start = ClampOffset(start + at - AtX(e.X));
        }
        Invalidate();
    }

    int HitKey(int track, int x, int y)
    {
        if (track < 0 || x < LabelWidth || y < Ruler) return -1;
        int result = -1;
        double distance = 81;
        foreach (var index in Clip.Lane(track))
        {
            var key = Clip.Keys[index];
            double dx = X(key.Time) - x;
            if (dx < -9) continue;
            if (dx > 9) break;
            double dy = (Curves ? Y(key.Value) : RowY(track)) - y;
            double d = dx * dx + dy * dy;
            if (d < distance) { distance = d; result = index; }
        }
        return result;
    }

    void Press(object? sender, MouseEventArgs e)
    {
        Focus();
        anchor = e.Location;
        if (e.Button == MouseButtons.Middle)
        {
            originalOffset = start; panning = Capture = true;
            return;
        }
        int track = TrackAt(e.Y);
        if (track < 0) return;
        int key = HitKey(track, e.X, e.Y);
        if (e.Button == MouseButtons.Right)
        {
            if (key >= 0) Seek?.Invoke(track, Clip.Keys[key].Time, key);
            else if (e.X >= LabelWidth) Seek?.Invoke(track, SnapTime(AtX(e.X)), -1);
            var menu = new ContextMenuStrip { Font = Face(12.5f), ShowImageMargin = false };
            menu.Items.Add(key >= 0 ? "Duplicar chave" : "Inserir chave", null, (_, _) => AddKey?.Invoke());
            if (key >= 0) menu.Items.Add("Remover chave", null, (_, _) => RemoveKey?.Invoke());
            menu.Items.Add("Enquadrar linha do tempo", null, (_, _) => Fit());
            menu.Closed += (_, _) => BeginInvoke(menu.Dispose);
            menu.Show(this, e.Location);
            return;
        }
        if (e.Button != MouseButtons.Left) return;
        if (key >= 0)
        {
            var item = Clip.Keys[key];
            Seek?.Invoke(track, item.Time, key);
            dragging = key; originalValue = item.Value; Capture = true;
            return;
        }
        if (e.X < LabelWidth)
        {
            Seek?.Invoke(track, Time, Clip.At(track, Time));
            return;
        }
        double t = SnapTime(AtX(e.X), ModifierKeys.HasFlag(Keys.Shift));
        Seek?.Invoke(track, t, Clip.At(track, t));
        if (e.Clicks == 2 && e.Y >= Ruler) AddKey?.Invoke();
        else scrubbing = Capture = true;
    }

    void EndDrag()
    {
        var updated = editing;
        dragging = -1;
        panning = editing = scrubbing = false;
        if (Capture) Capture = false;
        if (updated) Invalidate();
    }

    void MovePointer(object? sender, MouseEventArgs e)
    {
        if (panning)
        {
            start = ClampOffset(originalOffset - (e.X - anchor.X) * Span / GraphWidth);
            Invalidate();
            return;
        }
        double t = SnapTime(AtX(e.X), ModifierKeys.HasFlag(Keys.Shift));
        if (scrubbing)
        {
            Seek?.Invoke(Track, t, Clip.At(Track, t));
            return;
        }
        if (dragging >= 0)
        {
            if (!editing)
            {
                if (Math.Abs(e.X - anchor.X) < 2 && (!Curves || Math.Abs(e.Y - anchor.Y) < 2)) return;
                BeginDrag?.Invoke();
                editing = true;
            }
            double delta = (anchor.Y - e.Y) * (high - low) / Math.Max(1, Height - Ruler - 35);
            DragKey?.Invoke(dragging, t, Curves ? Math.Round(Math.Clamp(originalValue + delta, -1e6, 1e6), 5) : null);
            return;
        }
        int index = HitKey(TrackAt(e.Y), e.X, e.Y);
        Cursor = index >= 0 ? Cursors.SizeAll : e.Y < Ruler && e.X >= LabelWidth ? Cursors.VSplit : Cursors.Default;
        if (index >= 0)
        {
            var key = Clip.Keys[index];
            Hint?.Invoke($"{AnimationClip.Labels[key.Track]}   •   {key.Time:0.###} s   •   {key.Value:0.####}   •   {AnimationClip.CurveLabels[key.Ease]}");
        }
        else Hint?.Invoke("");
    }

    void DrawKey(Graphics g, int x, int y, int index)
    {
        bool active = index == Selected;
        int radius = active ? 6 : 5;
        Point[] poly = [new(x, y - radius), new(x + radius, y), new(x, y + radius), new(x - radius, y)];
        using var brush = new SolidBrush(active ? Hex("#74c8ff") : Hex("#c9c9c9"));
        g.FillPolygon(brush, poly);
        g.DrawPolygon(Pens.Black, poly);
    }

    void DrawCurve(Graphics g)
    {
        var lane = Clip.Lane(Track);
        if (!editing)
        {
            low = high = Clip.Sample(Track, Time);
            foreach (int i in lane)
            {
                low = Math.Min(low, Clip.Keys[i].Value);
                high = Math.Max(high, Clip.Keys[i].Value);
            }
            double pad = high - low < 1e-8 ? 1 : (high - low) * .11;
            low -= pad; high += pad;
        }
        PaintText(g, AnimationClip.Labels[Track], new Rectangle(9, Ruler + 3, LabelWidth - 14, 22), 13, Axis(Track), true);
        using var grid = new Pen(Hex("#444444"));
        for (int i = 0; i <= 4; i++)
        {
            double value = low + i * (high - low) / 4;
            int y = Y(value);
            PaintText(g, value.ToString("0.####"), new Rectangle(15, y - 10, LabelWidth - 24, 19), 11, ForeColor,
                false, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            g.DrawLine(grid, LabelWidth, y, Width, y);
        }
        var saved = g.Save();
        g.SetClip(new Rectangle(LabelWidth, Ruler, Width - LabelWidth, Height - Ruler));
        using var ink = new Pen(Axis(Track), 1.5f);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var points = new Point[GraphWidth + 1];
        for (int i = 0; i < points.Length; i++)
        {
            int x = LabelWidth + 9 + i;
            points[i] = new Point(x, Y(Clip.Sample(Track, AtX(x))));
        }
        g.DrawLines(ink, points);
        foreach (int i in lane)
        {
            var key = Clip.Keys[i];
            if (key.Time >= start && key.Time <= start + Span) DrawKey(g, X(key.Time), Y(key.Value), i);
        }
        g.Restore(saved);
    }

    void DrawRows(Graphics g)
    {
        using var line = new Pen(Hex("#242424"));
        using var indicator = new SolidBrush(Color.Transparent);
        for (int i = firstRow; i < Math.Min(Clip.EnabledTracks.Length, firstRow + Rows); i++)
        {
            int track = Clip.EnabledTracks[i], y = RowY(track);
            if (track == Track) Round(g, Hex("#305673"), new Rectangle(0, y - 10, LabelWidth - 1, 20), 1);
            indicator.Color = Axis(track); g.FillRectangle(indicator, 5, y - 5, 2, 10);
            PaintText(g, AnimationClip.Labels[track], new Rectangle(13, y - 10, 95, 20), 12, ForeColor);
            PaintText(g, Clip.Sample(track, Time).ToString("0.###"), new Rectangle(103, y - 10, 49, 20), 11, ForeColor,
                false, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            g.DrawLine(line, 0, y + 10, Width, y + 10);
            foreach (int n in Clip.Lane(track))
            {
                var key = Clip.Keys[n];
                if (key.Time >= start && key.Time <= start + Span) DrawKey(g, X(key.Time), y, n);
            }
        }
        if (Rows < Clip.EnabledTracks.Length)
        {
            float size = (Height - Ruler) / (float)Clip.EnabledTracks.Length;
            Round(g, Hex("#767676"), new RectangleF(Width - 6, Ruler + firstRow * size, 5, Rows * size), 2);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Height < 90 || Width < LabelWidth + 40) return;
        var g = e.Graphics;
        g.Clear(BackColor);
        using var title = new SolidBrush(Hex("#393939"));
        using var lane = new SolidBrush(Hex("#343434"));
        using var light = new Pen(Hex("#3e3e3e"));
        using var dark = new Pen(Hex("#232323"));
        g.FillRectangle(title, 0, 0, Width, Ruler);
        g.FillRectangle(lane, 0, Ruler, LabelWidth, Height - Ruler);
        g.DrawLine(dark, 0, Ruler, Width, Ruler);
        g.DrawLine(dark, LabelWidth, 0, LabelWidth, Height);
        PaintText(g, Curves ? "Curva" : "Propriedade", new Rectangle(9, 0, LabelWidth - 10, Ruler), 12, ForeColor, true);

        double raw = Span * 76 / GraphWidth;
        double unit = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        double step = unit * (raw / unit < 1.5 ? 1 : raw / unit < 3 ? 2 : raw / unit < 7 ? 5 : 10);
        int major = (int)Math.Ceiling(start / step) * 5;
        for (int n = major - 4; n * step / 5 <= start + Span + 1e-9; n++)
        {
            double t = n * step / 5;
            if (t < start || n < 0) continue;
            int x = X(t);
            if (n % 5 == 0)
            {
                g.DrawLine(light, x, Ruler - 6, x, Height);
                string label = t.ToString(step < .01 ? "0.####" : "0.##") + "s";
                PaintText(g, label, new Rectangle(Math.Min(x + 2, Width - 56), 0, 64, Ruler - 4), 11, ForeColor);
            }
            else g.DrawLine(Pens.DimGray, x, Ruler - 5, x, Ruler);
        }
        if (Curves) DrawCurve(g); else DrawRows(g);
        if (Time >= start && Time <= start + Span)
        {
            int x = X(Time);
            using var cursor = new Pen(Hex("#77c3ff"));
            g.DrawLine(cursor, x, Ruler - 8, x, Height);
            using var fill = new SolidBrush(cursor.Color);
            g.FillPolygon(fill, new Point[] { new(x - 5, Ruler - 11), new(x + 5, Ruler - 11), new(x, Ruler - 4) });
        }
    }
}
