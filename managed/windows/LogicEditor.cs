// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    void OpenLogic()
    {
        if (busy || game != null) return;
        if (ActiveEntity is not { } actor) { Log("Selecione um objeto para programar seus eventos."); return; }
        bool resume = timer.Enabled;
        timer.Stop();
        try
        {
            using var editor = new LogicEditor(project, scene, actor, lens, warp);
            if (editor.ShowDialog(this) != DialogResult.OK || !editor.Model.Modified) return;
            var graph = editor.Model.Document();
            Change(() =>
            {
                if (graph == null) actor.Remove("logic");
                else actor["logic"] = graph;
            });
            Log("Lógica visual de " + actor.S("name") + (graph == null ? " removida." : " aplicada."));
        }
        catch (Exception ex) { Failure(ex); }
        finally
        {
            if (resume && !IsDisposed) timer.Start();
            needsFrame = true;
        }
    }
}

internal sealed partial class LogicEditor : Form
{
    static readonly Color Bar = Hex("#292929"), PanelBase = Hex("#383838"), Field = Hex("#222222"), Letters = Hex("#e0e0e0"),
        Quiet = Hex("#c2c2c2"), Amber = Hex("#f4c77f"), Red = Hex("#ffa18b"), Live = Hex("#83d8a8"), Highlight = Hex("#2c5d87");
    readonly Surface toolbar = new() { BackColor = Bar }, search = new() { BackColor = PanelBase }, playback = new() { BackColor = Bar },
        inspectorHead = new() { BackColor = Bar }, inspector = new() { BackColor = PanelBase, AutoScroll = true },
        panel = new() { BackColor = PanelBase }, footer = new() { BackColor = Bar };
    readonly AuthoringChoice blocks, diagnostics, events, camera, parameters;
    readonly NumericUpDown parameterValue;
    readonly CheckBox enabled;
    readonly Button duplicate, remove, arrange, undo, redo, fire, frame, second, skip, reset, apply;
    readonly Label title, status, summary, readout, counts, liveValue;
    readonly ListBox path;
    readonly LogicBoard board;
    readonly DirectView view = new();
    readonly JsonObject? editorLens;
    readonly bool warp;
    readonly string? runtimeDir;
    readonly Dictionary<string, double> seed = new(StringComparer.Ordinal);
    readonly System.Windows.Forms.Timer timer = new() { Interval = 33 };
    SceneRenderer? renderer;
    LogicPreview? preview;
    bool syncing, busy, dirty = true, closing;
    string? error, renderError, warning;
    public LogicModel Model { get; }
    public IReadOnlyList<LogicPreview.Visit> Visits => preview?.Visits ?? [];
    public LogicEditor(JsonObject project, JsonObject scene, JsonObject actor, JsonObject? lens, bool warp, string? runtimeDir = null)
    {
        Model = new LogicModel(project, scene, actor);
        editorLens = lens;
        this.warp = warp;
        this.runtimeDir = runtimeDir;
        Text = "Lógica visual   /   " + actor.S("name") + "   —   Somnium";
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        BackColor = Hex("#141414");
        Font = Face(12.5f);
        ForeColor = Letters;
        KeyPreview = true;
        MinimumSize = new Size(1120, 718);
        ClientSize = new Size(1260, 758);
        board = new LogicBoard(this);
        Controls.AddRange([toolbar, search, board, inspectorHead, inspector, playback, view, panel, footer]);
        enabled = Flag(toolbar, "Ativa", 9, 7, 64);
        Command(toolbar, "+ Evento", 75, 6, 90, () => Add("event"), true);
        Command(toolbar, "+ Ação", 168, 6, 80, () => Add("action"));
        Command(toolbar, "+ Se", 251, 6, 65, () => Add("branch"));
        Command(toolbar, "+ Variável", 319, 6, 93, () => Add("variable"));
        Command(toolbar, "+ Espera", 415, 6, 86, () => Add("wait"));
        duplicate = Command(toolbar, "Duplicar", 515, 6, 77, () => Run(Model.Duplicate));
        remove = Command(toolbar, "Excluir", 595, 6, 73, () => Run(Model.Remove));
        arrange = Command(toolbar, "Organizar", 683, 6, 86, ArrangeGraph);
        Command(toolbar, "Enquadrar", 772, 6, 92, board.Fit);
        undo = Command(toolbar, "Desfazer", 878, 6, 79, () => History(false));
        redo = Command(toolbar, "Refazer", 960, 6, 79, () => History(true));
        Tips.SetToolTip(enabled, "Ligar ou desligar apenas este grafo. As regras individuais permanecem ativas.");
        Tips.SetToolTip(duplicate, "Copiar o bloco selecionado sem duplicar as saídas   ·   Ctrl + D");
        Tips.SetToolTip(remove, "Excluir o bloco e desligar suas entradas   ·   Delete");
        Tips.SetToolTip(arrange, "Distribuir da esquerda para a direita, a partir dos eventos");
        blocks = search.Add(new AuthoringChoice(255) { AccessibleName = "Localizar bloco" }, 7, 5);
        diagnostics = search.Add(new AuthoringChoice(319) { AccessibleName = "Diagnósticos", DropDownWidth = 550 }, 268, 5);
        counts = search.Add(Caption("", 200, 24, Quiet, 12), 597, 5);
        title = inspectorHead.Add(Caption("", 326, 26, Letters, 13, true), 10, 4);
        playback.Add(Caption("Teste", 43, 24, Letters, 12.5f, true), 7, 5);
        events = playback.Add(new AuthoringChoice(182) { AccessibleName = "Evento da prévia", DropDownWidth = 330 }, 54, 5);
        fire = Command(playback, "Disparar", 240, 5, 83, () => _ = Simulate(true, 1), true);
        frame = Command(playback, "+ Quadro", 327, 5, 79, () => _ = Simulate(false, 1));
        second = Command(playback, "+ 1 s", 410, 5, 55, () => _ = Simulate(false, 60));
        skip = Command(playback, "+ 5 s", 469, 5, 54, () => _ = Simulate(false, 300));
        reset = Command(playback, "Reiniciar", 527, 5, 82, StopPreview);
        camera = playback.Add(new AuthoringChoice(127) { AccessibleName = "Vista do teste" }, 619, 5);
        camera.Items.AddRange(["Objeto", "Jogo"]);
        if (lens != null) camera.Items.Add("Editor");
        camera.SelectedIndex = 0;
        Tips.SetToolTip(fire, "Executar manualmente o evento selecionado na cópia da cena, sem verificar o gatilho");
        Tips.SetToolTip(reset, "Encerrar a cópia de teste e voltar à cena original");
        parameters = panel.Add(new AuthoringChoice(160) { AccessibleName = "Parâmetro inicial" }, 9, 7);
        parameterValue = NumberBox(panel, "Valor inicial", 174, 8, 91, -1e6, 1e6, 3, 1, 0);
        liveValue = panel.Add(Caption("", 91, 23, Live, 13, true), 174, 8);
        liveValue.TextAlign = ContentAlignment.MiddleRight;
        readout = panel.Add(Caption("Inicial", 75, 24, Quiet, 11.5f), 271, 7);
        Tips.SetToolTip(parameters, "Antes do teste, escolha a pontuação ou uma variável e informe o valor inicial");
        path = panel.Add(new ListBox
        {
            Name = "trace",
            AccessibleName = "Blocos executados",
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = 22,
            BackColor = Field,
            ForeColor = Letters,
            BorderStyle = BorderStyle.FixedSingle,
            IntegralHeight = false,
            Font = Face(12.5f),
            Width = 329,
            Height = 123
        }, 9, 38);
        summary = panel.Add(Caption("", 329, 54, Letters, 12), 9, 166);
        status = footer.Add(Caption("", 770, 34, Quiet, 12), 10, 3);
        var cancel = Command(footer, "Cancelar", 0, 8, 86, () => DialogResult = DialogResult.Cancel);
        cancel.Name = "Cancel";
        CancelButton = cancel;
        apply = Command(footer, "Aplicar", 0, 8, 98, ApplyEdits, true);
        enabled.CheckedChanged += (_, _) => { if (!syncing) Run(() => Model.Enable(enabled.Checked), false); };
        blocks.SelectedIndexChanged += (_, _) =>
        {
            if (syncing) return;
            board.CancelDrag();
            Choose(Picked(blocks));
            board.Reveal(Model.Selected);
        };
        diagnostics.SelectedIndexChanged += (_, _) =>
        {
            if (syncing || diagnostics.SelectedIndex < 1) return;
            var issue = Model.Issues[diagnostics.SelectedIndex - 1];
            Choose(issue.Id);
            board.Reveal(issue.Id);
            status.Text = issue.Message; status.ForeColor = issue.Error ? Red : Amber;
        };
        events.SelectedIndexChanged += (_, _) => { if (!syncing) StopPreview(); };
        parameters.SelectedIndexChanged += (_, _) => { if (!syncing) ReadParameter(); };
        parameterValue.ValueChanged += (_, _) => { if (!syncing && preview == null) seed[Picked(parameters)] = (double)parameterValue.Value; };
        path.DrawItem += DrawPathItem;
        path.SelectedIndexChanged += (_, _) =>
        {
            if (syncing || path.SelectedIndex < 0 || path.SelectedIndex >= Visits.Count) return;
            Choose(Visits[path.SelectedIndex].Id);
            board.Reveal(Model.Selected);
        };
        camera.SelectedIndexChanged += (_, _) => dirty = true;
        view.Paint += (_, _) => dirty = true;
        view.Resize += (_, _) => dirty = true;
        Resize += (_, _) => ArrangeWindow();
        KeyDown += Shortcuts;
        FormClosing += (_, _) => { closing = true; preview?.Dispose(); };
        timer.Tick += (_, _) => { if (dirty && !busy) Render(); };
        Shown += (_, _) =>
        {
            try
            {
                renderer = new SceneRenderer(view.Handle, view.Width, view.Height, Path.Combine(Root, "Shaders"), warp);
                renderer.Warning += text => { warning = text; Status(); };
                Render();
            }
            catch (Exception ex) { RenderFailure(ex); }
            board.Fit(); board.Focus(); timer.Start();
        };
        ArrangeWindow();
        RefreshFields();
    }
    void ArrangeWindow()
    {
        int w = ClientSize.Width, h = ClientSize.Height;
        int body = w - 351, height = Math.Clamp(h / 3 - 8, 214, 340), y = h - height - 78;
        toolbar.SetBounds(0, 0, w, 36);
        search.SetBounds(0, 38, body, 34);
        counts.Width = body - 605;
        board.SetBounds(0, 74, body, y - 76);
        inspectorHead.SetBounds(body + 2, 38, 349, 34);
        inspector.SetBounds(body + 2, 74, 349, h - 116);
        playback.SetBounds(0, y, body, 34);
        view.SetBounds(0, y + 36, body - 349, height);
        panel.SetBounds(body - 347, y + 36, 347, height);
        path.Height = height - 106;
        summary.Top = height - 65;
        summary.Height = 61;
        footer.SetBounds(0, h - 40, w, 40);
        footer.Controls["Cancel"]!.Left = w - 204;
        apply.Left = w - 109;
        status.Width = w - 225;
    }
    static CheckBox Flag(Control parent, string text, int x, int y, int width) =>
        parent.Add(new CheckBox { Text = text, Font = Face(12.5f), FlatStyle = FlatStyle.Flat, ForeColor = Letters, Size = new Size(width, 22) }, x, y);
    static Button Command(Control parent, string text, int x, int y, int width, Action task, bool primary = false)
    {
        var b = parent.Add(Btn(text, width, task), x, y);
        b.TabStop = true; b.Height = 24; b.Font = Face(12.5f);
        b.ForeColor = Color.WhiteSmoke;
        b.BackColor = primary ? Highlight : Hex("#505050");
        b.FlatAppearance.MouseOverBackColor = primary ? Hex("#477da8") : Hex("#646464");
        return b;
    }
    static NumericUpDown NumberBox(Control parent, string key, int x, int y, int width, double min, double max, int digits, decimal step, double value) =>
        parent.Add(new NumericUpDown
        {
            Name = key,
            AccessibleName = key,
            Minimum = (decimal)min,
            Maximum = (decimal)max,
            Width = width,
            Font = Face(12.5f),
            DecimalPlaces = digits,
            Increment = step,
            TextAlign = HorizontalAlignment.Right,
            BackColor = Field,
            ForeColor = Letters,
            BorderStyle = BorderStyle.FixedSingle,
            Value = (decimal)Math.Clamp(value, min, max)
        }, x, y);
    static string Picked(ComboBox list) => list.SelectedItem is RuleCatalog.Choice option ? option.Id : "";
    static void FillList(ComboBox box, IEnumerable<RuleCatalog.Choice> items, string current)
    {
        box.BeginUpdate();
        try
        {
            box.Items.Clear();
            foreach (var option in items)
            {
                int at = box.Items.Add(option);
                if (option.Id == current) box.SelectedIndex = at;
            }
            if (box.Items.Count > 0 && box.SelectedIndex < 0) box.SelectedIndex = 0;
        }
        finally { box.EndUpdate(); }
    }
    void RefreshFields(bool inspect = true)
    {
        syncing = true;
        try
        {
            var nodes = Model.Graph.Nodes;
            string eventId = Picked(events), parameter = Picked(parameters);
            enabled.Checked = Model.Graph.Enabled;
            FillList(blocks, new[] { new RuleCatalog.Choice("", "Visão geral") }.Concat(nodes.Select((n, i) =>
                new RuleCatalog.Choice(n.Id, $"{i + 1}.   {Model.Describe(n)}"))), Model.Selected);
            var active = nodes.Where(n => n.Kind == "event").ToArray();
            FillList(events, active.Select(n => new RuleCatalog.Choice(n.Id, $"{Array.IndexOf(nodes, n) + 1}.   {RuleCatalog.EventSummary(n.Rule)}")), eventId);
            FillList(parameters, new[] { new RuleCatalog.Choice("$score", "Pontos") }.Concat(Model.VariableNames().Where(LogicOperand.ValidName)
                .Distinct(StringComparer.Ordinal).Select(v => new RuleCatalog.Choice(v, v))), parameter);
            ReadParameter();
            diagnostics.Items.Clear();
            int errors = Model.Issues.Count(i => i.Error);
            diagnostics.Items.Add(Model.Issues.Count == 0 ? "Sem problemas no grafo" : $"{errors} erros   ·   {Model.Issues.Count - errors} avisos");
            foreach (var issue in Model.Issues)
            {
                int i = Array.FindIndex(nodes, n => n.Id == issue.Id);
                diagnostics.Items.Add((i < 0 ? "Grafo" : $"Bloco {i + 1}") + "   ·   " + issue.Message);
            }
            diagnostics.SelectedIndex = 0;
            diagnostics.ForeColor = errors > 0 ? Red : Model.Issues.Count > 0 ? Amber : Live;
            counts.Text = $"{nodes.Length} {(nodes.Length == 1 ? "bloco" : "blocos")}   ·   {active.Length} {(active.Length == 1 ? "evento" : "eventos")}";
            if (inspect) BuildInspector();
            UpdateProblem();
            UpdateButtons(); Status();
            board.Invalidate();
        }
        finally { syncing = false; }
    }
    void UpdateButtons()
    {
        bool any = Model.Graph.Nodes.Length > 0;
        toolbar.Enabled = search.Enabled = board.Enabled = inspector.Enabled = !busy;
        events.Enabled = !busy && events.Items.Count > 0;
        enabled.Enabled = any;
        duplicate.Enabled = remove.Enabled = Model.Current != null;
        arrange.Enabled = any;
        undo.Enabled = Model.CanUndo; redo.Enabled = Model.CanRedo;
        apply.Enabled = !busy && Model.Modified && Model.Valid;
        fire.Enabled = !busy && events.Enabled && Model.Valid && (preview == null || preview.CanFire);
        fire.Text = busy ? "Aguarde" : "Disparar";
        reset.Enabled = !busy && preview != null;
        frame.Enabled = second.Enabled = skip.Enabled = !busy && preview?.Active == true;
        parameterValue.Enabled = !busy && preview == null;
        parameters.Enabled = path.Enabled = !busy;
        camera.Enabled = !busy;
        if (preview == null) summary.Text = "Disparar executa o fluxo manualmente em uma cópia. O teste ignora o gatilho original e não carrega scripts.";
    }
    internal void Status()
    {
        var issue = Model.Issues.FirstOrDefault(i => i.Id == Model.Selected) ?? Model.Issues.FirstOrDefault();
        var message = error ?? renderError ?? warning ?? preview?.Warning;
        if (message == null && busy) message = "Executando a prévia isolada no núcleo da Somnium…";
        if (message == null && board.Wiring) message = "Clique em outro bloco ou em uma área vazia para criar o próximo. Esc cancela o fio.";
        if (message == null && issue != null) message = issue.Message;
        if (message == null && !Model.Graph.Enabled) message = "O grafo está desativado na partida. O teste manual continua disponível.";
        if (message == null && preview != null && !preview.CanFire) message = "Reinicie o teste para disparar novamente esta entrada.";
        status.Text = message ?? (preview != null ? "As linhas verdes indicam o percurso na cópia sem scripts. Editar encerra a prévia." :
            "Arraste uma saída para outro bloco ou para a grade. Use a roda para ampliar e o botão central para navegar.");
        status.ForeColor = error != null || issue?.Error == true ? Red : message != null ? Amber : Quiet;
        Tips.SetToolTip(status, status.Text);
    }
    void Run(Action edit, bool inspect = true)
    {
        if (busy || syncing) return;
        error = null;
        var before = Model.Graph;
        try
        {
            edit();
            if (preview != null && !ReferenceEquals(before, Model.Graph)) StopPreview();
            RefreshFields(inspect);
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or InvalidOperationException or OverflowException)
        {
            error = ex.Message;
            RefreshFields(inspect);
        }
    }
    void ApplyEdits()
    {
        if (busy || !apply.Enabled) return;
        try
        {
            var actor = Model.Actor.DeepClone().AsObject();
            var result = Model.Document();
            if (result == null) actor.Remove("logic"); else actor["logic"] = result;
            static long SizeOf(JsonObject data) => Encoding.UTF8.GetByteCount(data.ToJsonString());
            if (SizeOf(Model.Project) - SizeOf(Model.Actor) + SizeOf(actor) > 96L * 1024 * 1024)
                throw new InvalidDataException("O projeto ultrapassaria 96 MiB. Reduza o tamanho dos recursos.");
            DialogResult = DialogResult.OK;
        }
        catch (Exception ex) { error = ex.Message; Status(); }
    }
    internal void Choose(string id)
    {
        if (busy) return;
        error = null;
        Model.Select(id);
        RefreshFields();
        if (Model.Current is { Kind: "event" } n && Picked(events) != n.Id)
            for (int i = 0; i < events.Items.Count; ++i)
                if (events.Items[i] is RuleCatalog.Choice option && option.Id == n.Id) { events.SelectedIndex = i; break; }
    }
    void Add(string kind, PointF? at = null)
    {
        board.CancelDrag();
        Run(() => Model.Add(kind, at));
        if (at == null) board.Fit();
        else board.Reveal(Model.Selected);
        if (Model.Current?.Kind == "event") Choose(Model.Selected);
    }
    void ArrangeGraph()
    {
        board.CancelDrag();
        Run(Model.Arrange);
        board.Fit();
    }
    void History(bool forward)
    {
        board.CancelDrag();
        Run(() => Model.History(forward));
        board.Reveal(Model.Selected);
    }
    internal void MoveBlock(string id, PointF point)
    {
        if (Model.Graph.Find(id) is { } block)
            Run(() => Model.Update(block with { X = point.X, Y = point.Y }), false);
    }
    internal void Connect(string id, bool negative, string target) => Run(() => Model.Link(id, negative, target));
    void MenuAt(Point at, IEnumerable<(string Text, Action Action)> entries)
    {
        var menu = new ContextMenuStrip { BackColor = Bar, ForeColor = Letters, Font = Face(12.5f), ShowImageMargin = false };
        menu.Closed += (_, _) => menu.Dispose();
        foreach (var item in entries) menu.Items.Add(item.Text, null, (_, _) => item.Action());
        menu.Show(board, at);
    }
    internal void CreationMenu(Point point, PointF position, string source = "", bool negative = false)
    {
        List<(string, Action)> commands = [];
        foreach (var (kind, name) in LogicBlock.Types)
        {
            if (source != "" && kind == "event") continue;
            commands.Add(("+ " + name, () =>
            {
                if (source == "") Add(kind, position);
                else
                {
                    Run(() => Model.AddFrom(source, negative, kind, position));
                    board.Reveal(Model.Selected);
                }
            }
            ));
        }
        commands.Add(("Enquadrar grafo", board.Fit));
        MenuAt(point, commands);
    }
    internal void BlockMenu(Point point, LogicBlock block)
    {
        List<(string, Action)> commands = [];
        if (!block.Terminal) commands.Add((block.Decision ? "Conectar Sim" : "Conectar saída", () => board.BeginLink(block.Id, false)));
        if (block.Decision) commands.Add(("Conectar Não", () => board.BeginLink(block.Id, true)));
        if (block.Next != "") commands.Add((block.Decision ? "Desligar Sim" : "Desligar saída", () => Connect(block.Id, false, "")));
        if (block.Otherwise != "") commands.Add(("Desligar Não", () => Connect(block.Id, true, "")));
        commands.Add(("Duplicar", () => Run(Model.Duplicate)));
        commands.Add(("Excluir", () => Run(Model.Remove)));
        MenuAt(point, commands);
    }
    internal void WireMenu(Point point, string id, bool negative) => MenuAt(point,
        [("Mudar destino", () => board.BeginLink(id, negative)), ("Desligar", () => Connect(id, negative, ""))]);

    void ReadParameter()
    {
        bool was = syncing;
        syncing = true;
        try
        {
            var key = Picked(parameters);
            double value = preview == null ? seed.GetValueOrDefault(key) : key == "$score" ? preview.State.N("score") : preview.Variables.GetValueOrDefault(key);
            parameterValue.Value = (decimal)Math.Clamp(value, -1e6, 1e6);
            parameterValue.Visible = preview == null;
            liveValue.Visible = preview != null;
            liveValue.Text = value.ToString("0.###");
            readout.Text = preview == null ? "Inicial" : "Atual";
            Tips.SetToolTip(parameterValue, $"{(key == "$score" ? "Pontos" : key)}   ·   {value:0.#####}");
        }
        finally { syncing = was; }
    }
    void StopPreview()
    {
        preview?.Dispose(); preview = null;
        path.Items.Clear();
        ReadParameter();
        UpdateButtons(); Status();
        board.Invalidate(); dirty = true;
    }
    async Task Simulate(bool trigger, int ticks)
    {
        if (busy || closing || !Model.Valid || Picked(events) == "") return;
        error = null; busy = true;
        UpdateButtons(); Status();
        try
        {
            if (preview == null)
            {
                var names = Model.VariableNames().Where(LogicOperand.ValidName).ToHashSet();
                var values = seed.Where(pair => names.Contains(pair.Key)).ToDictionary(p => p.Key, p => p.Value);
                preview = new LogicPreview(Model, Picked(events), runtimeDir);
                await preview.Begin(Model, values, seed.GetValueOrDefault("$score"));
            }
            if (closing) return;
            if (trigger) await preview.Fire();
            else await preview.Advance(ticks);
            if (closing) return;
            DrawResults();
        }
        catch (Exception ex)
        {
            if (!closing)
            {
                error = ex.Message;
                StopPreview();
            }
        }
        finally
        {
            busy = false;
            if (!closing) { UpdateButtons(); Status(); dirty = true; board.Invalidate(); }
        }
    }
    void DrawResults()
    {
        if (preview == null) return;
        path.BeginUpdate();
        try
        {
            path.Items.Clear();
            foreach (var visit in preview.Visits)
            {
                var n = Model.Graph.Find(visit.Id);
                if (n == null) continue;
                string text = Model.Describe(n);
                if (visit.Branch != null) text = (visit.Branch.Value ? "Sim   ·   " : "Não   ·   ") + text;
                path.Items.Add(text);
            }
            if (path.Items.Count > 0) path.TopIndex = Math.Max(0, path.Items.Count - path.Height / path.ItemHeight);
        }
        finally { path.EndUpdate(); }
        var state = preview.State;
        ReadParameter();
        string result = PreviewResult(preview);
        summary.Text = $"{state.N("time"):0.00} s    ·    Pontos {state.N("score"):0.##}    ·    Vida {state.N("health"):0.##}    ·    {preview.Fired} {(preview.Fired == 1 ? "disparo" : "disparos")}\n" + result;
        Tips.SetToolTip(summary, summary.Text);
    }
    string PreviewResult(LogicPreview test)
    {
        if (test.State.S("result") is { Length: > 0 } ending) return ending;
        if (test.Visits.LastOrDefault().Id is not { } last || Model.Graph.Find(last) is not { } n)
            return "Nenhum bloco executado.";
        if (n.Kind == "variable") return n.Name + " = " + test.Variables.GetValueOrDefault(n.Name).ToString("0.###");
        if (n.Kind == "wait") return "Aguardando " + n.Seconds.ToString("0.###") + " s. Avance o relógio.";
        if (n.Kind != "action") return Model.Describe(n);
        var source = test.Scene.Item("entities", Model.Actor.S("id"));
        var target = source == null ? null : n.Rule.Recipient(test.Scene, source);
        return n.Rule.Action switch
        {
            "message" => test.State.S("message"),
            "color" => "Cor   ·   " + target?["mesh"].S("color"),
            "enable" or "disable" or "toggle" => target.B("active") ? "Objeto ativo" : "Objeto inativo",
            "destroy" => target == null ? "Objeto removido." : "Objeto ainda presente.",
            "scene" or "restart" => "Cena   ·   " + test.Scene.S("name"),
            "spawn" => "Objetos na cena   ·   " + test.Scene.A("entities").Count,
            "sound" => "O teste mantém o áudio silenciado.",
            _ => Model.Describe(n)
        };
    }
    void DrawPathItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= path.Items.Count) return;
        bool selected = e.State.HasFlag(DrawItemState.Selected);
        using var fill = new SolidBrush(selected ? Highlight : e.Index % 2 == 0 ? Field : Bar);
        e.Graphics.FillRectangle(fill, e.Bounds);
        var area = e.Bounds;
        PaintText(e.Graphics, (e.Index + 1).ToString(), new Rectangle(area.X + 4, area.Y, 31, area.Height), 11.5f, Live, true);
        PaintText(e.Graphics, path.Items[e.Index]?.ToString() ?? "", new Rectangle(area.X + 36, area.Y, area.Width - 41, area.Height), 12, Letters);
    }
    JsonObject? Lens(JsonObject scene)
    {
        if (camera.SelectedIndex == 1 || scene.S("id") != Model.Scene.S("id")) return null;
        if (camera.SelectedIndex == 2) return editorLens;
        if (scene.Item("entities", Model.Actor.S("id")) is not { } actor) return null;
        var world = SceneData.Transform(actor);
        for (int i = 0; i < 64 && actor.S("parent") != "" && scene.Item("entities", actor.S("parent")) is { } parent; ++i)
        {
            world *= SceneData.Transform(parent); actor = parent;
        }
        bool flat = scene.S("mode") == "2D";
        float yaw = flat ? 0 : 28, pitch = flat ? 0 : -20;
        var basis = Quaternion.CreateFromYawPitchRoll(yaw * MathF.PI / 180, pitch * MathF.PI / 180, 0);
        var scales = SceneData.Vec(Model.Actor["scale"], Vector3.One);
        float size = Math.Max(1, Math.Max(Math.Abs(scales.X), Math.Max(Math.Abs(scales.Y), Math.Abs(scales.Z))));
        var eye = world.Translation + Vector3.Transform(Vector3.UnitZ * (size * 2.6f + 1), basis);
        return new JsonObject
        {
            ["position"] = new JsonArray(eye.X, eye.Y, eye.Z),
            ["rotation"] = new JsonArray(pitch, yaw, 0),
            ["camera"] = new JsonObject { ["projection"] = flat ? "orthographic" : "perspective", ["size"] = size * 3.2, ["fov"] = 50 }
        };
    }
    void Render()
    {
        dirty = false;
        if (renderer == null || WindowState == FormWindowState.Minimized || view.Width < 2 || view.Height < 2) return;
        try
        {
            if (renderer.Width != view.Width || renderer.Height != view.Height) renderer.Resize(view.Width, view.Height);
            var scene = preview?.Ready == true ? preview.Scene : Model.Scene;
            renderer.Render(Model.Project, scene, preview?.State.N("time") ?? 0, null, Lens(scene));
        }
        catch (Exception ex) { RenderFailure(ex); }
    }
    void RenderFailure(Exception ex)
    {
        renderError = "Prévia visual indisponível   •   " + ex.Message;
        renderer?.Dispose(); renderer = null; Status();
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (CaptureKey(keyData & Keys.KeyCode)) return true;
        if (keyData == Keys.Escape && board.Dragging) { board.CancelDrag(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
    void Shortcuts(object? sender, KeyEventArgs e)
    {
        if (busy) return;
        if (e.Control && e.KeyCode == Keys.S) { board.Focus(); ApplyEdits(); }
        else if (e.Control && e.KeyCode == Keys.Z) History(false);
        else if (e.Control && e.KeyCode == Keys.Y) History(true);
        else if (ActiveControl is TextBox or ComboBox or NumericUpDown) return;
        else if (e.KeyCode == Keys.F) board.Fit();
        else if (e.KeyCode == Keys.Delete && remove.Enabled) Run(Model.Remove);
        else if (e.Control && e.KeyCode == Keys.D && duplicate.Enabled) Run(Model.Duplicate);
        else if (e.KeyCode == Keys.Space && fire.Enabled) _ = Simulate(true, 1);
        else if (e.KeyCode == Keys.Right && frame.Enabled) _ = Simulate(false, 1);
        else if (e.KeyCode == Keys.Home && reset.Enabled) StopPreview();
        else return;
        e.SuppressKeyPress = true;
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            closing = true;
            timer.Dispose();
            preview?.Dispose(); preview = null;
            renderer?.Dispose(); renderer = null;
        }
        base.Dispose(disposing);
    }
}
