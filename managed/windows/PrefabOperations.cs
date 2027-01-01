// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

// As operações editam uma única cópia. O Studio só substitui o documento
// depois de verificar TODAS as cenas envolvidas e confirmar as alterações.
internal sealed partial class PrefabOperations
{
    public readonly JsonObject Project;
    public readonly JsonObject Scene;
    public int Added { get; private set; }
    public int Removed { get; private set; }
    public int Modified { get; private set; }
    public readonly List<(string Id, string Name, string Details)> Differences = [];
    public int Outside { get; private set; }
    public int Instances { get; private set; }
    public int Scenes { get; private set; }
    public bool Legacy { get; private set; }

    readonly Func<string, string, string?> fieldKind;
    public PrefabOperations(JsonObject project, string sceneId, Func<string, string, string?> fieldKind)
    {
        this.fieldKind = fieldKind;
        Project = project.DeepClone().AsObject();
        Scene = Project.Item("scenes", sceneId) ?? throw new InvalidDataException("A cena foi fechada.");
    }

    public static JsonObject? Owner(JsonObject scene, JsonObject? entity)
    {
        for (int i = 0; entity != null && i <= 64; i++)
        {
            if (entity.S("prefab").Length > 0) return entity;
            if (entity.S("parent").Length == 0) return null;
            entity = scene.Item("entities", entity.S("parent"));
        }
        return null;
    }

    JsonObject File(string id) => Project.Item("prefabs", id)
        ?? throw new InvalidDataException("O prefab de origem não foi encontrado.");

    JsonObject Root(string id) => Scene.Item("entities", id)
        ?? throw new InvalidDataException("Selecione um objeto da cena.");

    string Unique(string input, string id)
    {
        string name = input.Trim();
        if (name.Length is 0 or > 256) throw new InvalidDataException("Use de 1 a 256 caracteres no nome.");
        if (Project.Objects("prefabs").Any(p => p.S("id") != id && name.Equals(p.S("name"), StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Já existe um prefab com esse nome.");
        return name;
    }

    sealed class Hierarchy(IEnumerable<JsonObject> entries)
    {
        public readonly Dictionary<string, JsonObject> Items = entries.ToDictionary(o => o.S("id"));
        public readonly ILookup<string, JsonObject> Children = entries.ToLookup(o => o.S("parent"));
        public List<JsonObject> Branch(JsonObject root)
        {
            List<JsonObject> result = [];
            void Add(JsonObject node, int depth)
            {
                if (depth > 64) throw new InvalidDataException("O prefab excede 64 níveis de hierarquia.");
                if (depth > 0 && node.S("prefab").Length > 0)
                    throw new InvalidDataException($"Desvincule a instância filha “{node.S("name")}” antes de agrupar.");
                result.Add(node);
                foreach (var child in Children[node.S("id")]) Add(child, depth + 1);
            }
            Add(root, 0);
            return result;
        }
    }

    static List<JsonObject> Model(JsonObject file)
    {
        var list = file.Objects("entities").ToList();
        var tree = new Hierarchy(list);
        if (list.Count is 0 or > 4096 || list[0].S("parent") != "" || tree.Branch(list[0]).Count != list.Count)
            throw new InvalidDataException("O prefab precisa de uma raiz única e até 4.096 objetos.");
        return list;
    }

    // As definições atuais usam IDs persistentes. Somente arquivos antigos
    // precisam da associação por nome e ordem relativa de irmãos.
    Dictionary<string, JsonObject> Match(List<JsonObject> model, List<JsonObject> nodes)
    {
        string root = nodes[0].S("id");
        var result = new Dictionary<string, JsonObject> { [model[0].S("id")] = nodes[0] };
        if (nodes.Any(o => o["prefabLink"].S("root") == root))
        {
            foreach (var child in nodes.Skip(1))
            {
                var link = child["prefabLink"];
                if (link.S("root") == root && !result.TryAdd(link.S("source"), child))
                    throw new InvalidDataException($"Mais de um filho em “{nodes[0].S("name")}” aponta ao mesmo objeto do prefab.");
            }
        }
        else if (model.Count > 1 && nodes.Count > 1)
        {
            Legacy = true;
            var live = new Hierarchy(nodes);
            var file = new Hierarchy(model);
            void Pair(JsonObject from, JsonObject to)
            {
                var choices = live.Children[to.S("id")].GroupBy(c => c.S("name"))
                    .ToDictionary(g => g.Key, g => new Queue<JsonObject>(g));
                foreach (var entry in file.Children[from.S("id")])
                {
                    if (!choices.TryGetValue(entry.S("name"), out var queue) || !queue.TryDequeue(out var child)) continue;
                    result.Add(entry.S("id"), child);
                    Pair(entry, child);
                }
            }
            Pair(model[0], nodes[0]);
        }
        return result;
    }

    static bool ObjectRule(JsonObject rule) =>
        rule.S("action") is not ("spawn" or "scene") && rule.S("target") != "$player";
    static IEnumerable<JsonObject> LogicActions(JsonObject? actor) =>
        (actor?["logic"]).Objects("nodes").Where(n => n.S("kind") == "action");

    bool Reference(JsonObject script, string field)
    {
        var kind = fieldKind(script.S("script"), field);
        if (string.IsNullOrEmpty(kind))
            throw new InvalidDataException($"Compile os scripts C# antes de remapear a referência “{field}”.");
        return kind == "GameObject";
    }

    List<JsonObject> Transfer(List<JsonObject> nodes, Dictionary<string, string> ids,
        Dictionary<string, JsonObject> prior, Dictionary<string, JsonObject> source,
        Func<string, bool>? outside = null)
    {
        bool Preserve(string local) => local.Length > 0 && outside?.Invoke(local) == true;
        string Target(string value, string local)
        {
            if (ids.TryGetValue(value, out var mapped)) return mapped;
            if (source.ContainsKey(value)) Outside++;
            if (Preserve(local)) { Outside++; return local; }
            return "";
        }
        List<JsonObject> result = [];
        var componentIds = new Dictionary<(string, string), string>();
        var eventScripts = new List<(JsonObject Component, JsonObject? Prior)>();
        foreach (var original in nodes)
        {
            var copy = original.DeepClone().AsObject();
            copy["id"] = ids[original.S("id")];
            copy["parent"] = ids.GetValueOrDefault(original.S("parent"), "");
            copy["prefab"] = "";
            copy.Remove("prefabLink");
            prior.TryGetValue(copy.S("id"), out var old);
            if (result.Count == 0 && old != null)
            {
                foreach (var key in new[] { "name", "locked", "position", "parent" }) copy[key] = old[key]?.DeepClone();
                if (copy["ui"] is JsonObject ui && old["ui"] is JsonObject previous)
                {
                    ui["x"] = previous["x"]?.DeepClone();
                    ui["y"] = previous["y"]?.DeepClone();
                }
            }
            if (copy["camera"] is JsonObject camera)
            {
                camera["follow"] = Target(camera.S("follow"), old?["camera"].S("follow") ?? "");
                if (camera["volumeAnchor"] != null)
                    camera["volumeAnchor"] = Target(camera.S("volumeAnchor"), old?["camera"].S("volumeAnchor") ?? "");
                if (!CameraStackEdit.Overlay(copy))
                {
                    var stack = CameraStackEdit.Ids(camera).Select(id => Target(id, "")).Where(id => id.Length > 0).ToList();
                    var priorStack = CameraStackEdit.Ids(old?["camera"]);
                    for (int i = 0; i < priorStack.Length; i++)
                        if (Preserve(priorStack[i])) stack.Insert(Math.Min(i, stack.Count), Target("", priorStack[i]));
                    CameraStackEdit.Assign(camera, stack);
                }
            }
            if (copy["agent"] is JsonObject agent) agent["target"] = Target(agent.S("target"), old?["agent"].S("target") ?? "");
            if (copy["collider"] is JsonObject body && body["joint"] is JsonObject joint && joint.S("target") != "")
            {
                var next = Target(joint.S("target"), old?["collider"]?["joint"].S("target") ?? "");
                if (next == "") body.Remove("joint"); else joint["target"] = next;
            }
            var priorRules = old.A("rules");
            int index = 0;
            foreach (var rule in copy.Objects("rules"))
            {
                var previous = index < priorRules.Count ? priorRules[index] : null;
                index++;
                if (!ObjectRule(rule)) continue;
                string local = previous.S("when") == rule.S("when") && previous.S("action") == rule.S("action") ? previous.S("target") : "";
                rule["target"] = Target(rule.S("target"), local);
            }
            var priorNodes = LogicActions(old).ToDictionary(n => n.S("id"));
            foreach (var node in LogicActions(copy).Where(ObjectRule))
            {
                priorNodes.TryGetValue(node.S("id"), out var previous);
                string local = previous.S("action") == node.S("action") ? previous.S("target") : "";
                string value = node.S("target");
                string destination = Target(value, local);
                // Uma referência externa perdida jamais deve redirecionar
                // uma ação de destruir ou desativar para o próprio objeto.
                if (destination == "" && value != "") node["detached"] = true;
                if (destination != "") node.Remove("detached");
                node["target"] = destination;
            }
            var priorScripts = old.Objects("components").GroupBy(c => c.S("script")).ToDictionary(g => g.Key, g => new Queue<JsonObject>(g));
            foreach (var component in copy.Objects("components"))
            {
                JsonObject? priorScript = null;
                if (priorScripts.TryGetValue(component.S("script"), out var queue)) queue.TryDequeue(out priorScript);
                string keyId = component.S("id");
                component["id"] = componentIds[(original.S("id"), keyId)] = priorScript.S("id", Id());
                if (component["events"] != null) eventScripts.Add((component, priorScript));
                var values = component["values"]!.AsObject();
                var oldValues = priorScript?["values"] as JsonObject;
                foreach (var key in values.Select(p => p.Key).Union(oldValues?.Select(p => p.Key) ?? []).ToArray())
                {
                    if (values[key] is JsonNode value && value.GetValueKind() != JsonValueKind.String) continue;
                    string id = values.S(key), local = oldValues.S(key);
                    if (!(source.ContainsKey(id) || (id == "" && Preserve(local)))) continue;
                    if (Reference(component, key)) values[key] = Target(id, local);
                }
            }
            result.Add(copy);
        }
        foreach (var (component, previous) in eventScripts)
            ScriptEvents.Relink(component, Target, componentIds, previous);
        return result;
    }

    static void Link(List<JsonObject> nodes, string fileId, List<JsonObject> model)
    {
        var root = nodes[0].S("id");
        nodes[0]["prefab"] = fileId;
        for (int i = 0; i < nodes.Count; i++)
            nodes[i]["prefabLink"] = new JsonObject { ["root"] = root, ["source"] = model[i].S("id") };
    }

    public string Capture(string rootId, string? newName = null)
    {
        var root = Root(rootId);
        if (Owner(Scene, root) is { } parent && parent != root)
            throw new InvalidDataException("Escolha a raiz da instância antes de criar uma variante.");
        bool creating = newName != null;
        if (creating && Project.A("prefabs").Count >= 500) throw new InvalidDataException("Limite de 500 prefabs por projeto.");
        var file = creating ? new JsonObject { ["id"] = Id(), ["name"] = Unique(newName!, "") } : File(root.S("prefab"));
        var sceneTree = new Hierarchy(Scene.Objects("entities"));
        var nodes = sceneTree.Branch(root);
        if (nodes.Count > 4096) throw new InvalidDataException("Limite de 4.096 objetos por prefab.");
        List<JsonObject> former = creating ? [] : Model(file);
        var old = former.ToDictionary(o => o.S("id"));
        var ids = creating ? [] : Match(former, nodes).Where(p => old.ContainsKey(p.Key))
            .ToDictionary(p => p.Value.S("id"), p => p.Key);
        Added = nodes.Count - ids.Count;
        Removed = old.Count - ids.Count;
        foreach (var node in nodes) ids.TryAdd(node.S("id"), Id());
        var model = Transfer(nodes, ids, old, sceneTree.Items);
        file["entities"] = new JsonArray(model.ToArray<JsonNode>());
        if (creating) Project.A("prefabs").Add(file);
        foreach (var entity in Scene.Objects("entities"))
            if (entity["prefabLink"].S("root") == rootId) entity.Remove("prefabLink");
        Link(nodes, file.S("id"), model);
        return file.S("id");
    }

    public string Insert(string fileId, string parentId = "")
    {
        var model = Model(File(fileId));
        if (model.Count + Scene.A("entities").Count > 8192)
            throw new InvalidDataException("O limite da cena é de 8.192 objetos.");
        var items = model.ToDictionary(o => o.S("id"));
        var ids = items.Keys.ToDictionary(k => k, _ => Id());
        var nodes = Transfer(model, ids, new(), items);
        Link(nodes, fileId, model);
        if (parentId != "")
        {
            var parent = Root(parentId);
            if (parent.B("locked") || Owner(Scene, parent) != null)
                throw new InvalidDataException("Escolha como pai um objeto desbloqueado fora de outra instância de prefab.");
            nodes[0]["parent"] = parentId;
        }
        foreach (var o in nodes) Scene.A("entities").Add(o);
        Check(Scene, nodes, new(), false);
        return nodes[0].S("id");
    }

    public void Rename(string fileId, string name) => File(fileId)["name"] = Unique(name, fileId);

    public void Unlink(string rootId) => Release(Scene, [rootId]);

    static void Release(JsonObject scene, HashSet<string> roots)
    {
        foreach (var obj in scene.Objects("entities"))
        {
            if (roots.Contains(obj.S("id"))) obj["prefab"] = "";
            if (roots.Contains(obj["prefabLink"].S("root"))) obj.Remove("prefabLink");
        }
    }

    public void Delete(string fileId)
    {
        var file = File(fileId);
        foreach (var group in Project.Objects("scenes").Concat(Project.Objects("prefabs")).Where(f => f != file))
            foreach (var obj in group.Objects("entities"))
                if (obj.Objects("rules").Concat(LogicActions(obj)).Any(r => r.S("action") == "spawn" && r.S("target") == fileId))
                    throw new InvalidDataException($"“{obj.S("name")}” usa o prefab em uma regra. Troque o destino antes de excluí-lo.");
        foreach (var sc in Project.Objects("scenes"))
        {
            var roots = sc.Objects("entities").Where(o => o.S("prefab") == fileId).Select(o => o.S("id")).ToHashSet();
            Instances += roots.Count;
            if (roots.Count > 0) { Release(sc, roots); Scenes++; }
        }
        Project.A("prefabs").Remove(file);
    }

    static bool ActiveCamera(JsonObject scene)
    {
        var tree = new Hierarchy(scene.Objects("entities"));
        if (!tree.Items.TryGetValue(scene.S("camera"), out var current) || !CameraStackEdit.Base(current) ||
            !current["camera"].B("enabled", true)) return false;
        for (int i = 0; i <= 64; i++)
        {
            if (!current.B("active")) return false;
            if (current.S("parent") == "") return true;
            if (!tree.Items.TryGetValue(current.S("parent"), out current)) return false;
        }
        return false;
    }

    void Check(JsonObject scene, List<JsonObject> changed, Dictionary<string, JsonObject> removed, bool protectCamera)
    {
        string title = scene.S("name");
        var tree = new Hierarchy(scene.Objects("entities"));
        foreach (var obj in changed)
        {
            if (obj.S("parent") != "" && (obj["collider"] != null || obj["agent"] != null || obj["controller"] != null || obj["tiles"].B("solid")))
                throw new InvalidDataException($"“{obj.S("name")}” precisa estar na raiz da cena “{title}” para usar física.");
            if (obj["controller"] is JsonObject control && (scene.S("mode") == "2D") != (control.S("mode") is "platform" or "top"))
                throw new InvalidDataException($"O controle de “{obj.S("name")}” não é compatível com a cena “{title}”.");
            var node = obj;
            for (int i = 0; node.S("parent") != ""; i++)
                if (i >= 64 || !tree.Items.TryGetValue(node.S("parent"), out node))
                    throw new InvalidDataException($"Hierarquia inválida em “{title}”.");
        }
        CameraStackEdit.Validate(tree.Items, scene.S("camera"));
        if (protectCamera && !ActiveCamera(scene))
            throw new InvalidDataException($"A câmera de “{title}” ficaria desativada ou seria removida. Selecione outra antes de continuar.");
        if (tree.Items.TryGetValue(scene.S("camera"), out var camera) && camera.S("parent") != "" &&
            tree.Items.Values.Any(obj => obj["controller"].S("mode") == "first"))
            throw new InvalidDataException($"O controle em primeira pessoa exige que a câmera esteja na raiz de “{title}”.");
        if (tree.Items.Values.Count(node => node["script"] != null && node.B("active")) > 128)
            throw new InvalidDataException($"O limite de 128 scripts Lua simultâneos seria excedido em “{title}”.");
        if (removed.Count == 0) return;
        foreach (var obj in tree.Items.Values)
        {
            void Validate(string key)
            {
                if (removed.TryGetValue(key, out var child))
                    throw new InvalidDataException($"“{obj.S("name")}” em “{title}” referencia “{child.S("name")}”. Troque a referência antes de remover esse filho.");
            }
            Validate(obj["camera"].S("follow"));
            Validate(obj["camera"].S("volumeAnchor"));
            Validate(obj["agent"].S("target"));
            Validate((obj["collider"]?["joint"]).S("target"));
            foreach (var rule in obj.Objects("rules").Concat(LogicActions(obj))) if (ObjectRule(rule)) Validate(rule.S("target"));
            foreach (var component in obj.Objects("components"))
            {
                foreach (var (_, _, call) in ScriptEvents.Calls(component))
                {
                    Validate(call.S("target"));
                    if (call.S("mode") == "GameObject") Validate(call.S("argument"));
                }
                foreach (var (name, value) in component["values"]!.AsObject())
                    if (value?.GetValueKind() == JsonValueKind.String && removed.ContainsKey(value.ToString()) && Reference(component, name))
                        Validate(value.ToString());
            }
        }
    }

    static string PropertyTitle(string key) => key switch
    {
        "name" => "nome",
        "tag" => "etiqueta",
        "active" => "ativo",
        "parent" => "pai",
        "position" => "posição",
        "rotation" => "rotação",
        "scale" => "escala",
        "locked" => "bloqueio",
        "components" => "scripts C#",
        "rules" => "eventos",
        "logic" => "lógica visual",
        "stateMachine" => "controlador de animação",
        "mesh" => "malha",
        "light" => "luz",
        "animator" => "animação",
        "camera" => "câmera",
        "controller" => "controle",
        "collider" => "colisor",
        "sound" => "áudio",
        "agent" => "agente",
        "particles" => "partículas",
        "ui" => "interface",
        _ => key
    };
    void Compare(Dictionary<string, JsonObject> local, List<JsonObject> next, bool list)
    {
        foreach (var item in next)
        {
            string id = item.S("id");
            if (!local.TryGetValue(id, out var prior))
            {
                Added++;
                if (list) Differences.Add(("", item.S("name"), "ausente na cena"));
                continue;
            }
            var keys = item.Select(e => e.Key).Union(prior.Select(e => e.Key))
                .Where(key => key is not ("prefab" or "prefabLink") && !JsonNode.DeepEquals(item[key], prior[key]))
                .Select(PropertyTitle).ToArray();
            if (keys.Length == 0) continue;
            Modified++;
            if (list) Differences.Add((id, prior.S("name"), string.Join(", ", keys)));
        }
    }

    public void Restore(string fileId, string? onlyRoot = null)
    {
        var model = Model(File(fileId));
        var source = model.ToDictionary(o => o.S("id"));
        foreach (var scene in Project.Objects("scenes"))
        {
            if (onlyRoot != null && scene != Scene) continue;
            var tree = new Hierarchy(scene.Objects("entities"));
            var roots = tree.Items.Values.Where(o => o.S("prefab") == fileId && (onlyRoot == null || o.S("id") == onlyRoot)).ToList();
            if (roots.Count == 0) continue;
            bool protectCamera = ActiveCamera(scene);
            var groups = roots.Select(tree.Branch).ToList();
            if (tree.Items.Count + groups.Count * model.Count - groups.Sum(g => g.Count) > 8192)
                throw new InvalidDataException($"A cena “{scene.S("name")}” excederia 8.192 objetos.");
            Instances += roots.Count;
            Scenes++;
            Dictionary<string, List<JsonObject>> replacements = [];
            HashSet<string> original = [];
            List<JsonObject> changed = [];
            Dictionary<string, JsonObject> removed = [];
            foreach (var group in groups)
            {
                var local = group.ToDictionary(o => o.S("id"));
                var match = Match(model, group);
                var ids = source.Keys.ToDictionary(k => k, k => match.TryGetValue(k, out var found) ? found.S("id") : Id());
                var batch = Transfer(model, ids, local, source, key => tree.Items.ContainsKey(key) && !local.ContainsKey(key));
                Link(batch, fileId, model);
                Compare(local, batch, onlyRoot != null);
                replacements.Add(group[0].S("id"), batch);
                changed.AddRange(batch);
                original.UnionWith(local.Keys);
                var kept = ids.Values.ToHashSet();
                foreach (var (key, obj) in local)
                {
                    if (kept.Contains(key)) continue;
                    removed.Add(key, obj);
                    if (onlyRoot != null) Differences.Add((key, obj.S("name"), "somente na cena"));
                }
            }
            Removed += removed.Count;
            var next = new JsonArray();
            foreach (var (key, obj) in tree.Items)
            {
                if (replacements.TryGetValue(key, out var batch)) foreach (var o in batch) next.Add(o);
                else if (!original.Contains(key))
                {
                    var copy = obj.DeepClone().AsObject();
                    if (replacements.ContainsKey(copy["prefabLink"].S("root"))) copy.Remove("prefabLink");
                    next.Add(copy);
                }
            }
            scene["entities"] = next;
            Check(scene, changed, removed, protectCamera);
        }
        if (Instances == 0) throw new InvalidDataException("Não há instâncias deste prefab.");
    }
}
