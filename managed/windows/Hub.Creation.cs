// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Hub
{
    void Pick(HubTile tile)
    {
        if (page != HubPage.Create) { StartCreator(tile); return; }
        chosen = tile;
        if (!CanStyle) look = "original";
        if (!customTitle) SuggestTitle(tile.Title);
        Invalidate();
    }
    void SuggestTitle(string suggestion)
    {
        string name = Studio.SafeName(suggestion).Trim(' ', '.');
        if (name.Length > 68) name = name[..68].Trim();
        if (name == "") name = "Meu projeto";
        string candidate = name;
        for (int i = 2; i < 1000 && HubProjects.Exists(Path.Combine(directory.Text, candidate + (folder ? "" : ".somnium"))); i++)
            candidate = name + " " + i;
        changingTitle = true; title.Text = candidate; changingTitle = customTitle = false;
    }
    internal void NewProject() => StartCreator(templates[0]);
    void Duplicate(HubProject project) => StartCreator(new(project.Path, project.Path, ProjectImage(project), project.Name,
        project.Mode, "A cópia usa a última versão salva, com uma nova identificação de projeto.", "Cópia"), project);
    void StartCreator(HubTile tile, HubProject? source = null)
    {
        if (page != HubPage.Create) previous = page;
        Navigate(HubPage.Create);
        look = "original";
        folder = source?.IsFolder ?? Pref.FolderProject;
        directory.Text = app.ProjectFolder;
        duplicate = source != null ? tile : null;
        chosen = tile;
        revealChosen = source == null;
        if (tile.Category is "Meus" or "Estudos") category = tile.Category;
        SuggestTitle(tile.Title + (source == null ? "" : " - Cópia"));
        Invalidate(); Update(); title.Focus(); title.SelectAll();
    }
    string? Validation(out string destination)
    {
        destination = "";
        if (chosen == null || title.Text.Trim() == "") return "Escolha um modelo e informe um nome.";
        if (directory.Text.Trim() == "") return "Selecione a pasta de destino.";
        try { destination = HubProjects.Target(directory.Text.Trim(), title.Text, folder); return null; }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or NotSupportedException or UnauthorizedAccessException)
        { return ex.Message; }
    }
    void TryCreate()
    {
        if (chosen == null || Validation(out _) != null) { Invalidate(); return; }
        app.CreateProject(chosen.File, title.Text, directory.Text.Trim(), folder, chosen.Category == "Estudos" ? chosen.Key : null, CanStyle ? look : "original");
    }
    void DrawModels(Graphics g, int x, int w)
    {
        bool learn = page == HubPage.Learn;
        Heading(g, x, w - 312, learn ? "Aprender" : "Modelos");
        if (learn)
            ButtonAt(g, "open-guide", new(x + w - 158, 25, 158, 38), "Abrir o guia", app.Guide, "guide");
        else
        {
            ButtonAt(g, "folder-models", new(x + w - 279, 25, 121, 38), "Ver pasta", app.OpenModelsFolder, "projects");
            ButtonAt(g, "import-model", new(x + w - 148, 25, 148, 38), "Importar", app.ImportTemplate, "import", true);
        }
        if (learn)
        {
            TextAt(g, "Estudos guiados", new(x, 85, w - 320, 37), 15, Ink, true);
            if (w >= 518) Badge(g, new(x + 132, 92, 32, 23), Tiles().Count().ToString(), Secondary, Border);
            InputAt(g, search, new(x + w - 300, 85, 300, 37), "Pesquisar estudos");
            DrawTiles(g, x, 145, w, Height - 158, true);
        }
        else
        {
            DrawCategories(g, x, 88, w);
            DrawTiles(g, x, 149, w, Height - 162, true);
        }
    }
    void DrawCategories(Graphics g, int x, int y, int w)
    {
        int q = x;
        Line(g, x, y + 43, x + w, y + 43, Border);
        foreach (string item in categories)
        {
            string label = item == "" ? "Todos" : item;
            int len = TextRenderer.MeasureText(label, Face(13, true), Size.Empty, TextFormatFlags.NoPadding).Width + (w < 555 ? 18 : 24);
            bool active = category == item;
            var r = new Rectangle(q, y, len, 37);
            if (active || hover == "cat" + item) Round(g, active ? Selected : Hot, r, 5);
            if (active) Round(g, FocusBlue, new Rectangle(q, y + 41, len, 3), 1);
            TextAt(g, label, r, 13, active ? Frost : Secondary, active, Centered);
            Hit("cat" + item, r, () => { category = item; search.Clear(); ResetView(); });
            q += len + 3;
        }
        int size = Math.Min(313, x + w - q - 8);
        InputAt(g, search, new(x + w - size, y, size, 37), size < 170 ? "Buscar" : "Pesquisar modelos");
    }
    void DrawTiles(Graphics g, int x, int y, int w, int h, bool details)
    {
        var list = Tiles().ToList();
        visibleIds = list.Select(t => t.Key).ToArray();
        if (list.Count == 0)
        {
            bool mine = category == "Meus" && personal.Count == 0;
            Empty(g, x, y, w, mine ? "Seus modelos" : "Nenhum resultado",
                mine ? "Use Arquivo > Salvar como modelo no editor ou importe um arquivo .somnium." : "Tente outro nome ou categoria.",
                mine ? "Importar modelo" : "Limpar filtros", mine ? app.ImportTemplate : () => { category = ""; search.Clear(); ResetView(); }, "cards");
            return;
        }
        // A grade de estudos mantém as três fileiras à vista, inclusive em 900 × 580.
        bool studies = details && (page == HubPage.Learn || category == "Estudos");
        bool compact = studies && h < 540;
        int gap = compact ? 10 : details ? 18 : 15;
        int pitch = details ? (w < 750 ? 224 : 252) : 216;
        columns = studies ? 3 : Math.Clamp((w + gap) / pitch, 2, details ? 5 : 6);
        int col = (w + gap) / columns - gap;
        bool smallCard = details && (col < 230 || studies);
        int body = compact ? 36 : !details ? 52 : smallCard ? (col < 270 ? 87 : 75) : 103;
        int photo = Math.Min(190, details ? (int)(col * .526f) : col * 9 / 16);
        if (studies) photo = Math.Min(photo, Math.Max(64, h / 3 - gap - body));
        stride = photo + body + gap;
        int rows = (list.Count + columns - 1) / columns;
        if (page == HubPage.Create && revealChosen)
        {
            int index = list.FindIndex(t => t.Key == chosen?.Key);
            if (index >= 0) scroll = Math.Max(0, (index / columns + 1) * stride - h);
            revealChosen = false;
        }
        Scrolling(g, x, y, w, h, rows * stride, offset =>
        {
            for (int i = 0; i < list.Count; i++)
            {
                int cy = offset + i / columns * stride + 1;
                if (cy + stride < y || cy > Height) continue;
                int cx = x + i % columns * (col + gap);
                var t = list[i];
                bool picked = page == HubPage.Create && chosen?.Key == t.Key;
                bool focused = keyboard && selected == t.Key;
                bool hot = Active(t.Key);
                var r = new Rectangle(cx, cy, col, stride - gap);
                var fill = picked ? Selected : hot ? Hot : Tile;
                var edge = focused ? Frost : picked || hot ? FocusBlue : Border;
                Box(g, r, fill, edge, 7);
                if (picked || focused) Box(g, Rectangle.Inflate(r, -1, -1), fill, edge, 6);
                int inset = picked || focused ? 2 : 1;
                Picture(g, ImageOf(TileImage(t)), new Rectangle(cx + inset, cy + inset, col - 2 * inset, photo - inset), 5);
                Badge(g, new(cx + 10, cy + 10, 36, 22), t.Mode, Ink, Color.FromArgb(225, Field));
                if (t.Key == "skybox")
                    Badge(g, new(cx + 52, cy + 10, 62, 22), "Skybox", Gold, Color.FromArgb(225, Field));
                if (picked)
                {
                    Round(g, FocusBlue, new Rectangle(r.Right - 36, cy + 10, 26, 26), 12);
                    Glyph(g, "check", r.Right - 31, cy + 15, Field, 16);
                }
                int padding = col < 230 ? 10 : 14;
                TextAt(g, t.Title, new(cx + padding, cy + photo + (compact ? 0 : smallCard ? 3 : details ? 9 : 0), col - 2 * padding, compact ? body : details ? 26 : 52),
                    details && col >= 260 ? 15 : col < 230 ? 13 : 14, picked || focused ? Frost : Ink, true);
                if (details && !compact) TextAt(g, t.Detail, new(cx + padding, cy + photo + (smallCard ? 29 : 40), col - 2 * padding, 52),
                    13, Secondary, false, TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
                Hit(t.Key, r, () => Pick(t));
            }
        });
    }
    void DrawCreator(Graphics g, int pad)
    {
        bool copy = duplicate != null;
        int split = Width - (Width >= 1180 ? 362 : 315);
        int x = pad, w = split - 2 * pad;
        Tool(g, "back", new(x - 4, 23, 36, 38), "back", () => Navigate(previous), size: 22);
        TextAt(g, copy ? "Duplicar projeto" : "Novo projeto", new(x + 43, 21, w - 45, 42), 25, Ink, true);
        if (CanStyle) DrawLooks(g, x, w);
        if (copy)
        {
            var r = new Rectangle(x, 88, w, Math.Min(Height - 235, w * 9 / 16));
            Picture(g, ImageOf(duplicate!.Cover), r, 12);
            TextAt(g, duplicate.Title, new(x, r.Bottom + 12, w, 39), 20, Ink, true);
            TextAt(g, duplicate.File, new(x, r.Bottom + 54, w, 28), 13, Secondary, false, TextFormatFlags.PathEllipsis);
        }
        else
        {
            DrawCategories(g, x, 86, w);
            DrawTiles(g, x, 146, w, Height - 157, false);
        }
        using var bg = new SolidBrush(Side);
        g.FillRectangle(bg, split, 0, Width - split, Height);
        Line(g, split, 0, split, Height, Border);
        int margin = Width < 1180 ? 18 : 24;
        int a = split + margin, b = Width - a - margin;
        bool compact = Height < 655, tight = Height < 530;
        // Reserve primeiro o destino e as ações, inclusive ao redimensionar a janela.
        int bottom = Height - (tight ? 51 : compact ? 59 : 68);
        int separator = bottom - (tight ? 9 : compact ? 12 : 16);
        int statusHeight = tight ? 56 : 64;
        var status = new Rectangle(a, separator - (tight ? 8 : 12) - statusHeight, b, statusHeight);
        int step = tight ? 68 : compact ? 78 : 80;
        int y = tight ? 94 : compact ? 143 : 149;
        int top = tight ? 7 : compact ? 12 : 18;
        string type = copy ? "Cópia local" : chosen?.Category == "Estudos" ? "Estudo guiado" : CanStyle ? "Exemplo" : "Modelo";
        Badge(g, new(a, top + 5, 36, 22), chosen?.Mode ?? "", Frost, Selected);
        TextAt(g, type, new(a + 44, top, CanStyle ? b - 196 : b - 44, 32), 13, Secondary, true);
        if (CanStyle) ButtonAt(g, "try-template", new(a + b - 146, top, 146, 32),
            "Testar modelo  F5", PlayPreview, active: true);
        int heading = top + (tight ? 35 : 38);
        int photo = Math.Min(b * 9 / 16, status.Top - y - 2 * step - 124);
        if (!copy && chosen is { } model && photo >= b * 2 / 5)
        {
            Picture(g, ImageOf(TileImage(model)), new(a, heading + 5, b, photo), 7);
            heading += photo + 12;
            y += photo + 12;
        }
        TextAt(g, chosen?.Title ?? "", new(a, heading, b, 29), 18, Ink, true);
        if (!tight) TextAt(g, chosen?.Detail ?? "", new(a, heading + 31, b, y - heading - 40), 13, Secondary, false, TextFormatFlags.WordBreak);
        Line(g, a, y - 7, a + b, y - 7, Border);
        int inputTop = tight ? 24 : 29;
        TextAt(g, "Nome do projeto", new(a, y, b, 23), 13, Ink, true);
        InputAt(g, title, new(a, y + inputTop, b, 37), "Meu projeto");
        y += step;
        TextAt(g, "Local", new(a, y, b, 23), 13, Ink, true);
        InputAt(g, directory, new(a, y + inputTop, b - 46, 37), "Pasta de projetos");
        Tool(g, "destination", new(a + b - 40, y + inputTop, 40, 37), "projects", () =>
        {
            string? path = app.PickFolder(directory.Text, "Escolher o local do projeto");
            if (path != null) directory.Text = path;
        }, size: 22);
        y += step;
        TextAt(g, "Formato", new(a, y, b, 23), 13, Ink, true);
        void Format(bool tree) { folder = tree; Invalidate(); }
        ButtonAt(g, "tree", new(a, y + inputTop, b / 2 - 4, 35), "Pasta", () => Format(true), "projects", active: folder);
        ButtonAt(g, "file", new(a + b / 2 + 4, y + inputTop, b - b / 2 - 4, 35), "Portátil", () => Format(false), "save", active: !folder);
        y += inputTop + 43;
        if (status.Top - y >= 26)
            TextAt(g, folder ? "Cenas, scripts e recursos separados." : "Um único arquivo .somnium.",
                new(a, y, b, 20), 13, Secondary);
        var issue = Validation(out string preview);
        string hint = issue == null ? preview : directory.Text;
        if (Tips.GetToolTip(directory) != hint) Tips.SetToolTip(directory, hint);
        Box(g, status, Field, issue == null ? Border : Warn, 6);
        if (issue != null)
            TextAt(g, issue, Rectangle.Inflate(status, -11, -5), 13, Warn, false, TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
        else
        {
            int middle = status.Top + status.Height / 2;
            Glyph(g, folder ? "projects" : "save", a + 11, middle - 9, Frost);
            TextAt(g, Path.GetFileName(preview), new(a + 38, middle - 22, b - 48, 22), 13, Ink, true);
            TextAt(g, Path.GetDirectoryName(preview) ?? "", new(a + 38, middle, b - 48, 21), 12, Secondary,
                false, TextFormatFlags.PathEllipsis | TextFormatFlags.VerticalCenter);
        }
        Line(g, split + 1, separator, Width, separator, Border);
        ButtonAt(g, "cancel", new(a, bottom, b - 158, 39), "Cancelar", () => Navigate(previous));
        ButtonAt(g, "create", new(a + b - 148, bottom, 148, 39), copy ? "Criar cópia" : "Criar projeto", TryCreate, "plus", true, enabled: issue == null);
    }
}
