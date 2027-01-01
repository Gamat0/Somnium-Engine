// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class LogicEditor
{
    int row;
    Button? capture;
    TextBox? keyField;
    Label? blockIssue;
    LogicBlock Current => Model.Current ?? throw new InvalidOperationException("Selecione um bloco.");
    void BuildInspector()
    {
        inspector.SuspendLayout();
        try
        {
            capture = null; keyField = null; blockIssue = null;
            inspector.AutoScrollPosition = Point.Empty;
            Empty(inspector);
            row = 8;
            if (Model.Current is not { } block)
            {
                title.Text = "Fluxo   /   " + Model.Actor.S("name");
                Overview();
            }
            else
            {
                title.Text = $"{Array.IndexOf(Model.Graph.Nodes, block) + 1}.   {(block.Decision ? "Condição" : LogicBlock.Types[block.Kind])}   /   {block.Title}";
                switch (block.Kind)
                {
                    case "event": EventFields(block); break;
                    case "action": ActionFields(block); break;
                    case "branch": BranchFields(block); break;
                    case "variable": VariableFields(block); break;
                    case "wait":
                        Number("seconds", "Espera (s)", .01, 3600, block.Seconds, t => Current with { Seconds = t }, .1m);
                        Note("O fluxo volta à saída no primeiro passo após o intervalo. Use + Quadro ou + 1 s no teste para avançar.", 52);
                        break;
                }
                Section("Próximos blocos");
                if (block.Terminal && block.Next == "") Note("Esta ação encerra o fluxo.", 29);
                else
                {
                    OutputField(block, false);
                    if (block.Decision) OutputField(block, true);
                    Note("Use as listas acima ou arraste a saída para um bloco. Uma porta livre encerra esse caminho.", 42);
                }
                row += 4;
                Command(inspector, "Duplicar bloco", 11, row, 151, () => Run(Model.Duplicate));
                Command(inspector, "Excluir bloco", 166, row, 154, () => Run(Model.Remove));
                row += 30;
                blockIssue = inspector.Add(Caption("", 310, 60, Quiet, 12), 11, row);
                row += 62;
            }
            inspector.AutoScrollMinSize = new Size(0, row + 8);
        }
        finally { inspector.ResumeLayout(true); }
    }
    void UpdateProblem()
    {
        if (blockIssue == null) return;
        var notice = Model.Issues.FirstOrDefault(i => i.Id == Model.Selected);
        blockIssue.Visible = notice != null;
        blockIssue.Text = notice?.Message ?? "";
        blockIssue.ForeColor = notice?.Error == true ? Red : Amber;
        Tips.SetToolTip(blockIssue, blockIssue.Text);
    }
    void Section(string name)
    {
        inspector.Add(Caption(name, 310, 24, Letters, 12.5f, true), 11, row);
        row += 28;
    }
    void Note(string text, int height, Color? color = null)
    {
        var note = inspector.Add(Caption(text, 310, height, color ?? Quiet, 12), 11, row);
        Tips.SetToolTip(note, text);
        row += height + 5;
    }
    Button RowButton(string text, Action action, bool primary = false)
    {
        var b = Command(inspector, text, 11, row, 309, action, primary);
        row += 30;
        return b;
    }
    void Overview()
    {
        if (Model.Graph.Nodes.Length == 0)
        {
            Section("Criar um comportamento");
            Note("Um evento dá início ao fluxo. Cada bloco recebe uma entrada e segue para uma ação, variável, condição ou espera.", 57);
            RowButton("+ Evento", () => Add("event"), true);
            row += 10;
            Section("Exemplo de três cliques");
            Note("Crie um contador de cliques. Antes do terceiro clique, o fluxo mostra o total. A partir do terceiro, o objeto muda de cor ou mostra uma mensagem.", 77);
            var button = RowButton("Criar exemplo de três cliques", () => { Run(Model.Example); board.Fit(); });
            button.Name = "example";
            Note("Clique em Disparar três vezes e confira quais blocos acenderam. Reiniciar limpa o progresso do teste.", 55);
            if (Model.Actor["logic"] != null) Note("Aplicar agora removerá o grafo. Desfazer recupera os blocos.", 42, Amber);
            return;
        }
        Section("Eventos");
        foreach (var n in Model.Graph.Nodes.Where(n => n.Kind == "event"))
        {
            var b = RowButton(RuleCatalog.EventSummary(n.Rule), () => { Choose(n.Id); board.Reveal(n.Id); });
            b.TextAlign = ContentAlignment.MiddleLeft;
        }
        Section("Edição");
        Note("Com um bloco selecionado, os botões da barra inserem o próximo passo. Clique duas vezes na grade para criar um bloco independente.", 61);
        Note("A ordem dos eventos no arquivo define a execução de gatilhos simultâneos. Use um temporizador para repetir o fluxo.", 56);
        if (Model.Issues.Count != 0)
        {
            Section("Diagnósticos");
            foreach (var issue in Model.Issues.Take(6))
            {
                var button = RowButton(issue.Message, () => { Choose(issue.Id); board.Reveal(issue.Id); });
                button.TextAlign = ContentAlignment.MiddleLeft; button.AutoEllipsis = true;
                button.ForeColor = issue.Error ? Red : Amber;
                Tips.SetToolTip(button, issue.Message);
            }
        }
        RowButton("Remover grafo deste objeto", () => Run(Model.Clear));
    }
    static IEnumerable<RuleCatalog.Choice> Choices(Dictionary<string, string> items) =>
        items.Select(p => new RuleCatalog.Choice(p.Key, p.Value));
    AuthoringChoice Pick(string key, string label, IEnumerable<RuleCatalog.Choice> options, string selected, Action<string> changed, int width = 211)
    {
        inspector.Add(Caption(label, 94, 23, Letters, 12.5f), 11, row);
        var box = inspector.Add(new AuthoringChoice(width) { Name = key, AccessibleName = label, DropDownWidth = 285 }, 109, row);
        FillList(box, options, selected);
        box.SelectedIndexChanged += (_, _) => { if (!syncing && box.SelectedIndex >= 0) changed(Picked(box)); };
        row += 29;
        return box;
    }
    TextBox TextValue(string key, string label, string value, Func<string, LogicBlock> edit, int length = 256, bool variable = false)
    {
        inspector.Add(Caption(label, 94, 23, Letters, 12.5f), 11, row);
        var field = inspector.Add(Input(value, 211), 109, row);
        field.Name = key; field.AccessibleName = label;
        field.BackColor = Field; field.Font = Face(12.5f); field.MaxLength = length;
        if (variable)
        {
            var names = Model.VariableNames().Where(LogicOperand.ValidName).Distinct(StringComparer.Ordinal).ToArray();
            field.AutoCompleteCustomSource.AddRange(names);
            field.AutoCompleteMode = AutoCompleteMode.Suggest;
            field.AutoCompleteSource = AutoCompleteSource.CustomSource;
        }
        field.TextChanged += (_, _) =>
        {
            if (syncing) return;
            Run(() => Model.Update(edit(field.Text), key), false);
            field.BackColor = Model.Issues.Any(i => i.Error && i.Id == Model.Selected) ? Hex("#643638") : Field;
        };
        field.Leave += (_, _) => Model.EndEdit();
        field.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { board.Focus(); e.SuppressKeyPress = true; } };
        row += 28;
        return field;
    }
    void Number(string key, string label, double minimum, double maximum, double value, Func<double, LogicBlock> edit, decimal increment = 1)
    {
        inspector.Add(Caption(label, 158, 23, Letters, 12.5f), 11, row);
        var field = NumberBox(inspector, key, 171, row, 149, minimum, maximum, 3, increment, value);
        field.ValueChanged += (_, _) => { if (!syncing) Run(() => Model.Update(edit((double)field.Value), key), false); };
        field.Leave += (_, _) => Model.EndEdit();
        row += 28;
    }
    void EventFields(LogicBlock block)
    {
        var r = block.Rule;
        Pick("when", "Quando", Choices(RuleCatalog.Events), r.When, kind => Run(() => Model.Update(Current with { Rule = Current.Rule.WithEvent(kind) })));
        if (r.When is "score" or "timer")
        {
            RuleEntry.Number(r.Test, out double number);
            Number("test", r.When == "timer" ? "Intervalo (s)" : "Pontos mínimos", r.When == "timer" ? .001 : -1e6, 1e6, number,
                n => Current with { Rule = Current.Rule with { Test = n.ToString("R", CultureInfo.InvariantCulture) } }, r.When == "timer" ? .1m : 1);
        }
        else if (r.When is "enter" or "exit")
        {
            TextValue("test", "Tag ou nome", r.Test, s => Current with { Rule = Current.Rule with { Test = s } });
            Note("Deixe vazio para aceitar qualquer objeto encontrado no contato.", 41);
        }
        else if (r.When == "key")
        {
            var choices = RuleCatalog.Inputs(Model.Project).ToList();
            choices.Add(new RuleCatalog.Choice("", "Tecla específica"));
            Pick("binding", "Entrada", choices, choices.Any(x => x.Id == r.Test) ? r.Test : "", s => Run(() => Model.Update(Current with { Rule = Current.Rule with { Test = s } })));
            keyField = TextValue("test", "Código", r.Test, s => Current with { Rule = Current.Rule with { Test = s } });
            var grab = RowButton("Capturar tecla", () =>
            {
                if (capture != null) { capture.Text = "Capturar tecla"; capture = null; return; }
                capture = (Button)inspector.Controls["grab"]!;
                capture.Text = "Pressione a tecla   ·   Esc cancela";
                capture.Focus();
            });
            grab.Name = "grab";
        }
        var once = Flag(inspector, "Uma vez por instância", 11, row, 255);
        once.Name = "once"; once.Checked = r.Once || r.When == "start"; once.Enabled = r.When != "start";
        once.CheckedChanged += (_, _) => { if (!syncing) Run(() => Model.Update(Current with { Rule = Current.Rule with { Once = once.Checked } }), false); };
        row += 29;
        var entries = Model.Graph.Nodes.Where(n => n.Kind == "event").ToArray();
        if (entries.Length > 1)
        {
            int index = Array.IndexOf(entries, block);
            inspector.Add(Caption($"Ordem {index + 1} de {entries.Length}", 113, 24, Letters, 12), 11, row);
            Command(inspector, "↑  Antes", 129, row, 91, () => Run(() => Model.MoveEvent(-1))).Enabled = index > 0;
            Command(inspector, "↓  Depois", 224, row, 96, () => Run(() => Model.MoveEvent(1))).Enabled = index < entries.Length - 1;
            row += 29;
        }
        Note("Disparar inicia manualmente esta entrada na cópia de teste. Confira o gatilho real no modo de jogo.", 53);
    }
    bool CaptureKey(Keys key)
    {
        if (capture == null || keyField == null) return false;
        capture.Text = "Capturar tecla";
        capture = null;
        if (key != Keys.Escape) keyField.Text = GameInput.Code(key);
        return true;
    }
    void ActionFields(LogicBlock block)
    {
        var rule = block.Rule;
        Pick("action", "Ação", Choices(RuleCatalog.Actions), rule.Action, next => Run(() =>
        {
            var updated = Current.Rule.WithAction(next);
            Model.Update(Current with { Rule = updated, Detached = Current.Detached && updated.TargetKind == "object" });
        }));
        if (rule.TargetKind != "")
        {
            var choices = RuleCatalog.Targets(rule, Model.Project, Model.Scene).ToList();
            if (block.Detached) choices.Insert(0, new("$detached", "Escolha o destino"));
            Pick("target", "Destino", choices, block.Detached ? "$detached" : rule.Target, id => Run(() =>
                Model.Update(Current with { Rule = Current.Rule with { Target = id }, Detached = false })));
        }
        string label = rule.ValueKind switch
        {
            "message" => "Texto",
            "variable" => "Atribuição",
            "vector" => "X, Y, Z",
            "number" => "Quantidade",
            "color" => "Cor",
            _ => ""
        };
        if (label == "") return;
        var field = TextValue("value", label, rule.Value, text => Current with
        {
            Rule = Current.Rule with { Value = rule.ValueKind == "number" ? RuleEntry.DecimalText(text) : text }
        });
        if (rule.ValueKind == "color")
        {
            RowButton("Escolher cor", () =>
            {
                using var dialog = new ColorDialog { FullOpen = true };
                if (Current.Rule.Error(Model.Project, Model.Scene) == null && field.Text.StartsWith('#')) dialog.Color = Hex(field.Text);
                if (dialog.ShowDialog(this) == DialogResult.OK) field.Text = $"#{dialog.Color.R:X2}{dialog.Color.G:X2}{dialog.Color.B:X2}";
            });
        }
        else
        {
            string help = rule.ValueKind switch
            {
                "variable" => "Escreva nome=valor ou use um bloco Variável para escolher uma operação numérica.",
                "vector" => "Use até três valores separados por espaços e ponto para decimais. Exemplo   0 1.5 0",
                "number" => "Use um número ou o valor de uma variável entre chaves.",
                _ => "Insira valores da partida entre chaves ou uma chave de tradução iniciada por @."
            };
            Note(help, 46);
            var values = new[] { "score", "health", "time" }.Concat(Model.VariableNames().Where(LogicOperand.ValidName))
                .Distinct(StringComparer.Ordinal).ToArray();
            var selected = inspector.Add(new AuthoringChoice(170) { AccessibleName = "Variável para inserir" }, 11, row);
            selected.Items.AddRange(values);
            selected.SelectedIndex = 0;
            Command(inspector, "Inserir valor", 186, row, 134, () =>
            {
                var placeholder = "{" + selected.SelectedItem + "}";
                if (rule.ValueKind == "number") field.Text = placeholder;
                else if (field.Text.Length - field.SelectionLength + placeholder.Length <= field.MaxLength) field.SelectedText = placeholder;
                field.Focus();
            });
            row += 30;
        }
    }
    void InputFields(bool first)
    {
        var current = first ? Current.Left : Current.Right;
        string key = first ? "left" : "right";
        LogicOperand Value() => first ? Current.Left : Current.Right;
        LogicBlock Update(LogicOperand value) => first ? Current with { Left = value } : Current with { Right = value };
        Pick(key + "Source", "Origem", Choices(LogicOperand.Sources), current.Source, kind => Run(() =>
        {
            var v = Value();
            string variable = kind == "variable" ? LogicOperand.ValidName(v.Variable) ? v.Variable :
                Model.VariableNames().FirstOrDefault(LogicOperand.ValidName) ?? "chaves" : "";
            Model.Update(Update(v with { Source = kind, Variable = variable }));
        }));
        if (current.Source == "constant")
            Number(key + "Value", "Valor", -1e6, 1e6, current.Value, n => Update(Value() with { Value = n }));
        if (current.Source == "variable")
            TextValue(key + "Variable", "Nome", current.Variable, s => Update(Value() with { Variable = s.Trim() }), 80, true);
        if (current.Source == "grounded") Note("O chão vale 1 durante o apoio e 0 fora dele.", 32);
    }
    void BranchFields(LogicBlock n)
    {
        Section("Primeiro valor");
        InputFields(true);
        var descriptions = new Dictionary<string, string>
        {
            ["gt"] = "Maior que",
            ["gte"] = "Maior ou igual",
            ["lt"] = "Menor que",
            ["lte"] = "Menor ou igual",
            ["eq"] = "Igual",
            ["neq"] = "Diferente"
        };
        Pick("op", "Comparação", descriptions.Select(p => new RuleCatalog.Choice(p.Key, LogicBlock.Comparisons[p.Key] + "   " + p.Value)),
            n.Op, op => Run(() => Model.Update(Current with { Op = op })));
        Section("Segundo valor");
        InputFields(false);
    }
    void VariableFields(LogicBlock n)
    {
        TextValue("variableName", "Nome", n.Name, s => Current with { Name = s.Trim() }, 80, true);
        Pick("operation", "Operação", Choices(LogicBlock.Operations), n.Operation, op => Run(() => Model.Update(Current with { Operation = op })));
        Section("Valor de entrada");
        InputFields(false);
        Note("As variáveis são compartilhadas pela partida. Uma variável nova começa com zero.", 45);
    }
    void OutputField(LogicBlock n, bool negative)
    {
        var exits = Model.Graph.Nodes.Select((node, i) => (node, i)).Where(p => p.node.Kind != "event" && p.node.Id != n.Id)
            .Select(p => new RuleCatalog.Choice(p.node.Id, $"{p.i + 1}.   {Model.Describe(p.node)}"));
        var items = new[] { new RuleCatalog.Choice("", "Fim deste caminho") }.Concat(exits);
        var key = negative ? "otherwise" : "next";
        var button = Command(inspector, "↗", 289, row, 31, () => board.BeginLink(n.Id, negative));
        Tips.SetToolTip(button, "Escolher o próximo bloco na grade");
        Pick(key, n.Decision ? negative ? "Não" : "Sim" : "Saída", items, negative ? n.Otherwise : n.Next,
            id => Connect(n.Id, negative, id), 176);
    }
}
