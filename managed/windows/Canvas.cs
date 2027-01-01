// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    void OpenCanvas()
    {
        if (busy || game != null || player || covers) return;
        try
        {
            using var editor = new CanvasEditor(project, scene, Catalog, selected, warp);
            if (editor.ShowDialog(this) != DialogResult.OK || !editor.Document.Changed) return;
            Change(() =>
            {
                editor.Document.Commit(scene);
                SetSelectionOnly(editor.Document.Current);
            });
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or InvalidOperationException or FormatException)
        {
            MessageBox.Show(this, ex.Message, "Somnium", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}

internal sealed partial class CanvasEditor : Form
{
    public CanvasDocument Document { get; }
    internal readonly CanvasSurface Surface;
    static readonly Color Body = Hex("#383838"), Bar = Hex("#444444"), InputColor = Hex("#262626"),
        Normal = Hex("#505050"), Chosen = Hex("#40668c"), Fore = Hex("#e0e0e0");
    static readonly string[] Types = ["label", "button", "bar", "image"];
    static readonly string[] Titles = ["Texto", "Botão", "Barra", "Imagem"];
    readonly Panel inspector = new() { BackColor = Body, AutoScroll = true };
    readonly Label status;
    readonly ListBox layers;
    readonly Button undo, redo, grid, snap, guides, sceneButton, preview, duplicate, remove, apply;
    readonly List<Button> createButtons = [], orderButtons = [], arrangeButtons = [];
    bool updating;

    public CanvasEditor(JsonObject project, JsonObject scene, JsonObject catalog, string selected, bool warp)
    {
        Document = new(project, scene, catalog, selected);
        Text = "Canvas   •   " + scene.S("name") + "   •   Somnium";
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        ShowInTaskbar = false;
        BackColor = Hex("#252525");
        ForeColor = Fore;
        Font = Face(13);
        AutoScaleMode = AutoScaleMode.None;
        MinimumSize = new Size(918, 610);
        var screen = Screen.FromPoint(Cursor.Position).WorkingArea;
        ClientSize = new(Math.Min(1280, screen.Width - 60), Math.Min(786, screen.Height - 64));
        int width = ClientSize.Width, height = ClientSize.Height;
        Surface = this.Add(new CanvasSurface(Document, project) { Size = new(width - 457, height - 89) }, 187, 42);
        Surface.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right | AnchorStyles.Bottom;

        var header = this.Add(new Panel { BackColor = Bar, Size = new(width, 41) }, 0, 0);
        header.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        header.Add(Caption("Canvas", 76, 41, Fore, 15, true), 14, 0);
        undo = Command(header, "Desfazer", 88, 7, 80, () => History(false), "Ctrl + Z");
        redo = Command(header, "Refazer", 171, 7, 77, () => History(true), "Ctrl + Y");
        grid = Command(header, "Grade", 262, 7, 62, () => { Surface.Grid = !Surface.Grid; UpdateButtons(); }, "G");
        snap = Command(header, "Encaixe", 327, 7, 71, () => { Document.Snap = !Document.Snap; UpdateButtons(); }, "S");
        var steps = header.Add(Combo(70, ["4 px", "8 px", "16 px", "32 px", "64 px"]), 401, 9);
        steps.SelectedIndex = 1;
        steps.SelectedIndexChanged += (_, _) => { Document.Step = 4 << steps.SelectedIndex; Surface.Invalidate(); };
        guides = Command(header, "Guias", 474, 7, 64, () => { Document.Guides = !Document.Guides; UpdateButtons(); });
        sceneButton = Command(header, "Cena", 552, 7, 60, ToggleScene, "Mostrar ou ocultar o fundo da câmera do jogo");
        preview = Command(header, "Prévia", 615, 7, 70, TogglePreview, "Espaço");
        Command(header, "Enquadrar", 688, 7, 93, Fit, "F");
        var size = Document.Resolution;
        var dims = header.Add(Caption($"{size.Width} × {size.Height}", 105, 39, Fore, 12), width - 111, 0);
        dims.Anchor = AnchorStyles.Top | AnchorStyles.Right;

        var footer = this.Add(new Panel { BackColor = Body, Size = new(width, 46) }, 0, height - 46);
        footer.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        status = footer.Add(Caption("Roda para zoom    ·    Central para mover    ·    Ctrl para multisseleção", width - 260, 44, Fore, 12), 14, 0);
        status.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        var cancel = Command(footer, "Cancelar", width - 226, 9, 103, () => DialogResult = DialogResult.Cancel);
        cancel.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
        apply = Command(footer, "Aplicar", width - 118, 9, 103, () => DialogResult = DialogResult.OK, "Ctrl + Enter");
        apply.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
        apply.BackColor = Chosen;

        var panel = this.Add(new Panel { Size = new(186, height - 89), BackColor = Body }, 0, 42);
        panel.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Bottom;
        panel.Add(Caption("Adicionar", 163, 28, Fore, 13, true), 11, 4);
        for (int i = 0; i < Types.Length; i++)
        {
            string type = Types[i];
            createButtons.Add(Command(panel, "+  " + Titles[i], 9 + 85 * (i % 2), 34 + 30 * (i / 2), 82,
                () => { Document.Create(type); RefreshAll(); }));
        }
        panel.Add(Caption("Camadas", 162, 28, Fore, 13, true), 11, 98);
        layers = panel.Add(new ListBox
        {
            BackColor = InputColor,
            ForeColor = Fore,
            Font = Face(12),
            BorderStyle = BorderStyle.None,
            Size = new(167, panel.Height - 236),
            ItemHeight = 26,
            DrawMode = DrawMode.OwnerDrawFixed,
            IntegralHeight = false,
            SelectionMode = SelectionMode.MultiExtended,
            AccessibleName = "Camadas em ordem de frente para trás"
        }, 9, 130);
        layers.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Bottom;
        layers.DrawItem += DrawLayer;
        layers.SelectedIndexChanged += (_, _) =>
        {
            if (updating) return;
            Document.Select("");
            foreach (CanvasItem layer in layers.SelectedItems) Document.Select(layer.Id, true);
            RefreshFields();
            UpdateButtons();
        };
        string[] commands = ["Trazer", "Enviar", "Topo", "Fundo"];
        for (int i = 0; i < commands.Length; i++)
        {
            int direction = i % 2 == 0 ? 1 : -1;
            bool end = i >= 2;
            var b = Command(panel, commands[i], 9 + 85 * (i % 2), panel.Height - 98 + 30 * (i / 2), 82,
                () => { Document.Order(direction, end); RefreshAll(); });
            b.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            orderButtons.Add(b);
        }
        duplicate = Command(panel, "Duplicar", 9, panel.Height - 38, 82, CopyWidget, "Ctrl + D");
        remove = Command(panel, "Tirar UI", 94, panel.Height - 38, 82, RemoveWidget,
            "Remover apenas o componente de interface. O objeto existente permanece na cena.");
        duplicate.Anchor = remove.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;

        Surface.Edited += full => { if (full) RefreshAll(); else { RefreshFields(); UpdateButtons(); } };
        Surface.Status += text => status.Text = text;
        this.Add(inspector, width - 269, 42);
        inspector.Size = new(269, height - 89);
        inspector.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right;
        BuildInspector(project);
        RefreshAll();
        Shown += (_, _) =>
        {
            try { Surface.CaptureScene(scene, warp); }
            catch (Exception e) when (e is GraphicsException or InvalidDataException or DllNotFoundException)
            {
                Surface.SceneVisible = false;
                sceneButton.Enabled = false;
                status.Text = "Fundo indisponível   •   " + e.Message;
                UpdateButtons();
            }
            Surface.Focus();
        };
    }

    static Button Command(Control parent, string label, int x, int y, int w, Action run, string? tip = null)
    {
        var button = parent.Add(Btn(label, w, run, false, tip), x, y);
        button.Height = 27;
        button.Font = Face(12);
        button.ForeColor = Fore;
        button.BackColor = Normal;
        button.FlatAppearance.MouseOverBackColor = Hex("#656565");
        button.Paint += (_, e) =>
        {
            if (button.Enabled) return;
            e.Graphics.Clear(Bar);
            PaintText(e.Graphics, button.Text, button.ClientRectangle, 12, Hex("#a2a2a2"), false,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };
        return button;
    }

    void DrawLayer(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= layers.Items.Count || layers.Items[e.Index] is not CanvasItem layer) return;
        bool selected = Document.Selection.Contains(layer.Id);
        using var brush = new SolidBrush(selected ? Chosen : InputColor);
        e.Graphics.FillRectangle(brush, e.Bounds);
        string icon = layer.Data.S("type") switch { "label" => "T", "button" => "▣", "image" => "◩", _ => "▬" };
        PaintText(e.Graphics, icon, new(e.Bounds.X + 7, e.Bounds.Y, 18, e.Bounds.Height), 13, Hex("#9acaf2"), true);
        PaintText(e.Graphics, layer.Name, new(e.Bounds.X + 26, e.Bounds.Y, e.Bounds.Width - 30, e.Bounds.Height),
            12, layer.Locked || !layer.Active ? Hex("#b2a78c") : Fore);
    }

    void RefreshAll()
    {
        updating = true;
        layers.BeginUpdate();
        int first = layers.TopIndex;
        layers.Items.Clear();
        foreach (var item in Document.Items.AsEnumerable().Reverse())
        {
            int i = layers.Items.Add(item);
            if (Document.Selection.Contains(item.Id)) layers.SetSelected(i, true);
        }
        int active = Document.Active == null ? -1 : layers.Items.IndexOf(Document.Active);
        if (first >= 0 && first < layers.Items.Count) layers.TopIndex = first;
        if (active >= 0 && (active < first || active >= first + layers.Height / layers.ItemHeight)) layers.TopIndex = active;
        layers.EndUpdate();
        updating = false;
        RefreshFields();
        UpdateButtons();
    }

    void UpdateButtons()
    {
        undo.Enabled = Document.CanUndo;
        redo.Enabled = Document.CanRedo;
        duplicate.Enabled = Document.Active != null && Document.CanAdd;
        remove.Enabled = Document.Editable.Any();
        foreach (var button in createButtons) button.Enabled = Document.CanAdd;
        foreach (var button in orderButtons) button.Enabled = Document.Active is { Locked: false } && Document.Selection.Count == 1;
        int editable = Document.Editable.Count();
        for (int i = 0; i < arrangeButtons.Count; i++) arrangeButtons[i].Enabled = editable >= (i < 6 ? 1 : 3);
        apply.Enabled = Document.Changed && !Document.InGesture;
        grid.BackColor = Surface.Grid ? Chosen : Normal;
        snap.BackColor = Document.Snap ? Chosen : Normal;
        guides.BackColor = Document.Guides ? Chosen : Normal;
        sceneButton.BackColor = Surface.SceneVisible ? Chosen : Normal;
        preview.BackColor = Surface.Preview ? Chosen : Normal;
        Surface.Invalidate();
        layers.Invalidate();
    }

    void Fit() => Surface.Fit();
    void TogglePreview() { Surface.Preview = !Surface.Preview; UpdateButtons(); }
    void ToggleScene() { Surface.SceneVisible = !Surface.SceneVisible; UpdateButtons(); }
    void History(bool redo) { Document.History(redo); RefreshAll(); }
    void CopyWidget() { Document.Duplicate(); RefreshAll(); }
    void RemoveWidget() { Document.Remove(); RefreshAll(); }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape)
        {
            if (Document.InGesture) Surface.Cancel();
            else if (Surface.Preview) TogglePreview();
            else DialogResult = DialogResult.Cancel;
            return true;
        }
        if (keyData == (Keys.Control | Keys.Enter))
        {
            if (apply.Enabled) DialogResult = DialogResult.OK;
            return true;
        }
        if (Document.InGesture) return base.ProcessCmdKey(ref msg, keyData);
        if (keyData == (Keys.Control | Keys.Z)) { History(false); return true; }
        if (keyData is (Keys.Control | Keys.Y) or (Keys.Control | Keys.Shift | Keys.Z)) { History(true); return true; }
        if (inspector.ContainsFocus) return base.ProcessCmdKey(ref msg, keyData);
        switch (keyData)
        {
            case Keys.F: Fit(); return true;
            case Keys.G: grid.PerformClick(); return true;
            case Keys.S: snap.PerformClick(); return true;
            case Keys.Space: TogglePreview(); return true;
            case Keys.Control | Keys.A: Document.SelectAll(); RefreshAll(); return true;
            case Keys.Control | Keys.D: CopyWidget(); return true;
            case Keys.Delete: RemoveWidget(); return true;
            case Keys.PageUp: Document.Order(1, false); RefreshAll(); return true;
            case Keys.PageDown: Document.Order(-1, false); RefreshAll(); return true;
        }
        int d = keyData.HasFlag(Keys.Shift) ? 10 : Document.Snap ? Document.Step : 1;
        switch (keyData & Keys.KeyCode)
        {
            case Keys.Up: Document.Nudge(0, -d); break;
            case Keys.Down: Document.Nudge(0, d); break;
            case Keys.Left: Document.Nudge(-d, 0); break;
            case Keys.Right: Document.Nudge(d, 0); break;
            default: return base.ProcessCmdKey(ref msg, keyData);
        }
        RefreshAll();
        return true;
    }
}
