// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

// Um diretório exclusivo por sessão de edição. O .somnium e a árvore Assets
// continuam passando pelo salvamento normal, com histórico e cópia de segurança.
internal sealed class CodeWorkspace
{
    internal string Folder { get; }
    internal string ProjectId { get; }
    readonly bool adapter;
    readonly Dictionary<string, ScriptSource> shared = new(StringComparer.OrdinalIgnoreCase);
    internal DirectoryInfo Sources => new(Path.Combine(Folder, "Scripts"));

    CodeWorkspace(string folder, string projectId, ScriptSource[] files)
    {
        Folder = folder;
        ProjectId = projectId;
        adapter = ScriptWorkspace.UsesAdapter(files);
        Accept(files);
    }

    internal static CodeWorkspace Create(JsonObject project, ScriptSource[] files, string documents, string runtime)
    {
        var snapshot = new JsonObject
        {
            ["id"] = project.S("id"), ["name"] = project.S("name"), ["version"] = project.S("version"),
            ["scripts"] = new JsonArray(files.Select(f => (JsonNode)f.ToJson()).ToArray())
        };
        string root = Path.Combine(documents, "VSCode");
        Directory.CreateDirectory(root);
        if (File.GetAttributes(root).HasFlag(FileAttributes.ReparsePoint))
            throw new IOException("A pasta VSCode da Somnium não pode ser um link.");
        string path = ScriptWorkspace.Export(snapshot, root, runtime, live: true);
        return new(path, project.S("id"), files);
    }

    internal void Accept(IEnumerable<ScriptSource> files)
    {
        foreach (var f in files) shared[ScriptWorkspace.FileName(f.Name)] = f;
    }

    // Criar um componente pela Somnium mantém abertas as outras abas do VS Code.
    // CreateNew impede substituir um arquivo criado na IDE entre a leitura e a escrita.
    internal bool TryAppend(ScriptSource[] before, ScriptSource added)
    {
        if (!Matches(before) || !adapter && ScriptWorkspace.UsesAdapter([added])) return false;
        string name = ScriptWorkspace.FileName(added.Name);
        using (var stream = new FileStream(Path.Combine(Sources.FullName, name), FileMode.CreateNew, FileAccess.Write))
        using (var writer = new StreamWriter(stream)) writer.Write(added.Code);
        return true;
    }

    static bool Same(string a, string b) => a == b || a.ReplaceLineEndings("\n") == b.ReplaceLineEndings("\n");

    // A base fica na memória. Um manifesto alterado fora do processo não pode
    // transformar uma divergência em atualização automática. Desfazer muda só
    // a cópia local, portanto um novo foco não reaplica a edição desfeita.
    internal List<ScriptUpdate> Compare(ScriptSource[] current)
    {
        ScriptWorkspace.Validate(current);
        var scripts = Sources;
        if (!scripts.Exists || scripts.Attributes.HasFlag(FileAttributes.ReparsePoint) ||
            scripts.Parent!.Attributes.HasFlag(FileAttributes.ReparsePoint) ||
            scripts.Parent.Parent!.Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new IOException("A pasta de scripts da sessão foi movida ou substituída por um link.");
        var disk = ScriptWorkspace.ReadSources(scripts);
        var local = current.ToDictionary(f => ScriptWorkspace.FileName(f.Name), StringComparer.OrdinalIgnoreCase);
        var changes = new List<ScriptUpdate>();
        foreach (var (name, code) in disk)
        {
            shared.TryGetValue(name, out var previous);
            if (!local.TryGetValue(name, out var source))
            {
                // Um arquivo removido ou renomeado na Somnium não deve ressuscitar.
                if (previous == null || !Same(previous.Code, code))
                    changes.Add(new(new(Id(), name, code), true, previous != null));
                continue;
            }
            if (Same(source.Code, code)) { shared[name] = source; continue; }
            if (previous != null && Same(previous.Code, code)) continue;
            bool conflict = previous == null || source.Id != previous.Id || !Same(previous.Code, source.Code);
            changes.Add(new(source with { Code = code }, false, conflict));
        }
        return changes.OrderByDescending(c => c.Conflict).ThenBy(c => c.Source.Name).ToList();
    }

    // Não sobrescreva fontes abertas na IDE. Se uma alteração só existe na
    // Somnium (renomear, desfazer, editar internamente), mantenha a cópia anterior.
    internal bool Matches(ScriptSource[] files) =>
        adapter == ScriptWorkspace.UsesAdapter(files) && shared.Count == files.Length &&
        files.All(f => shared.TryGetValue(ScriptWorkspace.FileName(f.Name), out var other) &&
            f.Id == other.Id && Same(f.Code, other.Code) &&
            File.Exists(Path.Combine(Sources.FullName, ScriptWorkspace.FileName(f.Name))));
}
