// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    sealed record HierarchyRenameItem(JsonObject Object, string Id, string Parent, string Name, bool Locked)
    {
        internal static HierarchyRenameItem From(JsonObject obj) =>
            new(obj, obj.S("id"), obj.S("parent"), obj.S("name"), obj.B("locked"));
    }

    sealed record HierarchyRenamePattern(string Base, string? Find, string Replacement, string Prefix, string Suffix,
        bool Numbered, int Start, int Digits, string Separator)
    {
        internal string? Issue => Find == "" ? "Digite o texto que deseja substituir."
            : Numbered && Start is < 0 or > 999999999 ? "Use um início entre 0 e 999999999."
            : Numbered && Digits is < 1 or > 9 ? "Use de 1 a 9 dígitos."
            : null;

        internal string Format(string original, int index)
        {
            string title = Base.Length == 0 ? original : Base;
            if (Find is { Length: > 0 })
            {
                // Evite expandir uma seleção inteira com substituições que já excedem o limite.
                if (Replacement.Length > Find.Length &&
                    original.Length + (Replacement.Length - Find.Length) * original.AsSpan().Count(Find.AsSpan()) > 256)
                    return "";
                title = original.Replace(Find, Replacement, StringComparison.Ordinal);
            }
            string number = Numbered ? Separator + (Start + index).ToString("D" + Digits, CultureInfo.InvariantCulture) : "";
            return (Prefix + title + Suffix + number).Trim();
        }
    }

    sealed record HierarchyRenamePreview(string[] Names, string[] States, int Changed, int Duplicates, string? Issue)
    {
        internal bool Ready => Issue == null && Changed > 0;
    }

    sealed class HierarchyRenameBatch
    {
        internal readonly HierarchyRenameItem[] Items;
        readonly HashSet<(string parent, string name)> reserved;

        internal HierarchyRenameBatch(IEnumerable<JsonObject> ordered, JsonObject scene)
        {
            Items = ordered.Select(HierarchyRenameItem.From).ToArray();
            var editable = Items.Where(i => !i.Locked).Select(i => i.Id).ToHashSet();
            reserved = scene.Objects("entities").Where(o => !editable.Contains(o.S("id")))
                .Select(o => (o.S("parent"), o.S("name"))).ToHashSet();
        }

        internal HierarchyRenamePreview Preview(HierarchyRenamePattern pattern)
        {
            var names = new string[Items.Length];
            var states = new string[Items.Length];
            var used = new HashSet<(string, string)>();
            var repeated = new HashSet<(string, string)>();
            var changes = new List<int>();
            string? patternIssue = pattern.Issue, issue = patternIssue;
            int next = 0, duplicates = 0;
            for (int i = 0; i < Items.Length; i++)
            {
                var item = Items[i];
                string name = names[i] = item.Locked || patternIssue != null ? item.Name : pattern.Format(item.Name, next++);
                if (item.Locked) { states[i] = "Bloqueado"; continue; }
                if (name.Length is < 1 or > 256 || name.Any(char.IsControl))
                {
                    states[i] = "Inválido";
                    issue ??= $"Linha {i + 1} · Use de 1 a 256 caracteres em uma linha.";
                    continue;
                }
                if (!used.Add((item.Parent, name))) repeated.Add((item.Parent, name));
                if (name == item.Name) states[i] = "Sem alteração";
                else { states[i] = "Alterado"; changes.Add(i); }
            }
            // A cena admite nomes iguais. Avise apenas sobre colisões criadas por este lote.
            foreach (int i in changes)
            {
                var key = (Items[i].Parent, names[i]);
                if (!repeated.Contains(key) && !reserved.Contains(key)) continue;
                states[i] = "Repetido"; duplicates++;
            }
            return new(names, states, changes.Count, duplicates, issue);
        }
    }

    HierarchyRenameBatch HierarchyRenameTargets()
    {
        // Primeiro as linhas visíveis, depois seleções de ramos recolhidos ou fora do filtro.
        var visible = hierarchy.Select(row => row.obj).Where(o => selection.Contains(o.S("id")));
        return new(visible.Concat(SelectedObjects).DistinctBy(o => o.S("id")), scene);
    }

    void RenameHierarchySelection()
    {
        if (!CanEdit || inspectHierarchy || selection.Count < 2) return;
        var batch = HierarchyRenameTargets();
        if (batch.Items.All(i => i.Locked)) { Log("Desbloqueie os objetos antes de renomeá-los."); return; }
        using var dialog = new HierarchyRenameDialog(batch);
        if (dialog.ShowDialog(this) == DialogResult.OK) ApplyHierarchyRename(batch, dialog.Preview);
    }

    bool ApplyHierarchyRename(HierarchyRenameBatch batch, HierarchyRenamePreview preview)
    {
        if (!CanEdit || inspectHierarchy || !preview.Ready || batch.Items.Length != selection.Count) return false;
        if (batch.Items.Any(item => item.Object.Parent != scene["entities"] || !selection.Contains(item.Id) ||
            HierarchyRenameItem.From(item.Object) != item))
        {
            Log("A seleção mudou. Abra a prévia novamente.");
            return false;
        }
        Change(() =>
        {
            for (int i = 0; i < batch.Items.Length; i++)
            {
                var item = batch.Items[i];
                if (!item.Locked && item.Name != preview.Names[i]) item.Object["name"] = preview.Names[i];
            }
        });
        return true;
    }
}
