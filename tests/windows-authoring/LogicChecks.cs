// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal static partial class AuthoringChecks
{
    public static async Task<JsonObject> CheckLogicData(string root, JsonObject project)
    {
        string runtime = Path.Combine(root, "Runtime");
        var scene = First(project);
        var actor = Entity(scene, "Botão");
        actor["mesh"]!["color"] = "#dd9359";
        actor["rules"] = new JsonArray(new RuleEntry("click", "", "add", "", "2", false).Write());
        string id = actor.S("id"), before = project.ToJsonString();
        var model = new LogicModel(project, scene, actor);
        var inputs = new JsonObject
        {
            ["input"] = project["input"]!.DeepClone(),
            ["inputActions"] = new JsonArray(new JsonObject { ["name"] = "interagir", ["bindings"] = "KeyK,KeyL" })
        };
        Verify(RuleCatalog.Inputs(inputs).Any(x => x.Id == "interagir" && x.Name.Contains("KeyK,KeyL")), "Lista de ações configuráveis");
        Verify(!model.Modified && model.Document() == null, "Estado inicial sem lógica");
        model.Example();
        Verify(model.Valid && model.Issues.Count == 0 && model.Graph.Nodes.Length == 5, "Grafo de exemplo");
        var trigger = model.Graph.Nodes[0];
        var counter = model.Graph.Nodes[1];
        var branch = model.Graph.Nodes[2];
        var yes = model.Graph.Nodes[3];
        var no = model.Graph.Nodes[4];
        Reject(() => model.Link(branch.Id, false, counter.Id), "ciclo");
        Reject(() => model.Link(no.Id, false, trigger.Id), "saída em outro evento");
        Reject(() => model.Link(no.Id, false, "apagado"), "bloco ausente");
        model.Select(trigger.Id);
        model.Duplicate();
        var second = model.Current!;
        model.MoveEvent(-1);
        Verify(model.Graph.Nodes[0].Id == second.Id && model.Selected == second.Id, "Ordem de gatilhos simultâneos");
        model.History(false);
        model.History(false);
        model.Update(no with { Rule = no.Rule with { Value = "Restam {moedas} moedas e {health} pontos de vida" } });
        Verify(model.VariableNames().Contains("moedas") && !model.VariableNames().Contains("health"), "Sugerir parâmetros do texto");
        model.History(false);
        model.Select(counter.Id);
        model.Update(counter with { Name = "score" });
        Verify(!model.Valid, "Nome de variável reservado");
        Reject(() => model.Document(), "gravar variável inválida");
        model.History(false);
        model.Update(counter with { Operation = "divide", Right = new("constant", 0) });
        Verify(!model.Valid && model.Issues[0].Error, "Divisão por zero");
        model.History(false);
        model.Update(counter with { Name = "x" }, "name");
        model.Update(model.Current! with { Name = "xx" }, "name");
        model.History(false);
        Verify(model.Current!.Name == counter.Name, "Histórico de edição contínua");
        model.Select(yes.Id);
        model.Remove();
        Verify(model.Graph.Find(branch.Id)!.Next == "" && model.Graph.Find(branch.Id)!.Otherwise == no.Id, "Desligar porta ao remover");
        model.History(false);
        model.Select(branch.Id);
        model.AddFrom(branch.Id, true, "action", new PointF(540, 220));
        Verify(model.Current!.Next == no.Id && model.Graph.Find(branch.Id)!.Otherwise == model.Selected, "Inserir em ramificação");
        model.Arrange();
        model.Duplicate();
        Verify(model.Issues.Any(i => i.Id == model.Selected && !i.Error), "Diagnóstico de nó desligado");
        model.History(false);
        model.History(false);
        model.History(false);
        Verify(model.Graph.Nodes.Length == 5 && model.Valid && project.ToJsonString() == before, "Grafo alterou a origem ao editar");
        actor["logic"] = model.Document();
        File.WriteAllText("Logic.somnium", project.ToJsonString());
        var reopened = Read("Logic.somnium");
        using var game = new NativeSession(runtime) { Muted = true };
        var validated = await game.ValidateAsync(reopened);
        var liveScene = First(validated);
        var liveActor = Get(liveScene, id);
        var opened = new LogicModel(validated, liveScene, liveActor);
        Verify(JsonNode.DeepEquals(opened.Document(), actor["logic"]) && !opened.Modified, "Lógica após validação");
        await game.StartAsync(validated, logicProbe: id);
        for (int i = 1; i <= 3; i++)
        {
            var click = new GameInput();
            click.Clicks.Add(id);
            await game.TickAsync(1, click);
            var state = game.State["logic"];
            var path = state.Objects("trace").ToArray();
            Verify(path.Length == 4 && path[0].S("id") == trigger.Id && path[2].B("branch") == (i == 3), "Rastreamento de ramificação");
            Near(state.Objects("variables").First(v => v.S("name") == "cliques").N("value"), i, "Contador real");
            Near(game.State.N("score"), i * 2, "Coexistência de regras legadas");
        }
        Verify(Get(game.Scene, id)["mesh"].S("color") == "#69D997", "Ação após três cliques");
        Console.WriteLine("OK lógica gravada, validada e reaberta, ramificações, histórico, rastreamento e compatibilidade com regras");
        var sandbox = Copy(validated);
        var edited = Get(First(sandbox), id);
        edited["script"] = new JsonObject { ["code"] = "conteúdo de teste ausente da prévia" };
        edited["components"] = new JsonArray(new JsonObject { ["script"] = "indisponível" });
        edited["behavior"] = new JsonObject { ["id"] = "desconhecido" };
        sandbox["scripts"] = new JsonArray(new JsonObject { ["id"] = "indisponível" });
        var warm = new LogicModel(sandbox, First(sandbox), edited);
        warm.Select(counter.Id);
        warm.Add("wait");
        warm.Update(warm.Current! with { Seconds = .1 });
        var values = new Dictionary<string, double> { { "cliques", 2 } };
        var payload = LogicPreview.Payload(warm, trigger.Id, values, 7);
        var cleaned = Get(First(payload), id);
        Verify(payload.A("scripts").Count == 0 && cleaned["script"] == null && cleaned["components"] == null && cleaned["behavior"] == null,
            "A cópia de teste preservou código externo");
        using (var preview = new LogicPreview(warm, trigger.Id, runtime))
        {
            await preview.Begin(warm, values, 7);
            await preview.Fire();
            Verify(preview.Visits.Count == 3 && preview.Fired == 1, "Espera no fluxo de teste");
            Near(preview.State.N("score"), 7, "Regras da cena vazaram no teste");
            await preview.Advance(5);
            Verify(preview.Visits.Count == 5 && preview.Visits[^1].Id == yes.Id, "Retomar a execução pelo bloco certo");
            Near(preview.Variables["cliques"], 3, "Valor inicial da variável e soma");
            Verify(Get(preview.Scene, id)["mesh"].S("color") == "#69D997", "Ação depois da espera");
        }
        Verify(edited["script"] != null && edited["mesh"].S("color") == "#dd9359", "A cópia de teste alterou o original");
        warm.Update(trigger with { Rule = trigger.Rule.WithEvent("start") });
        using (var once = new LogicPreview(warm, trigger.Id, runtime))
        {
            await once.Begin(warm, values, 0);
            Verify(once.Fired == 0 && once.CanFire, "Disparo manual de início");
            await once.Fire();
            Verify(once.Fired == 1 && !once.CanFire && once.Active, "Início deveria disparar uma vez por instância");
        }
        var prefab = Copy(validated);
        var world = First(prefab);
        var rootObj = Get(world, id);
        var child = Entity(world, "Filho", id);
        var outside = Entity(world, "Alvo externo");
        var local = new LogicBlock(Id(), "action", 0, 0) { Rule = new("start", "", "disable", child.S("id"), "", false) };
        var foreign = new LogicBlock(Id(), "action", 0, 0) { Rule = new("start", "", "destroy", outside.S("id"), "", false) };
        rootObj["logic"]!.A("nodes").Add(local.Write());
        rootObj["logic"]!.A("nodes").Add(foreign.Write());
        var operation = Session(prefab);
        string file = operation.Capture(id, "Botão com lógica");
        string placed = operation.Insert(file);
        var batch = Get(operation.Scene, placed);
        var linked = batch["logic"].Item("nodes", local.Id)!;
        var detached = batch["logic"].Item("nodes", foreign.Id)!;
        Verify(linked.S("target") == Child(operation.Scene, placed).S("id"), "Remapeamento local da lógica");
        Verify(detached.B("detached") && detached.S("target") == "", "Destino externo não ficou desabilitado");
        await game.ValidateAsync(operation.Project);
        Console.WriteLine("OK espera no motor, prévia isolada sem scripts, parâmetros iniciais e vínculos de lógica em prefabs");
        return validated;
    }
    public static void CheckLogicWindow(string root, JsonObject project)
    {
        var scene = First(project);
        var target = scene.Objects("entities").Single(e => e.S("name") == "Botão");
        string original = project.ToJsonString();
        using var editor = new LogicEditor(project, scene, target, null, true, Path.Combine(root, "Runtime"))
        {
            StartPosition = FormStartPosition.Manual,
            Location = new Point(-16000, -16000)
        };
        Exception? error = null;
        editor.Shown += (_, _) => editor.BeginInvoke(new Action(async () =>
        {
            try { await editor.CheckWindow(); }
            catch (Exception e) { error = e; }
            finally { editor.Close(); }
        }));
        Application.Run(editor);
        if (error != null) throw error;
        Verify(original == project.ToJsonString(), "A janela modificou o documento de origem");
        Console.WriteLine("OK janela de lógica visual, arrastes, portas, diagnóstico e prévia real D3D12 em WARP");
    }
}

internal sealed partial class LogicBoard
{
    public void CheckDrag(LogicBlock node, LogicBlock? target = null)
    {
        var box = Box(node);
        var start = Point.Round(new PointF(box.X + box.Width * .5f, box.Y + box.Height * .5f));
        var end = new Point(start.X + 20, start.Y + 42);
        if (target != null)
        {
            start = Point.Round(Output(box, node.Decision, true));
            end = Point.Round(Input(Box(target)));
        }
        OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, start.X, start.Y, 0));
        OnMouseMove(new MouseEventArgs(MouseButtons.Left, 0, end.X, end.Y, 0));
        OnMouseUp(new MouseEventArgs(MouseButtons.Left, 1, end.X, end.Y, 0));
    }
}
internal sealed partial class LogicEditor
{
    public async Task CheckWindow()
    {
        timer.Stop();
        if (renderer == null || renderError != null) throw new Exception(renderError ?? "Sem prévia");
        var nodes = Model.Graph.Nodes;
        board.CheckDrag(nodes[2]);
        AuthoringChecks.Verify(Model.Graph.Nodes[2].Y != nodes[2].Y, "Arrastar bloco");
        History(false);
        board.CheckDrag(nodes[2], nodes[3]);
        AuthoringChecks.Verify(Model.Graph.Nodes[2].Otherwise == nodes[3].Id, "Arrastar porta Não");
        History(false);
        Choose(nodes[1].Id);
        ((TextBox)inspector.Controls["variableName"]!).Text = "time";
        AuthoringChecks.Verify(!Model.Valid && !apply.Enabled && !fire.Enabled, "Erro de variável reservada");
        History(false);
        Choose(nodes[2].Id);
        ((NumericUpDown)inspector.Controls["rightValue"]!).Value = 5;
        AuthoringChecks.Verify(Model.Current!.Right.Value == 5, "Editar valor na comparação");
        History(false);
        AuthoringChecks.Verify(!Model.Modified && Model.Valid, "Restaurar grafo");
        parameters.SelectedIndex = 1;
        Render();
        using var first = renderer.Capture();
        await Simulate(true, 1);
        if (error != null) throw new Exception(error);
        AuthoringChecks.Verify(preview!.Visits[^1].Id == nodes[4].Id, "Percurso falso pela janela");
        await Simulate(true, 1);
        await Simulate(true, 1);
        AuthoringChecks.Verify(preview.Visits[^1].Id == nodes[3].Id && parameterValue.Value == 3, "Percurso verdadeiro pela janela");
        Render();
        using var second = renderer.Capture();
        int changes = 0;
        for (int i = 0; i < first.Width; i += 4)
            for (int j = 0; j < first.Height; j += 4)
                if (first.GetPixel(i, j) != second.GetPixel(i, j)) ++changes;
        AuthoringChecks.Verify(changes > 20 && renderError == null, "Prévia não mudou de cor");
        using var shot = new Bitmap(Width, Height);
        DrawToBitmap(shot, new Rectangle(Point.Empty, Size));
        using var canvas = Graphics.FromImage(shot);
        var rect = RectangleToScreen(ClientRectangle);
        canvas.DrawImageUnscaled(second, view.Left + rect.Left - Left, view.Top + rect.Top - Top);
        shot.Save("Logic.png", ImageFormat.Png);
        Console.WriteLine(Path.GetFullPath("Logic.png"));
        StopPreview();
        Choose("");
        Run(Model.Clear);
        ((Button)inspector.Controls["example"]!).PerformClick();
        AuthoringChecks.Verify(Model.Graph.Nodes.Length == 5 && Model.Modified, "Inserir exemplo");
        apply.PerformClick();
        AuthoringChecks.Verify(DialogResult == DialogResult.OK, "Aplicar grafo");
    }
}
