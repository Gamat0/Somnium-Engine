// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal static partial class AuthoringChecks
{
    static JsonObject Beacon(JsonObject scene)
    {
        var root = Entity(scene, "Farol da costa");
        root.Remove("mesh");
        root["collider"] = Default("collider");
        root["collider"]!["offset"] = new JsonArray(0, 1.45, 0);
        root["collider"]!["size"] = new JsonArray(1.3, 2.9, 1.3);
        string stem = root.S("id");
        const string ivory = "#E9DFCB", red = "#B94734", slate = "#30445B";
        JsonObject Piece(string name, string kind, string color, Vector3 p, Vector3 size, string? parent = null)
        {
            var obj = Entity(scene, name, parent ?? stem);
            obj["mesh"]!["shape"] = kind;
            obj["mesh"]!["color"] = color;
            obj["position"] = PrefabStageModel.Vec(p);
            obj["scale"] = PrefabStageModel.Vec(size);
            return obj;
        }
        Piece("Base", "cylinder", slate, new(0, .11f, 0), new(2.25f, .22f, 2.25f));
        Piece("Pedra", "cylinder", "#838B8A", new(0, .28f, 0), new(1.92f, .22f, 1.92f));
        for (int i = 0; i < 5; ++i)
        {
            float width = 1.45f - .09f * i;
            Piece("Torre " + (i + 1), "cylinder", i % 2 == 0 ? ivory : red, new(0, .62f + i * .46f, 0), new(width, .47f, width));
        }
        Piece("Porta", "box", slate, new(0, .75f, .7f), new(.38f, .77f, .1f));
        Piece("Janela", "box", slate, new(0, 1.99f, .59f), new(.19f, .29f, .09f));
        Piece("Sacada", "cylinder", slate, new(0, 2.72f, 0), new(1.66f, .13f, 1.66f));
        var gallery = Entity(scene, "Lanterna", stem); gallery.Remove("mesh");
        gallery["position"] = new JsonArray(0, 2.8, 0);
        string parent = gallery.S("id");
        for (int i = 0; i < 6; i++)
        {
            float a = MathF.Tau * i / 6;
            Piece("Coluna " + (i + 1), "cylinder", slate, new(.48f * MathF.Cos(a), .38f, .48f * MathF.Sin(a)), new(.065f, .76f, .065f), parent);
        }
        var lamp = Piece("Lâmpada", "sphere", "#FFCB68", new(0, .39f, 0), new(.58f, .7f, .58f), parent);
        lamp["mesh"]!["emission"] = "#CF6521";
        lamp["light"] = Default("light");
        lamp["light"]!["power"] = 2.4;
        lamp["light"]!["color"] = "#FFB460";
        Piece("Cobertura", "cone", red, new(0, .99f, 0), new(1.47f, .52f, 1.47f), parent);
        Piece("Mastro", "cylinder", slate, new(0, 1.3f, 0), new(.068f, .4f, .068f), parent);
        var evt = new LogicBlock("start", "event", 0, 0, "action");
        var touch = new LogicBlock("action", "action", 241, 0) { Rule = new("start", "", "toggle", lamp.S("id"), "", false) };
        gallery["logic"] = new LogicGraph(true, [evt, touch]).Write();
        gallery["rules"] = new JsonArray(new RuleEntry("key", "jump", "enable", stem, "", false).Write());
        return root;
    }
    static IEnumerable<ScriptField> BeaconFields(JsonObject component)
    {
        ScriptField Spec(string name, string kind, JsonNode? start = null, double? low = null, double? high = null) =>
            ScriptField.From(new JsonObject { ["name"] = name, ["kind"] = kind, ["initial"] = start, ["min"] = low, ["max"] = high }, component);
        yield return Spec("go", "GameObject");
        yield return Spec("label", "string");
        yield return Spec("intensidade", "float", .4, 0, 1);
        yield return Spec("direcao", "Vector3", new JsonArray(0, 1, 0));
        yield return Spec("ligado", "bool", true);
        yield return Spec("cor", "Color", "#ff77aa89");
    }
    static PrefabStageModel NewStage(JsonObject p) => new(Session(p),
        p.Objects("prefabs").Single(o => o.S("name") == "Farol da costa").S("id"), Catalog, BeaconFields);
    public static async Task<JsonObject> CheckPrefabStageData(string root, JsonObject p)
    {
        var main = First(p);
        var beacon = Beacon(main);
        var plan = Session(p);
        string fileId = plan.Capture(beacon.S("id"), "Farol da costa");
        string cloneId = plan.Insert(fileId);
        Get(plan.Scene, cloneId)["position"] = new JsonArray(-4, 0, 2);
        var source = plan.Project;
        source["layerNames"] = new JsonArray(Enumerable.Range(0, 16).Select(i => (JsonNode)("Vista " + i)).ToArray());
        var material = Default("mesh");
        foreach (var key in new[] { "shape", "cast", "text", "frames", "fps", "clip" }) material.Remove(key);
        material["id"] = Id(); material["name"] = "Vermelho de teste"; material["color"] = "#EC4A54";
        material["normalScale"] = .7;
        source.A("materials").Add(material);
        var prototype = source.Item("prefabs", fileId)!;
        JsonObject Part(string name) => prototype.Objects("entities").Single(o => o.S("name") == name);
        var lamp = Part("Lâmpada");
        var holder = Part("Lanterna");
        string light = lamp.S("id"), group = holder.S("id");
        string script = Id();
        source.A("scripts").Add(new JsonObject { ["id"] = script, ["name"] = "Farol.cs", ["code"] = "// Apenas metadados de referência." });
        holder["components"] = new JsonArray(new JsonObject
        {
            ["id"] = Id(),
            ["script"] = script,
            ["enabled"] = true,
            ["values"] = new JsonObject { ["go"] = light, ["label"] = light }
        });
        string initial = source.ToJsonString();
        await CheckPrefabEventOverrides(root, source, fileId, group, light);
        var stage = NewStage(source);
        Verify(stage.LayerName(5) == "Vista 5" && PrefabStageModel.Layer(stage.Current) == 0, "Camadas nomeadas");
        Reject(() => stage.SetLayer(16), "camada de renderização fora da faixa");
        Reject(() => stage.SetCameraMask(1), "máscara em objeto sem câmera");
        Verify(stage.InstanceCount == 2 && !stage.Modified && stage.IsRoot, "Inicialização da cópia de prefab");
        Reject(stage.Remove, "exclusão da raiz");
        Reject(stage.Duplicate, "duplicação da raiz");
        stage.Select(light);
        Reject(stage.Remove, "exclusão de uma referência interna");
        Reject(() => stage.SetComponent("collider", Default("collider")), "corpo físico em filho do prefab");
        Verify(!stage.Modified && stage.Selected == light, "Operação inválida alterou o prefab");
        stage.BindMaterial(material.S("id"));
        Verify(stage.Current["mesh"].S("color") == "#EC4A54" && stage.Current["mesh"].N("normalScale") == .7, "Vincular uma superfície do projeto");
        stage.BindMaterial("");
        Verify(stage.Current["mesh"]!["material"] == null && stage.Current["mesh"].N("normalScale") == .7, "Desvincular e preservar a superfície");
        stage.History(false); stage.History(false);
        Verify(!stage.Modified, "Desfazer vínculo de material no prefab");
        stage.Select(group);
        var comp = stage.Current.Objects("components").Single();
        string compId = comp.S("id");
        var fieldsByName = stage.Fields(comp).ToDictionary(f => f.Name);
        Reject(() => stage.Edit(o => stage.WriteField(o, compId, fieldsByName["go"], "ausente")), "Campo de script com referência externa");
        stage.Edit(o => stage.WriteField(o, compId, fieldsByName["intensidade"], 12));
        stage.Edit(o => stage.WriteField(o, compId, fieldsByName["cor"], "#123456"));
        var values = stage.Current.Objects("components").Single()["values"];
        Verify(values.N("intensidade") == 1 && values.S("cor") == "#12345689", "Faixa e alfa dos campos de script");
        stage.History(false); stage.History(false);
        Reject(() => stage.Reparent(light, true), "ciclo na edição isolada");
        stage.Duplicate();
        var copy = stage.Current;
        string newLamp = stage.Nodes.Single(o => o.S("name") == "Lâmpada" && o.S("parent") == stage.Selected).S("id");
        var fields = copy.Objects("components").Single()["values"];
        Verify(newLamp != light && fields.S("go") == newLamp && fields.S("label") == light, "Cópia de referência C# sem trocar o valor de texto");
        Verify(copy["logic"].Objects("nodes").Last().S("target") == newLamp, "Vínculo de lógica da ramificação");
        Verify(copy.Objects("rules").Single().S("target") == stage.RootId, "Destino de regra fora da ramificação");
        stage.History(false);
        Verify(!stage.Modified && stage.Selected == group, "Desfazer duplicação da ramificação");
        stage.History(true);
        stage.Remove();
        Verify(!stage.Modified && stage.IsRoot, "Remover cópia não usada");
        var infoLess = new PrefabStageModel(new PrefabOperations(source, First(source).S("id"), (_, _) => null), fileId, Catalog);
        infoLess.Select(group);
        Reject(infoLess.Duplicate, "duplicação de vínculo sem metadados");
        stage.Add("");
        string pivot = stage.Selected;
        stage.SetTransform("rotation", new Vector3(23, 47, 3));
        stage.SetTransform("scale", new Vector3(2, 2, 2));
        stage.Select(group);
        var first = stage.WorldMatrix(stage.Find(light));
        stage.Reparent(pivot, true);
        foreach (var corner in new[] { Vector3.Zero, Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ })
            Near(Vector3.Distance(Vector3.Transform(corner, first), Vector3.Transform(corner, stage.WorldMatrix(stage.Find(light)))),
                0, "Preservar pose global ao mudar o pai", .001);
        stage.Reparent(stage.RootId, false);
        Verify(Vector3.Distance(first.Translation, stage.WorldMatrix(stage.Find(light)).Translation) > .01, "Preservar pose local");
        stage.Select(pivot);
        stage.SetTransform("scale", new Vector3(1, 0, 1));
        stage.Select(group);
        Reject(() => stage.Reparent(pivot, true), "matriz do pai com escala nula");
        while (stage.CanUndo) stage.History(false);
        Verify(!stage.Modified, "Desfazer todas as mudanças no modo isolado");
        stage.Select(Part("Janela").S("id"));
        int order = stage.SiblingIndex(out _);
        stage.MoveSibling(-1);
        Verify(stage.SiblingIndex(out _) == order - 1, "Reordenação entre irmãos");
        stage.Edit(o => o["name"] = "Janela azul", "name");
        stage.Edit(o => o["name"] = "Janela alta", "name");
        stage.History(false);
        Verify(stage.Current.S("name") == "Janela", "Agrupar edição de texto no histórico");
        stage.History(true);
        stage.SetTransform("position", new(.15f, 2, .58f));
        stage.Add("sphere");
        stage.SetTransform("scale", new(.3f, .3f, .3f));
        stage.Edit(n => n["name"] = "Detalhe");
        string runtime = Path.Combine(root, "Runtime");
        var result = await stage.ValidateAsync(runtime);
        stage.Edit(node => node["mesh"]!["opacity"] = 5);
        bool refused = false;
        try { await stage.ValidateAsync(runtime); }
        catch (InvalidDataException) { refused = true; }
        Verify(refused && stage.Project.ToJsonString() == initial, "Validação inválida deixou resíduos na cópia");
        stage.History(false);
        Verify(stage.Project.ToJsonString() == initial && source.ToJsonString() == initial, "O modo de prefab alterou o documento ou a cena original");
        Verify(result.S("id") == fileId && result.Objects("entities").First().S("id") == stage.RootId && result["camera"] == null, "Identidade e metadados da definição");
        var candidate = Copy(source);
        candidate.Item("prefabs", fileId)!.ReplaceWith(result);
        Verify(JsonNode.DeepEquals(candidate["scenes"], source["scenes"]), "Aplicar alterou uma instância sem autorização");
        File.WriteAllText("PrefabStage.somnium", candidate.ToJsonString());
        using var game = new NativeSession(runtime) { Muted = true };
        var restored = await game.ValidateAsync(Read("PrefabStage.somnium"));
        var updated = Session(restored);
        updated.Restore(fileId);
        Verify(updated.Instances == 2 && updated.Scene.Objects("entities").Count(o => o.S("name") == "Detalhe") == 2,
            "Sincronizar as instâncias por comando separado");
        Near(SceneData.Vec(Get(updated.Scene, cloneId)["position"]).X, -4, "Posição local da segunda instância");
        Verify(updated.Scene.Objects("entities").Count(o => o.S("name") == "Janela alta") == 2, "Mesmo ID ao propagar o nome do filho");
        var sandbox = stage.PreviewProject(new JsonObject
        {
            ["position"] = new JsonArray(0, 2, 10),
            ["rotation"] = new JsonArray(0, 0, 0),
            ["camera"] = Default("camera")
        });
        var testScene = First(sandbox);
        Verify(testScene.A("entities").Count == stage.Scene.A("entities").Count + 1 && testScene.Item("entities", cloneId) == null, "Cena provisória contém objetos de fora");
        var graph = new LogicModel(sandbox, stage.Scene, stage.Find(group));
        using var trial = new LogicPreview(graph, "start", runtime);
        await trial.Begin(graph, new Dictionary<string, double>(), 0);
        await trial.Fire();
        Verify(!Get(trial.Scene, light).B("active") && stage.Find(light).B("active"), "Prévia de lógica dentro de prefab alterou o modelo");
        Console.WriteLine("OK isolamento de prefab, referências C#, regras e lógica, pose, bloqueios, histórico, validação e reabertura");
        Console.WriteLine("OK propagação explícita em duas instâncias e execução de lógica na cena provisória sem scripts");
        return source;
    }

    public static void CheckPrefabStageWindow(string root, JsonObject project)
    {
        string original = project.ToJsonString();
        foreach (bool cancel in new[] { true, false })
        {
            var stage = NewStage(project);
            var metadata = PrefabEventMetadata(stage);
            using var editor = new PrefabStageEditor(stage, true, Path.Combine(root, "Runtime"), metadata.Types, metadata.Native)
            {
                StartPosition = FormStartPosition.Manual,
                Location = new Point(-16000, -16000)
            };
            Exception? error = null;
            editor.Shown += (_, _) => editor.BeginInvoke(new Action(async () =>
            {
                try { await editor.CheckWindow(cancel); }
                catch (Exception ex) { error = ex; }
                finally { editor.Close(); }
            }));
            Application.Run(editor);
            if (error != null) throw error;
            Verify(original == project.ToJsonString(), "A janela de prefab modificou o projeto original");
            Verify(cancel ? editor.Result == null : editor.Result != null, "Resultado de Aplicar e Cancelar");
        }
        Console.WriteLine("OK modo de prefab WinForms, busca, edição de componentes, arraste 3D, cancelar e aplicar em Direct3D 12 com WARP");
    }
}

internal sealed partial class PrefabStageEditor
{
    public async Task CheckWindow(bool shouldCancel)
    {
        timer.Stop();
        if (renderer == null || renderError != null) throw new Exception(renderError ?? "Renderização ausente.");
        void Test(bool ok, string label) => AuthoringChecks.Verify(ok, label + "   " + error + "   " + renderError);
        void CaptureFrame(string name)
        {
            Render();
            using var frame = renderer.Capture();
            using var full = new Bitmap(Width, Height);
            DrawToBitmap(full, new Rectangle(Point.Empty, Size));
            using var canvas = Graphics.FromImage(full);
            var r = RectangleToScreen(ClientRectangle);
            canvas.DrawImageUnscaled(frame, view.Left + r.Left - Left, view.Top + r.Top - Top);
            full.Save(name, ImageFormat.Png);
            Console.WriteLine(Path.GetFullPath(name));
        }
        string lampId = Stage.Nodes.Single(o => o.S("name") == "Lâmpada").S("id");
        search.Text = "Lâmpada";
        Test(rows.Count == 3 && rows.ContainsKey(lampId), "Busca com os ancestrais da lâmpada");
        hierarchy.SelectedNode = rows[lampId];
        search.Clear();
        Test(Stage.Selected == lampId, "Seleção na árvore");
        var field = (NumericUpDown)right.Controls["position.0"]!;
        field.Value = .25m;
        Test(Stage.Modified && apply.Enabled, "Editar transformação");
        if (shouldCancel)
        {
            cancel.PerformClick();
            Test(DialogResult == DialogResult.Cancel, "Cancelar edição");
            return;
        }
        History(false);
        Test(!Stage.Modified, "Desfazer no modo isolado");
        Frame(false);
        Render();
        Test(handles.Count > 0 && pivot != null, "Alças no centro do objeto");
        var point = Point.Round(pivot!.Value);
        var before = SceneData.Vec(Current["position"]);
        var movement = new Point(point.X + 29, point.Y + 22);
        BeginGesture(new MouseEventArgs(MouseButtons.Left, 1, point.X, point.Y, 0));
        MoveGesture(movement);
        Test(gesture == Gesture.Transform, "Iniciar movimento na alça");
        CancelGesture();
        Test(before == SceneData.Vec(Current["position"]) && !Stage.Modified, "Cancelar arraste");
        BeginGesture(new MouseEventArgs(MouseButtons.Left, 1, point.X, point.Y, 0));
        EndGesture(movement);
        Test(Stage.Modified && SceneData.Vec(Current["position"]) != before, "Aplicar o arraste em 3D");
        History(false);
        Test(!Stage.Modified && before == SceneData.Vec(Current["position"]), "Desfazer arraste como operação única");
        var layer = (ComboBox)right.Controls["renderLayer"]!;
        Test(layer.Items.Count == 16 && layer.Items[5]!.ToString()!.Contains("Vista 5"), "Listar camadas do projeto");
        layer.SelectedIndex = 5;
        Test(PrefabStageModel.Layer(Current) == 5, "Atribuir camada no objeto do prefab");
        Run(() => Stage.SetComponent("camera", Stage.Default("camera")));
        SetPage(1);
        ((Button)right.Controls["camera.layers"]!).PerformClick();
        ((Button)right.Controls["camera.none"]!).PerformClick();
        ((CheckBox)right.Controls["camera.preview"]!).Checked = true;
        Render();
        int allHidden = renderer.TriangleCount;
        Test(Stage.CameraMask == 0 && renderer.RenderMask == 0, "Ocultar todas as camadas só na prévia");
        ((CheckBox)right.Controls["camera.layer.5"]!).Checked = true;
        Render();
        Test(Stage.CameraMask == 32 && renderer.RenderMask == 32 && renderer.TriangleCount > allHidden,
            "Reexibir a malha na camada 5 usando a máscara da câmera");
        var snapshot = await Stage.ValidateAsync(runtimeDir);
        Test(snapshot.Item("entities", lampId)!["camera"].N("cullingMask") == 32, "Validar máscara sem alterar o arquivo");
        while (Stage.CanUndo) History(false);
        Render();
        Test(!Stage.Modified && renderer.RenderMask == 65535 && Current["camera"] == null, "Desfazer a câmera e sua máscara");
        var originalLight = Current["light"]!.DeepClone();
        var lightChoice = (ComboBox)right.Controls["light.type"]!;
        lightChoice.SelectedItem = lightChoice.Items.OfType<Option>().Single(o => o.Id == "spot2d");
        Test(Current["light"].S("type") == "spot2d" && !right.Controls.ContainsKey("light.shadows") &&
            EffectsSession.Local2DFields.All(f => right.Controls["light." + f.Key] is NumericUpDown value &&
                value.Maximum == (decimal)f.Max && value.Value == (decimal)f.Default), "Campos de luz local no Prefab");
        ((NumericUpDown)right.Controls["light.outerAngle2D"]!).Value = 58.125m;
        ((NumericUpDown)right.Controls["light.innerRadius"]!).Value = 2.4375m;
        var local2D = (await Stage.ValidateAsync(runtimeDir)).Item("entities", lampId)!["light"];
        Test(local2D.N("outerAngle2D") == 58.125 && local2D.N("innerRadius") == 2.4375,
            "Precisão da luz Local 2D no Prefab");
        while (Stage.CanUndo) History(false);
        Test(!Stage.Modified && JsonNode.DeepEquals(Current["light"], originalLight), "Desfazer restaura a iluminação original");
        ((NumericUpDown)right.Controls["light.power"]!).Value = 3.5m;
        Test(Current["light"].N("power") == 3.5, "Editar emissão da luz");
        CaptureFrame("PrefabStage.png");
        var group = Stage.Nodes.Single(o => o.S("name") == "Lanterna");
        Choose(group.S("id"));
        SetPage(2);
        Test(right.Controls["edit.logic"] != null && right.Controls["remove.rules"] != null, "Editores de componentes no prefab");
        string component = Current.Objects("components").Single().S("id");
        ((Button)right.Controls["component." + component]!).PerformClick();
        ((NumericUpDown)right.Controls[component + ".direcao.0"]!).Value = 2;
        ((NumericUpDown)right.Controls[component + ".direcao.2"]!).Value = -3;
        var direction = Current.Objects("components").Single()["values"]!["direcao"];
        Test(SceneData.Vec(direction) == new Vector3(2, 1, -3), "Alterar componentes do vetor de script sem perder os outros eixos");
        History(false); History(false);
        CheckPrefabEventControls(component, group.S("id"), lampId);
        CaptureFrame("PrefabStageEvents.png");
        SetPage(0);
        Tool(1);
        CaptureFrame("PrefabStagePose.png");
        Test(handles.Count > 32 && renderError == null && error == null, "Alças de rotação no Direct3D");
        var axis = handles.Where(h => h.Axis == 1).ToList();
        var onRing = Point.Round(axis[8].Start);
        BeginGesture(new MouseEventArgs(MouseButtons.Left, 1, onRing.X, onRing.Y, 0));
        EndGesture(Point.Round(axis[24].End));
        Test(SceneData.Vec(Current["rotation"]).Length() > 2, "Girar pelo anel");
        History(false);
        Tool(2);
        Render();
        var onScale = Point.Round(handles.First(h => h.Axis == 0).End);
        BeginGesture(new MouseEventArgs(MouseButtons.Left, 1, onScale.X, onScale.Y, 0));
        EndGesture(new Point(onScale.X + 44, onScale.Y));
        var scale = SceneData.Vec(Current["scale"]);
        Test(scale.X > 1 && scale.Y == 1 && scale.Z == 1, "Escala em um eixo");
        History(false);
        Run(() => Stage.SetComponent("ui", Stage.Default("ui")));
        Render();
        var rect = widgets.Single().Bounds;
        var at = Point.Round(new PointF(rect.X + rect.Width / 2, rect.Y + rect.Height / 2));
        double originalX = Current["ui"].N("x");
        BeginGesture(new MouseEventArgs(MouseButtons.Left, 1, at.X, at.Y, 0));
        EndGesture(new Point(at.X + 50, at.Y));
        Test(Current["ui"].N("x") > originalX, "Mover interface no viewport");
        History(false); History(false);
        Test(Current["ui"] == null, "Desfazer interface e deslocamento");
        await ApplyAsync();
        Test(DialogResult == DialogResult.OK && Result != null && Result.Item("entities", lampId)!["light"].N("power") == 3.5, "Aplicar alterações no documento do prefab");
    }
}
