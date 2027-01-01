// SPDX-License-Identifier: MIT
using System.Security.Cryptography;
using System.Text;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    // As pesquisas se referem à organização lógica da Somnium. Não criam ou movem
    // arquivos e não entram no histórico de edição nem no pacote exportado.
    sealed record BrowserType(string Id, string Token, string Title, params string[] Aliases);
    static readonly BrowserType[] browserTypes = [
        new("materials", "Material", "Material", "materiais", "mat"),
        new("textures", "Texture2D", "Textura", "texture", "texturas", "image", "imagem", "sprite"),
        new("scripts", "Script", "Script C#", "scripts", "monoscript", "c#", "cs"),
        new("models", "Model", "Modelo", "modelos", "mesh", "malha", "glb"),
        new("prefabs", "Prefab", "Prefab", "prefabs"),
        new("scenes", "Scene", "Cena", "sceneasset", "cenas"),
        new("audio", "AudioClip", "Áudio", "audio", "som"),
        new("animation", "Animation", "Animação", "animator", "animações"),
        new("interface", "UI", "Interface", "canvas", "hud"),
        new("lessons", "Tutorial", "Tutorial", "tutoriais", "aula")
    ];
    static readonly Dictionary<string, string> browserAliases = BuildBrowserAliases();
    static Dictionary<string, string> BuildBrowserAliases()
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var t in browserTypes)
            foreach (var word in t.Aliases.Append(t.Token).Append(t.Id).Append(t.Title))
                result[BrowserWord(word)] = t.Id;
        return result;
    }
    static string BrowserWord(string word)
    {
        if (word.Length > 48 || word.Any(char.IsSurrogate)) return "";
        return new string(word.Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray()).ToLowerInvariant();
    }
    sealed record BrowserQuery(string Text, HashSet<string> Types, bool Typed)
    {
        public static BrowserQuery Parse(string query)
        {
            var words = new List<string>();
            var types = new HashSet<string>();
            bool typed = false;
            foreach (string word in query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            {
                int colon = word.IndexOf(':');
                if (colon > 0 && word[..colon].ToLowerInvariant() is "t" or "type" or "tipo")
                {
                    typed = true;
                    if (browserAliases.TryGetValue(BrowserWord(word[(colon + 1)..]), out var type)) types.Add(type);
                }
                else words.Add(word);
            }
            return new(string.Join(' ', words), types, typed);
        }
    }

    enum BrowserSort { Project, Name, Type }
    BrowserSort browserSort;
    BrowserQuery currentQuery = BrowserQuery.Parse("");
    string? lastQueryText;
    BrowserQuery ActiveQuery
    {
        get
        {
            if (lastQueryText != assetFilter.Text)
            {
                lastQueryText = assetFilter.Text;
                currentQuery = BrowserQuery.Parse(lastQueryText);
            }
            return currentQuery;
        }
    }
    static string FolderName(string id) => folders.FirstOrDefault(f => f.Id == id)?.Name ?? "Assets";
    static string EntryType(ProjectEntry e) => e.Kind == "folder" ? "Pasta"
        : browserTypes.FirstOrDefault(t => t.Id == e.Kind)?.Title ?? "";
    static string DisplayPath(ProjectEntry e)
    {
        var extension = e.Kind switch { "materials" => ".mat", "prefabs" => ".prefab", _ => "" };
        var where = e.Kind == "folder" ? "Assets" : "Assets/" + FolderName(e.Kind);
        return where + "/" + e.Label + (e.Label.EndsWith(extension, StringComparison.OrdinalIgnoreCase) ? "" : extension);
    }
    static bool SearchesAllFolders(string folder, bool all, BrowserQuery query) =>
        all || query.Typed || folder == "root" && query.Text != "";
    bool SearchEverywhere => SearchesAllFolders(folder, filterAll, ActiveQuery);
    static readonly StringComparer browserComparer = StringComparer.Create(CultureInfo.GetCultureInfo("pt-BR"), true);
    List<ProjectEntry> VisibleProjectItems()
    {
        var query = ActiveQuery;
        IEnumerable<ProjectEntry> matches = SearchEverywhere
            ? folders.Where(f => !query.Typed || query.Types.Contains(f.Id)).SelectMany(f => Entries(f.Id))
            : Entries(folder);
        if (query.Text.Length > 0) matches = matches.Where(e => SearchMatch(e.Label, query.Text));
        matches = browserSort switch
        {
            BrowserSort.Name => matches.OrderBy(e => e.Label, browserComparer),
            BrowserSort.Type => matches.OrderBy(EntryType, browserComparer).ThenBy(e => e.Label, browserComparer),
            _ => matches
        };
        var result = matches.ToList();
        if (descending) result.Reverse();
        return result;
    }

    sealed record BrowserLocation(string Folder, string Query, bool Everywhere);
    sealed record BrowserPlace(BrowserLocation Location, string Asset, string Kind, int Offset);
    sealed record BrowserBookmark(string Name, BrowserLocation Location);
    readonly List<BrowserPlace> browserPast = [], browserFuture = [];
    readonly List<BrowserBookmark> browserPins = [];
    string projectQuery = "", projectFocusId = "", projectFocusKind = "";
    int previousProjectOffset;
    BrowserLocation BrowserAddress => new(folder, tab == 1 ? assetFilter.Text.Trim() : projectQuery.Trim(), filterAll);
    BrowserPlace CurrentPlace() => new(BrowserAddress, selectedAsset,
        selectedAsset == projectFocusId ? projectFocusKind : "", tab == 1 ? bottom.Offset : previousProjectOffset);

    static void PushPlace(List<BrowserPlace> list, BrowserPlace place)
    {
        if (list.Count > 0 && list[^1].Location == place.Location) list[^1] = place;
        else list.Add(place);
        if (list.Count > 64) list.RemoveAt(0);
    }
    void NavigateProject(BrowserLocation next)
    {
        if (next != BrowserAddress)
        {
            PushPlace(browserPast, CurrentPlace());
            browserFuture.Clear();
        }
        RestorePlace(new(next, "", "", 0));
    }
    void MoveInBrowser(bool forward)
    {
        var from = forward ? browserFuture : browserPast;
        if (from.Count == 0) return;
        PushPlace(forward ? browserPast : browserFuture, CurrentPlace());
        var place = from[^1];
        from.RemoveAt(from.Count - 1);
        RestorePlace(place);
    }
    void RestorePlace(BrowserPlace place)
    {
        folder = place.Location.Folder;
        filterAll = place.Location.Everywhere;
        selectedAsset = projectFocusId = place.Asset;
        projectFocusKind = place.Kind;
        if (folder != "root") rootOpen = true;
        if (tab != 1 || !showProject) ShowTab(1);
        assetFilter.Text = place.Location.Query;
        bottom.Offset = place.Offset;
        bottom.Invalidate();
    }
    void FilterByType(string? kind)
    {
        string query = ActiveQuery.Text;
        if (kind != null)
        {
            string token = browserTypes.Single(t => t.Id == kind).Token;
            query = ("t:" + token + " " + query).Trim();
        }
        NavigateProject(new(folder, query, filterAll));
    }
    void TypeFilterMenu()
    {
        var choices = new List<(string, Action)> { ("Todos os tipos", () => FilterByType(null)) };
        foreach (var type in browserTypes)
        {
            string mark = ActiveQuery.Types.Contains(type.Id) ? "✓   " : "";
            choices.Add((mark + type.Title + "    ·    t:" + type.Token, () => FilterByType(type.Id)));
        }
        MenuAt(choices);
    }
    void ScopeBrowser(bool all)
    {
        // Na raiz, o botão Pastas deve sair de uma pesquisa de texto livre também.
        string query = all ? assetFilter.Text.Trim() : folder == "root" ? "" : ActiveQuery.Text;
        NavigateProject(new(folder, query, all));
    }
    void SetProjectSort(BrowserSort order, bool reverse)
    {
        browserSort = order; descending = reverse; bottom.Offset = 0; bottom.Invalidate();
    }
    void BrowserSortMenu()
    {
        var choices = new List<(string, Action)>();
        void Sort(string text, BrowserSort kind, bool reverse = false) =>
            choices.Add(((browserSort == kind && descending == reverse ? "✓   " : "") + text, () => SetProjectSort(kind, reverse)));
        Sort("Ordem do projeto", BrowserSort.Project);
        Sort("Ordem inversa do projeto", BrowserSort.Project, true);
        Sort("Nome   A → Z", BrowserSort.Name); Sort("Nome   Z → A", BrowserSort.Name, true);
        Sort("Tipo e nome   A → Z", BrowserSort.Type); Sort("Tipo e nome   Z → A", BrowserSort.Type, true);
        MenuAt(choices);
    }

    string BrowserPinPath()
    {
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(project.S("id"))));
        return Path.Combine(Documents, "Preferencias", "Projeto", key + ".json");
    }
    void ReadBrowserPins()
    {
        browserPins.Clear();
        // Os atalhos iniciais também podem ser renomeados ou removidos.
        browserPins.AddRange([
            new("Todos os materiais", new("materials", "", false)),
            new("Todos os modelos", new("models", "", false)),
            new("Todos os prefabs", new("prefabs", "", false))
        ]);
        try
        {
            var path = BrowserPinPath();
            if (!File.Exists(path) || new FileInfo(path).Length > 180000) return;
            var pins = JsonSerializer.Deserialize<BrowserBookmark[]>(File.ReadAllText(path));
            if (pins == null || pins.Length > 32 || pins.Any(p => p?.Name is not { Length: > 0 and <= 80 }
                || p.Location?.Query is not { Length: <= 512 }
                || (p.Location.Folder != "root" && !folders.Any(f => f.Id == p.Location.Folder)))) return;
            browserPins.Clear(); browserPins.AddRange(pins.DistinctBy(p => p.Location));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        { Debug.WriteLine(ex.Message); }
    }
    void CommitBrowserPins(List<BrowserBookmark> pins)
    {
        if (pins.Count > 32) throw new InvalidOperationException("Remova um favorito antes de salvar outro. O limite é de 32 por projeto.");
        var path = BrowserPinPath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp = path + "." + Id() + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(pins));
            File.Move(temp, path, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
        if (pins.Count > browserPins.Count) { favoritesOpen = true; folderOffset = 0; }
        browserPins.Clear(); browserPins.AddRange(pins);
        bottom.Invalidate();
    }
}
