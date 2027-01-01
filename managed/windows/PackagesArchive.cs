// SPDX-License-Identifier: MIT
using System.Buffers.Binary;
using System.Text;
using System.Text.Encodings.Web;

namespace Somnium.Windows;

internal sealed record PackageArchive(PackageCatalog Catalog, PackageSelection Selection)
{
    const string Format = "somnium.package";
    public const int Limit = 64 * 1024 * 1024;
    static readonly HashSet<string> header = ["format", "version", "model", "id", "name", "author", "roots", "scenes",
        ..PackageCatalog.Kinds];

    static void Need(bool condition, string error)
    {
        if (!condition) throw new InvalidDataException(error);
    }

    // A pasta do usuário só recebe o arquivo final após a validação em memória.
    // Nenhum caminho vem do manifesto, que também não contém arquivos compactados.
    public static void Save(string path, byte[] bytes)
    {
        Need(bytes.Length is > 0 and <= Limit, "O pacote ultrapassa 64 MiB.");
        Need(Path.GetExtension(path).Equals(".somniumpack", StringComparison.OrdinalIgnoreCase),
            "Escolha um arquivo com a extensão .somniumpack.");
        using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try { output.Write(bytes); output.Flush(true); }
        catch
        {
            output.Dispose();
            File.Delete(path);
            throw;
        }
    }

    public static PackageArchive ReadFile(string path)
    {
        using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        Need(input.Length is > 0 and <= Limit, "Pacote vazio ou maior que 64 MiB.");
        byte[] bytes = new byte[input.Length];
        input.ReadExactly(bytes);
        return Parse(bytes);
    }

    public static PackageArchive Parse(byte[] bytes)
    {
        Need(bytes.Length is > 0 and <= Limit, "Pacote vazio ou maior que 64 MiB.");
        var content = bytes.AsSpan();
        if (content.StartsWith(Encoding.UTF8.Preamble)) content = content[Encoding.UTF8.Preamble.Length..];
        var document = JsonNode.Parse(content, null, new JsonDocumentOptions
        {
            AllowDuplicateProperties = false,
            MaxDepth = 48
        }) as JsonObject ?? throw new InvalidDataException("O pacote precisa ser um documento JSON.");
        Need(document.Count == header.Count && document.All(pair => header.Contains(pair.Key)) &&
            document.S("format") == Format && document["version"]?.GetValueKind() == JsonValueKind.Number &&
            document["model"]?.GetValueKind() == JsonValueKind.Number && document.S("version") == "1" &&
            document.S("model") == "1", "Formato ou versão do pacote incompatível.");
        var catalog = new PackageCatalog(document);
        Need(catalog.Scenes.Values.All(s => s.Count == 3), "O manifesto aceita somente referências de cenas.");
        Need(document["roots"] is JsonArray { Count: > 0 } roots && roots.Count <= catalog.Items.Count,
            "Lista de itens principais inválida.");
        HashSet<PackageKey> requested = [];
        foreach (var node in document.A("roots"))
        {
            if (node is not JsonObject key || key.Count != 2 || !requested.Add(new(key.S("kind"), PackageCatalog.IdOf(key))))
                throw new InvalidDataException("Item principal inválido ou repetido.");
        }
        var selected = catalog.Select(requested);
        Need(selected.Items.Length == catalog.Items.Count && selected.Scenes.Length == catalog.Scenes.Count,
            "O pacote contém itens fora da seleção e das dependências.");
        var archive = new PackageArchive(catalog, selected);
        archive.CheckResources();
        return archive;
    }

    static JsonArray ArrayOf<T>(IEnumerable<T> source, Func<T, JsonNode> convert) =>
        new(source.Select(convert).ToArray());

    public JsonObject Manifest()
    {
        Need(Selection.Items.Length > 0, "Marque ao menos um item para exportar.");
        var result = new JsonObject
        {
            ["format"] = Format,
            ["version"] = 1,
            ["model"] = 1,
            ["id"] = Catalog.Origin,
            ["name"] = Catalog.Name,
            ["author"] = Catalog.Author,
            ["roots"] = ArrayOf(Selection.Items.Where(i => Selection.Roots.Contains(i.Key)),
                i => new JsonObject { ["kind"] = i.Key.Kind, ["id"] = i.Key.Id }),
            ["scenes"] = ArrayOf(Selection.Scenes, id => new JsonObject
            {
                ["id"] = id,
                ["name"] = Catalog.Scenes[id].S("name"),
                ["mode"] = Catalog.Scenes[id].S("mode")
            })
        };
        foreach (var kind in PackageCatalog.Kinds)
            result[kind] = ArrayOf(Selection.Items.Where(i => i.Key.Kind == kind), i => i.Data.DeepClone());
        return result;
    }

    public byte[] Encode()
    {
        CheckResources();
        var bytes = JsonSerializer.SerializeToUtf8Bytes(Manifest(), new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            MaxDepth = 48
        });
        Need(bytes.Length <= Limit, "A seleção ultrapassa 64 MiB. Divida os recursos em pacotes menores.");
        return bytes;
    }

    void CheckResources()
    {
        long total = 0, scripts = 0;
        int entities = 0;
        foreach (var item in Selection.Items)
        {
            if (item.Key.Kind == "scripts")
            {
                int count = Encoding.UTF8.GetByteCount(item.Data.S("code"));
                total += count;
                scripts += count;
                Need(scripts <= 32L * 1024 * 1024, "A soma das fontes C# excede 32 MiB.");
            }
            if (item.Key.Kind == "prefabs")
            {
                entities += item.Data.A("entities").Count;
                Need(entities <= 32768, "O pacote aceita até 32.768 objetos de prefabs.");
            }
            if (item.Key.Kind != "assets") continue;
            var uri = item.Data.S("data");
            total += uri.Length;
            Need(total <= Limit, "Os recursos ultrapassam 64 MiB.");
            int split = uri.IndexOf(',');
            string failure = "Dados de mídia inválidos ou incompatíveis em " + item.Name + ".";
            Need(split is > 0 and <= 48 && uri.Length <= 45_000_000, failure);
            string mime = uri[..split];
            byte[] bytes;
            try { bytes = Convert.FromBase64String(uri[(split + 1)..]); }
            catch (FormatException) { throw new InvalidDataException(failure); }
            Need(bytes.Length is >= 8 and <= 32 * 1024 * 1024, failure);
            var p = bytes.AsSpan();
            var kind = item.Data.S("kind");
            bool valid = mime switch
            {
                "data:image/png;base64" => kind == "image" && p.Length >= 45 &&
                    p.StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) && p[12..16].SequenceEqual("IHDR"u8) &&
                    p[^8..^4].SequenceEqual("IEND"u8),
                "data:image/jpeg;base64" => kind == "image" && p[0] == 255 && p[1] == 216 && p[2] == 255,
                "data:image/gif;base64" => kind == "image" && (p.StartsWith("GIF87a"u8) || p.StartsWith("GIF89a"u8)),
                "data:image/webp;base64" => kind == "image" && p.StartsWith("RIFF"u8) && p[8..].StartsWith("WEBP"u8),
                "data:audio/wav;base64" => kind == "audio" && p.Length >= 44 && p.StartsWith("RIFF"u8) && p[8..].StartsWith("WAVE"u8),
                "data:audio/ogg;base64" => kind == "audio" && p.StartsWith("OggS"u8),
                "data:audio/mpeg;base64" => kind == "audio" && (p.StartsWith("ID3"u8) || p[0] == 255 && (p[1] & 224) == 224),
                "data:audio/mp4;base64" => kind == "audio" && p[4..].StartsWith("ftyp"u8),
                "data:audio/webm;base64" => kind == "audio" && p.StartsWith(new byte[] { 0x1a, 0x45, 0xdf, 0xa3 }),
                "data:model/gltf-binary;base64" => kind == "model" && p.Length >= 20 && p.StartsWith("glTF"u8) &&
                    BinaryPrimitives.ReadUInt32LittleEndian(p[4..]) == 2 && BinaryPrimitives.ReadUInt32LittleEndian(p[8..]) == p.Length,
                _ => false
            };
            Need(valid, failure);
        }
    }

    // Uma cena mínima permite validar o pacote isoladamente. Apenas os dados
    // necessários à resolução das regras de troca de cena entram no manifesto.
    static JsonObject EmptyScene(string id, string name, string mode)
    {
        var camera = new JsonObject
        {
            ["id"] = "preview",
            ["name"] = "Câmera",
            ["tag"] = "",
            ["active"] = true,
            ["locked"] = false,
            ["position"] = new JsonArray(0, 0, 0),
            ["rotation"] = new JsonArray(0, 0, 0),
            ["scale"] = new JsonArray(1, 1, 1),
            ["parent"] = "",
            ["prefab"] = "",
            ["camera"] = new JsonObject
            {
                ["projection"] = "perspective",
                ["size"] = 10,
                ["fov"] = 50,
                ["follow"] = "",
                ["offset"] = new JsonArray(0, 0, 0),
                ["smoothing"] = 0
            }
        };
        return new JsonObject
        {
            ["id"] = id,
            ["name"] = name,
            ["mode"] = mode,
            ["background"] = "#000000",
            ["ambient"] = "#ffffff",
            ["power"] = 1,
            ["fog"] = 0,
            ["gravity"] = -22,
            ["camera"] = "preview",
            ["entities"] = new JsonArray(camera)
        };
    }

    static void CheckShape(JsonNode? source, JsonNode? approved)
    {
        if (source is JsonObject original)
        {
            if (approved is not JsonObject valid) throw new InvalidDataException("Objeto inválido no pacote.");
            foreach (var (field, value) in original)
            {
                Need(valid.ContainsKey(field), "Campo incompatível no pacote. " + field);
                if (value is JsonObject or JsonArray) CheckShape(value, valid[field]);
            }
        }
        else if (source is JsonArray entries)
        {
            if (approved is not JsonArray array || entries.Count != array.Count)
                throw new InvalidDataException("Lista incompatível no pacote.");
            for (int i = 0; i < entries.Count; i++)
                if (entries[i] is JsonObject or JsonArray) CheckShape(entries[i], array[i]);
        }
    }

    public async Task ValidateStandalone(NativeSession session)
    {
        var shell = Manifest();
        shell["format"] = 1; shell["updated"] = 0; shell["template"] = ""; shell["version"] = "1";
        shell["volume"] = 0; shell["shadows"] = true; shell["width"] = 1280; shell["height"] = 720;
        shell["goal"] = ""; shell["cover"] = "";
        shell["input"] = new JsonObject
        {
            ["left"] = "",
            ["right"] = "",
            ["up"] = "",
            ["down"] = "",
            ["jump"] = "",
            ["use"] = "",
            ["fire"] = ""
        };
        shell["scenes"] = ArrayOf(Selection.Scenes, id => EmptyScene(id, Catalog.Scenes[id].S("name"), Catalog.Scenes[id].S("mode")));
        if (shell.A("scenes").Count == 0) shell.A("scenes").Add(EmptyScene("main", "Principal", "3D"));
        shell["start"] = shell.A("scenes")[0].S("id");
        var valid = await session.ValidateAsync(shell);
        foreach (string kind in PackageCatalog.Kinds) CheckShape(shell[kind], valid[kind]);
        if (!Selection.Items.Any(i => i.Key.Kind is "scripts" or "prefabs")) return;
        // CompileAsync executa Roslyn e a verificação sintática do Lua. Não
        // instanciamos comportamentos, cenas ou extensões do projeto.
        var metadata = await session.CompileAsync(valid);
        var fields = metadata.Objects("types").ToDictionary(t => t.S("id"), t => t.Objects("fields")
            .Where(f => f.S("kind") == "GameObject").Select(f => f.S("name")).ToHashSet());
        foreach (var prefab in valid.Objects("prefabs"))
        {
            var entities = prefab.Objects("entities").ToDictionary(e => e.S("id"));
            foreach (var entity in entities.Values)
            {
                if (entity["prefabLink"] is JsonObject link)
                {
                    var root = entities.GetValueOrDefault(link.S("root"));
                    var ancestor = valid.Item("prefabs", root.S("prefab"));
                    Need(ancestor?.Item("entities", link.S("source")) != null, "Vínculo de prefab inválido em " + entity.S("name"));
                }
                foreach (var part in entity.Objects("components"))
                {
                    if (!fields.TryGetValue(part.S("script"), out var refs)) continue;
                    foreach (var field in refs)
                    {
                        string id = part["values"].S(field);
                        Need(id == "" || entities.ContainsKey(id), "Referência externa no prefab " + prefab.S("name") + "   ·   " + field);
                    }
                }
            }
        }
    }
}
