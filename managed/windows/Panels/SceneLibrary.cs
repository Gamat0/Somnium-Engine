// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    void ScenesMenu()
    {
        var items = new List<(string, Action)>{
            ("Nova cena…\tCtrl+N",NewSceneMenu),
            ("Gerenciar esta cena…",()=>SceneActions(scene)),
            ("Compor cenas…",OpenComposition),
            ("Favoritos de câmera…\tCtrl+B",OpenSceneBookmarks),
            ("Salvar enquadramento…",SaveSceneBookmark),
            ("Importar da Unity…",ImportTextScene),
            ("Volumes e pós-processamento…",OpenVolumes),
            ("Propriedades da cena",()=>{inspectLocked=false;PickEntity("");showInspector=true;LayoutEditor();}),
            ("Ver todas no Projeto",()=>ShowFolder("scenes"))
        };
        foreach (var part in project.Objects("scenes"))
        {
            string prefix = part == scene ? "✓   " : "      ";
            if (part.S("id") == project.S("start")) prefix += "★   ";
            items.Add((prefix + part.S("name") + "   ·   " + part.S("mode"), () => SelectScene(part.S("id"))));
        }
        MenuAt(items);
    }
    void NewSceneMenu() => MenuAt([("Cena 2D",()=>BlankScene("flat")),("Cena 3D",()=>BlankScene("space")),
        ("Duplicar cena atual",()=>DuplicateScene(scene))]);
    void BlankScene(string key)
    {
        var data = Read(Library(key + ".somnium"));
        var name = Ask(this, "Nome da cena", NextSceneName(data.S("name")));
        if (!string.IsNullOrWhiteSpace(name)) AddScene(data.Objects("scenes").First(), name);
    }
    void SceneActions(JsonObject part)
    {
        string id = part.S("id");
        var items = new List<(string, Action)>{
            ("Abrir cena",()=>SelectScene(id)),
            (UsageMenuLabel,()=>ShowSceneUses("scenes",id)),
            ("Renomear…",()=>{string? name=Ask(this,"Nome da cena",part.S("name"));
                if(!string.IsNullOrWhiteSpace(name))SetText(part,"name",name);}),
            ("Duplicar cena",()=>DuplicateScene(part))
        };
        if (project.S("start") != id) items.Add(("Definir como inicial", () => Change(() => project["start"] = id)));
        int at = part.GetElementIndex();
        if (at > 0) items.Add(("Mover para cima", () => MoveScene(part, -1)));
        if (at < project.A("scenes").Count - 1) items.Add(("Mover para baixo", () => MoveScene(part, 1)));
        items.Add(("Excluir cena…", () => DeleteScene(part, true)));
        MenuAt(items);
    }
    string NextSceneName(string name)
    {
        string stem = name[..Math.Min(240, name.Length)];
        var names = project.Objects("scenes").Select(s => s.S("name")).ToHashSet(StringComparer.OrdinalIgnoreCase);
        string result = stem;
        for (int n = 1; names.Contains(result); n++) result = $"{stem} ({n})";
        return result;
    }
    void DuplicateScene(JsonObject source) => AddScene(source, NextSceneName(source.S("name")));
    void AddScene(JsonObject source, string name)
    {
        if (!CanEdit) return;
        var parts = project.A("scenes");
        if (parts.Count >= 200) { Log("O projeto atingiu o limite de 200 cenas.", true); return; }
        name = name.Trim();
        if (name.Length is < 1 or > 256) { Log("Use de 1 a 256 caracteres no nome da cena.", true); return; }
        // IDs de objetos são locais à cena. Preservá-los mantém o grafo, os prefabs e os campos C# íntegros.
        var part = source.DeepClone().AsObject();
        string id = Id(); part["id"] = id; part["name"] = name;
        foreach (var rule in part.Objects("entities").SelectMany(GameplayActions))
            if (rule.S("action") == "scene" && rule.S("target") == source.S("id")) rule["target"] = id;
        int at = source.Parent == parts ? source.GetElementIndex() + 1 : parts.Count;
        Remember(); parts.Insert(at, part); SelectScene(id, "");
        selectedAsset = id;
        Log($"Cena {name} adicionada ao projeto.");
    }
    void MoveScene(JsonObject part, int delta)
    {
        if (part.Parent != project["scenes"]) return;
        var parts = project.A("scenes");
        int from = part.GetElementIndex(), to = Math.Clamp(from + delta, 0, parts.Count - 1);
        if (from != to) Change(() => { parts.RemoveAt(from); parts.Insert(to, part); });
    }
    string? SceneDependency(JsonObject part)
    {
        if (project.A("scenes").Count < 2) return "O projeto precisa de ao menos uma cena.";
        if (part.S("id") == project.S("start")) return "Defina outra cena como inicial antes de excluir esta.";
        foreach (var owner in project.Objects("scenes"))
            if (owner.Objects("additive").Any(a => a.S("scene") == part.S("id")))
                return "A cena participa da composição de " + owner.S("name") + ". Remova o vínculo primeiro.";
        foreach (var other in project.Objects("scenes").Concat(project.Objects("prefabs")).Where(s => s != part))
            foreach (var obj in other.Objects("entities"))
                if (GameplayActions(obj).Any(r => r.S("action") == "scene" && r.S("target") == part.S("id")))
                    return "A cena é destino de uma regra em " + other.S("name") + " / " + obj.S("name") + ".";
        return null;
    }
    void DeleteScene(JsonObject part, bool confirm)
    {
        if (!CanEdit || part.Parent != project["scenes"]) return;
        if (SceneDependency(part) is string why) { Log(why, true); return; }
        if (confirm && MessageBox.Show(this, "Excluir a cena " + part.S("name") + " e seus objetos? Verifique também chamadas pelo nome nos scripts.",
            "Excluir cena", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        Remember();
        project.A("scenes").Remove(part);
        selectedAsset = "";
        if (scene == part) SelectScene(project.S("start")); else RefreshEditor();
        Log("Cena removida. Use Ctrl+Z para desfazer.");
    }
}
