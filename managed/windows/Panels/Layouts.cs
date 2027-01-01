// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    sealed record WorkspaceLayout(string Id, string Name, JsonObject Data);
    sealed record LayoutCollection(int Version, List<WorkspaceLayout> Items, string Startup);
    const int LayoutLimit = 24, LayoutNameLimit = 40;
    static readonly string[] LayoutNames = ["Padrão com tutoriais", "Compacto", "Cena e jogo em colunas",
        "Cena e jogo em linhas", "Desempenho", "Materiais", "Apresentação"];
    string LayoutFile => Path.Combine(Documents, "Preferencias", "Layouts.json");
    bool layoutInitialized;

    static bool ValidLayoutName(string? name) => !string.IsNullOrWhiteSpace(name) &&
        name.Length <= LayoutNameLimit && name.Trim() == name && !name.Any(char.IsControl);
    static bool LayoutError(Exception ex) => ex is UnauthorizedAccessException or IOException or InvalidDataException
        or JsonException or InvalidOperationException or InvalidCastException or FormatException;
    static bool KnownLayout(string id, List<WorkspaceLayout> items) =>
        items.Any(p => p.Id == id) || Enumerable.Range(0, LayoutNames.Length).Any(n => id == $"preset{n}");

    // O nome escolhido pelo usuário nunca participa do caminho do arquivo.
    static LayoutCollection ReadLayouts(string path)
    {
        var file = new FileInfo(path);
        if (file.Directory is { Exists: true } dir && dir.Attributes.HasFlag(FileAttributes.ReparsePoint)
            || file.Exists && file.Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new InvalidDataException("Pasta de layouts inválida.");
        if (!file.Exists) return new(1, [], "");
        using var input = file.OpenRead();
        if (input.Length is <= 0 or > 262144) throw new InvalidDataException("Tamanho inválido da biblioteca de layouts.");
        var state = JsonSerializer.Deserialize<LayoutCollection>(input, JsonSerializerOptions.Web);
        if (state is not { Version: 1, Items.Count: <= LayoutLimit, Startup: not null }
            || state.Items.Any(p => p == null || !Guid.TryParseExact(p.Id, "N", out _) || !ValidLayoutName(p.Name)
                || p.Data == null || !p.Data.ContainsKey("leftRatio"))
            || state.Items.DistinctBy(p => p.Id).Count() != state.Items.Count
            || state.Items.DistinctBy(p => p.Name, StringComparer.OrdinalIgnoreCase).Count() != state.Items.Count
            || state.Startup != "" && !KnownLayout(state.Startup, state.Items))
            throw new InvalidDataException("Biblioteca de layouts inválida.");
        return state;
    }

    sealed class LayoutStore(string path)
    {
        internal LayoutCollection Current { get; private set; } = ReadLayouts(path);
        internal string Write(string key, string name, JsonObject data)
        {
            name = name.Trim();
            if (!ValidLayoutName(name)) throw new InvalidDataException($"Use um nome de 1 a {LayoutNameLimit} caracteres.");
            var items = Current.Items.ToList();
            if (items.Any(v => v.Id != key && string.Equals(v.Name, name, StringComparison.OrdinalIgnoreCase))
                || LayoutNames.Contains(name, StringComparer.OrdinalIgnoreCase))
                throw new InvalidDataException("Já existe um layout com esse nome.");
            if (key == "")
            {
                if (items.Count == LayoutLimit) throw new InvalidDataException("Remova um layout para salvar outro.");
                key = Id();
                items.Add(new(key, name, data));
            }
            else
            {
                int at = items.FindIndex(p => p.Id == key);
                if (at < 0) throw new InvalidDataException("Layout não encontrado.");
                items[at] = new(key, name, data);
            }
            Commit(Current with { Items = items });
            return key;
        }
        internal void Delete(string id)
        {
            var items = Current.Items.Where(p => p.Id != id).ToList();
            if (items.Count == Current.Items.Count) return;
            Commit(Current with { Items = items, Startup = Current.Startup == id ? "" : Current.Startup });
        }
        internal void SetStartup(string id)
        {
            if (id != "" && !KnownLayout(id, Current.Items)) throw new InvalidDataException("Layout não encontrado.");
            Commit(Current with { Startup = id });
        }
        void Commit(LayoutCollection next)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            // Abertura simultânea de projetos não pode sobrescrever um perfil mais novo.
            using var guard = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None,
                1, FileOptions.DeleteOnClose);
            var disk = ReadLayouts(path);
            if (JsonSerializer.Serialize(disk) != JsonSerializer.Serialize(Current))
                throw new InvalidDataException("O perfil mudou em outra janela. Reabra Layout.");
            var bytes = JsonSerializer.SerializeToUtf8Bytes(next, JsonSerializerOptions.Web);
            if (bytes.Length > 262144) throw new InvalidDataException("A biblioteca atingiu o tamanho máximo.");
            string staging = path + "." + Id() + ".tmp";
            try
            {
                File.WriteAllBytes(staging, bytes); File.Move(staging, path, true);
                Current = next;
            }
            finally { if (File.Exists(staging)) File.Delete(staging); }
        }
    }

    static IEnumerable<WorkspaceLayout> StandardLayouts()
    {
        for (int i = 0; i < LayoutNames.Length; i++)
        {
            // Geometria em proporções. A disposição real respeita os mínimos do editor.
            var data = new JsonObject
            {
                ["showLessons"] = i == 0, ["showHierarchy"] = i < 4,
                ["showInspector"] = i is not (4 or 6), ["showProject"] = i != 6,
                ["assetsRatio"] = i switch { 3 => .2, 4 => .4, 5 => .5, _ => .33 },
                ["inspectorRatio"] = i == 5 ? .29 : .211,
                ["split"] = i == 2 ? 1 : i == 3 ? 2 : 0
            };
            yield return new($"preset{i}", LayoutNames[i], data);
        }
    }
    void UseLayout(WorkspaceLayout item)
    {
        if (item.Id.StartsWith("preset", StringComparison.Ordinal) && int.TryParse(item.Id.AsSpan(6), out int i))
            ApplyLayout(i);
        else ApplyLayoutData(item.Data);
        LayoutEditor(); space.Invalidate(true);
    }
    void InitialLayout()
    {
        if (layoutInitialized || player || covers || Automated) return;
        layoutInitialized = true;
        try
        {
            var data = ReadLayouts(LayoutFile);
            if (data.Startup != "" && StandardLayouts().Concat(data.Items).FirstOrDefault(p => p.Id == data.Startup) is { } layout)
                UseLayout(layout);
        }
        catch (Exception ex) when (LayoutError(ex)) { Log("O layout inicial foi ignorado. " + ex.Message, true); }
        RestoreBrowserZoom();
    }
    void LayoutMenu()
    {
        if (busy) return;
        LayoutStore? store = null;
        try { store = new(LayoutFile); }
        catch (Exception ex) when (LayoutError(ex)) { Log("O arquivo de layouts foi preservado. " + ex.Message, true); }
        using var chooser = new LayoutPicker(this, store);
        if (chooser.ShowDialog(this) == DialogResult.OK) chooser.AfterClose?.Invoke();
    }
}
