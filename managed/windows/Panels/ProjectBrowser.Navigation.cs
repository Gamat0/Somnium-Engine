// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    int lastGridSize = 58, lastListSize = 16;
    bool hasBrowserZoom;
    string BrowserZoomPath => Path.Combine(Documents, "Preferencias", "ZoomProjeto.json");
    sealed record BrowserZoom(int Size, int Grid, int List);

    void RestoreBrowserZoom()
    {
        // A escolha do usuário prevalece sobre a escala do layout inicial.
        string path = BrowserZoomPath;
        try
        {
            if (!File.Exists(path) || new FileInfo(path).Length > 4096) return;
            var zoom = JsonSerializer.Deserialize<BrowserZoom>(File.ReadAllText(path));
            if (zoom is not { Size: >= 16 and <= 78, Grid: >= 32 and <= 78, List: >= 16 and < 32 }) return;
            lastGridSize = zoom.Grid;
            lastListSize = zoom.List;
            hasBrowserZoom = true;
            SetAssetSpacing(zoom.Size);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        { Log("Não foi possível ler o zoom do painel Projeto. " + ex.Message, true); }
    }

    void SaveBrowserZoom()
    {
        if (player || covers) return;
        string path = BrowserZoomPath, temp = path + "." + Id() + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            try
            {
                File.WriteAllText(temp, JsonSerializer.Serialize(new BrowserZoom(assetSpacing, lastGridSize, lastListSize)));
                File.Move(temp, path, true);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { Log("O zoom do painel Projeto vale só para esta sessão. " + ex.Message, true); }
    }

    void RestoreBrowserLayout(JsonObject data)
    {
        assetSpacing = Math.Clamp((int)data.N("assetSpacing", 16), 16, 78);
        assetTree = data.B("assetTree", true);
        lastGridSize = assetSpacing >= 32 ? assetSpacing : Math.Clamp((int)data.N("lastGridSize", 58), 32, 78);
        lastListSize = assetSpacing < 32 ? assetSpacing : Math.Clamp((int)data.N("lastListSize", 16), 16, 31);
        browserSort = (BrowserSort)Math.Clamp((int)data.N("browserOrder"), 0, (int)BrowserSort.Type);
        descending = data.B("descending");
        folderFraction = Math.Clamp((float)data.N("folderFraction", .187), .12f, .6f);
        if (tab == 1) bottom.Offset = 0;
    }

    readonly record struct BrowserLayout(int Left, int Top, int Width, int Height, int Columns, int CellWidth, int CellHeight, int IconSize)
    {
        public bool Tiles => IconSize >= 32;
        public int RowsPerPage => Math.Max(1, Height / CellHeight);
        public int ContentHeight(int count) => (count + Columns - 1) / Columns * CellHeight;
    }
    BrowserLayout ProjectLayout()
    {
        const int y = 66;
        int x = folderWidth + 1;
        int w = Math.Max(1, bottom.Width - x);
        int h = Math.Max(0, bottom.Height - y - 21);
        bool tiles = assetSpacing >= 32;
        int icon = tiles ? assetSpacing : Math.Min(19, assetSpacing);
        int columns = tiles ? Math.Max(1, (w - 12) / Math.Max(94, assetSpacing + 42)) : 1;
        return new(x, y, w, h, columns, Math.Max(1, (w - 12) / columns),
            tiles ? assetSpacing + 31 : Math.Max(18, assetSpacing), icon);
    }
    int CurrentEntryIndex(List<ProjectEntry> entries)
    {
        if (selectedAsset == "") return -1;
        if (projectFocusId == selectedAsset && projectFocusKind != "")
        {
            int exact = entries.FindIndex(e => e.Id == selectedAsset && e.Kind == projectFocusKind);
            if (exact >= 0) return exact;
        }
        return entries.FindIndex(e => e.Id == selectedAsset);
    }
    void RevealProjectItem(int index, BrowserLayout layout)
    {
        if (index < 0 || layout.Height <= 0) return;
        int top = index / layout.Columns * layout.CellHeight;
        if (top < bottom.Offset || layout.Height < layout.CellHeight) bottom.Offset = top;
        else if (top + layout.CellHeight > bottom.Offset + layout.Height)
            bottom.Offset = top + layout.CellHeight - layout.Height;
    }
    void ChooseAssetSpacing(int size, bool end = true)
    {
        SetAssetSpacing(size, preview: !end);
        if (!end) return;
        hasBrowserZoom = true;
        SaveBrowserZoom();
    }
    void SetAssetSpacing(int size, bool preview = false)
    {
        assetSpacing = Math.Clamp(size, 16, 78);
        // Cruzar a fronteira entre lista e grade durante o arrasto não troca a outra preferência.
        if (!preview)
        {
            if (assetSpacing >= 32) lastGridSize = assetSpacing;
            else lastListSize = assetSpacing;
        }
        if (tab != 1) return;
        var items = VisibleProjectItems();
        var layout = ProjectLayout();
        RevealProjectItem(CurrentEntryIndex(items), layout);
        bottom.Clamp(layout.ContentHeight(items.Count), layout.Height);
        bottom.Invalidate();
    }
    void BrowseToEntry(ProjectEntry item)
    {
        if (item.Kind == "folder") { ShowFolder(item.Id); return; }
        ShowFolder(item.Kind);
        SelectFile(item);
        RevealProjectItem(CurrentEntryIndex(VisibleProjectItems()), ProjectLayout());
    }
    void ToggleAssetTree()
    {
        assetTree = !assetTree; ArrangeBrowser();
        if (tab == 1) RevealProjectItem(CurrentEntryIndex(VisibleProjectItems()), ProjectLayout());
        bottom.Invalidate();
    }
    void ProjectPanelOptions()
    {
        var options = new List<(string, Action)> { ("Abrir pasta no Explorador", OpenCurrentDirectory) };
        if (tab == 1)
        {
            options.Add((assetTree ? "Ocultar árvore de pastas" : "Mostrar árvore de pastas", ToggleAssetTree));
            options.Add(("Pesquisar no projeto", () => { ScopeBrowser(true); assetFilter.Focus(); assetFilter.SelectAll(); }));
            options.Add(("Filtrar por tipo…", TypeFilterMenu));
            options.Add(("Ordenar recursos…", BrowserSortMenu));
            var address = BrowserAddress;
            var pin = BrowserPinAt(address);
            options.Add((pin == null ? BrowserPinTitle(address) : "Renomear favorito…", () => NameBrowserPin(address)));
            if (pin != null) options.Add(("Remover dos favoritos", () => RemoveBrowserPin(pin)));
            options.Add((BrowserFavoritesTip, ShowBrowserFavorites));
            var items = VisibleProjectItems();
            int index = CurrentEntryIndex(items);
            if (index >= 0)
            {
                var item = items[index];
                options.Add(("Mostrar na pasta", () => BrowseToEntry(item)));
                options.Add(("Copiar caminho lógico", () => Clipboard.SetText(DisplayPath(item))));
            }
        }
        options.Add(("Abrir Profiler", ShowProfiler)); options.Add(("Fechar painel", () => TogglePane("project")));
        MenuAt(options);
    }
    void BindProjectKeys()
    {
        bottom.PreviewKeyDown += (_, e) =>
        {
            if (tab == 1 && e.KeyCode is Keys.Up or Keys.Down or Keys.Left or Keys.Right or Keys.Return or Keys.Back or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown)
                e.IsInputKey = true;
        };
        assetFilter.PreviewKeyDown += (_, e) =>
        {
            if (tab == 1 && e.KeyCode is Keys.Enter or Keys.Up or Keys.Down)
                e.IsInputKey = true;
        };
    }

    // Usa os fluxos de validação e histórico do editor. Operações sem ação direta
    // abrem o menu do recurso, inclusive a exclusão, que pede confirmação.
    void ProjectItemKey(ProjectEntry item, Keys key)
    {
        if (key == Keys.F2)
        {
            switch (item.Kind)
            {
                case "materials":
                    var name = MaterialName(item.Label, item.Id);
                    if (name != null && name != item.Label) Change(() => item.Data["name"] = name);
                    return;
                case "scenes":
                    var sceneName = Ask(this, "Nome da cena", item.Label);
                    if (!string.IsNullOrWhiteSpace(sceneName)) SetText(item.Data, "name", sceneName);
                    return;
                case "prefabs": RenamePrefab(item.Id); return;
                case "scripts" or "textures" or "models" or "audio": ManageAsset(item.Id); return;
            }
        }
        if (key == (Keys.Control | Keys.D))
        {
            if (item.Kind == "materials") { AddSurface(item.Data); return; }
            if (item.Kind == "scenes") { DuplicateScene(item.Data); return; }
        }
        AssetMenu(item);
    }

    bool ProjectBrowserKey(Keys key)
    {
        if (tab != 1 || !bottom.Visible || !bottom.ContainsFocus || !CanEdit) return false;
        if (key == (Keys.Control | Keys.F)) { assetFilter.Focus(); assetFilter.SelectAll(); return true; }
        if (key == (Keys.Alt | Keys.Down)) { ShowBrowserFavorites(); return true; }
        if (key == (Keys.Alt | Keys.Left)) { MoveInBrowser(false); return true; }
        if (key == (Keys.Alt | Keys.Right)) { MoveInBrowser(true); return true; }
        if (key == Keys.Escape)
        {
            if (assetFilter.Text != "" || filterAll) NavigateProject(new(folder, "", false));
            else view.Focus();
            return true;
        }
        bool typing = assetFilter.Focused;
        if (typing && key is not (Keys.Down or Keys.Up or Keys.Enter)) return false;
        if (key == Keys.Back)
        {
            if (assetFilter.Text != "" || filterAll) NavigateProject(new(folder, "", false));
            else if (folder != "root") ShowFolder("root");
            return true;
        }
        if (key is not (Keys.Left or Keys.Right or Keys.Down or Keys.Up or Keys.Home or Keys.End or Keys.PageUp
            or Keys.PageDown or Keys.Enter or Keys.Apps or Keys.Delete or Keys.F2 or (Keys.Control | Keys.D))) return false;
        var items = VisibleProjectItems();
        int i = CurrentEntryIndex(items);
        if (key is Keys.Apps or Keys.Delete or Keys.F2 or (Keys.Control | Keys.D))
        {
            // Evita apagar, duplicar ou renomear o objeto da cena ao trabalhar nos arquivos.
            if (i >= 0) bottom.Guard(() => ProjectItemKey(items[i], key));
            return true;
        }
        if (items.Count == 0) return true;
        if (key == Keys.Enter && !typing && i >= 0) { bottom.Guard(() => OpenEntry(items[i])); return true; }
        var layout = ProjectLayout();
        int step = layout.Columns;
        int next = key switch
        {
            Keys.Home => 0,
            Keys.End => items.Count - 1,
            _ when i < 0 => key == Keys.Up ? items.Count - 1 : 0,
            Keys.Left => i - 1,
            Keys.Right => i + 1,
            Keys.Up => i - step,
            Keys.Down => i + step,
            Keys.PageDown => i + step * layout.RowsPerPage,
            Keys.PageUp => i - step * layout.RowsPerPage,
            _ => i
        };
        next = Math.Clamp(next, 0, items.Count - 1);
        bottom.Focus();
        SelectFile(items[next]);
        RevealProjectItem(next, layout);
        return true;
    }
}
