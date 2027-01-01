// SPDX-License-Identifier: MIT
using Somnium.Editor;
using System.Text.RegularExpressions;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    static void ApplyPatch(JsonObject entity, JsonObject patch, JsonObject defaults)
    {
        foreach (var (key, value) in patch)
        {
            if (value is JsonObject fields)
            {
                entity[key] ??= defaults[key]?.DeepClone() ?? new JsonObject();
                foreach (var item in fields) entity[key]![item.Key] = item.Value?.DeepClone();
            }
            else entity[key] = value?.DeepClone();
        }
    }
    JsonObject CatalogObjects() => JsonNode.Parse(SceneTools.Run("catalog", Catalog["shapes"]!.ToJsonString()))![scene.S("mode")]!.AsObject();
    void CreateMenu()
    {
        var entries = CatalogObjects();
        MenuAt(entries.Select(kv => (TitleOf(kv.Key), (Action)(() => CreateEntity(kv.Key)))));
    }
    void CreateEntity(string key, JsonObject? asset = null)
    {
        if (!CanEdit) return;
        if (scene.A("entities").Count >= 8192) { Log("O limite é de 8.192 objetos por cena.", true); return; }
        var entity = Catalog["entity"]!.DeepClone().AsObject();
        ApplyPatch(entity, CatalogObjects()[key]!.AsObject(), Catalog["defaults"]!.AsObject());
        entity["name"] = asset.S("name", TitleOf(key)); entity["id"] = Id();
        if (asset != null) entity[key == "sound" ? "sound" : "mesh"]!["asset"] = asset.S("id");
        string parent = CreationParent(entity);
        if (parent != "") entity["parent"] = parent;
        Change(() =>
        {
            scene.A("entities").Add(entity);
            selected = entity.S("id");
            if (key == "camera" && scene.S("camera") == "") scene["camera"] = selected;
            search.Clear();
        });
        if (parent != "") RevealInHierarchy();
        else if (DefaultParent != "") Log($"“{entity.S("name")}” foi criado na raiz da cena.");
    }
    void AddComponent(string key, string? shape = null, string? variant = null)
    {
        if (ActiveEntity is not JsonObject e) return;
        var targets = SelectedObjects.Where(o => !o.ContainsKey(key)).Select(o => new { id = o.S("id"), parent = o.S("parent"), tag = o.S("tag"), controller = o.ContainsKey("controller") }).ToArray();
        if (targets.Length == 0) return;
        var request = new { key, mode = scene.S("mode"), camera = scene.S("camera"), targets };
        var result = JsonNode.Parse(SceneTools.Run("component", JsonSerializer.Serialize(request)))!.AsObject();
        Change(() =>
        {
            scene["camera"] = result.S("camera");
            var defaults = Catalog["defaults"]!.AsObject();
            foreach (var item in result.Objects("changes"))
            {
                var patch = item["patch"]!.AsObject();
                if (defaults[key] is JsonArray other) patch[key] = other.DeepClone();
                if (shape != null && patch[key] is JsonObject fields)
                {
                    fields["shape"] = shape;
                    if (key == "collider" && shape == "capsule") fields["size"] = new JsonArray(1, 2, 1);
                    if (shape == "sprite") { fields["color"] = "#ffffff"; fields["unlit"] = true; fields["cast"] = false; }
                }
                if (variant != null && patch[key] is JsonObject preset)
                {
                    preset["type"] = variant;
                    if (key == "light" && variant == "sun")
                    {
                        preset["power"] = 2;
                        preset["shadows"] = true;
                        preset["aimFromRotation"] = true;
                    }
                    if (key == "ui") preset["text"] = variant switch { "button" => "Botão", "label" => "Texto", _ => "" };
                }
                ApplyPatch(scene.Item("entities", item.S("id"))!, patch, defaults);
            }
            expanded.Add(key); materialId = "";
        });
    }
    void RenameObject()
    {
        if (!CanEdit || inspectHierarchy) return;
        if (selection.Count > 1) RenameHierarchySelection();
        else if (ActiveEntity != null) EditProperty(ActiveEntity, "name");
    }
    void NewScript()
    {
        if (game != null || busy) return;
        if (project.A("scripts").Count >= 512) { Log("O projeto já possui 512 arquivos C#.", true); return; }
        string? name = Ask(this, "Nome da classe C#", "MeuComponente");
        if (name == null) return;
        if (name.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)) name = name[..^3];
        try { name = ScriptWorkspace.FileName(name + ".cs")[..^3]; }
        catch (InvalidDataException ex) { Log(ex.Message, true); return; }
        if (project.Objects("scripts").Any(f => f.S("name").Equals(name + ".cs", StringComparison.OrdinalIgnoreCase)))
        { Log("Já existe um script com esse nome.", true); return; }
        string code = File.ReadAllText(Library("Girar.txt")).Replace("class Girar", "class " + name);
        var file = new ScriptSource(Id(), name + ".cs", code).ToJson();
        EditScript(file, true);
    }
    void EditScript(JsonObject file, bool create = false) => ShowScriptEditor(file, create, 1, 1);
    void CompileScripts() => AnalyzeNow();
    void UseAsset(JsonObject file) => CreateEntity(file.S("kind") switch { "audio" => "sound", "model" => "model", _ => "sprite" }, file);
}
