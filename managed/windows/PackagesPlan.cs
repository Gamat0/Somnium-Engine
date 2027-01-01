// SPDX-License-Identifier: MIT
using System.Security.Cryptography;
using System.Text;

namespace Somnium.Windows;

internal sealed record PackageDestination(PackageItem Item, string Id, string Name, JsonObject? Existing)
{
    public bool Reuse => Existing != null;
    public string Status => Reuse ? "Reutilizar" : Id != Item.Key.Id ?
        Name != Item.Name ? "Novo ID e nome" : "Novo ID" : Name != Item.Name ? "Novo nome" : "Adicionar";
}

internal sealed class PackagePlan
{
    readonly JsonObject project;
    readonly PackageArchive archive;
    readonly Dictionary<string, string> scenes = [];
    readonly Dictionary<string, HashSet<string>> names = [];
    readonly HashSet<string> used = [];
    readonly Dictionary<PackageKey, JsonObject> existing = [];
    readonly Dictionary<string, Dictionary<string, List<JsonObject>>> byName = [];
    public Dictionary<PackageKey, PackageDestination> Entries { get; } = [];
    public int Added => Entries.Values.Count(e => !e.Reuse);
    public int Remapped => Entries.Values.Count(e => !e.Reuse && e.Id != e.Item.Key.Id);

    public static Dictionary<string, string> SceneMatches(JsonObject project, PackageCatalog catalog)
    {
        Dictionary<string, string> map = [];
        foreach (var (id, source) in catalog.Scenes)
        {
            var scenes = project.Objects("scenes").Where(sc => sc.S("mode") == source.S("mode")).ToList();
            var sameId = scenes.FirstOrDefault(sc => sc.S("id") == id);
            if (sameId != null) { map[id] = id; continue; }
            var matches = scenes.Where(sc => sc.S("name") == source.S("name")).ToList();
            if (matches.Count == 1) map[id] = matches[0].S("id");
        }
        return map;
    }

    public PackagePlan(JsonObject destination, PackageArchive package, IReadOnlyDictionary<string, string>? sceneMap = null)
    {
        project = destination;
        archive = package;
        sceneMap ??= SceneMatches(project, archive.Catalog);
        foreach (string id in archive.Selection.Scenes)
        {
            var source = archive.Catalog.Scenes[id];
            if (!sceneMap.TryGetValue(id, out var target) || project.Item("scenes", target) == null)
                throw new InvalidDataException("Mapeie a cena “" + source.S("name") + "” antes de importar.");
            scenes.Add(id, target);
        }
        foreach (var scene in destination.Objects("scenes")) used.Add(scene.S("id"));
        foreach (var kind in PackageCatalog.Kinds)
        {
            var all = project.Objects(kind).ToList();
            names[kind] = all.Select(x => x.S("name")).ToHashSet(StringComparer.OrdinalIgnoreCase);
            byName[kind] = all.GroupBy(x => x.S("name"), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
            foreach (var obj in all)
            {
                existing.Add(new(kind, obj.S("id")), obj);
                used.Add(obj.S("id"));
            }
        }

        // Texturas e scripts são decididos antes dos materiais e dos prefabs.
        // Para referências cíclicas de spawn, reservamos todos os IDs e só
        // depois confirmamos se um prefab local continua realmente idêntico.
        foreach (var kind in new[] { "assets", "scripts", "materials", "prefabs" })
            foreach (var item in package.Selection.Items.Where(x => x.Key.Kind == kind))
            {
                var proposed = Rewrite(item, false);
                JsonObject? match = Candidates(item).FirstOrDefault(local => Same(proposed, local, kind));
                if (match != null)
                    Entries[item.Key] = new(item, match.S("id"), match.S("name"), match);
                else Entries[item.Key] = Allocate(item);
            }

        bool changed;
        do
        {
            changed = false;
            foreach (var item in package.Selection.Items.Where(x => x.Key.Kind == "prefabs"))
            {
                var dest = Entries[item.Key];
                if (dest.Existing == null) continue;
                if (Same(Rewrite(item, true), dest.Existing, "prefabs", true)) continue;
                Entries[item.Key] = Allocate(item);
                changed = true;
            }
        } while (changed);

        foreach (var kind in PackageCatalog.Kinds)
        {
            int total = project.A(kind).Count + Entries.Values.Count(x => !x.Reuse && x.Item.Key.Kind == kind);
            if (total > PackageCatalog.Limits[kind])
                throw new InvalidDataException("A importação ultrapassa o limite de " + PackageCatalog.Limits[kind] + " " + kind + ".");
        }
        foreach (var item in package.Selection.Items)
            foreach (var (literal, target) in item.Calls)
            {
                var dest = Entries[target];
                if (literal != dest.Id && literal != dest.Name)
                    throw new InvalidDataException("“" + item.Name + "” usa o prefab “" + literal +
                        "” em código. Resolva a colisão de nome ou ID antes de importar para preservar a chamada.");
            }
    }

    string Derived(PackageKey key, int attempt)
    {
        // Identificador estável por origem. Reimportar a mesma colisão pode
        // reutilizar a cópia anterior, mesmo quando o nome precisou de sufixo.
        string input = $"Somnium/1/{archive.Catalog.Origin}/{key.Kind}/{key.Id}/{attempt}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input)))[..32].ToLowerInvariant();
    }

    IEnumerable<JsonObject> Candidates(PackageItem item)
    {
        var key = item.Key;
        bool Alias(JsonObject obj)
        {
            string label = obj.S("name"), prefix = item.Name[..Math.Min(item.Name.Length, 242)] + " (";
            return label == item.Name || key.Kind != "scripts" && label.StartsWith(prefix, StringComparison.Ordinal) &&
                label.EndsWith(')') && int.TryParse(label.AsSpan(prefix.Length, label.Length - prefix.Length - 1),
                    NumberStyles.None, CultureInfo.InvariantCulture, out var suffix) && suffix > 1;
        }
        for (int i = 0; ; i++)
        {
            string id = Derived(key, i);
            if (!used.Contains(id)) break;
            if (existing.TryGetValue(new(key.Kind, id), out var mapped) && Alias(mapped)) yield return mapped;
        }
        if (existing.TryGetValue(key, out var local) && Alias(local)) yield return local;
        if (byName[key.Kind].TryGetValue(item.Name, out var list))
            foreach (var candidate in list)
                if (candidate.S("name") == item.Name) yield return candidate;
    }

    static bool Same(JsonObject proposed, JsonObject local, string kind, bool linked = false)
    {
        if (kind == "scripts") return proposed.S("code").ReplaceLineEndings("\n") == local.S("code").ReplaceLineEndings("\n");
        if (kind == "assets") return proposed.S("kind") == local.S("kind") && proposed.S("data") == local.S("data");
        if (proposed.Count != local.Count) return false;
        var other = local;
        if (kind == "prefabs" && !linked)
        {
            other = local.DeepClone().AsObject();
            foreach (var entity in other.Objects("entities"))
            {
                if (entity.S("prefab") != "") entity["prefab"] = "*";
                foreach (var rule in PackageCatalog.ActionNodes(entity))
                    if (rule.S("action") == "spawn") rule["target"] = "*";
            }
        }
        return proposed.All(kv => kv.Key is "id" or "name" ||
            other.ContainsKey(kv.Key) && JsonNode.DeepEquals(kv.Value, other[kv.Key]));
    }

    PackageDestination Allocate(PackageItem item)
    {
        var key = item.Key;
        string id = key.Id, name = item.Name;
        int attempt = 0;
        while (!used.Add(id)) id = Derived(key, attempt++);
        if (!names[key.Kind].Add(name))
        {
            if (key.Kind == "scripts")
                throw new InvalidDataException("Já existe outro arquivo “" + name +
                    "”. Renomeie a classe e o arquivo na origem ou retire o script da seleção.");
            int suffix = 2;
            do name = item.Name[..Math.Min(item.Name.Length, 242)] + " (" + suffix++ + ")";
            while (!names[key.Kind].Add(name));
        }
        return new(item, id, name, null);
    }

    JsonObject Rewrite(PackageItem item, bool linked)
    {
        var result = item.Data.DeepClone().AsObject();
        if (Entries.TryGetValue(item.Key, out var target))
        {
            result["id"] = target.Id;
            result["name"] = target.Name;
        }
        void Replace(JsonNode? obj, string field, string kind)
        {
            string id = obj.S(field);
            if (id == "") return;
            obj![field] = kind == "prefabs" && !linked ? "*" : Entries[new(kind, id)].Id;
        }
        string[] textureSlots = ["asset", "normalMap", "metalRoughMap", "occlusionMap", "emissionMap"];
        if (item.Key.Kind == "materials") foreach (string slot in textureSlots) Replace(result, slot, "assets");
        if (item.Key.Kind != "prefabs") return result;
        // IDs internos de entidades e componentes têm escopo local ao prefab.
        // Mantê-los preserva pais, agentes, collider.joint.target, alvos locais
        // de gráficos de lógica e campos GameObject sem tocar em textos ou IDs de biblioteca.
        foreach (var entity in result.Objects("entities"))
        {
            foreach (string slot in textureSlots) Replace(entity["mesh"], slot, "assets");
            Replace(entity["mesh"], "material", "materials");
            foreach (var pass in entity["camera"].Objects("screenPasses")) Replace(pass, "material", "materials");
            Replace(entity["sound"], "asset", "assets");
            Replace(entity["ui"], "asset", "assets");
            Replace(entity, "prefab", "prefabs");
            foreach (var c in entity.Objects("components")) Replace(c, "script", "scripts");
            foreach (var rule in PackageCatalog.ActionNodes(entity))
            {
                if (rule.S("action") == "spawn") Replace(rule, "target", "prefabs");
                if (rule.S("action") == "scene") rule["target"] = scenes[rule.S("target")];
            }
        }
        return result;
    }

    public JsonObject Draft()
    {
        var draft = project.DeepClone().AsObject();
        foreach (var entry in Entries.Values.Where(x => !x.Reuse))
        {
            draft[entry.Item.Key.Kind] ??= new JsonArray();
            draft.A(entry.Item.Key.Kind).Add(Rewrite(entry.Item, true));
        }
        if (JsonSerializer.SerializeToUtf8Bytes(draft).Length > 96L * 1024 * 1024)
            throw new InvalidDataException("O projeto após a importação excederia 96 MiB.");
        return draft;
    }

    public async Task<JsonObject> Verify(NativeSession session)
    {
        await archive.ValidateStandalone(session);
        var valid = await session.ValidateAsync(Draft());
        if (Entries.Values.Any(x => !x.Reuse && x.Item.Key.Kind is "scripts" or "prefabs"))
            await session.CompileAsync(valid);
        return valid;
    }

    public void Apply(JsonObject validated)
    {
        // Todas as cópias são reunidas antes da primeira modificação.
        var copies = new List<(string Kind, JsonObject Value)>();
        foreach (var entry in Entries.Values.Where(x => !x.Reuse))
        {
            string kind = entry.Item.Key.Kind;
            var approved = validated.Item(kind, entry.Id) ?? throw new InvalidDataException("Item validado ausente.");
            if (project.Item(kind, entry.Id) != null) throw new InvalidDataException("A biblioteca de destino mudou.");
            copies.Add((kind, approved.DeepClone().AsObject()));
        }
        foreach (var (kind, value) in copies)
        {
            project[kind] ??= new JsonArray();
            project.A(kind).Add(value);
        }
    }
}
