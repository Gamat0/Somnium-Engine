// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

// Os nomes dos métodos e IDs ficam como dados do projeto. O editor nunca
// carrega o assembly do usuário para construir ou validar o menu.
internal static class ScriptEvents
{
    internal const int Limit = 256;
    internal sealed record Field(string Name, string Key, string Label, string[] Parameters, string Header, string Tip, bool Missing)
    {
        public string Title => Label + " (" + string.Join(", ", Parameters) + ")";
    }
    internal sealed record Method(string Component, string Group, string Name, string Mode, string[] Parameters)
    {
        public bool Dynamic => Mode == "dynamic";
        public string Label => (Name.StartsWith("set_", StringComparison.Ordinal) ? Name[4..] : Name) +
            (Dynamic ? "" : " (" + string.Join(", ", Parameters) + ")");
        public bool Matches(JsonObject call) =>
            Component == call.S("component") && Name == call.S("method") && Mode == call.S("mode");
    }

    public static IEnumerable<(string Name, int Index, JsonObject Call)> Calls(JsonObject script)
    {
        if (script["events"] is not JsonObject fields) yield break;
        foreach (var (name, array) in fields)
            if (array is JsonArray entries)
                for (int i = 0; i < entries.Count; i++)
                    if (entries[i] is JsonObject call) yield return (name, i, call);
    }

    // Use a tabela completa, incluindo alvos declarados depois do emissor.
    // Um texto fixo pode coincidir com um ID e continua sendo texto.
    public static void Relink(JsonObject script, Func<string, string, string> target,
        Dictionary<(string, string), string> components, JsonObject? prior = null)
    {
        foreach (var (name, index, call) in Calls(script))
        {
            var old = prior?["events"]?[name] is JsonArray array && index < array.Count ? array[index] as JsonObject : null;
            if (old?.S("mode") != call.S("mode") || old.S("method") != call.S("method")) old = null;
            string id = call.S("target"), component = call.S("component");
            string destination = target(id, old.S("target"));
            call["target"] = destination;
            if (components.TryGetValue((id, component), out string? linked)) call["component"] = linked;
            else if (old != null && destination != "" && destination == old.S("target") && destination != id)
                call["component"] = old.S("component");
            else if (destination == "" && id != "" && !component.StartsWith('$')) call["component"] = "";
            if (call.S("mode") == "GameObject")
                call["argument"] = target(call.S("argument"), old.S("argument"));
        }
    }

    static string[] Strings(JsonObject data, string key) => data.A(key).Select(v => v!.ToString()).ToArray();

    public static IEnumerable<Field> Fields(JsonObject script, JsonObject? metadata)
    {
        var saved = script["events"] as JsonObject;
        var definitions = metadata.Objects("events").ToArray();
        var names = definitions.Select(e => e.S("name")).ToHashSet();
        var claimed = metadata == null ? new HashSet<string>() : Strings(metadata, "hiddenEvents").ToHashSet();
        foreach (var spec in definitions)
        {
            string name = spec.S("name");
            string key = saved?.ContainsKey(name) == true ? name : Strings(spec, "aliases")
                .FirstOrDefault(k => !names.Contains(k) && !claimed.Contains(k) && saved?.ContainsKey(k) == true) ?? name;
            claimed.Add(key);
            string label = ScriptField.LabelOf(name);
            yield return new(name, key, label, Strings(spec, "parameters"), spec.S("header"), spec.S("tooltip"), false);
        }
        if (saved == null) yield break;
        foreach (var (key, _) in saved)
            if (!claimed.Contains(key)) yield return new(key, key, key, [], "", "Campo ausente no script. Os vínculos estão preservados.", true);
    }

    public static JsonArray List(JsonObject script, Field field) => script["events"]?[field.Key] as JsonArray ?? new();

    public static void Store(JsonObject script, Field field, JsonArray rows)
    {
        if (script["events"] is not JsonObject saved) script["events"] = saved = new JsonObject();
        if (field.Key != field.Name) saved.Remove(field.Key);
        if (rows.Count == 0) saved.Remove(field.Name);
        else saved[field.Name] = rows;
        if (saved.Count == 0) script.Remove("events");
    }

    public static JsonObject Empty() => new()
    {
        ["target"] = "", ["component"] = "", ["method"] = "", ["mode"] = "void", ["state"] = "RuntimeOnly"
    };

    public static void Assign(JsonObject call, Method? method)
    {
        if (method?.Matches(call) == true) return;
        call["component"] = method?.Component ?? "";
        call["method"] = method?.Name ?? "";
        call["mode"] = method?.Mode ?? "void";
        call.Remove("argument");
        if (method == null) return;
        switch (method.Mode)
        {
            case "bool": call["argument"] = false; break;
            case "int": case "float": call["argument"] = 0; break;
            case "string": case "GameObject": call["argument"] = ""; break;
        }
    }

    public static bool HasNative(JsonObject target, JsonObject scene, string key) => key switch
    {
        "$GameObject" or "$Transform" => true,
        "$Light" => target["light"] != null,
        "$HingeJoint" => scene.S("mode") == "3D" && target["collider"]?["joint"].S("kind") == "hinge",
        "$HingeJoint2D" => scene.S("mode") == "2D" && target["collider"]?["joint"].S("kind") == "hinge",
        "$AudioSource" => target["sound"] != null,
        "$Renderer" => target["mesh"] != null,
        "$MeshCollider" => scene.S("mode") == "3D" && target.S("parent") == "" &&
            target["collider"].S("type") == "static" && target["collider"]?["triangleMesh"] != null,
        "$TerrainCollider" => scene.S("mode") == "3D" && PhysicsMesh.SolidTerrain(target),
        "$Animator" => target["animator"] != null || target["stateMachine"].B("enabled"),
        "$UIElement" => target["ui"] != null,
        "$Camera" => target["camera"] != null,
        "$Volume" => scene.Objects("volumes").Any(v => v.S("owner") == target.S("id")),
        _ => false
    };

    public static IEnumerable<Method> Methods(JsonObject target, Field field, JsonObject scene,
        IReadOnlyDictionary<string, JsonObject> types, JsonObject? native)
    {
        IEnumerable<(string Id, string Label, IEnumerable<JsonObject> Methods)> Groups()
        {
            if (native != null)
                foreach (var (key, _) in native)
                    if (HasNative(target, scene, key)) yield return (key, key[1..], native.Objects(key));
            var scripts = target.Objects("components").ToArray();
            foreach (var group in scripts.GroupBy(c => c.S("script")))
            {
                if (!types.TryGetValue(group.Key, out var metadata)) continue;
                int i = 0;
                foreach (var instance in group)
                {
                    string label = metadata.S("name") + (group.Count() > 1 ? $" ({++i})" : "");
                    yield return (instance.S("id"), label, metadata.Objects("methods"));
                }
            }
        }
        foreach (var (component, label, methods) in Groups())
            foreach (var method in methods)
            {
                string name = method.S("name");
                string[] parameters = Strings(method, "parameters");
                if (field.Parameters.Length > 0 && parameters.SequenceEqual(field.Parameters))
                    yield return new(component, label, name, "dynamic", parameters);
                if (parameters.Length == 0)
                    yield return new(component, label, name, "void", parameters);
                else if (parameters is ["int" or "float" or "string" or "bool" or "GameObject"])
                    yield return new(component, label, name, parameters[0], parameters);
            }
    }
}
