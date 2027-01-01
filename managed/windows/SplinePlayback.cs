// SPDX-License-Identifier: MIT
using static Somnium.Windows.ModelingEditor;

namespace Somnium.Windows;

internal sealed class SplineTrack : Control
{
    internal double Fraction;
    internal event Action<double>? Changed;
    public SplineTrack()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
        AccessibleName = "Posição de prévia na curva";
        AccessibleRole = AccessibleRole.Slider;
        BackColor = Hex("#383838");
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        int y = Height / 2;
        float x = 9 + (float)Fraction * (Width - 18);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Round(g, Hex("#222222"), new(8, y - 2, Width - 16, 4), 2);
        Round(g, Hex("#76a6d4"), new(8, y - 2, x - 7, 4), 2);
        using var fill = new SolidBrush(Hex("#e2e7ed"));
        g.FillEllipse(fill, x - 5, y - 5, 10, 10);
    }
    void Set(int x)
    {
        Fraction = Math.Clamp((double)(x - 9) / Math.Max(1, Width - 18), 0, 1);
        Changed?.Invoke(Fraction); Invalidate();
    }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Capture = true; Set(e.X); }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (Capture) Set(e.X); }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); Capture = false; }
}

internal sealed partial class SplineEditor
{
    readonly System.Windows.Forms.Timer timer = new() { Interval = 30 };
    readonly Stopwatch playback = new();
    Button play = null!;
    SplineTrack timeline = null!;
    Label timeLabel = null!;
    bool returning;

    void SetupTransport(int width, int y)
    {
        var transport = this.Add(new Panel { Size = new(width, 36), BackColor = Body }, 0, y);
        transport.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        play = ButtonAt(transport, "Reproduzir", 8, 5, 90, Play, "Reproduzir ou pausar o marcador   •   Espaço");
        ButtonAt(transport, "Parar", 100, 5, 60, Stop, "Voltar ao início e ocultar o marcador");
        timeline = transport.Add(new SplineTrack { Size = new(width - 379, 28) }, 170, 4);
        timeline.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        timeLabel = transport.Add(Caption("", 202, 33, Sub, 12), width - 195, 1);
        timeLabel.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        timeline.Changed += SetTime;
        timer.Tick += (_, _) =>
        {
            double seconds = playback.Elapsed.TotalSeconds;
            playback.Restart(); Advance(seconds);
        };
        Disposed += (_, _) => timer.Dispose();
    }
    void Play()
    {
        if (timer.Enabled)
        {
            timer.Stop(); playback.Stop(); play.Text = "Continuar"; Active(play, false); return;
        }
        if (View.Phase >= 1 && !returning || View.Phase <= 0 && returning) { View.Phase = 0; returning = false; }
        View.Moving = true; play.Text = "Pausar"; Active(play, true);
        playback.Restart(); timer.Start(); View.Focus();
    }
    void Stop()
    {
        timer.Stop(); playback.Reset(); play.Text = "Reproduzir"; Active(play, false);
        View.Moving = false; returning = false; View.Phase = 0;
        UpdateTime();
        View.Invalidate();
    }
    internal void SetTime(double fraction)
    {
        View.Moving = true;
        View.Phase = Math.Clamp(fraction, 0, 1);
        UpdateTime();
        View.Invalidate();
    }
    internal void Advance(double seconds)
    {
        var p = View.Placement;
        double t = returning ? 2 - View.Phase : View.Phase;
        t += Math.Max(0, seconds) / p.Duration;
        double cycle = p.PingPong ? 2 : 1;
        if (p.Loop) t %= cycle;
        else if (t >= cycle)
        {
            t = cycle; timer.Stop(); playback.Reset(); play.Text = "Reproduzir"; Active(play, false);
        }
        returning = p.PingPong && t > 1;
        SetTime(returning ? 2 - t : t);
    }
    void UpdateTime()
    {
        timeline.Fraction = View.Phase; timeline.Invalidate();
        double length = View.Samples.Length * View.Phase;
        timeLabel.Text = $"{View.Phase * View.Placement.Duration:0.00} / {View.Placement.Duration:0.##} s     ·     {length:0.00} u";
    }
}
