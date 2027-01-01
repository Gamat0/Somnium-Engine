// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    const string BrowserFavoritesTip = "Favoritos do projeto   Alt + ↓";
    static bool IsBrowserSearch(BrowserLocation location) => location.Everywhere || location.Query != "";
    static string BrowserPinScope(BrowserLocation location) =>
        SearchesAllFolders(location.Folder, location.Everywhere, BrowserQuery.Parse(location.Query))
            ? "Assets" : FolderName(location.Folder);
    static string BrowserPinTitle(BrowserLocation location) =>
        IsBrowserSearch(location) ? "Salvar pesquisa como…" : "Salvar pasta como favorita…";
    static string ShortPinText(string text, int limit)
    {
        if (text.Length <= limit) return text;
        int end = limit - 1;
        return text[..(char.IsHighSurrogate(text[end - 1]) ? end - 1 : end)] + "…";
    }
    static string SuggestedPinName(BrowserLocation location)
    {
        if (location.Query == "") return location.Everywhere ? "Todos os recursos" : FolderName(location.Folder);
        string scope = BrowserPinScope(location);
        return ShortPinText(scope == "Assets" ? location.Query : scope + " · " + location.Query, 80);
    }
    BrowserBookmark? BrowserPinAt(BrowserLocation location) => browserPins.FirstOrDefault(p => p.Location == location);

    // O endereço identifica o favorito. Renomear conserva a posição na lista e
    // não cria outra entrada para os mesmos termos, pasta e escopo.
    void SaveBrowserPin(BrowserLocation location, string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return;
        name = name.Trim();
        if (name.Length > 80) throw new InvalidOperationException("Use um título com até 80 caracteres.");
        if (location.Query.Length > 512) throw new InvalidOperationException("Use até 512 caracteres para salvar uma pesquisa.");
        var pins = browserPins.ToList();
        int index = pins.FindIndex(p => p.Location == location);
        if (index < 0) pins.Insert(0, new(name, location));
        else
        {
            if (pins[index].Name == name) return;
            pins[index] = new(name, location);
        }
        CommitBrowserPins(pins);
    }
    void NameBrowserPin(BrowserLocation location)
    {
        var existing = BrowserPinAt(location);
        string title = IsBrowserSearch(location) ? "Nome da pesquisa favorita" : "Nome da pasta nos favoritos";
        SaveBrowserPin(location, Ask(this, title, existing?.Name ?? SuggestedPinName(location)));
    }
    void RemoveBrowserPin(BrowserBookmark pin) => CommitBrowserPins(browserPins.Where(p => p != pin).ToList());
    void ToggleBrowserPin() => ToggleBrowserPin(BrowserAddress);
    void ToggleBrowserPin(BrowserLocation location)
    {
        if (BrowserPinAt(location) is { } pin) RemoveBrowserPin(pin);
        else SaveBrowserPin(location, SuggestedPinName(location));
    }
    void BrowserPinMenu(BrowserBookmark pin) => MenuAt([
        ("Abrir favorito", () => NavigateProject(pin.Location)),
        ("Renomear favorito…", () => NameBrowserPin(pin.Location)),
        ("Remover dos favoritos", () => RemoveBrowserPin(pin))
    ]);

    // O menu se ancora na barra também quando aberto pelo teclado. As ações
    // atuam sobre o endereço corrente, sem forçar a exibição da árvore.
    ContextMenuStrip CreateBrowserFavoritesMenu()
    {
        var menu = new ContextMenuStrip
        {
            AccessibleName = "Favoritos do projeto", ShowImageMargin = false, ShowItemToolTips = true,
            Font = Face(13), BackColor = Chrome.Head, ForeColor = Chrome.Light,
            Renderer = new DarkMenuRenderer(), Padding = new Padding(1, 3, 1, 3)
        };
        void Add(string label, Action run, string scope = "", string? tip = null)
        {
            var item = new ToolStripMenuItem(label.Replace("&", "&&"))
            {
                ToolTipText = tip ?? label, ShortcutKeyDisplayString = scope
            };
            item.Click += (_, _) => bottom.Guard(run);
            menu.Items.Add(item);
        }
        var address = BrowserAddress;
        var active = BrowserPinAt(address);
        if (active == null) Add(BrowserPinTitle(address), () => NameBrowserPin(address));
        else
        {
            Add("Renomear favorito…", () => NameBrowserPin(address));
            Add("Remover dos favoritos", () => RemoveBrowserPin(active));
        }
        foreach (bool searches in new[] { true, false })
        {
            var group = browserPins.Where(p => IsBrowserSearch(p.Location) == searches).ToList();
            if (group.Count == 0) continue;
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem(searches ? "Pesquisas salvas" : "Pastas favoritas") { Enabled = false });
            foreach (var pin in group)
            {
                string scope = BrowserPinScope(pin.Location);
                string origin = FolderName(pin.Location.Folder);
                string detail = scope == origin ? scope : scope + "   ·   Pasta de origem " + origin;
                string label = (pin == active ? "✓   " : "     ") + ShortPinText(pin.Name, 44);
                string tip = pin.Name + "\n" + detail + (pin.Location.Query == "" ? "" : "\n" + pin.Location.Query);
                Add(label, () => NavigateProject(pin.Location), scope, tip);
            }
        }
        if (!assetTree || !favoritesOpen || folderOffset > 0)
        {
            menu.Items.Add(new ToolStripSeparator());
            Add("Mostrar favoritos na árvore", () =>
            {
                assetTree = favoritesOpen = true; folderOffset = 0; ArrangeBrowser(); bottom.Invalidate();
            });
        }
        return menu;
    }
    void ShowBrowserFavorites()
    {
        if (busy) return;
        var menu = CreateBrowserFavoritesMenu();
        menu.Closed += (_, _) => { if (!IsDisposed) BeginInvoke(menu.Dispose); };
        menu.Show(bottom, new Point(bottom.Width - 2, 45), ToolStripDropDownDirection.BelowLeft);
    }
}
