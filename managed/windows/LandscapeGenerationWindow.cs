// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed class LandscapeGenerationWindow : Form
{
    static readonly Color InkColor = Hex("#e2e5ea"), FieldColor = Hex("#25282c");
    static readonly string[] Presets = ["keep", "flat", "hills", "mountains", "dunes", "island", "file"];
    readonly Panel fields;
    readonly ComboBox style, resolution, bits;
    readonly NumericUpDown width, length, amplitude, seed, frequency, octaves, persistence, lacunarity,
        offsetX, offsetZ, erosion, terraces;
    readonly CheckBox collide, flip;
    readonly Label info, summary;
    readonly Button apply, export, random;
    readonly LandscapeData original;
    readonly System.Windows.Forms.Timer update = new() { Interval = 95 };
    readonly int[] resolutions;
    bool ready;
    float[]? imported;
    internal LandscapeData Model { get; }
    internal LandscapePreview Preview { get; }
    internal int Resolution => resolutions[resolution.SelectedIndex];
    internal string StyleKey => Presets[style.SelectedIndex];

    public LandscapeGenerationWindow(LandscapeData source, bool warp)
    {
        original = source;
        Model = new LandscapeData(source.PreviewEntity(), true);
        var recipe = source.Recipe ?? new TerrainRecipe();
        Text = "Gerar terreno";
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.None;
        Font = Face(13);
        BackColor = Hex("#282b30");
        ForeColor = InkColor;
        MinimumSize = new(790, 568);
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        ClientSize = new(Math.Min(1070, area.Width - 48), Math.Min(754, area.Height - 54));
        int pane = ClientSize.Width - 352;
        int foot = ClientSize.Height - 54;
        this.Add(Caption("Prévia do terreno", 180, 44, InkColor, 16, true), 16, 0);
        summary = this.Add(Caption("", pane - 226, 42, Hex("#bdcee0"), 12), 205, 1);
        summary.TextAlign = ContentAlignment.MiddleRight;
        summary.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
        Preview = this.Add(new LandscapePreview(Model, warp) { Size = new(pane, foot - 84) }, 0, 44);
        Preview.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right | AnchorStyles.Bottom;
        var hint = this.Add(Caption("Arraste para girar    ·    Roda para aproximar    ·    Duplo clique para restaurar",
            pane - 23, 36, Hex("#c2c8ce"), 12), 12, foot - 38);
        hint.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
        var footer = this.Add(new Panel { Size = new(ClientSize.Width, 54), BackColor = Hex("#363a41") }, 0, foot);
        footer.Anchor = AnchorStyles.Left | AnchorStyles.Bottom | AnchorStyles.Right;
        info = footer.Add(Caption("", pane + 26, 50, InkColor, 12), 12, 2);
        info.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
        var cancel = footer.Add(Btn("Cancelar", 109, () => DialogResult = DialogResult.Cancel), ClientSize.Width - 280, 12);
        apply = footer.Add(Btn("Usar terreno", 146, Accept, true), ClientSize.Width - 157, 12);
        cancel.Anchor = apply.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        CancelButton = cancel;
        AcceptButton = apply;
        fields = this.Add(new Panel { Size = new(352, foot), BackColor = Hex("#36393e"), AutoScroll = true }, pane, 0);
        fields.Anchor = AnchorStyles.Right | AnchorStyles.Top | AnchorStyles.Bottom;

        Heading("Relevo", 5);
        style = Choice("Origem", 36, ["Manter relevo", "Plano", "Colinas", "Montanhas", "Dunas", "Ilha", "Mapa importado"],
            source.Recipe != null || source.HasHeights ? 0 : 2);
        seed = Number("Semente", 67, -1000000, 1000000, source.Seed, 0, 1, 120);
        random = fields.Add(Btn("Sortear", 67, () => seed.Value = Random.Shared.Next(1, 1000001)), 255, 65);
        Heading("Dimensões", 99);
        width = Number("Largura X", 130, .001m, 1000000, source.Scale.X, 3, 1);
        length = Number("Comprimento Z", 161, .001m, 1000000, source.Scale.Z, 3, 1);
        amplitude = Number("Altura Y", 192, -1000000, 1000000, source.Height * source.Scale.Y, 3, .5m);
        resolutions = new[] { 32, 64, 128, source.Detail }.Distinct().Order().ToArray();
        resolution = Choice("Resolução", 223, resolutions.Select(n => $"{n + 1} × {n + 1}").ToArray(),
            Array.IndexOf(resolutions, source.HasHeights || source.Recipe != null ? source.Detail : 64));
        collide = Tick("Colisão com o relevo", 14, 252, 300, source.Solid || source.CanCollide && !source.HasHeights && source.Recipe == null);
        collide.Enabled = source.CanCollide;
        Tips.SetToolTip(collide, "Para corpos dinâmicos 3D. Use um terreno na raiz sem rotação. Substitui a caixa no contato com a superfície.");

        Heading("Ruído e acabamento", 282);
        frequency = Number("Frequência", 313, .125m, 32, recipe.Frequency, 3, .25m);
        octaves = Number("Oitavas", 344, 1, 8, recipe.Octaves, 0, 1);
        persistence = Number("Persistência", 375, 0, 1, recipe.Persistence, 3, .05m);
        lacunarity = Number("Lacunaridade", 406, 1, 4, recipe.Lacunarity, 3, .1m);
        offsetX = Number("Deslocamento X", 437, -4096, 4096, recipe.OffsetX, 3, .1m);
        offsetZ = Number("Deslocamento Z", 468, -4096, 4096, recipe.OffsetZ, 3, .1m);
        erosion = Number("Erosão", 499, 0, 24, recipe.Erosion, 0, 1);
        terraces = Number("Terraços", 530, 0, 64, recipe.Terraces, 0, 1);
        Tips.SetToolTip(terraces, "Use 0 para manter uma superfície contínua ou 2 a 64 níveis.");
        Heading("Mapa de alturas", 565);
        bits = Choice("Formato", 596, ["16 bits · Little Endian", "16 bits · Big Endian", "8 bits"], 0);
        flip = Tick("Inverter verticalmente", 14, 624, 290, false);
        fields.Add(Btn("Importar RAW ou PNG", 152, Import), 13, 656);
        export = fields.Add(Btn("Exportar mapa", 153, Export), 170, 656);
        fields.AutoScrollMinSize = new(0, 696);
        update.Tick += (_, _) => Rebuild();
        ready = true;
        Rebuild();
    }

    void Heading(string name, int y) => fields.Add(Caption(name, 306, 27, Hex("#b7dafe"), 13, true), 13, y);
    void Changed()
    {
        if (!ready) return;
        update.Stop();
        update.Start();
    }
    NumericUpDown Number(string text, int y, decimal min, decimal max, double value, int precision, decimal step, int w = 190)
    {
        fields.Add(Caption(text, 117, 24, InkColor, 12), 13, y);
        var n = fields.Add(new NumericUpDown { Minimum = min, Maximum = max, DecimalPlaces = precision, Increment = step,
            Value = Math.Clamp((decimal)value, min, max), Width = w, BorderStyle = BorderStyle.FixedSingle,
            BackColor = FieldColor, ForeColor = InkColor, AccessibleName = text }, 132, y);
        n.ValueChanged += (_, _) => Changed();
        return n;
    }
    ComboBox Choice(string text, int y, string[] items, int index)
    {
        fields.Add(Caption(text, 117, 24, InkColor, 12), 13, y);
        var box = fields.Add(new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 190,
            FlatStyle = FlatStyle.Flat, ForeColor = InkColor, BackColor = FieldColor, AccessibleName = text }, 132, y);
        box.Items.AddRange(items);
        box.SelectedIndex = index;
        box.SelectedIndexChanged += (_, _) => Changed();
        return box;
    }
    CheckBox Tick(string text, int x, int y, int w, bool value)
    {
        var item = fields.Add(new CheckBox { Text = text, Width = w, Height = 26, ForeColor = InkColor, Checked = value }, x, y);
        item.CheckedChanged += (_, _) => Changed();
        return item;
    }

    internal void SelectPreset(string preset, int detail)
    {
        style.SelectedIndex = Array.IndexOf(Presets, preset);
        resolution.SelectedIndex = Array.IndexOf(resolutions, detail);
        Rebuild();
    }

    internal void Rebuild()
    {
        update.Stop();
        string key = StyleKey;
        bool generated = key is not ("keep" or "file" or "flat");
        foreach (var control in new Control[] { seed, random, frequency, octaves, persistence, lacunarity, offsetX, offsetZ, erosion, terraces })
            control.Enabled = generated;
        if (key == "file" && imported == null)
        {
            info.Text = "Use Importar RAW ou PNG para escolher o mapa de alturas.";
            apply.Enabled = export.Enabled = false;
            return;
        }
        var recipe = key switch
        {
            "keep" => original.Recipe,
            "file" => null,
            _ => new TerrainRecipe(key, (double)frequency.Value, (int)octaves.Value, (double)persistence.Value,
                (double)lacunarity.Value, (double)offsetX.Value, (double)offsetZ.Value, (int)erosion.Value,
                (int)terraces.Value).Validated()
        };
        float[] values = key is "file" or "keep"
            ? LandscapeData.Resample(key == "file" ? imported : original.Elevation, Resolution, original.Seed)
            : TerrainGenerator.Generate(Resolution, (int)seed.Value, recipe!);
        float vertical = Math.Clamp((float)amplitude.Value / Math.Max(.000001f, original.Scale.Y), -1e6f, 1e6f);
        Model.ReplaceTerrain(Resolution, generated ? (int)seed.Value : original.Seed, recipe, values,
            (float)width.Value, (float)length.Value, vertical, collide.Checked, false);
        Model.PreviewSurface(original.Surface);
        Preview.UpdateMesh();
        summary.Text = $"{Resolution + 1} × {Resolution + 1}    ·    {2 * (Resolution * Resolution - Model.Surface.Holes.Count):N0} triângulos";
        info.Text = !original.CanCollide ? "Para ativar a colisão, use um terreno na raiz sem rotação e com escala válida."
            : key == "keep" ? "O tamanho e a resolução preservam o relevo atual por reamostragem."
            : "O novo relevo substitui as alturas. A pintura e os recortes são mantidos.";
        apply.Enabled = export.Enabled = true;
    }

    internal void ApplyToOriginal()
    {
        Rebuild();
        if (!apply.Enabled) return;
        original.ReplaceTerrain(Model.Detail, Model.Seed, Model.Recipe, Model.Elevation, Model.Scale.X,
            Model.Scale.Z, Model.Height, Model.Solid);
    }
    void Accept()
    {
        ApplyToOriginal();
        if (apply.Enabled) DialogResult = DialogResult.OK;
    }
    int Bits => bits.SelectedIndex == 2 ? 8 : 16;

    void Import()
    {
        using var dialog = new OpenFileDialog { Title = "Importar mapa de alturas", RestoreDirectory = true,
            Filter = "Mapas de alturas|*.raw;*.r16;*.r8;*.png|Todos os arquivos|*.*" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            imported = TerrainHeightmap.Load(dialog.FileName, Resolution, Bits, bits.SelectedIndex == 1, flip.Checked);
            style.SelectedIndex = Array.IndexOf(Presets, "file");
            Rebuild();
            info.Text = "Importado    ·    " + Path.GetFileName(dialog.FileName);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or InvalidDataException or UnauthorizedAccessException)
        { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    void Export()
    {
        Rebuild();
        if (!export.Enabled) return;
        using var dialog = new SaveFileDialog { Title = "Exportar mapa de alturas", RestoreDirectory = true,
            Filter = "Mapa de alturas RAW|*.raw|Imagem PNG|*.png", FileName = "Relevo" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            TerrainHeightmap.Save(dialog.FileName, Model.Elevation, Bits, bits.SelectedIndex == 1, flip.Checked);
            info.Text = "Mapa exportado    ·    " + Path.GetFileName(dialog.FileName);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or InvalidDataException or UnauthorizedAccessException)
        { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) update.Dispose();
        base.Dispose(disposing);
    }
}
