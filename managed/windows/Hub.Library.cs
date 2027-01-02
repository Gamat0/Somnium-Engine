// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Hub
{
    static void Heading(Graphics g, int x, int w, string label, string subtitle = "")
    {
        TextAt(g, label, new(x, 24, w, 41), 25, Ink, true);
        if (subtitle != "") TextAt(g, subtitle, new(x, 71, w, 24), 14, Secondary);
    }
    static readonly StringComparer TagComparer = StringComparer.CurrentCultureIgnoreCase;
    internal void RefreshTags()
    {
        var counts = new Dictionary<string, int>(TagComparer);
        untaggedCount = 0;
        foreach (var p in recents)
        {
            var tags = Pref.TagsFor(p.Path);
            if (tags.Length == 0) untaggedCount++;
            foreach (string tag in tags.Distinct(TagComparer))
                counts[tag] = counts.GetValueOrDefault(tag) + 1;
        }
        tagCounts = counts.OrderByDescending(t => t.Value).ThenBy(t => t.Key, TagComparer)
            .Select(t => (t.Key, t.Value)).ToArray();
    }
    bool HasTag(HubProject p)
    {
        var tags = Pref.TagsFor(p.Path);
        return projectTag == "" ? tags.Length == 0 : tags.Any(t => TagComparer.Equals(t, projectTag));
    }
    string TagHint(string tag) => (TagComparer.Equals(tag, projectTag) ? "Remover filtro • " : "Filtrar por • ") +
        (tag == "" ? "Sem etiquetas" : "#" + tag);
    void ToggleTag(string tag)
    {
        projectTag = TagComparer.Equals(projectTag, tag) ? null : tag;
        ResetView();
    }
    void TagMenu(Point point, string[]? projectLabels = null)
    {
        var menu = NewMenu(true);
        void Add(string? tag, string text, int? count = null)
        {
            var item = new ToolStripMenuItem(text.Replace("&", "&&"))
            {
                Checked = TagComparer.Equals(projectTag, tag),
                ShortcutKeyDisplayString = count?.ToString() ?? "",
                Padding = new Padding(7, 4, 7, 4)
            };
            item.Click += (_, _) => { projectTag = tag; ResetView(); };
            menu.Items.Add(item);
        }
        Add(null, "Todas as etiquetas");
        if (projectLabels == null) Add("", "Sem etiquetas", untaggedCount);
        menu.Items.Add(new ToolStripSeparator());
        if (projectLabels == null)
        {
            foreach (var t in tagCounts.OrderBy(t => t.name, TagComparer)) Add(t.name, "#" + t.name, t.count);
        }
        else foreach (var tag in projectLabels) Add(tag, "#" + tag);
        menu.Show(this, point);
    }
    void TagSidebar(Graphics g, int width, int top, int bottom)
    {
        if (tagCounts.Length == 0 || bottom - top < 40) return;
        Line(g, 24, top, width - 24, top, Border);
        var head = new Rectangle(8, top + 6, width - 17, 32);
        if (hover == "tag-menu") Round(g, Hot, head, 4);
        TextAt(g, "ETIQUETAS", new(22, head.Y, width - 65, head.Height), 11.5f, hover == "tag-menu" ? Ink : Secondary, true);
        Glyph(g, "down", width - 41, head.Y + 8, Secondary, 16);
        Hit("tag-menu", head, () => TagMenu(new(head.X, head.Bottom)));
        int slots = (bottom - head.Bottom) / 31;
        void Row(string tag, int count, int index)
        {
            string id = "tag-side-" + tag;
            var r = new Rectangle(8, head.Bottom + index * 31, width - 17, 30);
            bool active = TagComparer.Equals(projectTag, tag);
            if (active || hover == id) Round(g, active ? Selected : Hot, r, 4);
            Glyph(g, "tag", 22, r.Y + 7, active ? Frost : Quiet, 16);
            TextAt(g, tag == "" ? "Sem etiquetas" : tag, new(49, r.Y, width - 96, r.Height), 13, active || hover == id ? Ink : Secondary);
            TextAt(g, count.ToString(), new(width - 48, r.Y, 29, r.Height), 12, active ? Frost : Quiet, false, Centered);
            Hit(id, r, () => ToggleTag(tag));
        }
        for (int i = 0; i < Math.Min(slots, tagCounts.Length); i++)
            Row(tagCounts[i].name, tagCounts[i].count, i);
        if (slots > tagCounts.Length && untaggedCount > 0) Row("", untaggedCount, tagCounts.Length);
    }
    void FilterMenu(Point point)
    {
        var menu = NewMenu(true);
        foreach (var f in Filters)
        {
            if (f is "2D" or "Pasta" or "Abertos") menu.Items.Add(new ToolStripSeparator());
            var item = new ToolStripMenuItem(f == "" ? "Todos os tipos" : f)
                { Checked = projectFilter == f, Padding = new Padding(7, 4, 7, 4) };
            item.Click += (_, _) => { projectFilter = f; ResetView(); };
            menu.Items.Add(item);
        }
        if (tagCounts.Length > 0)
        {
            menu.Items.Add(new ToolStripSeparator());
            var tags = new ToolStripMenuItem("Etiquetas…") { Checked = projectTag != null, Padding = new Padding(7, 4, 7, 4) };
            tags.Click += (_, _) => TagMenu(point);
            menu.Items.Add(tags);
        }
        menu.Show(this, point);
    }
    void ClearProjectFilters()
    {
        projectTag = null; projectFilter = ""; favorites = false; search.Clear(); ResetView();
    }
    void FilterSummary(Graphics g, int x, int w, int matches)
    {
        int right = x + w;
        TextAt(g, $"{matches} de {recents.Count}", new(x, 129, 90, 26), 12.5f, Secondary, true);
        int left = x + 90;
        void Chip(string id, string text, Action clear)
        {
            int length = TextRenderer.MeasureText(text, Face(12.5f), Size.Empty, TextFormatFlags.NoPadding).Width;
            var r = new Rectangle(left, 129, Math.Min(length + 37, right - left - 105), 26);
            Box(g, r, Selected, hover == id ? Frost : Chrome.Highlight, 5);
            TextAt(g, text, new(left + 9, r.Y, r.Width - 33, r.Height), 12.5f, Frost);
            Glyph(g, "close", r.Right - 20, r.Y + 6, hover == id ? Ink : Frost, 14);
            Hit(id, r, () => { clear(); ResetView(); });
            left = r.Right + 7;
        }
        if (favorites) Chip("clear-favorites", "Favoritos", () => favorites = false);
        if (projectFilter != "") Chip("clear-format", projectFilter, () => projectFilter = "");
        if (projectTag != null) Chip("clear-tag", projectTag == "" ? "Sem etiquetas" : "#" + projectTag, () => projectTag = null);
        var clear = new Rectangle(right - 98, 129, 98, 26);
        if (hover == "clear-projects") Round(g, Hot, clear, 4);
        TextAt(g, "Limpar tudo", clear, 12.5f, hover == "clear-projects" ? Ink : Frost, true, Centered);
        Hit("clear-projects", clear, ClearProjectFilters);
    }
    void DrawProjects(Graphics g, int x, int w)
    {
        Heading(g, x, w - 345, "Projetos");
        int right = x + w;
        Tool(g, "reveal-dir", new(right - 343, 25, 38, 38), "projects", app.ShowDirectory, size: 21);
        ButtonAt(g, "add", new(right - 294, 25, 132, 38), "Adicionar", () => Popup(new(right - 294, 68),
            ("Adicionar arquivo .somnium…", () => app.AddProject(false)),
            ("Adicionar projeto em pasta…", () => app.AddProject(true)), ("", null),
            ("Abrir no editor…     Ctrl+O", app.Browse)), "import", drop: true);
        ButtonAt(g, "new", new(right - 152, 25, 152, 38), "Novo projeto", NewProject, "plus", true);
        int y = 84;
        int tools = right - (w >= 820 ? 434 : 386);
        if (projectFilter == "Indisponíveis") tools -= 34;
        InputAt(g, search, new(x, y, Math.Min(Math.Clamp(w / 2, 360, 520), tools - x - 12), 36), w < 780 ? "Pesquisar" : "Pesquisar projetos");
        Tool(g, "favorites", new(tools, y, 38, 36), favorites ? "starred" : "favorite",
            () => { favorites = !favorites; ResetView(); }, favorites, favorites ? Gold : null, 20);
        int filterX = tools + 46, orderX = right - (w >= 820 ? 250 : 240);
        ButtonAt(g, "filter", new(filterX, y, orderX - filterX - 9, 36), projectFilter == "" ? "Filtrar" : projectFilter,
            () => FilterMenu(new(filterX, y + 42)), w >= 820 ? "filter" : "", active: projectFilter != "" || projectTag != null, drop: true);
        ButtonAt(g, "order", new(orderX, y, right - orderX - 94, 36), orders[Pref.Order],
            () => Popup(new(orderX, y + 42), orders.Select<string, (string, Action?)>((t, i) =>
                (t, () => SetOrder(i))).ToArray()), "order", drop: true);
        Box(g, new(right - 84, y, 84, 36), Field, Outline, 4);
        void Style(bool grid) { Pref.Cards = grid; app.SavePreferences(); ResetView(); }
        Tool(g, "asList", new(right - 81, y + 3, 38, 30), "rows", () => Style(false), !Pref.Cards);
        Tool(g, "asGrid", new(right - 41, y + 3, 38, 30), "cards", () => Style(true), Pref.Cards);
        var visible = Filtered();
        visibleIds = visible.Select(p => p.Path).ToArray();
        int top = 140;
        if (recents.Count > 0 && (favorites || projectFilter != "" || projectTag != null || !string.IsNullOrWhiteSpace(search.Text)))
        {
            FilterSummary(g, x, w, visible.Count);
            top = 166;
        }
        if (visible.Count == 0)
        {
            if (recents.Count == 0) Welcome(g, x, w);
            else Empty(g, x, 171, w, "Nenhum projeto encontrado", "Ajuste a busca ou os filtros para ver mais projetos.", "Limpar filtros", ClearProjectFilters, "search");
            return;
        }
        if (Pref.Cards)
        {
            int gap = w < 820 ? 12 : 18;
            columns = Math.Clamp((w + gap) / 305, 2, 6);
            int rows = (visible.Count + columns - 1) / columns;
            int available = Height - top - 12;
            int photo = Math.Min(204, ((w + gap) / columns - gap) * 9 / 16);
            // Se couberem duas fileiras, preserve a área das ações e ajuste apenas as capas.
            int twoRows = (available - gap - 2) / 2 - 78;
            if (rows > 1 && twoRows >= 128) photo = Math.Min(photo, twoRows);
            stride = photo + 78 + gap;
            Scrolling(g, x, top, w, available, rows * stride - gap + 2, offset =>
            {
                for (int i = 0; i < visible.Count; i++)
                {
                    int cy = offset + i / columns * stride;
                    if (cy + stride < top || cy > Height) continue;
                    int column = i % columns;
                    int cx = x + column * (w + gap) / columns;
                    int end = x + (column + 1) * (w + gap) / columns - gap;
                    ProjectCard(g, visible[i], new(cx, cy + 1, end - cx, stride - gap), photo);
                }
            });
        }
        else
        {
            columns = 1; stride = 64;
            ProjectHead(g, new(x, top, w, 36));
            top += 36;
            Scrolling(g, x, top, w, Height - top - 12, visible.Count * stride, offset =>
            {
                for (int i = 0; i < visible.Count; i++)
                {
                    int cy = offset + i * stride;
                    if (cy + stride < top || cy > Height) continue;
                    ProjectRow(g, visible[i], new(x, cy, w, stride));
                }
            });
        }
    }
    void SetOrder(int order) { Pref.Order = order; app.SavePreferences(); ResetView(); }
    readonly record struct RowColumns(int NameX, int FormatX, int EditorX, int DateX)
    {
        internal static RowColumns For(Rectangle r)
        {
            int date = r.Right - Math.Clamp(r.Width / 6, 160, 220);
            int editor = date - Math.Clamp(r.Width / 8, 96, 166);
            int format = editor - Math.Clamp(r.Width / 7, 108, 185);
            return new(r.Left + (r.Width >= 850 ? 121 : 47), format, editor, date);
        }
    }
    void ProjectHead(Graphics g, Rectangle r)
    {
        var c = RowColumns.For(r);
        Round(g, Side, r, 7);
        void Sort(string id, string title, int left, int width, int order, bool selected)
        {
            var area = new Rectangle(left - 6, r.Y + 1, width, r.Height - 3);
            bool hot = hover == id;
            if (hot) Round(g, Hot, area, 3);
            TextAt(g, title, new(left, r.Y, width - (selected || hot ? 28 : 6), r.Height), 13, selected ? Frost : hot ? Ink : Secondary, true);
            if (selected || hot)
            {
                int arrow = Math.Min(area.Right - 18, left + TextRenderer.MeasureText(title, Face(13, true), Size.Empty, TextFormatFlags.NoPadding).Width + 5);
                Glyph(g, (selected ? Pref.Order : order) == 1 ? "ascending" : "descending", arrow, r.Y + 10, selected ? Frost : Secondary, 16);
            }
            Hit(id, area, () => SetOrder(order));
        }
        Sort("sort-name", "Nome do projeto", c.NameX, c.FormatX - c.NameX - 6, Pref.Order == 1 ? 2 : 1, Pref.Order is 1 or 2);
        TextAt(g, "Formato", new(c.FormatX, r.Y, 90, r.Height), 13, Secondary, true);
        TextAt(g, "Abrir com", new(c.EditorX, r.Y, 88, r.Height), 13, Secondary, true);
        Sort("sort-date", Pref.Order == 3 ? "Modificação" : "Recentes", c.DateX, r.Right - c.DateX - 37, Pref.Order == 0 ? 3 : 0, Pref.Order is 0 or 3);
    }
    static string Activity(HubProject p, bool modified = false)
    {
        if (modified && p.Unavailable) return "—";
        var date = modified ? p.Modified : p.Opened;
        var elapsed = DateTime.Now - date;
        return elapsed.TotalMinutes < 1 ? "Agora" : elapsed.TotalMinutes < 60 ? $"Há {(int)elapsed.TotalMinutes} min" :
            date.Date == DateTime.Today ? "Hoje, " + date.ToString("HH:mm") :
            date.Date == DateTime.Today.AddDays(-1) ? "Ontem, " + date.ToString("HH:mm") : date.ToString("dd/MM/yyyy");
    }
    static string ProjectImage(HubProject p) => p.Preview ?? Cover(p.Template);
    void ProjectTags(Graphics g, HubProject p, int left, int top, int width, bool card)
    {
        var tags = Pref.TagsFor(p.Path);
        if (tags.Length == 0 || width < 32) return;
        int right = left + width, shown = 0;
        foreach (var tag in tags)
        {
            string text = "#" + tag;
            int available = right - left - (shown + 1 < tags.Length ? 37 : 0);
            int size = TextRenderer.MeasureText(text, Face(11.5f, true), Size.Empty, TextFormatFlags.NoPadding).Width + 16;
            if (available < 48 || (shown > 0 && (card || size > available))) break;
            string id = "tag-row-" + p.Path + "|" + tag;
            var r = new Rectangle(left, top, Math.Min(size, available), 22);
            bool current = TagComparer.Equals(projectTag, tag);
            Badge(g, r, text, current || hover == id ? Color.White : Frost,
                current ? ActionBlue : hover == id ? Selected : card ? Field : Chrome.Selected);
            Hit(id, r, () => ToggleTag(tag));
            shown++;
            left = r.Right + 5;
        }
        if (shown == tags.Length) return;
        var more = new Rectangle(left, top, 32, 22);
        string key = "tag-more-" + p.Path;
        Badge(g, more, "+" + (tags.Length - shown), Frost, hover == key ? Selected : Chrome.Selected);
        Hit(key, more, () => TagMenu(new(more.Left, more.Bottom), tags));
    }
    void CardActions(Graphics g, HubProject p, Rectangle star, Rectangle more)
    {
        bool fav = Pref.Starred(p.Path);
        Tool(g, "star-" + p.Path, star, fav ? "starred" : "favorite", () => { app.Favorite(p); ResetView(); },
            tint: fav ? Gold : null, size: 18);
        Tool(g, "more-" + p.Path, more, "more", () => MenuFor(p, new Point(more.X, more.Bottom)), size: 19);
    }
    bool ProjectActive(HubProject p) => Active(p.Path) || hover == "version-" + p.Path ||
        hover == "more-" + p.Path || hover == "star-" + p.Path || hover == "tag-more-" + p.Path ||
        hover.StartsWith("tag-row-" + p.Path + "|", StringComparison.Ordinal);
    static void CoverMode(Graphics g, int x, int y, string mode) =>
        Badge(g, new(x + 12, y + 12, 36, 22), mode, Color.White, Color.FromArgb(224, Field));
    void ProjectCard(Graphics g, HubProject p, Rectangle r, int photo)
    {
        int x = r.X, y = r.Y, w = r.Width, bottom = y + photo;
        bool active = ProjectActive(p), focused = keyboard && selected == p.Path;
        Box(g, r, focused ? Selected : active ? Hot : Tile, active ? FocusBlue : Border, 9);
        int inset = focused ? 2 : 1;
        if (focused) Box(g, Rectangle.Inflate(r, -1, -1), Selected, FocusBlue, 8);
        Picture(g, ImageOf(ProjectImage(p)), new(x + inset, y + inset, w - 2 * inset, photo - inset), 7);
        CoverMode(g, x, y, p.Mode);
        if (p.Open)
        {
            Round(g, Color.FromArgb(228, Field), new Rectangle(r.Right - 100, y + 12, 88, 22), 6);
            Round(g, Success, new Rectangle(r.Right - 89, y + 20, 7, 7), 4);
            TextAt(g, "Em uso", new(r.Right - 77, y + 12, 57, 22), 12, Success, true, Centered);
        }
        else if (p.Unavailable)
            Badge(g, new(r.Right - 121, y + 12, 109, 22), "Indisponível", Warn, Field);
        TextAt(g, p.Name, new(x + 16, bottom + 10, w - 92, 28), 16, Ink, true);
        string scenes = p.Scenes == 1 ? "1 cena" : p.Scenes + " cenas";
        TextAt(g, p.Format + "   ·   " + scenes, new(x + 16, bottom + 40, w - 140, 24), 13, Secondary);
        TextAt(g, p.Unavailable && !p.Open ? p.AccessAction : Activity(p, Pref.Order == 3),
            new(r.Right - 116, bottom + 40, 100, 24), 12.5f, p.Unavailable ? Warn : Secondary, false,
            TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        Hit(p.Path, r, () => app.OpenRecent(p));
        ProjectTags(g, p, x + 12, bottom - 34, w - 24, true);
        CardActions(g, p, new(r.Right - 73, bottom + 9, 30, 30), new(r.Right - 40, bottom + 9, 30, 30));
    }
    static string VersionHint(HubProject project)
    {
        if (project.Unavailable && !project.Open)
            return project.Access == ProjectAccess.Missing
                ? "Verifique o disco e pressione F5 ou clique para localizar o projeto original."
                : "Confira o acesso ao projeto e à cena inicial. Clique para tentar de novo.";
        string source = project.SavedEditor == "" ? "sem registro neste computador" : "Somnium " + project.SavedEditor;
        string target = project.Open ? "Projeto em uso" : "Abrir com Somnium " + VersionName;
        return $"Último salvamento local · {source}\n{target}\nVersão do jogo · " +
            (string.IsNullOrWhiteSpace(project.Version) ? "desconhecida" : project.Version);
    }
    void ProjectRow(Graphics g, HubProject p, Rectangle r)
    {
        var c = RowColumns.For(r);
        string version = "version-" + p.Path;
        bool focused = keyboard && selected == p.Path;
        if (ProjectActive(p))
        {
            Round(g, focused ? Selected : Tile, Rectangle.Inflate(r, 0, -2), 7);
            if (focused) Round(g, FocusBlue, new Rectangle(r.X, r.Y + 13, 3, r.Height - 26), 2);
        }
        else Line(g, r.X + 6, r.Bottom - 1, r.Right - 6, r.Bottom - 1, Border);
        if (r.Width >= 850)
            Picture(g, ImageOf(ProjectImage(p)), new(r.X + 46, r.Y + 14, 64, 36), 6);
        int available = c.FormatX - c.NameX - 16;
        int length = TextRenderer.MeasureText(p.Name, Face(15, true), Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
        TextAt(g, p.Name, new(c.NameX, r.Y + 9, available, 22), 15, Ink, true);
        TextAt(g, p.Location, new(c.NameX, r.Y + 32, available, 21), 12.5f, focused ? Secondary : Quiet, false, TextFormatFlags.PathEllipsis | TextFormatFlags.VerticalCenter);
        TextAt(g, p.Format, new(c.FormatX, r.Y, 53, r.Height), 13, Secondary);
        Badge(g, new(c.FormatX + 55, r.Y + 21, 33, 22), p.Mode, Frost, focused ? Field : Side);
        TextAt(g, Activity(p, Pref.Order == 3), new(c.DateX, r.Y, r.Right - c.DateX - 40, r.Height), 13, Secondary);
        Hit(p.Path, r, () => app.OpenRecent(p));
        ProjectTags(g, p, c.NameX + length + 5, r.Y + 9, available - length - 5, false);
        int versionWidth = c.DateX - c.EditorX - 8;
        if (p.Open)
        {
            Round(g, Success, new Rectangle(c.EditorX, r.Y + 17, 7, 7), 4);
            TextAt(g, "Em uso", new(c.EditorX + 14, r.Y + 9, versionWidth - 14, 22), 13, Success);
        }
        else if (p.Unavailable)
        {
            TextAt(g, "Indisponível", new(c.EditorX, r.Y + 9, versionWidth, 22), 13, Warn, true);
            TextAt(g, p.AccessAction, new(c.EditorX, r.Y + 32, versionWidth, 21), 12, Secondary);
        }
        else
        {
            var area = new Rectangle(c.EditorX - 6, r.Y + 6, versionWidth + 8, r.Height - 12);
            if (hover == version) Round(g, Hot, area, 4);
            TextAt(g, VersionName, new(c.EditorX, r.Y + 9, versionWidth - 17, 22), 13, hover == version ? Ink : Secondary);
            Glyph(g, "down", c.EditorX + versionWidth - 16, r.Y + 13, Secondary, 15);
            Hit(version, area, () => ChooseVersion(p, new(area.Left, area.Bottom)));
        }
        bool different = p.SavedEditor != "" && p.SavedEditor != VersionName;
        if (!p.Unavailable)
            TextAt(g, p.SavedEditor == "" ? "Sem registro" : "Salvo em " + p.SavedEditor,
                new(c.EditorX, r.Y + 32, versionWidth, 21), 12, different ? Gold : focused ? Secondary : Quiet);
        CardActions(g, p, new(r.Left + 6, r.Y + 16, 32, 32), new(r.Right - 38, r.Y + 16, 32, 32));
    }
    void Empty(Graphics g, int x, int y, int w, string heading, string detail, string caption, Action act, string icon)
    {
        maxScroll = scroll = 0;
        int cy = y + Math.Max(0, (Height - y - 246) / 2);
        Round(g, Tile, new Rectangle(x + w / 2 - 32, cy, 64, 64), 18);
        Glyph(g, icon, x + w / 2 - 16, cy + 16, Secondary, 32);
        TextAt(g, heading, new(x, cy + 82, w, 32), 21, Ink, true, Centered);
        TextAt(g, detail, new(x, cy + 120, w, 25), 14, Secondary, false, Centered);
        ButtonAt(g, "empty", new(x + (w - 176) / 2, cy + 169, 176, 38), caption, act, primary: true);
    }
    void Welcome(Graphics g, int x, int w)
    {
        const int top = 140;
        int available = Height - top - 16;
        int gap = w < 820 ? 12 : 18;
        int col = (w - gap * 2) / 3;
        bool details = col >= 288 && available >= 510;
        int heading = available < 455 ? 51 : 65, footer = details ? 92 : 50;
        int photo = Math.Clamp(available - heading - footer - 168, 106, Math.Max(106, col * 9 / 16));
        int h = Math.Clamp(available - heading - footer - photo, 168, Math.Clamp(w / 4, 182, 284));
        Scrolling(g, x, top, w, available, h + heading + photo + footer, y =>
        {
            var r = new Rectangle(x, y, w, h);
            Picture(g, ImageOf("horizon"), r, 16);
            // Preserve o contraste do texto nas janelas estreitas sem escurecer a paisagem à direita.
            using var shade = new LinearGradientBrush(r, Color.Black, Color.Transparent, 0f);
            shade.InterpolationColors = new ColorBlend
            {
                Colors = [Color.FromArgb(232, 9, 22, 39), Color.FromArgb(190, 9, 22, 39), Color.FromArgb(0, 9, 22, 39)],
                Positions = [0f, Math.Clamp(340f / w, .23f, .5f), 1f]
            };
            g.FillRoundedRectangle(shade, r, new Size(16, 16));
            int left = x + Math.Clamp(w / 32, 22, 40), mid = y + h / 2;
            bool compact = h < 200;
            TextAt(g, "Crie seu primeiro projeto", new(left, mid - (compact ? 65 : 75), w - 50, 42),
                compact ? 24 : 31, Color.White, true);
            TextAt(g, "Comece com uma cena vazia ou explore um exemplo.", new(left, mid - (compact ? 23 : 26), w - 50, 25),
                compact ? 14 : 15, Hex("#DCECF8"));
            ButtonAt(g, "start", new(left, mid + (compact ? 22 : 31), 154, 38), "Ver modelos", () => Navigate(HubPage.Models), "cards", true);
            y += h;
            TextAt(g, "Para começar", new(x, y + 2, w, heading - 2), compact ? 17 : 19, Ink, true);
            y += heading;
            int i = 0;
            foreach (var t in templates.Where(t => t.Key is "prism" or "stars" or "archipelago"))
            {
                int cx = x + i * (w + gap) / 3;
                int end = x + (i + 1) * (w + gap) / 3 - gap;
                i++;
                var card = new Rectangle(cx, y, end - cx, photo + footer);
                bool active = Active(t.Key);
                Box(g, card, active ? Hot : Tile, active ? FocusBlue : Border, 10);
                int inset = active ? 2 : 1;
                if (active) Box(g, Rectangle.Inflate(card, -1, -1), Hot, FocusBlue, 9);
                Picture(g, ImageOf(t.Cover), new(cx + inset, y + inset, card.Width - inset * 2, photo - inset), 8);
                CoverMode(g, cx, y, t.Mode);
                int pad = details ? 16 : 13;
                TextAt(g, t.Title, new(cx + pad, y + photo + (details ? 10 : 0), card.Width - pad * 2, details ? 25 : footer),
                    details ? 16 : 14, active ? Frost : Ink, true);
                if (details)
                    TextAt(g, t.Detail, new(cx + pad, y + photo + 39, card.Width - pad * 2, 42), 13, Secondary, false, TextFormatFlags.WordBreak);
                Hit(t.Key, card, () => Pick(t));
            }
        });
    }
}
