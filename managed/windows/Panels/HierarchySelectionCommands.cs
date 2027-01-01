// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    void ToggleBranchLock()
    {
        if (!CanEdit || inspectHierarchy || selection.Count == 0) return;
        var branch = SelectedBranches();
        bool locked = !branch.All(item => item.B("locked"));
        Change(() =>
        {
            foreach (var item in branch) item["locked"] = locked;
        });
        Log(locked ? "Seleção na vista e transformação bloqueadas no ramo." : "Ramo desbloqueado.");
    }

    void ApplySelectionCommand(string id)
    {
        if (!CanEdit) return;
        switch (id)
        {
            case "clearSelection":
                if (selection.Count != 0) PickFromViewport("", false);
                break;
            case "invertSelection":
                // Use o mesmo universo do Ctrl+A, inclusive os filtros e ramos recolhidos.
                if (hierarchy.Count != 0)
                    PickManyFromViewport(hierarchy.Select(row => row.obj.S("id")).Where(key => !selection.Contains(key)), false);
                break;
            case "selectChildren":
                SelectHierarchyBranch();
                break;
            case "selectPrefabRoot":
                var roots = new HashSet<string>();
                var ordered = new List<string>();
                foreach (var key in selection)
                {
                    var node = treeById.GetValueOrDefault(key);
                    for (int depth = 0; node != null && node.S("prefab") == "" && depth < 64; depth++)
                        node = treeById.GetValueOrDefault(node.S("parent"));
                    if (node.S("prefab") != "" && roots.Add(node.S("id"))) ordered.Add(node.S("id"));
                }
                if (ordered.Count != 0) PickManyFromViewport(ordered, false);
                else Log("Selecione um objeto de uma instância de prefab.");
                break;
            case "previousSelection":
            case "nextSelection":
                int step = id == "previousSelection" ? -1 : 1;
                if (!CanNavigateInspection) return;
                for (int i = inspectionIndex + step; i >= 0 && i < inspections.Count; i += step)
                {
                    var entry = inspections[i];
                    if (entry.Material != "" || !InspectionExists(entry)) continue;
                    var snapshot = CaptureEdit(selectionOnly: true);
                    VisitInspection(entry);
                    RememberSelection(snapshot);
                    return;
                }
                break;
        }
    }
}
