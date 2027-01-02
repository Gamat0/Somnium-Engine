// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal enum HubPage { Projects, Models, Editors, Learn, Trash, Options, Create }
internal sealed record HubTile(string Key, string File, string Cover, string Title, string Mode, string Detail, string Category);

internal sealed partial class Hub : Surface
{
    readonly HubWindow app;
    HubPreferences Pref => app.Preferences;
    readonly Dictionary<string, Bitmap> images = [];
    readonly List<HubTile> templates = [];
    readonly List<HubTile> lessons = [];
    readonly List<HubTile> personal = [];
    readonly List<HubProject> recents = [];
    readonly List<TrashedProject> trash = [];
    readonly List<(Rectangle area, Action click, string label)> hits = [];
    readonly TextBox search = Input(""), title = Input(""), directory = Input("");
    readonly System.Windows.Forms.Timer noticeTimer = new() { Interval = 7000 };
    (string message, Action run, string text)? notice;
    HubPage page, previous;
    string hover = "", selected = "", projectFilter = "", category = "";
    // null inclui todos os projetos. Uma etiqueta vazia seleciona os que ainda não foram organizados.
    string? projectTag;
    (string name, int count)[] tagCounts = [];
    int untaggedCount;
    bool recoverable, favorites, folder, customTitle, changingTitle, keyboard;
    int scroll, maxScroll, columns = 1, stride, viewport, dragOrigin = -1, initialScroll;
    Rectangle scrollBar;
    HubTile? chosen, duplicate;
    bool revealChosen, revealSelection;
    string[] visibleIds = [];
    static readonly string[] orders = ["Recentes", "Nome A–Z", "Nome Z–A", "Modificados"];
    internal static readonly string[] Filters = ["", "2D", "3D", "Pasta", "Portátil", "Abertos", "Indisponíveis"];
    static readonly string[] categories = ["", "Básicos", "Exemplos", "Estudos", "Meus"];
    internal Hub(HubWindow owner)
    {
        app = owner; Dock = DockStyle.Fill; BackColor = Canvas; ResizeRedraw = TabStop = true;
        SetStyle(ControlStyles.Selectable, true);
        foreach (var key in new[] { "space", "flat", "lookout", "tides", "prism", "archipelago", "stars", "boreal", "orbit", "doors" })
        {
            var t = app.Catalog.Objects("templates").Single(t => t.S("key") == key);
            templates.Add(new(key, DesktopLauncher.TemplatePath(key), Cover(key), t.S("name"), t.S("mode"), t.S("description"),
                key is "space" or "flat" ? "Básicos" : "Exemplos"));
        }
        void Study(string key, string name, string detail) => lessons.Add(new(key, DesktopLauncher.TemplatePath(key), key, name, "3D", detail, "Estudos"));
        Study("forest", "Bosque das Lanternas", "Componha um bosque em 3D e ilumine um caminho com lanternas.");
        Study("hangar", "Hangar do Lume", "Anime o voo de Lume com quadros-chave e transições.");
        Study("observatory", "Observatório e Vagalumes", "Importe uma cena e controle o voo dos vagalumes com C#.");
        Study("duet", "Faróis do Céu", "Conecte dois jogadores em rede para acender os faróis em equipe.");
        Study("impact", "Laboratório de impactos", "Experimente colisão contínua e acompanhe os contatos físicos.");
        Study("torque", "Bancada de torque", "Aplique impulsos em três rotores e compare massa, giro e interpolação.");
        Study("pipelines", "Laboratório de luz", "Compare materiais, pilhas de câmeras e efeitos de tela.");
        Study("skybox", "Farol da Enseada", "Gire a luz direcional e acompanhe o sol no Skybox do dia à noite.");
        Study("pendulum", "Oficina de luz e movimento", "Compare pêndulos a motor e com mola e ajuste as sombras das luzes.");
        foreach (var box in new[] { search, title, directory })
        {
            box.Visible = false; box.BackColor = Field; box.BorderStyle = BorderStyle.None;
            box.GotFocus += (_, _) => Invalidate(); box.LostFocus += (_, _) => Invalidate();
            Controls.Add(box);
        }
        search.AccessibleName = "Pesquisar"; title.AccessibleName = "Nome do projeto"; directory.AccessibleName = "Local do projeto";
        title.MaxLength = 80;
        search.TextChanged += (_, _) => ResetView();
        title.TextChanged += (_, _) => { if (!changingTitle) customTitle = true; Invalidate(); };
        directory.TextChanged += (_, _) => Invalidate();
        noticeTimer.Tick += (_, _) => Dismiss();
        MouseMove += (_, e) =>
        {
            if (dragOrigin >= 0)
            {
                int range = Math.Max(1, viewport - scrollBar.Height);
                SetScroll(initialScroll + (int)((e.Y - dragOrigin) * (double)maxScroll / range));
                return;
            }
            var next = hits.LastOrDefault(h => h.area.Contains(e.Location)).label ?? "";
            if (hover != next)
            {
                hover = next; Cursor = next is "" or "notice" ? Cursors.Default : Cursors.Hand;
                var hint = next switch
                {
                    "reveal-dir" => "Abrir a pasta padrão dos projetos",
                    "favorites" => favorites ? "Mostrar também os projetos sem estrela" : "Mostrar apenas favoritos",
                    "tag-menu" => "Todas as etiquetas da biblioteca",
                    "clear-tag" => projectTag == "" ? "Remover filtro de projetos sem etiquetas" : "Remover filtro de etiqueta • " + projectTag,
                    "clear-favorites" => "Remover filtro de favoritos",
                    "clear-format" => "Remover filtro • " + projectFilter,
                    "clear-projects" => "Limpar a pesquisa e todos os filtros",
                    _ when next.StartsWith("tag-side-") => TagHint(next["tag-side-".Length..]),
                    _ when next.StartsWith("tag-row-") => TagHint(next[(next.IndexOf('|') + 1)..]),
                    _ when next.StartsWith("tag-more-") => "Ver todas as etiquetas deste projeto",
                    "asGrid" => "Exibir em grade",
                    "asList" => "Exibir em lista",
                    "destination" => "Escolher a pasta de destino",
                    "resetQuery" => "Limpar pesquisa",
                    "back" => "Voltar (Esc)",
                    "new" => "Novo projeto (Ctrl+N)",
                    "sort-name" => Pref.Order == 1 ? "Ordenar de Z a A" : "Ordenar de A a Z",
                    "sort-date" => Pref.Order == 0 ? "Ordenar por data de modificação" : "Mostrar os mais recentes",
                    _ when next.StartsWith("version-") && recents.Find(p => p.Path == next[8..]) is { } item =>
                        VersionHint(item) + "\nEscolher outra instalação…",
                    _ when next.StartsWith("more-") => "Opções do projeto",
                    _ when next.StartsWith("star-") => "Alternar favorito",
                    _ when lessons.Find(t => t.Key == next) is { } study => study.Detail,
                    _ => recents.FirstOrDefault(p => p.Path == next) is { } p ? string.Join("\n", new[] { p.Location,
                        VersionHint(p), string.Join("  ·  ", Pref.TagsFor(p.Path)) }.Where(t => t != "")) : ""
                };
                Tips.SetToolTip(this, hint); Invalidate();
            }
        };
        MouseLeave += (_, _) => ClearHover();
        Resize += (_, _) => { revealSelection = keyboard; ClearHover(); };
        MouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Left && scrollBar.Contains(e.Location))
            { dragOrigin = e.Y; initialScroll = scroll; Capture = true; }
        };
        MouseUp += (_, _) => { dragOrigin = -1; Capture = false; };
        MouseCaptureChanged += (_, _) => { if (!Capture) dragOrigin = -1; };
        MouseClick += (_, e) =>
        {
            if (e.Button is not (MouseButtons.Left or MouseButtons.Right) || scrollBar.Contains(e.Location)) return;
            var hit = hits.LastOrDefault(h => h.area.Contains(e.Location));
            if (hit.label == "notice" || e.Button == MouseButtons.Right && hit.label is ("undoNotice" or "closeNotice")) return;
            if (keyboard) { selected = ""; keyboard = false; Invalidate(); }
            if (e.Button == MouseButtons.Right && page == HubPage.Projects)
            {
                var card = recents.FirstOrDefault(p => hits.Any(h => h.label == p.Path && h.area.Contains(e.Location)));
                if (card != null) MenuFor(card, e.Location);
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            Focus();
            if (hit.click != null) app.HandleAction(hit.click);
        };
        MouseWheel += (_, e) => SetScroll(scroll - e.Delta);
        LoadRecents();
    }
    internal void Notify(string message, Action action, string text = "Desfazer")
    {
        ClearHover();
        noticeTimer.Stop(); notice = (message, action, text); noticeTimer.Start(); Invalidate();
    }
    void Dismiss() { noticeTimer.Stop(); notice = null; ClearHover(); Invalidate(); }
    void ClearHover()
    {
        if (hover == "") return;
        hover = "";
        Cursor = Cursors.Default;
        Tips.SetToolTip(this, "");
        Invalidate();
    }
    void SetScroll(int value)
    {
        ClearHover();
        scroll = Math.Clamp(value, 0, maxScroll);
        Invalidate();
    }
    int ScrollForRow(int index)
    {
        int y = index / columns * stride;
        return Math.Clamp(scroll, y + Math.Min(stride, viewport) - viewport, y);
    }
    // Scrolling já recalculou colunas, altura das linhas e área visível.
    void RevealSelectionAfterResize()
    {
        if (!revealSelection) return;
        revealSelection = false;
        int index = Array.IndexOf(visibleIds, selected);
        if (keyboard && index >= 0) scroll = ScrollForRow(index);
    }
    void ResetView()
    {
        ClearHover();
        selected = ""; keyboard = revealSelection = false; scroll = 0; maxScroll = 0; Invalidate();
    }
    internal void Projects() => Navigate(HubPage.Projects);
    void Navigate(HubPage dest)
    {
        page = dest; revealChosen = false; ResetView(); Dismiss();
        search.Clear(); favorites = false; projectFilter = category = ""; projectTag = null;
        search.Visible = title.Visible = directory.Visible = false;
        if (page != HubPage.Create) { duplicate = chosen = null; }
        Focus(); LoadRecents();
    }
    internal bool Available(string path) =>
        recents.Any(p => !p.Unavailable && p.Path.Equals(path, StringComparison.OrdinalIgnoreCase));
    internal void LoadRecents()
    {
        ReloadTemplates();
        recoverable = app.HasRecovery;
        recents.Clear(); trash.Clear();
        try
        {
            recents.AddRange(RecentProjects.List(app.Documents, app.ProjectFolder));
            trash.AddRange(HubTrash.List(app.Documents));
            if (page == HubPage.Editors) LoadEditors();
            if (page == HubPage.Options) ReadCodeProgram();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException) { Debug.WriteLine(ex.Message); }
        RefreshTags();
        Invalidate();
    }
    internal void ReloadTemplates(bool show = false)
    {
        personal.Clear();
        try { personal.AddRange(app.ReadTemplates().Select(t => new HubTile(t.File, t.File, t.Cover, t.Name, t.Mode, t.Description, "Meus"))); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Debug.WriteLine(ex); }
        foreach (var key in images.Keys.Where(Path.IsPathRooted).ToList())
        { images[key].Dispose(); images.Remove(key); }
        if (show) { Navigate(HubPage.Models); category = "Meus"; }
        Invalidate();
    }
    static string Cover(string key) => key switch
    {
        "space" => "scene-3d",
        "flat" => "scene-2d",
        "lookout" or "tides" or "prism" or "archipelago" or "boreal" or "orbit" or "stars" or "doors"
            or "hangar" or "forest" or "observatory" or "duet" or "impact" or "torque" or "pipelines" or "skybox" or "pendulum" => key,
        _ => "horizon"
    };
    Bitmap ImageOf(string name)
    {
        if (images.TryGetValue(name, out var found)) return found;
        bool photo = Path.IsPathFullyQualified(name);
        try
        {
            var file = photo ? name : Library(name + ".png");
            if (photo && (new FileInfo(file).Length > 500000 || File.GetAttributes(file).HasFlag(FileAttributes.ReparsePoint)))
                return ImageOf("horizon");
            using var image = Image.FromFile(file);
            if (photo && image.Size != new Size(640, 360) && image.Size != new Size(480, 270)) return ImageOf("horizon");
            return images[name] = new Bitmap(image);
        }
        catch (Exception ex) when (name != "horizon" && ex is IOException or UnauthorizedAccessException or OutOfMemoryException or ArgumentException)
        { return ImageOf("horizon"); }
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { noticeTimer.Dispose(); foreach (var bitmap in images.Values) bitmap.Dispose(); }
        base.Dispose(disposing);
    }
    bool Matches(string text) => CultureInfo.GetCultureInfo("pt-BR").CompareInfo.IndexOf(text, search.Text.Trim(),
        CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
    bool MatchesProject(HubProject project)
    {
        if (string.IsNullOrWhiteSpace(search.Text)) return true;
        var labels = Pref.TagsFor(project.Path);
        if (search.Text.TrimStart().StartsWith('#')) return labels.Any(tag => Matches("#" + tag));
        return Matches(project.Name + " " + project.Location) || labels.Any(Matches);
    }
    List<HubProject> Filtered()
    {
        var items = recents.Where(p => (!favorites || Pref.Starred(p.Path)) &&
            (projectFilter == "" || projectFilter == p.Mode || projectFilter == p.Format || (projectFilter == "Abertos" && p.Open)
                || (projectFilter == "Indisponíveis" && p.Unavailable)) &&
            (projectTag == null || HasTag(p)) &&
            MatchesProject(p)).OrderByDescending(p => Pref.FavoritesFirst && Pref.Starred(p.Path));
        return (Pref.Order switch
        {
            1 => items.ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase),
            2 => items.ThenByDescending(p => p.Name, StringComparer.CurrentCultureIgnoreCase),
            3 => items.ThenByDescending(p => p.Modified),
            _ => items.ThenByDescending(p => p.Opened)
        }).ToList();
    }
    string[] TemplateIds() => Tiles().Select(t => t.Key).ToArray();
    IEnumerable<HubTile> Tiles() => (page == HubPage.Learn ? lessons : templates.Concat(lessons).Concat(personal))
        .Where(t => (category == "" || category == t.Category) &&
            (Matches(t.Title + " " + t.Mode + " " + t.Detail) ||
             t.Key == "skybox" && Matches("Directional Light iluminação céu ciclo solar pôr do sol") ||
             t.Key == "pendulum" && Matches("Oficina.cs dobradiça HingeJoint física holofote pendulum")));
    protected override bool IsInputKey(Keys keyData) =>
        (keyData & Keys.KeyCode) is Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Enter or Keys.Home or Keys.End ||
        base.IsInputKey(keyData);
    internal bool Shortcut(Keys key)
    {
        if (LookShortcut(key)) return true;
        if (key == (Keys.Control | Keys.K) || key == (Keys.Control | Keys.F))
        {
            if (page is HubPage.Options or HubPage.Editors or HubPage.Trash || page == HubPage.Create && duplicate != null) Projects();
            Update(); search.Visible = true; search.Focus(); search.SelectAll(); return true;
        }
        if (key == Keys.Escape)
        {
            if (search.Focused && search.Text != "") search.Clear();
            else if (page == HubPage.Create) Navigate(previous);
            else if (notice != null) Dismiss();
            else if (search.Focused) Focus();
            else if (page != HubPage.Projects || favorites || projectFilter != "" || projectTag != null) Projects();
            else return false;
            return true;
        }
        if (title.Focused || directory.Focused)
        {
            if (key != Keys.Enter) return false;
            app.HandleAction(TryCreate); return true;
        }
        if (search.Focused && key is not (Keys.Enter or Keys.Down)) return false;
        if (key is Keys.PageUp or Keys.PageDown)
        { SetScroll(scroll + (key == Keys.PageUp ? -1 : 1) * viewport); return true; }
        if (visibleIds.Length == 0) return false;
        int i = Array.IndexOf(visibleIds, selected);
        if (key is Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Home or Keys.End)
        {
            Focus(); keyboard = true;
            int next = key switch
            {
                Keys.Home => 0,
                Keys.End => visibleIds.Length - 1,
                _ when i < 0 => 0,
                Keys.Left => i - 1,
                Keys.Right => i + 1,
                Keys.Up => i < columns ? i : i - columns,
                Keys.Down when i / columns == (visibleIds.Length - 1) / columns => i,
                _ => i + columns
            };
            next = Math.Clamp(next, 0, visibleIds.Length - 1);
            selected = visibleIds[next];
            SetScroll(ScrollForRow(next));
            return true;
        }
        if (i < 0 && key != Keys.Enter) return false;
        var target = visibleIds[Math.Max(i, 0)];
        var project = recents.FirstOrDefault(p => p.Path == target);
        if (page == HubPage.Projects && project != null)
        {
            // A roda pode ter levado a seleção para fora da área visível.
            if (key is (Keys.F2 or Keys.Delete) && (!keyboard || project.Open || project.Unavailable ||
                !hits.Any(h => h.label == target && h.area.Width > 0 && h.area.Height > 0))) return false;
            Action? command = key switch
            {
                Keys.Enter => () => app.OpenRecent(project),
                Keys.F2 => () => app.RenameTitle(project),
                Keys.Delete => () => app.DeleteProject(project),
                Keys.Control | Keys.D when !project.Unavailable => () => Duplicate(project),
                Keys.Control | Keys.B => () => app.Favorite(project),
                Keys.Apps => () => MenuFor(project, new Point(Width / 2, Height / 2)),
                _ => null
            };
            if (command == null) return false;
            app.HandleAction(command); return true;
        }
        if (key != Keys.Enter || page is not (HubPage.Create or HubPage.Models or HubPage.Learn)) return false;
        var tile = Tiles().FirstOrDefault(t => t.Key == target);
        if (tile != null) Pick(tile);
        return true;
    }
    ContextMenuStrip NewMenu(bool checks = false)
    {
        var menu = new ContextMenuStrip
        {
            ShowImageMargin = false, ShowCheckMargin = checks,
            Font = Face(13),
            BackColor = Chrome.Head,
            ForeColor = Chrome.Light,
            Renderer = new Studio.DarkMenuRenderer()
        };
        menu.Closed += (_, _) => { if (!IsDisposed) BeginInvoke(menu.Dispose); };
        return menu;
    }
    void Popup(Point point, params (string label, Action? command)[] items)
    {
        var menu = NewMenu();
        foreach (var (text, command) in items)
        {
            if (text == "") { menu.Items.Add(new ToolStripSeparator()); continue; }
            var item = new ToolStripMenuItem(text) { Enabled = command != null, Padding = new Padding(7, 5, 7, 5) };
            if (text.StartsWith("Mover para a lixeira")) item.ForeColor = Hex("#FF93A3");
            if (command != null) item.Click += (_, _) => app.HandleAction(command);
            menu.Items.Add(item);
        }
        menu.Show(this, point);
    }
    void MenuFor(HubProject p, Point point)
    {
        selected = p.Path; keyboard = true; Invalidate();
        if (p.Unavailable)
        {
            Popup(point,
                (p.Open ? "Voltar ao editor" : p.AccessAction, () => app.OpenRecent(p)),
                ("Atualizar lista     F5", LoadRecents),
                ("Copiar caminho", () => Clipboard.SetText(p.Location)),
                ("Remover da lista", () => app.HideProject(p)));
            return;
        }
        Popup(point,
            (p.Open ? "Voltar ao editor" : "Abrir no editor", () => app.OpenFile(p.Path)),
            ("Abrir com versão…", p.Open ? null : () => ChooseVersion(p, point)),
            (Pref.Starred(p.Path) ? "Remover dos favoritos" : "Adicionar aos favoritos", () => { app.Favorite(p); ResetView(); }
        ),
            ("", null),
            ("Editar etiquetas…", () => app.EditTags(p)),
            ("Exibir no Explorador", () => app.ShowInFolder(p)),
            ("Copiar caminho", () => Clipboard.SetText(p.Location)),
            ("Renomear título…     F2", p.Open ? null : () => app.RenameTitle(p)),
            ("Duplicar…                  Ctrl+D", () => Duplicate(p)),
            ("", null),
            ("Remover da lista", () => app.HideProject(p)),
            ("Mover para a lixeira…", p.Open ? null : () => app.DeleteProject(p)));
    }
}
