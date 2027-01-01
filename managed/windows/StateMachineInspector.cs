// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class StateMachineEditor
{
    int row;
    Label? readiness;
    readonly List<(int Index, Label Readout)> observations = [];
    void BuildInspector()
    {
        inspector.SuspendLayout();
        try
        {
            inspector.AutoScrollPosition = Point.Empty;
            Empty(inspector);
            observations.Clear();
            readiness = null;
            row = 7;
            if (Model.Edge is { } edge) EdgeFields(edge);
            else if (Model.State is { } node) StateFields(node);
            else if (Model.Node == StateMachineModel.Any && Model.Graph.States.Length > 0)
            {
                title.Text = "Qualquer estado";
                Note("Uma transição global pode partir de qualquer estado, exceto do próprio destino. A ordem de prioridade vale para todas as transições.", 59);
                RouteFields(StateMachineModel.Any);
            }
            else SummaryFields();
            inspector.AutoScrollMinSize = new Size(0, row + 6);
        }
        finally { inspector.ResumeLayout(true); }
    }
    void Section(string text)
    {
        inspector.Add(Caption(text, 308, 24, Letters, 12.5f, true), 11, row);
        row += 27;
    }
    void Note(string text, int height, Color? color = null)
    {
        var note = inspector.Add(Caption(text, 310, height, color ?? Quiet, 12), 11, row);
        Tips.SetToolTip(note, text);
        row += height + 4;
    }
    Button RowButton(string label, Action task, bool primary = false)
    {
        var button = Command(inspector, label, 11, row, 310, task, primary);
        row += 30;
        return button;
    }
    void SummaryFields()
    {
        title.Text = "Controlador   /   " + Model.Actor.S("name");
        if (Model.Graph.States.Length == 0)
        {
            Section("Como começar");
            Note("Cada nó contém um clipe. As setas definem quando trocar de movimento. Crie o primeiro estado para indicar a entrada.", 59);
            RowButton(Model.Actor["animator"] != null ? "Criar com o clipe do objeto" : "Criar estado inicial", () => AddState(), true);
            row += 8;
            Section("Exemplo por velocidade");
            Note("Crie dois estados com uma animação simples de escala Y. O objeto pulsa quando se move e recupera a escala original ao parar.", 65);
            var sample = RowButton("Criar Parado e Movimento", () => { Run(Model.Starter); board.Fit(); });
            sample.Name = "starter";
            Note("Na prévia, ajuste X para 2 e clique em Reproduzir. Volte a 0 para ver o retorno. No jogo, a velocidade vem do corpo físico.", 60);
            if (Model.Actor["stateMachine"] != null)
                Note("Aplicar agora removerá o controlador. Use Desfazer para recuperar os estados.", 48, Amber);
            return;
        }
        Section("Entrada");
        RowButton(Model.Graph.Title(Model.Graph.Initial), () => { SelectNode(Model.Graph.Initial); board.Reveal(Model.Node); }, true);
        Section($"{Model.Graph.States.Length} estados   ·   {Model.Graph.Transitions.Length} transições");
        Note("Clique em um nó para editar o clipe. Conecte a porta à direita ao próximo estado ou use + Transição. Clique em uma seta para editar suas condições.", 66);
        Note("Use os parâmetros de teste para simular velocidade, contato com o chão, vida, pontos e variáveis. Esses valores não são gravados no projeto.", 65);
        if (Model.Actor["animator"] != null)
            Note("O clipe individual do objeto fica preservado. Desative o controlador para voltar a usá-lo.", 46);
        if (Model.Directed)
            Note("A faixa da direção de cena está ativa neste objeto. Desative a faixa para que o controlador assuma no jogo.", 60, Amber);
        RowButton("Remover controlador", () => Run(Model.Clear));
    }
    AuthoringChoice Picker(string key, string caption, IEnumerable<Choice> options, string selected, Action<string> change)
    {
        inspector.Add(Caption(caption, 94, 23, Letters, 12.5f), 11, row);
        var field = inspector.Add(new AuthoringChoice(214) { Name = key, AccessibleName = caption }, 107, row);
        FillList(field, options, selected);
        field.SelectedIndexChanged += (_, _) => { if (!syncing && field.SelectedItem is Choice item) change(item.Id); };
        row += 29;
        return field;
    }
    void TextField(string key, string caption, Func<string> value, Action<string> change)
    {
        inspector.Add(Caption(caption, 94, 23, Letters, 12.5f), 11, row);
        var field = inspector.Add(Input(value(), 214), 107, row);
        field.Name = key;
        field.AccessibleName = caption;
        field.Font = Face(12.5f);
        field.BackColor = WellColor;
        field.MaxLength = 256;
        if (key.EndsWith("Variable", StringComparison.Ordinal))
        {
            var blocks = Model.Scene.Objects("entities").SelectMany(obj => obj["logic"].Objects("nodes")).ToArray();
            var known = Model.Scene.Objects("entities").SelectMany(obj => obj.Objects("rules")).Concat(blocks)
                .Where(rule => rule.S("action") == "set").Select(rule => rule.S("value").Split('=')[0].Trim())
                .Concat(blocks.Where(n => n.S("kind") == "variable").Select(n => n.S("name")))
                .Concat(Model.Graph.Variables()).Where(name => name != "").Distinct(StringComparer.Ordinal).ToArray();
            field.AutoCompleteCustomSource.AddRange(known);
            field.AutoCompleteMode = AutoCompleteMode.Suggest;
            field.AutoCompleteSource = AutoCompleteSource.CustomSource;
        }
        field.TextChanged += (_, _) =>
        {
            if (syncing || string.IsNullOrWhiteSpace(field.Text)) return;
            Run(() => change(field.Text), false);
            field.BackColor = error == null ? WellColor : Hex("#6c3232");
        };
        field.Leave += (_, _) =>
        {
            if (syncing || field.IsDisposed) return;
            Model.EndEdit();
            syncing = true;
            try { field.Text = value(); field.BackColor = WellColor; }
            finally { syncing = false; }
        };
        field.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { board.Focus(); e.SuppressKeyPress = true; } };
        row += 28;
    }
    void StateFields(MachineState node)
    {
        bool first = Model.Graph.Initial == node.Id;
        title.Text = first ? "Estado inicial" : "Estado de animação";
        TextField("nodeName", "Nome", () => Model.State!.Name, name => Model.Update(Model.State! with { Name = name }, "nodeName"));
        if (!first) RowButton("Definir como inicial", () => Run(() => Model.SetInitial(node.Id)));
        Section("Clipe do estado");
        Note($"{node.Clip.N("duration"):0.###} s   ·   {node.Clip.A("keys").Count} chaves   ·   Ciclo de {node.Cycle:0.###} s", 25);
        var loop = Flag(inspector, "Repetir", 11, row, 100);
        var ping = Flag(inspector, "Ida e volta", 127, row, 145);
        loop.Name = "loop";
        ping.Name = "pingpong";
        loop.Checked = node.Clip.B("loop");
        ping.Checked = node.Clip.B("pingpong");
        loop.CheckedChanged += (_, _) => { if (!syncing) Run(() => Model.SetClipFlag("loop", loop.Checked)); };
        ping.CheckedChanged += (_, _) => { if (!syncing) Run(() => Model.SetClipFlag("pingpong", ping.Checked)); };
        row += 27;
        RowButton("Editar chaves", EditKeys, true);
        var clips = Model.Sources().ToArray();
        if (clips.Length > 0)
        {
            var choices = inspector.Add(new AuthoringChoice(218) { Name = "clips", AccessibleName = "Clipe de origem" }, 11, row);
            foreach (var source in clips) choices.Items.Add(source.Name);
            choices.SelectedIndex = 0;
            var use = Command(inspector, "Copiar", 234, row, 87, () => Run(() => Model.ReplaceClip(clips[choices.SelectedIndex].Clip)));
            Tips.SetToolTip(use, "Substituir o clipe do estado com uma cópia independente da origem");
            row += 31;
        }
        if (node.Clip.Objects("keys").Any(k => k.S("track") == "intensity" && Model.Actor["light"] == null ||
            k.S("track") == "opacity" && Model.Actor["mesh"] == null))
            Note("O objeto não tem luz ou malha para uma das propriedades deste clipe. As chaves ficam preservadas.", 55, Amber);
        if (!first && !Model.Graph.Transitions.Any(e => e.To == node.Id))
            Note("Este estado ainda não tem uma transição de entrada. Use Testar estado para examiná-lo diretamente.", 54, Amber);
        RouteFields(node.Id);
        if (!first)
        {
            var back = RowButton("Retornar ao inicial após um ciclo", () => Run(() => Model.Link(node.Id, Model.Graph.Initial, true)));
            back.Enabled = node.Cycle <= 3600;
            Tips.SetToolTip(back, "Criar uma transição de retorno com o tempo de espera igual à duração atual de um ciclo");
        }
    }
    void RouteFields(string from)
    {
        Section("Transições de saída");
        var graph = Model.Graph;
        var destinations = graph.States.Where(s => s.Id != from).ToArray();
        if (destinations.Length == 0 || graph.States.Length < 2)
        {
            Note("Adicione outro estado para conectar os dois movimentos.", 39);
            RowButton("+ Estado", () => AddState());
            return;
        }
        var target = inspector.Add(new AuthoringChoice(201) { Name = "target", AccessibleName = "Próximo estado" }, 11, row);
        foreach (var state in destinations) target.Items.Add(state.Name);
        target.SelectedIndex = 0;
        Command(inspector, "Conectar", 216, row, 105, () => Link(from, destinations[target.SelectedIndex].Id));
        row += 31;
        for (int i = 0; i < graph.Transitions.Length; ++i)
        {
            var edge = graph.Transitions[i];
            if (edge.From != from) continue;
            var text = $"{i + 1}.   →   {graph.Title(edge.To)}    ·    {edge.Conditions.Length} condições";
            var route = RowButton(text, () => SelectEdge(edge.Id));
            route.TextAlign = ContentAlignment.MiddleLeft;
            Tips.SetToolTip(route, edge.Conditions.Length == 0 ? $"Após {edge.Exit:0.###} s" :
                string.Join("   e   ", edge.Conditions.Select(c => c.Description())));
        }
    }
    void Number(string key, string label, double max, Func<double> value, Action<double> change)
    {
        inspector.Add(Caption(label, 191, 23, Letters, 12.5f), 11, row);
        ValueBox(key, 206, 115, 0, max, value, change);
        row += 28;
    }
    void ValueBox(string key, int x, int width, double min, double max, Func<double> value, Action<double> change)
    {
        var field = NumberBox(inspector, key, x, row, width, min, max, 3, .05m, value());
        field.Leave += (_, _) => Model.EndEdit();
        field.ValueChanged += (_, _) =>
        {
            if (syncing) return;
            Run(() => change((double)field.Value), false);
            syncing = true;
            try { field.Value = (decimal)value(); }
            finally { syncing = false; }
        };
    }
    void EdgeFields(MachineTransition edge)
    {
        var graph = Model.Graph;
        int slot = Array.IndexOf(graph.Transitions, edge);
        title.Text = $"Transição   /   Prioridade {slot + 1} de {graph.Transitions.Length}";
        var choices = graph.States.Select(s => new Choice(s.Id, s.Name)).ToArray();
        Picker("from", "Origem", new[] { new Choice("*", "Qualquer estado") }.Concat(choices.Where(c => c.Id != edge.To)),
            edge.From, id => Run(() => Model.Update(Model.Edge! with { From = id })));
        Picker("to", "Destino", choices.Where(c => c.Id != edge.From), edge.To, id => Run(() => Model.Update(Model.Edge! with { To = id })));
        Number("exit", "Tempo mínimo (s)", 3600, () => Model.Edge!.Exit,
            n => Model.Update(Model.Edge! with { Exit = n }, "exit"));
        Number("blend", "Mistura (s)", 60, () => Model.Edge!.Blend,
            n => Model.Update(Model.Edge! with { Blend = n }, "blend"));
        var cycle = Command(inspector, "Após 1 ciclo", 11, row, 118, () => Run(() =>
            Model.Update(Model.Edge! with { Exit = Model.State!.Cycle })));
        cycle.Enabled = Model.State is { Cycle: <= 3600 };
        Tips.SetToolTip(cycle, "Usar a duração atual do ciclo da origem como tempo mínimo de permanência");
        var up = Command(inspector, "↑  Prioridade", 134, row, 99, () => Run(() => Model.Priority(-1)));
        var down = Command(inspector, "↓  Abaixar", 237, row, 84, () => Run(() => Model.Priority(1)));
        up.Enabled = slot > 0;
        down.Enabled = slot < graph.Transitions.Length - 1;
        row += 31;
        readiness = inspector.Add(Caption("", 310, 38, Quiet, 12), 11, row);
        row += 41;
        inspector.Add(Caption("Condições   /   Todas", 172, 23, Letters, 12.5f, true), 11, row);
        var add = Command(inspector, "+ Condição", 198, row, 123, () => Run(Model.AddCondition), true);
        add.Name = "addCondition";
        add.Enabled = edge.Conditions.Length < 8;
        row += 31;
        if (edge.Conditions.Length == 0)
            Note("Sem condições, a troca acontece ao completar o tempo mínimo. Com espera zero, a troca acontece no próximo passo.", 58);
        for (int i = 0; i < edge.Conditions.Length; ++i) ConditionFields(i, edge.Conditions[i]);
        Note("Uma transição com número menor é testada primeiro. Use transições separadas para aceitar condições alternativas.", 58);
        RowButton("Excluir transição", () => Run(Model.Remove));
    }
    void ConditionFields(int index, MachineCondition original)
    {
        MachineCondition Current() => Model.Edge!.Conditions[index];
        string key = "condition" + index;
        var source = inspector.Add(new AuthoringChoice(122) { Name = key + "Source", AccessibleName = "Parâmetro" }, 11, row);
        source.DropDownWidth = 181;
        source.Items.AddRange(MachineCondition.Names);
        source.SelectedIndex = Array.IndexOf(MachineCondition.Sources, original.Source);
        source.SelectedIndexChanged += (_, _) =>
        {
            if (syncing || source.SelectedIndex < 0) return;
            string kind = MachineCondition.Sources[source.SelectedIndex];
            var condition = Current() with { Source = kind, Variable = kind == "variable" ? "sinal" : "" };
            if (kind == "grounded") condition = condition with { Op = "eq", Value = 1 };
            Run(() => Model.Condition(index, condition));
        };
        var comparison = inspector.Add(new AuthoringChoice(48) { Name = key + "Op", AccessibleName = "Comparação" }, 137, row);
        comparison.Items.AddRange(MachineCondition.Symbols);
        comparison.SelectedIndex = Array.IndexOf(MachineCondition.Operators, original.Op);
        comparison.SelectedIndexChanged += (_, _) =>
        {
            if (!syncing && comparison.SelectedIndex >= 0)
                Run(() => Model.Condition(index, Current() with { Op = MachineCondition.Operators[comparison.SelectedIndex] }), false);
        };
        ValueBox(key + "Value", 189, 102, -1e6, 1e6, () => Current().Value,
            n => Model.Condition(index, Current() with { Value = n }, key + "Value"));
        var remove = Command(inspector, "×", 295, row, 26, () => Run(() => Model.RemoveCondition(index)));
        Tips.SetToolTip(remove, "Remover condição");
        row += 27;
        if (original.Source == "variable")
            TextField(key + "Variable", "Variável", () => Current().Variable,
                value => Model.Condition(index, Current() with { Variable = value }, key + "Variable"));
        var reading = inspector.Add(Caption("", 310, 21, Quiet, 11.5f), 11, row);
        observations.Add((index, reading));
        row += 26;
    }
    void UpdateConditions()
    {
        if (Model.Edge is not { } edge || readiness == null || readiness.IsDisposed) return;
        bool ready = Player.Ready(edge);
        bool next = ready && Model.Graph.Transitions.FirstOrDefault(Player.Ready)?.Id == edge.Id;
        readiness.ForeColor = next ? Live : Quiet;
        readiness.Text = next ? "Condições satisfeitas. Esta transição é a primeira elegível." :
            ready ? "Há uma transição de prioridade maior disponível." :
            Player.Blending ? "Aguardando o fim da mistura atual." :
            edge.From != "*" && edge.From != Player.Active?.Id ? "Origem inativa. Reproduza o estado de origem." :
            edge.To == Player.Active?.Id ? "O destino já está ativo." :
            Player.Elapsed + StateMachinePreview.Epsilon < edge.Exit ? $"Aguardando o tempo mínimo   ·   {edge.Exit - Player.Elapsed:0.00} s" :
            "Aguardando as condições da transição.";
        foreach (var (index, label) in observations)
        {
            if (index >= edge.Conditions.Length || label.IsDisposed) continue;
            var c = edge.Conditions[index];
            bool met = Player.Matches(c);
            label.ForeColor = met ? Live : Quiet;
            label.Text = $"{(met ? "Atendida" : "Pendente")}   ·   {c.Description()}   ·   Atual {Player.Value(c):0.###}";
        }
    }
}
