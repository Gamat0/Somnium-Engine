// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class DirectorEditor
{
    int row;
    Label? rate;

    void BuildInspector()
    {
        inspector.SuspendLayout();
        try
        {
            inspector.AutoScrollPosition = Point.Empty;
            Empty(inspector);
            row = 7;
            rate = null;
            detailTitle.Text = Session.Camera != null ? "Direção de câmera" : Session.Track != null ? "Faixa de objeto" : "Sequência";
            if (Session.Camera == null && Session.Track == null)
            {
                Section("Organize uma cena no tempo");
                Note("Escolha um objeto na barra da sequência e use + Faixa. O clipe existente vira um bloco editável.", 48);
                Note("Com + Clipe você pode criar movimentos pela janela de Animação. Importe os clipes da cena para sincronizar vários objetos.", 62);
                Section("Dirija a câmera");
                Note("Use + Câmera, escolha a origem e capture uma tomada. Avance no tempo para criar o próximo corte ou uma transição suave.", 62);
                Section("Prévia isolada");
                Note("Somente os clipes são avaliados aqui. Teste no jogo para conferir controles, física, scripts e regras.", 50);
            }
            else
            {
                BindingFields();
                if (Session.Camera != null) CameraFields();
                else if (Session.Track != null) TrackFields();
            }
            if (Session.Recovery.Count > 0)
            {
                Section("Ao abrir esta cena");
                foreach (var notice in Session.Recovery) Note(notice, 56, Amber);
            }
            inspector.AutoScrollMinSize = new Size(0, row + 7);
        }
        finally { inspector.ResumeLayout(true); }
    }
    void Section(string title)
    {
        inspector.Add(Caption(title, 294, 23, Letters, 12.5f, true), 11, row);
        row += 26;
    }
    void Note(string text, int height, Color? color = null)
    {
        var note = inspector.Add(Caption(text, 295, height, color ?? Quiet, 12), 11, row);
        Tips.SetToolTip(note, text);
        row += height + 3;
    }
    void BindingFields()
    {
        string current = Session.Track?.Target ?? Session.Camera!.Target;
        var available = Choices(o => o.S("id") == current ||
            !Session.Bound(o.S("id")) && (Session.Camera == null || Session.UsableCamera(o))).ToList();
        if (Session.Target == null) available.Insert(0, new Choice(current, "Destino ausente"));
        Picker("binding", Session.Camera != null ? "Saída" : "Destino", available, current,
            id => Run(() => Session.Rebind(id)));
        var active = Flag(inspector, "Ativa", 12, row, 65);
        active.Name = "active";
        active.Checked = Session.Track?.Enabled ?? Session.Camera!.Enabled;
        active.Enabled = Session.Target != null;
        active.CheckedChanged += (_, _) => { if (!syncing) Run(() => Session.Enable(active.Checked)); };
        if (Session.Track != null)
        {
            int slot = Array.IndexOf(Session.Data.Tracks, Session.Track);
            var up = Command(inspector, "↑", 87, row, 32, () => Run(() => Session.MoveTrack(-1)));
            var down = Command(inspector, "↓", 122, row, 32, () => Run(() => Session.MoveTrack(1)));
            up.Enabled = slot > 0;
            down.Enabled = slot < Session.Data.Tracks.Length - 1;
            Tips.SetToolTip(up, "Subir faixa");
            Tips.SetToolTip(down, "Descer faixa");
        }
        var drop = Command(inspector, "Remover faixa", 177, row, 130, () => Run(Session.RemoveLane));
        Tips.SetToolTip(drop, "Retirar a faixa e restaurar o clipe original ao aplicar. Use Ctrl + Z para desfazer.");
        row += 32;
        if (Session.Target == null)
            Note("O destino não está na cena. Escolha outro objeto acima e marque Ativa para recuperar a faixa.", 47, Amber);
    }
    AuthoringChoice Picker(string key, string title, IEnumerable<Choice> choices, string current, Action<string> pick)
    {
        inspector.Add(Caption(title, 93, 24, Letters, 12.5f), 11, row);
        var box = inspector.Add(new AuthoringChoice(201) { Name = key, AccessibleName = title }, 106, row);
        FillList(box, choices, current);
        box.SelectedIndexChanged += (_, _) => { if (!syncing && box.SelectedItem is Choice value) pick(value.Id); };
        row += 29;
        return box;
    }
    void NameRow(string text)
    {
        inspector.Add(Caption("Nome", 90, 23, Letters, 12.5f), 11, row);
        var name = inspector.Add(Input(text, 201), 106, row);
        name.BackColor = Field;
        name.Font = Face(12.5f);
        name.MaxLength = 256;
        name.Name = "itemName";
        name.AccessibleName = "Nome";
        name.TextChanged += (_, _) =>
        {
            if (syncing || string.IsNullOrWhiteSpace(name.Text)) return;
            if (Session.Block is { } b) Run(() => Session.EditBlock(b with { Name = name.Text }, "name"), false);
            else if (Session.Shot is { } s) Run(() => Session.PutShot(s with { Name = name.Text }, "name"), false);
        };
        name.Leave += (_, _) =>
        {
            if (syncing) return;
            Session.EndEdit();
            syncing = true;
            try { name.Text = Session.Block?.Name ?? Session.Shot?.Name ?? name.Text; }
            finally { syncing = false; }
        };
        name.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { board.Focus(); e.SuppressKeyPress = true; }
        };
        row += 28;
    }
    void Number(string key, string label, Func<double> value, Action<double> action, double min = 0,
        double max = 3600, int digits = 3, decimal step = .1m)
    {
        inspector.Add(Caption(label, 181, 23, Letters, 12.5f), 11, row);
        EditNumber(key, 196, 111, min, max, digits, step, value, action);
        row += 28;
    }
    void EditNumber(string key, int x, int width, double min, double max, int digits, decimal step,
        Func<double> value, Action<double> action)
    {
        var field = Spinner(inspector, key, x, row, width, min, max, digits, step, value());
        field.ValueChanged += (_, _) =>
        {
            if (syncing) return;
            Run(() => action((double)field.Value), false);
            syncing = true;
            try
            {
                field.Value = (decimal)Math.Clamp(value(), min, max);
                RefreshRate();
            }
            finally { syncing = false; }
        };
        field.Leave += (_, _) => Session.EndEdit();
    }
    void TrackFields()
    {
        if (Session.Block is { } block)
        {
            Section("Bloco de animação");
            NameRow(block.Name);
            Number("start", "Início (s)", () => Session.Block!.Start,
                t => Session.EditBlock(Session.Block! with { Start = t }, "start"), step: 1m / 60);
            Number("length", "Duração do bloco (s)", () => Session.Block!.Duration,
                t => Session.EditBlock(Session.Block! with { Duration = t }, "length"), DirectorCompiler.Minimum);
            Number("cycles", "Ciclos no bloco", () => Session.Block!.Repeats,
                n => Session.EditBlock(Session.Block! with { Repeats = (int)n }, "cycles"), 1, 128, 0, 1);
            var reverse = Flag(inspector, "Inverter", 12, row, 84);
            reverse.Name = "reverse";
            reverse.Checked = block.Reverse;
            reverse.CheckedChanged += (_, _) =>
            {
                if (!syncing) Run(() => Session.EditBlock(Session.Block! with { Reverse = reverse.Checked }), false);
            };
            rate = inspector.Add(Caption("", 201, 23, Quiet, 12), 106, row);
            RefreshRate();
            row += 28;
            var edit = Command(inspector, "Editar chaves", 11, row, 141, () => EditKeys(), true);
            edit.Enabled = Session.Target != null;
            var reset = Command(inspector, "Velocidade 1×", 156, row, 151, () => Run(() =>
            {
                var b = Session.Block!;
                Session.EditBlock(b with { Duration = b.NaturalDuration });
            }));
            Tips.SetToolTip(reset, "Redimensionar o bloco para a duração original de cada ciclo, incluindo ida e volta.");
            row += 31;
        }
        else
        {
            Section("Composição");
            if (Session.Track!.Blocks.Length == 0)
                Note("Crie um clipe no cursor ou copie o movimento de outro objeto. Cada bloco pode ser editado separadamente.", 58);
            else
                Note("Clique em um bloco para mudar duração, velocidade e chaves. Arraste as bordas para ajustar o tempo.", 49);
            Command(inspector, "Novo clipe no cursor", 11, row, 296, InsertItem, true).Enabled = Session.Target != null;
            row += 31;
        }
        var sources = Choices(o => Session.Original(o.S("id")).A("keys").Count > 0).ToArray();
        if (sources.Length > 0 && Session.Target != null)
        {
            Section("Copiar clipe original");
            var choice = inspector.Add(new AuthoringChoice(200) { Name = "copySource", AccessibleName = "Origem do clipe" }, 11, row);
            FillList(choice, sources, Session.Track!.Target);
            Command(inspector, "Inserir", 215, row, 92, () => Run(() =>
            {
                string id = Picked(choice);
                Session.AddBlock(Session.Original(id)!, labels[id], Session.Cursor);
            }));
            row += 29;
        }
        if (Session.Track!.Original != null)
            Note("Ao desativar ou remover esta faixa, o objeto recupera seu clipe original.", 38);
    }
    void RefreshRate()
    {
        if (rate != null && Session.Block is { } block)
            rate.Text = $"{block.NaturalDuration / block.Duration:0.###}×    ·    {block.Clip.A("keys").Count} chaves" +
                (block.Clip.B("pingpong") ? "    ·    Ida e volta" : "");
    }
    void CameraFields()
    {
        Section("Captura de câmera");
        var sources = Choices(o => o["camera"] != null).ToList();
        if (editorLens != null) sources.Insert(0, new Choice("", "Vista do editor"));
        if (Session.Shot != null && sources.Any(i => i.Id == Session.Shot.Source)) sourceId = Session.Shot.Source;
        if (sources.All(i => i.Id != sourceId)) sourceId = Session.Camera!.Target;
        var source = Picker("source", "Origem", sources, sourceId, id => sourceId = id);
        sourceId = Picked(source);
        var capture = Command(inspector, "+ Tomada no cursor", 11, row, 157, () => CaptureShot(false), true);
        capture.Enabled = source.Items.Count > 0 && Session.Target != null;
        var overwrite = Command(inspector, "Recapturar", 172, row, 135, () => CaptureShot(true));
        overwrite.Enabled = source.Items.Count > 0 && Session.Shot != null && Session.Target != null;
        Tips.SetToolTip(overwrite, "Atualizar a pose no instante da tomada selecionada, conservando sua transição.");
        row += 30;
        if (Session.Shot is not { } shot)
        {
            Note("A tomada guarda a pose da origem no instante escolhido. Se a origem for a própria saída, a captura usa a posição inicial dessa câmera.", 66);
            Note("A câmera de saída mantém sua projeção e sua lente durante toda a sequência.", 44);
            return;
        }
        NameRow(shot.Name);
        Number("shotTime", "Instante (s)", () => Session.Shot!.Time,
            t => Session.PutShot(Session.Shot! with { Time = t }, "time"), step: 1m / 60);
        Picker("transition", "Entrada", [new("step", "Corte"), new("linear", "Linear"), new("smooth", "Suave")], shot.Ease, ease =>
            Run(() =>
            {
                var s = Session.Shot!;
                Session.PutShot(s with { Ease = ease, Blend = ease != "step" && s.Blend == 0 ? .5 : s.Blend });
            }));
        if (shot.Ease != "step")
            Number("blend", "Transição até a pose (s)", () => Session.Shot!.Blend,
                t => Session.PutShot(Session.Shot! with { Blend = t }, "blend"));
        ShotVector(false);
        ShotVector(true);
        if (shot.Ease != "step")
            Note("A transição termina no instante da tomada e dura no máximo o intervalo desde a anterior.", 42);
    }
    void ShotVector(bool rotation)
    {
        string title = rotation ? "Rotação" : "Posição";
        inspector.Add(Caption(title, 58, 23, Letters, 12), 11, row);
        for (int i = 0; i < 3; ++i)
        {
            int index = i;
            string key = title + " " + "XYZ"[i];
            double[] Values() => rotation ? Session.Shot!.Rotation : Session.Shot!.Position;
            EditNumber(key, 71 + i * 80, 76, -1e6, 1e6, 2, rotation ? 1 : .1m, () => Values()[index], value =>
            {
                double[] vector = [.. Values()];
                vector[index] = value;
                var shot = Session.Shot!;
                Session.PutShot(rotation ? shot with { Rotation = vector } : shot with { Position = vector }, key);
            });
            Tips.SetToolTip(inspector.Controls[key]!, key);
        }
        row += 28;
    }
}
