// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    const string UsageMenuLabel = "Localizar referências na cena…";
    sealed record SceneUsageTarget(string Kind, string Id, string Name, string Icon);
    SceneUsageTarget? SelectedUsageTarget()
    {
        if (selectedAsset != "" && selectedAsset == projectFocusId &&
            projectFocusKind is "materials" or "scripts" or "textures" or "models" or "audio" or "prefabs" or "scenes" &&
            Entries(projectFocusKind).FirstOrDefault(f => f.Id == selectedAsset) is { } file)
            return new(file.Kind, file.Id, file.Label, file.Symbol);
        if (ActiveEntity is { } entity && selection.Count == 1)
            return new("entities", selected, entity.S("name"), ObjectSymbol(entity));
        if (CurrentMaterial is { } material)
            return new("materials", materialId, material.S("name"), "material");
        return null;
    }

    // A busca segue os campos de referência do modelo. Textos livres e código
    // contendo o mesmo nome não são vínculos a um objeto ou recurso.
    static bool SurfaceUsesImage(JsonNode? surface, string id) =>
        surface.S("asset") == id || surface.S("normalMap") == id || surface.S("metalRoughMap") == id ||
        surface.S("occlusionMap") == id || surface.S("emissionMap") == id;

    IEnumerable<string> UsageLinks(JsonObject obj, SceneUsageTarget target, HashSet<string> materials)
    {
        string id = target.Id;
        var mesh = obj["mesh"];
        switch (target.Kind)
        {
            case "materials":
                if (mesh.S("material") == id) yield return "Material";
                break;
            case "textures":
                if (SurfaceUsesImage(mesh, id)) yield return "Malha";
                if (materials.Contains(mesh.S("material"))) yield return "Material";
                if (obj["ui"].S("asset") == id) yield return "Interface";
                break;
            case "models":
                if (mesh.S("asset") == id && mesh.S("shape") == "model") yield return "Modelo";
                break;
            case "audio":
                if (obj["sound"].S("asset") == id) yield return "Som";
                break;
            case "scripts":
                if (obj.Objects("components").Any(b => b.S("script") == id)) yield return "Script C#";
                break;
            case "prefabs":
                if (obj.S("prefab") == id) yield return "Instância";
                if (GameplayActions(obj).Any(a => a.S("action") == "spawn" && a.S("target") == id)) yield return "Criação";
                break;
            case "scenes":
                if (GameplayActions(obj).Any(a => a.S("action") == "scene" && a.S("target") == id)) yield return "Troca de cena";
                break;
            case "entities":
                if (obj.S("parent") == id) yield return "Filho";
                if (obj["agent"].S("target") == id) yield return "Agente";
                if (obj["collider"]?["joint"].S("target") == id) yield return "Junta";
                var cam = obj["camera"];
                if (cam.S("follow") == id) yield return "Seguir";
                if (cam.S("volumeAnchor") == id) yield return "Âncora de volumes";
                if (cam?["cameraStack"] is JsonArray stack && stack.Any(key => SceneData.Text(key) == id))
                    yield return "Pilha de câmeras";
                if (GameplayActions(obj).Any(a => EntityRule(a) && a.S("target") == id)) yield return "Ação";
                foreach (var script in obj.Objects("components"))
                {
                    foreach (var (field, _, call) in ScriptEvents.Calls(script))
                    {
                        if (call.S("target") == id) yield return "Evento C# · " + field;
                        if (call.S("mode") == "GameObject" && call.S("argument") == id) yield return "Argumento C# · " + field;
                    }
                    if (script["values"] is JsonObject values)
                        foreach (var (name, value) in values)
                            if (SceneData.Text(value) == id && ScriptFieldKind(script.S("script"), name) == "GameObject")
                                yield return "C# · " + name;
                }
                break;
        }
    }
    List<SearchEntry> UsageItems(SceneUsageTarget target)
    {
        if (target.Id == "") return [];
        HashSet<string> materials = target.Kind == "textures"
            ? project.Objects("materials").Where(m => SurfaceUsesImage(m, target.Id)).Select(m => m.S("id")).ToHashSet()
            : [];
        var items = new List<SearchEntry>();
        foreach (var item in SceneSearchItems())
        {
            var via = string.Join(" · ", UsageLinks(item.Entity!, target, materials).Distinct());
            if (via.Length != 0) items.Add(item with { Type = via });
        }
        return items;
    }
    void ShowSceneUses(string kind, string id)
    {
        if (kind == "entities")
        {
            if (scene.Item(kind, id) is { } obj) ShowSceneUses(new(kind, id, obj.S("name"), ObjectSymbol(obj)));
        }
        else if (Entries(kind).FirstOrDefault(f => f.Id == id) is { } file)
            ShowSceneUses(new(kind, id, file.Label, file.Symbol));
    }
    void ShowSceneUses(SceneUsageTarget target)
    {
        if (!CanEdit) return;
        var original = scene;
        using var dialog = new SearchWindow(this, UsageItems(target), title: "Referências na cena", usage: target);
        if (dialog.ShowDialog(this) != DialogResult.OK || !CanEdit || scene != original) return;
        ApplyUsageResult(dialog);
    }
    void ApplyUsageResult(SearchWindow dialog)
    {
        if (dialog.SelectMatches && dialog.results.Count > 0)
        {
            RestoreDock(left);
            if (!showHierarchy || immersive) { immersive = false; showHierarchy = true; LayoutEditor(); }
            var ids = dialog.results.Select(row => row.Entity.S("id")).ToArray();
            RestoreSelection(ids, ids[^1], ids[^1]);
            left.Focus(); RevealHierarchyMembers(ids);
        }
        else if (dialog.Choice is { } entry) RunSearchEntry(entry, dialog.Reveal);
    }
}
