// SPDX-License-Identifier: MIT
using static Somnium.Windows.PlayTestUi;

namespace Somnium.Windows;

// A janela de jogo recebe eventos próprios. Não há captura global nem síntese de teclas.
// A reprodução encaminha os pacotes gravados exclusivamente ao processo do simulador.
internal sealed class PlayTestPlayer : Form
{
    readonly PlayTestProject source;
    readonly PlayTestCase item;
    readonly bool recording;
    readonly int remaining;
    readonly Surface bar = new() { BackColor = Chrome.Field }, canvas = new() { BackColor = Color.Black };
    readonly DirectView view = new() { Name = "game" };
    readonly Label mode, stats = Caption("", 490, 35, Chrome.Text, 12.5f),
        note = Caption("", 780, 28, Chrome.Text, 12);
    readonly Button pause, finish, cancel;
    readonly GameInput input = new();
    readonly Stopwatch clock = new();
    readonly System.Windows.Forms.Timer timer = new() { Interval = 10 };
    readonly HudLayer hud = new();
    PlayTestRun? run;
    SceneRenderer? gpu;
    bool ready, paused, working, stopping, closed, redraw, havePad = true;
    double last, budget;
    public PlayTestCase? Recording { get; private set; }
    public PlayTestReport? Report { get; private set; }
    public string? Notice { get; private set; }
    public string? Failure { get; private set; }

    internal bool Receiving => recording && ready && !paused && !stopping && !closed && Visible &&
        WindowState != FormWindowState.Minimized && ActiveForm == this && view.Focused;

    public PlayTestPlayer(PlayTestProject project, PlayTestCase test, bool capture, int available)
    {
        source = project;
        item = test;
        recording = capture;
        remaining = available;
        Text = "Somnium   /   " + (capture ? "Gravar" : "Reproduzir") + "   /   " + test.Name;
        InitWindow(this, new Size(1064, 664), new Size(770, 480));
        Controls.AddRange([bar, canvas, note]);
        canvas.Controls.Add(view);
        mode = bar.Add(Caption(capture ? "GRAVAÇÃO" : "REPRODUÇÃO", 106, 35,
            capture ? Chrome.Error : Success, 12.5f, true), 32, 3);
        bar.Paint += (_, e) =>
        {
            if (recording)
            {
                using var brush = new SolidBrush(paused ? Chrome.Dim : Chrome.Error);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.FillEllipse(brush, 13, 15, 10, 10);
            }
            else Symbols.Draw(e.Graphics, "play", 10, 12, 16, Success);
        };
        bar.Add(stats, 146, 3);
        pause = bar.Add(Command("Pausar", 89, () => Pause(!paused)), 0, 8);
        finish = bar.Add(Command("Concluir", 94, RequestFinish, true), 0, 8);
        cancel = bar.Add(Command(capture ? "Descartar" : "Interromper", 105, () => Close()), 0, 8);
        pause.Enabled = finish.Enabled = false;
        finish.Visible = capture;
        stats.Text = "Preparando o jogo…";
        note.Text = capture
            ? "Grava teclas, texto, mouse e controles nesta área de jogo   ·   Esc pausa   ·   F8 conclui"
            : "As entradas vêm do roteiro. O teste não lê o teclado, o mouse ou o controle para jogar.";
        view.MouseDown += MousePress;
        view.MouseMove += MouseMotion;
        view.MouseUp += MouseRelease;
        view.MouseLeave += (_, _) => ClearMouse();
        view.KeyDown += KeyPressInGame;
        input.Connect(view, RecordingFocus);
        view.KeyUp += (_, e) => { if (Receiving) input.Release(e.KeyCode); };
        view.PreviewKeyDown += (_, e) =>
        {
            if (e.KeyCode is Keys.Up or Keys.Down or Keys.Left or Keys.Right or Keys.Tab or Keys.Space or Keys.Enter or Keys.Escape)
                e.IsInputKey = true;
        };
        view.LostFocus += (_, _) => input.Clear();
        Deactivate += (_, _) => { if (ready && !closed) Pause(true); };
        Resize += (_, _) => { FitView(); if (ready && WindowState == FormWindowState.Minimized) Pause(true); };
        timer.Tick += Frame;
        Shown += Begin;
        FitView();
    }

    void FitView()
    {
        int w = ClientSize.Width, h = ClientSize.Height;
        if (w <= 0 || h <= 70) return;
        bar.SetBounds(0, 0, w, 42);
        cancel.Left = w - 116;
        finish.Left = cancel.Left - 100;
        pause.Left = (recording ? finish.Left : cancel.Left) - 95;
        stats.Width = Math.Max(20, pause.Left - stats.Left - 6);
        note.SetBounds(13, h - 28, w - 26, 28);
        canvas.SetBounds(0, 43, w, h - 72);
        double aspect = source.Source.N("width", 1280) / Math.Max(1, source.Source.N("height", 720));
        int width = Math.Max(2, Math.Min(canvas.Width, (int)Math.Round(canvas.Height * aspect)));
        int height = Math.Max(2, Math.Min(canvas.Height, (int)Math.Round(width / aspect)));
        view.SetBounds((canvas.Width - width) / 2, (canvas.Height - height) / 2, width, height);
        redraw = true;
    }

    async void Begin(object? sender, EventArgs e)
    {
        try
        {
            run = new PlayTestRun(source, item, recording, remaining);
            gpu = new SceneRenderer(view.Handle, view.Width, view.Height, Path.Combine(Root, "Shaders"),
                Environment.GetCommandLineArgs().Contains("--warp"));
            gpu.Warning += message => { note.ForeColor = Chrome.Error; note.Text = message; };
            await run.StartAsync();
            if (closed) return;
            ready = pause.Enabled = true;
            view.Focus();
            if (ActiveForm != this || !view.Focused) Pause(true);
            Draw();
            clock.Restart();
            last = budget = 0;
            timer.Start();
        }
        catch (Exception ex) { Fail(ex); }
    }

    void Draw()
    {
        if (closed || run == null || gpu == null || WindowState == FormWindowState.Minimized) return;
        var game = run.Game;
        if (gpu.Width != view.Width || gpu.Height != view.Height) gpu.Resize(view.Width, view.Height);
        gpu.Render(source.Source, game.Scene, game.State.N("time"),
            hud.Draw(view.Size, source.Source, game, false), null, game.State.S("hiddenId"));
        string length = recording ? "" : $" / {item.Duration}";
        stats.Text = $"{item.Name}    ·    {run.Elapsed}{length} passos    ·    {run.Elapsed / 60d:0.00} s    ·    Direct3D 12";
        if (run.LastError is string message) { note.ForeColor = Chrome.Error; note.Text = message; }
        finish.Enabled = recording && run.Elapsed > 0 && !stopping;
        redraw = false;
    }

    void Pause(bool value)
    {
        if (closed || !ready || stopping) return;
        paused = value;
        pause.Text = value ? "Continuar" : "Pausar";
        mode.Text = value ? "PAUSADO" : recording ? "GRAVAÇÃO" : "REPRODUÇÃO";
        mode.ForeColor = value ? Chrome.Quiet : recording ? Chrome.Error : Success;
        input.Clear();
        last = clock.Elapsed.TotalSeconds;
        budget = 0;
        bar.Invalidate();
        if (!paused) view.Focus();
    }

    async void Frame(object? sender, EventArgs e)
    {
        if (closed || working || !ready || run == null) return;
        working = true;
        try
        {
            double now = clock.Elapsed.TotalSeconds;
            if (paused || WindowState == FormWindowState.Minimized || recording && !Receiving)
            {
                last = now;
                if (redraw) Draw();
                return;
            }
            budget += Math.Clamp(now - last, 0, .14) * 60;
            last = now;
            if (recording && !run.Finished)
            {
                int steps = Math.Min(8, (int)budget);
                if (steps < 1) return;
                if (havePad)
                {
                    try { input.PollGamepad(); }
                    catch (DllNotFoundException) { havePad = false; note.Text = "Controle indisponível. Teclado e mouse ativos."; }
                }
                budget -= steps;
                await run.RecordAsync(input, steps);
            }
            else
            {
                int consumed = 0;
                while (!closed && !paused && !run.Finished && consumed < 8 && budget >= run.NextSize)
                {
                    consumed += run.NextSize;
                    budget -= run.NextSize;
                    await run.ReplayNextAsync();
                }
                if (consumed == 0 && !redraw && !run.Finished) return;
            }
            if (closed) return;
            Draw();
            if (run.Finished || stopping) Finish();
        }
        catch (Exception ex) { Fail(ex); }
        finally { working = false; }
    }

    void RequestFinish()
    {
        if (!ready || !recording || closed || run == null || run.Elapsed == 0) return;
        stopping = true;
        if (!working) Finish();
    }
    void Finish()
    {
        if (closed || run == null) return;
        timer.Stop();
        try
        {
            Report = run.Complete();
            if (recording) Recording = run.Recorded(Report);
            Notice = run.LimitNotice;
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex) { Fail(ex); }
    }
    void Fail(Exception error)
    {
        if (closed) return;
        Failure = error.Message;
        DialogResult = DialogResult.Abort;
        Close();
    }

    void KeyPressInGame(object? sender, KeyEventArgs e)
    {
        if (!RecordingFocus()) return;
        if (e.KeyCode == Keys.Escape) { Pause(true); e.SuppressKeyPress = true; return; }
        if (e.KeyCode == Keys.F8) { RequestFinish(); e.SuppressKeyPress = true; return; }
        if (e.KeyCode is Keys.LWin or Keys.RWin || e.Alt && e.KeyCode == Keys.F4) return;
        if (input.Held.Count < 48 && input.Taps.Count < 48) input.Press(e.KeyCode);
        e.Handled = true;
    }
    bool RecordingFocus() => Receiving && !run!.Finished;
    void ClearMouse()
    {
        input.Release("Mouse0"); input.Release("Mouse1"); input.Release("Mouse2");
        input.Release("Mouse3"); input.Release("Mouse4");
    }
    void MousePress(object? sender, MouseEventArgs e)
    {
        if (!view.Focused) { view.Focus(); return; }
        if (!RecordingFocus() || !view.ClientRectangle.Contains(e.Location)) return;
        input.MovePointer(e.Location, view.ClientSize, false);
        if (e.Button == MouseButtons.Left)
        {
            if (input.Clicks.Count >= 32) return;
            var hit = hud.Hit(e.Location);
            if (hit != null) { input.Clicks.Add(hit); return; }
            input.Press("Mouse0");
            var obj = run!.Game.State.S("hiddenId") != "" ? "$aim" : gpu?.Pick(e.X, e.Y);
            if (!string.IsNullOrEmpty(obj)) input.Clicks.Add(obj);
        }
        else if (GameInput.MouseCode(e.Button) is string code) input.Press(code);
    }
    void MouseMotion(object? sender, MouseEventArgs e)
    {
        if (!RecordingFocus()) return;
        if (!view.ClientRectangle.Contains(e.Location)) { input.LeavePointer(); ClearMouse(); return; }
        input.MovePointer(e.Location, view.ClientSize, e.Button.HasFlag(MouseButtons.Right));
    }
    void MouseRelease(object? sender, MouseEventArgs e)
    {
        if (!Receiving) return;
        if (GameInput.MouseCode(e.Button) is string code) input.Release(code);
    }
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        closed = true;
        timer.Stop();
        input.Clear();
        base.OnFormClosing(e);
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            closed = true;
            timer.Dispose(); run?.Dispose(); gpu?.Dispose(); hud.Dispose();
        }
        base.Dispose(disposing);
    }
}
