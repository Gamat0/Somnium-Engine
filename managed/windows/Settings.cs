// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    void OpenSettings(string? category = null)
    {
        if (!CanEdit) return;
        using var dialog = new SettingsDialog(project, scene.S("id"));
        if (category != null) dialog.SelectCategory(category);
        if (dialog.ShowDialog(this) != DialogResult.OK || dialog.Result is not JsonObject valid) return;
        string sceneId = scene.S("id");
        Remember();
        project = valid;
        SelectScene(sceneId, selected);
        Fit();
        Log("Configurações aplicadas. Ctrl + Z desfaz a alteração.");
    }
}

internal sealed partial class SettingsDialog : Form
{
    sealed record Category(string Id, string Label, string Icon, string Terms)
    {
        public override string ToString() => Label;
    }
    static readonly Category[] categories =
    [
        new("general", "Geral", "project", "identificação nome autor versão objetivo modelo cena inicial"),
        new("resolution", "Resolução", "layout", "tamanho proporção tela largura altura pixels orientação"),
        new("graphics", "Gráficos", "sun", "cena sombras câmera fundo céu ambiente luz intensidade névoa cor"),
        new("audio", "Áudio", "sound", "som volume recursos alto-falante música"),
        new("physics", "Física", "collider", "cena gravidade aceleração colisão corpos velocidade limite translação 2D"),
        new("input", "Entradas", "game", "mapeamento teclas teclado mouse controle comandos ações"),
        new("axes", "Eixos de entrada", "settings", "input manager axes axis GetAxis GetAxisRaw teclado mouse controle joystick gravidade sensibilidade zona morta"),
        new("localization", "Localização", "book", "texto traduções idiomas língua chaves tradução tabela")
    ];
    readonly SettingsModel data;
    readonly Surface side = new() { BackColor = Chrome.Field }, head = new() { BackColor = Chrome.Row },
        page = new() { BackColor = Chrome.Body, AutoScroll = true }, bottom = new() { BackColor = Chrome.Field };
    readonly TextBox filter = Box("", 142, 100);
    readonly Label heading = Caption("", 280, 38, Chrome.Light, 15, true);
    readonly Label status = Caption("", 200, 30, Chrome.Text, 12.5f);
    readonly ListBox nav = new()
    {
        BorderStyle = BorderStyle.None,
        ForeColor = Chrome.Text,
        BackColor = Chrome.Field,
        DrawMode = DrawMode.OwnerDrawFixed,
        IntegralHeight = false,
        ItemHeight = 27,
        TabStop = true
    };
    readonly ComboBox scenes = Choice(310);
    readonly Button apply, cancel;
    bool validating, switching;
    string active = "";
    string? listening;
    DataGridView? translations;
    NativeSession? validation;
    JsonObject Project => data.Draft;
    JsonObject Scene => data.Scene;
    int PageWidth => Math.Max(652, page.ClientSize.Width - 22);
    internal JsonObject? Result { get; private set; }
    internal SettingsModel Model => data;

    public SettingsDialog(JsonObject source, string sceneId)
    {
        data = new SettingsModel(source, sceneId);
        Text = "Somnium   /   Configurações do projeto";
        BackColor = Chrome.Black; ForeColor = Chrome.Text; Font = Face(12.5f);
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.None;
        MinimumSize = new Size(918, 556);
        ClientSize = new Size(1050, 663);
        KeyPreview = true;
        Controls.AddRange([side, head, page, bottom]);
        side.Paint += (_, e) => Symbols.Draw(e.Graphics, "search", 11, 16, 16, Chrome.Text);
        side.Add(filter, 33, 12);
        filter.PlaceholderText = "Buscar configurações";
        side.Add(nav, 0, 46);
        filter.TextChanged += (_, _) => Filter();
        filter.KeyDown += (_, e) =>
        {
            if (e.KeyCode is Keys.Enter or Keys.Down) { nav.Focus(); e.SuppressKeyPress = true; }
        };
        nav.DrawItem += DrawCategory;
        nav.SelectedIndexChanged += (_, _) =>
        {
            if (!switching && nav.SelectedItem is Category item) BuildPage(item);
        };
        head.Add(heading, 17, 2);
        head.Add(scenes, 0, 9);
        foreach (var scene in Project.Objects("scenes")) scenes.Items.Add(SceneTitle(scene));
        scenes.SelectedIndex = Project.A("scenes").IndexOf(Scene);
        scenes.SelectionChangeCommitted += (_, _) =>
        {
            if (scenes.SelectedIndex < 0 || nav.SelectedItem is not Category section) return;
            data.SelectScene(Project.A("scenes")[scenes.SelectedIndex].S("id"));
            BuildPage(section);
        };
        bottom.Add(status, 14, 6);
        apply = bottom.Add(Command("Aplicar", 105, async () => await Submit(), true), 0, 8);
        cancel = bottom.Add(Command("Cancelar", 94, Close), 0, 8);
        status.Click += (_, _) =>
        {
            if (status.ForeColor == Chrome.Error)
                MessageBox.Show(this, status.Text, "Configurações", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        };
        Resize += (_, _) => Arrange();
        FormClosing += BeforeClose;
        Arrange();
        Filter();
    }

    static string SceneTitle(JsonObject scene) => scene.S("name") + "    ·    " + scene.S("mode");

    void Arrange()
    {
        int w = ClientSize.Width, h = ClientSize.Height;
        side.SetBounds(0, 0, 187, h - 44);
        nav.Size = new Size(187, Math.Max(40, side.Height - 47));
        head.SetBounds(188, 0, w - 188, 42);
        heading.Width = Math.Max(100, head.Width - 362);
        scenes.Left = head.Width - scenes.Width - 16;
        page.SetBounds(188, 43, w - 188, h - 87);
        bottom.SetBounds(0, h - 43, w, 43);
        apply.Left = w - apply.Width - 13;
        cancel.Left = apply.Left - cancel.Width - 6;
        status.Width = cancel.Left - 30;
    }

    void DrawCategory(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= nav.Items.Count || nav.Items[e.Index] is not Category item) return;
        bool active = e.State.HasFlag(DrawItemState.Selected);
        using var brush = new SolidBrush(active ? Chrome.Blue : Chrome.Field);
        e.Graphics.FillRectangle(brush, e.Bounds);
        Color ink = active ? Color.White : Chrome.Text;
        Symbols.Draw(e.Graphics, item.Icon, 12, e.Bounds.Y + 5, 16, ink);
        PaintText(e.Graphics, item.Label, new Rectangle(36, e.Bounds.Y, nav.Width - 39, 27), 12.5f, ink, active);
    }

    void Filter()
    {
        string term = filter.Text.Trim();
        var compare = CultureInfo.CurrentCulture.CompareInfo;
        switching = true;
        nav.BeginUpdate();
        nav.Items.Clear();
        foreach (var section in categories)
            if (compare.IndexOf(section.Label + " " + section.Terms, term,
                    CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0)
                nav.Items.Add(section);
        int index = nav.Items.Cast<Category>().ToList().FindIndex(s => s.Id == active);
        nav.SelectedIndex = nav.Items.Count == 0 ? -1 : Math.Max(0, index);
        nav.EndUpdate();
        switching = false;
        if (nav.SelectedItem is Category item)
        {
            if (item.Id != active) BuildPage(item);
            else Note();
        }
        else Note("Nenhuma categoria corresponde à busca.", true);
    }

    internal void SelectCategory(string key)
    {
        filter.Clear();
        nav.SelectedIndex = nav.Items.IndexOf(categories.Single(c => c.Id == key));
    }

    void BuildPage(Category item)
    {
        FinishCell();
        translations = null;
        listening = null;
        page.SuspendLayout();
        try
        {
            page.AutoScrollPosition = Point.Empty;
            Empty(page);
            active = item.Id;
            heading.Text = item.Label;
            scenes.Visible = item.Id is "graphics" or "physics";
            Note();
            switch (item.Id)
            {
                case "general": General(); break;
                case "resolution": Resolution(); break;
                case "graphics": GraphicsPage(); break;
                case "audio": Audio(); break;
                case "physics": Physics(); break;
                case "input": Inputs(); break;
                case "axes": AxisPage(); break;
                case "localization": Localization(); break;
            }
        }
        finally { page.ResumeLayout(true); }
    }

    void Note(string text = "Ctrl + Enter aplica ao projeto. Salve o projeto para gravar em disco.", bool error = false)
    {
        status.Text = text;
        status.ForeColor = error ? Chrome.Error : Chrome.Text;
        status.Cursor = error ? Cursors.Hand : Cursors.Default;
        Tips.SetToolTip(status, text);
    }

    void BeforeClose(object? sender, FormClosingEventArgs e)
    {
        if (Result != null) return;
        if (validating) { e.Cancel = true; return; }
        FinishCell();
        if (data.Changed && MessageBox.Show(this, "Descartar as alterações das configurações?",
            "Somnium", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            e.Cancel = true;
    }

    async Task Submit()
    {
        if (validating) return;
        if (!ValidateChildren(ValidationConstraints.Enabled | ValidationConstraints.Visible)) return;
        FinishCell();
        listening = null;
        if (!data.Changed) { DialogResult = DialogResult.Cancel; return; }
        if (string.IsNullOrWhiteSpace(Project.S("name")))
        {
            SelectCategory("general");
            Note("Dê um nome ao projeto.", true);
            return;
        }
        if (data.InputError() is { } invalid)
        {
            SelectCategory("input");
            RevealInput(invalid.Row);
            Note(invalid.Error, true);
            return;
        }
        if (data.AxisError() is { } axisIssue)
        {
            ShowAxis(axisIssue.Row, true);
            Note(axisIssue.Error, true);
            return;
        }
        if (data.TranslationError() is { } problem)
        {
            SelectCategory("localization");
            RevealKey(problem.Row);
            Note(problem.Error, true);
            return;
        }
        validating = true;
        side.Enabled = page.Enabled = head.Enabled = apply.Enabled = cancel.Enabled = false;
        UseWaitCursor = true;
        Note("Conferindo as configurações…");
        try
        {
            using var worker = validation = new NativeSession();
            var accepted = await data.Validate(worker);
            if (IsDisposed || Disposing) return;
            Result = accepted;
            DialogResult = DialogResult.OK;
        }
        catch (Exception ex) { if (!IsDisposed) Note(ex.Message, true); }
        finally
        {
            validation = null;
            validating = false;
            if (!IsDisposed)
            {
                side.Enabled = page.Enabled = head.Enabled = apply.Enabled = cancel.Enabled = true;
                UseWaitCursor = false;
            }
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) validation?.Dispose();
        base.Dispose(disposing);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (validating) return true;
        var code = keyData & Keys.KeyCode;
        if (listening != null)
        {
            CaptureBinding(code);
            return true;
        }
        if (keyData == (Keys.Control | Keys.Enter)) { _ = Submit(); return true; }
        if (keyData == (Keys.Control | Keys.F)) { filter.Focus(); filter.SelectAll(); return true; }
        if (keyData == Keys.Escape && translations?.IsCurrentCellInEditMode != true)
        {
            if (filter.Focused && filter.TextLength > 0) filter.Clear();
            else Close();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
