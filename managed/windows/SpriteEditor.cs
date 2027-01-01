// SPDX-License-Identifier: MIT
using Timer = System.Windows.Forms.Timer;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    void OpenSprite() => OpenSprite("");
    void OpenSprite(string imageId)
    {
        if (busy || game != null) return;
        bool resume = timer.Enabled;
        timer.Stop();
        try
        {
            using var window = new SpriteEditor(project, scene, Catalog, ActiveEntity, imageId);
            if (window.ShowDialog(this) != DialogResult.OK || window.Plan is not { } plan) return;
            Change(() =>
            {
                project = plan.Project;
                scene = plan.Scene;
                selected = plan.Target.S("id");
            });
            Log("Folha de sprites aplicada   •   " + plan.Target.S("name"));
        }
        catch (Exception ex) { Failure(ex); }
        finally
        {
            if (resume && !IsDisposed) timer.Start();
            needsFrame = true;
        }
    }
}

internal sealed partial class SpriteEditor : Form
{
    readonly record struct Item(string Id, string Label)
    {
        public override string ToString() => Label;
    }
    readonly record struct Settings(SpriteLayout Layout, string Image, bool Match);
    static readonly Color Body = Hex("#383838"), Bar = Hex("#292929"), Letters = Hex("#dedede"),
        Quiet = Hex("#bdbdbd"), BlueTint = Hex("#2c5d87");
    readonly Surface toolbar = new() { BackColor = Bar }, right = new() { BackColor = Body },
        transport = new() { BackColor = Bar }, ruler = new() { BackColor = Hex("#1e1e1e") },
        footer = new() { BackColor = Bar }, heading = new() { BackColor = Body };
    readonly SpriteCanvas atlas = new(false), cell = new(true);
    readonly JsonObject project, scene, catalog;
    readonly Dictionary<string, JsonObject> images = [];
    readonly List<Settings> undo = [], redo = [];
    readonly AuthoringChoice destination, source;
    readonly Button play, accept, back, forward;
    readonly NumericUpDown columns, rows, first, last, rate, current;
    readonly CheckBox fixedFrame, loop, ping, aspect;
    readonly Label details, hint, frameInfo, ratio, sizeInfo, zoomText, hover;
    readonly Timer timer = new() { Interval = 15 };
    readonly Stopwatch clock = new();
    SpriteLayout sheet = SpriteLayout.From(null);
    Settings original;
    JsonObject mesh = [];
    Bitmap? bitmap;
    string imageId = "", targetId = "", decodeError = "";
    int frame;
    bool syncing, playing, moving;
    double elapsed;
    public SpritePlan? Plan { get; private set; }

    public SpriteEditor(JsonObject project, JsonObject scene, JsonObject catalog, JsonObject? selected, string preferredImage = "")
    {
        this.project = project;
        this.scene = scene;
        this.catalog = catalog;
        Text = "Folha de sprites   —   Somnium";
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.None;
        Font = Face(12.5f);
        ForeColor = Letters;
        BackColor = Hex("#161616");
        ShowInTaskbar = false;
        MinimumSize = new Size(895, 660);
        ClientSize = new Size(1030, 666);
        KeyPreview = true;
        Controls.AddRange([toolbar, heading, atlas, right, transport, footer]);
        toolbar.Add(Caption("Objeto", 49, 24, Letters, 12.5f), 9, 6);
        destination = toolbar.Add(new AuthoringChoice(216) { AccessibleName = "Sprite de destino" }, 62, 6);
        destination.Items.Add(new Item("", "+ Novo sprite na cena"));
        foreach (var obj in scene.Objects("entities").Where(o => o["mesh"].S("shape") == "sprite"))
            destination.Items.Add(new Item(obj.S("id"), obj.S("name")));
        toolbar.Add(Caption("Imagem", 58, 24, Letters, 12.5f), 298, 6);
        source = toolbar.Add(new AuthoringChoice(230) { AccessibleName = "Imagem da folha" }, 359, 6);
        source.Items.Add(new Item("", "Escolha uma imagem"));
        foreach (var file in project.Objects("assets").Where(o => o.S("kind") == "image").OrderBy(o => o.S("name"))) AddImage(file);
        var import = Command(toolbar, "Importar imagem…", 600, 6, 138, Browse, true);
        import.Name = "Browse";
        back = Command(toolbar, "Desfazer", 747, 6, 73, () => History(false));
        forward = Command(toolbar, "Refazer", 823, 6, 71, () => History(true));

        details = heading.Add(Caption("", 251, 24, Letters, 12.5f, true), 9, 4);
        hover = heading.Add(Caption("", 135, 24, Quiet, 12), 230, 4);
        zoomText = heading.Add(Caption("100%", 65, 24, Quiet, 12), 376, 4);
        Command(heading, "1:1", 437, 4, 43, atlas.ActualSize).Name = "Actual";
        Command(heading, "Enquadrar", 485, 4, 88, atlas.Fit).Name = "Fit";
        atlas.Pick += n => Seek(n);
        atlas.Fix += n => Edit(sheet with { Fixed = n }, n);
        atlas.Range += (a, b) => Edit(sheet with { Start = a, End = b, Fixed = null }, a);
        atlas.HoverCell += n => hover.Text = n < 0 ? "" : "Célula " + n;
        atlas.ScaleChanged += z => zoomText.Text = $"{z * 100:0.#}%";
        atlas.AllowDrop = true;
        atlas.DragEnter += (_, e) =>
        {
            if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true) e.Effect = DragDropEffects.Copy;
        };
        atlas.DragDrop += (_, e) =>
        {
            if (e.Data?.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } paths) Import(paths[0]);
        };

        right.Add(Caption("Prévia", 89, 24, Letters, 13, true), 12, 4);
        frameInfo = right.Add(Caption("", 190, 24, Letters, 12.5f), 118, 4);
        right.Controls.Add(cell);
        sizeInfo = right.Add(Caption("", 290, 23, Quiet, 12), 12, 192);
        right.Add(Caption("Grade da imagem", 210, 24, Letters, 13, true), 12, 220);
        columns = Field("Colunas", 12, 249, 1, 512);
        rows = Field("Linhas", 164, 249, 1, 512);
        first = Field("Início", 12, 280, 0, 0);
        last = Field("Fim", 164, 280, 0, 0);
        current = Field("Quadro", 12, 311, 0, 0);
        rate = Field("FPS", 164, 311, 0, 120, 2);
        loop = Flag("Repetir", 12, 347, 132);
        ping = Flag("Ida e volta", 164, 347, 132);
        fixedFrame = Flag("Fixar quadro atual", 12, 374, 270);
        aspect = Flag("Ajustar escala X à proporção da célula", 12, 401, 293);
        ratio = right.Add(Caption("", 285, 44, Quiet, 12), 12, 427);
        Command(right, "Usar todos os quadros", 12, 477, 280,
            () => Edit(sheet with { Start = 0, End = sheet.Count - 1, Fixed = null }, 0));
        Tips.SetToolTip(aspect, "A escala vertical permanece igual. A largura acompanha a proporção de uma célula.");
        Tips.SetToolTip(current, "Clique em uma célula para visualizá-la. Use Fixar quadro atual para mantê-la no jogo.");
        Tips.SetToolTip(fixedFrame, "Um quadro fixo pode ficar fora do intervalo animado.");
        SpriteButton("previous", "Quadro anterior", 8, () => Seek(frame - 1));
        play = SpriteButton("play", "Reproduzir ou pausar   •   Espaço", 42, Toggle);
        SpriteButton("next", "Quadro seguinte", 76, () => Seek(frame + 1));
        transport.Controls.Add(ruler);
        ruler.Paint += PaintRuler;
        ruler.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            moving = ruler.Capture = true;
            Scrub(e.X);
        };
        ruler.MouseMove += (_, e) => { if (moving) Scrub(e.X); };
        ruler.MouseUp += (_, _) => moving = ruler.Capture = false;
        ruler.MouseCaptureChanged += (_, _) => { if (!ruler.Capture) moving = false; };
        hint = footer.Add(Caption("", 590, 30, Quiet, 12), 10, 5);
        CancelButton = Command(footer, "Cancelar", 0, 8, 83, () => DialogResult = DialogResult.Cancel);
        ((Control)CancelButton).Name = "Cancel";
        accept = Command(footer, "Aplicar", 0, 8, 102, Accept, true);

        destination.SelectedIndexChanged += (_, _) =>
        {
            if (syncing || destination.SelectedItem is not Item item || item.Id == targetId) return;
            if (State() != original && MessageBox.Show(this, "Descartar as edições da folha atual e abrir outro objeto?",
                "Trocar sprite", MessageBoxButtons.OKCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.OK)
            {
                syncing = true;
                SelectItem(destination, targetId);
                syncing = false;
                return;
            }
            LoadTarget(item.Id, "");
        };
        source.SelectedIndexChanged += (_, _) =>
        {
            if (syncing || source.SelectedItem is not Item item || item.Id == imageId) return;
            ChangeSettings(State() with { Image = item.Id }, sheet.Fixed ?? sheet.Start);
        };
        columns.ValueChanged += ResizeGrid;
        rows.ValueChanged += ResizeGrid;
        first.ValueChanged += (_, _) =>
        {
            if (!syncing) Edit(sheet with { Start = (int)first.Value, End = Math.Max(sheet.End, (int)first.Value) }, (int)first.Value);
        };
        last.ValueChanged += (_, _) =>
        {
            if (!syncing) Edit(sheet with { End = (int)last.Value, Start = Math.Min(sheet.Start, (int)last.Value) }, (int)last.Value);
        };
        rate.ValueChanged += (_, _) => { if (!syncing) Edit(sheet with { Fps = (double)rate.Value }); };
        current.ValueChanged += (_, _) => { if (!syncing) Seek((int)current.Value); };
        loop.CheckedChanged += (_, _) => { if (!syncing) Edit(sheet with { Loop = loop.Checked }); };
        ping.CheckedChanged += (_, _) => { if (!syncing) Edit(sheet with { PingPong = ping.Checked }); };
        fixedFrame.CheckedChanged += (_, _) => { if (!syncing) Edit(sheet with { Fixed = fixedFrame.Checked ? frame : null }); };
        aspect.CheckedChanged += (_, _) =>
        {
            if (!syncing) ChangeSettings(State() with { Match = aspect.Checked }, frame);
        };
        Resize += (_, _) => Arrange();
        timer.Tick += (_, _) => Advance();
        KeyDown += HandleKeys;
        Arrange();
        var initial = selected?["mesh"].S("shape") == "sprite" ? selected.S("id") : "";
        LoadTarget(initial, preferredImage);
    }

    void Arrange()
    {
        int w = ClientSize.Width, h = ClientSize.Height;
        toolbar.SetBounds(0, 0, w, 36);
        source.Width = w - 666;
        toolbar.Controls["Browse"]!.Left = w - 300;
        back.Left = w - 154;
        forward.Left = w - 78;
        heading.SetBounds(0, 38, w - 312, 32);
        heading.Controls["Fit"]!.Left = heading.Width - 94;
        heading.Controls["Actual"]!.Left = heading.Width - 140;
        zoomText.Left = heading.Width - 208;
        atlas.SetBounds(0, 71, w - 312, h - 152);
        right.SetBounds(w - 310, 38, 310, h - 80);
        cell.SetBounds(12, 32, 286, 158);
        transport.SetBounds(0, h - 79, w - 312, 37);
        ruler.SetBounds(117, 8, transport.Width - 129, 21);
        footer.SetBounds(0, h - 40, w, 40);
        footer.Controls["Cancel"]!.Left = w - 200;
        accept.Left = w - 111;
        hint.Width = w - 218;
    }
    static Button Command(Control owner, string text, int x, int y, int width, Action run, bool primary = false)
    {
        var b = owner.Add(Btn(text, width, run), x, y);
        b.Height = 24;
        b.TabStop = true;
        b.ForeColor = Color.WhiteSmoke;
        b.Font = Face(12.5f);
        b.BackColor = primary ? BlueTint : Hex("#505050");
        b.FlatAppearance.MouseOverBackColor = primary ? Hex("#477da8") : Hex("#626262");
        return b;
    }
    CheckBox Flag(string label, int x, int y, int width) => right.Add(new CheckBox
    {
        Text = label,
        AutoSize = false,
        FlatStyle = FlatStyle.Flat,
        ForeColor = Letters,
        Font = Face(12.5f),
        Size = new Size(width, 21)
    }, x, y);
    NumericUpDown Field(string label, int x, int y, int min, int max, int digits = 0)
    {
        right.Add(Caption(label, 59, 22, Letters, 12), x, y);
        return right.Add(new NumericUpDown
        {
            Minimum = min,
            Maximum = max,
            DecimalPlaces = digits,
            Increment = digits > 0 ? .5m : 1,
            BorderStyle = BorderStyle.FixedSingle,
            Font = Face(12.5f),
            Width = 75,
            BackColor = Bar,
            ForeColor = Letters,
            TextAlign = HorizontalAlignment.Right,
            AccessibleName = label
        }, x + 57, y);
    }
    Button SpriteButton(string icon, string title, int x, Action run)
    {
        var button = Command(transport, "", x, 6, 31, run);
        button.AccessibleName = title;
        Tips.SetToolTip(button, title);
        button.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var fill = new SolidBrush(button.Enabled ? Letters : Color.Gray);
            if (icon == "play" && playing)
            {
                g.FillRectangle(fill, 10, 6, 3, 12);
                g.FillRectangle(fill, 17, 6, 3, 12);
                return;
            }
            if (icon == "previous") { g.TranslateTransform(31, 0); g.ScaleTransform(-1, 1); }
            g.FillPolygon(fill, new Point[] { new(11, 6), new(11, 18), new(20, 12) });
            if (icon != "play") g.FillRectangle(fill, 20, 6, 2, 12);
        };
        return button;
    }
    static void SelectItem(ComboBox box, string id)
    {
        for (int i = 0; i < box.Items.Count; i++)
            if (box.Items[i] is Item item && item.Id == id) { box.SelectedIndex = i; return; }
        box.SelectedIndex = 0;
    }
    void AddImage(JsonObject file)
    {
        images.Add(file.S("id"), file);
        source.Items.Add(new Item(file.S("id"), file.S("name")));
    }
    void Browse()
    {
        using var dialog = new OpenFileDialog { Filter = "Imagens|*.png;*.jpg;*.jpeg;*.gif;*.webp", Title = "Importar imagem local" };
        if (dialog.ShowDialog(this) == DialogResult.OK) Import(dialog.FileName);
    }
    void Import(string path)
    {
        try
        {
            var candidate = SpritePlan.Import(path);
            var prior = images.Values.FirstOrDefault(file => file.S("data") == candidate.S("data"));
            if (prior == null)
            {
                using var test = TextureDecoder.Decode(SceneData.Decode(candidate.S("data")));
                AddImage(candidate);
            }
            ChangeSettings(State() with { Image = (prior ?? candidate).S("id") }, sheet.Start);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            WarnUser(ex.Message);
        }
    }
    void LoadTarget(string id, string preferred)
    {
        targetId = id;
        var entity = scene.Item("entities", id);
        var surface = entity?["mesh"] as JsonObject;
        var config = SpriteLayout.From(surface);
        string linked = surface.S("asset");
        if (!images.ContainsKey(linked)) linked = "";
        if (id == "" && linked == "" && images.Count > 0) linked = images.Keys.First();
        undo.Clear();
        redo.Clear();
        original = new(config, linked, id == "");
        string image = images.ContainsKey(preferred) ? preferred : linked;
        ApplySettings(original with { Image = image }, config.Fixed ?? config.Start);
    }
    void LoadImage(string id)
    {
        imageId = id;
        bitmap?.Dispose();
        bitmap = null;
        decodeError = "";
        if (!images.TryGetValue(id, out var image)) return;
        try { bitmap = TextureDecoder.Decode(SceneData.Decode(image.S("data"))); }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or FormatException)
        {
            decodeError = ex.Message;
        }
    }
    bool matchAspect;
    Settings State() => new(sheet, imageId, matchAspect);
    void ResizeGrid(object? sender, EventArgs e)
    {
        if (syncing) return;
        var config = sheet.Resize((int)columns.Value, (int)rows.Value);
        Edit(config, config.Fixed ?? config.Start);
    }
    void Edit(SpriteLayout next, int? index = null) =>
        ChangeSettings(State() with { Layout = next }, index ?? frame);
    void ChangeSettings(Settings next, int index)
    {
        if (next != State())
        {
            undo.Add(State());
            if (undo.Count > 100) undo.RemoveAt(0);
            redo.Clear();
        }
        ApplySettings(next, index);
    }
    void History(bool redoStep)
    {
        var from = redoStep ? redo : undo;
        if (from.Count == 0) return;
        (redoStep ? undo : redo).Add(State());
        var next = from[^1];
        from.RemoveAt(from.Count - 1);
        ApplySettings(next, next.Layout.Fixed ?? next.Layout.Start);
    }
    void ApplySettings(Settings settings, int index)
    {
        Stop();
        if (settings.Image != imageId) LoadImage(settings.Image);
        sheet = settings.Layout;
        mesh = sheet.Apply(new JsonObject());
        matchAspect = settings.Match;
        syncing = true;
        try
        {
            SelectItem(destination, targetId);
            SelectItem(source, imageId);
            columns.Value = sheet.Columns;
            rows.Value = sheet.Rows;
            first.Maximum = last.Maximum = current.Maximum = sheet.Count - 1;
            first.Value = sheet.Start;
            last.Value = sheet.End;
            loop.Checked = sheet.Loop;
            ping.Checked = sheet.PingPong;
            fixedFrame.Checked = sheet.Fixed != null;
            aspect.Checked = matchAspect;
            rate.Value = (decimal)sheet.Fps;
            play.Enabled = sheet.Moves && bitmap != null;
            back.Enabled = undo.Count > 0;
            forward.Enabled = redo.Count > 0;
            accept.Text = targetId == "" ? "Criar sprite" : "Aplicar";
            accept.Enabled = bitmap != null && bitmap.Width >= sheet.Columns && bitmap.Height >= sheet.Rows;
        }
        finally { syncing = false; }
        Display(sheet.Fixed ?? Math.Clamp(index, 0, sheet.Count - 1));
        elapsed = FrameTime(frame);
        UpdateLabels();
    }

    void WarnUser(string text)
    {
        hint.ForeColor = Hex("#f5be83");
        hint.Text = text;
        Tips.SetToolTip(hint, text);
    }
    void UpdateLabels()
    {
        details.Text = bitmap == null ? "Folha de sprites" : $"{bitmap.Width} × {bitmap.Height} px   •   {sheet.Count} quadros";
        sizeInfo.Text = ratio.Text = "";
        if (bitmap == null)
        {
            WarnUser(decodeError != "" ? decodeError : "Escolha uma imagem do projeto ou importe um arquivo para criar uma folha.");
            return;
        }
        var area = sheet.Region(bitmap.Size, frame);
        sizeInfo.Text = $"Célula   {area.Width:0.##} × {area.Height:0.##} px";
        bool fractional = bitmap.Width % sheet.Columns != 0 || bitmap.Height % sheet.Rows != 0;
        ratio.Text = fractional ? "A divisão gera células fracionárias. Use divisores da largura e da altura para evitar cortes." :
            $"Intervalo de {sheet.Start} a {sheet.End}   •   {sheet.End - sheet.Start + 1} quadros" + Environment.NewLine +
            (sheet.Fixed != null ? "Quadro fixo no jogo" : !sheet.Moves ? "Imagem estática" :
                $"Duração   {(sheet.LastStep + (sheet.PingPong && sheet.Loop ? 0 : 1)) / sheet.Fps:0.###} s");
        ratio.ForeColor = fractional ? Hex("#f0c08a") : Quiet;
        if (!accept.Enabled) { WarnUser("Cada célula precisa ter pelo menos um pixel em cada direção."); return; }
        hint.ForeColor = Quiet;
        hint.Text = targetId == "" ? "Um novo sprite será criado. Arraste entre células para definir o intervalo." :
            "Arraste entre células para definir o intervalo. Dois cliques fixam um quadro. A roda aproxima.";
        Tips.SetToolTip(hint, hint.Text);
    }
    void Display(int index)
    {
        frame = index;
        syncing = true;
        current.Value = frame;
        syncing = false;
        frameInfo.Text = $"Quadro {frame}   /   {sheet.Count - 1}";
        atlas.Set(bitmap, sheet, frame);
        cell.Set(bitmap, sheet, frame);
        ruler.Invalidate();
    }
    double FrameTime(int index) => sheet.Fps <= 0 || index < sheet.Start || index > sheet.End ? 0 : (index - sheet.Start) / sheet.Fps;
    void Seek(int index)
    {
        Stop();
        index = Math.Clamp(index, 0, sheet.Count - 1);
        if (sheet.Fixed != null) { Edit(sheet with { Fixed = index }, index); return; }
        elapsed = FrameTime(index);
        Display(index);
    }
    void Scrub(int x) => Seek((int)Math.Floor(Math.Clamp(x / (double)Math.Max(1, ruler.Width), 0, 1) * sheet.Count));
    void PaintRuler(object? sender, PaintEventArgs e)
    {
        float w = ruler.Width / (float)sheet.Count;
        var g = e.Graphics;
        using var fill = new SolidBrush(BlueTint);
        g.FillRectangle(fill, w * sheet.Start, 0, (sheet.End - sheet.Start + 1) * w, ruler.Height);
        if (w > 5)
            for (int i = 0; i < sheet.Count; ++i)
            {
                g.DrawLine(Pens.DimGray, i * w, 0, i * w, ruler.Height);
                if (w > 28) PaintText(g, i.ToString(), new Rectangle((int)(i * w + 2), 0, (int)w - 2, ruler.Height), 11, Letters);
            }
        using var marker = new Pen(Hex("#ffca68"), 2);
        float x = w * (frame + .5f);
        g.DrawLine(marker, x, 0, x, ruler.Height);
    }
    void Toggle()
    {
        if (playing) { Stop(); return; }
        if (!play.Enabled) return;
        if (!sheet.Loop && elapsed * sheet.Fps >= sheet.LastStep) elapsed = 0;
        playing = true;
        play.BackColor = BlueTint;
        play.Invalidate();
        clock.Restart();
        timer.Start();
        Advance();
    }
    void Stop()
    {
        if (!playing) return;
        elapsed += clock.Elapsed.TotalSeconds;
        clock.Reset();
        timer.Stop();
        playing = false;
        play.BackColor = Hex("#505050");
        play.Invalidate();
    }
    void Advance()
    {
        if (!playing) return;
        double time = elapsed + clock.Elapsed.TotalSeconds;
        int index = sheet.Frame(mesh, time);
        if (index != frame) Display(index);
        if (!sheet.Loop && time * sheet.Fps >= sheet.LastStep) Stop();
    }
    void HandleKeys(object? sender, KeyEventArgs e)
    {
        if (e.Control && e.KeyCode == Keys.Z) History(false);
        else if (e.Control && e.KeyCode == Keys.Y) History(true);
        else if (e.Control && e.KeyCode == Keys.S && accept.Enabled) Accept();
        else if (e.KeyCode == Keys.Space) Toggle();
        else if (ActiveControl is NumericUpDown or ComboBox) return;
        else if (e.KeyCode == Keys.Home) Seek(sheet.Start);
        else if (e.KeyCode == Keys.End) Seek(sheet.End);
        else if (e.KeyCode == Keys.Left) Seek(frame - 1);
        else if (e.KeyCode == Keys.Right) Seek(frame + 1);
        else if (e.KeyCode == Keys.F) atlas.Fit();
        else return;
        e.SuppressKeyPress = true;
    }
    void Accept()
    {
        Stop();
        if (bitmap == null || !images.TryGetValue(imageId, out var image)) return;
        try
        {
            Plan = new SpritePlan(project, scene, catalog, targetId, image, sheet, bitmap.Size, matchAspect);
            DialogResult = DialogResult.OK;
        }
        catch (InvalidDataException ex) { WarnUser(ex.Message); }
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Dispose();
            bitmap?.Dispose();
            bitmap = null;
        }
        base.Dispose(disposing);
    }
}
