// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    static readonly Color browserGold = Hex("#E9BE64"), browserFolder = Hex("#D9B779");
    void CompactBrowserMenu()
    {
        var choices = new List<(string, Action)>();
        if (CanEdit)
        {
            choices.Add(("Criar ou importar", AssetsMenu));
            choices.Add(("Importar recurso", ImportFile));
        }
        if (browserPast.Count > 0) choices.Add(("Voltar   Alt + ←", () => MoveInBrowser(false)));
        if (browserFuture.Count > 0) choices.Add(("Avançar   Alt + →", () => MoveInBrowser(true)));
        choices.Add((SearchEverywhere ? "Pesquisar na pasta atual" : "Pesquisar em todas as pastas", () => ScopeBrowser(!SearchEverywhere)));
        MenuAt(choices);
    }
    void DrawBrowserTools(Sheet s, BrowserBookmark? currentPin)
    {
        int x = 2;
        if (s.W < 342)
        {
            s.IconButton("more", new(x, 25, 25, 19), "Mais operações", CompactBrowserMenu);
            x += 29;
        }
        else
        {
            if (s.W >= 760)
            {
                s.Button("Criar", new(x, 25, 81, 19), "Criar ou importar", CanEdit ? AssetsMenu : null, symbol: "plus", drop: true);
                x += 84;
            }
            else
            {
                s.IconButton("plus", new(x, 25, 18, 19), "Criar ou importar", CanEdit ? AssetsMenu : null);
                s.IconButton("drop", new(x + 18, 25, 12, 19), "Mais operações", CanEdit ? AssetsMenu : null);
                x += 31;
            }
            s.IconButton("import", new(x, 25, 23, 19), "Importar recurso", CanEdit ? ImportFile : null);
            x += 24; s.Col(x, 28, 13); x += 3;
            s.IconButton("left", new(x, 25, 21, 19), "Voltar   Alt + ←", browserPast.Count == 0 ? null : () => MoveInBrowser(false));
            s.IconButton("next", new(x + 21, 25, 21, 19), "Avançar   Alt + →", browserFuture.Count == 0 ? null : () => MoveInBrowser(true));
            x += 45;
        }

        int available = assetFilter.Left - 18 - x - 5;
        void Scope(string label, int width, string tip, bool on, Action choose)
        {
            var area = new Rectangle(x, 25, width, 19);
            s.Fill(area, Chrome.Field, 2);
            s.Fill(Rectangle.Inflate(area, -1, -1), s.ControlFill(area, on, true), 2);
            s.Label(label, area, on || s.Hot(area) ? Color.White : Chrome.Text, 12, false, 1);
            s.Area(area, tip, choose);
        }
        bool all = SearchEverywhere;
        if (available >= 160)
        {
            s.Col(x, 28, 13); x += 7; available -= 7;
            if (available >= 238)
            {
                s.Label("Pesquisar em", new(x, 25, 80, 19), Chrome.Text, 12);
                x += 83; available -= 83;
            }
            int first = folder == "root" ? Math.Min(112, available / 2) : 53;
            string allLabel = folder != "root" ? "Assets" : first >= 100 ? "Todos os itens" : "Tudo";
            Scope(allLabel, first, "Pesquisar em todas as pastas", all, () => ScopeBrowser(true));
            x += first;
            Scope(folder == "root" ? "Pastas" : FolderName(folder), Math.Min(106, available - first),
                "Pesquisar na pasta atual", !all, () => ScopeBrowser(false));
        }
        else if (available >= 22 && s.W >= 342)
            s.IconButton("layers", new(x, 25, 22, 19), "Incluir todas as pastas", () => ScopeBrowser(!all), all);

        int toolsX = s.W - BrowserToolsWidth;
        if (s.W >= 400)
            s.Button("Tipo", new(toolsX, 25, 70, 19), "Filtrar por tipo", TypeFilterMenu, ActiveQuery.Typed, "filter", true);
        else s.IconButton("filter", new(toolsX, 25, 24, 19), "Filtrar por tipo", TypeFilterMenu, ActiveQuery.Typed);
        s.Col(s.W - 42, 28, 13, Chrome.Field);
        string sorting = browserSort switch { BrowserSort.Name => "Nome", BrowserSort.Type => "Tipo", _ => "Projeto" };
        var sortArea = new Rectangle(s.W - 78, 25, 35, 19);
        if (s.Hot(sortArea) || descending || browserSort != BrowserSort.Project)
            s.Fill(sortArea, s.Hot(sortArea) ? Chrome.Over : Chrome.Blue, 2);
        string symbol = browserSort switch { BrowserSort.Name => "A", BrowserSort.Type => "T", _ => "≡" };
        s.Label(symbol + (descending ? " ↓" : " ↑"), sortArea, Chrome.Light, 12.5f, true, 1);
        s.Area(sortArea, "Ordenar por " + sorting, BrowserSortMenu);
        bool pinned = currentPin != null;
        s.IconButton("star", new(s.W - 40, 25, 22, 19), pinned ? "Remover dos favoritos" : "Salvar nos favoritos",
            ToggleBrowserPin, color: pinned ? browserGold : Chrome.Text, context: ShowBrowserFavorites);
        s.IconButton("drop", new(s.W - 18, 25, 16, 19), BrowserFavoritesTip, ShowBrowserFavorites);
    }

    void DrawFolders(Sheet s, BrowserBookmark? currentPin)
    {
        int height = s.H - 46, width = folderWidth - 1;
        if (height <= 0 || width < 32) return;
        const int rowH = 18;
        int extent = rowH * (2 + (favoritesOpen ? browserPins.Count : 0) + (rootOpen ? folders.Length : 0)) + 8;
        folderOffset = Math.Clamp(folderOffset, 0, Math.Max(0, extent - height));
        var state = s.G.Save();
        var tree = new Rectangle(0, 46, width, height);
        s.G.SetClip(tree);
        s.Fill(tree, Chrome.Body);
        int y = 46 - folderOffset, rowWidth = width - (extent > height ? 12 : 3);
        void Row(string label, string icon, Action click, int depth = 0, bool active = false, bool? open = null,
            Action? context = null, Action? fold = null, Color? tint = null, bool last = false, string? shortLabel = null)
        {
            int x = depth * 13 + 17;
            var r = new Rectangle(0, y, rowWidth, rowH);
            if (active || s.Hot(r)) s.Fill(r, BrowserRowColor(s, r, active));
            if (active) s.Fill(new(0, y, 3, rowH), Chrome.SelectionMark);
            if (depth > 0)
            {
                s.Col(x - 6, y, last ? rowH / 2 : rowH, Chrome.Button);
                s.Rule(x - 6, y + rowH / 2, 5, Chrome.Button);
            }
            if (open.HasValue) s.Icon(open.Value ? "drop" : "right", x - 16, y + 1, 15, Chrome.Text);
            s.Icon(icon, x, y + 1, 15, tint);
            var caption = new Rectangle(x + 18, y, r.Width - x - 20 - (depth == 0 && icon == "star" ? 20 : 0), rowH);
            s.Label(caption.Width < 111 && shortLabel != null ? shortLabel : label,
                caption, active ? Color.White : depth == 0 ? Chrome.Light : Chrome.Text, 12.5f, depth == 0);
            s.Area(r, label, click, context: context);
            if (fold != null) s.Area(new(0, y, 15, rowH), open == true ? "Recolher pastas" : "Expandir pastas", fold);
            y += rowH;
        }
        Row("Favoritos", "star", () => { favoritesOpen = !favoritesOpen; bottom.Invalidate(); },
            open: favoritesOpen, tint: browserGold, context: ShowBrowserFavorites);
        var action = new Rectangle(rowWidth - 20, y - rowH, 19, rowH);
        if (currentPin == null)
        {
            var address = BrowserAddress;
            s.IconButton("plus", action, BrowserPinTitle(address), () => NameBrowserPin(address));
        }
        else s.IconButton("dots", action, "Opções do favorito atual", () => BrowserPinMenu(currentPin));
        if (favoritesOpen)
            foreach (var pin in browserPins)
            {
                var target = pin.Location;
                var info = folders.FirstOrDefault(f => f.Id == target.Folder);
                bool query = IsBrowserSearch(target);
                string? compact = !query && info != null && pin.Name == "Todos os " + info.Name.ToLowerInvariant() ? info.Name : null;
                Row(pin.Name, query ? "search" : info?.Icon ?? "folder", () => NavigateProject(target), 1,
                    pin == currentPin && query, context: () => BrowserPinMenu(pin), tint: query ? Chrome.Active : Chrome.Text,
                    last: ReferenceEquals(pin, browserPins[^1]), shortLabel: compact);
            }
        y += 4; s.Rule(9, y, width - 22); y += 4;
        Row("Assets", rootOpen ? "open" : "folder", () => { rootOpen = true; ShowFolder("root"); }, 0, folder == "root", rootOpen,
            fold: () => { rootOpen = !rootOpen; bottom.Invalidate(); }, tint: browserFolder);
        if (rootOpen)
            foreach (var f in folders)
                Row(f.Name, f.Id == folder ? "open" : "folder", () => ShowFolder(f.Id), 1, folder == f.Id,
                    tint: browserFolder, last: f == folders[^1]);
        s.G.Restore(state);
        s.Col(width, 46, height, Chrome.Border);
        s.Scrollbar(new(width - 11, 46, 11, height), extent, folderOffset, v => { folderOffset = v; bottom.Invalidate(); });
        s.Area(new(width - 2, 46, 5, height), "Ajustar pastas", null, slide: (a, b, done) =>
        {
            folderFraction = Math.Clamp((float)b.X / s.W, .12f, .6f); ArrangeBrowser(); bottom.Invalidate();
        }, cursor: Cursors.VSplit);
    }

    void ProjectFolderMenu() => MenuAt(folders.Select(f =>
        ((folder == f.Id ? "✓   " : "") + f.Name, (Action)(() => ShowFolder(f.Id)))));

    void DrawBrowserAddress(Sheet s, BrowserLayout layout, int total, BrowserBookmark? currentPin)
    {
        int x = layout.Left;
        s.Fill(new(x, 46, layout.Width, 20), Chrome.Row);
        s.Rule(x, 65, layout.Width);
        var rootArea = new Rectangle(x + 2, 46, 50, 19);
        if (s.Hot(rootArea)) s.Fill(rootArea, Chrome.Button, 2);
        s.Label("Assets", rootArea, folder == "root" || s.Hot(rootArea) ? Chrome.Light : Chrome.Text,
            12.5f, folder == "root" && !SearchEverywhere, 1);
        s.Area(rootArea, "Todas as pastas", () => ShowFolder("root"), context: ProjectFolderMenu);
        x = rootArea.Right;
        var choose = new Rectangle(x, 46, 18, 19);
        if (s.Hot(choose)) s.Fill(choose, Chrome.Button, 2);
        s.Icon(s.Hot(choose) || folder == "root" && !SearchEverywhere ? "drop" : "next", x + 2, 49, 13);
        s.Area(choose, "Ir para a pasta", ProjectFolderMenu);
        x = choose.Right + 2;
        bool searching = assetFilter.Text.Trim() != "";
        string current = SearchEverywhere ? searching ? layout.Width > 330 ? "Resultados da pesquisa" : "Resultados" : "Todos os recursos"
            : folder == "root" ? "" : FolderName(folder);
        if (currentPin != null && IsBrowserSearch(currentPin.Location))
        {
            var saved = new Rectangle(x, 46, s.W - x - 84, 19);
            if (s.Hot(saved)) s.Fill(saved, Chrome.Button, 2);
            s.Icon("search", x, 48, 15, browserGold);
            string title = SearchEverywhere || currentPin.Name.StartsWith(current + " · ", StringComparison.Ordinal)
                ? currentPin.Name : current + "   ·   " + currentPin.Name;
            s.Label(title, new(x + 18, 46, saved.Width - 18, 19), Chrome.Light, 12.5f, true);
            s.Area(saved, "Pesquisa favorita   ·   " + title, ShowBrowserFavorites, context: () => BrowserPinMenu(currentPin));
        }
        else if (current != "")
        {
            var label = new Rectangle(x, 46, s.W - x - 84, 19);
            s.Label(current, label, Chrome.Light, 12.5f, true);
            if (!SearchEverywhere) s.Area(label, "Ir para a pasta", ProjectFolderMenu);
        }
        string count = total + (total == 1 ? " item" : " itens");
        s.Label(count, new(s.W - 83, 46, 73, 19), Chrome.Quiet, 12, false, 2);
    }

    // Amostra leve em GDI+. O Inspetor continua exibindo a prévia completa via Direct3D.
    static void DrawBrowserMaterial(Sheet s, ProjectEntry entry, int x, int y, int size)
    {
        string code = entry.Data.S("color");
        if (code.Length != 7 || code[0] != '#' || !int.TryParse(code.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int rgb))
        { s.Icon("material", x, y, size); return; }
        var albedo = Color.FromArgb(255, Color.FromArgb(rgb));
        Color Mix(double at) => Color.FromArgb((int)(at * albedo.R), (int)(at * albedo.G), (int)(at * albedo.B));
        var bounds = new RectangleF(x + 1, y + 1, size - 2, size - 2);
        var state = s.G.Save(); s.G.SmoothingMode = SmoothingMode.AntiAlias;
        using var sphere = new GraphicsPath(); sphere.AddEllipse(bounds);
        using var light = new PathGradientBrush(sphere)
        {
            CenterPoint = new PointF(x + .37f * size, y + .28f * size),
            CenterColor = albedo,
            SurroundColors = [entry.Data.B("unlit") ? albedo : Mix(.38)],
            FocusScales = new(.24f, .24f)
        };
        s.G.FillPath(light, sphere);
        using var rim = new Pen(Color.FromArgb(65, Color.White));
        s.G.DrawPath(rim, sphere);
        if (!entry.Data.B("unlit"))
        {
            float gloss = (float)Math.Clamp(1 - entry.Data.N("roughness", .5), 0, 1);
            float radius = (.12f - gloss * .06f) * size;
            using var reflection = new SolidBrush(Color.FromArgb(35 + (int)(gloss * 170), Color.White));
            s.G.FillEllipse(reflection, x + .33f * size - radius, y + .27f * size - radius, radius * 2, radius * 1.65f);
        }
        s.G.Restore(state);
    }

    static void DrawBrowserScript(Sheet s, int x, int y, int size)
    {
        int left = x + size / 9, top = y + 1, right = x + size - size / 9, bottom = y + size - 2;
        int fold = size / 5;
        Point[] sheet = [new(left, top), new(right - fold, top), new(right, top + fold), new(right, bottom), new(left, bottom)];
        using var paper = new SolidBrush(Chrome.Head);
        using var outline = new Pen(Chrome.Quiet);
        using var corner = new SolidBrush(Chrome.Quiet);
        s.G.FillPolygon(paper, sheet);
        s.G.DrawPolygon(outline, sheet);
        Point[] flap = [sheet[1], sheet[2], new(right - fold, top + fold)];
        s.G.FillPolygon(corner, flap);
        s.Icon("script", left + 1, y + size / 6, right - left - 2);
    }

    Color BrowserRowColor(Sheet s, Rectangle r, bool active) =>
        active ? s.Hot(r) ? Chrome.ToggleHover : bottom.ContainsFocus ? Chrome.Blue : Chrome.SecondarySelection
            : s.Down(r) ? Chrome.Pressed : Chrome.Button;

    void DrawProjectItem(Sheet s, ProjectEntry item, BrowserLayout layout, Rectangle bounds, bool active)
    {
        bool hot = s.Hot(bounds);
        Color selection = BrowserRowColor(s, bounds, active);
        if (layout.Tiles)
        {
            if (active || hot) s.Fill(Rectangle.Inflate(bounds, -2, -2), active ? Chrome.SecondarySelection : Chrome.Head, 3);
            if (active) s.Fill(new(bounds.X + 4, bounds.Y + 2, bounds.Width - 8, 2), Chrome.SelectionMark);
        }
        else if (active || hot)
        {
            s.Fill(bounds, selection);
            if (active) s.Fill(new(bounds.X, bounds.Y, 3, bounds.Height), Chrome.SelectionMark);
        }
        int size = layout.IconSize;
        int x = bounds.X + (layout.Tiles ? (layout.CellWidth - size) / 2 : 9);
        int y = bounds.Y + (layout.Tiles ? 5 : (layout.CellHeight - size) / 2);
        if (item.Kind == "materials") DrawBrowserMaterial(s, item, x, y, size);
        else if (layout.Tiles && item.Kind == "scripts") DrawBrowserScript(s, x, y, size);
        else if (layout.Tiles && item.Kind == "models" && ModelThumb(item) is Bitmap preview)
        {
            var state = s.G.Save();
            s.G.InterpolationMode = InterpolationMode.HighQualityBicubic;
            s.G.PixelOffsetMode = PixelOffsetMode.Half;
            s.G.DrawImage(preview, new Rectangle(x, y, size, size));
            s.G.Restore(state);
        }
        else if (layout.Tiles && item.Kind == "textures" && Thumb(item.Data) is Bitmap image)
        {
            double scale = Math.Min(size / (double)image.Width, size / (double)image.Height);
            int w = Math.Max(1, (int)(image.Width * scale)), h = Math.Max(1, (int)(image.Height * scale));
            var r = new Rectangle(x + (size - w) / 2, y + (size - h) / 2, w, h);
            using var checks = new HatchBrush(HatchStyle.LargeCheckerBoard, Chrome.Head, Chrome.Button);
            s.G.FillRectangle(checks, r);
            s.G.DrawImage(image, r);
            s.Box(Rectangle.Inflate(r, 1, 1), Chrome.Line);
        }
        else
        {
            int pixels = layout.Tiles && item.Kind != "folder" ? Math.Max(24, size * 4 / 5) : size;
            int shift = (size - pixels) / 2;
            s.Icon(item.Symbol, x + shift, y + shift, pixels, item.Kind == "folder" ? browserFolder : null);
            if (layout.Tiles && item.Kind == "folder" && folders.FirstOrDefault(f => f.Id == item.Id) is Folder info)
            {
                int badge = Math.Clamp(size / 3, 14, 23);
                var r = new Rectangle(x + size - badge - 3, y + size - badge - 4, badge + 2, badge + 2);
                s.Fill(r, Chrome.Head, 3);
                s.Icon(info.Icon, r.X + 1, r.Y + 1, badge, Chrome.Light);
            }
        }
        int meta = layout.Tiles || layout.CellWidth < 270 ? 0 : Math.Min(180, layout.CellWidth / 3);
        var name = layout.Tiles ? new Rectangle(bounds.X + 2, y + size + 2, layout.CellWidth - 4, 21)
            : new Rectangle(x + size + 5, bounds.Y, layout.CellWidth - size - 17 - meta, layout.CellHeight);
        if (active && layout.Tiles) s.Fill(name, selection, 3);
        s.Label(item.Label, name, active ? Color.White : hot ? Chrome.Light : Chrome.Text, 12.5f, false, layout.Tiles ? 1 : 0);
        if (meta > 0)
        {
            string detail = item.Kind switch
            {
                "materials" => item.Data.S("color").ToUpperInvariant(),
                "scenes" => item.Data.S("mode"),
                _ => ""
            };
            if (detail != "" && meta > 130)
                s.Label(detail, new(bounds.Right - meta, bounds.Y, meta - 87, layout.CellHeight), active ? Chrome.Light : Chrome.Quiet, 11.5f);
            s.Label(EntryType(item), new(bounds.Right - 83, bounds.Y, 75, layout.CellHeight), active ? Chrome.Light : Chrome.Quiet, 11.5f, false, 2);
        }
        s.Area(bounds, item.Label, () => SelectFile(item), () => OpenEntry(item), () => AssetMenu(item),
            CanEdit && item.Kind != "folder" ? (a, b, end) => DropAsset(item, b, end) : null);
    }

    void DrawProjectFooter(Sheet s, BrowserLayout layout, ProjectEntry? item)
    {
        int x = layout.Left, y = s.H - 21;
        s.Fill(new(x, y, layout.Width, 21), Chrome.Head);
        s.Rule(x, y, layout.Width);
        string path = item == null ? SearchEverywhere || folder == "root" ? "Assets" : "Assets/" + FolderName(folder)
            : DisplayPath(item);
        if (item?.Kind == "materials") DrawBrowserMaterial(s, item, x + 4, y + 3, 15);
        else if (item == null || item.Kind == "folder") s.Icon("folder", x + 4, y + 3, 15, browserFolder);
        else s.Icon(item.Symbol, x + 4, y + 3, 15);
        var pathArea = new Rectangle(x + 21, y, layout.Width - 158, 21);
        s.Label(path, pathArea, item != null && s.Hot(pathArea) ? Chrome.Active : Chrome.Text, 12);
        if (item != null)
        {
            s.Area(pathArea, path + "   ·   Mostrar na pasta", () => BrowseToEntry(item),
                context: () => MenuAt([("Mostrar na pasta", () => BrowseToEntry(item)), ("Copiar caminho lógico", () => Clipboard.SetText(path))]));
        }
        int rail = s.W - 75;
        s.Col(rail - 60, y + 4, 14, Chrome.Field);
        var list = new Rectangle(rail - 55, y + 1, 23, 19);
        if (!layout.Tiles || s.Hot(list)) s.Fill(list, !layout.Tiles ? Chrome.Blue : Chrome.Over, 2);
        for (int i = 0; i < 3; i++)
        {
            s.Fill(new(list.X + 5, list.Y + 5 + i * 4, 2, 2), Chrome.Light);
            s.Rule(list.X + 9, list.Y + 5 + i * 4, 9, Chrome.Light);
        }
        s.Area(list, "Exibir em lista", () => ChooseAssetSpacing(lastListSize));
        s.IconButton("grid", new(rail - 30, y + 1, 22, 19), "Exibir em grade", () => ChooseAssetSpacing(lastGridSize), layout.Tiles);
        var slider = new Rectangle(rail - 6, y + 1, 75, 19);
        int offset = assetSpacing - 16;
        s.Fill(new(rail, y + 9, 62, 3), Chrome.Field);
        s.Fill(new(rail, y + 9, offset, 3), Chrome.Active);
        Round(s.G, Chrome.Field, new(rail - 5 + offset, y + 5, 11, 11), 6);
        Round(s.G, s.Hot(slider) ? Color.White : Chrome.Light, new(rail - 4 + offset, y + 6, 9, 9), 5);
        s.Area(slider, "Tamanho das miniaturas", () => ChooseAssetSpacing(16 + bottom.MouseAt.X - rail),
            slide: (a, b, end) => ChooseAssetSpacing(16 + b.X - rail, end), cursor: Cursors.SizeWE);
    }
}
