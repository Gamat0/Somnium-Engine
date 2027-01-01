// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    // Guarde somente identificadores no histórico da janela. A edição e o desfazer
    // podem trocar todos os objetos JSON sem mudar a identidade de uma seleção.
    sealed record Inspection(string Material, string Primary, string[] Members, string Anchor)
    {
        public bool ObjectView => Material == "" && Primary != "";
    }
    const int InspectionLimit = 32;
    readonly List<Inspection> inspections = [];
    (string Project, string Scene) inspectionScope;
    int inspectionIndex = -1;
    bool navigatingInspection;
    string lastInspectionFilter = "";

    void ResetSelectionHistory()
    {
        inspections.Clear(); inspectionIndex = -1;
        inspectionScope = (project.S("id"), scene.S("id"));
        lastInspectionFilter = "";
    }

    void TrackInspection()
    {
        if (inspectionScope != (project.S("id"), scene.S("id"))) ResetSelectionHistory();
        if (navigatingInspection || inspectLocked || game != null) return;
        string material = CurrentMaterial.S("id");
        bool Same(Inspection entry) => entry.Material == material &&
            (material != "" || entry.Primary == selected && entry.Anchor == selectionAnchor && selection.SequenceEqual(entry.Members));
        if (inspectionIndex >= 0)
        {
            var previous = inspections[inspectionIndex];
            if (Same(previous)) return;
            if (previous.ObjectView) lastInspectionFilter = NormalInspectorFilter;
        }
        // Uma escolha nova após voltar abre outro percurso. Visitar de novo a
        // mesma seleção move a entrada para o fim, sem criar duplicatas.
        if (inspectionIndex + 1 < inspections.Count)
            inspections.RemoveRange(inspectionIndex + 1, inspections.Count - inspectionIndex - 1);
        inspections.RemoveAll(entry => Same(entry) || !InspectionExists(entry));
        inspections.Add(new(material, selected, selection.ToArray(), selectionAnchor));
        if (inspections.Count > InspectionLimit) inspections.RemoveAt(0);
        inspectionIndex = inspections.Count - 1;
    }

    bool InspectionExists(Inspection entry) => entry.Material != "" ? project.Item("materials", entry.Material) != null
        : entry.Primary == "" || entry.Members.Any(treeById.ContainsKey);

    bool CanNavigateInspection => CanEdit && !inspectLocked && !navigatingInspection &&
        inspectionScope == (project.S("id"), scene.S("id"));

    Inspection? NearbyInspection(int direction)
    {
        if (!CanNavigateInspection) return null;
        for (int i = inspectionIndex + direction; i >= 0 && i < inspections.Count; i += direction)
            if (InspectionExists(inspections[i])) return inspections[i];
        return null;
    }

    void VisitInspection(Inspection entry)
    {
        if (!CanNavigateInspection || !InspectionExists(entry)) return;
        int position = inspections.IndexOf(entry);
        if (position < 0 || position == inspectionIndex) return;
        if (inspectionIndex >= 0 && inspections[inspectionIndex].ObjectView) lastInspectionFilter = NormalInspectorFilter;
        var members = entry.Members.Where(treeById.ContainsKey).ToArray();
        string primary = treeById.ContainsKey(entry.Primary) ? entry.Primary : members.LastOrDefault() ?? "";
        navigatingInspection = true;
        try
        {
            inspectionIndex = position;
            if (members.Length != entry.Members.Length)
                inspections[position] = entry with { Members = members, Primary = primary };
            RestoreSelection(members, primary, entry.Anchor);
            FinishSelecting();
            if (entry.Material != "")
            {
                projectFocusKind = "materials"; projectFocusId = entry.Material;
                ChooseMaterial(entry.Material);
            }
            else if (entry.ObjectView && NormalInspectorFilter != lastInspectionFilter)
                NormalInspectorFilter = lastInspectionFilter;
        }
        finally { navigatingInspection = false; right.Invalidate(); }
    }

    IEnumerable<(string Title, Action Run)> InspectionMenu()
    {
        for (int i = inspections.Count - 1; i >= 0; i--)
        {
            var entry = inspections[i];
            if (!InspectionExists(entry)) continue;
            string title;
            if (entry.Material != "") title = "Material   ·   " + project.Item("materials", entry.Material).S("name");
            else if (!entry.ObjectView) title = "Cena   ·   " + scene.S("name");
            else
            {
                var members = entry.Members.Where(treeById.ContainsKey).ToArray();
                var primary = treeById.GetValueOrDefault(entry.Primary) ?? treeById[members[^1]];
                title = (members.Length == 1 ? "Objeto" : $"{members.Length} objetos") + "   ·   " + primary.S("name");
            }
            title = title.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
            if (title.Length > 76) title = title[..75] + "…";
            yield return ((i == inspectionIndex ? "✓   " : "      ") + title, () => VisitInspection(entry));
        }
    }

    void PaintSelectionHistory(Sheet s)
    {
        if (s.W < 167) return;
        int x = s.W - 112;
        if (x >= 96)
        {
            var previous = NearbyInspection(-1);
            var next = NearbyInspection(1);
            s.IconButton("left", new(x, 1, 21, 22), "Seleção anterior", previous == null ? null : () => VisitInspection(previous));
            s.IconButton("next", new(x + 21, 1, 21, 22), "Próxima seleção", next == null ? null : () => VisitInspection(next));
        }
        s.IconButton("history", new(x + 42, 1, 21, 22), "Histórico de seleções",
            CanNavigateInspection && inspectionIndex >= 0 ? () => MenuAt(InspectionMenu()) : null);
        s.Col(s.W - 47, 5, 14, Chrome.Head);
    }
}
