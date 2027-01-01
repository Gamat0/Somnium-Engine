// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    // Todas as dependências de todos os destinos são resolvidas antes da
    // primeira alteração. Não substitua componentes já configurados pelo autor.
    sealed class Attachment(JsonObject target)
    {
        internal readonly Dictionary<string, JsonObject> Added = [];
        internal readonly List<JsonObject> Scripts = [];
        internal string? Shape;

        internal void Apply(JsonObject part)
        {
            foreach (var (key, value) in Added) target[key] = value;
            if (Added.ContainsKey("camera") && part.S("camera") == "") part["camera"] = target.S("id");
            target["components"] ??= new JsonArray();
            foreach (var script in Scripts) target.A("components").Add(script);
        }
    }

    bool ImplementsScript(JsonObject instance, string name)
    {
        var spec = scriptTypes.GetValueOrDefault(instance.S("script"));
        return spec.S("name") == name || (spec?["component"]).A("hierarchy").Any(n => n?.ToString() == name);
    }

    bool ViolatesUnique(JsonObject target, string script)
    {
        var key = (scriptTypes.GetValueOrDefault(script)?["component"]).S("unique");
        return key != "" && target.Objects("components").Any(c => ImplementsScript(c, key));
    }

    Attachment PlanAttachment(JsonObject target, string script, JsonObject? copy = null)
    {
        var plan = new Attachment(target);
        var stack = new HashSet<string>();
        bool Has(string fullName) => target.Objects("components").Concat(plan.Scripts).Any(c => ImplementsScript(c, fullName));
        void Add(string id, JsonObject? instance)
        {
            var file = project.Item("scripts", id) ?? throw new InvalidDataException("Script ausente no projeto.");
            if (!stack.Add(id) || stack.Count > 32)
                throw new InvalidDataException("Dependência circular ou profunda em " + file.S("name") + ".");
            var info = scriptTypes.GetValueOrDefault(id)?["component"];
            foreach (var dependency in info.A("required"))
            {
                string name = dependency!.ToString();
                if (Has(name)) continue;
                var peer = scriptTypes.FirstOrDefault(p => p.Value.S("name") == name);
                if (peer.Value != null) Add(peer.Key, null);
                else RequireNative(plan, target, name);
            }
            if (info.S("unique") is { Length: > 0 } key && Has(key))
                throw new InvalidDataException($"{target.S("name")} já possui um componente de {key}.");
            if (target.A("components").Count + plan.Scripts.Count >= 64)
                throw new InvalidDataException("O limite é de 64 scripts por objeto, incluindo dependências.");
            plan.Scripts.Add(instance ?? NewScriptComponent(id));
            stack.Remove(id);
        }
        Add(script, copy);
        return plan;
    }

    void RequireNative(Attachment plan, JsonObject target, string name)
    {
        const string prefix = "Somnium.";
        string type = name.StartsWith(prefix, StringComparison.Ordinal) ? name[prefix.Length..] : name;
        var pending = plan.Added;
        InvalidDataException CannotAdd() => new($"Não foi possível adicionar {name} a {target.S("name")}. Confira o modo da cena e os componentes existentes.");
        JsonObject Get(string key)
        {
            if (!pending.TryGetValue(key, out var value))
                pending[key] = value = (target[key] ?? Catalog["defaults"]![key])!.DeepClone().AsObject();
            return value;
        }
        if (!name.StartsWith(prefix, StringComparison.Ordinal)) throw CannotAdd();
        if (ScriptEvents.HasNative(target, scene, "$" + type)) return;
        bool flat = scene.S("mode") == "2D";
        switch (type)
        {
            case "AudioSource": Get("sound"); break;
            case "Light": Get("light"); break;
            case "Camera": Get("camera")["projection"] = flat ? "orthographic" : "perspective"; break;
            case "Animator": Get("animator"); break;
            case "Renderer" or "SpriteRenderer" or "MeshRenderer":
                bool sprite = type == "SpriteRenderer";
                if (target["mesh"] != null || pending.ContainsKey("mesh"))
                {
                    if (type != "Renderer" && (Get("mesh").S("shape") == "sprite") != sprite) throw CannotAdd();
                }
                else Get("mesh")["shape"] = sprite ? "sprite" : "box";
                break;
            case "Rigidbody" or "Rigidbody2D" or "Collider" or "Collider2D" or "SphereCollider" or "BoxCollider" or
                "CapsuleCollider" or "BoxCollider2D" or "CircleCollider2D" or "CapsuleCollider2D":
                if (target.S("parent") != "" || target["tiles"].B("solid") ||
                    (type is not "Collider" && type.EndsWith("2D", StringComparison.Ordinal) != flat)) throw CannotAdd();
                if (ScriptEvents.HasNative(target, scene, "$TerrainCollider"))
                {
                    if (type == "Collider") break;
                    throw CannotAdd();
                }
                var body = Get("collider");
                if (body["triangleMesh"] != null && type != "Collider") throw CannotAdd();
                if (type.StartsWith("Rigidbody", StringComparison.Ordinal))
                {
                    if (body.S("type") is "dynamic" or "kinematic") break;
                    body["type"] = "dynamic";
                    if (body.N("gravity") == 0) body["gravity"] = 1;
                }
                else if (type is not ("Collider" or "Collider2D"))
                {
                    string shape = type switch
                    {
                        "CapsuleCollider" or "CapsuleCollider2D" => "capsule",
                        "SphereCollider" or "CircleCollider2D" => "sphere",
                        _ => "box"
                    };
                    if (body.S("shape") == shape && (target["collider"] != null || plan.Shape != null)) break;
                    if (target["collider"] != null || plan.Shape != null) throw CannotAdd();
                    body["shape"] = plan.Shape = shape;
                    if (shape == "capsule") body["size"] = new JsonArray(1, 2, 1);
                }
                break;
            default: throw CannotAdd();
        }
    }
}
