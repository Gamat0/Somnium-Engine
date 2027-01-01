// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    void OpenLevels()
    {
        if (!CanEdit) return;
        var list = LevelDraft.Parents(scene);
        string id = selected;
        var target = scene.Item("entities", id);
        if (target?["lodGroup"] == null && target?["lodIndex"] != null) id = target.S("parent");
        if (!list.Any(obj => obj.S("id") == id)) id = "";
        using var dialog = new LevelWindow(project, scene, list, id, ExampleTree(), warp);
        if (dialog.ShowDialog(this) == DialogResult.OK) ApplyLevels(dialog.Draft, dialog.RemoveGroup);
    }
    void ApplyLevels(LevelDraft draft, bool remove)
    {
        if (draft.Example && scene.A("entities").Count + draft.Members.Length > 8192)
            throw new InvalidDataException("Falta espaço para o exemplo na cena.");
        if (!draft.Example && draft.Original.Root != project)
            throw new InvalidDataException("A cena foi alterada. Abra a ferramenta de novo.");
        Change(() =>
        {
            if (draft.Example)
            {
                foreach (var member in draft.Members) scene.A("entities").Add(member.DeepClone());
            }
            else
            {
                draft.WriteTo(scene, remove);
            }
            search.Clear(); SetSelectionOnly(draft.Id); expanded.Add("lodGroup"); folded.Remove(draft.Id);
        });
    }
    JsonObject ExampleTree()
    {
        JsonObject result = new() { ["entities"] = new JsonArray() };
        JsonObject Part(string name, string parent, Vector3 pos, Vector3 scale, string shape = "", string color = "")
        {
            var entity = Catalog["entity"]!.DeepClone().AsObject();
            entity["id"] = Id(); entity["parent"] = parent; entity["name"] = name;
            entity["scale"] = Coordinates(scale); entity["position"] = Coordinates(pos);
            if (shape != "")
            {
                var mesh = Catalog["defaults"]!["mesh"]!.DeepClone().AsObject();
                mesh["shape"] = shape; mesh["color"] = color; mesh["cast"] = true; mesh["roughness"] = .82f;
                entity["mesh"] = mesh;
            }
            result.A("entities").Add(entity); return entity;
        }
        var root = Part("Pinheiro  /  Níveis de detalhe", "", new(0, 2, 0), Vector3.One);
        root["lodGroup"] = new JsonObject { ["size"] = 4, ["heights"] = new JsonArray(.34, .12, .025) };
        for (int i = 0; i < 3; i++)
        {
            var level = Part(new[] { "Copa detalhada", "Copa simplificada", "Silhueta" }[i], root.S("id"), Vector3.Zero, Vector3.One);
            level["lodIndex"] = i;
            string id = level.S("id");
            Part("Tronco", id, new(0, -1.13f, 0), new(.38f, 1.75f, .38f), i == 0 ? "cylinder" : "box", "#9d6140");
            int branches = new[] { 5, 2, 1 }[i];
            for (int j = 0; j < branches; j++)
            {
                float t = (float)j / branches, diameter = 2.76f - 1.84f * t;
                float bottom = -1.18f + t * 3.18f, height = 3.18f / branches * (1 + 1.4f * (1 - t));
                height = Math.Min(2 - bottom, height);
                var crown = Part("Ramo " + (j + 1), id, new(0, bottom + height / 2, 0), new(diameter, height, diameter), "cone",
                    new[] { "#267862", "#278967", "#3c9d6c", "#52b574", "#78c883" }[j * 5 / branches]);
                crown["rotation"] = Coordinates(new(0, j * 18, 0));
            }
            if (i == 0) for (int j = 0; j < 9; j++)
            {
                float a = j * 2.4f, r = 1.1f - .070f * j;
                Part("Pinha " + (j + 1), id, new(r * MathF.Cos(a), -.95f + .228f * j, r * MathF.Sin(a)), new(.14f, .23f, .14f), "sphere", "#de9745");
            }
        }
        return result;
    }
}

// Apenas a árvore da peça entra no estúdio de iluminação. Os controles alteram
// cópias. IDs, componentes e referências externos permanecem com o projeto.
internal sealed class LevelDraft
{
    internal readonly JsonObject Original;
    internal readonly bool Example;
    internal readonly JsonObject Scene;
    internal readonly JsonObject[] Members;
    internal readonly JsonObject[] Children;
    internal string Id => Original.S("id");
    internal JsonObject Group => Members[0]["lodGroup"]!.AsObject();
    internal JsonArray Heights => Group["heights"]!.AsArray();
    internal int Level(int index) => (int)Children[index].N("lodIndex", -1);
    internal float Threshold(int index) => SceneData.Number(Heights[index]);
    internal static JsonObject[] Parents(JsonObject scene)
    {
        var ids = scene.Objects("entities").Select(x => x.S("parent")).ToHashSet();
        return scene.Objects("entities").Where(e => e["lodGroup"] != null || ids.Contains(e.S("id"))).ToArray();
    }
    internal LevelDraft(JsonObject source, JsonObject parent, bool example)
    {
        Original = parent; Example = example;
        var lookup = source.Objects("entities").ToLookup(x => x.S("parent"));
        var items = new List<JsonObject>();
        void Include(JsonObject node)
        {
            items.Add(node.DeepClone().AsObject());
            foreach (var obj in lookup[node.S("id")]) Include(obj);
        }
        Include(parent); Members = items.ToArray(); Children = Members.Where(o => o.S("parent") == Id).ToArray();
        var root = Members[0];
        if (root["lodGroup"] == null)
        {
            int count = Math.Clamp(Children.Length, 1, 3);
            var limits = new JsonArray();
            foreach (double min in count == 1 ? new[] { .025 } : count == 2 ? new[] { .25, 0 } : new[] { .35, .12, 0 }) limits.Add(min);
            root["lodGroup"] = new JsonObject { ["size"] = 2, ["heights"] = limits };
            for (int i = 0; i < count; i++) Children[i]["lodIndex"] = i;
        }
        Scene = new JsonObject { ["entities"] = new JsonArray(), ["background"] = "#45586d", ["ambient"] = "#e1edff", ["power"] = .89, ["sky"] = "lagoon", ["mode"] = "3D" };
        foreach (var member in Members) Scene.A("entities").Add(member);
        var sun = JsonNode.Parse("""{"id":"somniumLODKey","active":true,"position":[3,5,4],"light":{"type":"sun","color":"#fff1da","power":2.3}}""")!.AsObject();
        sun["id"] = Guid.NewGuid().ToString("N");
        Scene.A("entities").Add(sun);
    }
    internal void SetCount(int number)
    {
        number = Math.Clamp(number, 1, 6);
        for (int i = 0; i < Children.Length; i++) if (Level(i) >= number) Children[i]["lodIndex"] = number - 1;
        while (Heights.Count > number) Heights.RemoveAt(Heights.Count - 1);
        while (Heights.Count < number)
        {
            int i = Heights.Count - 1;
            var min = Threshold(i);
            if (min >= .002f) Heights.Add(Math.Round(min / 2, 4));
            else
            {
                // Faixas estreitas ainda precisam de um intervalo editável.
                for (int j = i; j >= 0; j--) Heights[j] = Math.Max(Threshold(j), (i - j + 1) * .005);
                Heights.Add(0);
            }
        }
    }
    internal void SetLevel(int child, int level)
    {
        if (level < 0) Children[child].Remove("lodIndex");
        else Children[child]["lodIndex"] = Math.Min(level, Heights.Count - 1);
    }
    internal void SetLimit(int i, float value)
    {
        float high = i == 0 ? 1 : Threshold(i - 1) - .001f;
        float low = i == Heights.Count - 1 ? 0 : Threshold(i + 1) + .001f;
        if (low <= high) Heights[i] = Math.Round(Math.Clamp(value, low, high), 5);
    }
    internal void WriteTo(JsonObject target, bool remove)
    {
        var lookup = target.Objects("entities").ToDictionary(o => o.S("id"));
        var parent = lookup[Id];
        if (remove) parent.Remove("lodGroup"); else parent["lodGroup"] = Group.DeepClone();
        foreach (var obj in Children)
        {
            var original = lookup[obj.S("id")];
            if (remove || obj["lodIndex"] == null) original.Remove("lodIndex");
            else original["lodIndex"] = obj["lodIndex"]!.DeepClone();
        }
    }
}
