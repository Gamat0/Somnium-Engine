// SPDX-License-Identifier: MIT
using System.Text.RegularExpressions;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    // Os nomes alternativos são usados só pelo editor. O arquivo continua a usar as
    // chaves do catálogo, sem criar componentes duplicados para a mesma função.
    static string ComponentAlias(string key) => key switch
    {
        "camera" => "Camera",
        "terrain" => "Terrain",
        "mesh" => "MeshRenderer",
        "tiles" => "Tilemap",
        "controller" => "CharacterController",
        "light" => "Light",
        "sound" => "AudioSource",
        "agent" => "NavMeshAgent",
        "ui" => "Canvas",
        "animator" => "Animator",
        "stateMachine" => "Animator Controller",
        "particles" => "ParticleSystem",
        "logic" => "Visual Scripting",
        "transform" => "Transform",
        "lodGroup" => "LODGroup",
        _ => ""
    };

    static string AliasTitle(string key)
    {
        string alias = ComponentAlias(key);
        return TitleOf(key) + (alias == "" ? "" : "   ·   " + alias);
    }

    string InspectorTitle(string key, JsonNode node)
    {
        if (key == "mesh" && node.S("shape") == "sprite") return "Malha   ·   SpriteRenderer";
        if (key != "collider") return AliasTitle(key);
        if (node["triangleMesh"] != null) return "Colisor   ·   MeshCollider";
        bool flat = (game?.Scene ?? scene).S("mode") == "2D";
        string shape = ColliderName(flat, node.S("shape"));
        return $"Colisor   ·   {shape}";
    }

    static string ColliderName(bool flat, string shape) => shape switch
    {
        "capsule" => flat ? "CapsuleCollider2D" : "CapsuleCollider",
        "sphere" => flat ? "CircleCollider2D" : "SphereCollider",
        _ => flat ? "BoxCollider2D" : "BoxCollider"
    };

    void MakeDynamic()
    {
        var objects = SelectedObjects.ToArray();
        if (objects.Length == 0 || objects.Any(o => o.S("parent") != "")) return;
        var targets = objects.Where(o => o["collider"].S("type") != "dynamic").ToArray();
        if (targets.Any(o => o["collider"]?["triangleMesh"] != null)) { Log(PhysicsMesh.StaticOnly, true); return; }
        if (targets.Length == 0) return;
        Change(() =>
        {
            foreach (var o in targets)
            {
                var body = o["collider"]?.AsObject();
                if (body == null)
                {
                    body = Catalog["defaults"]!["collider"]!.DeepClone().AsObject();
                    o["collider"] = body;
                    if (o["mesh"].S("shape") is "sphere" or "circle") body["shape"] = "sphere";
                    if (o["mesh"].S("shape") == "capsule") { body["shape"] = "capsule"; body["size"] = new JsonArray(1, 2, 1); }
                }
                // Ao converter, conservamos a forma, o sensor, os grupos de
                // colisão e os ajustes de massa que já pertencem ao objeto.
                if (body.S("type") == "static" && body.N("gravity") == 0) body["gravity"] = 1;
                body["type"] = "dynamic";
            }
            expanded.Add("collider"); expanded.Add("rigidbody");
            materialId = "";
        });
    }

    bool MatchType(JsonObject e, string value)
    {
        if (SearchMatch("Transform Transformação", value)) return true;
        foreach (var (key, node) in e)
        {
            if (node is not JsonObject data) continue;
            if (key == "collider")
            {
                bool flat = (game?.Scene ?? scene).S("mode") == "2D";
                string shape = data["triangleMesh"] != null ? "Malha MeshCollider" : ColliderName(flat, data.S("shape"));
                string type = data.S("type");
                string body = type is "dynamic" or "kinematic" ? flat ? "Rigidbody2D" : "Rigidbody" : "";
                if (SearchMatch($"Colisor Collider {(flat ? "Collider2D" : "")} {shape} {body} {type}", value)) return true;
            }
            else
            {
                string alias = key == "mesh" && data.S("shape") == "sprite" ? "SpriteRenderer" : ComponentAlias(key);
                if (SearchMatch($"{key} {TitleOf(key)} {alias}", value)) return true;
            }
        }
        return e.Objects("components").Any(c => SearchMatch(project.Item("scripts", c.S("script")).S("name"), value));
    }

    // Um termo vai até a próxima chave. Nomes, tags e camadas podem conter espaços.
    static readonly Regex KeyPattern = new(@"(?:^|\s)(-?)(t|tipo|type|l|layer|camada|tag|nome|name|is|estado)\s*:",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking);

    Func<JsonObject, bool> HierarchyFilter(string query)
    {
        var keys = KeyPattern.Matches(query);
        var predicates = new List<Func<JsonObject, bool>>();
        string text = query[..(keys.Count > 0 ? keys[0].Index : query.Length)].Trim();
        if (text.Length != 0) predicates.Add(e => SearchMatch(e.S("name"), text)
            || SearchMatch(e.S("tag"), text) || MatchType(e, text));
        for (int i = 0; i < keys.Count; i++)
        {
            var part = keys[i];
            int end = i + 1 < keys.Count ? keys[i + 1].Index : query.Length;
            string value = query[(part.Index + part.Length)..end].Trim().Trim('"');
            if (value == "") continue;
            Func<JsonObject, bool> matches = part.Groups[2].Value.ToLowerInvariant() switch
            {
                "t" or "tipo" or "type" => e => MatchType(e, value),
                "tag" => e => string.Equals(e.S("tag"), value, StringComparison.OrdinalIgnoreCase),
                "nome" or "name" => e => SearchMatch(e.S("name"), value),
                "is" or "estado" => value.ToLowerInvariant() switch
                {
                    "active" or "ativo" => e => e.B("active", true),
                    "inactive" or "inativo" => e => !e.B("active", true),
                    "locked" or "bloqueado" => e => e.B("locked"),
                    "hidden" or "oculto" => e => hiddenObjects.Contains(e.S("id")),
                    "root" or "raiz" => e => e.S("parent") == "",
                    "child" or "filho" => e => e.S("parent") != "",
                    "prefab" => e => e.S("prefab") != "" || e["prefabLink"] != null,
                    "trigger" or "sensor" => e => e["collider"].B("sensor"),
                    _ => _ => false
                },
                _ => int.TryParse(value, out int layer)
                    ? e => LayerIndex(e) == layer
                    : e => SearchMatch(LayerName(LayerIndex(e)), value)
            };
            predicates.Add(part.Groups[1].Length == 0 ? matches : e => !matches(e));
        }
        return e =>
        {
            foreach (var match in predicates)
                if (!match(e)) return false;
            return true;
        };
    }

    bool MatchHierarchy(JsonObject e, string filter) => HierarchyFilter(filter)(e);

    void FilterByType()
    {
        bool flat = scene.S("mode") == "2D";
        var types = new List<string>
        {
            "Camera", "Light", "MeshRenderer", "SpriteRenderer", "Animator", "AudioSource", "ParticleSystem",
            flat ? "Rigidbody2D" : "Rigidbody", flat ? "BoxCollider2D" : "BoxCollider",
            flat ? "CircleCollider2D" : "SphereCollider", flat ? "CapsuleCollider2D" : "CapsuleCollider",
            "NavMeshAgent", "Canvas", "Tilemap"
        };
        MenuAt(types.Select(t => (t, (Action)(() => { search.Text = "t:" + t; search.Focus(); }))));
    }
}
