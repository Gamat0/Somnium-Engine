// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal static partial class AuthoringChecks
{
    static async Task CheckScenePhysicsData(string runtime, JsonObject project)
    {
        var initial = First(project);
        bool flat = initial.S("mode") == "2D";
        Near(initial.N("gravity"), -9.81, "Gravidade da cena em branco");
        Verify(flat ? initial.N(PhysicsScene.Speed) == 100 : !initial.ContainsKey(PhysicsScene.Speed),
            "Apenas cenas 2D em branco iniciam com o limite de translação");
        var original = Copy(initial);
        original.Remove(PhysicsScene.Speed);
        original["gravity"] = -22;
        if (flat) original["deferredMoves2D"] = true;
        var entity = Entity(original, "Queda lateral");
        entity["position"] = new JsonArray(0, 0, 0);
        var collider = Default("collider");
        collider["type"] = "dynamic";
        collider["gravity"] = 1;
        collider["drag"] = 0;
        entity["collider"] = collider;
        string id = entity.S("id");
        var model = new PhysicsModel(original, Catalog, id);
        var scene = model.Scene;
        Reject(() => model.Set(scene, "gravityX", "30"), "aceleração em texto");
        Reject(() => model.Set(scene, "gravityX", double.NaN), "aceleração indefinida");
        Reject(() => model.Set(scene, "gravity", -1000001), "aceleração excessiva");
        Reject(() => model.Set(model.Collider!, "gravityX", 1), "eixo de cena no corpo");
        if (flat)
        {
            Reject(() => model.Set(scene, "gravityZ", 1), "aceleração Z em 2D");
            foreach (var invalid in new[] { 0, -.5, .000099, 3.5e38, double.PositiveInfinity })
                Reject(() => model.Set(scene, PhysicsScene.Speed, invalid), "limite de translação fora do intervalo");
        }
        else Reject(() => model.Set(scene, PhysicsScene.Speed, 20), "limite 2D na cena 3D");
        Verify(!model.Modified && !model.CanUndo && !scene.ContainsKey(PhysicsScene.Speed),
            "Abrir e validar não migra uma cena antiga");
        model.Set(scene, "gravityX", 40, true);
        model.Set(scene, "gravityX", 60, true);
        model.Set(scene, "gravity", 0, true);
        model.History(false);
        Verify(scene.N("gravityX") == 60 && scene.N("gravity") == -22, "Histórico independente por eixo");
        model.History(false);
        Verify(!model.Modified && !scene.ContainsKey("gravityX"), "Desfazer devolve o eixo ausente");
        model.History(true);
        model.History(true);
        if (flat)
        {
            model.LimitTranslation(true);
            Near(scene.N(PhysicsScene.Speed), 100, "Limite sugerido ao ativar");
            model.Set(scene, PhysicsScene.Speed, .0001);
            model.Set(scene, PhysicsScene.Speed, (double)float.MaxValue);
            model.Set(scene, PhysicsScene.Speed, 2);
            model.LimitTranslation(false);
            Verify(!scene.ContainsKey(PhysicsScene.Speed), "Desativar remove o limite");
            model.History(false);
            Near(scene.N(PhysicsScene.Speed), 2, "Desfazer sem perder o limite anterior");
            model.History(true);
            Verify(!scene.ContainsKey(PhysicsScene.Speed), "Refazer a remoção não grava zero");
            model.LimitTranslation(true);
            Near(scene.N(PhysicsScene.Speed), 2, "Religar recupera o limite anterior");
            model.Set(scene, PhysicsScene.Speed, .25);
        }
        else model.Set(scene, "gravityZ", 30);
        var payload = First(PhysicsPreview.Payload(project, scene, id));
        foreach (var key in PhysicsScene.Fields)
            Verify(JsonNode.DeepEquals(payload[key], scene[key]), "Campo na prévia de física " + key);
        var draft = Copy(project);
        draft.A("scenes")[0] = scene.DeepClone();
        using var session = new NativeSession(runtime) { Muted = true };
        string file = $"Physics-{initial.S("mode")}-{Id()}.somnium";
        File.WriteAllText(file, draft.ToJsonString());
        var reopened = First(await session.ValidateAsync(Read(file)));
        foreach (var key in PhysicsScene.Fields)
            Verify(JsonNode.DeepEquals(reopened[key], scene[key]), "Reabrir e validar " + key);
        Verify(!flat || reopened.B("deferredMoves2D"), "Preservar o modo de movimento da cena");
        using var preview = new PhysicsPreview(reopened, id, runtime);
        await preview.StartAsync(draft);
        await preview.StepAsync(60);
        var position = SceneData.Vec(Get(preview.Scene, id)["position"]);
        // Com aceleração X de 60, os passos 1 a 14 somam 1,75 m. Os 46 restantes ficam em 0,25 m cada.
        Near(position.X, flat ? 13.25 : 30.5, "Deslocamento lateral e limite por passo", .001);
        Near(position.Z, flat ? 0 : 15.25, "Gravidade Z apenas em 3D", .001);
        Near(position.Y, 0, "Sem aceleração vertical");
        if (flat)
        {
            model.LimitTranslation(false);
            draft.A("scenes")[0] = scene.DeepClone();
            File.WriteAllText(file, draft.ToJsonString());
            var unlimited = First(await session.ValidateAsync(Read(file)));
            Verify(!unlimited.ContainsKey(PhysicsScene.Speed), "Reabrir sem limite não cria um valor padrão");
            using var free = new PhysicsPreview(unlimited, id, runtime);
            await free.StartAsync(draft);
            await free.StepAsync(60);
            Near(SceneData.Vec(Get(free.Scene, id)["position"]).X, 30.5, "Movimento por passo sem limite explícito", .001);
            var legacy = Copy(unlimited);
            legacy.Remove("deferredMoves2D");
            var oldPayload = First(PhysicsPreview.Payload(draft, legacy, id));
            Verify(!oldPayload.ContainsKey("deferredMoves2D") && !oldPayload.ContainsKey(PhysicsScene.Speed),
                "A prévia conserva a integração de documentos antigos sem marcador");
            var batch = new JsonObject { ["scenes"] = new JsonArray(legacy.S("id")) };
            draft["unityImports"] = new JsonArray(batch);
            var simulated = PhysicsPreview.Payload(draft, legacy, id);
            Verify(First(simulated).B("deferredMoves2D") && simulated["unityImports"] == null &&
                !legacy.ContainsKey("deferredMoves2D") && !First(simulated).ContainsKey(PhysicsScene.Speed),
                "O lote só identifica o modo do passo no envio temporário da prévia");
        }
        while (model.CanUndo) model.History(false);
        Verify(!model.Modified && JsonNode.DeepEquals(original, scene), "Restaurar todos os campos opcionais");
        Console.WriteLine($"OK física de cena {initial.S("mode")}, histórico, validação e prévia em 60 passos {position}");
    }

    static void CheckScenePhysicsWindow(JsonObject project)
    {
        var scene = First(project);
        var entity = Entity(scene, "Controle do corpo");
        var body = Default("collider");
        body["type"] = "dynamic";
        body["gravity"] = .75;
        entity["collider"] = body;
        using var editor = new PhysicsEditor(project, scene, Catalog, entity.S("id"), null, true);
        T Field<T>(string key) where T : Control => editor.Controls.Find(key, true).OfType<T>().Single();
        var model = editor.Model;
        Field<NumericUpDown>("gravityX").Value = 1.25m;
        Field<NumericUpDown>("gravity").Value = -3.5m;
        Verify(model.Scene.N("gravityX") == 1.25 && model.Scene.N("gravity") == -3.5 &&
            model.Collider.N("gravity") == .75, "Aceleração da cena separada do fator do corpo");
        Verify((editor.Controls.Find("gravityZ", true).Length == 0) == model.Flat, "Gravidade Z exclusiva de 3D");
        if (model.Flat)
        {
            Field<TextBox>(PhysicsScene.Speed).Text = "3,125";
            Field<CheckBox>("limitTranslation").Checked = false;
            Verify(!model.Scene.ContainsKey(PhysicsScene.Speed), "Janela de Física desativa o limite");
            Field<CheckBox>("limitTranslation").Checked = true;
            Near(model.Scene.N(PhysicsScene.Speed), 3.125, "Janela de Física conserva o último limite");
        }
        else
        {
            Field<NumericUpDown>("gravityZ").Value = 7.5m;
            Verify(model.Scene.N("gravityZ") == 7.5 && editor.Controls.Find("limitTranslation", true).Length == 0,
                "Edição do eixo Z sem controle de translação em 3D");
        }
        Verify(scene.N("gravity") == -9.81 && !scene.ContainsKey("gravityX"), "Cancelar mantém o documento aberto");
        editor.CheckSceneHistory();
    }
}

internal sealed partial class PhysicsEditor
{
    internal void CheckSceneHistory()
    {
        History(false);
        AuthoringChecks.Verify(Model.Flat
            ? !((CheckBox)inspector.Controls["limitTranslation"]!).Checked && inspector.Controls[PhysicsScene.Speed] == null
            : ((NumericUpDown)inspector.Controls["gravityZ"]!).Value == 0, "Desfazer atualiza os controles da cena");
        History(true);
        AuthoringChecks.Verify(Model.Flat
            ? ((CheckBox)inspector.Controls["limitTranslation"]!).Checked && inspector.Controls[PhysicsScene.Speed] != null
            : ((NumericUpDown)inspector.Controls["gravityZ"]!).Value == 7.5m, "Refazer atualiza os controles da cena");
    }
}
