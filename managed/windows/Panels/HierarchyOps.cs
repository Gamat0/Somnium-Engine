// SPDX-License-Identifier: MIT
using System.Numerics;
using Somnium.Editor;
namespace Somnium.Windows;

internal sealed partial class Studio
{
    List<JsonObject> SelectionRoots()
    {
        var byId = scene.Objects("entities").ToDictionary(e => e.S("id"));
        bool Top(JsonObject item)
        {
            string id = item.S("parent");
            for (int depth = 0; id != "" && depth < 64; depth++)
            {
                if (selection.Contains(id)) return false;
                id = byId.GetValueOrDefault(id).S("parent");
            }
            return true;
        }
        return SelectedObjects.Where(Top).ToList();
    }
    List<JsonObject> SelectedBranches()
    {
        var children = scene.Objects("entities").ToLookup(o => o.S("parent"));
        var found = new List<JsonObject>();
        void Visit(JsonObject node) { found.Add(node); foreach (var c in children[node.S("id")]) Visit(c); }
        foreach (var o in SelectionRoots()) Visit(o);
        return found;
    }
    void ArrangeMenu()
    {
        if (selection.Count < 2) { Log("Selecione dois ou mais objetos com Ctrl + clique."); return; }
        var entries = new List<(string, Action)>();
        foreach (var action in new[] { "align", "distribute" })
        {
            if (action == "distribute" && selection.Count < 3) continue;
            foreach (int axis in new[] { 0, 1, 2 }) entries.Add(((action == "align" ? "Alinhar em " : "Distribuir em ") + "XYZ"[axis], () => Arrange(action, axis)));
        }
        MenuAt(entries);
    }
    void Arrange(string command, int axis)
    {
        var objects = SelectedObjects.OrderBy(o => o.S("id") == selected).Select(o => new { id = o.S("id"), parent = o.S("parent"), locked = o.B("locked"), position = o["position"] });
        var result = JsonNode.Parse(SceneTools.Run(command, JsonSerializer.Serialize(new { axis, objects })))!.AsObject();
        if (result.A("changes").Count == 0) return;
        Change(() => { foreach (var diff in result.Objects("changes")) scene.Item("entities", diff.S("id"))!["position"] = diff["patch"]!["position"]!.DeepClone(); });
    }
    static bool HasBody(JsonObject o) => o["controller"] != null || o["collider"] != null || o["agent"] != null || o["tiles"].B("solid");
    JsonObject NewEmptyIn(string parent)
    {
        var names = scene.Objects("entities").Where(o => o.S("parent") == parent).Select(o => o.S("name")).ToHashSet();
        string name = "Objeto vazio";
        for (int i = 1; names.Contains(name); i++) name = $"Objeto vazio ({i})";
        var child = Catalog["entity"]!.DeepClone().AsObject();
        child["id"] = Id(); child["name"] = name; child["parent"] = parent;
        return child;
    }
    void CreateEmptyChild()
    {
        if (!CanEdit || inspectHierarchy || selection.Count != 1 || ActiveEntity is not { } parent) return;
        if (scene.A("entities").Count >= 8192) { Log("O limite é de 8.192 objetos por cena.", true); return; }
        if (HierarchyLevel(parent) >= 64) { Log("A hierarquia ultrapassa o limite de 64 níveis.", true); return; }
        var child = NewEmptyIn(selected);
        Change(() =>
        {
            scene.A("entities").Add(child);
            SetSelectionOnly(child.S("id"));
        });
        RevealInHierarchy();
    }

    void SelectHierarchyBranch()
    {
        if (selection.Count == 0) return;
        var before = CaptureEdit(selectionOnly: true);
        foreach (var item in SelectedBranches())
        {
            string key = item.S("id");
            selection.Add(key); folded.Remove(key);
        }
        selectionAnchor = selected;
        RememberSelection(before);
        RevealInHierarchy();
    }

    void ParentMenu()
    {
        if (selection.Count == 0) { Log("Selecione o objeto a mover."); return; }
        var excluded = SelectedBranches().Select(e => e.S("id")).ToHashSet();
        var choices = scene.Objects("entities").Where(e => !excluded.Contains(e.S("id")))
            .Select(o => (o.S("name"), (Action)(() => ParentTo(o.S("id")))));
        MenuAt(choices.Prepend(("Raiz da cena", () => ParentTo(""))));
    }
    void GroupObjects()
    {
        if (selection.Count == 0) return;
        string? name = Ask(this, "Nome do grupo", "Grupo");
        if (!string.IsNullOrWhiteSpace(name) && name.Length <= 256) ParentTo(Id(), name);
    }
    void ParentTo(string id, string? group = null, TreeDrop? placement = null)
    {
        if (!CanEdit || selection.Count == 0) return;
        var targets = SelectionRoots();
        if (targets.Count == 0) return;
        if (group != null && scene.A("entities").Count >= 8192) throw new InvalidDataException("O limite é de 8.192 objetos por cena.");
        if (id != "" && group == null && SelectedBranches().Any(o => o.S("id") == id))
            throw new InvalidDataException("O objeto pai não pode ficar dentro dos filhos.");
        if (targets.Any(t => t.B("locked"))) throw new InvalidDataException("Desbloqueie os objetos selecionados antes de reorganizar.");
        var order = placement is { } slot ? PlanTreeOrder(targets, id, slot) : null;
        if (group == null && targets.All(t => t.S("parent") == id))
        {
            if (order != null) Change(() => { WriteTreeOrder(order); folded.Remove(id); });
            return;
        }
        if (id != "" && targets.Any(HasBody)) throw new InvalidDataException("Mantenha corpos físicos, agentes e controles na raiz da cena.");
        if (id != "" && targets.Any(FirstPersonCamera)) throw new InvalidDataException("A câmera em primeira pessoa precisa estar na raiz da cena.");
        var parent = group != null ? Catalog["entity"]!.DeepClone().AsObject() : scene.Item("entities", id);
        if (group != null)
        {
            parent!["id"] = id; parent["name"] = group;
            var center = targets.Aggregate(Vector3.Zero, (sum, t) => sum + (SceneData.Transform(t) * ParentWorld(t)).Translation) / targets.Count;
            parent["position"] = Coordinates(center);
        }
        if (parent == null && id != "") throw new InvalidDataException("Objeto pai ausente.");
        var world = parent == null ? Matrix4x4.Identity : SceneData.Transform(parent) * ParentWorld(parent);
        if (!Matrix4x4.Invert(world, out var inv)) throw new InvalidDataException("O pai tem escala zero.");
        int level = parent == null ? 0 : 1 + HierarchyLevel(parent);
        var nodes = scene.Objects("entities").ToDictionary(e => e.S("id"));
        var children = nodes.Values.ToLookup(e => e.S("parent"));
        int Depth(JsonObject o) => children[o.S("id")].Select(c => 1 + Depth(c)).DefaultIfEmpty(0).Max();
        var edits = new List<(JsonObject obj, Vector3 p, Vector3 r, Vector3 s)>();
        foreach (var t in targets)
        {
            if (level + Depth(t) > 64) throw new InvalidDataException("A hierarquia ultrapassa o limite de 64 níveis.");
            if (t.S("parent") == id) continue;
            var local = SceneData.Transform(t) * ParentWorld(t, nodes) * inv;
            var (pos, angles, scale) = DecomposeHierarchyTransform(local);
            edits.Add((t, pos, angles, scale));
        }
        Change(() =>
        {
            if (group != null) scene.A("entities").Add(parent);
            foreach (var e in edits)
            {
                e.obj["position"] = Coordinates(e.p); e.obj["scale"] = Coordinates(e.s); e.obj["rotation"] = Coordinates(e.r); e.obj["parent"] = id;
                var root = e.obj["prefabLink"].S("root");
                if (root != "" && e.obj.S("id") != root && root != id && parent?["prefabLink"].S("root") != root)
                {
                    void Detach(JsonObject obj)
                    {
                        if (obj["prefabLink"].S("root") != root) return;
                        obj.Remove("prefabLink");
                        foreach (var child in children[obj.S("id")]) Detach(child);
                    }
                    Detach(e.obj);
                }
            }
            if (order != null) WriteTreeOrder(order);
            folded.Remove(id); if (group != null) SetSelectionOnly(id);
        });
    }
    sealed record HierarchyCopy(string Scene, List<JsonObject> Nodes, List<JsonObject> Volumes, Dictionary<string, Matrix4x4> World);
    HierarchyCopy? hierarchyClipboard;
    void CopySelection()
    {
        if (CaptureHierarchy() is not { } copy) return;
        hierarchyClipboard = copy;
        Log(copy.Nodes.Count == 1 ? "1 objeto copiado." : $"{copy.Nodes.Count} objetos copiados.");
    }
    void Duplicate()
    {
        if (CanEdit && CaptureHierarchy() is { } copy) PasteHierarchy(copy, null);
    }
    HierarchyCopy? CaptureHierarchy()
    {
        if (selection.Count == 0) return null;
        var copied = SelectedBranches().Select(o => o.DeepClone().AsObject()).ToList();
        if (copied.Count == 0) return null;
        var ids = copied.Select(o => o.S("id")).ToHashSet();
        // Capture a pose das raízes agora. A origem pode mudar ou desaparecer antes de colar.
        var copiedWorld = new Dictionary<string, Matrix4x4>();
        foreach (var root in copied.Where(o => !ids.Contains(o.S("parent"))))
            copiedWorld.Add(root.S("id"), SceneData.Transform(root) * ParentWorld(root, treeById));
        var volumes = scene.Objects("volumes").Where(p => ids.Contains(p.S("owner"))).Select(p => p.DeepClone().AsObject()).ToList();
        return new(scene.S("id"), copied, volumes, copiedWorld);
    }
    static bool EntityRule(JsonObject rule) => rule.S("action") is not ("scene" or "spawn");
    static IEnumerable<JsonObject> GameplayActions(JsonObject entity) => entity.Objects("rules")
        .Concat(entity["logic"].Objects("nodes").Where(n => n.S("kind") == "action"));
    void PasteSelection() { if (hierarchyClipboard is { } copy) PasteHierarchy(copy, null); }
    void PasteAsChild() => PasteChild(true);
    void PasteAsChildLocal() => PasteChild(false);
    void PasteChild(bool keepWorld)
    {
        if (!CanEdit) return;
        if (inspectHierarchy) { Log("Destrave a Hierarquia para colar como filho."); return; }
        if (hierarchyClipboard is not { } clipboard) { Log("Copie um ou mais objetos antes de colar como filho."); return; }
        var copied = clipboard.Nodes;
        if (selection.Count != 1 || ActiveEntity is not { } parent)
        {
            Log("Selecione apenas um objeto para receber os filhos."); return;
        }
        if (parent.B("locked")) { Log("Desbloqueie o objeto de destino para colar como filho."); return; }
        if (copied.Any(HasBody))
        {
            Log("Mantenha corpos físicos, controles, agentes e mapas sólidos na raiz da cena.", true); return;
        }

        int parentDepth = HierarchyLevel(parent);
        // SelectedBranches copia cada pai antes dos filhos. Valide todos os ramos antes de criar IDs.
        var depths = new Dictionary<string, int>(copied.Count);
        foreach (var node in copied)
        {
            int depth = depths.GetValueOrDefault(node.S("parent"), parentDepth) + 1;
            if (depth > 64) { Log("A cópia ultrapassaria o limite de 64 níveis da hierarquia.", true); return; }
            depths.Add(node.S("id"), depth);
        }
        if (!keepWorld) { PasteHierarchy(clipboard, parent); return; }
        var world = SceneData.Transform(parent) * ParentWorld(parent, treeById);
        if (!Matrix4x4.Invert(world, out var inverse))
        {
            Log("A escala do destino é zero. Ajuste a escala ou cole como filho em coordenadas locais.", true); return;
        }
        PasteHierarchy(clipboard, parent, inverse);
    }
    void PasteHierarchy(HierarchyCopy clipboard, JsonObject? destination, Matrix4x4? worldToLocal = null)
    {
        var (copiedFromScene, copied, copiedVolumes, copiedWorld) = clipboard;
        if (!CanEdit || copied.Count == 0) return;
        if (scene.A("entities").Count + copied.Count > 8192) { Log("O limite é de 8.192 objetos por cena.", true); return; }
        if (copiedVolumes.Count > 0 && scene.A("volumes").Count + copiedVolumes.Count > MaxSceneVolumes())
        {
            Log("A cópia ultrapassaria 16 volumes na cena ou em uma de suas composições.", true); return;
        }
        var ids = copied.ToDictionary(o => o.S("id"), _ => Id());
        var componentIds = new Dictionary<(string, string), string>();
        foreach (var source in copied)
            foreach (var script in source.Objects("components"))
                componentIds[(source.S("id"), script.S("id"))] = Id();
        var existing = scene.Objects("entities").Select(o => o.S("id")).ToHashSet();
        var names = scene.Objects("entities").Select(o => o.S("name")).ToHashSet();
        string Updated(string key) => ids.TryGetValue(key, out string? mapped) ? mapped : existing.Contains(key) || key == "$player" ? key : "";
        var added = copied.Select(t => t.DeepClone().AsObject()).ToList();
        var roots = new List<string>();
        foreach (var copy in added)
        {
            bool root = !ids.ContainsKey(copy.S("parent"));
            string sourceId = copy.S("id");
            var nextId = ids[sourceId];
            copy["id"] = nextId; copy["parent"] = Updated(copy.S("parent"));
            if (copy["prefabLink"] is JsonObject link)
            {
                if (ids.TryGetValue(link.S("root"), out var newRoot)) link["root"] = newRoot;
                else copy.Remove("prefabLink");
            }
            if (root)
            {
                roots.Add(nextId);
                string name = copy.S("name"); name = name[..Math.Min(name.Length, 240)];
                string dest = name; int index = 1;
                while (!names.Add(dest)) dest = name + " (" + (index++) + ")";
                copy["name"] = dest;
                if (destination == null) copy["position"]![0] = SceneData.Number(copy["position"]![0]) + .5;
                else copy["parent"] = destination.S("id");
                if (worldToLocal is { } inverse)
                {
                    try
                    {
                        var (position, rotation, scale) = DecomposeHierarchyTransform(copiedWorld[sourceId] * inverse);
                        copy["position"] = Coordinates(position); copy["rotation"] = Coordinates(rotation); copy["scale"] = Coordinates(scale);
                    }
                    catch (InvalidDataException error) { Log($"Não foi possível colar “{name}”. {error.Message}", true); return; }
                }
            }
            if (copy["camera"] is JsonObject cam)
            {
                cam["follow"] = Updated(cam.S("follow"));
                if (cam["volumeAnchor"] != null) cam["volumeAnchor"] = Updated(cam.S("volumeAnchor"));
                if (cam["cameraStack"] != null)
                {
                    var links = CameraStackEdit.Ids(cam).Select(id => ids.TryGetValue(id, out var mapped) ? mapped :
                        copiedFromScene == scene.S("id") && CameraStackEdit.Overlay(scene.Item("entities", id)) ? id : "");
                    CameraStackEdit.Assign(cam, links.Where(id => id != ""));
                }
            }
            if (copy["agent"] is JsonObject agent) agent["target"] = Updated(agent.S("target"));
            if (copy["collider"]?["joint"] is JsonObject joint && joint.S("target") != "")
            {
                string body = Updated(joint.S("target"));
                if (body == "") { Log("Copie também o corpo ligado à junta de " + copy.S("name") + ".", true); return; }
                joint["target"] = body;
            }
            foreach (var rule in GameplayActions(copy).Where(EntityRule))
            {
                if (rule.S("target") != "" && Updated(rule.S("target")) == "") { Log("Uma regra da seleção aponta para um objeto de outra cena.", true); return; }
                rule["target"] = Updated(rule.S("target"));
            }
            foreach (var component in copy.Objects("components"))
            {
                component["id"] = componentIds[(sourceId, component.S("id"))];
                ScriptEvents.Relink(component, (id, _) => copiedFromScene == scene.S("id") ? ids.GetValueOrDefault(id, id) : ids.GetValueOrDefault(id, ""), componentIds);
                if (component["values"] is not JsonObject values) continue;
                foreach (string key in values.Select(kv => kv.Key).ToList())
                    if (ScriptFieldKind(component.S("script"), key) == "GameObject") values[key] = Updated(values.S(key));
            }
        }
        Change(() =>
        {
            foreach (var e in added) scene.A("entities").Add(e);
            if (scene.S("camera") == "" && added.FirstOrDefault(CameraStackEdit.Base) is { } baseCamera)
                scene["camera"] = baseCamera.S("id");
            foreach (var saved in copiedVolumes)
            {
                var layer = saved.DeepClone().AsObject();
                layer["owner"] = ids[saved.S("owner")];
                scene["volumes"] ??= new JsonArray();
                var volumes = scene.A("volumes");
                int index = volumes.Count;
                while (index > 0 && volumes[index - 1].N("priority") > layer.N("priority")) index--;
                volumes.Insert(index, layer);
            }
            RestoreSelection(roots, roots[^1], roots[^1]); materialId = "";
        });
        if (destination != null)
        {
            RevealInHierarchy();
            string count = added.Count == 1 ? "1 objeto colado" : $"{added.Count} objetos colados";
            string space = worldToLocal == null ? "coordenadas locais" : "coordenadas do mundo";
            Log($"{count} em “{destination.S("name")}” com as {space} originais.");
        }
    }
    void DeleteObject()
    {
        if (!CanEdit || selection.Count == 0) return;
        var nodes = SelectedBranches(); var keys = nodes.Select(o => o.S("id")).ToHashSet();
        if (keys.Contains(scene.S("camera")) || SelectionRoots().Any(e => e.B("locked")))
        {
            Log("A câmera principal e os objetos bloqueados estão protegidos.", true); return;
        }
        foreach (var e in scene.Objects("entities").Where(o => !keys.Contains(o.S("id"))))
        {
            if (keys.Contains(e["camera"].S("follow")) || keys.Contains(e["camera"].S("volumeAnchor")) ||
                keys.Contains(e["agent"].S("target")) ||
                keys.Contains((e["collider"]?["joint"]).S("target")) ||
                GameplayActions(e).Any(r => EntityRule(r) && keys.Contains(r.S("target"))) ||
                e.Objects("components").Any(c => c["values"] is JsonObject values && values.Any(v => keys.Contains(v.Value?.ToString() ?? "") && ScriptFieldKind(c.S("script"), v.Key) == "GameObject")))
            {
                Log("Remova primeiro a referência em " + e.S("name") + ".", true); return;
            }
        }
        Change(() =>
        {
            CameraStackEdit.Detach(scene.Objects("entities"), keys);
            foreach (var layer in scene.Objects("volumes").Where(p => keys.Contains(p.S("owner"))).ToArray())
                scene.A("volumes").Remove(layer);
            if (keys.Contains(scene.S("sun"))) scene.Remove("sun");
            foreach (var node in nodes) scene.A("entities").Remove(node);
            SetSelectionOnly(""); materialId = ""; hiddenObjects.ExceptWith(keys); hiddenDirty = true;
        });
    }
}
