// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    void OpenTerrainGenerator()
    {
        var obj = ActiveEntity;
        if (busy || game != null || player || covers || obj == null || obj.B("locked") || obj["terrain"] == null) return;
        if (obj["mesh"].S("shape") != "terrain")
        {
            MessageBox.Show(this, "Escolha a forma Terreno na malha para gerar o relevo.", "Somnium");
            return;
        }
        var document = new LandscapeData(obj, true);
        using var window = new LandscapeGenerationWindow(document, warp);
        if (window.ShowDialog(this) == DialogResult.OK && document.Changed)
            Change(() => { document.CommitTerrain(obj); TerrainNeighbors.Align(scene, obj); });
    }

    void OpenLandscape()
    {
        if (busy || game != null || player || covers) return;
        var entity = ActiveEntity;
        if (entity == null || entity["tiles"] == null && entity["terrain"] == null || entity.B("locked"))
        {
            MessageBox.Show(this, "Selecione um mapa de blocos ou um terreno desbloqueado.", "Somnium");
            return;
        }
        bool terrain = entity["tiles"] == null;
        if (!terrain && entity["terrain"] != null)
        {
            var answer = MessageBox.Show(this, "Este objeto tem os dois componentes. Editar o terreno?\nEscolha Não para pintar o mapa.",
                "Somnium", MessageBoxButtons.YesNoCancel);
            if (answer == DialogResult.Cancel) return;
            terrain = answer == DialogResult.Yes;
        }
        if (terrain && entity["mesh"].S("shape") != "terrain")
        {
            MessageBox.Show(this, "Defina a forma da malha como terrain para exibir o relevo.", "Somnium");
            return;
        }
        try
        {
            using var dialog = new LandscapeEditor(entity, terrain, warp);
            if (dialog.ShowDialog(this) != DialogResult.OK || !dialog.Document.Changed) return;
            Change(() =>
            {
                dialog.Commit(entity);
                if (terrain) TerrainNeighbors.Align(scene, entity);
            });
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or InvalidOperationException or FormatException)
        {
            MessageBox.Show(this, ex.Message, "Somnium", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}

internal sealed class LandscapeEditor : Form
{
    static readonly Color PanelColor = Hex("#383838"), HeadColor = Hex("#424242"),
        ControlColor = Hex("#505050"), ActiveColor = Hex("#416489"), TextColor = Hex("#dfdfdf");
    public LandscapeData Document { get; }
    internal readonly LandscapeCanvas Canvas;
    internal readonly LandscapePreview? Preview;
    internal readonly LandscapePreview? Sculpt;
    readonly Panel tools = new() { AutoScroll = true, BackColor = PanelColor };
    readonly Label status, help, tip;
    readonly Button undo, redo, apply, grid;
    readonly Dictionary<LandscapeTool, Button> choices = [];
    readonly List<Button> palette = [];
    readonly List<Button> layers = [];
    readonly NumericUpDown radius;
    NumericUpDown? cell, amplitude, force, level;
    CheckBox? solid;
    Button? pigment, bottom, top;
    bool syncing;

    public LandscapeEditor(JsonObject entity, bool terrain, bool warp)
    {
        Document = new LandscapeData(entity, terrain);
        Text = (terrain ? "Esculpir terreno" : "Pintar mapa de blocos") + "   •   " + entity.S("name");
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        ShowInTaskbar = false;
        BackColor = Hex("#252525");
        ForeColor = TextColor;
        Font = Face(13);
        AutoScaleMode = AutoScaleMode.None;
        MinimumSize = new(806, 592);
        var desktop = Screen.FromPoint(Cursor.Position).WorkingArea;
        ClientSize = new(Math.Min(1060, desktop.Width - 60), Math.Min(732, desktop.Height - 60));
        var header = this.Add(new Panel { BackColor = HeadColor, Size = new(ClientSize.Width, 42) }, 0, 0);
        header.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        header.Add(Caption(terrain ? "Esculpir terreno" : "Paleta de blocos", 155, 41, TextColor, 15, true), 14, 0);
        undo = Command(header, "Desfazer", 166, 7, 84, () => History(false), "Ctrl + Z");
        redo = Command(header, "Refazer", 253, 7, 82, () => History(true), "Ctrl + Y");
        grid = Command(header, "Grade", 346, 7, 68, ToggleGrid, "G");
        Command(header, "Enquadrar", 417, 7, 94, Fit, "F");
        status = header.Add(Caption("", ClientSize.Width - 538, 41, TextColor, 12), 522, 0);
        status.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

        var footer = this.Add(new Panel { BackColor = PanelColor, Size = new(ClientSize.Width, 47) }, 0, ClientSize.Height - 47);
        footer.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        help = footer.Add(Caption("Roda para zoom    ·    Central para mover    ·    Alt para amostrar", ClientSize.Width - 254, 44, TextColor, 12), 14, 0);
        help.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        var cancel = Command(footer, "Cancelar", ClientSize.Width - 226, 9, 103, () => DialogResult = DialogResult.Cancel);
        cancel.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
        apply = Command(footer, "Aplicar", ClientSize.Width - 118, 9, 103, () => DialogResult = DialogResult.OK, "Ctrl + Enter");
        apply.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
        apply.BackColor = ActiveColor;

        int strip = terrain ? 40 : 0;
        Canvas = this.Add(new LandscapeCanvas(Document), 0, 43 + strip);
        Canvas.Size = new(ClientSize.Width - 301, ClientSize.Height - 91 - strip);
        Canvas.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right;
        Canvas.Edited += RefreshControls;
        Canvas.Status += text => status.Text = text;
        this.Add(tools, ClientSize.Width - 300, 43);
        tools.Size = new(300, ClientSize.Height - 91);
        tools.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right;
        Title("Ferramentas", 6);
        var names = terrain
            ? new[] { "Elevar    B", "Rebaixar    D", "Suavizar    S", "Nivelar    N", "Restaurar    E", "Amostra    I" }
            : new[] { "Pincel    B", "Borracha    E", "Preencher    P", "Amostra    I", "Linha    L", "Retângulo    R" };
        for (int i = 0; i < names.Length; i++)
        {
            var tool = (terrain ? LandscapeTool.Raise : LandscapeTool.Brush) + i;
            choices[tool] = Command(tools, names[i], 12 + i % 2 * 133, 37 + i / 2 * 31, 130, () => Choose(tool));
        }
        tip = tools.Add(Caption("", 265, 36, Hex("#c1c1c1"), 12), 13, 131);
        radius = Number("Raio do pincel", 174, terrain ? 1 : 0, terrain ? 64 : 16, 0, 1, v => Document.Radius = (int)v);
        if (terrain)
        {
            Sculpt = this.Add(new LandscapePreview(Document, warp) { Size = Canvas.Size, Anchor = Canvas.Anchor, Visible = false }, Canvas.Left, Canvas.Top);
            Sculpt.EnableSculpt(() => Canvas.Tool, RefreshControls);
            status.Left += 102;
            status.Width -= 102;
            Button? switchView = null;
            switchView = Command(header, "Vista 3D", 519, 7, 93, () =>
            {
                if (Document.InStroke) return;
                bool use3d = Canvas.Visible;
                Canvas.Visible = !use3d;
                Sculpt.Visible = use3d;
                switchView!.Text = use3d ? "Mapa 2D" : "Vista 3D";
                grid.Enabled = !use3d;
                help.Text = use3d ? "Central para orbitar    ·    Roda para zoom    ·    Alt para amostrar" :
                    "Roda para zoom    ·    Central para mover    ·    Alt para amostrar";
                if (use3d) Sculpt.UpdateMesh(); else Canvas.Fit();
            });
            var bar = this.Add(new Panel { Size = new(ClientSize.Width - 301, 39), BackColor = PanelColor }, 0, 43);
            bar.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Command(bar, "Gerar terreno…", 7, 5, 117, () =>
            {
                using var window = new LandscapeGenerationWindow(Document, warp);
                if (window.ShowDialog(this) == DialogResult.OK) RefreshControls();
            }, "Gerar relevo, ajustar o tamanho ou importar um mapa de alturas");
            choices[LandscapeTool.Hole] = Command(bar, "Furos", 129, 5, 65, () => Choose(LandscapeTool.Hole), "H · Arraste para abrir, clique direito para fechar");
            choices[LandscapeTool.Seal] = Command(bar, "Fechar", 197, 5, 69, () => Choose(LandscapeTool.Seal), "Fechar furos");
            bar.Add(Caption("Camadas", 65, 28, TextColor, 12), 276, 5);
            for (int i = 0; i < 4; i++)
            {
                int slot = i;
                var swatch = Command(bar, "", 340 + i * 36, 5, 33, () => { Document.Layer = slot; Choose(LandscapeTool.Layer); RefreshControls(); },
                    "Pintar camada " + (i + 1) + "    ·    Clique direito para editar a cor");
                swatch.MouseUp += (_, e) =>
                {
                    if (e.Button != MouseButtons.Right) return;
                    PickColor(Document.Surface.Layers[slot], color => { Document.SetLayer(slot, color); RefreshControls(); });
                };
                layers.Add(swatch);
            }
            force = Number("Força (%)", 205, 1, 100, 0, 5, v => Document.Strength = v / 100);
            level = Number("Nível alvo", 236, -1000000, 1000000, 4, .05m, v => Document.Level = v);
            amplitude = Number("Altura", 267, -1000000, 1000000, 3, .1m, v => Configure(height: v));
            bottom = Command(tools, "Base", 12, 301, 130, () => PickColor(Document.Bottom, c => Configure(low: c)));
            top = Command(tools, "Topo", 145, 301, 130, () => PickColor(Document.Top, c => Configure(high: c)));
            Title("Prévia 3D", 336);
            Preview = tools.Add(new LandscapePreview(Document, warp) { Size = new(263, 153) }, 12, 368);
            Tips.SetToolTip(Preview, "Arraste para orbitar. Use a roda para zoom ou clique duas vezes para restaurar.");
            Command(tools, "Aplainar tudo", 12, 531, 130, () => Clear(true));
            Command(tools, "Regenerar", 145, 531, 130, () => Clear(false));
            Command(tools, "Distribuir camadas por altitude", 12, 563, 263, () =>
            {
                Document.PaintElevation(); RefreshControls();
            }, "Divide as quatro cores entre vegetação, areia, rocha e neve. Desfaça com Ctrl + Z.");
            tools.Add(Caption("Direito rebaixa    ·    Shift suaviza", 265, 30, TextColor, 12), 12, 595);
        }
        else
        {
            cell = Number("Lado da célula", 205, .01m, 100, 3, .1m, v => Configure(size: v));
            solid = tools.Add(new CheckBox
            {
                Text = "Blocos com colisão",
                Width = 258,
                ForeColor = TextColor,
                Enabled = Document.CanCollide
            }, 13, 236);
            solid.CheckedChanged += (_, _) => { if (!syncing) Configure(collide: solid.Checked); };
            if (!Document.CanCollide)
                tools.Add(Caption("Colisão exige raiz sem rotação.", 266, 23, Hex("#ffca84"), 12), 13, 261);
            Title("Cores do mapa", 289);
            BuildPalette();
            pigment = Command(tools, "", 12, 454, 263, () => PickColor(Document.BrushColor, SetColor));
            Command(tools, "Limpar mapa", 12, 504, 263, () => Clear(false));
            tools.Add(Caption("Direito apaga    ·    Alt copia a cor", 265, 30, TextColor, 12), 12, 542);
        }
        Choose(terrain ? LandscapeTool.Raise : LandscapeTool.Brush);
        RefreshControls();
        Shown += (_, _) => { RefreshControls(); Fit(); Canvas.Focus(); };
    }

    public void Commit(JsonObject entity)
    {
        if (Document.Terrain) Document.CommitTerrain(entity);
        else entity["tiles"] = Document.Result();
    }

    static Button Command(Control parent, string name, int x, int y, int width, Action run, string? note = null)
    {
        var b = parent.Add(Btn(name, width, run, false, note), x, y);
        b.Height = 28;
        b.ForeColor = TextColor;
        b.BackColor = ControlColor;
        b.FlatAppearance.MouseOverBackColor = Hex("#666666");
        b.Font = Face(12);
        return b;
    }

    void Title(string text, int y) => tools.Add(Caption(text, 260, 28, TextColor, 13, true), 13, y);

    NumericUpDown Number(string name, int y, decimal min, decimal max, int precision, decimal increment, Action<float> change)
    {
        tools.Add(Caption(name, 136, 23, TextColor, 12), 14, y);
        var field = tools.Add(new NumericUpDown
        {
            Width = 130,
            Font = Face(13),
            Minimum = min,
            Maximum = max,
            DecimalPlaces = precision,
            Increment = increment,
            BackColor = Hex("#242424"),
            ForeColor = TextColor,
            BorderStyle = BorderStyle.FixedSingle
        }, 145, y);
        field.ValueChanged += (_, _) =>
        {
            if (syncing) return;
            change((float)field.Value);
            Canvas.Invalidate();
        };
        return field;
    }

    void Configure(float? size = null, bool? collide = null, float? height = null, string? low = null, string? high = null)
    {
        Document.Configure(size ?? Document.Cell, collide ?? Document.Solid, height ?? Document.Height,
            low ?? Document.Bottom, high ?? Document.Top);
        RefreshControls();
    }

    void BuildPalette()
    {
        string[] colors =
        [
            "#6594d5", "#4771aa", "#354d86", "#29304e", "#9c78dc", "#775aa2", "#ac5187", "#ed7fa1",
            "#3ab1bd", "#79d7dc", "#8ac686", "#51a977", "#276357", "#779643", "#c8da6b", "#fae47a",
            "#ffb05b", "#e07342", "#d14648", "#903f43", "#8d583e", "#b07e5c", "#dab48a", "#f1d3a8",
            "#fcfbf5", "#dadbd8", "#b7b7b0", "#929295", "#6f7178", "#575762", "#303240", "#171923"
        ];
        var swatches = Document.Tiles.Values.Take(256).Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(12).Concat(colors).Distinct(StringComparer.OrdinalIgnoreCase).Take(32);
        foreach (var color in swatches)
        {
            int i = palette.Count;
            var button = Command(tools, "", 12 + i % 8 * 33, 321 + i / 8 * 32, 30, () => SetColor(color), color);
            button.AccessibleName = color;
            button.Height = 29;
            button.BackColor = button.FlatAppearance.MouseOverBackColor = Hex(color);
            button.FlatAppearance.BorderColor = Color.White;
            palette.Add(button);
        }
    }

    void SetColor(string color)
    {
        Document.BrushColor = color;
        if (Canvas.Tool is LandscapeTool.Erase or LandscapeTool.Sample) Choose(LandscapeTool.Brush);
        RefreshControls();
    }

    void PickColor(string current, Action<string> chosen)
    {
        using var dialog = new ColorDialog { FullOpen = true, Color = Hex(current) };
        if (dialog.ShowDialog(this) == DialogResult.OK)
            chosen($"#{dialog.Color.R:x2}{dialog.Color.G:x2}{dialog.Color.B:x2}");
    }

    internal void Choose(LandscapeTool tool)
    {
        Canvas.Tool = tool;
        foreach (var (name, button) in choices) button.BackColor = name == tool ? ActiveColor : ControlColor;
        tip.Text = tool switch
        {
            LandscapeTool.Brush => "Clique ou arraste para pintar blocos.",
            LandscapeTool.Erase => "Apague blocos sob o pincel.",
            LandscapeTool.Sample => "Clique em um bloco para copiar sua cor.",
            LandscapeTool.Fill => "Preencha uma região fechada ou troque cores contíguas.",
            LandscapeTool.Rectangle => "Arraste entre dois cantos para preencher o retângulo.",
            LandscapeTool.Line => "Arraste entre as duas pontas da linha.",
            LandscapeTool.Raise => "Eleve o terreno com uma transição suave.",
            LandscapeTool.Lower => "Abaixe a superfície do terreno.",
            LandscapeTool.Smooth => "Suavize as diferenças de elevação.",
            LandscapeTool.Flatten => "Aproxime a superfície do nível alvo.",
            LandscapeTool.Restore => "Recupere o relevo da semente original.",
            LandscapeTool.Layer => "Pinte com a cor selecionada. Botão direito remove a pintura.",
            LandscapeTool.Hole => "Abra passagens na malha. Botão direito fecha os furos.",
            LandscapeTool.Seal => "Feche os furos sem alterar as alturas.",
            _ => "Clique no terreno para copiar a altura para o nível alvo."
        };
        Canvas.Invalidate();
    }

    void RefreshControls()
    {
        syncing = true;
        void Set(NumericUpDown? field, float value)
        {
            if (field != null) field.Value = Math.Clamp((decimal)value, field.Minimum, field.Maximum);
        }
        void Tint(Button? button, string hex, string label)
        {
            if (button == null) return;
            var color = Hex(hex);
            button.BackColor = button.FlatAppearance.MouseOverBackColor = color;
            button.ForeColor = color.GetBrightness() > .55f ? Color.Black : Color.White;
            button.Text = label;
        }
        Set(radius, Document.Radius);
        Set(force, Document.Strength * 100);
        Set(level, Document.Level);
        Set(amplitude, Document.Height);
        Set(cell, Document.Cell);
        if (solid != null) solid.Checked = Document.Solid;
        Tint(bottom, Document.Bottom, "Base");
        Tint(top, Document.Top, "Topo");
        Tint(pigment, Document.BrushColor, "Editar cor    " + Document.BrushColor.ToUpperInvariant());
        for (int i = 0; i < layers.Count; i++)
        {
            Tint(layers[i], Document.Surface.Layers[i], (i + 1).ToString());
            layers[i].FlatAppearance.BorderColor = Color.White;
            layers[i].FlatAppearance.BorderSize = Canvas.Tool == LandscapeTool.Layer && Document.Layer == i ? 2 : 0;
        }
        foreach (var swatch in palette)
            swatch.FlatAppearance.BorderSize = swatch.BackColor.ToArgb() == Hex(Document.BrushColor).ToArgb() ? 2 : 0;
        undo.Enabled = Document.CanUndo;
        redo.Enabled = Document.CanRedo;
        apply.Enabled = Document.Changed && !Document.InStroke;
        grid.BackColor = Canvas.ShowGrid ? ActiveColor : ControlColor;
        status.Text = Document.Notice.Length > 0 ? Document.Notice : Document.Terrain
            ? $"{Document.Side} × {Document.Side} vértices" : $"{Document.Tiles.Count:N0} / 32.768 blocos";
        Canvas.ModelChanged();
        Preview?.UpdateMesh();
        Sculpt?.UpdateMesh();
        syncing = false;
    }

    void Clear(bool flat)
    {
        Document.Clear(flat);
        RefreshControls();
    }

    void Fit() { if (Sculpt?.Visible == true) Sculpt.Fit(); else Canvas.Fit(); }
    void ToggleGrid()
    {
        Canvas.ShowGrid = !Canvas.ShowGrid;
        grid.BackColor = Canvas.ShowGrid ? ActiveColor : ControlColor;
        Canvas.Invalidate();
    }
    void History(bool redo)
    {
        Document.History(redo);
        RefreshControls();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Control | Keys.Z: History(false); return true;
            case Keys.Control | Keys.Y:
            case Keys.Control | Keys.Shift | Keys.Z: History(true); return true;
            case Keys.Control | Keys.Enter: if (apply.Enabled) DialogResult = DialogResult.OK; return true;
            case Keys.Escape:
                if (Document.InStroke && Sculpt?.Capture == true) Sculpt.Capture = false;
                else if (Document.InStroke) Canvas.CancelStroke();
                else DialogResult = DialogResult.Cancel;
                return true;
            case Keys.F: Fit(); return true;
            case Keys.G: ToggleGrid(); return true;
        }
        var tool = keyData switch
        {
            Keys.B => Document.Terrain ? LandscapeTool.Raise : LandscapeTool.Brush,
            Keys.E => Document.Terrain ? LandscapeTool.Restore : LandscapeTool.Erase,
            Keys.I => Document.Terrain ? LandscapeTool.Level : LandscapeTool.Sample,
            Keys.P => LandscapeTool.Fill,
            Keys.L => LandscapeTool.Line,
            Keys.R => LandscapeTool.Rectangle,
            Keys.D => LandscapeTool.Lower,
            Keys.H => LandscapeTool.Hole,
            Keys.S => LandscapeTool.Smooth,
            Keys.N => LandscapeTool.Flatten,
            _ => (LandscapeTool)(-1)
        };
        if (!choices.ContainsKey(tool)) return base.ProcessCmdKey(ref msg, keyData);
        Choose(tool);
        return true;
    }
}
