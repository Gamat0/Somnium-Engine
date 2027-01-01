// SPDX-License-Identifier: MIT
using System.Text.RegularExpressions;

namespace Somnium.Windows;

internal readonly record struct PackageKey(string Kind, string Id)
{
    internal string Category => Kind switch
    {
        "assets" => "Recurso",
        "materials" => "Material",
        "scripts" => "Script C#",
        "prefabs" => "Prefab",
        _ => throw new InvalidDataException("Categoria de pacote desconhecida.")
    };
    internal string Icon => Kind switch
    {
        "assets" => "image",
        "materials" => "material",
        "scripts" => "script",
        _ => "prefab"
    };
}

internal sealed class PackageItem(PackageKey key, JsonObject data)
{
    public PackageKey Key => key;
    public JsonObject Data => data;
    public string Name => data.S("name");
    public HashSet<PackageKey> Needs { get; } = [];
    public HashSet<string> Scenes { get; } = [];
    public HashSet<(string Text, PackageKey Target)> Calls { get; } = [];
    public List<string> Problems { get; } = [];
}

internal sealed record PackageSelection(HashSet<PackageKey> Roots, PackageItem[] Items, string[] Scenes)
{
    public int Included => Items.Length - Roots.Count;
    public int ScriptCount => Items.Count(i => i.Key.Kind == "scripts") +
        Items.Where(i => i.Key.Kind == "prefabs").Sum(i => i.Data.Objects("entities").Count(e => e["script"] != null));
}

// Referências são tipadas. Um ID de textura pode ter a mesma grafia de um ID de
// script e um campo de texto pode coincidir com o ID de um objeto do prefab.
internal sealed class PackageCatalog
{
    public static readonly string[] Kinds = ["assets", "materials", "scripts", "prefabs"];
    public static readonly Dictionary<string, int> Limits = new()
    {
        ["assets"] = 2000,
        ["materials"] = 1000,
        ["scripts"] = 512,
        ["prefabs"] = 500
    };
    static readonly Regex IdPattern = new(@"\A[0-9A-Za-z_-]{1,80}\z", RegexOptions.NonBacktracking);
    static readonly Regex TypeDeclaration = new(
        @"\b(?:class|interface|struct|enum|record(?:\s+(?:class|struct))?)\s+([\p{L}_][\p{L}\p{N}_]*)",
        RegexOptions.NonBacktracking);
    static readonly Regex Identifier = new(@"[\p{L}_][\p{L}\p{N}_]*", RegexOptions.NonBacktracking);
    static readonly Regex NonCode = new(
        """//[^\r\n]*|/\*[\s\S]*?\*/|@"(?:""|[^"])*"|"(?:\\.|[^"\\\r\n])*"|'(?:\\.|[^'\\\r\n])*'""",
        RegexOptions.NonBacktracking);
    static readonly Regex LuaNonCode = new(
        """--\[\[[\s\S]*?\]\]|--[^\r\n]*|\[\[[\s\S]*?\]\]|"(?:\\.|[^"\\\r\n])*"|'(?:\\.|[^'\\\r\n])*'""",
        RegexOptions.NonBacktracking);
    static readonly Regex PrefabLiteral = new(
        """\b(?:Instantiate|Game\s*\.\s*Spawn)\s*\(\s*@?"([^"\r\n\\]+)"\s*,""", RegexOptions.NonBacktracking);
    static readonly Regex LuaPrefabLiteral = new(
        """\bspawn\s*\(\s*["']([^"'\r\n\\]+)["']\s*,""", RegexOptions.NonBacktracking);

    readonly Dictionary<string, List<PackageKey>> declaring = [];
    readonly Dictionary<string, PackageKey> prefabLabels = [];
    public Dictionary<PackageKey, PackageItem> Items { get; } = [];
    public Dictionary<string, JsonObject> Scenes { get; } = [];
    public string Name { get; }
    public string Author { get; }
    public string Origin { get; }

    static string CodeOnly(string code, bool lua = false) => string.Create(code.Length, code, (result, original) =>
    {
        original.AsSpan().CopyTo(result);
        foreach (var match in (lua ? LuaNonCode : NonCode).EnumerateMatches(original))
            result.Slice(match.Index, match.Length).Fill(' ');
    });

    public static string IdOf(JsonObject item, string property = "id")
    {
        if (item[property]?.GetValueKind() != JsonValueKind.String || !IdPattern.IsMatch(item.S(property)))
            throw new InvalidDataException("Identificador inválido no pacote.");
        return item.S(property);
    }

    static string Label(JsonObject obj, string key, bool optional = false)
    {
        if (obj[key]?.GetValueKind() != JsonValueKind.String || obj.S(key).Length > 256 ||
            (!optional && string.IsNullOrWhiteSpace(obj.S(key))))
            throw new InvalidDataException("Confira o campo " + key + " no pacote.");
        return obj.S(key);
    }

    public PackageCatalog(JsonObject project)
    {
        Name = Label(project, "name");
        Author = Label(project, "author", true);
        Origin = IdOf(project);
        if (project["scenes"] is not JsonArray { Count: <= 200 } scenes) throw new InvalidDataException("Lista de cenas inválida.");
        foreach (var node in scenes)
        {
            if (node is not JsonObject scene || scene.S("mode") is not ("2D" or "3D") || !Scenes.TryAdd(IdOf(scene), scene))
                throw new InvalidDataException("Cena inválida ou repetida no pacote.");
            Label(scene, "name");
        }
        var scripts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string kind in Kinds)
        {
            if (project[kind] is not JsonArray files || files.Count > Limits[kind])
                throw new InvalidDataException("Lista de " + kind + " inválida ou acima do limite.");
            foreach (var node in files)
            {
                if (node is not JsonObject obj) throw new InvalidDataException("Registro inválido em " + kind + ".");
                var key = new PackageKey(kind, IdOf(obj));
                var name = Label(obj, "name");
                if (!Items.TryAdd(key, new(key, obj))) throw new InvalidDataException("Identificador repetido em " + kind + ".");
                if (kind == "prefabs")
                {
                    prefabLabels.TryAdd(key.Id, key);
                    prefabLabels.TryAdd(name, key);
                    if (obj["entities"] is not JsonArray { Count: > 0 and <= 4096 })
                        throw new InvalidDataException("Prefab vazio ou grande demais. " + name);
                }
                if (kind != "scripts") continue;
                if (!scripts.Add(name) || obj["code"]?.GetValueKind() != JsonValueKind.String ||
                    obj.S("code").Length > 250_000 || obj.S("code").Contains('\0'))
                    throw new InvalidDataException("Arquivo C# inválido ou repetido. " + name);
                foreach (Match found in TypeDeclaration.Matches(CodeOnly(obj.S("code"))))
                {
                    var type = found.Groups[1].Value;
                    if (!declaring.TryGetValue(type, out var members)) declaring[type] = members = [];
                    if (!members.Contains(key)) members.Add(key);
                }
            }
        }
        foreach (var item in Items.Values) Analyze(item);
    }

    internal static IEnumerable<JsonObject> ActionNodes(JsonObject entity) =>
        entity.Objects("rules").Concat(entity["logic"].Objects("nodes").Where(node => node.S("kind") == "action"));

    void Analyze(PackageItem item)
    {
        void Need(string kind, string id, string? assetType = null)
        {
            if (id == "") return;
            var key = new PackageKey(kind, id);
            if (!Items.TryGetValue(key, out var other))
                item.Problems.Add("Dependência ausente em " + item.Name + "   ·   " + id);
            else if (assetType != null && other.Data.S("kind") != assetType)
                item.Problems.Add("Tipo de recurso incompatível em " + item.Name + "   ·   " + other.Name);
            else if (item.Key != key) item.Needs.Add(key);
        }
        void Calls(string text, string codeOnly, bool lua = false)
        {
            foreach (Match found in (lua ? LuaPrefabLiteral : PrefabLiteral).Matches(text))
            {
                if (codeOnly[found.Index] == ' ') continue;
                string literal = found.Groups[1].Value;
                if (!prefabLabels.TryGetValue(literal, out var target))
                {
                    item.Problems.Add("Prefab ausente em " + item.Name + "   ·   " + literal);
                    continue;
                }
                item.Calls.Add((literal, target));
                Need("prefabs", target.Id);
            }
        }
        switch (item.Key.Kind)
        {
            case "materials":
                Need("assets", item.Data.S("asset"), "image");
                foreach (var slot in new[] { "normalMap", "metalRoughMap", "occlusionMap", "emissionMap" })
                    Need("assets", item.Data.S(slot), "image");
                break;
            case "scripts":
                string source = item.Data.S("code"), code = CodeOnly(source);
                HashSet<string> seen = [];
                foreach (var token in Identifier.EnumerateMatches(code))
                {
                    if (token.Length > 256) continue;
                    string word = code.Substring(token.Index, token.Length);
                    if (!declaring.TryGetValue(word, out var matches) || !seen.Add(word)) continue;
                    foreach (var match in matches) Need("scripts", match.Id);
                }
                Calls(source, code);
                break;
            case "prefabs":
                var localIds = item.Data.Objects("entities").Select(e => e.S("id")).ToHashSet(StringComparer.Ordinal);
                foreach (var entity in item.Data.Objects("entities"))
                {
                    if (entity["collider"]?["joint"] is JsonObject joint &&
                        joint.S("target") is { Length: > 0 } body && !localIds.Contains(body))
                        item.Problems.Add("Junta vinculada a um corpo externo ao prefab " + item.Name + "   ·   " + body);
                    var mesh = entity["mesh"];
                    Need("assets", mesh.S("asset"), mesh.S("shape") == "model" ? "model" : "image");
                    foreach (var slot in new[] { "normalMap", "metalRoughMap", "occlusionMap", "emissionMap" })
                        Need("assets", mesh.S(slot), "image");
                    Need("assets", entity["ui"].S("asset"), "image");
                    Need("assets", entity["sound"].S("asset"), "audio");
                    Need("materials", mesh.S("material"));
                    foreach (var pass in entity["camera"].Objects("screenPasses")) Need("materials", pass.S("material"));
                    Need("prefabs", entity.S("prefab"));
                    foreach (var component in entity.Objects("components")) Need("scripts", component.S("script"));
                    if (entity["script"] is JsonObject lua) Calls(lua.S("code"), CodeOnly(lua.S("code"), true), true);
                    foreach (var rule in ActionNodes(entity))
                    {
                        string target = rule.S("target");
                        if (rule.S("action") == "spawn") Need("prefabs", target);
                        if (rule.S("action") != "scene") continue;
                        if (Scenes.ContainsKey(target)) item.Scenes.Add(target);
                        else item.Problems.Add("Cena de destino ausente em " + item.Name + ".");
                    }
                }
                break;
        }
    }

    public PackageSelection Select(IEnumerable<PackageKey> requested)
    {
        var roots = requested.ToHashSet();
        var pending = new Queue<PackageKey>(roots);
        HashSet<PackageKey> selected = [.. roots];
        HashSet<string> scenes = [];
        while (pending.TryDequeue(out var key))
        {
            if (!Items.TryGetValue(key, out var item)) throw new InvalidDataException("A seleção menciona um item ausente.");
            if (item.Problems.Count > 0) throw new InvalidDataException(item.Problems[0]);
            foreach (var next in item.Needs)
                if (selected.Add(next)) pending.Enqueue(next);
            scenes.UnionWith(item.Scenes);
        }
        return new(roots, Items.Values.Where(item => selected.Contains(item.Key)).ToArray(), scenes.Order().ToArray());
    }
}
