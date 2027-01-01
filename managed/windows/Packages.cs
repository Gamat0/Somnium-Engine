// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    void OpenPackages() => OpenPackagesFrom(null);
    void OpenPackagesFrom(string? file)
    {
        if (!CanEdit) return;
        try
        {
            using var dialog = new PackagesDialog(project, selectedAsset);
            if (file != null) dialog.PreviewArchive(PackageArchive.ReadFile(file));
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            if (dialog.AcceptedProject is JsonObject valid && dialog.Plan is PackagePlan plan)
            {
                Change(() => plan.Apply(valid));
                ShowFolder("root");
                Log($"Pacote importado    {plan.Added} adições    ·    {plan.Entries.Count - plan.Added} itens reutilizados    ·    Ctrl + Z desfaz");
            }
            else if (dialog.SavedPath != null) Log("Pacote criado em " + dialog.SavedPath);
        }
        catch (Exception ex) { Log(ex.Message, true); }
    }
}

internal sealed partial class PackagesDialog : Form
{
    const int Row = 28;
    readonly JsonObject project;
    readonly PackageCatalog local;
    PackageCatalog catalog;
    readonly HashSet<PackageKey> roots = [], included = [];
    readonly List<PackageItem> visible = [];
    readonly Dictionary<string, string> sceneMap = [];
    readonly Surface header = new() { BackColor = Chrome.Field }, toolbar = new() { BackColor = Chrome.Body },
        sidebar = new() { BackColor = Chrome.Body }, footer = new() { BackColor = Chrome.Field };
    readonly DockSurface list = new() { Name = "library" };
    readonly TextBox filter = new()
    {
        Name = "search",
        PlaceholderText = "Buscar itens",
        Font = Face(12.5f),
        BorderStyle = BorderStyle.FixedSingle,
        BackColor = Chrome.Split,
        ForeColor = Chrome.Light
    };
    readonly EditorChoice category = new(137) { Name = "category" };
    readonly Label origin = Caption("", 500, 40, Chrome.Light, 12.5f),
        summary = Caption("", 470, 26, Chrome.Text, 12.5f), notice = Caption("", 475, 35, Chrome.Text, 12),
        title = Caption("", 338, 28, Chrome.Light, 14, true), detail = Caption("", 339, 25, Chrome.Text, 12.5f),
        info = Caption("", 337, 42, Chrome.Text, 12), files = Caption("", 337, 24, Chrome.Light, 12.5f, true);
    readonly TextBox preview = new()
    {
        Name = "preview",
        Multiline = true,
        ReadOnly = true,
        WordWrap = false,
        ScrollBars = ScrollBars.Both,
        MaxLength = 0,
        Font = Face(12.5f, false, "Consolas"),
        BackColor = Chrome.Field,
        ForeColor = Chrome.Light,
        BorderStyle = BorderStyle.None
    };
    readonly Button main, cancel, open, create, mapping;
    PackageSelection? selection;
    PackageItem? current;
    bool working;
    bool Importing => !ReferenceEquals(catalog, local);
    internal PackagePlan? Plan { get; private set; }
    internal JsonObject? AcceptedProject { get; private set; }
    internal string? SavedPath { get; private set; }

    public PackagesDialog(JsonObject destination, string selected)
    {
        project = destination;
        local = catalog = new PackageCatalog(project);
        Text = "Somnium   /   Pacotes de recursos";
        BackColor = Chrome.Black; ForeColor = Chrome.Light; Font = Face(12.5f);
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        AutoScaleMode = AutoScaleMode.None; StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false; KeyPreview = true;
        MinimumSize = new Size(948, 549); ClientSize = new Size(1120, 677);
        Controls.AddRange([header, toolbar, list, sidebar, footer]);
        header.Paint += (_, e) => Symbols.Draw(e.Graphics, "package", 13, 12, 20, Chrome.Light);
        header.Add(Caption("Pacotes de recursos", 158, 41, Chrome.Light, 14, true), 42, 0);
        create = header.Add(Command("Criar pacote", 113, () => LoadCatalog(local, [])), 208, 8);
        open = header.Add(Command("Abrir pacote…", 124, async () => await OpenFile()), 327, 8);
        header.Add(origin, 472, 1);
        origin.TextAlign = ContentAlignment.MiddleRight;
        category.Items.AddRange(["Todos os tipos", "Recursos", "Materiais", "Scripts C#", "Prefabs"]);
        category.SelectedIndex = 0;
        toolbar.Add(category, 11, 9);
        toolbar.Paint += (_, e) => Symbols.Draw(e.Graphics, "search", 157, 13, 16, Chrome.Text);
        toolbar.Add(filter, 178, 10);
        filter.TextChanged += (_, _) => FilterList();
        category.SelectedIndexChanged += (_, _) => FilterList();
        toolbar.Add(summary, 13, 39);
        var all = toolbar.Add(Command("Marcar visíveis", 119, () =>
        {
            foreach (var item in visible) roots.Add(item.Key);
            Recompute();
        }), 0, 8);
        var clear = toolbar.Add(Command("Limpar", 75, () => { roots.Clear(); Recompute(); }), 0, 8);
        toolbar.Resize += (_, _) =>
        {
            clear.Left = toolbar.Width - 87;
            all.Left = clear.Left - all.Width - 5;
            filter.Width = Math.Max(90, all.Left - 190);
        };
        list.Render = DrawList;
        list.Wheel = (delta, _) => list.ScrollBy(delta, visible.Count * Row, list.Height);
        list.Report = ex => Status(ex.Message, true);
        sidebar.Add(files, 14, 7);
        sidebar.Add(title, 14, 38);
        sidebar.Add(detail, 14, 67);
        sidebar.Add(preview, 14, 100);
        sidebar.Add(info, 14, 0);
        mapping = sidebar.Add(Command("Mapear cenas…", 151, MapScenes), 0, 0);
        footer.Add(notice, 13, 5);
        main = footer.Add(Command("Salvar pacote…", 159, async () => await Submit(), true), 0, 9);
        cancel = footer.Add(Command("Fechar", 90, Close), 0, 9);
        notice.Click += (_, _) =>
        {
            if (notice.ForeColor == Chrome.Error)
                MessageBox.Show(this, notice.Text, "Pacotes de recursos", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        };
        foreach (var label in new[] { origin, summary, title, detail, info, notice }) label.UseMnemonic = false;
        FormClosing += (_, e) => { if (working && AcceptedProject == null && SavedPath == null) e.Cancel = true; };
        Resize += (_, _) => Arrange();
        Arrange();
        LoadCatalog(local, local.Items.Keys.Where(k => k.Id == selected));
    }

    static Button Command(string label, int width, Action command, bool primary = false)
    {
        var button = Btn(label, width, command);
        button.Height = 26; button.TabStop = true;
        button.Font = Face(12.5f, primary);
        button.BackColor = primary ? Chrome.Blue : Chrome.Button;
        button.FlatAppearance.MouseOverBackColor = primary ? Chrome.Active : Chrome.Over;
        button.ForeColor = primary ? Color.White : Chrome.Light;
        button.Paint += (_, e) =>
        {
            if (button.Enabled) return;
            e.Graphics.Clear(Chrome.Head);
            TextRenderer.DrawText(e.Graphics, button.Text, button.Font, button.ClientRectangle, Chrome.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        };
        return button;
    }

    void Arrange()
    {
        int w = ClientSize.Width, h = ClientSize.Height, l = w - 367;
        header.SetBounds(0, 0, w, 42);
        origin.Width = w - 485;
        toolbar.SetBounds(0, 43, l, 69);
        summary.Width = l - 24;
        list.SetBounds(0, 113, l, h - 159);
        sidebar.SetBounds(l + 1, 43, 366, h - 89);
        preview.Size = new Size(338, Math.Max(100, sidebar.Height - 166));
        info.Top = sidebar.Height - 56;
        mapping.Location = new Point(201, sidebar.Height - 48);
        footer.SetBounds(0, h - 45, w, 45);
        main.Left = w - main.Width - 13;
        cancel.Left = main.Left - cancel.Width - 7;
        notice.Width = cancel.Left - 27;
    }

    void Status(string text, bool error = false)
    {
        notice.Text = text;
        notice.ForeColor = error ? Chrome.Error : Chrome.Text;
        notice.Cursor = error ? Cursors.Hand : Cursors.Default;
        Tips.SetToolTip(notice, text);
    }

    internal void PreviewArchive(PackageArchive package) => LoadCatalog(package.Catalog, package.Selection.Roots);

    void LoadCatalog(PackageCatalog source, IEnumerable<PackageKey> initial)
    {
        catalog = source;
        roots.Clear();
        roots.UnionWith(initial);
        sceneMap.Clear();
        if (Importing)
            foreach (var pair in PackagePlan.SceneMatches(project, source)) sceneMap[pair.Key] = pair.Value;
        open.BackColor = Importing ? Chrome.Blue : Chrome.Button;
        create.BackColor = Importing ? Chrome.Button : Chrome.Blue;
        main.Text = Importing ? "Validar e importar" : "Salvar pacote…";
        origin.Text = (Importing ? "Origem    " : "Projeto    ") + source.Name +
            (source.Author.Length == 0 ? "" : "    ·    " + source.Author);
        files.Text = Importing ? "Prévia de importação" : "Conteúdo da seleção";
        current = source.Items.Values.FirstOrDefault(i => roots.Contains(i.Key)) ?? source.Items.Values.FirstOrDefault();
        category.SelectedIndex = 0;
        filter.Clear();
        FilterList();
        Recompute();
        Reveal();
    }

    void FilterList()
    {
        visible.Clear();
        int index = category.SelectedIndex;
        string term = filter.Text.Trim();
        foreach (var item in catalog.Items.Values)
        {
            if (index > 0 && item.Key.Kind != PackageCatalog.Kinds[index - 1]) continue;
            if (term.Length != 0 && !item.Name.Contains(term, StringComparison.CurrentCultureIgnoreCase) &&
                !item.Key.Id.Contains(term, StringComparison.OrdinalIgnoreCase)) continue;
            visible.Add(item);
        }
        if (current == null || !visible.Contains(current)) current = visible.FirstOrDefault();
        list.Offset = 0;
        Describe();
        list.Invalidate();
    }

    void Toggle(PackageItem item)
    {
        current = item;
        if (!roots.Remove(item.Key)) roots.Add(item.Key);
        Recompute();
    }

    void Recompute()
    {
        Plan = null;
        selection = null;
        included.Clear();
        mapping.Visible = false;
        main.Enabled = false;
        summary.Text = "Seleção    " + roots.Count;
        try
        {
            selection = catalog.Select(roots);
            included.UnionWith(selection.Items.Select(i => i.Key));
            int n = included.Count;
            summary.Text = $"{n} itens    ·    {selection.Included} dependências automáticas    ·    {selection.ScriptCount} scripts C# ou Lua";
            bool links = selection.Scenes.Length > 0;
            mapping.Visible = links && Importing;
            info.Width = mapping.Visible ? 180 : 336;
            info.Text = links ? selection.Scenes.Length + " cenas referenciadas. As cenas ficam no projeto." :
                "Os arquivos são locais. A prévia e a importação não executam código do pacote.";
            if (n == 0) Status("Marque os arquivos desejados. A seleção inclui dependências detectadas.");
            else if (Importing)
            {
                Plan = new PackagePlan(project, new(catalog, selection), sceneMap);
                main.Enabled = Plan.Added > 0;
                if (Plan.Added == 0) Status("O projeto já contém todos os itens selecionados.");
                else Status($"{Plan.Added} adições    ·    {n - Plan.Added} itens reutilizados    ·    {Plan.Remapped} IDs remapeados");
            }
            else
            {
                main.Enabled = true;
                Status("Revise os itens marcados e as dependências antes de salvar o arquivo .somniumpack.");
            }
        }
        catch (Exception ex) { Status(ex.Message, true); }
        Describe();
        list.Invalidate();
    }

    void Reveal()
    {
        if (current == null) return;
        int at = visible.IndexOf(current) * Row;
        if (at < 0) return;
        if (at < list.Offset) list.Offset = at;
        if (at + Row > list.Offset + list.Height) list.Offset = at + Row - list.Height;
        list.Invalidate();
    }

    void Work(bool busy)
    {
        working = UseWaitCursor = busy;
        header.Enabled = toolbar.Enabled = list.Enabled = sidebar.Enabled = cancel.Enabled = !busy;
        main.Enabled = !busy && selection?.Items.Length > 0 && (!Importing || Plan?.Added > 0);
    }

    async Task OpenFile()
    {
        if (working) return;
        using var picker = new OpenFileDialog
        {
            Filter = "Pacote Somnium|*.somniumpack",
            Title = "Ver o conteúdo de um pacote local"
        };
        if (picker.ShowDialog(this) != DialogResult.OK) return;
        Work(true);
        Status("Conferindo o arquivo do pacote…");
        try
        {
            string path = picker.FileName;
            var package = await Task.Run(() => PackageArchive.ReadFile(path));
            if (!IsDisposed) PreviewArchive(package);
        }
        catch (Exception ex) { if (!IsDisposed) Status(ex.Message, true); }
        finally { if (!IsDisposed) Work(false); }
    }

    async Task Submit()
    {
        if (working || !main.Enabled || selection == null || selection.Items.Length == 0) return;
        var package = new PackageArchive(catalog, selection);
        string? path = null;
        if (!Importing)
        {
            using var picker = new SaveFileDialog
            {
                Filter = "Pacote Somnium|*.somniumpack",
                DefaultExt = "somniumpack",
                AddExtension = true,
                Title = "Criar um pacote novo",
                OverwritePrompt = false,
                FileName = $"Recursos-{DateTime.Now:yyyyMMdd-HHmmss}.somniumpack"
            };
            if (picker.ShowDialog(this) != DialogResult.OK) return;
            path = picker.FileName;
            if (File.Exists(path)) { Status("Escolha um nome novo para preservar o arquivo existente.", true); return; }
        }
        Work(true);
        Status("Validando recursos, referências e scripts sem iniciar o jogo…");
        try
        {
            using var session = new NativeSession { Muted = true };
            if (Importing)
            {
                var plan = Plan ?? throw new InvalidDataException("Confira as dependências do pacote.");
                AcceptedProject = await plan.Verify(session);
            }
            else
            {
                byte[] bytes = await Task.Run(package.Encode);
                await package.ValidateStandalone(session);
                await Task.Run(() => PackageArchive.Save(path!, bytes));
                SavedPath = path;
            }
            if (!IsDisposed) DialogResult = DialogResult.OK;
        }
        catch (Exception ex) { if (!IsDisposed) Status(ex.Message, true); }
        finally { if (!IsDisposed) Work(false); }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (working) return true;
        switch (keyData)
        {
            case Keys.Escape: Close(); return true;
            case Keys.Control | Keys.F: filter.Focus(); filter.SelectAll(); return true;
            case Keys.Control | Keys.Enter: _ = Submit(); return true;
            case Keys.Space when list.Focused && current != null: Toggle(current); return true;
            case Keys.Up or Keys.Down when list.Focused && visible.Count > 0:
                int index = current == null ? 0 : visible.IndexOf(current) + (keyData == Keys.Up ? -1 : 1);
                current = visible[Math.Clamp(index, 0, visible.Count - 1)];
                Describe(); Reveal(); return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
