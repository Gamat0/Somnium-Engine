// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text;
using Timer = System.Windows.Forms.Timer;
namespace Somnium.Windows;

internal sealed partial class Studio
{
    void OpenStateMachine()
    {
        if (busy || game != null) return;
        if (ActiveEntity is not { } actor) { Log("Selecione um objeto para editar seu controlador de animação."); return; }
        bool resume = timer.Enabled;
        timer.Stop();
        try
        {
            using var window = new StateMachineEditor(project, scene, actor, lens, warp);
            if (window.ShowDialog(this) != DialogResult.OK || !window.Model.Modified) return;
            var result = window.Model.Document();
            Change(() =>
            {
                if (result == null) actor.Remove("stateMachine");
                else actor["stateMachine"] = result;
            });
            Log("Controlador de " + actor.S("name") + (result == null ? " removido." : " aplicado."));
        }
        catch (Exception e) { Failure(e); }
        finally
        {
            if (resume && !IsDisposed) timer.Start();
            needsFrame = true;
        }
    }
}

internal sealed partial class StateMachineEditor : Form
{
    readonly record struct Choice(string Id, string Label)
    {
        public override string ToString() => Label;
    }
    static readonly Color Bar = Hex("#292929"), PanelBase = Hex("#383838"), WellColor = Hex("#202020"),
        Letters = Hex("#dedede"), Quiet = Hex("#c2c2c2"), Highlight = Hex("#2c5d87"), Amber = Hex("#ffcb86"), Live = Hex("#85d6ae");
    readonly Surface toolbar = new() { BackColor = Bar }, search = new() { BackColor = PanelBase },
        inspectorHead = new() { BackColor = Bar }, inspector = new() { BackColor = PanelBase, AutoScroll = true },
        playback = new() { BackColor = Bar }, signals = new() { BackColor = PanelBase }, footer = new() { BackColor = Bar };
    readonly StateMachineBoard board;
    readonly DirectView view = new();
    readonly CheckBox active, grounded;
    readonly Button duplicate, entry, addEdge, global, remove, arrange, undo, redo, apply, play, step, reset, test;
    readonly Label title, status, timing, activity, velocity;
    readonly AuthoringChoice states, transitions, camera, variable;
    readonly NumericUpDown variableValue;
    readonly Timer timer = new() { Interval = 16 };
    readonly Stopwatch clock = new();
    readonly JsonObject project;
    readonly JsonObject? lens;
    readonly bool warp;
    readonly MachineInputs inputs;
    SceneRenderer? renderer;
    bool syncing, dirty = true, playing;
    double debt;
    string? error, renderError, warning;
    public StateMachineModel Model { get; }
    public StateMachinePreview Player { get; private set; }

    public StateMachineEditor(JsonObject project, JsonObject scene, JsonObject actor, JsonObject? lens, bool warp)
    {
        this.project = project;
        this.lens = lens;
        this.warp = warp;
        Model = new StateMachineModel(scene, actor);
        inputs = new MachineInputs(scene, actor);
        Player = new StateMachinePreview(Model, inputs);
        Text = "Controlador de animação   /   " + actor.S("name") + "   —   Somnium";
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        Font = Face(12.5f);
        ForeColor = Letters;
        BackColor = Hex("#141414");
        KeyPreview = true;
        MinimumSize = new Size(1076, 706);
        ClientSize = new Size(1196, 744);
        board = new StateMachineBoard(this);
        Controls.AddRange([toolbar, search, board, inspectorHead, inspector, playback, view, signals, footer]);
        active = Flag(toolbar, "Ativo", 9, 7, 64);
        Tips.SetToolTip(active, "Dar prioridade ao controlador sobre o clipe individual. A direção de cena tem precedência.");
        Command(toolbar, "+ Estado", 78, 6, 87, () => AddState(), true);
        duplicate = Command(toolbar, "Duplicar", 168, 6, 75, () => Run(Model.Duplicate));
        entry = Command(toolbar, "Inicial", 246, 6, 66, () => Run(() => Model.SetInitial(Model.Node)));
        addEdge = Command(toolbar, "+ Transição", 325, 6, 108, () => StartWire(false), true);
        global = Command(toolbar, "+ Global", 436, 6, 82, () => StartWire(true));
        remove = Command(toolbar, "Excluir", 532, 6, 71, () => Run(Model.Remove));
        arrange = Command(toolbar, "Organizar", 617, 6, 84, ArrangeGraph);
        Command(toolbar, "Enquadrar", 704, 6, 94, board.Fit);
        undo = Command(toolbar, "Desfazer", 812, 6, 78, () => History(false));
        redo = Command(toolbar, "Refazer", 893, 6, 78, () => History(true));
        Tips.SetToolTip(entry, "Definir este estado como ponto de entrada do objeto");
        Tips.SetToolTip(global, "Adicionar uma transição disponível em qualquer estado, exceto no próprio destino");
        Tips.SetToolTip(addEdge, "Escolher o estado de destino ou arrastar a porta de saída do nó");
        Tips.SetToolTip(duplicate, "Duplicar o estado ou a transição   ·   Ctrl + D");
        Tips.SetToolTip(remove, "Excluir a seleção e, no caso de um estado, as transições ligadas a ele");
        states = search.Add(new AuthoringChoice(193) { AccessibleName = "Selecionar estado" }, 7, 5);
        transitions = search.Add(new AuthoringChoice(278) { AccessibleName = "Selecionar transição" }, 204, 5);
        timing = search.Add(Caption("", 310, 24, Letters, 12), 492, 5);
        title = inspectorHead.Add(Caption("Propriedades", 310, 26, Letters, 13, true), 10, 4);
        play = Command(playback, "Reproduzir", 7, 5, 94, TogglePlay, true);
        step = Command(playback, "Passo", 104, 5, 64, Advance);
        reset = Command(playback, "Reiniciar", 171, 5, 79, () => Restart());
        test = Command(playback, "Testar estado", 253, 5, 112, () => Restart(Model.Node));
        Tips.SetToolTip(test, "Começar a prévia pelo estado selecionado sem alterar o estado inicial salvo");
        camera = playback.Add(new AuthoringChoice(159) { AccessibleName = "Projeção da prévia" }, 375, 5);
        camera.Items.AddRange(["Enquadrar objeto", "Câmera do jogo", "Seguir objeto"]);
        if (lens != null) camera.Items.Add("Vista do editor");
        camera.SelectedIndex = 0;
        playback.Add(Caption("Parâmetros de teste", 185, 24, Letters, 12.5f, true), 552, 5).Name = "signalsTitle";
        velocity = signals.Add(Caption("", 269, 22, Letters, 12.5f, true), 10, 6);
        for (int i = 0; i < 3; i++)
        {
            int slot = i;
            int x = 9 + 91 * i;
            string key = "XYZ"[i].ToString();
            signals.Add(Caption(key, 15, 23, Quiet, 12), x, 32);
            var field = NumberBox(signals, "velocity" + key, x + 16, 32, 72, -1e6, 1e6, 2, .1m, inputs.Velocity[i]);
            field.ValueChanged += (_, _) => { if (!syncing) { inputs.Velocity[slot] = (double)field.Value; UpdateLive(); } };
        }
        grounded = Flag(signals, "No chão", 10, 62, 94);
        grounded.CheckedChanged += (_, _) => { if (!syncing) { inputs.Grounded = grounded.Checked; UpdateLive(); } };
        signals.Add(Caption("Vida", 51, 23, Letters, 12), 126, 62);
        var health = NumberBox(signals, "health", 180, 62, 99, -1e6, 1e6, 2, 1, inputs.Health);
        health.ValueChanged += (_, _) => { if (!syncing) { inputs.Health = (double)health.Value; UpdateLive(); } };
        signals.Add(Caption("Pontos", 90, 23, Letters, 12), 10, 90);
        var score = NumberBox(signals, "score", 104, 90, 175, -1e6, 1e6, 2, 1, inputs.Score);
        score.ValueChanged += (_, _) => { if (!syncing) { inputs.Score = (double)score.Value; UpdateLive(); } };
        variable = signals.Add(new AuthoringChoice(171) { AccessibleName = "Variável da partida" }, 10, 118);
        variableValue = NumberBox(signals, "variableValue", 186, 119, 93, -1e6, 1e6, 3, 1, 0);
        variable.SelectedIndexChanged += (_, _) => { if (!syncing) LoadVariable(); };
        variableValue.ValueChanged += (_, _) =>
        {
            if (!syncing && variable.SelectedItem is string key)
            {
                inputs.Variables[key] = (double)variableValue.Value;
                UpdateLive();
            }
        };
        activity = signals.Add(Caption("", 269, 56, Quiet, 12), 10, 147);
        status = footer.Add(Caption("", 820, 35, Quiet, 12), 10, 2);
        var cancel = Command(footer, "Cancelar", 0, 8, 86, () => DialogResult = DialogResult.Cancel);
        cancel.Name = "Cancel";
        CancelButton = cancel;
        apply = Command(footer, "Aplicar", 0, 8, 98, ApplyEdits, true);
        states.SelectedIndexChanged += (_, _) =>
        {
            if (!syncing && states.SelectedItem is Choice choice)
            {
                board.CancelGesture();
                SelectNode(choice.Id);
                board.Reveal(choice.Id);
            }
        };
        transitions.SelectedIndexChanged += (_, _) =>
        {
            if (!syncing && transitions.SelectedItem is Choice choice)
            {
                board.CancelGesture();
                if (choice.Id == "") SelectNode(Model.Node);
                else { SelectEdge(choice.Id); board.Reveal(Model.Node); }
            }
        };
        active.CheckedChanged += (_, _) => { if (!syncing) Run(() => Model.Enable(active.Checked), false, false); };
        camera.SelectedIndexChanged += (_, _) => dirty = true;
        view.Paint += (_, _) => dirty = true;
        view.Resize += (_, _) => dirty = true;
        view.MouseDown += (_, _) => board.Focus();
        Resize += (_, _) => ArrangeWindow();
        KeyDown += Shortcuts;
        timer.Tick += (_, _) => Pulse();
        Shown += (_, _) =>
        {
            try
            {
                renderer = new SceneRenderer(view.Handle, view.Width, view.Height, Path.Combine(Root, "Shaders"), warp);
                renderer.Warning += text => { warning = text; UpdateStatus(); };
                Render();
            }
            catch (Exception e) { RenderError(e); }
            board.Fit();
            board.Focus();
            timer.Start();
        };
        ArrangeWindow();
        RefreshFields();
    }
    void ArrangeWindow()
    {
        int w = ClientSize.Width, h = ClientSize.Height;
        int body = w - 351, preview = Math.Clamp(h / 3 - 7, 208, 390), y = h - preview - 77;
        toolbar.SetBounds(0, 0, w, 36);
        search.SetBounds(0, 38, body, 34);
        timing.Width = body - 499;
        board.SetBounds(0, 74, body, y - 76);
        inspectorHead.SetBounds(body + 2, 38, 349, 34);
        inspector.SetBounds(body + 2, 74, 349, h - 116);
        playback.SetBounds(0, y, body, 34);
        var label = playback.Controls["signalsTitle"]!;
        label.Left = Math.Max(540, body - 281);
        label.Width = body - label.Left - 5;
        view.SetBounds(0, y + 36, body - 293, preview);
        signals.SetBounds(body - 291, y + 36, 291, preview);
        footer.SetBounds(0, h - 40, w, 40);
        footer.Controls["Cancel"]!.Left = w - 204;
        apply.Left = w - 109;
        status.Width = w - 225;
    }
    static Button Command(Control parent, string title, int x, int y, int width, Action task, bool primary = false)
    {
        var button = parent.Add(Btn(title, width, task), x, y);
        button.Height = 24;
        button.TabStop = true;
        button.Font = Face(12.5f);
        button.ForeColor = Color.WhiteSmoke;
        button.BackColor = primary ? Highlight : Hex("#505050");
        button.FlatAppearance.MouseOverBackColor = primary ? Hex("#477da8") : Hex("#646464");
        return button;
    }
    static CheckBox Flag(Control parent, string title, int x, int y, int width) =>
        parent.Add(new CheckBox { Text = title, Font = Face(12.5f), FlatStyle = FlatStyle.Flat, ForeColor = Letters, Size = new Size(width, 22) }, x, y);
    static NumericUpDown NumberBox(Control parent, string name, int x, int y, int width, double min, double max, int digits, decimal step, double value) =>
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
            BackColor = WellColor,
            ForeColor = Letters,
            Width = width,
            TextAlign = HorizontalAlignment.Right,
            Value = (decimal)Math.Clamp(value, min, max)
        }, x, y);
    static void FillList(ComboBox box, IEnumerable<Choice> options, string selected)
    {
        box.BeginUpdate();
        try
        {
            box.Items.Clear();
            foreach (var item in options)
            {
                int slot = box.Items.Add(item);
                if (item.Id == selected) box.SelectedIndex = slot;
            }
            if (box.SelectedIndex < 0 && box.Items.Count > 0) box.SelectedIndex = 0;
        }
        finally { box.EndUpdate(); }
    }
    void LoadVariable()
    {
        bool old = syncing;
        syncing = true;
        try
        {
            string key = variable.SelectedItem as string ?? "";
            variableValue.Enabled = key != "" && variable.Enabled;
            variableValue.Value = (decimal)inputs.Variables.GetValueOrDefault(key);
        }
        finally { syncing = old; }
    }
    void RefreshFields(bool inspect = true)
    {
        syncing = true;
        try
        {
            var graph = Model.Graph;
            active.Enabled = graph.States.Length != 0;
            active.Checked = graph.Enabled;
            FillList(states, new[] { new Choice("", "Todos os estados"), new Choice("*", "Qualquer estado") }
                .Concat(graph.States.Select(s => new Choice(s.Id, s.Name))), Model.Node);
            FillList(transitions, new[] { new Choice("", "Transições por prioridade") }
                .Concat(graph.Transitions.Select((edge, i) => new Choice(edge.Id, $"{i + 1}.  {graph.Route(edge)}"))), Model.Route);
            var previous = variable.SelectedItem as string;
            variable.Items.Clear();
            foreach (var key in graph.Variables()) variable.Items.Add(key);
            variable.Enabled = variable.Items.Count > 0;
            if (!variable.Enabled) variable.Items.Add("Sem variáveis");
            variable.SelectedIndex = previous == null ? 0 : Math.Max(0, variable.Items.IndexOf(previous));
            LoadVariable();
            if (inspect) BuildInspector();
            UpdateButtons();
            UpdateLive();
            UpdateStatus();
            board.Invalidate();
        }
        finally { syncing = false; }
    }
    void UpdateButtons()
    {
        bool has = Model.Graph.States.Length > 0;
        bool state = Model.State != null && Model.Edge == null;
        duplicate.Enabled = remove.Enabled = state || Model.Edge != null;
        entry.Enabled = state && Model.Node != Model.Graph.Initial;
        addEdge.Enabled = Model.Graph.States.Length >= 2 && Model.Node != "";
        global.Enabled = Model.Graph.States.Length >= 2;
        arrange.Enabled = has;
        undo.Enabled = Model.CanUndo;
        redo.Enabled = Model.CanRedo;
        play.Enabled = reset.Enabled = has;
        step.Enabled = has && !playing;
        test.Enabled = state;
        play.Text = playing ? "Pausar" : Player.Frame == 0 ? "Reproduzir" : "Continuar";
        apply.Enabled = Model.Modified;
    }
    void UpdateStatus()
    {
        string? message = error ?? renderError ?? warning;
        if (message == null && board.Linking != "")
            message = "Clique no estado de destino. Esc cancela a conexão.";
        if (message == null && Model.Directed)
            message = "A direção de cena controla este objeto. O controlador ativo assume quando a faixa for desativada ou removida.";
        if (message == null && !Model.Graph.Enabled)
            message = "O controlador está desativado no jogo. A prévia local continua disponível.";
        if (message == null && Model.Edge is { } edge && edge.Conditions.Length == 0 && edge.Exit == 0)
            message = "Transição imediata. Adicione condições ou um tempo mínimo para aguardar no estado.";
        if (message == null && Model.State is { } state && Model.Edge == null && state.Clip.A("keys").Count == 0)
            message = "O estado não tem chaves. Edite o clipe ou copie um movimento existente.";
        status.Text = message ?? "Conecte as portas dos nós. Dê dois cliques em um estado para editar as chaves. Roda amplia e botão central desloca.";
        status.ForeColor = message == null ? Quiet : Amber;
        Tips.SetToolTip(status, status.Text);
    }
    void UpdateLive()
    {
        timing.Text = Player.Active == null ? "Sem estado inicial" : $"{Player.Active.Name}   ·   {Player.Elapsed:0.00} s   ·   {Player.Cycles:0.00} ciclos";
        velocity.Text = $"Velocidade   ·   {inputs.Speed:0.###}";
        string current = Player.Active?.Name ?? "Prévia parada";
        string change = Player.LastTransition is { } edge ? Model.Graph.Route(edge) : "Nenhuma troca";
        string stage = Player.Blending ? $"Mistura {Player.BlendProgress:P0}" : $"{Player.Changes} trocas";
        activity.Text = $"{current}    ·    {stage}\n{change}";
        activity.ForeColor = Player.Blending ? Live : Quiet;
        UpdateConditions();
        board.Invalidate();
    }
    internal void SelectNode(string id)
    {
        error = null;
        Model.Select(id);
        RefreshFields();
    }
    internal void SelectEdge(string id)
    {
        if (Model.Graph.Transition(id) is not { } edge) return;
        error = null;
        Model.Select(edge.From, id);
        RefreshFields();
    }
    void Run(Action edit, bool inspect = true, bool restart = true)
    {
        if (syncing) return;
        error = null;
        var before = Model.Graph;
        try
        {
            edit();
            if (restart && !ReferenceEquals(before, Model.Graph)) Restart();
            RefreshFields(inspect);
        }
        catch (Exception e) when (e is InvalidDataException or ArgumentException or InvalidOperationException or OverflowException)
        {
            error = e.Message;
            RefreshFields(inspect);
        }
    }
    void ApplyEdits()
    {
        if (!Model.Modified) return;
        try
        {
            var copy = Model.Actor.DeepClone().AsObject();
            var graph = Model.Document();
            if (graph == null) copy.Remove("stateMachine"); else copy["stateMachine"] = graph;
            static long Bytes(JsonObject value) => Encoding.UTF8.GetByteCount(value.ToJsonString());
            if (Bytes(project) - Bytes(Model.Actor) + Bytes(copy) > 96L * 1024 * 1024)
                throw new InvalidDataException("O projeto ultrapassaria 96 MiB. Reduza a quantidade de clipes ou chaves.");
            DialogResult = DialogResult.OK;
        }
        catch (Exception e) { error = e.Message; UpdateStatus(); }
    }
    void History(bool forward)
    {
        board.CancelGesture();
        Run(() => Model.History(forward));
        board.Reveal(Model.Node);
    }
    internal void AddState(PointF? point = null)
    {
        board.CancelGesture();
        bool first = Model.Graph.States.Length == 0;
        var source = first ? Model.Actor["animator"] as JsonObject : null;
        Run(() => Model.Add(first ? "Inicial" : "Estado", source, point));
        if (point == null) board.Fit();
    }
    internal void WireChanged()
    {
        addEdge.Text = board.Linking == "" ? "+ Transição" : "Cancelar";
        addEdge.Enabled = board.Linking != "" || Model.Graph.States.Length >= 2 && Model.Node != "";
        error = null;
        UpdateStatus();
    }
    void StartWire(bool any)
    {
        if (board.Linking != "") { board.CancelGesture(); return; }
        board.StartWire(any ? StateMachineModel.Any : Model.Node);
    }
    internal void Link(string from, string to) => Run(() => Model.Link(from, to));
    internal void MoveNode(string id, PointF point)
    {
        if (Model.Graph.State(id) is { } node)
            Run(() => Model.Update(node with { X = point.X, Y = point.Y }), false, false);
    }
    void ArrangeGraph()
    {
        Run(Model.Arrange, false, false);
        board.Fit();
    }
    internal void ShowBoardMenu(Point point, PointF position, string id, string edge)
    {
        var menu = new ContextMenuStrip { Font = Face(12.5f), BackColor = Bar, ForeColor = Letters, ShowImageMargin = false };
        menu.Closed += (_, _) => menu.Dispose();
        void Item(string text, Action task) => menu.Items.Add(text, null, (_, _) => task());
        if (id != "" && (Model.Graph.States.Length >= 2 || id == StateMachineModel.Entry))
            Item(id == StateMachineModel.Entry ? "Definir entrada" : "Criar transição", () => board.StartWire(id));
        if (Model.Graph.State(id) != null)
        {
            Item("Editar chaves", EditKeys);
            if (id != Model.Graph.Initial) Item("Definir como inicial", () => Run(() => Model.SetInitial(id)));
        }
        if (Model.Graph.State(id) != null || edge != "")
        {
            Item("Duplicar", () => Run(Model.Duplicate));
            Item("Excluir", () => Run(Model.Remove));
        }
        else if (id == "") Item("Novo estado aqui", () => AddState(position));
        Item("Enquadrar grafo", board.Fit);
        menu.Show(board, point);
    }
    internal void EditKeys()
    {
        if (Model.State is not { } state) return;
        Pause();
        timer.Stop();
        try
        {
            var actor = Model.Actor.DeepClone().AsObject();
            actor["animator"] = state.Clip.DeepClone();
            using var editor = new AnimationEditor(project, Model.Scene, actor, lens, warp);
            if (editor.ShowDialog(this) == DialogResult.OK && editor.Modified)
                Run(() => Model.ReplaceClip(editor.Document));
        }
        catch (Exception e) { error = e.Message; UpdateStatus(); }
        finally { if (!IsDisposed) { timer.Start(); dirty = true; } }
    }
    void Pause()
    {
        playing = false;
        debt = 0;
        clock.Reset();
        UpdateButtons();
    }
    void Restart(string? selected = null)
    {
        Pause();
        Player = new StateMachinePreview(Model, inputs, selected);
        UpdateLive();
        UpdateButtons();
        dirty = true;
    }
    void TogglePlay()
    {
        if (playing) { Pause(); return; }
        if (Player.Active == null) return;
        playing = true;
        clock.Restart();
        UpdateButtons();
        board.Focus();
    }
    void Advance()
    {
        if (playing || Player.Active == null) return;
        Player.Step();
        dirty = true;
        UpdateLive();
        UpdateButtons();
    }
    void Pulse()
    {
        if (playing)
        {
            debt += Math.Min(.2, clock.Elapsed.TotalSeconds);
            clock.Restart();
            if (debt >= 1.0 / 60)
            {
                while (debt >= 1.0 / 60) { Player.Step(); debt -= 1.0 / 60; }
                dirty = true;
                UpdateLive();
            }
        }
        if (dirty) Render();
    }
    JsonObject? PreviewLens()
    {
        if (camera.SelectedIndex == 1) return null;
        if (camera.SelectedIndex == 3) return lens;
        var item = camera.SelectedIndex == 2 ? Player.Target : Model.Actor;
        var world = SceneData.Transform(item);
        for (int i = 0; i < 64 && item.S("parent") != "" && Player.Scene.Item("entities", item.S("parent")) is { } parent; ++i)
        {
            world *= SceneData.Transform(parent);
            item = parent;
        }
        bool flat = Model.Scene.S("mode") == "2D";
        float yaw = flat ? 0 : 30, pitch = flat ? 0 : -20;
        var orientation = Quaternion.CreateFromYawPitchRoll(yaw * MathF.PI / 180, pitch * MathF.PI / 180, 0);
        var size = SceneData.Vec(Model.Actor["scale"], Vector3.One);
        float radius = Math.Max(1, Math.Max(Math.Abs(size.X), Math.Max(Math.Abs(size.Y), Math.Abs(size.Z))));
        var eye = world.Translation + Vector3.Transform(Vector3.UnitZ * (3 * radius + 1), orientation);
        return new JsonObject
        {
            ["position"] = new JsonArray(eye.X, eye.Y, eye.Z),
            ["rotation"] = new JsonArray(pitch, yaw, 0),
            ["camera"] = new JsonObject { ["projection"] = flat ? "orthographic" : "perspective", ["fov"] = 53, ["size"] = 3 * radius + 1 }
        };
    }
    void Render()
    {
        dirty = false;
        if (renderer == null || WindowState == FormWindowState.Minimized || view.Width < 2 || view.Height < 2) return;
        try
        {
            if (renderer.Width != view.Width || renderer.Height != view.Height) renderer.Resize(view.Width, view.Height);
            renderer.Render(project, Player.Scene, Player.Time, null, PreviewLens());
        }
        catch (Exception e) { RenderError(e); }
    }
    void RenderError(Exception error)
    {
        renderer?.Dispose();
        renderer = null;
        renderError = "Prévia visual indisponível   •   " + error.Message;
        UpdateStatus();
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape && board.Dragging) { board.CancelGesture(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
    void Shortcuts(object? sender, KeyEventArgs e)
    {
        if (e.Control && e.KeyCode == Keys.S) { board.Focus(); ApplyEdits(); }
        else if (e.Control && e.KeyCode == Keys.Z) History(false);
        else if (e.Control && e.KeyCode == Keys.Y) History(true);
        else if (ActiveControl is TextBox or ComboBox or NumericUpDown) return;
        else if (e.KeyCode == Keys.Space) TogglePlay();
        else if (e.KeyCode == Keys.F) board.Fit();
        else if (e.KeyCode == Keys.Insert) AddState();
        else if (e.KeyCode == Keys.Delete && remove.Enabled) Run(Model.Remove);
        else if (e.Control && e.KeyCode == Keys.D && duplicate.Enabled) Run(Model.Duplicate);
        else if (e.KeyCode == Keys.T && addEdge.Enabled) StartWire(false);
        else if (e.KeyCode == Keys.Right && !playing) Advance();
        else if (e.KeyCode == Keys.Home) Restart();
        else return;
        e.SuppressKeyPress = true;
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Dispose();
            renderer?.Dispose();
            renderer = null;
        }
        base.Dispose(disposing);
    }
}
