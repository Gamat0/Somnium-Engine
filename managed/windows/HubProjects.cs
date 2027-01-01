// SPDX-License-Identifier: MIT
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Somnium.Windows;

internal sealed class HubPreferences
{
    public string DefaultFolder { get; set; } = "";
    public bool FolderProject { get; set; } = true;
    public bool Cards { get; set; }
    public bool FavoritesFirst { get; set; } = true;
    public bool Software { get; set; }
    public int Order { get; set; }
    public List<string> Stars { get; set; } = [];
    public List<string> Editors { get; set; } = [];
    public Dictionary<string, string[]> Labels { get; set; } = new();
    internal string[] TagsFor(string path) => Labels.GetValueOrDefault(RecentProjects.Hash(path)) ?? [];
    internal void SetTags(string path, string input)
    {
        string key = RecentProjects.Hash(path);
        var tags = input.Split([',', ';'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(t => t.TrimStart('#').Trim()).Where(t => t.Length > 0)
            .Distinct(StringComparer.CurrentCultureIgnoreCase).ToArray();
        if (tags.Length > 5 || tags.Any(t => t.Length > 24 || t.Any(char.IsControl)))
            throw new IOException("Use até cinco etiquetas de no máximo 24 caracteres cada.");
        if (tags.Length == 0) Labels.Remove(key); else Labels[key] = tags;
    }
    internal string Projects(string documents) => DefaultFolder == "" ? Path.Combine(documents, "Projetos") : DefaultFolder;
    internal bool Starred(string path) => Stars.Contains(RecentProjects.Hash(path));
    static string FileName(string documents) => Path.Combine(documents, "Preferencias", "Hub.json");

    internal static HubPreferences Load(string documents)
    {
        try
        {
            var file = new FileInfo(FileName(documents));
            if (file.Exists && file.Length < 1024 * 1024)
            {
                var result = JsonSerializer.Deserialize<HubPreferences>(File.ReadAllText(file.FullName)) ?? new();
                result.Stars ??= []; result.Editors ??= []; result.Labels ??= new();
                foreach (var k in result.Labels.Where(kv => kv.Value == null || kv.Value.Any(string.IsNullOrWhiteSpace)).Select(kv => kv.Key).ToArray()) result.Labels.Remove(k);
                result.Order = Math.Clamp(result.Order, 0, 3);
                if (string.IsNullOrEmpty(result.DefaultFolder) || !Path.IsPathFullyQualified(result.DefaultFolder))
                    result.DefaultFolder = "";
                return result;
            }
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or ArgumentException) { Debug.WriteLine(ex.Message); }
        return new();
    }
    internal void Save(string documents) => RecentProjects.Write(FileName(documents), this);
}

internal static class HubProjects
{
    internal static string Target(string parent, string title, bool folder)
    {
        if (!Path.IsPathFullyQualified(parent)) throw new InvalidDataException("Informe o caminho completo da pasta.");
        if (string.IsNullOrWhiteSpace(title) || title.Length > 80 || title != title.Trim() || title.EndsWith('.')
            || title.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || title.StartsWith('.')
            || Regex.IsMatch(title, @"^(con|aux|nul|prn|com[0-9¹²³]|lpt[0-9¹²³])(?:\.|$)", RegexOptions.IgnoreCase))
            throw new InvalidDataException("Use um nome válido no Windows com até 80 caracteres.");
        parent = Path.GetFullPath(parent);
        if (File.Exists(parent)) throw new IOException("Escolha uma pasta para o projeto.");
        CheckDestination(parent);
        var target = Path.Combine(parent, title + (folder ? "" : ".somnium"));
        if (Exists(target)) throw new IOException("Já existe um item com esse nome. Escolha outro nome ou local.");
        return target;
    }

    internal static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);

    // Uma pasta da Unity não tem manifesto da Somnium. Reconheça também a
    // seleção de Assets, sem percorrer os recursos ou registrar a origem.
    internal static string? UnityRoot(string path)
    {
        if (!Directory.Exists(path) || File.Exists(Path.Combine(path, ProjectTree.Entry))) return null;
        var directory = new DirectoryInfo(path);
        static bool Matches(string root) => Directory.Exists(Path.Combine(root, "Assets"))
            && Directory.Exists(Path.Combine(root, "ProjectSettings"));
        if (Matches(directory.FullName)) return directory.FullName;
        return directory.Name.Equals("Assets", StringComparison.OrdinalIgnoreCase) &&
            directory.Parent is { } parent && Matches(parent.FullName) ? parent.FullName : null;
    }

    internal static string? UnityEditorVersion(string root)
    {
        var file = Path.Combine(root, "ProjectSettings", "ProjectVersion.txt");
        try
        {
            CheckLinks(file);
            using var stream = File.OpenRead(file);
            if (stream.Length > 16384) return null;
            using var reader = new StreamReader(stream);
            char[] buffer = new char[16384];
            string data = new(buffer, 0, reader.ReadBlock(buffer, 0, buffer.Length));
            foreach (string key in new[] { "m_EditorVersion", "m_EditorVersionWithRevision" })
            {
                var match = Regex.Match(data, @"(?m)^[ \t]*" + key +
                    @":[ \t]*(\d{1,5}\.\d{1,4}\.\d{1,4}[a-zA-Z0-9]{0,16})(?:[ \t]+\([0-9a-fA-F]{1,64}\))?[ \t]*\r?$");
                if (match.Success) return match.Groups[1].Value;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Debug.WriteLine(ex.Message); }
        return null;
    }

    internal static void CheckSource(string path)
    {
        if (UnityRoot(path) is not { } root) return;
        string version = UnityEditorVersion(root) ?? "desconhecida";
        throw new IOException($"Projeto da Unity · versão do Editor {version}\nDestino da importação · Somnium {Hub.VersionName}\n\n" +
            "Crie ou abra um projeto da Somnium em outra pasta. No Editor, escolha Recursos → Importar da Unity " +
            "e selecione as cenas, prefabs e demais recursos em Assets. Mantenha os arquivos .meta ao lado dos originais.\n\n" +
            "A pasta da Unity permanece intacta.");
    }

    static bool IsInstallation(DirectoryInfo folder) =>
        folder.FullName.Equals(Path.TrimEndingDirectorySeparator(Root), StringComparison.OrdinalIgnoreCase) ||
        File.Exists(Path.Combine(folder.FullName, "Somnium.exe")) &&
        File.Exists(Path.Combine(folder.FullName, "Library", "catalog.json"));
    internal static void CheckDestination(string directory)
    {
        for (var d = new DirectoryInfo(directory); d != null; d = d.Parent)
        {
            if (d.Name.Equals(".Somnium-Lixeira", StringComparison.OrdinalIgnoreCase) ||
                IsInstallation(d))
                throw new IOException("Escolha um local fora da instalação e da Lixeira.");
            if (File.Exists(Path.Combine(d.FullName, ProjectTree.Entry)))
                throw new IOException("Escolha um local fora de outro projeto em pasta.");
        }
    }
    internal static void RequireOutsideTrash(string path)
    {
        for (var d = new DirectoryInfo(Path.GetDirectoryName(Path.GetFullPath(path))!); d != null; d = d.Parent)
            if (d.Name.Equals(".Somnium-Lixeira", StringComparison.OrdinalIgnoreCase))
                throw new IOException("Restaure o projeto na Lixeira do Hub antes de abri-lo.");
    }

    internal static JsonObject ReadProject(string file)
    {
        var result = ProjectTree.Matches(file) ? new ProjectTree(Path.GetDirectoryName(file)!).ReadProject() : Read(file);
        if (result.S("id") == "" || result.S("start") == "" || result["scenes"] is not JsonArray ||
            result.Item("scenes", result.S("start")) == null)
            throw new InvalidDataException("Não foi possível identificar o projeto e sua cena inicial.");
        return result;
    }
    internal static string Create(string documents, JsonObject source, string title, string parent, bool folder)
    {
        var path = Target(parent, title, folder);
        var doc = source.DeepClone().AsObject();
        doc["id"] = Id(); doc["name"] = title; doc["updated"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        doc.Remove("_recovery");
        Directory.CreateDirectory(parent);
        if (folder)
        {
            var staging = new ProjectTree(Path.Combine(parent, ".novo-" + Id()));
            staging.Save(doc);
            Directory.Move(staging.DirectoryName, path);
            path = Path.Combine(path, ProjectTree.Entry);
        }
        else
        {
            byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(doc);
            if (bytes.Length > 96 * 1024 * 1024) throw new IOException("O projeto excede o limite de 96 MiB.");
            string temp = path + "." + Id() + ".tmp";
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None)) stream.Write(bytes);
                File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        RecentProjects.Remember(documents, path, doc, savedEditor: Hub.VersionName);
        return path;
    }

    internal static void Rename(Form owner, string documents, HubProject project, string name)
    {
        name = name.Trim();
        if (name.Length is < 1 or > 160 || name.Any(char.IsControl)) throw new IOException("O título deve ter de 1 a 160 caracteres.");
        string path = project.Path;
        using var lease = LockForChange(owner, path);
        if (File.GetLastWriteTime(path) != project.Modified) throw new IOException("O projeto mudou. Atualize a lista com F5.");
        byte[] original = File.ReadAllBytes(path);
        var doc = ReadProject(path);
        string folder = Directory.CreateDirectory(Path.Combine(documents, "Backups")).FullName;
        string copy = Path.Combine(folder, "Título-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Id()[..8] + ".somnium");
        File.WriteAllBytes(copy, project.IsFolder ? JsonSerializer.SerializeToUtf8Bytes(doc) : original);
        doc["name"] = name;
        doc["updated"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var target = project.IsFolder ? Read(path) : doc;
        if (project.IsFolder)
        {
            target["project"]!["name"] = name;
            target["project"]!["updated"] = doc["updated"]!.DeepClone();
        }
        string temp = path + "." + Id() + ".tmp";
        try
        {
            File.WriteAllText(temp, target.ToJsonString(new JsonSerializerOptions { WriteIndented = project.IsFolder }));
            if (!original.SequenceEqual(File.ReadAllBytes(path))) throw new IOException("O projeto foi alterado em outro programa.");
            if (new FileInfo(temp).Length > 96L * 1024 * 1024) throw new IOException("Projeto muito grande.");
            File.Move(temp, path, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
        RecentProjects.Remember(documents, path, doc, savedEditor: project.SavedEditor);
    }

    internal static void CheckLinks(string path)
    {
        string? part = Path.GetFullPath(path);
        while (part != null)
        {
            if (Exists(part) && File.GetAttributes(part).HasFlag(FileAttributes.ReparsePoint))
                throw new IOException("O caminho contém um link ou junção. Use o Explorador para verificar a origem.");
            part = Path.GetDirectoryName(part);
        }
    }

    internal static WindowInstance LockForChange(Form owner, string path)
    {
        CheckLinks(path);
        string target = ProjectTree.Matches(path) ? Path.GetDirectoryName(path)! : path;
        for (var d = Directory.GetParent(target); d != null; d = d.Parent)
            if (IsInstallation(d)) throw new IOException("O projeto faz parte de uma instalação da Somnium. Crie uma cópia do modelo.");
        if (target.StartsWith(Root, StringComparison.OrdinalIgnoreCase) ||
            Root.StartsWith(Path.TrimEndingDirectorySeparator(target) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new IOException("Os arquivos da instalação estão protegidos. Crie uma cópia do modelo.");
        if (WindowInstance.IsOpen(ProjectRequest.Key(path))) throw new IOException("Feche o projeto no editor antes de continuar.");
        return WindowInstance.TryAcquire(ProjectRequest.Key(path), owner) ?? throw new IOException("Projeto em uso.");
    }
}
