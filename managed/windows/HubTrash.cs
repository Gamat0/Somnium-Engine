// SPDX-License-Identifier: MIT
using System.Text.Json.Serialization;
namespace Somnium.Windows;

// O registro fica no perfil. A carga permanece no volume de origem para que
// mover e restaurar sejam renomeações atômicas, inclusive em outro disco.
internal sealed record TrashedProject(string Token, string Original, string Title, DateTime When)
{
    [JsonIgnore] internal bool Folder => ProjectTree.Matches(Original);
    [JsonIgnore] internal string Location => Folder ? Path.GetDirectoryName(Original)! : Original;
    [JsonIgnore] internal string Bin => Path.Combine(Path.GetDirectoryName(Location)!, ".Somnium-Lixeira");
    [JsonIgnore] internal string Stored => Path.Combine(Bin, Token + (Folder ? "" : ".arquivo"));
    [JsonIgnore] internal string Manifest => Folder ? Path.Combine(Stored, ProjectTree.Entry) : Stored;
    internal string Journal(string profile) => Path.Combine(profile, "Lixeira", Token + ".json");
}

internal static class HubTrash
{
    static readonly StringComparer Case = StringComparer.OrdinalIgnoreCase;
    static void Validate(TrashedProject entry, string profile)
    {
        if (!Guid.TryParseExact(entry.Token, "N", out _) || entry.Token.Length != 32 ||
            string.IsNullOrWhiteSpace(entry.Title) || !Path.IsPathFullyQualified(entry.Original)
            || !Case.Equals(entry.Original, Path.GetFullPath(entry.Original))
            || !(entry.Folder || entry.Original.EndsWith(".somnium", StringComparison.OrdinalIgnoreCase))
            || Path.GetDirectoryName(entry.Location) is not string parent || entry.Location.IndexOf(':', 2) >= 0)
            throw new InvalidDataException("Caminho de projeto inválido.");
        if (Case.Equals(entry.Location, profile) || profile.StartsWith(entry.Location + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            || Case.Equals(entry.Location, Path.Combine(profile, "Projetos")))
            throw new IOException("Escolha somente um projeto individual.");
        HubProjects.CheckDestination(parent);
        HubProjects.CheckLinks(entry.Manifest);
        HubProjects.CheckLinks(entry.Journal(profile));
    }
    internal static List<TrashedProject> List(string profile)
    {
        var items = new List<TrashedProject>();
        string dir = Path.Combine(profile, "Lixeira");
        if (!Directory.Exists(dir)) return items;
        HubProjects.CheckLinks(dir);
        foreach (var info in new DirectoryInfo(dir).EnumerateFiles("*.json"))
        {
            try
            {
                if (info.Length > 65536 || info.Attributes.HasFlag(FileAttributes.ReparsePoint)) continue;
                var item = JsonSerializer.Deserialize<TrashedProject>(File.ReadAllText(info.FullName));
                if (item == null) continue;
                Validate(item, profile);
                if (Case.Equals(item.Journal(profile), info.FullName) && File.Exists(item.Manifest)) items.Add(item);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or JsonException or NotSupportedException)
            { Debug.WriteLine(e.Message); }
        }
        return items.OrderByDescending(t => t.When).ToList();
    }

    // A pasta pode ter sido escolhida pelo usuário entre outros documentos.
    // Só aceitamos arquivos do índice e seus ancestrais, nunca um link ou
    // diretório extra. Repetimos a conferência antes do descarte definitivo.
    static (JsonObject doc, string[] files, string[] directories) Inventory(string path, bool folder)
    {
        if (!folder) return (HubProjects.ReadProject(path), [path], []);
        var tree = new ProjectTree(Path.GetDirectoryName(path)!);
        var doc = tree.ReadProject();
        if (doc.S("id") == "" || doc.Item("scenes", doc.S("start")) == null) throw new InvalidDataException("Projeto inválido.");
        var files = tree.TrackedPaths.ToHashSet(Case);
        var directories = new HashSet<string>(Case) { tree.DirectoryName };
        foreach (var file in files)
        {
            string parent = Path.GetDirectoryName(file)!;
            while (directories.Add(parent)) parent = Path.GetDirectoryName(parent)!;
        }
        foreach (string dir in directories)
        {
            HubProjects.CheckLinks(dir);
            foreach (var child in new DirectoryInfo(dir).EnumerateFileSystemInfos())
                if (child.Attributes.HasFlag(FileAttributes.ReparsePoint)
                    || !(child is DirectoryInfo ? directories : files).Contains(child.FullName))
                    throw new IOException("Há conteúdo fora do índice do projeto (" + child.Name + "). Para preservar esses arquivos, use Remover da lista ou organize a pasta no Explorador.");
        }
        return (doc, files.OrderBy(f => ProjectTree.Matches(f)).ToArray(), directories.OrderByDescending(d => d.Length).ToArray());
    }
    static void Move(TrashedProject item, bool restore)
    {
        string from = restore ? item.Stored : item.Location, to = restore ? item.Location : item.Stored;
        if (HubProjects.Exists(to)) throw new IOException("O destino já está ocupado. Mova o item existente para outro local e tente novamente.");
        if (item.Folder) Directory.Move(from, to);
        else File.Move(from, to);
    }
    internal static TrashedProject Send(Form owner, string profile, HubProject project)
    {
        var item = new TrashedProject(Id(), project.Path, project.Name, DateTime.UtcNow);
        Validate(item, profile);
        using var lease = HubProjects.LockForChange(owner, project.Path);
        if (File.GetLastWriteTime(project.Path) != project.Modified) throw new IOException("O projeto mudou. Atualize a lista com F5.");
        Inventory(project.Path, item.Folder);
        var dir = Directory.CreateDirectory(item.Bin);
        HubProjects.CheckLinks(item.Bin);
        dir.Attributes |= FileAttributes.Hidden;
        RecentProjects.Write(item.Journal(profile), item);
        try { Move(item, false); }
        catch { File.Delete(item.Journal(profile)); throw; }
        // O arquivo ausente já sai da lista de recentes. Uma falha de cache
        // não deve ser confundida com falha ao mover o projeto.
        try { RecentProjects.Hide(profile, project.Path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Debug.WriteLine(ex.Message); }
        return item;
    }
    static void ValidateStored(string profile, TrashedProject item)
    {
        Validate(item, profile);
        if (JsonSerializer.Deserialize<TrashedProject>(File.ReadAllText(item.Journal(profile))) != item)
            throw new IOException("A lixeira foi alterada. Atualize com F5.");
    }
    static void Cleanup(string profile, TrashedProject item)
    {
        try
        {
            File.Delete(item.Journal(profile));
            if (!Directory.EnumerateFileSystemEntries(item.Bin).Any()) Directory.Delete(item.Bin, false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Debug.WriteLine(ex.Message); }
    }
    internal static void Restore(Form owner, string profile, TrashedProject item)
    {
        ValidateStored(profile, item);
        using var lease = HubProjects.LockForChange(owner, item.Original);
        using var sourceLease = HubProjects.LockForChange(owner, item.Manifest);
        var (doc, _, _) = Inventory(item.Manifest, item.Folder);
        Move(item, true);
        RecentProjects.Remember(profile, item.Original, doc);
        Cleanup(profile, item);
    }
    internal static void Erase(Form owner, string profile, TrashedProject item)
    {
        ValidateStored(profile, item);
        using var lease = HubProjects.LockForChange(owner, item.Manifest);
        var (_, files, directories) = Inventory(item.Manifest, item.Folder);
        foreach (var file in files)
        {
            using var probe = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }
        foreach (var file in files) { HubProjects.CheckLinks(file); File.Delete(file); }
        foreach (var dir in directories) Directory.Delete(dir, false);
        RecentProjects.ForgetDeleted(profile, item.Original);
        Cleanup(profile, item);
    }
}
