// SPDX-License-Identifier: MIT
using System.Numerics;
using Timer = System.Windows.Forms.Timer;

namespace Somnium.Windows;

internal sealed partial class Studio : Form
{
    readonly string[] args;
    readonly bool player, warp, covers, templatePreview;
    readonly string? test;
    public readonly string Documents;
    public readonly JsonObject Catalog;
    readonly Surface space = new() { Dock = DockStyle.Fill, BackColor = Bg, Visible = false };
    readonly Surface host = new() { BackColor = Color.Black };
    readonly DirectView view = new();
    readonly Timer timer = new() { Interval = 8 };
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly GameInput input = new();
    readonly HudLayer hud = new();
    SceneRenderer? gpu;
    NativeSession? game;
    JsonObject project = new(), scene = new();
    JsonObject? lens;
    bool busy, ticking, paused, needsFrame, muted, pendingRestart, immersive;
    int rendered;
    long measured;
    long presentedFrames;
    long frameRate;
    (int Batches, int Triangles, long Fps) footerSample = (-1, -1, 0);
    double last, delta;
    public int ExitCode { get; private set; }
    bool Automated => test != null || covers;
    string GameFile => Path.Combine(Root, "Jogo.json");
    public Studio(string[] args, ProjectRequest? request = null)
    {
        this.args = args;
        warp = args.Contains("--warp");
        covers = args.Contains("--covers");
        templatePreview = !File.Exists(GameFile) && args.FirstOrDefault() == "--try-template";
        player = templatePreview || File.Exists(GameFile);
        int arg = Array.IndexOf(args, "--test");
        test = arg >= 0 ? Path.GetFullPath(args[arg + 1]) : null;
        Documents = test is not null ? Path.Combine(test, "Perfil") : DesktopLauncher.Documents;
        Text = "Somnium Engine  •  Direct3D 12"; Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        BackColor = Bg; ForeColor = Ink; Font = Face(); KeyPreview = true; AutoScaleMode = AutoScaleMode.None;
        MinimumSize = player || covers ? new Size(512, 320) : new Size(980, 640);
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = player || covers ? new Size(1280, 720) : new Size(1440, 900);
        if (Automated || DesktopLauncher.Offscreen) { StartPosition = FormStartPosition.Manual; Location = new Point(-16000, -16000); ShowInTaskbar = false; }
        else if (!player) WindowState = FormWindowState.Maximized;
        if (test != null)
        {
            lastTestSize = ClientSize;
            ClientSizeChanged += (_, _) =>
            {
                if (WindowState == FormWindowState.Normal && ClientSize.Width >= 320 && ClientSize.Height >= 180)
                    lastTestSize = ClientSize;
            };
        }
        Catalog = player && !templatePreview ? new() : Read(Library("catalog.json"));
        Controls.Add(space);
        space.Controls.Add(host);
        host.Controls.Add(view);
        if (!player && !covers)
        {
            BuildEditor();
            LoadShortcuts();
            if (!Automated && !DesktopLauncher.Offscreen)
            {
                var cursor = new WindowsFlightCursor();
                InitializeFlight(cursor, Path.Combine(Documents, "Preferencias"));
                gamePointer = new GamePointer(cursor);
            }
            Text = "Somnium Editor   ·   Abrindo projeto…";
        }
        else if (player && !Automated && !DesktopLauncher.Offscreen)
            gamePointer = new GamePointer(new WindowsFlightCursor());
        host.Resize += (_, _) => Fit();
        space.Resize += (_, _) => LayoutEditor();
        view.Resize += (_, _) => { CancelFlight(); SyncGamePointer(); needsFrame = true; };
        view.LocationChanged += (_, _) => SyncGamePointer();
        LocationChanged += (_, _) => SyncGamePointer();
        view.Paint += (_, _) => needsFrame = true;
        view.MouseDown += PointerDown;
        view.MouseMove += PointerMove;
        view.MouseUp += PointerUp;
        view.MouseWheel += (_, e) => { if (game == null) Zoom(e.Delta); };
        input.Connect(view, () => game != null && ViewingGame && !paused && !busy && view.Focused);
        KeyDown += Down;
        Activated += (_, _) =>
        {
            InspectSourceFolder();
            if (codeWorkspace != null && !Automated && !checkingCode)
                BeginInvoke(() => { if (Enabled && ActiveForm == this) CheckCodeChanges(); });
        };
        KeyUp += (_, e) =>
        {
            input.Release(e.KeyCode);
            ViewportKeyUp(e.KeyCode);
            if (e.KeyCode is Keys.ControlKey or Keys.ShiftKey) TransformKey(e.KeyCode, e.Modifiers);
        };
        view.MouseLeave += (_, _) => LeaveViewport();
        view.MouseCaptureChanged += (_, _) =>
        {
            if (view.Capture) return;
            if (targets.Count > 0) EndEditDrag(true);
            else CancelFlight();
        };
        view.HandleDestroyed += (_, _) => { ReleaseGamePointer(); CancelFlight(); };
        view.GotFocus += (_, _) => tools.Invalidate();
        void CancelPointerGesture()
        {
            ReleaseGamePointer();
            if (targets.Count > 0) EndEditDrag(true);
            ReleaseVertexKey(); CancelFlight();
        }
        view.LostFocus += (_, _) => { CancelPointerGesture(); if (game != null) input.Clear(); tools.Invalidate(); };
        Deactivate += (_, _) =>
        {
            details.CancelSlide(); CancelPointerGesture(); input.Clear(); LeaveViewport();
            if (game != null && !Automated && !busy && !OverNetwork) Pause(true);
        };
        FormClosing += (_, e) => { ReleaseGamePointer(); CancelFlight(); if (ExitCode == 0 && !Automated && !player && !MayLeave()) e.Cancel = true; };
        FormClosed += (_, _) => ForgetRecovery();
        FormClosed += (_, _) =>
        {
            timer.Stop();
            // WM_ACTIVATE pode chegar depois de FormClosed. A janela já não deve
            // tentar pausar a sessão nem desenhar com o dispositivo encerrado.
            var session = game; game = null;
            var renderer = gpu; gpu = null;
            session?.Dispose(); renderer?.Dispose();
            DisposeViewport(); DisposePreview(); DisposeBrowser(); DisposeSecondView();
            smallLogo?.Dispose();
            foreach (var bitmap in studyThumbnails.Values) bitmap.Dispose();
            hud.Dispose(); timer.Dispose();
        };
        timer.Tick += (_, _) => Frame();
        Shown += async (_, _) =>
        {
            try
            {
                if (Automated) { await Verify(); Close(); return; }
                timer.Start();
                if (player) await OpenGame();
                else
                {
                    UseWaitCursor = true;
                    try { await OpenInitialProject(request ?? throw new InvalidOperationException("Escolha um projeto no Hub.")); }
                    finally { if (!IsDisposed) UseWaitCursor = false; }
                }
            }
            catch (Exception ex)
            {
                ExitCode = 1;
                if (test != null) { Directory.CreateDirectory(test); File.WriteAllText(Path.Combine(test, "error.txt"), ex.ToString()); }
                else if (covers) File.WriteAllText(Library("covers-error.txt"), ex.ToString());
                else if (DesktopLauncher.Offscreen) File.WriteAllText(Path.Combine(Documents, $"error-{Environment.ProcessId}.txt"), ex.ToString());
                else MessageBox.Show(this, ex.Message, "Somnium • Direct3D 12", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Close();
            }
        };
    }
    protected override void WndProc(ref Message message)
    {
        const int rawInput = 0x00FF;
        if (message.Msg == rawInput && message.WParam == 0 &&
            (flightPointer ?? gamePointer?.Relative) is { Raw: true, OwnsClip: true } pointer)
            WindowsFlightCursor.Receive(pointer, message.LParam);
        base.WndProc(ref message);
    }
    void Fit()
    {
        UpdateStatsBounds();
        if (!ViewingGame) { view.Bounds = host.ClientRectangle; needsFrame = true; return; }
        view.Bounds = GamePreviewBounds(host.ClientSize);
        needsFrame = true;
    }
    void InitDevice()
    {
        space.Show(); space.BringToFront(); LayoutEditor(); Fit();
        if (gpu == null)
        {
            gpu = new SceneRenderer(view.Handle, view.Width, view.Height, Path.Combine(Root, "Shaders"), warp);
            gpu.Warning += warning => { if (Automated) throw new InvalidDataException(warning); LogWarning(warning, "Renderização"); };
        }
        gpu.ClearResources();
        if (!player && !covers) adapter = "Direct3D 12   ·   " + gpu.Adapter;
        needsFrame = true; measured = clock.ElapsedMilliseconds - 1000; rendered = 0; frameRate = 0;
    }
    void SetBodyMotion(SceneRenderer renderer)
    {
        renderer.TransformDrafts = game == null ? transformDrafts : null;
        var motion = !paused && !DebuggingFrame && game?.State.S("status") == "playing"
            ? game.BodyMotion : null;
        renderer.SetBodyMotion(motion, delta * 60);
    }
    void DrawFrame()
    {
        if (gpu == null || !space.Visible || view.Width < 2 || view.Height < 2 || WindowState == FormWindowState.Minimized) return;
        long start = Stopwatch.GetTimestamp();
        if (gpu.Width != view.Width || gpu.Height != view.Height) gpu.Resize(view.Width, view.Height);
        var frame = game?.State;
        bool running = game != null;
        gpu.SelectedId = ViewingGame || running ? null : selected;
        gpu.Selection = ViewingGame || running || selection.Count < 2 ? null : selection;
        var target = game?.Scene ?? scene;
        SetBodyMotion(gpu);
        Bitmap? overlay = null;
        gpu.LayerMaskOverride = ViewingGame ? null : editLayers;
        if (ViewingGame)
        {
            gpu.ShowGrid = false; gpu.GridXY = null; gpu.Lighting = gpu.ShowSky = gpu.ShowEffects = true;
            gpu.Hidden.Clear();
            if (game != null) { if (!hideUI || paused || game.State.S("status") != "playing") overlay = hud.Draw(view.Size, project, game, paused && !DebuggingFrame); }
            else if (!hideUI) overlay = hud.Preview(view.Size, project, HudPreview());
        }
        else
        {
            if (hiddenDirty || gpu.Hidden.Count != hiddenObjects.Count) { gpu.Hidden.Clear(); gpu.Hidden.UnionWith(hiddenObjects); hiddenDirty = false; }
            gpu.PrepareView(project, target, lens, following == null ? null : FollowSelectionFrame);
            overlay = ViewportOverlay();
        }
        gpu.Shading = ViewingGame ? SceneShading.Shaded : shading;
        gpu.SoftwarePointer = ViewingGame ? SoftwarePointer() : null;
        gpu.InspectCommands = DebuggingFrame; gpu.CommandLimit = drawLimit;
        var time = frame.N("time", DebuggingFrame ? inspectTime : clock.Elapsed.TotalSeconds);
        gpu.Render(project, target, time, overlay, ViewingGame ? null : lens, ViewingGame ? frame.S("hiddenId") : "");
        presentedFrames++;
        // A aba Jogo jamais recebe a lente de edição. Em painel duplo, a Cena a usa logo a seguir.
        if (ViewingGame && following != null) FollowSelectionFrame(target);
        RenderSecondary(target, time);
        if (DebuggingFrame) bottom.Invalidate();
        CaptureSample(start, target);
        if (!player && !covers) RenderPreview();
        needsFrame = false;
        if (player || covers) return;
        long now = clock.ElapsedMilliseconds;
        if (!running || paused)
        {
            frameRate = 0; measured = now; rendered = 0;
        }
        else
        {
            rendered++;
            if (now - measured >= 1000)
            {
                frameRate = rendered > 1 ? rendered * 1000L / (now - measured) : 0;
                measured = now; rendered = 0;
            }
        }
        // Apenas a taxa precisa de uma janela de medição. Os contadores devem
        // acompanhar Stats no mesmo quadro, inclusive ao avançar em pausa.
        var sample = (gpu.ColorBatches, gpu.TriangleCount, frameRate);
        if (footerSample == sample) return;
        footerSample = sample;
        perf = (frameRate > 0 ? $"{frameRate} fps   ·   " : "") +
            $"{gpu.ColorBatches} lotes   ·   {gpu.TriangleCount:N0} triângulos";
        status.Invalidate();
    }
    async void Frame() => await FrameAt(null);
    async Task FrameAt(double? sample)
    {
        SyncGamePointer();
        if (RelativeNavigation && (!EditingView || WindowState == FormWindowState.Minimized)) CancelFlight();
        if (ticking || busy || !space.Visible || gpu == null || (WindowState == FormWindowState.Minimized && !OverNetwork)) return;
        ticking = true;
        var current = game;
        try
        {
            double now = sample ?? clock.Elapsed.TotalSeconds;
            if (current == null)
            {
                RecoveryTick();
                if (needsFrame || Flying || now - last >= 1.0 / 30)
                {
                    if (!ViewingGame) FlightStep((float)(now - last));
                    DrawFrame(); last = now;
                }
                return;
            }
            if (current.Replica) { ReplicaFrame(current); return; }
            if (current.Room is { } room)
            {
                room.Paused = paused;
                if (paused || current.State.S("status") != "playing") room.Publish(current);
                RefreshRoomTitle(room);
            }
            if (pendingRestart)
            {
                pendingRestart = false;
                await current.RestartAsync();
                if (current != game || IsDisposed) return;
                // Pause estabelece a nova origem. A amostra anterior inclui a espera do reinício.
                Pause(false); DrawFrame(); return;
            }
            if (paused || current.State.S("status") != "playing") { if (needsFrame) DrawFrame(); return; }
            delta += Math.Clamp(now - last, 0, .14) * playRate; last = now;
            // A subtração de dois instantes pode deixar um passo inteiro logo abaixo do limite.
            int n = Math.Min(8, (int)(delta * 60 + 1e-9));
            if (n < 1)
            {
                if (current.BodyMotion is { Count: > 0 })
                {
                    simulationMs = 0; measuredSteps = 0; DrawFrame();
                }
                return;
            }
            delta = Math.Max(0, delta - n / 60.0);
            if (!Automated && (!OverNetwork || (ContainsFocus && roomPanel == null))) input.PollGamepad();
            long stepStart = Stopwatch.GetTimestamp();
            await current.TickAsync(n, input);
            if (ReferenceEquals(current, game) && !IsDisposed)
            {
                SyncGamePointer();
                simulationMs = Stopwatch.GetElapsedTime(stepStart).TotalMilliseconds; measuredSteps = n; DrawFrame();
            }
        }
        catch (Exception e)
        {
            CancelFlight();
            if (current != game || IsDisposed) return;
            ReleaseGamePointer();
            if (current?.Replica == true)
            {
                roomPanel?.Close();
                current.Dispose(); game = null;
                input.Clear(); paused = pendingRestart = false; hud.Reset();
                if (!player) { SetMode(false); UpdateTitle(); Fit(); }
                else
                {
                    try { await OpenGame(); }
                    catch (Exception soloError) { Failure(soloError); Close(); return; }
                }
                Failure(e); return;
            }
            Failure(e);
            if (current != null) Stop();
            else { gpu?.Dispose(); gpu = null; }
        }
        finally { ticking = false; }
    }
    async Task OpenGame()
    {
        if (templatePreview)
        {
            // Apenas exemplos distribuídos com o Hub. Não há caminho livre nem registro de projeto.
            string key = args.ElementAtOrDefault(1) ?? "";
            string look = args.ElementAtOrDefault(2) ?? "original";
            var entry = Catalog.Objects("templates").SingleOrDefault(t => t.S("key") == key);
            if (entry == null || key is "flat" or "space")
                throw new InvalidDataException("Escolha um jogo de exemplo para testar.");
            project = Read(DesktopLauncher.TemplatePath(key));
            TemplateLooks.Apply(project, Catalog, look);
            project["id"] = Guid.NewGuid().ToString();
            scene = project.Item("scenes", project.S("start"))!;
            Text = "Somnium   ·   Preparando " + entry.S("name");
            InitDevice();
            await StartGame();
            Text = "Somnium   ·   Testar modelo   ·   " + entry.S("name") + "   ·   " +
                Catalog.Objects("looks").Single(o => o.S("key") == look).S("name");
            return;
        }
        var data = Read(GameFile);
        individualPlayerControls = data.B("individualInput");
        project = data["project"]!.AsObject();
        scene = project.Item("scenes", project.S("start"))!;
        Text = project.S("name");
        InitDevice();
        await StartGame(data["scripts"]!.AsObject());
    }
    async Task StartGame(JsonObject? scripts = null)
    {
        if (game != null) return;
        CancelFlight();
        if (clearOnPlay) ClearLogs();
        var session = NewSession();
        try
        {
            await session.StartAsync(project, scene.S("id"), PreviewLocale, scripts);
            if (IsDisposed || Disposing) { session.Dispose(); return; }
            game = session; Fit();
            input.Clear();
            delta = 0; paused = pendingRestart = false; last = clock.Elapsed.TotalSeconds;
            if (!player && !covers) { SetMode(true); Log(confineOnPlay ? "Simulação iniciada. Esc libera o mouse. F5 volta à edição." : "Simulação iniciada. F5 volta à edição."); }
            view.Focus(); SyncGamePointer(true); DrawFrame();
        }
        catch
        {
            ReleaseGamePointer();
            session.Dispose(); game = null;
            if (beforePlay != null && !IsDisposed && !Disposing) SetMode(false);
            throw;
        }
    }
    void Stop()
    {
        ReleaseGamePointer(true);
        if (player) { Close(); return; }
        var old = game; game = null; old?.Dispose(); input.Clear();
        paused = pendingRestart = false; hud.Reset();
        SetMode(false); Fit(); needsFrame = true;
        if (old?.Room != null) UpdateTitle();
        Log("Simulação encerrada. A cena de edição foi preservada.");
        if (!Automated) CheckCodeChanges();
    }
    void Pause(bool value)
    {
        if (game == null || game.Replica || game.State.S("status") != "playing") return;
        paused = value; input.Clear(); game.PauseAudio(value);
        if (value) ReleaseGamePointer(true);
        else if (ViewingGame)
        {
            view.Focus();
            SyncGamePointer(true);
        }
        if (!value) game.ResetMotion();
        if (game.Room != null) { game.Room.Paused = value; game.Room.Publish(game); }
        last = clock.Elapsed.TotalSeconds; delta = 0; needsFrame = true;
        if (!player) top.Invalidate();
    }
    async Task SingleStep()
    {
        var current = game;
        if (current == null || current.Replica || current.State.S("status") != "playing") return;
        Pause(true);
        // Se a tecla chegar durante um quadro, espere a conclusão dele antes de avançar.
        while (ticking && current == game && !IsDisposed) await Task.Delay(1);
        if (current != game || IsDisposed || !paused || current.State.S("status") != "playing") return;
        long start = Stopwatch.GetTimestamp();
        await current.TickAsync(1, input);
        if (current != game || IsDisposed) return;
        simulationMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds; measuredSteps = 1; DrawFrame();
    }
    void Play()
    {
        if (game != null) Stop();
        else Run("Compilando e preparando a cena…", () => StartGame());
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (player && game != null && keyData == Keys.Escape && (msg.LParam.ToInt64() & (1L << 30)) != 0) return true;
        // O bit 30 do WM_KEYDOWN/WM_SYSKEYDOWN identifica repetição automática.
        // Uma tecla mantida não deve fechar a sessão que acabou de abrir.
        if (!player && (msg.LParam.ToInt64() & (1L << 30)) != 0)
        {
            var entry = shortcuts.Find(keyData);
            if (entry?.Id is "play" or "playAlt" or "pause" or "step" || game != null && keyData is Keys.P or Keys.Escape) return true;
            if (game == null && entry != null && (!shortcuts.HierarchyOnly(entry.Id) || left.Focused) &&
                !search.Focused && !assetFilter.Focused && !inspectorFilter.Focused && activeField?.Focused != true &&
                (entry.SelectionSlot != null || entry.Id is "vertexMode" or "vertexHold" or "gridToggle" or "gridOptions" or "gridAlign" or "createEmpty" or "createChild" or "emptyParent" or
                    "invertSelection" or "lockBranch" or "visibility" or "isolate" || !previewGame && entry.Id == "followSelection"))
                return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }
    void Down(object? sender, KeyEventArgs e)
    {
        if (busy) return;
        if (!space.Visible) { if (e.KeyCode == Keys.F1) Guide(); return; }
        var key = e.KeyCode;
        if (key == Keys.Escape && details.CancelSlide()) { e.SuppressKeyPress = true; return; }
        if (!player && !covers && InspectorFilterKey(e.KeyData)) { e.SuppressKeyPress = true; return; }
        if (!player && game != null && (search.Focused || assetFilter.Focused || inspectorFilter.Focused || activeField?.Focused == true)) return;
        if (key == Keys.F11)
        {
            if (player)
            {
                if (FormBorderStyle == FormBorderStyle.None) { WindowState = FormWindowState.Normal; FormBorderStyle = FormBorderStyle.Sizable; }
                else { FormBorderStyle = FormBorderStyle.None; WindowState = FormWindowState.Maximized; }
            }
            else { maximizedDock = null; immersive = !immersive; LayoutEditor(); }
        }
        else if (game != null)
        {
            var playback = player ? null : shortcuts.Find(e.KeyData)?.Id;
            if (playback is "play" or "playAlt") Stop();
            else if (playback == "pause") Pause(!paused);
            else if (playback == "step") Run("Avançar", SingleStep);
            else if (key == Keys.F6) ShowMatchWindow();
            else if (key == Keys.Escape && EscReleasesPointer) ReleaseGamePointer(true);
            else if (key == Keys.Escape) { if (player && game.Replica) ShowMatchWindow(); else if (player) Pause(!paused); else Stop(); }
            else if (key == Keys.F9 && !player) ShowProfiler();
            else if (e.KeyData == Keys.P) Pause(!paused);
            else if ((player ? key : e.KeyData) == Keys.R && (paused || game.State.S("status") != "playing")) { if (!game.Replica) pendingRestart = true; }
            else if (key == Keys.Enter && paused) Pause(false);
            else if (key == Keys.F8) ToggleMuted();
            else if (key == Keys.F7) NextLanguage();
            else if (!paused)
            {
                input.Press(key);
                // SuppressKeyPress descartaria WM_CHAR, inclusive acentos e repetição.
                if (view.Focused) { e.Handled = true; return; }
            }
        }
        else if (!player && !covers)
        {
            if (!EditorKeys(e)) return;
        }
        else return;
        e.SuppressKeyPress = true;
    }
    void NextLanguage()
    {
        if (game == null) return;
        var codes = project["translations"].A("locales").Select(c => c!.ToString()).ToList();
        if (codes.Count > 0) game.Language = codes[(codes.IndexOf(game.Language) + 1) % codes.Count];
        gamebar.Invalidate();
    }
    Point previous;
    void PointerDown(object? _, MouseEventArgs e)
    {
        view.Focus(); previous = e.Location;
        if (busy || gpu == null) return;
        if (game == null)
        {
            if (!ViewingGame) BeginEditDrag(e);
            if (RelativeNavigation) last = clock.Elapsed.TotalSeconds;
            return;
        }
        if (!ViewingGame) return;
        if (!MouseConfined && e.Button == MouseButtons.Left)
        {
            SyncGamePointer(true);
            if (gamePointer?.Relative != null) return; // O clique de recaptura não dispara.
        }
        var relative = gamePointer?.Relative;
        var point = relative == null ? e.Location : view.PointToClient(relative.Center);
        if (!paused && relative == null) input.MovePointer(point, view.ClientSize, false);
        if (e.Button == MouseButtons.Left)
        {
            string? hit = hideUI && !paused && game.State.S("status") == "playing" ? null : hud.Hit(point);
            if (hit == "$resume") { if (game.Replica) ShowMatchWindow(); else if (paused) Pause(false); else pendingRestart = true; return; }
            if (paused || game.State.S("status") != "playing") return;
            if (hit != null) { input.Clicks.Add(hit); return; }
            input.Press("Mouse0");
            string? obj = game.State.S("hiddenId") != "" ? "$aim" : gpu.Pick(point.X, point.Y);
            if (!string.IsNullOrEmpty(obj)) input.Clicks.Add(obj);
        }
        else if (!paused && game.State.S("status") == "playing" && GameInput.MouseCode(e.Button) is string code)
            input.Press(code);
    }
    void PointerMove(object? _, MouseEventArgs e)
    {
        int dx = e.X - previous.X, dy = e.Y - previous.Y; previous = e.Location;
        if (game == null) { if (!ViewingGame) MoveEditDrag(e, dx, dy); return; }
        if (paused || busy || !ViewingGame || !view.Focused) return;
        if (gamePointer?.Relative is { } relative)
        {
            if (!relative.Raw && relative.OwnsClip) relative.ScreenMotion();
            return;
        }
        if (DesiredLock == 1 && game.State.S("status") == "playing") return;
        input.MovePointer(e.Location, view.ClientSize, e.Button.HasFlag(MouseButtons.Right));
    }
    void PointerUp(object? _, MouseEventArgs e)
    {
        if (game == null && e.Button == dragButton) EndEditDrag();
        if (GameInput.MouseCode(e.Button) is string code) input.Release(code);
    }
    void Failure(Exception ex)
    {
        if (IsDisposed) return;
        Log(ex.Message, true);
        if (!Automated) MessageBox.Show(this, ex.Message, "Somnium", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
    async void Run(string title, Func<Task> action)
    {
        if (busy) return;
        ReleaseGamePointer();
        CancelFlight();
        busy = UseWaitCursor = true;
        Log(title);
        try { await action(); }
        catch (Exception ex) { Failure(ex); }
        finally { busy = false; if (!IsDisposed) { UseWaitCursor = false; space.Invalidate(true); } }
    }
}
