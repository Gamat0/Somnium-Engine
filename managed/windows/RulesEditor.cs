// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    RuleEntry? copiedRule;
    string copiedRuleProject = "";

    void OpenRules()
    {
        if (busy || game != null) return;
        if (ActiveEntity is not { } obj) { Log("Selecione um objeto para editar os eventos."); return; }
        bool resume = timer.Enabled;
        timer.Stop();
        try
        {
            using var editor = new RulesEditor(project, scene, obj, copiedRuleProject == project.S("id") ? copiedRule : null);
            bool accepted = editor.ShowDialog(this) == DialogResult.OK;
            copiedRule = editor.Copied;
            copiedRuleProject = project.S("id");
            if (!accepted || !editor.Modified) return;
            var entries = editor.Document;
            Change(() =>
            {
                if (entries.Count == 0) obj.Remove("rules");
                else obj["rules"] = entries;
            });
            Log($"{obj.S("name")}   •   {entries.Count} regras aplicadas.");
        }
        catch (Exception ex) { Failure(ex); }
        finally
        {
            if (resume && !IsDisposed) timer.Start();
            needsFrame = true;
        }
    }
}

internal sealed partial class RulesEditor : Form
{
    readonly JsonObject project, scene, obj;
    readonly RuleBook book;
    static readonly Color Main = Hex("#383838"), Bar = Hex("#282828"), Field = Hex("#242424"),
        TextColor = Hex("#dddddd"), Quiet = Hex("#b9b9b9"), Active = Hex("#2c5d87"), Pale = Hex("#92c8fa");
    readonly Surface toolbar = new() { BackColor = Bar }, sidebar = new() { BackColor = Bar },
        detail = new() { BackColor = Main }, footer = new() { BackColor = Bar };
    readonly ListBox rows = new()
    {
        BackColor = Hex("#303030"),
        ForeColor = TextColor,
        BorderStyle = BorderStyle.None,
        IntegralHeight = false,
        ItemHeight = 50,
        DrawMode = DrawMode.OwnerDrawFixed,
        Font = Face(12.5f),
        AccessibleName = "Ordem das regras"
    };
    readonly AuthoringChoice template, when, action, destination;
    readonly ComboBox test;
    readonly TextBox value;
    readonly CheckBox once;
    readonly Button add, duplicate, copy, paste, remove, up, down, undo, redo, grab, color, simulate, accept;
    readonly Label ordinal, total, error, condition, payload, targetLabel, whenInfo, effectInfo, result, empty;
    bool syncing, capturing;
    CancellationTokenSource? preview;
    public RuleEntry? Copied { get; private set; }
    public bool Modified => book.Modified;
    public JsonArray Document => book.Document;

    public RulesEditor(JsonObject project, JsonObject scene, JsonObject obj, RuleEntry? clipboard)
    {
        this.project = project;
        this.scene = scene;
        this.obj = obj;
        Copied = clipboard;
        book = new(obj);
        Text = "Regras   /   " + obj.S("name") + "   —   Somnium";
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.None;
        Font = Face(12.5f);
        BackColor = Hex("#151515");
        ForeColor = TextColor;
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(934, 602);
        ClientSize = new Size(986, 604);
        Controls.AddRange([toolbar, sidebar, detail, footer]);
        template = toolbar.Add(new AuthoringChoice(182) { AccessibleName = "Modelo de regra" }, 8, 6);
        template.Items.AddRange(RuleCatalog.Templates.Keys.ToArray());
        template.SelectedIndex = 0;
        add = Command(toolbar, "+ Regra", 193, 6, 78, () => Add(RuleCatalog.Templates.Values.ElementAt(template.SelectedIndex)), true);
        undo = Command(toolbar, "Desfazer", 288, 6, 73, () => History(false));
        redo = Command(toolbar, "Refazer", 364, 6, 70, () => History(true));
        up = Command(toolbar, "Subir", 451, 6, 57, () => MoveEntry(-1));
        down = Command(toolbar, "Descer", 511, 6, 61, () => MoveEntry(1));
        duplicate = Command(toolbar, "Duplicar", 589, 6, 75, () => Add(book.Current));
        copy = Command(toolbar, "Copiar", 667, 6, 65, CopyEntry);
        paste = Command(toolbar, "Colar", 735, 6, 60, () => Add(Copied));
        remove = Command(toolbar, "Excluir", 812, 6, 72, DeleteEntry);
        Tips.SetToolTip(add, "Inserir o modelo escolhido depois da regra atual   •   Ctrl + N");
        Tips.SetToolTip(duplicate, "Duplicar a regra atual   •   Ctrl + D");
        Tips.SetToolTip(copy, "Copiar para outro objeto deste projeto");
        Tips.SetToolTip(paste, "Colar a regra copiada e revisar o destino");
        Tips.SetToolTip(up, "Subir   •   Ctrl + ↑");
        Tips.SetToolTip(down, "Descer   •   Ctrl + ↓");

        total = sidebar.Add(Caption("", 278, 28, TextColor, 12.5f, true), 10, 1);
        sidebar.Controls.Add(rows);
        rows.DrawItem += DrawRule;
        rows.SelectedIndexChanged += (_, _) =>
        {
            if (!syncing && rows.SelectedIndex >= 0) { book.Select(rows.SelectedIndex); LoadEntry(); }
        };

        ordinal = detail.Add(Caption("", 310, 26, TextColor, 13, true), 14, 4);
        once = detail.Add(new CheckBox
        {
            Text = "Somente uma vez",
            ForeColor = TextColor,
            FlatStyle = FlatStyle.Flat,
            Size = new Size(152, 22),
            Font = Face(12.5f)
        }, 395, 6);
        FieldLabel("Quando", 36);
        when = detail.Add(new AuthoringChoice(372) { AccessibleName = "Evento" }, 139, 36);
        when.Items.AddRange(RuleCatalog.Events.Select(o => (object)new RuleCatalog.Choice(o.Key, o.Value)).ToArray());
        condition = FieldLabel("Condição", 68);
        test = detail.Add(new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDown,
            FlatStyle = FlatStyle.Flat,
            MaxLength = 256,
            Font = Face(12.5f),
            ForeColor = TextColor,
            BackColor = Field,
            AccessibleName = "Condição",
            MaxDropDownItems = 14
        }, 139, 68);
        grab = Command(detail, "Capturar tecla", 400, 67, 115, BeginCapture);
        grab.LostFocus += (_, _) =>
        {
            if (!capturing || Disposing) return;
            capturing = false;
            grab.Text = "Capturar tecla";
            UpdateCommands();
        };
        whenInfo = detail.Add(Caption("", 500, 36, Quiet, 12), 14, 96);
        detail.Add(Caption("Resposta", 200, 24, TextColor, 13, true), 14, 145);
        FieldLabel("Ação", 175);
        action = detail.Add(new AuthoringChoice(372) { AccessibleName = "Ação" }, 139, 175);
        action.Items.AddRange(RuleCatalog.Actions.Select(o => (object)new RuleCatalog.Choice(o.Key, o.Value)).ToArray());
        targetLabel = FieldLabel("Destino", 207);
        destination = detail.Add(new AuthoringChoice(372) { AccessibleName = "Destino" }, 139, 207);
        payload = FieldLabel("Valor", 239);
        value = detail.Add(Input("", 372), 139, 240);
        value.Font = Face(12.5f);
        value.ForeColor = TextColor;
        value.BackColor = Field;
        value.MaxLength = 256;
        value.AccessibleName = "Valor da ação";
        color = Command(detail, "Escolher cor", 400, 238, 115, PickColor);
        effectInfo = detail.Add(Caption("", 500, 38, Quiet, 12), 14, 268);
        detail.Add(Caption("Teste da regra", 170, 26, TextColor, 13, true), 14, 320);
        simulate = Command(detail, "Testar uma vez", 14, 352, 127, () => _ = Simulate(), true);
        var note = detail.Add(Caption("Usa uma cópia da cena com áudio, scripts e outras regras desativados.", 370, 38, Quiet, 12), 152, 345);
        note.Name = "SimulationNote";
        result = detail.Add(Caption("", 520, 78, TextColor, 12.5f), 14, 395);
        result.BackColor = Bar;
        result.Padding = new Padding(10, 4, 10, 4);
        detail.Paint += (_, e) =>
        {
            using var line = new Pen(Hex("#202020"));
            foreach (int y in new[] { 138, 313 }) e.Graphics.DrawLine(line, 0, y, detail.Width, y);
        };

        empty = this.Add(Caption("Escolha um modelo na barra e clique em + Regra para começar.", 600, 60, TextColor, 13), 300, 136);
        empty.TextAlign = ContentAlignment.MiddleCenter;
        empty.BackColor = Main;
        error = footer.Add(Caption("", 655, 30, TextColor, 12.5f), 12, 5);
        var cancel = Command(footer, "Cancelar", 0, 8, 82, () => DialogResult = DialogResult.Cancel);
        cancel.Name = "Cancel";
        CancelButton = cancel;
        accept = Command(footer, "Aplicar", 0, 8, 94, Accept, true);

        when.SelectedIndexChanged += (_, _) =>
        {
            if (!syncing && book.Current is { } r && when.SelectedItem is RuleCatalog.Choice item) Replace(r.WithEvent(item.Id));
        };
        action.SelectedIndexChanged += (_, _) =>
        {
            if (!syncing && book.Current is { } r && action.SelectedItem is RuleCatalog.Choice item) Replace(r.WithAction(item.Id));
        };
        destination.SelectedIndexChanged += (_, _) =>
        {
            if (!syncing && book.Current is { } r && destination.SelectedItem is RuleCatalog.Choice item)
                EditField(r with { Target = item.Id });
        };
        once.CheckedChanged += (_, _) =>
        {
            if (!syncing && book.Current is { } r) EditField(r with { Once = once.Checked });
        };
        value.TextChanged += (_, _) =>
        {
            if (!syncing && book.Current is { } r)
            {
                string text = r.ValueKind == "number" ? RuleEntry.DecimalText(value.Text) : value.Text;
                if (r.ValueKind == "variable")
                {
                    int separator = text.IndexOf('=');
                    if (separator >= 0) text = text[..(separator + 1)] + RuleEntry.DecimalText(text[(separator + 1)..]);
                }
                EditField(r with { Value = text }, "value");
            }
        };
        test.TextChanged += (_, _) =>
        {
            if (!syncing && book.Current is { } r)
            {
                string text = r.When is "timer" or "score" ? RuleEntry.DecimalText(test.Text) : test.Text;
                EditField(r with { Test = text }, "test");
            }
        };
        KeyPreview = true;
        KeyDown += (_, e) =>
        {
            if (capturing && CaptureKey(e.KeyCode)) e.SuppressKeyPress = true;
        };
        Resize += (_, _) => ResizePanes();
        FormClosing += (_, _) => preview?.Cancel();
        ResizePanes();
        RefreshBook();
    }

    Label FieldLabel(string label, int y) => detail.Add(Caption(label, 122, 24, TextColor, 12.5f), 14, y);
    static Button Command(Control box, string label, int x, int y, int width, Action run, bool primary = false)
    {
        var button = box.Add(Btn(label, width, run), x, y);
        button.Height = 24;
        button.TabStop = true;
        button.ForeColor = Color.WhiteSmoke;
        button.Font = Face(12.5f);
        button.BackColor = primary ? Active : Hex("#505050");
        button.FlatAppearance.MouseOverBackColor = primary ? Hex("#477da8") : Hex("#626262");
        return button;
    }

    void ResizePanes()
    {
        int w = ClientSize.Width, h = ClientSize.Height, side = Math.Clamp(w / 3, 285, 415);
        toolbar.SetBounds(0, 0, w, 36);
        sidebar.SetBounds(0, 38, side, h - 80);
        rows.SetBounds(0, 30, side, sidebar.Height - 30);
        detail.SetBounds(side + 2, 38, w - side - 2, sidebar.Height);
        empty.Bounds = detail.Bounds;
        footer.SetBounds(0, h - 40, w, 40);
        footer.Controls["Cancel"]!.Left = w - 193;
        accept.Left = w - 105;
        error.Width = w - 220;
        once.Left = detail.Width - 162;
        int right = detail.Width - 14;
        when.Width = action.Width = destination.Width = right - 139;
        grab.Left = color.Left = right - 115;
        test.Width = right - test.Left - (book.Current?.When == "key" ? 123 : 0);
        value.Width = right - value.Left - (book.Current?.Action == "color" ? 123 : 0);
        whenInfo.Width = effectInfo.Width = result.Width = right - 14;
        result.Height = Math.Max(54, detail.Height - 408);
        detail.Controls["SimulationNote"]!.Width = right - 152;
    }

    void DrawRule(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= book.Entries.Count) return;
        var entry = book.Entries[e.Index];
        bool selected = e.State.HasFlag(DrawItemState.Selected);
        var area = e.Bounds;
        using var fill = new SolidBrush(selected ? Active : e.Index % 2 == 0 ? Hex("#333333") : Hex("#303030"));
        e.Graphics.FillRectangle(fill, area);
        PaintText(e.Graphics, (e.Index + 1).ToString("00"), new Rectangle(6, area.Y, 29, area.Height), 12, selected ? TextColor : Quiet);
        string name = RuleCatalog.EventSummary(entry);
        if (entry.Once) name += "   ·   1×";
        PaintText(e.Graphics, name, new Rectangle(36, area.Top + 3, area.Width - 40, 21), 12.5f, TextColor, true);
        string target = entry.TargetKind switch
        {
            "prefab" => project.Item("prefabs", entry.Target).S("name"),
            "scene" => project.Item("scenes", entry.Target).S("name"),
            "object" when entry.Target == "$player" => "Jogador",
            "object" when entry.Target != "" => scene.Item("entities", entry.Target).S("name"),
            _ => entry.Value
        };
        string description = RuleCatalog.Actions.GetValueOrDefault(entry.Action, entry.Action) + (target == "" ? "" : "   ·   " + target);
        PaintText(e.Graphics, "→   " + description, new Rectangle(34, area.Top + 24, area.Width - 38, 21), 12.5f, selected ? Color.White : Pale);
    }

    void RefreshBook()
    {
        syncing = true;
        rows.BeginUpdate();
        try
        {
            int first = rows.TopIndex;
            rows.Items.Clear();
            for (int index = 0; index < book.Entries.Count; index++) rows.Items.Add(index);
            if (first >= 0 && first < rows.Items.Count) rows.TopIndex = first;
            rows.SelectedIndex = book.Selected;
        }
        finally { rows.EndUpdate(); syncing = false; }
        LoadEntry();
    }

    static void Choose(ComboBox box, string id)
    {
        for (int i = 0; i < box.Items.Count; i++)
            if (box.Items[i] is RuleCatalog.Choice item && item.Id == id) { box.SelectedIndex = i; return; }
        box.SelectedIndex = box.Items.Add(new RuleCatalog.Choice(id, "Ausente   ·   " + id));
    }

    void LoadEntry()
    {
        capturing = false;
        grab.Text = "Capturar tecla";
        empty.Visible = book.Current == null;
        detail.Visible = book.Current != null;
        if (book.Current is not { } r) { UpdateCommands(); return; }
        syncing = true;
        try
        {
            ordinal.Text = "Regra " + (book.Selected + 1) + "   /   Evento";
            once.Checked = r.Once;
            Choose(when, r.When);
            Choose(action, r.Action);
            condition.Text = r.When switch
            {
                "timer" => "Segundos",
                "score" => "Pontos mínimos",
                "key" => "Tecla ou ação",
                "enter" or "exit" => "Nome ou tag",
                _ => ""
            };
            condition.Visible = test.Visible = condition.Text != "";
            grab.Visible = r.When == "key";
            test.Items.Clear();
            if (r.When == "key")
            {
                foreach (var action in RuleCatalog.Inputs(project)) test.Items.Add(action.Id);
                test.Items.AddRange(["Space", "Enter", "Mouse0", "ArrowUp", "ArrowDown", "ArrowLeft", "ArrowRight"]);
            }
            else if (r.When is "enter" or "exit")
            {
                test.Items.AddRange(scene.Objects("entities").SelectMany(o => new[] { o.S("tag"), o.S("name") })
                    .Where(s => s.Length > 0).Distinct().Order(StringComparer.CurrentCultureIgnoreCase).ToArray());
            }
            test.Text = r.Test;
            whenInfo.Text = r.When switch
            {
                "timer" => "O intervalo conta a partir da ativação do objeto. A menor unidade é um passo de 1/60 s.",
                "score" => "A condição é verificada em cada passo enquanto a pontuação for suficiente. Marque Somente uma vez para evitar repetições.",
                "key" => "Use uma ação de entrada do projeto, como jump, ou capture a tecla que deseja usar.",
                "enter" or "exit" => "Deixe o filtro vazio para qualquer contato. Nome e tag distinguem letras maiúsculas de minúsculas.",
                "interact" => "O jogador usa a ação de interação perto do objeto. Em primeira pessoa, mire no alvo.",
                "click" => "Clique no objeto ou no elemento da interface durante o jogo.",
                _ => "O evento ocorre quando o objeto entra em atividade pela primeira vez, inclusive ao instanciar um prefab."
            };
            destination.Items.Clear();
            foreach (var item in RuleCatalog.Targets(r, project, scene)) destination.Items.Add(item);
            targetLabel.Visible = destination.Visible = r.TargetKind != "";
            targetLabel.Text = r.TargetKind switch { "scene" => "Cena", "prefab" => "Prefab", _ => "Destino" };
            if (r.TargetKind != "") Choose(destination, r.Target);
            value.Text = r.Value;
            value.Visible = payload.Visible = r.ValueKind != "";
            payload.Text = r.ValueKind switch
            {
                "message" => "Mensagem",
                "vector" => "Vetor X Y Z",
                "color" => "Cor",
                "variable" => "Nome e valor",
                _ => "Quantidade"
            };
            color.Visible = r.Action == "color";
            effectInfo.Text = r.Action switch
            {
                "set" => "Use nome=valor. Uma variável como chaves=2 pode aparecer depois em uma mensagem com {chaves}.",
                "move" or "velocity" => "Separe os eixos com espaços. Use ponto decimal. Exemplo em três eixos   0 1.5 -2",
                "damage" => "Valores positivos reduzem a vida. Valores negativos restauram pontos de vida.",
                "message" or "win" or "lose" => "Use {score}, {health}, {time} e variáveis em mensagens. Para traduzir um texto, use @chave.",
                "add" => "Use um número negativo para descontar pontos.",
                "color" => "A cor usa o formato hexadecimal de seis dígitos, por exemplo #67BCFF.",
                "spawn" => "O prefab aparece na posição do objeto que recebeu o evento.",
                "animate" => "Reinicia o controlador ativo no estado inicial ou reproduz o clipe do destino desde o início.",
                "destroy" => "O destino e seus filhos são removidos do jogo quando o passo termina.",
                "restart" => "O jogo volta à cena inicial e reinicia o progresso da sessão.",
                _ => "Regras do mesmo evento são avaliadas na ordem da lista."
            };
            ResizePanes();
        }
        finally { syncing = false; }
        UpdateCommands();
    }

    void UpdateCommands()
    {
        var r = book.Current;
        total.Text = $"Eventos   •   {book.Entries.Count} / {RuleBook.Limit}";
        add.Enabled = book.Entries.Count < RuleBook.Limit;
        duplicate.Enabled = r != null && add.Enabled;
        copy.Enabled = remove.Enabled = r != null;
        paste.Enabled = add.Enabled && Copied != null;
        up.Enabled = book.Selected > 0;
        down.Enabled = r != null && book.Selected + 1 < book.Entries.Count;
        undo.Enabled = book.CanUndo;
        redo.Enabled = book.CanRedo;
        string? problem = r?.Error(project, scene);
        string? warning = r?.Advice(scene, obj);
        simulate.Enabled = r != null && problem == null && preview == null;
        accept.Enabled = preview == null;
        error.ForeColor = problem != null ? Hex("#ff9595") : warning != null ? Hex("#efc177") : Quiet;
        error.Text = problem ?? warning ?? "Regras de um mesmo evento seguem a ordem da lista. Ctrl + Z desfaz a última edição.";
        result.Text = r?.When is "enter" or "exit" or "interact" || r?.When == "timer" && RuleEntry.Number(r.Test, out var duration) && duration > 9.9
            ? "O teste executa só a ação. Verifique o evento no modo de jogo."
            : "O resultado da simulação aparece aqui.";
        result.ForeColor = Quiet;
        Tips.SetToolTip(result, result.Text);
        rows.Invalidate();
    }

    void Replace(RuleEntry entry) { book.Edit(entry); LoadEntry(); }
    void EditField(RuleEntry entry, string? field = null) { book.Edit(entry, field); UpdateCommands(); }
    void Add(RuleEntry? entry) { if (entry == null || !add.Enabled) return; book.Add(entry); RefreshBook(); }
    void History(bool forward) { book.History(forward); RefreshBook(); }
    void DeleteEntry() { book.Remove(); RefreshBook(); }
    void MoveEntry(int step) { book.Move(step); RefreshBook(); }
    void CopyEntry()
    {
        if (book.Current == null) return;
        Copied = book.Current;
        paste.Enabled = add.Enabled;
        error.Text = "Regra copiada. Você pode colá-la em outro objeto deste projeto.";
        error.ForeColor = Pale;
    }
    void BeginCapture()
    {
        capturing = true;
        grab.Focus();
        grab.Text = "Pressione…";
        error.Text = "Pressione a tecla desejada ou Esc para cancelar a captura.";
        error.ForeColor = Pale;
    }
    void PickColor()
    {
        using var dialog = new ColorDialog { FullOpen = true };
        if (book.Current?.Error(project, scene) == null && value.Text.StartsWith('#')) dialog.Color = Hex(value.Text);
        if (dialog.ShowDialog(this) == DialogResult.OK)
            value.Text = $"#{dialog.Color.R:X2}{dialog.Color.G:X2}{dialog.Color.B:X2}";
    }
    void Accept()
    {
        for (int i = 0; i < book.Entries.Count; i++)
        {
            if (book.Entries[i].Error(project, scene) == null) continue;
            book.Select(i); RefreshBook(); return;
        }
        DialogResult = DialogResult.OK;
    }

    async Task Simulate()
    {
        if (book.Current is not { } rule || preview != null || rule.Error(project, scene) != null) return;
        using var cancel = new CancellationTokenSource();
        preview = cancel;
        toolbar.Enabled = sidebar.Enabled = detail.Enabled = accept.Enabled = false;
        error.Text = "Simulando em uma cópia da cena…";
        string message;
        Color tint;
        try
        {
            var info = await RulesPreview.Run(project, scene, obj, rule, cancel.Token);
            message = info.Mode + Environment.NewLine + info.Effect;
            tint = info.Fired ? Hex("#a3d4ae") : Hex("#fad19a");
        }
        catch (Exception ex)
        {
            message = ex.Message;
            tint = Hex("#ff9d99");
        }
        finally { preview = null; }
        if (IsDisposed || cancel.IsCancellationRequested) return;
        toolbar.Enabled = sidebar.Enabled = detail.Enabled = true;
        UpdateCommands();
        result.Text = message;
        result.ForeColor = tint;
        Tips.SetToolTip(result, message);
    }

    bool CaptureKey(Keys key)
    {
        if (!capturing) return false;
        capturing = false;
        grab.Text = "Capturar tecla";
        if (key != Keys.Escape) test.Text = GameInput.Code(key);
        UpdateCommands();
        return true;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (preview != null) return base.ProcessCmdKey(ref msg, keyData);
        if (CaptureKey(keyData & Keys.KeyCode)) return true;
        switch (keyData)
        {
            case Keys.Control | Keys.Z: History(false); return true;
            case Keys.Control | Keys.Y: History(true); return true;
            case Keys.Control | Keys.S: Accept(); return true;
            case Keys.Control | Keys.N: add.PerformClick(); return true;
            case Keys.Control | Keys.D: duplicate.PerformClick(); return true;
            case Keys.Control | Keys.Up: MoveEntry(-1); return true;
            case Keys.Control | Keys.Down: MoveEntry(1); return true;
            case Keys.Control | Keys.C when !test.Focused && !value.Focused: CopyEntry(); return true;
            case Keys.Control | Keys.V when !test.Focused && !value.Focused: Add(Copied); return true;
            case Keys.Delete when rows.Focused: DeleteEntry(); return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
