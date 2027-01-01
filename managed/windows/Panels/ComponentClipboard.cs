// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    sealed record ClipboardComponent(string Key, string Scene, string Object, JsonNode Value, string Label);
    ClipboardComponent? componentData;
    static readonly string[] transformFields = ["position", "rotation", "scale"];
    void CopyComponent(JsonObject source, string key, JsonObject? script = null)
    {
        JsonNode data;
        if (key == "transform")
        {
            data = new JsonObject();
            foreach (string k in transformFields) data[k] = source[k]!.DeepClone();
        }
        else data = (script ?? source[key]!).DeepClone();
        var label = script == null ? TitleOf(key) : project.Item("scripts", script.S("script")).S("name", "C#");
        componentData = new(key, scene.S("id"), source.S("id"), data, label);
        Log("Copiado   ·   " + label + ". Cole no menu Componente ou no Inspetor.");
    }
    // O mesmo script pode aparecer várias vezes em cada objeto. O ID é local à
    // instância, por isso a correspondência no grupo usa a ordem dentro do tipo.
    static Dictionary<string, string> ScriptDestinations(JsonObject owner, JsonObject instance, IEnumerable<JsonObject> targets)
    {
        string script = instance.S("script");
        IEnumerable<JsonObject> Matches(JsonObject target) => target.Objects("components").Where(c => c.S("script") == script);
        int index = Array.IndexOf(Matches(owner).ToArray(), instance);
        if (index < 0) throw new InvalidDataException("Instância do script ausente.");
        var map = new Dictionary<string, string>();
        foreach (var target in targets)
        {
            var match = Matches(target).ElementAtOrDefault(index);
            if (match == null)
                throw new InvalidDataException($"{target.S("name")} não tem a instância {index + 1} deste script. A seleção foi mantida.");
            map.Add(target.S("id"), match.S("id"));
        }
        return map;
    }
    void RequestPaste(JsonObject owner, JsonObject? existing = null)
    {
        if (componentData is not { } data || !CanEdit || owner.Root != project) return;
        var targets = InspectedGroup(owner).ToArray();
        var map = existing == null ? null : ScriptDestinations(owner, existing, targets);
        Run("Verificando componentes…", () => PasteComponents(data, targets.Select(t => t.S("id")).ToArray(), map));
    }
    async Task PasteComponents(ClipboardComponent data, string[] ids, Dictionary<string, string>? existing = null)
    {
        if (ids.Length == 0) return;
        var draft = project.DeepClone().AsObject();
        var part = draft.Item("scenes", scene.S("id"))!;
        bool same = data.Scene == part.S("id");
        foreach (string id in ids)
        {
            var obj = part.Item("entities", id) ?? throw new InvalidDataException("Seleção alterada.");
            var node = data.Value.DeepClone();
            string Target(string value)
            {
                if (value == data.Object) return id;
                if (!same && value != "" && value != "$player") throw new InvalidDataException("O componente contém uma referência de outra cena.");
                return value;
            }
            if (data.Key == "transform")
            {
                if (obj.B("locked")) throw new InvalidDataException("Desbloqueie " + obj.S("name") + " para colar a transformação.");
                foreach (string k in transformFields) obj[k] = node[k]!.DeepClone();
            }
            else if (data.Key == "components")
            {
                if (node["values"] is JsonObject values)
                    foreach (string field in values.Select(pair => pair.Key).ToArray())
                    {
                        var type = ScriptFieldKind(node.S("script"), field);
                        if (type == "GameObject") values[field] = Target(values.S(field));
                        else if (type == null && !same && values[field]?.GetValueKind() == JsonValueKind.String)
                            throw new InvalidDataException("Compile os scripts antes de copiar referências entre cenas.");
                    }
                obj["components"] ??= new JsonArray();
                string originalId = node.S("id");
                if (existing != null)
                {
                    if (!existing.TryGetValue(id, out var targetId) || obj.Item("components", targetId) is not { } current ||
                        current.S("script") != node.S("script"))
                        throw new InvalidDataException("O destino do script foi alterado.");
                    node["id"] = targetId;
                    obj.A("components")[current.GetElementIndex()] = node;
                }
                else
                {
                    node["id"] = Id();
                    PlanAttachment(obj, node.S("script"), node.AsObject()).Apply(part);
                }
                // Uma cópia de componente não inclui os demais scripts do objeto.
                // Preserve o receptor de origem quando ele não acompanha a cópia.
                foreach (var (_, _, call) in ScriptEvents.Calls(node.AsObject()))
                {
                    string owner = call.S("target"), peer = call.S("component");
                    if (owner != data.Object) call["target"] = Target(owner);
                    else if (peer == originalId)
                    {
                        call["target"] = id;
                        call["component"] = node.S("id");
                    }
                    else if (peer == "" || ScriptEvents.HasNative(obj, part, peer)) call["target"] = id;
                    else if (!same) throw new InvalidDataException("O receptor do evento está em outra cena.");
                    if (call.S("mode") == "GameObject") call["argument"] = Target(call.S("argument"));
                }
            }
            else
            {
                if (data.Key is "collider" or "controller" or "agent" && obj.S("parent") != "")
                    throw new InvalidDataException("Corpos físicos devem estar na raiz.");
                if (data.Key == "collider" && node["triangleMesh"] != null &&
                    (part.S("mode") != "3D" || obj["terrain"].B("solid") || obj["tiles"].B("solid")))
                    throw new InvalidDataException("A malha exige uma cena 3D e um objeto sem terreno ou mapa sólido.");
                if (data.Key is "camera" or "agent")
                {
                    var key = data.Key == "camera" ? "follow" : "target"; node[key] = Target(node.S(key));
                    if (data.Key == "camera" && node["volumeAnchor"] != null) node["volumeAnchor"] = Target(node.S("volumeAnchor"));
                    if (data.Key == "camera" && node["cameraStack"] != null)
                        CameraStackEdit.Assign(node.AsObject(), CameraStackEdit.Ids(node).Select(Target));
                }
                if (data.Key == "collider" && node["joint"] is JsonObject joint)
                {
                    string other = Target(joint.S("target"));
                    if (other == id) throw new InvalidDataException("A junta não pode ligar o corpo a ele mesmo.");
                    joint["target"] = other;
                }
                if (data.Key == "rules") foreach (var rule in node.AsArray().OfType<JsonObject>().Where(EntityRule))
                    rule["target"] = Target(rule.S("target"));
                if (data.Key == "logic") foreach (var block in node.Objects("nodes").Where(n => n.S("kind") == "action" && EntityRule(n)))
                    block["target"] = Target(block.S("target"));
                obj[data.Key] = node;
                if (data.Key == "camera" && part.S("camera") == "" && CameraStackEdit.Base(obj)) part["camera"] = id;
            }
        }
        using var worker = new NativeSession();
        var validated = await worker.ValidateAsync(draft);
        var errors = (await worker.AuditAsync(validated)).A("errors");
        if (errors.Count > 0)
        {
            var earlier = (await worker.AuditAsync(project)).A("errors").Select(v => v!.ToString()).ToHashSet();
            string[] more = errors.Select(v => v!.ToString()).Where(text => !earlier.Contains(text)).ToArray();
            if (more.Length > 0) throw new InvalidDataException(string.Join("\n", more));
        }
        if (IsDisposed) return;
        Remember(); project = validated; scene = project.Item("scenes", scene.S("id"))!;
        expanded.Add(data.Key); materialId = ""; RefreshEditor(); Log($"{data.Label}   ·   {ids.Length} objetos atualizados.");
    }
    void EditSharedField(JsonObject owner, JsonObject origin, string group, string key, JsonNode v, int axis = -1)
    {
        if (!CanEdit || origin.Root != project) return;
        var targets = new List<JsonObject> { origin };
        if (owner != scene && owner[group] == origin)
            foreach (var obj in InspectedGroup(owner))
            {
                if (obj == owner || obj[group] is not JsonObject slot) continue;
                if (!slot.ContainsKey(key) && group != "collider") continue;
                if (group == "collider" && key == "capsuleAxis" && slot.S("shape") != "capsule") continue;
                if (group == "mesh" && (slot.S("shape") != origin.S("shape") ||
                    key == "clip" && slot.S("asset") != origin.S("asset") ||
                    slot.S("material") != "" && SurfaceKeys.Contains(key))) continue;
                if (axis >= 0 && (slot[key] is not JsonArray vec || vec.Count <= axis)) continue;
                targets.Add(slot);
            }
        if (targets.Count == 1 && JsonNode.DeepEquals(v, origin[key])) return;
        Change(() =>
        {
            foreach (var target in targets)
                if (axis >= 0) target[key]![axis] = v[axis]?.DeepClone();
                else target[key] = v.DeepClone();
        });
    }
}
