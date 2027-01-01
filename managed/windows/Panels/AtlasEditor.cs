// SPDX-License-Identifier: MIT
using static Somnium.Windows.AtlasUi;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    void OpenAtlas()
    {
        if (busy || game != null) return;
        bool resume = timer.Enabled;
        int openedRevision = revision;
        timer.Stop();
        try
        {
            using var editor = new AtlasEditor(project, scene, Catalog);
            if (editor.ShowDialog(this) != DialogResult.OK || editor.Plan is not { } plan) return;
            if (openedRevision != revision)
                throw new InvalidOperationException("O projeto mudou enquanto a janela estava aberta. Reabra o atlas.");
            ApplyAtlas(plan);
        }
        catch (Exception ex) { Failure(ex); }
        finally
        {
            if (resume && !IsDisposed) timer.Start();
            needsFrame = true;
        }
    }

    void ApplyAtlas(AtlasPlan plan)
    {
        if (game != null || busy || project != plan.Original || scene != plan.OriginalScene)
            throw new InvalidOperationException("A cena mudou durante a criação da folha. Abra o atlas novamente.");
        Change(() =>
        {
            project = plan.Project;
            scene = plan.Scene;
            if (plan.Target != null) selected = plan.Target.S("id");
        });
        Log($"{plan.Image.S("name")} • {(plan.Target == null ? "Textura criada" : "Textura e sprite criados")}. Use Ctrl + S para salvar o projeto.");
    }
}

internal sealed partial class AtlasEditor : Form
{
    const int LeftWidth = 264, RightWidth = 274, BottomHeight = 49;
    readonly JsonObject project, scene, catalog;
    readonly AtlasDocument document = new();
    readonly Surface left = new() { BackColor = Body }, center = new() { BackColor = Bar }, right = new() { BackColor = Body },
        footer = new() { BackColor = Bar }, top = new() { BackColor = Bar }, optionsBar = new() { BackColor = Bar },
        previewBar = new() { BackColor = Bar };
    readonly AtlasCanvas canvas = new();
    readonly AtlasSourceList list = new();
    readonly SpriteCanvas preview = new(true);
    readonly Label quantity, dimensions, scaleLabel, detail, hint, summary, frameCount;
    readonly Button undo, redo, up, down, remove, clear, reverse, duplicate, order, accept, cancel, export, play, previous, next;
    readonly CheckBox createSprite, loop, ping, lines, light;
    readonly TextBox name;
    readonly AtlasNumber width, height, columns, border, fps, position;
    readonly AuthoringChoice fit = new(151), anchor = new(151);
    readonly System.Windows.Forms.Timer timer = new() { Interval = 16 };
    readonly Stopwatch clock = new();
    JsonObject mesh = [];
    AtlasGrid? grid;
    bool syncing, validating;
    double elapsed;
    int frame;
    public AtlasPlan? Plan { get; private set; }

    public AtlasEditor(JsonObject project, JsonObject scene, JsonObject catalog)
    {
        this.project = project; this.scene = scene; this.catalog = catalog;
        Text = "Somnium   •   Atlas de sprites";
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false; MinimizeBox = false;
        Font = Face(12.5f); AutoScaleMode = AutoScaleMode.None;
        BackColor = Hex("#141414"); ForeColor = TextColor;
        ClientSize = new(1240, 754);
        MinimumSize = SizeFromClientSize(new(960, 620));
        this.Add(left, 0, 0); this.Add(center, 0, 0); this.Add(right, 0, 0); this.Add(footer, 0, 0);
        left.Add(top, 0, 0);
        top.Add(LabelFor("Quadros", 124, 33, true), 11, 0);
        quantity = top.Add(LabelFor("", 100, 33, false, Dull), LeftWidth - 111, 0);
        quantity.TextAlign = ContentAlignment.MiddleRight;
        left.Add(Command("Adicionar PNGs…", 131, PickFiles, "Escolha um ou mais arquivos PNG."), 9, 42);
        left.Add(Command("Do projeto…", 110, PickTextures, "Marque as texturas já incorporadas ao projeto."), 145, 42);
        left.Add(list, 0, 76);
        up = left.Add(Command("Subir", 54, () => Edit(() => document.Move(document.Selected - 1)), "Alt + Seta para cima"), 9, 0);
        down = left.Add(Command("Descer", 58, () => Edit(() => document.Move(document.Selected + 1)), "Alt + Seta para baixo"), 66, 0);
        duplicate = left.Add(Command("Duplicar", 66, () => Edit(document.Duplicate), "Ctrl + D"), 127, 0);
        remove = left.Add(Command("Retirar", 59, () => Edit(document.Remove), "Delete"), 196, 0);
        order = left.Add(Command("A–Z", 54, () => Edit(document.Sort), "Ordenar por nome e número do arquivo"), 9, 0);
        reverse = left.Add(Command("Inverter", 65, () => Edit(document.Reverse)), 66, 0);
        clear = left.Add(Command("Limpar", 63, () => Edit(document.Clear), "Limpa apenas a lista desta janela."), 134, 0);
        undo = left.Add(Command("", 25, () => Edit(() => document.Undo(false)), "Desfazer na lista   Ctrl + Z"), 200, 0);
        redo = left.Add(Command("", 25, () => Edit(() => document.Undo(true)), "Refazer na lista   Ctrl + Y"), 228, 0);
        undo.AccessibleName = "Desfazer na lista"; redo.AccessibleName = "Refazer na lista";
        undo.Paint += (_, e) => DrawHistory(e.Graphics, false, undo.Enabled);
        redo.Paint += (_, e) => DrawHistory(e.Graphics, true, redo.Enabled);
        list.SelectedIndexChanged += (_, _) => { if (!syncing) SelectFrame(list.SelectedIndex); };

        dimensions = center.Add(LabelFor("", 185, 33, true), 10, 0);
        scaleLabel = center.Add(LabelFor("—", 69, 33, false, Dull), 0, 0);
        scaleLabel.TextAlign = ContentAlignment.MiddleRight;
        lines = center.Add(Toggle("Grade", 67, true), 0, 5); light = center.Add(Toggle("Fundo claro", 98), 0, 5);
        var fitView = center.Add(Command("Encaixar", 72, () => canvas.Fit(), "Mostrar a folha inteira"), 0, 4);
        var actual = center.Add(Command("1:1", 41, () => canvas.Fit(true), "Mostrar pixels no tamanho original"), 0, 4);
        center.Add(canvas, 0, 33);
        detail = center.Add(LabelFor("", 400, 32, false, Dull), 11, 0);
        lines.CheckedChanged += (_, _) => { canvas.Lines = lines.Checked; canvas.Invalidate(); };
        light.CheckedChanged += (_, _) => { canvas.Light = light.Checked; canvas.Invalidate(); };
        canvas.SelectFrame += SelectFrame;
        canvas.MoveFrame += index => Edit(() => document.Move(index));
        canvas.ScaleChanged += text => scaleLabel.Text = text;
        canvas.Hover += index => ShowDetail(index);

        right.Add(optionsBar, 0, 0); optionsBar.Add(LabelFor("Configuração da folha", 210, 33, true), 11, 0);
        void AddOption(string title, Control field, int y)
        {
            right.Add(LabelFor(title, 101, 23), 10, y);
            field.AccessibleName = title;
            right.Add(field, 111, y);
        }
        string initialName = "Atlas";
        for (int n = 2; project.Objects("assets").Any(x => x.S("name").Equals(initialName + ".png", StringComparison.OrdinalIgnoreCase)); n++)
            initialName = "Atlas " + n;
        name = Field(initialName, 151); name.MaxLength = 256;
        AddOption("Nome", name, 43);
        AddOption("Colunas", columns = new("Colunas", 512, 0, 151, true), 72);
        AddOption("Largura (px)", width = new("Largura", 16384, 0, 151, true), 101);
        AddOption("Altura (px)", height = new("Altura", 16384, 0, 151, true), 130);
        AddOption("Margem (px)", border = new("Margem", 8191, 0, 151), 159);
        Tips.SetToolTip(border, "Espaço transparente em cada lado, dentro da célula.");
        fit.Items.AddRange(["Tamanho original", "Ajustar", "Esticar"]); fit.SelectedIndex = 0;
        anchor.Items.AddRange(["Centro", "Base", "Topo"]); anchor.SelectedIndex = 0;
        AddOption("Escala", fit, 188); AddOption("Alinhamento", anchor, 217);
        summary = right.Add(LabelFor("", RightWidth - 20, 29, false, Dull), 10, 244);
        right.Add(previewBar, 0, 277);
        previewBar.Add(LabelFor("Animação", 132, 31, true), 11, 0);
        frameCount = previewBar.Add(LabelFor("", 123, 31, false, FocusColor), RightWidth - 133, 0);
        frameCount.TextAlign = ContentAlignment.MiddleRight;
        right.Add(preview, 0, 308);
        previous = right.Add(Transport("Quadro anterior", () => Step(-1)), 11, 0);
        play = right.Add(Transport("Reproduzir ou pausar", TogglePlay, true), 48, 0);
        next = right.Add(Transport("Próximo quadro", () => Step(1)), 85, 0);
        var jump = right.Add(LabelFor("Quadro", 59, 25), 131, 0);
        position = right.Add(new AtlasNumber("Quadro da prévia", 0, 0, 74), 188, 0);
        var rate = right.Add(LabelFor("Quadros/s", 99, 25), 11, 0);
        fps = right.Add(new AtlasNumber("Quadros por segundo", 120, 12, 151), 111, 0);
        fps.DecimalPlaces = 1;
        loop = right.Add(Toggle("Repetir", 98, true), 11, 0);
        ping = right.Add(Toggle("Ida e volta", 135), 111, 0);
        createSprite = right.Add(Toggle("Criar sprite na cena", 245), 11, 0);
        Tips.SetToolTip(createSprite, "Insere um novo objeto com a grade, a proporção e a animação desta folha.");
        hint = footer.Add(LabelFor("", 500, 39), 10, 5);
        export = footer.Add(Command("Salvar PNG…", 119, SaveFile, "Exporta apenas o PNG para uma pasta."), 0, 12);
        cancel = footer.Add(Command("Cancelar", 92, () => DialogResult = DialogResult.Cancel), 0, 12); CancelButton = cancel;
        accept = footer.Add(Command("Criar recurso", 164, () => _ = Confirm(), "Adiciona a folha ao projeto em uma única alteração.", true), 0, 12);
        foreach (var input in new[] { columns, width, height, border }) input.ValueChanged += (_, _) => RefreshGrid();
        fit.SelectedIndexChanged += (_, _) => RefreshGrid(); anchor.SelectedIndexChanged += (_, _) => RefreshGrid();
        loop.CheckedChanged += (_, _) => RefreshGrid(true); ping.CheckedChanged += (_, _) => RefreshGrid(true);
        fps.ValueChanged += (_, _) => RefreshGrid(true);
        position.ValueChanged += (_, _) => { if (!syncing) SelectFrame((int)position.Value); };
        createSprite.CheckedChanged += (_, _) => accept.Text = createSprite.Checked ? "Criar recurso e sprite" : "Criar recurso";
        timer.Tick += (_, _) => Tick();
        FormClosing += (_, e) => { if (validating) e.Cancel = true; };

        void Arrange()
        {
            int w = ClientSize.Width, h = ClientSize.Height - BottomHeight - 1;
            left.SetBounds(0, 0, LeftWidth, h);
            right.SetBounds(w - RightWidth, 0, RightWidth, h);
            center.SetBounds(LeftWidth + 1, 0, w - LeftWidth - RightWidth - 2, h);
            footer.SetBounds(0, h + 1, w, BottomHeight);
            top.Size = new(LeftWidth, 33); optionsBar.Size = new(RightWidth, 33); previewBar.Size = new(RightWidth, 31);
            list.Size = new(LeftWidth, Math.Max(1, h - 146));
            foreach (var c in new[] { up, down, duplicate, remove }) c.Top = h - 62;
            foreach (var c in new[] { order, reverse, clear, undo, redo }) c.Top = h - 32;
            int mid = center.Width;
            actual.Left = mid - 48; fitView.Left = mid - 124; light.Left = mid - 229; lines.Left = mid - 299;
            scaleLabel.Left = mid - 380; dimensions.Width = Math.Max(1, scaleLabel.Left - 15);
            dimensions.Visible = dimensions.Width >= 107;
            canvas.Size = new(mid, Math.Max(1, h - 65));
            detail.SetBounds(9, h - 32, mid - 18, 32);
            preview.Size = new(RightWidth, Math.Max(1, h - 458));
            previous.Top = play.Top = next.Top = jump.Top = h - 141; position.Top = h - 140;
            rate.Top = h - 107; fps.Top = h - 106;
            loop.Top = ping.Top = h - 77;
            createSprite.Top = h - 38;
            accept.Left = w - 176; cancel.Left = w - 276; export.Left = w - 409; hint.Width = export.Left - 20;
        }
        Resize += (_, _) => Arrange();
        Arrange(); RefreshList();
    }

    protected override void OnLoad(EventArgs e)
    {
        if (Owner != null)
        {
            var area = Screen.FromControl(Owner).WorkingArea;
            int width = Math.Max(MinimumSize.Width, Math.Min(Width, area.Width - 12));
            int height = Math.Max(MinimumSize.Height, Math.Min(Height, area.Height - 12));
            int x = Math.Clamp(Owner.Left + (Owner.Width - width) / 2, area.Left, Math.Max(area.Left, area.Right - width));
            int y = Math.Clamp(Owner.Top + (Owner.Height - height) / 2, area.Top, Math.Max(area.Top, area.Bottom - height));
            Bounds = new(x, y, width, height);
        }
        base.OnLoad(e);
    }

    static void DrawHistory(Graphics g, bool forward, bool enabled)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (forward) { g.TranslateTransform(25, 0); g.ScaleTransform(-1, 1); }
        using var pen = new Pen(enabled ? TextColor : Color.Gray, 1.6f);
        g.DrawArc(pen, 6, 7, 13, 12, 204, 236);
        g.DrawLines(pen, new Point[] { new(6, 5), new(6, 11), new(12, 11) });
    }
    void PickFiles()
    {
        using var pick = new OpenFileDialog { Title = "Escolha os quadros da sequência", Filter = "Imagens PNG|*.png", Multiselect = true, RestoreDirectory = true };
        if (pick.ShowDialog(this) == DialogResult.OK) Edit(() => document.AddFiles(pick.FileNames));
    }
    void PickTextures()
    {
        using var pick = new AtlasPicker(project);
        if (pick.ShowDialog(this) != DialogResult.OK) return;
        Edit(() => document.AddTextures(pick.Selection));
    }
    void SaveFile()
    {
        if (grid == null || validating) return;
        try
        {
            using var save = new SaveFileDialog { FileName = AtlasPlan.FileName(name.Text), Filter = "Imagem PNG|*.png", DefaultExt = "png", AddExtension = true, OverwritePrompt = true, RestoreDirectory = true };
            if (save.ShowDialog(this) != DialogResult.OK) return;
            grid.Save(save.FileName, true);
            Message($"PNG salvo em {save.FileName}");
        }
        catch (Exception ex) { Message(ex.Message, true); }
    }
    void Message(string text, bool error = false)
    {
        hint.Text = text; hint.ForeColor = error ? Hex("#ffbb89") : Dull;
        Tips.SetToolTip(hint, text);
    }
    internal async Task<AtlasPlan> Prepare(string? runtimeDir = null)
    {
        if (grid == null) throw new InvalidDataException("A grade não é válida.");
        var draft = new AtlasPlan(project, scene, catalog, grid, name.Text, createSprite.Checked);
        using var session = new NativeSession(runtimeDir) { Muted = true };
        await session.ValidateAsync(draft.Project);
        return draft;
    }
    async Task Confirm()
    {
        if (grid == null || validating) return;
        Stop();
        validating = true; UseWaitCursor = true; Enabled = false;
        Message("Validando a nova folha e o projeto…");
        try { Plan = await Prepare(); }
        catch (Exception ex) { Message(ex.Message, true); }
        finally { Enabled = true; UseWaitCursor = false; validating = false; }
        if (Plan != null) DialogResult = DialogResult.OK;
    }

    void Edit(Action edit)
    {
        if (validating) return;
        try
        {
            Stop();
            edit();
            RefreshList();
        }
        catch (Exception ex) { Message(ex.Message, true); }
    }
    void RefreshList()
    {
        syncing = true;
        list.BeginUpdate();
        try
        {
            list.Items.Clear();
            list.Items.AddRange(document.Frames.Cast<object>().ToArray());
            list.SelectedIndex = document.Selected;
        }
        finally { list.EndUpdate(); syncing = false; }
        int count = document.Frames.Count;
        quantity.Text = count == 1 ? "1 quadro" : $"{count} quadros";
        undo.Enabled = document.CanUndo; redo.Enabled = document.CanRedo;
        clear.Enabled = remove.Enabled = count > 0;
        order.Enabled = reverse.Enabled = count > 1;
        duplicate.Enabled = count is > 0 and < AtlasDocument.MaxFrames;
        RefreshGrid();
    }
    AtlasOptions Settings() => new((int)columns.Value, (int)width.Value, (int)height.Value, (int)border.Value,
        (AtlasFit)fit.SelectedIndex, (AtlasAnchor)anchor.SelectedIndex, (double)fps.Value, loop.Checked, ping.Checked);

    void RefreshGrid(bool playbackOnly = false)
    {
        if (syncing) return;
        Stop();
        anchor.Enabled = fit.SelectedIndex != (int)AtlasFit.Stretch;
        try
        {
            if (playbackOnly && grid != null) grid.Playback((double)fps.Value, loop.Checked, ping.Checked);
            else
            {
                grid?.Dispose(); grid = null;
                grid = new AtlasGrid(document.Frames, Settings());
                _ = grid.Pixels;
            }
            mesh = grid.Layout.Apply(new JsonObject());
            dimensions.Text = $"{grid.Size.Width} × {grid.Size.Height} px";
            summary.Text = $"{grid.Layout.Columns} × {grid.Layout.Rows} células   ·   {grid.Cell.Width} × {grid.Cell.Height} px cada";
            int unused = grid.Layout.Count - grid.Frames.Count;
            Message(unused == 0 ? "Salvar PNG exporta a imagem. Criar recurso incorpora a folha ao projeto." :
                (unused == 1 ? "Uma célula vazia" : $"{unused} células vazias") + " no fim da grade. A animação usa apenas os quadros preenchidos.");
        }
        catch (Exception ex)
        {
            grid?.Dispose(); grid = null;
            dimensions.Text = "Folha"; summary.Text = "Use 0 para o tamanho automático.";
            Message(ex.Message, document.Frames.Count > 0);
        }
        canvas.Set(grid, grid?.Pixels, document.Selected);
        bool ready = grid != null;
        accept.Enabled = export.Enabled = ready;
        play.Enabled = grid?.Layout.Moves == true;
        position.Enabled = next.Enabled = previous.Enabled = ready && document.Frames.Count > 1;
        syncing = true;
        try { position.Maximum = Math.Max(0, document.Frames.Count - 1); }
        finally { syncing = false; }
        SelectFrame(document.Selected);
        ShowDetail(-1);
    }

    void ShowDetail(int i)
    {
        if (i < 0 || grid == null || i >= document.Frames.Count)
        {
            detail.Text = grid == null ? "Adicione quadros para visualizar a folha." :
                "Arraste para ordenar   ·   Roda para zoom   ·   Botão central para mover";
            return;
        }
        var box = grid.Destination(i);
        detail.Text = $"{i:00}   {document.Frames[i].Name}     ·     X {box.X}   Y {box.Y}     ·     {box.Width} × {box.Height} px";
    }
    void SelectFrame(int index)
    {
        Stop();
        document.Selected = index;
        int selected = document.Selected;
        syncing = true;
        try { list.SelectedIndex = selected; }
        finally { syncing = false; }
        up.Enabled = selected > 0;
        down.Enabled = selected >= 0 && selected + 1 < document.Frames.Count;
        canvas.SelectIndex(selected);
        elapsed = grid?.Layout.Moves == true ? Math.Max(0, selected) / grid.Layout.Fps : 0;
        ShowFrame(Math.Max(0, selected));
    }
    void ShowFrame(int index)
    {
        frame = index;
        syncing = true;
        try { position.Value = index; }
        finally { syncing = false; }
        frameCount.Text = grid == null ? "" : $"{frame:00}  /  {grid.Layout.End:00}";
        preview.Set(grid?.Pixels, grid?.Layout ?? SpriteLayout.From(null), frame);
    }
    void Stop()
    {
        elapsed += clock.Elapsed.TotalSeconds;
        timer.Stop(); clock.Reset();
        play.Tag = false; play.BackColor = Hex("#4b4b4b"); play.Invalidate();
    }
    void Step(int delta)
    {
        if (grid == null) return;
        int count = grid.Frames.Count;
        SelectFrame((frame + delta + count) % count);
    }
    void TogglePlay()
    {
        if (grid == null || !grid.Layout.Moves) return;
        if (timer.Enabled) { Stop(); return; }
        var layout = grid.Layout;
        if (!layout.Loop && elapsed * layout.Fps >= layout.LastStep) elapsed = 0;
        play.Tag = true; play.BackColor = SelectedColor; play.Invalidate();
        clock.Restart(); timer.Start(); Tick();
    }
    void Tick()
    {
        if (timer.Enabled) PreviewTime(elapsed + clock.Elapsed.TotalSeconds);
    }
    void PreviewTime(double time)
    {
        if (grid == null) return;
        int current = grid.Layout.Frame(mesh, time);
        if (current != frame) ShowFrame(current);
        if (!grid.Layout.Loop && time * grid.Layout.Fps >= grid.Layout.LastStep) Stop();
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (validating) return true;
        if (keyData == (Keys.Alt | Keys.Up)) { up.PerformClick(); return true; }
        if (keyData == (Keys.Alt | Keys.Down)) { down.PerformClick(); return true; }
        if (name.ContainsFocus || right.Controls.OfType<AtlasNumber>().Any(x => x.ContainsFocus)) return base.ProcessCmdKey(ref msg, keyData);
        switch (keyData)
        {
            case Keys.Control | Keys.Z: undo.PerformClick(); return true;
            case Keys.Control | Keys.Y: redo.PerformClick(); return true;
            case Keys.Control | Keys.D: duplicate.PerformClick(); return true;
            case Keys.Delete: remove.PerformClick(); return true;
            case Keys.Space when canvas.ContainsFocus || list.ContainsFocus: TogglePlay(); return true;
            default: return base.ProcessCmdKey(ref msg, keyData);
        }
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Dispose(); grid?.Dispose(); document.Dispose();
        }
        base.Dispose(disposing);
    }
}
