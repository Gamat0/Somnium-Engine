// SPDX-License-Identifier: MIT
using System.Security.Cryptography;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    const int SetNameLimit = 64, SetSlotCount = 10;
    enum SetAction { Browse, Store, Rename, Clear }

    // Os IDs continuam válidos depois de renomear, mover ou desfazer uma exclusão.
    sealed record HierarchySet(string Name, string Primary, string Anchor, string[] Members)
    {
        public bool Valid() => ValidSetName(Name) && Members is { Length: > 0 and <= 8192 } &&
            Members.All(id => id is { Length: > 0 and <= 80 } && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-')) &&
            Members.Contains(Primary) && Members.Contains(Anchor) && Members.Distinct().Count() == Members.Length;
    }

    sealed record SetFile(int Version, string Project, string Scene, HierarchySet?[] Slots);
    sealed class LocalSets(SetFile file, byte[]? source)
    {
        public SetFile Data = file;
        public byte[]? Source = source;
    }

    bool CanUseHierarchySets => CanEdit && currentDrop == null && viewportDrag == DragKind.None &&
        project.S("id") != "" && scene.S("id") != "";
    static bool ValidSetName(string name) => name is { Length: > 0 and <= SetNameLimit } &&
        name == name.Trim() && !name.Any(char.IsControl);
    static string SetSize(int count) => count == 1 ? "1 objeto" : $"{count} objetos";

    string HierarchySetsPath()
    {
        var ids = JsonSerializer.SerializeToUtf8Bytes(new[] { project.S("id"), scene.S("id") });
        return Path.Combine(Documents, "Preferencias", "ConjuntosDeSelecao", Convert.ToHexString(SHA256.HashData(ids)) + ".json");
    }

    static byte[]? ReadSetBytes(string path)
    {
        var folder = new DirectoryInfo(Path.GetDirectoryName(path)!);
        var file = new FileInfo(path);
        if (folder.Exists && folder.Attributes.HasFlag(FileAttributes.ReparsePoint) ||
            file.Exists && file.Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new InvalidDataException("Local dos conjuntos de seleção inválido.");
        if (!file.Exists) return null;
        using var input = file.OpenRead();
        // Dez seleções completas com até 8.192 IDs de 80 caracteres.
        if (input.Length is <= 0 or > 8 * 1024 * 1024) throw new InvalidDataException("Tamanho de arquivo inválido.");
        var bytes = new byte[(int)input.Length];
        input.ReadExactly(bytes);
        return bytes;
    }

    LocalSets? OpenHierarchySets()
    {
        if (!CanUseHierarchySets) return null;
        string projectId = project.S("id"), sceneId = scene.S("id");
        try
        {
            var bytes = ReadSetBytes(HierarchySetsPath());
            if (bytes == null) return new(new(1, projectId, sceneId, new HierarchySet?[SetSlotCount]), null);
            var data = JsonSerializer.Deserialize<SetFile>(bytes);
            if (data is not { Version: 1, Slots.Length: SetSlotCount } || data.Project != projectId || data.Scene != sceneId ||
                data.Slots.Any(item => item != null && !item.Valid()))
                throw new InvalidDataException("Conjuntos de seleção inválidos.");
            return new(data, bytes);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
        {
            Debug.WriteLine(e.Message);
            Log("Falha ao ler os conjuntos de seleção. O arquivo local foi preservado.");
            return null;
        }
    }

    bool SameSetScene(LocalSets sets) => CanUseHierarchySets &&
        sets.Data.Project == project.S("id") && sets.Data.Scene == scene.S("id");

    string WriteHierarchySet(LocalSets sets, int slot, SetAction action, string text = "")
    {
        if (!SameSetScene(sets) || slot is < 0 or >= SetSlotCount) return "Abra os conjuntos da cena atual.";
        var slots = sets.Data.Slots.ToArray();
        var previous = slots[slot];
        string name = text.Trim();
        if (action != SetAction.Clear && !ValidSetName(name)) return $"Use um nome de 1 a {SetNameLimit} caracteres.";
        if (action == SetAction.Store)
        {
            if (selection.Count == 0 || !selection.Contains(selected) || !selection.All(treeById.ContainsKey))
                return "Selecione objetos da cena antes de guardar o conjunto.";
            slots[slot] = new(name, selected, selection.Contains(selectionAnchor) ? selectionAnchor : selected, selection.ToArray());
            if (!slots[slot]!.Valid()) return "Seleção fora dos limites da cena.";
        }
        else if (previous == null) return $"Posição {slot} vazia.";
        else if (action == SetAction.Rename) slots[slot] = previous with { Name = name };
        else if (action == SetAction.Clear) slots[slot] = null;
        else return "Escolha uma ação.";

        string path = HierarchySetsPath();
        var next = sets.Data with { Slots = slots };
        try
        {
            var bytes = JsonSerializer.SerializeToUtf8Bytes(next);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            // Não sobrescreva alterações de outra janela enquanto a paleta estiver aberta.
            using var gate = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.Write,
                FileShare.None, 1, FileOptions.DeleteOnClose);
            if (!ReadSetBytes(path).AsSpan().SequenceEqual(sets.Source.AsSpan()))
                return "Os conjuntos mudaram. Reabra a lista antes de salvar.";
            string temporary = path + "." + Id() + ".tmp";
            try
            {
                using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    file.Write(bytes); file.Flush(true);
                }
                File.Move(temporary, path, sets.Source != null);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
            sets.Data = next; sets.Source = bytes;
            return "";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Debug.WriteLine(e.Message);
            return "Não foi possível gravar os conjuntos no perfil local.";
        }
    }

    void SaveHierarchySet(int slot)
    {
        if (slot is < 0 or >= SetSlotCount || OpenHierarchySets() is not { } sets) return;
        var previous = sets.Data.Slots[slot];
        string name = previous?.Name ?? $"Seleção {slot}";
        string error = WriteHierarchySet(sets, slot, SetAction.Store, name);
        string action = previous == null ? "guardado" : "atualizado";
        Log(error != "" ? error : $"Conjunto {slot} {action}   ·   {SetSize(selection.Count)}   ·   {name}");
    }

    string RestoreHierarchySet(LocalSets sets, int slot)
    {
        if (!SameSetScene(sets) || slot is < 0 or >= SetSlotCount) return "Abra os conjuntos da cena atual.";
        if (sets.Data.Slots[slot] is not { } item) return $"Posição {slot} vazia.";
        var found = item.Members.Where(treeById.ContainsKey).ToArray();
        if (found.Length == 0) return $"Os objetos do conjunto {slot} já não estão na cena.";
        RestoreSelection(found, item.Primary, item.Anchor);
        RevealHierarchyMembers(found);
        int missing = item.Members.Length - found.Length;
        string absent = missing == 0 ? "" : missing == 1 ? "   ·   1 ausente" : $"   ·   {missing} ausentes";
        Log($"Conjunto {slot}   ·   {SetSize(found.Length)}{absent}   ·   {item.Name}");
        return "";
    }

    void RecallHierarchySet(int slot)
    {
        if (slot is < 0 or >= SetSlotCount || OpenHierarchySets() is not { } sets) return;
        string error = RestoreHierarchySet(sets, slot);
        if (error != "") Log(error);
    }

    void HierarchySetsMenu()
    {
        if (OpenHierarchySets() is not { } sets) return;
        using var palette = new HierarchySetPalette(this, sets);
        palette.ShowDialog(this);
    }
}
