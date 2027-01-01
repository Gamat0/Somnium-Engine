// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal static partial class AuthoringChecks
{
    static (Dictionary<string, JsonObject> Types, JsonObject Native) PrefabEventMetadata(PrefabStageModel stage)
    {
        string script = stage.Nodes.Single(o => o.S("name") == "Lanterna").Objects("components").Single().S("script");
        JsonObject type = JsonNode.Parse("""
            {"name":"Farol","events":[{"name":"changed","parameters":["float"],"aliases":["powerChanged"],"tooltip":"Luz"}],
             "methods":[{"name":"Apontar","parameters":["GameObject"]},{"name":"Avisar","parameters":["string"]},
                        {"name":"Incompativel","parameters":["float","int"]}]}
            """)!.AsObject();
        JsonObject native = JsonNode.Parse("""
            {"$GameObject":[{"name":"SetActive","parameters":["bool"]}],"$Light":[{"name":"set_intensity","parameters":["float"]}]}
            """)!.AsObject();
        return (new() { [script] = type }, native);
    }

    static async Task CheckPrefabEventOverrides(string root, JsonObject project, string file, string holder, string lamp)
    {
        var stage = NewStage(project);
        stage.Select(holder);
        static JsonObject Component(JsonObject owner) => owner.Objects("components").Single();
        static JsonObject Link(JsonObject owner) => Component(owner)["events"]!["changed"]![0]!.AsObject();
        stage.Edit(owner => Component(owner)["events"] = new JsonObject
        {
            ["changed"] = new JsonArray(new JsonObject
            {
                ["target"] = holder, ["component"] = Component(owner).S("id"), ["method"] = "Apontar",
                ["argument"] = lamp, ["state"] = "RuntimeOnly", ["mode"] = "GameObject"
            })
        });
        foreach (string key in new[] { "target", "argument" })
        {
            stage.Edit(owner => Link(owner)[key] = "external");
            Reject(() => stage.Document(), "evento com referência fora do prefab");
            stage.History(false);
        }
        stage.Duplicate();
        var copy = Link(stage.Current);
        Verify(copy.S("target") == stage.Selected && copy.S("component") == Component(stage.Current).S("id") &&
            copy.S("argument") != lamp && stage.Find(copy.S("argument")).S("parent") == stage.Selected,
            "Remapear o componente e o argumento ao duplicar um ramo do prefab");
        stage.History(false);
        var saved = Session(project);
        saved.Project.Item("prefabs", file)!.ReplaceWith(stage.Document());
        saved.Restore(file);
        var local = saved.Scene.Objects("entities").First(o => o["prefabLink"].S("source") == holder);
        var target = Link(local);
        string instance = local["prefabLink"].S("root"), id = local.S("id");
        Verify(target.S("target") == id && target.S("component") == Component(local).S("id") &&
            Get(saved.Scene, target.S("argument")).S("parent") == id, "O ouvinte aponta para a própria instância");
        target["state"] = "Off";
        var revised = NewStage(saved.Project);
        revised.Select(holder);
        revised.Edit(owner => Link(owner)["state"] = "EditorAndRuntime");
        saved.Project.Item("prefabs", file)!.ReplaceWith(revised.Document());
        File.WriteAllText("PrefabEventOverrides.somnium", saved.Project.ToJsonString());
        using var runtime = new NativeSession(Path.Combine(root, "Runtime")) { Muted = true };
        var reopened = Session(await runtime.ValidateAsync(Read("PrefabEventOverrides.somnium")));
        Verify(Link(Get(reopened.Scene, id)).S("state") == "Off" &&
            Link(reopened.Project.Item("prefabs", file)!.Item("entities", holder)!).S("state") == "EditorAndRuntime",
            "Salvar e reabrir o prefab preserva a substituição local de estado");
        reopened.Restore(file, instance);
        Verify(Link(Get(reopened.Scene, id)).S("state") == "EditorAndRuntime" &&
            reopened.Differences.Any(d => d.Id == id), "Restaurar uma instância recupera o evento do prefab");
    }
}

internal sealed partial class PrefabStageEditor
{
    void CheckPrefabEventControls(string component, string holder, string lamp)
    {
        string field = "event." + component + ".changed";
        T InputAt<T>(string suffix) where T : Control =>
            right.Controls[field + suffix] as T ?? throw new Exception("Controle ausente no evento " + suffix + " " + error);
        void Click(string suffix) => InputAt<Button>(suffix).PerformClick();
        void ChooseId(string key, string id)
        {
            var box = InputAt<AuthoringChoice>(key);
            box.SelectedItem = box.Items.Cast<Option>().Single(o => o.Id == id);
        }
        void ChooseMethod(int index, string name)
        {
            var box = InputAt<AuthoringChoice>($".{index}.method");
            AuthoringChecks.Verify(!box.Items.Cast<Option>().Any(o => o.Title.Contains("Incompativel")), "Filtrar métodos incompatíveis");
            box.SelectedItem = box.Items.Cast<Option>().Single(o => o.Title.Contains(name));
        }
        JsonArray Calls() => Current.Objects("components").Single()["events"]!["changed"]!.AsArray();
        Click(".add");
        AuthoringChecks.Verify(InputAt<AuthoringChoice>(".0.target").Items.Count == Stage.Nodes.Count() + 1,
            "O seletor lista apenas os objetos do prefab");
        ChooseId(".0.target", lamp);
        ChooseMethod(0, "Dinâmico");
        AuthoringChecks.Verify(Calls()[0].S("mode") == "dynamic" && Calls()[0].S("component") == "$Light" &&
            Calls()[0].S("method") == "set_intensity" && Calls()[0]!["argument"] == null, "Vínculo dinâmico da luz");
        ChooseMethod(0, "intensity (float)");
        InputAt<TextBox>(".0.argument").Text = "2,5";
        AuthoringChecks.Near(Calls()[0].N("argument"), 2.5, "Valor fixo do evento");
        ChooseId(".0.state", "Off");
        Click(".add");
        ChooseId(".1.target", holder);
        ChooseMethod(1, "Apontar");
        ChooseId(".1.argument", lamp);
        Click(".1.up");
        AuthoringChecks.Verify(Calls()[0].S("component") == component && Calls()[0].S("argument") == lamp &&
            Calls()[1].S("state") == "Off", "Reordenar preserva argumento e estado");
        Click(".1.remove");
        AuthoringChecks.Verify(Calls().Count == 1, "Remover somente o vínculo escolhido");
        History(false);
        AuthoringChecks.Verify(Calls().Count == 2 && Calls()[1].N("argument") == 2.5, "Desfazer a remoção do ouvinte");
        History(true);
        AuthoringChecks.Verify(Calls().Count == 1, "Refazer a remoção do ouvinte");
        History(false);
        var control = InputAt<Button>("");
        right.ScrollControlIntoView(InputAt<TextBox>(".1.argument"));
        AuthoringChecks.Verify(error == null && control.Visible, "Eventos do prefab sem erro de edição");
    }
}
