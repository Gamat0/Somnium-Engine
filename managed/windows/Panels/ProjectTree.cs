// SPDX-License-Identifier: MIT
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;

namespace Somnium.Windows;

// Representação textual para o controle de versão. A hierarquia é reconstruída
// por identificador. O nome legível dos arquivos pode mudar sem quebrar vínculos.
internal sealed class ProjectTree
{
    public const string Entry = "Projeto.somnium.json";
    const int Limit = 96 * 1024 * 1024;
    static readonly UTF8Encoding Utf8 = new(false, true);
    static readonly JsonSerializerOptions Human = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    static readonly Dictionary<string, string> MediaTypes = new()
    {
        ["image/png"] = "png",
        ["image/jpeg"] = "jpg",
        ["image/webp"] = "webp",
        ["image/gif"] = "gif",
        ["audio/mpeg"] = "mp3",
        ["audio/ogg"] = "ogg",
        ["audio/wav"] = "wav",
        ["audio/webm"] = "webm",
        ["audio/mp4"] = "m4a",
        ["model/gltf-binary"] = "glb"
    };
    static readonly Dictionary<string, string> Buckets = new()
    {
        ["scenes"] = "Scenes",
        ["prefabs"] = "Prefabs",
        ["materials"] = "Materials",
        ["scripts"] = "Scripts",
        ["editorTools"] = "Editor",
        ["assets"] = "Resources"
    };
    static readonly StringComparer Case = StringComparer.OrdinalIgnoreCase;
    Dictionary<string, string> signatures = new(Case);
    readonly Dictionary<string, (long bytes, DateTime utc)> stamps = new(Case);
    public string DirectoryName { get; }
    public string Manifest => Path.Combine(DirectoryName, Entry);
    public int Count => signatures.Count;
    internal IEnumerable<string> TrackedPaths => signatures.Keys.Select(Resolve);
    public static bool Matches(string path) => Case.Equals(Path.GetFileName(path), Entry);
    public ProjectTree(string path) { DirectoryName = Path.GetFullPath(path); }
    static byte[] Serialize(JsonNode value) => Utf8.GetBytes(value.ToJsonString(Human).ReplaceLineEndings("\n") + "\n");
    static string Text(byte[] input) => Utf8.GetString(input).TrimStart('\uFEFF');
    static string Digest(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
    static void Check(bool ok, string message) { if (!ok) throw new InvalidDataException(message); }
    static string Stem(string name)
    {
        string s = string.Join("_", name.Trim().Split(Path.GetInvalidFileNameChars())).Normalize();
        if (s.Length > 52) s = s[..(char.IsHighSurrogate(s[51]) ? 51 : 52)];
        s = s.TrimEnd(' ', '.');
        if (Regex.IsMatch(s, @"^(con|aux|prn|nul|com\d|lpt\d)(\.|$)", RegexOptions.IgnoreCase)) s = "_" + s;
        return s.Length == 0 ? "Item" : s;
    }
    static string Extension(string bucket, JsonNode entry) => bucket switch
    {
        "scripts" or "editorTools" => "cs",
        "scenes" => "scene.json",
        "materials" => "mat.json",
        "prefabs" => "prefab.json",
        "assets" => MediaTypes.TryGetValue(entry.S("mime"), out var extension) ? extension : throw new InvalidDataException("Formato de mídia desconhecido."),
        _ => throw new InvalidDataException("Categoria de projeto inválida.")
    };
    static string Prefix(string bucket, JsonNode item) => "Assets/" + (bucket == "assets" ?
        item.S("kind") switch { "image" => "Textures", "audio" => "Audio", "model" => "Models", _ => throw new InvalidDataException("Tipo de recurso inválido.") } : Buckets[bucket]) + "/";
    static void GuardLink(string path)
    {
        if ((File.Exists(path) || Directory.Exists(path)) && File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
            throw new IOException("O projeto contém um link ou ponto de junção. " + path);
    }
    internal string Resolve(string relative)
    {
        GuardLink(DirectoryName);
        var parts = relative.Split('/');
        if (!Case.Equals(relative, Entry))
        {
            Check(parts.Length == 3 && parts[0] == "Assets" && parts[1] is "Scripts" or "Scenes" or "Prefabs" or "Materials" or "Editor" or "Textures" or "Audio" or "Models", "Pasta inválida em " + relative);
            var file = parts[2];
            Check(file.Length is >= 1 and <= 160 && file.IndexOfAny(Path.GetInvalidFileNameChars()) == -1 && !file.EndsWith('.') && !file.EndsWith(' ') &&
                !Regex.IsMatch(file, @"^(con|aux|prn|nul|com\d|lpt\d)(\.|$)", RegexOptions.IgnoreCase), "Nome de arquivo inválido em " + relative);
        }
        string path = DirectoryName;
        foreach (string part in parts)
        {
            path = Path.Combine(path, part); GuardLink(path);
        }
        if (!Path.GetFullPath(path).StartsWith(Path.TrimEndingDirectorySeparator(DirectoryName) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new IOException("Arquivo fora da pasta do projeto.");
        return path;
    }
    static Dictionary<string, byte[]> Files(JsonObject project)
    {
        var files = new Dictionary<string, byte[]>(Case);
        var settings = new JsonObject();
        var entries = new JsonObject();
        foreach (var pair in project) if (!Buckets.ContainsKey(pair.Key)) settings[pair.Key] = pair.Value?.DeepClone();
        foreach (var (bucket, _) in Buckets)
        {
            if (project[bucket] is null) continue;
            var links = new JsonArray();
            entries[bucket] = links;
            foreach (var item in project.Objects(bucket))
            {
                string name = item.S("name"), id = item.S("id");
                Check(Regex.IsMatch(id, @"^[a-zA-Z0-9_-]{1,80}$"), "Identificador inválido em " + name);
                var link = new JsonObject { ["id"] = id };
                string stem = Stem(name);
                byte[] content;
                if (bucket == "assets")
                {
                    string data = item.S("data"); int sep = data.IndexOf(";base64,", StringComparison.Ordinal);
                    Check(data.StartsWith("data:") && sep > 5 && data.Length <= 45000000, "Recurso inválido. " + name);
                    link["mime"] = data[5..sep]; link["kind"] = item.S("kind"); link["name"] = name;
                    stem = Stem(Path.GetFileNameWithoutExtension(name));
                    content = Convert.FromBase64String(data[(sep + 8)..]);
                }
                else if (bucket is "scripts" or "editorTools")
                {
                    content = Utf8.GetBytes(item.S("code")); link["name"] = name;
                    stem = Stem(Path.GetFileNameWithoutExtension(name));
                }
                else content = Serialize(item);
                string prefix = Prefix(bucket, link), extension = Extension(bucket, link);
                string path = prefix + stem + "." + extension;
                if (files.ContainsKey(path)) path = prefix + stem + "-" + id + "." + extension;
                Check(files.TryAdd(path, content), "Há dois arquivos com o mesmo caminho. " + path);
                link["path"] = path;
                links.Add(link);
            }
        }
        files[Entry] = Serialize(new JsonObject { ["somniumFolder"] = 1, ["project"] = settings, ["files"] = entries });
        Check(files.Values.Sum(f => (long)f.Length) <= Limit * 2L, "A pasta ultrapassa o limite de 192 MiB de arquivos de autoria.");
        return files;
    }
    public JsonObject ReadProject()
    {
        var known = new Dictionary<string, string>(Case);
        long total = 0;
        byte[] Bytes(string key)
        {
            var path = Resolve(key);
            var file = new FileInfo(path);
            Check(!known.ContainsKey(key), "Arquivo repetido no índice. " + key);
            Check(file.Exists, "Arquivo ausente. " + key);
            total += file.Length; Check(file.Length <= Limit && total <= Limit * 2L, "O projeto em pasta excede o limite de leitura.");
            var data = File.ReadAllBytes(path); known.Add(key, Digest(data));
            return data;
        }
        var root = JsonNode.Parse(Text(Bytes(Entry)))?.AsObject() ?? throw new InvalidDataException("Índice vazio.");
        Check(root.N("somniumFolder") == 1 && root["files"] is JsonObject && root["project"] is JsonObject, "Índice de pasta incompatível.");
        var doc = root["project"]!.DeepClone().AsObject();
        var index = root["files"]!.AsObject();
        foreach (var bucket in Buckets.Keys) Check(!doc.ContainsKey(bucket), "O índice mistura arquivos e conteúdo embutido.");
        foreach (var (bucket, nodes) in index)
        {
            Check(Buckets.ContainsKey(bucket) && nodes is JsonArray, "Categoria de arquivos inválida. " + bucket);
            var result = new JsonArray(); doc[bucket] = result;
            foreach (var node in nodes!.AsArray())
            {
                var link = node?.AsObject() ?? throw new InvalidDataException("Referência de arquivo vazia.");
                string file = link.S("path"), id = link.S("id");
                Check(file.StartsWith(Prefix(bucket, link), StringComparison.Ordinal) && file.EndsWith("." + Extension(bucket, link), StringComparison.OrdinalIgnoreCase),
                    "Arquivo de categoria incompatível. " + file);
                var data = Bytes(file);
                if (bucket == "assets")
                {
                    Check(data.Length <= 33750000, "Mídia maior que o limite do projeto. " + file);
                    result.Add(new JsonObject
                    {
                        ["id"] = id,
                        ["name"] = link.S("name"),
                        ["kind"] = link.S("kind"),
                        ["data"] = "data:" + link.S("mime") + ";base64," + Convert.ToBase64String(data)
                    });
                }
                else if (bucket is "scripts" or "editorTools")
                {
                    result.Add(new JsonObject { ["id"] = id, ["name"] = link.S("name"), ["code"] = Text(data) });
                }
                else
                {
                    var item = JsonNode.Parse(Text(data))?.AsObject();
                    Check(item != null && item.S("id") == id, "O ID não corresponde ao índice. " + file);
                    result.Add(item);
                }
            }
        }
        Check(Utf8.GetByteCount(doc.ToJsonString()) <= Limit, "O projeto reconstruído ultrapassa 96 MiB.");
        signatures = known;
        UpdateStamps();
        return doc;
    }
    void UpdateStamps()
    {
        stamps.Clear();
        foreach (string f in signatures.Keys)
        {
            var info = new FileInfo(Resolve(f)); stamps.Add(f, (info.Length, info.LastWriteTimeUtc));
        }
    }
    public string? ChangedFile()
    {
        foreach (var (file, expected) in stamps)
        {
            var info = new FileInfo(Resolve(file));
            if (!info.Exists || expected != (info.Length, info.LastWriteTimeUtc)) return file;
        }
        return null;
    }
    void Verify(string relative)
    {
        string path = Resolve(relative);
        if (signatures.TryGetValue(relative, out string? digest))
        {
            var info = new FileInfo(path);
            if (!info.Exists || info.Length > Limit || Digest(File.ReadAllBytes(path)) != digest)
                throw new IOException("O arquivo foi alterado fora da Somnium. " + relative + ". Recarregue a pasta ou salve uma cópia.");
        }
        else if (File.Exists(path) || Directory.Exists(path)) throw new IOException("Já existe um arquivo fora do índice. " + relative);
    }

    public void Save(JsonObject project, Action? beforeWrite = null)
    {
        Check(Utf8.GetByteCount(project.ToJsonString()) <= Limit, "O projeto ultrapassa 96 MiB.");
        var files = Files(project);
        var next = files.ToDictionary(item => item.Key, item => Digest(item.Value), Case);
        if (signatures.Count == 0 && Directory.Exists(DirectoryName) && Directory.EnumerateFileSystemEntries(DirectoryName).Any())
            throw new IOException("Escolha uma pasta nova ou vazia.");
        var all = signatures.Keys.Union(next.Keys, Case).OrderBy(key => Case.Equals(key, Entry)).ToArray();
        foreach (string key in all) Verify(key);
        var changes = all.Where(k => !next.TryGetValue(k, out var hash) || signatures.GetValueOrDefault(k) != hash).ToArray();
        var stage = new Dictionary<string, string>(Case);
        var applied = new Stack<(string path, string? before, bool wrote)>();
        string suffix = ".somnium-" + Guid.NewGuid().ToString("N");
        try
        {
            foreach (string key in changes)
            {
                if (!files.TryGetValue(key, out var content)) continue;
                string path = Resolve(key);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                string temporary = path + suffix;
                using var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                stage.Add(key, temporary); file.Write(content);
            }
            // Uma nova verificação protege contra gravações durante a preparação.
            foreach (var key in all) Verify(key);
            beforeWrite?.Invoke();
            foreach (string key in changes)
            {
                string path = Resolve(key);
                Verify(key);
                string? backup = signatures.ContainsKey(key) ? path + suffix + ".old" : null;
                bool write = stage.TryGetValue(key, out string? temp);
                if (backup != null && write) File.Replace(temp!, path, backup);
                else if (backup != null) File.Move(path, backup);
                else File.Move(temp!, path);
                applied.Push((path, backup, write));
            }
        }
        catch
        {
            foreach (var item in applied)
            {
                if (item.before != null) File.Move(item.before, item.path, true);
                else if (item.wrote) File.Delete(item.path);
            }
            throw;
        }
        finally
        {
            foreach (string temp in stage.Values) if (File.Exists(temp)) File.Delete(temp);
        }
        signatures = next; UpdateStamps();
        foreach (var entry in applied) if (entry.before != null)
        {
            try { File.Delete(entry.before); } catch (IOException ex) { Debug.WriteLine(ex); }
        }
    }
}
