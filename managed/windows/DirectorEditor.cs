// SPDX-License-Identifier: MIT
using System.Text;
using Timer = System.Windows.Forms.Timer;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    void OpenDirector()
    {
        if (busy || game != null) return;
        bool resume = timer.Enabled;
        timer.Stop();
        try
        {
            using var window = new DirectorEditor(project, scene, selected, lens, warp);
            if (window.ShowDialog(this) != DialogResult.OK || window.Applied is not { } result) return;
            int index = project.A("scenes").IndexOf(scene);
            if (index < 0) throw new InvalidDataException("A cena original não está mais aberta.");
            Change(() =>
            {
                scene = result;
                project.A("scenes")[index] = result;
                selected = window.Session.Target?.S("id") ?? selected;
            });
            Log("Sequência aplicada. Use Ctrl + S para salvar o projeto.");
        }
        catch (Exception ex) { Failure(ex); }
        finally
        {
            if (resume && !IsDisposed) timer.Start();
            needsFrame = true;
        }
    }
}

internal sealed partial class DirectorEditor : Form
{
    readonly record struct Choice(string Id, string Label)
    {
        public override string ToString() => Label;
    }
    static readonly Color PanelColor = Hex("#383838"), Bar = Hex("#292929"), Field = Hex("#222222"),
        Letters = Hex("#dfdfdf"), Quiet = Hex("#bfbfbf"), Highlight = Hex("#2c5d87"), Amber = Hex("#ffcb86");
    readonly Surface toolbar = new() { BackColor = Bar }, heading = new() { BackColor = PanelColor },
        detailHead = new() { BackColor = Bar }, inspector = new() { BackColor = PanelColor, AutoScroll = true },
        commands = new() { BackColor = Bar }, footer = new() { BackColor = Bar };
    readonly AuthoringChoice viewChoice, candidates, speed;
    readonly Button play, undo, redo, apply, addTrack, import, addCamera, insert, duplicate, remove, pose;
    static readonly double[] Rates = [.25, .5, 1, 2, 4];
    readonly NumericUpDown duration, time;
    readonly CheckBox retime, loop, snap;
    readonly Label status, detailTitle, information;
    readonly JsonObject project;
    readonly JsonObject? editorLens;
    readonly string preferred;
    readonly bool warp;
    readonly DirectorBoard board;
    readonly DirectView view = new();
    readonly Timer timer = new() { Interval = 16 };
    readonly Stopwatch clock = new();
    readonly Dictionary<string, string> labels = [];
    readonly ContextMenuStrip context;
    SceneRenderer? renderer;
    DirectorPreview preview;
    string? error, renderError, warning;
    bool syncing, dirty = true, playing;
    string sourceId = "";
    public DirectorSession Session { get; }
    public JsonObject? Applied { get; private set; }
    public bool Snap => snap.Checked;

    public DirectorEditor(JsonObject project, JsonObject scene, string selected, JsonObject? lens, bool warp)
    {
        this.project = project;
        this.warp = warp;
        preferred = selected;
        editorLens = lens?.DeepClone().AsObject();
        Session = new DirectorSession(scene, selected);
        Session.SelectAt(0);
        preview = new DirectorPreview(Session);
        var names = Session.Entities.GroupBy(o => o.S("name")).ToDictionary(g => g.Key, g => g.Count());
        int i = 0;
        foreach (var obj in Session.Entities)
        {
            ++i;
            string name = obj.S("name");
            labels.Add(obj.S("id"), names[name] > 1 ? $"{name}   ·   {i}" : name);
        }

        Text = "Direção de cena   /   " + scene.S("name") + "   —   Somnium";
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.None;
        Font = Face(12.5f);
        BackColor = Hex("#141414");
        ForeColor = Letters;
        KeyPreview = true;
        MinimumSize = new Size(1000, 700);
        ClientSize = new Size(1156, 742);
        board = new DirectorBoard(this, Session);
        Controls.AddRange([toolbar, heading, view, detailHead, inspector, commands, board, footer]);
        Glyph("first", "Início   ·   Home", 8, () => Seek(0));
        Glyph("previous", "Borda anterior   ·   ,", 39, () => Jump(false));
        play = Glyph("play", "Reproduzir ou pausar   ·   Espaço", 70, TogglePlay);
        Glyph("next", "Próxima borda   ·   .", 101, () => Jump(true));
        Glyph("last", "Fim   ·   End", 132, () => Seek(Session.Data.Duration));
        toolbar.Add(Caption("Tempo (s)", 62, 24, Letters, 12), 174, 6);
        time = Spinner(toolbar, "Tempo", 238, 7, 87, 0, 3600, 3, 1m / 60, 0);
        toolbar.Add(Caption("Duração (s)", 70, 24, Letters, 12), 336, 6);
        duration = Spinner(toolbar, "Duração", 408, 7, 87, .01, 3600, 3, .1m, Session.Data.Duration);
        retime = Flag(toolbar, "Ajustar faixas", 507, 7, 102);
        Tips.SetToolTip(retime, "Redimensionar todos os blocos e tomadas quando a duração mudar.");
        loop = Flag(toolbar, "Repetir", 615, 7, 71);
        snap = Flag(toolbar, "Grade de 60 fps", 692, 7, 124);
        snap.Checked = true;
        Tips.SetToolTip(snap, "Encaixar o cursor e arrastes em passos de 1/60 s. Segure Shift para mover livremente.");
        undo = Glyph("undo", "Desfazer   ·   Ctrl + Z", 826, () => History(false));
        redo = Glyph("redo", "Refazer   ·   Ctrl + Y", 857, () => History(true));
        speed = toolbar.Add(new AuthoringChoice(73) { AccessibleName = "Velocidade de prévia" }, 899, 6);
        foreach (double ratio in Rates) speed.Items.Add($"{ratio:0.##}×");
        speed.SelectedIndex = 2;
        Tips.SetToolTip(speed, "Velocidade usada somente na prévia");
        heading.Add(Caption("Vista", 42, 24, Letters, 12.5f), 8, 4);
        viewChoice = heading.Add(new AuthoringChoice(217) { AccessibleName = "Vista de prévia" }, 53, 4);
        viewChoice.Items.Add(new Choice("$game", "Câmera do jogo"));
        if (editorLens != null) viewChoice.Items.Add(new Choice("$editor", "Vista do editor"));
        foreach (var camera in Choices(o => o["camera"] != null)) viewChoice.Items.Add(camera);
        viewChoice.SelectedIndex = 0;
        information = heading.Add(Caption("", 300, 24, Quiet, 12), 280, 4);
        pose = Command(heading, "Editar pose", 0, 4, 113, TogglePose);
        Tips.SetToolTip(pose, "Escolha uma tomada ativa para enquadrar diretamente na prévia   ·   P");
        detailTitle = detailHead.Add(Caption("Propriedades", 305, 26, Letters, 13, true), 10, 3);
        candidates = commands.Add(new AuthoringChoice(183) { AccessibleName = "Objeto da nova faixa" }, 6, 5);
        addTrack = Command(commands, "+ Faixa", 194, 5, 74, AddTrack, true);
        addCamera = Command(commands, "+ Câmera", 271, 5, 93, AddCamera);
        import = Command(commands, "Importar", 367, 5, 77, () => Run(Session.ImportAll));
        insert = Command(commands, "+ Clipe", 455, 5, 96, InsertItem, true);
        duplicate = Command(commands, "Duplicar", 554, 5, 73, () => Run(Session.Duplicate));
        remove = Command(commands, "Excluir", 630, 5, 69, () => Run(Session.RemoveItem));
        Command(commands, "−", 715, 5, 30, () => board.Magnify(.66));
        Command(commands, "+", 748, 5, 30, () => board.Magnify(1.5));
        Command(commands, "Enquadrar", 781, 5, 89, board.Fit);
        Command(commands, "↑", 883, 5, 31, () => board.ScrollTracks(-1));
        Command(commands, "↓", 917, 5, 31, () => board.ScrollTracks(1));
        Tips.SetToolTip(candidates, "Objetos sem faixa. Ao adicionar, o clipe original é copiado para a sequência.");
        Tips.SetToolTip(addCamera, "Escolher uma câmera raiz ativa para compor cortes e transições.");
        Tips.SetToolTip(import, "Importar todos os clipes disponíveis na cena, uma faixa por objeto.");
        Tips.SetToolTip(duplicate, "Duplicar bloco ou tomada   ·   Ctrl + D");
        Tips.SetToolTip(remove, "Excluir o bloco ou a tomada selecionada   ·   Delete");
        status = footer.Add(Caption("", 710, 35, Quiet, 12), 9, 2);
        var cancel = Command(footer, "Cancelar", 0, 8, 86, () => DialogResult = DialogResult.Cancel);
        cancel.Name = "Cancel";
        CancelButton = cancel;
        apply = Command(footer, "Aplicar", 0, 8, 98, ApplyEdits, true);
        context = new ContextMenuStrip { Font = Face(12.5f), BackColor = Bar, ForeColor = Letters, ShowImageMargin = false };
        context.Opening += (_, e) => { ContextItems(); e.Cancel = false; };
        board.ContextMenuStrip = context;
        duration.ValueChanged += (_, _) => { if (!syncing) Run(() => Session.Resize((double)duration.Value, retime.Checked)); };
        duration.Leave += (_, _) => Session.EndEdit();
        time.ValueChanged += (_, _) => { if (!syncing) Seek((double)time.Value); };
        loop.CheckedChanged += (_, _) => { if (!syncing) Run(() => Session.Loop(loop.Checked), false); };
        viewChoice.SelectedIndexChanged += (_, _) => dirty = true;
        candidates.SelectedIndexChanged += (_, _) => { if (!syncing) UpdateButtons(); };
        view.Resize += (_, _) => dirty = true;
        view.Paint += (_, _) => dirty = true;
        view.MouseDown += ViewPress;
        view.MouseMove += ViewMotion;
        view.MouseUp += (_, _) => FinishPoseDrag(true);
        view.MouseCaptureChanged += (_, _) => { if (!view.Capture) FinishPoseDrag(false); };
        view.MouseWheel += ViewWheel;
        Resize += (_, _) => Arrange();
        KeyDown += Shortcuts;
        Shown += (_, _) =>
        {
            try
            {
                renderer = new SceneRenderer(view.Handle, view.Width, view.Height, Path.Combine(Root, "Shaders"), warp);
                renderer.Warning += text => { warning = text; UpdateStatus(); };
                Render();
                UpdatePose();
            }
            catch (Exception ex) { RenderFailure(ex); }
            board.Focus();
            timer.Start();
        };
        timer.Tick += (_, _) => Pulse();
        Arrange();
        RefreshFields(true, true);
        if (Session.Recovery.Count > 0) Warn(Session.Recovery[0]);
    }
    void Arrange()
    {
        int w = ClientSize.Width, h = ClientSize.Height;
        int height = Math.Max(3, (h * 3 / 10 - 27) / 41) * 41 + 27;
        int strip = h - 40 - height - 38;
        toolbar.SetBounds(0, 0, w, 36);
        heading.SetBounds(0, 38, w - 338, 32);
        information.Width = heading.Width - 409;
        pose.Left = heading.Width - 120;
        view.SetBounds(0, 71, w - 338, strip - 73);
        detailHead.SetBounds(w - 336, 38, 336, 32);
        inspector.SetBounds(w - 336, 71, 336, strip - 73);
        commands.SetBounds(0, strip, w, 34);
        board.SetBounds(0, strip + 36, w, height);
        footer.SetBounds(0, h - 40, w, 40);
        footer.Controls["Cancel"]!.Left = w - 204;
        apply.Left = w - 109;
        status.Width = w - 224;
    }
    static Button Command(Control parent, string title, int x, int y, int width, Action task, bool main = false)
    {
        var b = parent.Add(Btn(title, width, task), x, y);
        b.Height = 24;
        b.TabStop = true;
        b.Font = Face(12.5f);
        b.ForeColor = Color.WhiteSmoke;
        b.BackColor = main ? Highlight : Hex("#505050");
        b.FlatAppearance.MouseOverBackColor = main ? Hex("#477da8") : Hex("#646464");
        return b;
    }
    Button Glyph(string kind, string label, int x, Action task)
    {
        var b = Command(toolbar, "", x, 6, 30, task);
        b.AccessibleName = label;
        Tips.SetToolTip(b, label);
        b.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var color = new SolidBrush(b.Enabled ? Letters : Hex("#808080"));
            using var pen = new Pen(color, 1.4f);
            if (kind is "undo" or "redo")
            {
                if (kind == "redo") { g.TranslateTransform(30, 0); g.ScaleTransform(-1, 1); }
                g.DrawArc(pen, 8, 8, 13, 11, 230, 160);
                g.FillPolygon(color, new Point[] { new(7, 11), new(13, 11), new(10, 5) });
            }
            else if (kind == "play" && playing)
            {
                g.FillRectangle(color, 10, 6, 3, 12);
                g.FillRectangle(color, 17, 6, 3, 12);
            }
            else
            {
                if (kind is "first" or "previous") { g.TranslateTransform(30, 0); g.ScaleTransform(-1, 1); }
                g.FillPolygon(color, new Point[] { new(11, 6), new(11, 18), new(20, 12) });
                if (kind is "first" or "last") g.FillRectangle(color, 20, 6, 2, 12);
                if (kind is "previous" or "next") g.DrawLine(pen, 8, 6, 8, 18);
            }
        };
        return b;
    }
    static CheckBox Flag(Control parent, string title, int x, int y, int width) =>
        parent.Add(new CheckBox
        {
            Text = title,
            Font = Face(12),
            FlatStyle = FlatStyle.Flat,
            ForeColor = Letters,
            Size = new Size(width, 22)
        }, x, y);
    static NumericUpDown Spinner(Control parent, string name, int x, int y, int w,
        double min, double max, int digits, decimal step, double value) =>
        parent.Add(new NumericUpDown
        {
            Name = name,
            AccessibleName = name,
            Minimum = (decimal)min,
            Maximum = (decimal)max,
            DecimalPlaces = digits,
            Increment = step,
            Font = Face(12.5f),
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = Field,
            ForeColor = Letters,
            Width = w,
            TextAlign = HorizontalAlignment.Right,
            Value = (decimal)Math.Clamp(value, min, max)
        }, x, y);

    IEnumerable<Choice> Choices(Func<JsonObject, bool> predicate)
    {
        foreach (var obj in Session.Entities.Where(predicate))
        {
            string id = obj.S("id");
            yield return new Choice(id, labels[id]);
        }
    }
    static string Picked(ComboBox list) => list.SelectedItem is Choice choice ? choice.Id : "";
    static void FillList(ComboBox list, IEnumerable<Choice> choices, string current)
    {
        list.BeginUpdate();
        try
        {
            list.Items.Clear();
            foreach (var choice in choices)
            {
                int i = list.Items.Add(choice);
                if (choice.Id == current) list.SelectedIndex = i;
            }
            if (list.SelectedIndex == -1 && list.Items.Count > 0) list.SelectedIndex = 0;
        }
        finally { list.EndUpdate(); }
    }
    void RefreshFields(bool inspect, bool refreshCandidates)
    {
        syncing = true;
        try
        {
            if (refreshCandidates)
            {
                var choice = Picked(candidates);
                FillList(candidates, Choices(o => !Session.Bound(o.S("id"))), choice != "" ? choice : preferred);
                import.Enabled = Session.Entities.Any(o => !Session.Bound(o.S("id")) && Session.Original(o.S("id")).A("keys").Count > 0);
            }
            duration.Value = (decimal)Session.Data.Duration;
            time.Maximum = duration.Value;
            time.Value = Math.Clamp((decimal)Session.Cursor, 0, time.Maximum);
            loop.Checked = Session.Data.Loop;
            if (inspect) BuildInspector();
            UpdateButtons();
            board.Reveal(true);
            dirty = true;
        }
        finally { syncing = false; }
    }
    void UpdateButtons()
    {
        undo.Enabled = Session.CanUndo;
        redo.Enabled = Session.CanRedo;
        apply.Enabled = Session.Modified || Session.Recovery.Count > 0;
        addTrack.Enabled = candidates.SelectedIndex != -1;
        addCamera.Text = Session.Data.Camera == null ? "+ Câmera" : "Câmera";
        insert.Text = Session.Camera != null ? "+ Tomada" : "+ Clipe";
        insert.Enabled = Session.Track != null && Session.Target != null || Session.Camera != null && Session.Target != null;
        duplicate.Enabled = remove.Enabled = Session.Block != null || Session.Shot != null;
        UpdatePose();
        UpdateStatus();
    }
    void UpdateStatus()
    {
        string? note = error ?? renderError ?? warning ?? (poseMode ? null : Session.Advice());
        if (poseMode && note == null)
        {
            status.Text = "Arraste para mover. Use o botão direito para girar e a roda para avançar. Shift aumenta a precisão. Esc volta à sequência.";
            status.ForeColor = Letters;
            Tips.SetToolTip(status, status.Text);
            return;
        }
        status.Text = note ?? "Arraste blocos ou bordas. Use a roda para zoom, o botão central para navegar e duplo clique para editar.";
        status.ForeColor = note != null ? Amber : Quiet;
        Tips.SetToolTip(status, status.Text);
    }
    void Warn(string message)
    {
        error = message;
        UpdateStatus();
    }
    internal void Run(Action edit, bool inspect = true)
    {
        if (syncing) return;
        Pause();
        error = null;
        var old = Session.Data;
        try
        {
            edit();
            if (old != Session.Data) preview = new DirectorPreview(Session);
            RefreshFields(inspect, inspect);
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or InvalidOperationException or OverflowException)
        {
            RefreshFields(inspect, inspect);
            Warn(ex.Message);
        }
    }
    void ApplyEdits()
    {
        if (!apply.Enabled) return;
        Pause();
        try
        {
            var result = Session.Build(true);
            static long Bytes(JsonObject root) => Encoding.UTF8.GetByteCount(root.ToJsonString());
            if (Bytes(project) - Bytes(Session.Source) + Bytes(result) > 96L * 1024 * 1024)
                throw new InvalidDataException("O projeto excederia 96 MiB. Remova clipes repetidos ou reduza as chaves antes de aplicar.");
            Applied = result;
            DialogResult = DialogResult.OK;
        }
        catch (Exception ex) { Warn(ex.Message); }
    }
    internal void Choose(string lane, string item, double? at)
    {
        Pause();
        error = null;
        bool changed = Session.Lane != lane || Session.Item != item;
        Session.Select(lane, item, at);
        RefreshFields(changed, false);
    }
    internal void ToggleLane() => Run(() => Session.Enable(!(Session.Track?.Enabled ?? Session.Camera?.Enabled ?? false)));
    internal void Seek(double t)
    {
        Pause();
        if (poseMode) StopPose();
        Session.Seek(t);
        RefreshTime();
    }
    void RefreshTime()
    {
        syncing = true;
        try { time.Value = Math.Clamp((decimal)Session.Cursor, 0, time.Maximum); }
        finally { syncing = false; }
        board.Reveal(false);
        dirty = true;
    }
    void History(bool forward)
    {
        board.CancelDrag();
        FinishPoseDrag(false);
        Run(() => Session.History(forward));
    }
    void Jump(bool forward)
    {
        Pause();
        Session.Jump(forward);
        RefreshFields(true, false);
    }
    void Pause()
    {
        if (!playing) return;
        playing = false;
        clock.Reset();
        play.BackColor = Hex("#505050");
        play.Invalidate();
    }
    void TogglePlay()
    {
        if (playing) { Pause(); return; }
        if (poseMode) StopPose();
        if (Session.Cursor >= Session.Data.Duration) Seek(0);
        playing = true;
        clock.Restart();
        play.BackColor = Highlight;
        play.Invalidate();
        board.Focus();
    }
    void Pulse()
    {
        if (playing)
        {
            double t = Session.Cursor + clock.Elapsed.TotalSeconds * Rates[Math.Max(0, speed.SelectedIndex)];
            clock.Restart();
            if (t >= Session.Data.Duration)
            {
                if (Session.Data.Loop) t %= Session.Data.Duration;
                else { Pause(); t = Session.Data.Duration; }
            }
            Session.Seek(t);
            RefreshTime();
        }
        if (dirty) Render();
    }
    JsonObject? Lens()
    {
        if (poseDraft != null && Session.Target is { } output) return DraftLens(output, poseDraft);
        string id = Picked(viewChoice);
        if (id == "$game") return null;
        if (id == "$editor") return editorLens;
        var camera = preview.Scene.Item("entities", id);
        if (camera == null || camera.S("parent") == "") return camera;
        var pose = DirectorShot.Capture(preview.Scene, camera, Session.Cursor);
        return new JsonObject
        {
            ["position"] = JsonSerializer.SerializeToNode(pose.Position),
            ["rotation"] = JsonSerializer.SerializeToNode(pose.Rotation),
            ["camera"] = camera["camera"]!.DeepClone()
        };
    }
    void Render()
    {
        dirty = false;
        if (renderer == null || WindowState == FormWindowState.Minimized || view.Width < 2 || view.Height < 2) return;
        try
        {
            if (renderer.Width != view.Width || renderer.Height != view.Height) renderer.Resize(view.Width, view.Height);
            preview.Seek(Session.Cursor);
            renderer.Render(project, preview.Scene, Session.Cursor, null, Lens());
            string camera = preview.Scene.S("camera");
            information.Text = $"Saída   /   {labels.GetValueOrDefault(camera, "Sem câmera")}      ·      Quadro {Math.Round(Session.Cursor * 60):0}";
        }
        catch (Exception ex) { RenderFailure(ex); }
    }
    void RenderFailure(Exception ex)
    {
        renderError = "Prévia indisponível   •   " + ex.Message;
        renderer?.Dispose();
        renderer = null;
        UpdateStatus();
    }
    void AddTrack()
    {
        string target = Picked(candidates);
        if (target != "") Run(() => Session.AddTrack(target));
    }
    void AddCamera()
    {
        if (Session.Data.Camera != null)
        {
            Choose(DirectorSession.CameraRow, "", null);
            return;
        }
        var ids = Session.Entities.Where(o => !Session.Bound(o.S("id")) && Session.UsableCamera(o))
            .Select(o => o.S("id")).ToArray();
        if (ids.Length == 0)
        {
            Warn("Use uma câmera raiz ativa, sem acompanhamento nem faixa de objeto. Desative o controle de primeira pessoa para dirigir a câmera.");
            return;
        }
        string target = ids.Contains(Picked(candidates)) ? Picked(candidates) :
            ids.Contains(Session.Source.S("camera")) ? Session.Source.S("camera") : ids[0];
        sourceId = target;
        Run(() => Session.AddCamera(target));
    }
    internal void InsertItem()
    {
        if (Session.Camera != null) CaptureShot(false);
        else if (Session.Track != null) EditKeys(true);
    }
    internal void EditKeys(bool create = false)
    {
        if (Session.Target is not { } actor || Session.Track == null) return;
        Pause();
        timer.Stop();
        try
        {
            var block = create ? null : Session.Block;
            if (!create && block == null) return;
            var copy = actor.DeepClone().AsObject();
            copy["animator"] = block?.Clip.DeepClone() ?? new AnimationClip(actor, null) { Loop = false }.Document();
            preview.Seek(Session.Cursor);
            using var window = new AnimationEditor(project, preview.Scene, copy, editorLens, warp);
            if (window.ShowDialog(this) != DialogResult.OK || !window.Modified) return;
            var clip = window.Document;
            if (block != null) Run(() => Session.EditBlock(block with { Clip = clip }));
            else Run(() => Session.AddBlock(clip, actor.S("name"), Session.Cursor));
        }
        catch (Exception ex) { Warn(ex.Message); }
        finally { if (!IsDisposed) { timer.Start(); dirty = true; } }
    }
    void CaptureShot(bool replace)
    {
        Run(() =>
        {
            if (Session.Camera is not { } camera) return;
            var old = replace ? Session.Shot : null;
            double at = old?.Time ?? Session.Cursor;
            preview.Seek(at);
            var source = sourceId == "" ? editorLens : sourceId == camera.Target
                ? Session.Entity(sourceId) : preview.Scene.Item("entities", sourceId);
            if (source == null) throw new InvalidDataException("Escolha uma câmera de origem antes de capturar a tomada.");
            var shot = DirectorShot.Capture(preview.Scene, source, at);
            if (sourceId == "") shot = shot with { Source = "", Name = "Vista do editor" };
            if (old != null) shot = shot with { Id = old.Id, Blend = old.Blend, Ease = old.Ease };
            Session.PutShot(shot);
        });
    }
    void ContextItems()
    {
        while (context.Items.Count > 0) context.Items[0].Dispose();
        void Add(string title, Action action) => context.Items.Add(title, null, (_, _) => action());
        if (insert.Enabled) Add(Session.Camera != null ? "Adicionar tomada" : "Novo clipe", InsertItem);
        if (Session.Block != null && Session.Target != null) Add("Editar chaves", () => EditKeys());
        if (Session.Shot != null && Session.Target != null) Add("Recapturar pose", () => CaptureShot(true));
        if (duplicate.Enabled)
        {
            Add("Copiar", () => Run(() => Session.Copy(false), false));
            Add("Recortar", () => Run(() => Session.Copy(true)));
            Add("Duplicar", () => Run(Session.Duplicate));
            Add("Excluir", () => Run(Session.RemoveItem));
        }
        if (Session.CanPaste) Add("Colar no cursor", () => Run(Session.Paste));
        if (pose.Enabled) Add(pose.Text, TogglePose);
        Add("Enquadrar sequência", board.Fit);
    }
    void Shortcuts(object? sender, KeyEventArgs e)
    {
        if (e.Control && e.KeyCode == Keys.S) { board.Focus(); ApplyEdits(); }
        else if (e.Control && e.KeyCode == Keys.Z) History(false);
        else if (e.Control && e.KeyCode == Keys.Y) History(true);
        else if (ActiveControl is TextBox or ComboBox or NumericUpDown) return;
        else if (e.KeyCode == Keys.Space) TogglePlay();
        else if (e.KeyCode == Keys.F) board.Fit();
        else if (e.KeyCode == Keys.P && pose.Enabled) TogglePose();
        else if (e.KeyCode == Keys.Home) Seek(0);
        else if (e.KeyCode == Keys.End) Seek(Session.Data.Duration);
        else if (e.KeyCode == Keys.Oemcomma) Jump(false);
        else if (e.KeyCode == Keys.OemPeriod) Jump(true);
        else if (e.KeyCode == Keys.Left) Seek(Session.Cursor - 1.0 / 60);
        else if (e.KeyCode == Keys.Right) Seek(Session.Cursor + 1.0 / 60);
        else if (e.Control && e.KeyCode == Keys.D && duplicate.Enabled) Run(Session.Duplicate);
        else if (e.Control && e.KeyCode == Keys.C && duplicate.Enabled) Run(() => Session.Copy(false), false);
        else if (e.Control && e.KeyCode == Keys.X && duplicate.Enabled) Run(() => Session.Copy(true));
        else if (e.Control && e.KeyCode == Keys.V) Run(Session.Paste);
        else if (e.KeyCode == Keys.Delete && remove.Enabled) Run(Session.RemoveItem);
        else if (e.KeyCode == Keys.Insert && insert.Enabled) InsertItem();
        else return;
        e.SuppressKeyPress = true;
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Dispose();
            context?.Dispose();
            renderer?.Dispose();
            renderer = null;
        }
        base.Dispose(disposing);
    }
}
