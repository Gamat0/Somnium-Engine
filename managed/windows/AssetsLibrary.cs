// SPDX-License-Identifier: MIT
using System.Text;

namespace Somnium.Windows;

internal sealed record AssetUse(string Label, string SceneId = "", string EntityId = "")
{
    public override string ToString() => Label;
}

internal sealed record AssetChange(JsonObject Draft, string Folder, string Selected, string Message, bool Changed = true);

internal static class AssetsLibrary
{
    const long ProjectLimit = 96L * 1024 * 1024;

    public static JsonObject? Find(JsonObject project, string id) =>
        project.Item("assets", id) ?? project.Item("scripts", id);

    public static List<AssetUse> References(JsonObject project, string id)
    {
        var users = new List<AssetUse>();
        var materials = new HashSet<string>();
        bool UsesImage(JsonNode? surface) => surface != null && (surface.S("asset") == id || surface.S("normalMap") == id
            || surface.S("metalRoughMap") == id || surface.S("occlusionMap") == id || surface.S("emissionMap") == id);
        foreach (var material in project.Objects("materials"))
            if (UsesImage(material))
            {
                users.Add(new("Material   /   " + material.S("name")));
                materials.Add(material.S("id"));
            }
        foreach (var collection in new[] { "scenes", "prefabs" })
            foreach (var group in project.Objects(collection))
            {
                bool scene = collection == "scenes";
                string path = (scene ? "Cena" : "Prefab") + "   /   " + group.S("name") + "   /   ";
                if (scene && group.S("skyImage") == id) users.Add(new(path + "Skybox", group.S("id")));
                foreach (var entity in group.Objects("entities"))
                {
                    void Link(string component) => users.Add(new(path + entity.S("name") + "   ·   " + component,
                        scene ? group.S("id") : "", scene ? entity.S("id") : ""));
                    if (UsesImage(entity["mesh"])) Link("Malha");
                    if (materials.Contains(entity["mesh"].S("material"))) Link("Material");
                    if (entity["ui"].S("asset") == id) Link("Interface");
                    if (entity["sound"].S("asset") == id) Link("Som");
                    foreach (var behavior in entity.Objects("components"))
                    {
                        if (behavior.S("script") == id) Link("C#");
                        if (behavior["values"] is JsonObject values)
                            foreach (var (key, value) in values)
                                if (SceneData.Text(value) == id) Link("C#   /   " + key);
                    }
                }
            }
        return users;
    }

    static void Validate(JsonObject draft)
    {
        if (draft.A("assets").Count > 2000) throw new InvalidDataException("O projeto admite até 2.000 recursos.");
        ScriptWorkspace.Validate(draft.Objects("scripts").Select(ScriptSource.Read));
        if (Encoding.UTF8.GetByteCount(draft.ToJsonString()) > ProjectLimit)
            throw new InvalidDataException("O projeto resultante excede 96 MiB. Reduza o tamanho dos recursos.");
    }

    static string Normalize(string name, string kind)
    {
        name = name.Trim();
        if (name.Length is < 1 or > 256 || name.Any(char.IsControl))
            throw new InvalidDataException("Escolha um nome de 1 a 256 caracteres.");
        if (kind != "script") return name;
        return ScriptWorkspace.FileName(name.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) ? name : name + ".cs");
    }

    static string AvailableName(JsonObject draft, AssetPayload file)
    {
        string name = Normalize(file.Name, file.Kind);
        var taken = draft.Objects(file.Collection).Select(asset => asset.S("name")).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!taken.Contains(name)) return name;
        if (file.Kind == "script")
            throw new InvalidDataException(name + " já existe. Use a gestão do script para substituir o arquivo.");
        string ext = Path.GetExtension(name), stem = Path.GetFileNameWithoutExtension(name);
        for (int i = 2; ; i++)
        {
            string suffix = $" ({i}){ext}";
            string candidate = stem[..Math.Min(stem.Length, 256 - suffix.Length)] + suffix;
            if (!taken.Contains(candidate)) return candidate;
        }
    }

    public static AssetChange Import(JsonObject project, string[] paths)
    {
        if (paths.Length == 0) throw new InvalidDataException("Selecione os arquivos para importar.");
        var draft = project.DeepClone().AsObject();
        draft["assets"] ??= new JsonArray();
        draft["scripts"] ??= new JsonArray();
        int added = 0, repeated = 0;
        long used = draft.Objects("assets").Sum(a => (long)a.S("data").Length);
        string folder = "root", last = "";
        // No Explorador é comum arrastar tanto o .gltf como o .bin ao lado
        // dele. Só dispense arquivos que o conversor realmente incorporou.
        var files = paths.Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var binary = files.Where(p => Path.GetExtension(p).Equals(".bin", StringComparison.OrdinalIgnoreCase))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        HashSet<string>? included = binary.Count > 0 ? new(StringComparer.OrdinalIgnoreCase) : null;
        foreach (string path in files)
        {
            if (binary.Contains(path)) continue;
            AssetPayload payload;
            try { payload = AssetPayload.ReadFile(path, included); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or JsonException or InvalidOperationException
                or ArgumentException or UnauthorizedAccessException)
            {
                throw new InvalidDataException(Path.GetFileName(path) + "   •   " + ex.Message, ex);
            }
            folder = payload.Folder;
            var same = draft.Objects(payload.Collection).FirstOrDefault(entry =>
            {
                string name = entry.S("name");
                if (entry.S(payload.ValueKey) != payload.Content) return false;
                if (name.Equals(payload.Name, StringComparison.OrdinalIgnoreCase)) return true;
                if (payload.Kind == "script") return false;
                string prefix = Path.GetFileNameWithoutExtension(payload.Name) + " (";
                string suffix = ")" + Path.GetExtension(payload.Name);
                return name.Length > prefix.Length + suffix.Length && name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                    && name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)
                    && int.TryParse(name.AsSpan(prefix.Length, name.Length - prefix.Length - suffix.Length), out int n) && n >= 2;
            });
            if (same != null)
            {
                last = same.S("id");
                repeated++;
                continue;
            }
            used += payload.Content.Length;
            if (used > ProjectLimit) throw new InvalidDataException("Os recursos excedem o limite do projeto de 96 MiB.");
            string name = AvailableName(draft, payload);
            last = Id();
            draft.A(payload.Collection).Add(payload.Object(last, name));
            added++;
        }
        if (included != null && binary.FirstOrDefault(path => !included.Contains(path)) is string pending)
            throw new InvalidDataException(Path.GetFileName(pending) + " não foi usado por um glTF deste lote.");
        Validate(draft);
        string summary = $"Importação   ·   {added} novo(s)" + (repeated == 0 ? "" : $"   ·   {repeated} já presente(s)");
        return new(draft, folder, last, summary, added > 0);
    }

    public static AssetChange Revise(JsonObject project, string id, string name, AssetPayload? replacement, bool remove)
    {
        var draft = project.DeepClone().AsObject();
        var existing = Find(draft, id) ?? throw new InvalidDataException("O recurso não existe mais no projeto.");
        var original = AssetPayload.From(existing);
        string message;
        if (remove)
        {
            if (References(project, id).Count != 0)
                throw new InvalidDataException("Remova os vínculos do recurso antes de excluí-lo.");
            draft.A(original.Collection).Remove(existing);
            message = "Removido do projeto   ·   " + original.Name;
        }
        else
        {
            if (replacement != null && replacement.Kind != original.Kind)
                throw new InvalidDataException("O substituto deve ser do mesmo tipo de recurso.");
            name = Normalize(name, original.Kind);
            existing["name"] = name;
            if (replacement != null) existing[original.ValueKey] = replacement.Content;
            message = "Atualizado   ·   " + name;
        }
        Validate(draft);
        return new(draft, original.Folder, remove ? "" : id, message,
            remove || name != original.Name || replacement != null && replacement.Content != original.Content);
    }
}
