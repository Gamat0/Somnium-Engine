// SPDX-License-Identifier: MIT
using System.Security.Cryptography;
using System.Text;

namespace Somnium.Windows;

internal enum ProjectAccess { Available, Missing, Unreadable }

internal sealed record HubProject(string Path, string Name, string Mode, string Template, string Version,
    int Scenes, DateTime Opened, DateTime Modified, bool Open, string? Preview, string SavedEditor = "",
    ProjectAccess Access = ProjectAccess.Available)
{
    internal bool Unavailable => Access != ProjectAccess.Available;
    internal string AccessAction => Access == ProjectAccess.Missing ? "Localizar…" : "Verificar";
    internal bool IsFolder => ProjectTree.Matches(Path);
    internal string Location => IsFolder ? System.IO.Path.GetDirectoryName(Path)! : Path;
    internal string Format => IsFolder ? "Pasta" : "Portátil";
}

internal static class RecentProjects
{
    // Arquivos individuais permitem a vários editores atualizar a biblioteca simultaneamente.
    static string Folder(string documents) => Path.Combine(documents, "Preferencias", "Recentes");
    internal static string Hash(string path) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(path).ToUpperInvariant())));
    static string Entry(string documents, string path) => Path.Combine(Folder(documents), Hash(path) + ".json");
    static string Preview(string documents, string path) => Path.Combine(Folder(documents), Hash(path) + ".jpg");
    internal static void Write(string path, object value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp = path + "." + Id() + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(value));
            File.Move(temp, path, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
    internal static void ForgetDeleted(string documents, string path)
    {
        if (HubProjects.Exists(path)) return;
        foreach (var file in new[] { Preview(documents, path), Entry(documents, path) })
        {
            try
            {
                HubProjects.CheckLinks(file);
                if (File.Exists(file)) File.Delete(file);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Debug.WriteLine(ex.Message); }
        }
    }
    internal static void Hide(string documents, string path, bool hidden = true)
    {
        var meta = PreviousEntry(documents, path) ?? new JsonObject();
        meta["path"] = path;
        meta["hidden"] = hidden;
        Write(Entry(documents, path), meta);
    }
    // O campo version do documento pertence ao jogo. Registre o editor que gravou
    // esta revisão só no perfil local e nunca deduza a origem pela versão em execução.
    static string KnownEditor(JsonObject? meta, FileInfo file)
    {
        if (meta == null || !long.TryParse(meta.S("modified"), out var modified) ||
            file.LastWriteTimeUtc.Ticks != modified || !long.TryParse(meta.S("length"), out var length) ||
            file.Length != length) return "";
        string version = meta.S("savedEditor");
        return version.Length <= 48 && version.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '+') ? version : "";
    }
    static JsonObject? PreviousEntry(string documents, string path)
    {
        try
        {
            var entry = new FileInfo(Entry(documents, path));
            if (!entry.Exists || entry.Length > 65536 || entry.Attributes.HasFlag(FileAttributes.ReparsePoint)) return null;
            return Read(entry.FullName);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        { return null; }
    }
    static string PriorEditor(string documents, FileInfo file, string id)
    {
        var meta = PreviousEntry(documents, file.FullName);
        return meta.S("projectId") == id ? KnownEditor(meta, file) : "";
    }
    internal static bool Remember(string documents, string path, JsonObject project, SceneRenderer? renderer = null, string? savedEditor = null)
    {
        try
        {
            var start = project.Item("scenes", project.S("start"));
            string template = project.S("template");
            string? preview = null;
            if (renderer != null)
            {
                string file = Preview(documents, path), temporary = file + "." + Id() + ".tmp";
                try
                {
                    Directory.CreateDirectory(Folder(documents));
                    using var frame = renderer.Capture();
                    using var photo = new Bitmap(480, 270);
                    using (var graphics = Graphics.FromImage(photo))
                    {
                        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        FillImage(graphics, frame, new Rectangle(0, 0, 480, 270));
                    }
                    photo.Save(temporary, ImageFormat.Jpeg);
                    File.Move(temporary, file, true);
                    preview = file;
                }
                catch (Exception ex) { Debug.WriteLine(ex.Message); }
                finally { if (File.Exists(temporary)) File.Delete(temporary); }
            }
            var source = new FileInfo(path);
            Write(Entry(documents, path), new
            {
                path,
                name = project.S("name"),
                projectId = project.S("id"),
                savedEditor = savedEditor ?? PriorEditor(documents, source, project.S("id")),
                modified = source.LastWriteTimeUtc.Ticks,
                length = source.Length,
                mode = start.S("mode"),
                template,
                scenes = project.A("scenes").Count,
                version = project.S("version"),
                image = preview != null
            });
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        { Debug.WriteLine(ex.Message); return false; }
    }

    // Só o usuário identifica o destino. Cópias do mesmo arquivo podem ter o mesmo ID.
    internal static bool Relink(string documents, HubPreferences preferences, HubProject old, string destination)
    {
        var meta = PreviousEntry(documents, old.Path);
        if (!old.Unavailable || meta.S("projectId") == "" || meta.B("hidden") ||
            WindowInstance.IsOpen(ProjectRequest.Key(old.Path)))
            throw new IOException("A situação do projeto mudou. Atualize a biblioteca com F5.");
        HubProjects.CheckSource(destination);
        string path = ProjectRequest.ProjectPath(destination);
        HubProjects.RequireOutsideTrash(path);
        HubProjects.CheckLinks(path);
        string from = Hash(old.Path), to = Hash(path);
        if (from != to && HubProjects.Exists(old.Path))
            throw new IOException("O caminho anterior ainda existe. Verifique o acesso e atualize a biblioteca com F5.");
        if (!Studio.IsProjectPath(path) || ProjectTree.Matches(path) != old.IsFolder)
            throw new IOException("Selecione o projeto original no mesmo formato.");
        var project = HubProjects.ReadProject(path);
        if (project.S("id") != meta.S("projectId"))
            throw new IOException("O arquivo selecionado pertence a outro projeto. Escolha o original.");
        var file = new FileInfo(path);
        string saved = PriorEditor(documents, file, project.S("id"));
        if (!Remember(documents, path, project, savedEditor: saved == "" ? KnownEditor(meta, file) : saved))
            throw new IOException("Não foi possível registrar o novo local no perfil do Hub.");
        if (from == to) return true;
        if (preferences.Stars.Remove(from) && !preferences.Stars.Contains(to)) preferences.Stars.Add(to);
        if (preferences.Labels.TryGetValue(from, out var tags))
        {
            var combined = preferences.TagsFor(path).Union(tags, StringComparer.CurrentCultureIgnoreCase).ToArray();
            if (combined.Length <= 5)
            {
                preferences.Labels[to] = combined;
                preferences.Labels.Remove(from);
            }
        }
        preferences.Save(documents);
        ForgetDeleted(documents, old.Path);
        return !preferences.Labels.ContainsKey(from);
    }

    static void CheckReadable(string path)
    {
        using var probe = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
    }

    internal static List<HubProject> List(string documents, string? preferred = null)
    {
        var known = new Dictionary<string, (DateTime date, JsonObject? data)>(StringComparer.OrdinalIgnoreCase);
        var recents = new DirectoryInfo(Folder(documents));
        if (recents.Exists)
        {
            foreach (var entry in recents.EnumerateFiles("*.json"))
            {
                try
                {
                    if (entry.Length > 65536 || entry.Attributes.HasFlag(FileAttributes.ReparsePoint)) continue;
                    var item = Read(entry.FullName);
                    var path = item.S("path");
                    if (!Path.IsPathFullyQualified(path) || !entry.Name.Equals(Hash(path) + ".json", StringComparison.OrdinalIgnoreCase)) continue;
                    if (!path.EndsWith(".somnium", StringComparison.OrdinalIgnoreCase) && !ProjectTree.Matches(path)) continue;
                    known[path] = (entry.LastWriteTime, item);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or JsonException or ArgumentException)
                { Debug.WriteLine(ex.Message); }
            }
        }
        var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Path.Combine(documents, "Projetos") };
        if (!string.IsNullOrEmpty(preferred)) roots.Add(preferred);
        foreach (string root in roots)
        {
            try
            {
                var projects = new DirectoryInfo(root);
                if (!projects.Exists) continue;
                var trees = projects.EnumerateDirectories().Where(d => !d.Attributes.HasFlag(FileAttributes.ReparsePoint) && !d.Name.Equals(".Somnium-Lixeira", StringComparison.OrdinalIgnoreCase) && !d.Name.StartsWith(".novo-", StringComparison.OrdinalIgnoreCase))
                    .Select(d => new FileInfo(Path.Combine(d.FullName, ProjectTree.Entry))).Where(f => f.Exists);
                foreach (var file in projects.EnumerateFiles("*.somnium").Concat(trees))
                    known.TryAdd(file.FullName, (file.LastWriteTime, null));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Debug.WriteLine(ex.Message); }
        }
        var result = new List<HubProject>();
        foreach (var (path, info) in known.OrderByDescending(k => k.Value.date))
        {
            var meta = info.data;
            if (meta.B("hidden")) continue;
            void Unavailable(ProjectAccess state = ProjectAccess.Unreadable)
            {
                // Um item encontrado por varredura nunca deve virar um recente fantasma.
                if (meta.S("projectId") == "" || meta.S("name") == "") return;
                result.Add(new(path, meta.S("name"), meta.S("mode"), meta.S("template"), meta.S("version"),
                    (int)meta.N("scenes"), info.date, DateTime.MinValue,
                    WindowInstance.IsOpen(ProjectRequest.Key(path)), null, Access: state));
            }
            try
            {
                var file = new FileInfo(path);
                if (!file.Exists) { Unavailable(ProjectAccess.Missing); continue; }
                if ((file.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Offline)) != 0)
                { Unavailable(); continue; }
                string name = meta.S("name"), mode = meta.S("mode"), template = meta.S("template"), version = meta.S("version");
                int scenes = (int)meta.N("scenes");
                long.TryParse(meta.S("modified"), out var modified);
                bool fresh = file.LastWriteTimeUtc.Ticks == modified &&
                    (meta?["length"] == null || file.Length == meta.N("length"));
                bool tree = ProjectTree.Matches(path);
                if (!fresh || tree || mode == "" || name == "")
                {
                    var root = Read(path);
                    var doc = tree ? root["project"]?.AsObject() : root;
                    if (doc == null || doc.S("id") == "" || doc.S("start") == "") { Unavailable(); continue; }
                    name = doc.S("name", file.Name);
                    version = doc.S("version"); template = doc.S("template");
                    if (tree)
                    {
                        var refs = root["files"];
                        if (refs?["scenes"] is not JsonArray) { Unavailable(); continue; }
                        var link = refs.Item("scenes", doc.S("start"));
                        if (link == null) { Unavailable(); continue; }
                        string start = new ProjectTree(file.DirectoryName!).Resolve(link.S("path"));
                        // A cena pode ser movida sem que a data do índice mude.
                        if (fresh && mode != "" && File.GetLastWriteTimeUtc(start) <= file.LastWriteTimeUtc) CheckReadable(start);
                        else mode = Read(start).S("mode");
                        scenes = refs.A("scenes").Count;
                    }
                    else
                    {
                        if (doc["scenes"] is not JsonArray levels || doc.Item("scenes", doc.S("start")) is not { } start) { Unavailable(); continue; }
                        mode = start.S("mode"); scenes = levels.Count;
                    }
                }
                else CheckReadable(path);
                var image = fresh && meta.B("image") ? Preview(documents, path) : null;
                result.Add(new(path, name, mode, template, version, scenes, info.date, file.LastWriteTime,
                    WindowInstance.IsOpen(ProjectRequest.Key(path)), image, KnownEditor(meta, file)));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or JsonException or ArgumentException or InvalidDataException or InvalidCastException)
            { Debug.WriteLine(ex.Message); Unavailable(); }
        }
        return result;
    }
}
