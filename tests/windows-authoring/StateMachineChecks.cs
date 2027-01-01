// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal static partial class AuthoringChecks
{
    static async Task<JsonObject> CheckStateData(string root, JsonObject project)
    {
        var scene = First(project);
        var actor = Entity(scene, "Explorador");
        string id = actor.S("id");
        actor["mesh"]!["color"] = "#f9ae5c";
        actor["collider"] = Default("collider");
        actor["collider"]!["type"] = "kinematic";
        actor["collider"]!["velocity"] = new JsonArray(2, 0, 0);
        actor["rules"] = new JsonArray(new JsonObject
        {
            ["when"] = "start",
            ["test"] = "",
            ["action"] = "set",
            ["target"] = "",
            ["value"] = "corrida=1",
            ["once"] = true
        });
        var ordinary = new AnimationClip(actor, null);
        ordinary.Put(new(6, 0, 5, 0));
        actor["animator"] = ordinary.Document();
        string untouched = project.ToJsonString();
        var model = new StateMachineModel(scene, actor);
        Verify(!model.Modified && model.Document() == null && model.Graph.States.Length == 0, "Abrir objeto sem controlador");
        model.Starter();
        Verify(model.Graph.States.Length == 2 && model.Graph.Transitions.Length == 2, "Exemplo de velocidade");
        model.History(false);
        Verify(!model.Modified && model.Graph.States.Length == 0, "Desfazer exemplo");
        model.History(true);
        model.Clear();
        model.History(false);
        Verify(model.Graph.States.Length == 2 && model.CanRedo, "Recuperar controlador");
        model.Clear();

        var idle = new AnimationClip(actor, null) { Loop = true };
        idle.Resize(1, false);
        idle.Put(new(6, 0, 1, 0));
        idle.Put(new(4, 0, 350, 0));
        idle.Put(new(9, 0, 1, 0));
        var motion = new AnimationClip(actor, null) { Loop = false, PingPong = true };
        motion.Resize(.5, false);
        motion.Put(new(6, 0, 1.6, 1));
        motion.Put(new(6, .5, .8, 1));
        motion.Put(new(4, 0, 10, 0));
        motion.Put(new(4, .5, 40, 0));
        motion.Put(new(9, 0, .85, 1));
        motion.Put(new(9, .5, .55, 1));
        model.Add("Parado", idle.Document());
        string a = model.Node;
        model.Add("Corrida", motion.Document());
        string b = model.Node;
        model.Duplicate();
        string c = model.Node;
        model.Update(model.State! with { Name = "Comemorar" });
        Verify(!ReferenceEquals(model.State!.Clip, model.Graph.State(b)!.Clip), "Duplicação independente");
        Reject(() => model.Update(model.State! with { Name = "Parado" }), "nome duplicado");
        Reject(() => model.Link(a, a), "auto conexão");
        Reject(() => model.Link(a, Id()), "estado de destino inexistente");
        model.Link("*", c);
        model.AddCondition();
        model.Condition(0, new("score", "", "gte", 10));
        model.Link(a, b);
        model.Update(model.Edge! with { Exit = .2, Blend = .2, Conditions = [new("speed", "", "gt", 1), new("variable", "corrida", "eq", 1)] });
        var toMotion = model.Edge!;
        model.Priority(-1);
        Verify(model.Graph.Transitions[0] == toMotion, "Prioridade global");
        model.Priority(1);
        Reject(() => model.Condition(1, new("variable", "", "eq", 1)), "nome de variável vazio");
        Reject(() => model.Update(model.Edge! with { Blend = 61 }), "mistura excessiva");
        Reject(() => model.Update(model.Edge! with { Conditions = Enumerable.Repeat(new MachineCondition("speed", "", "lt", .01), 9).ToArray() }),
            "mais de oito condições");
        model.Link(b, a, true);
        Near(model.Edge!.Exit, 1, "Retorno após ida e volta");
        model.Arrange();
        model.Select(c);
        model.Update(model.State! with { X = 242, Y = 129 });
        model.SetInitial(c);
        model.Remove();
        Verify(model.Graph.Transitions.Length == 2 && model.Graph.Initial == a, "Remover nó e arestas");
        model.History(false);
        model.History(false);
        Verify(model.Graph.States.Length == 3 && model.Graph.Transitions.Length == 3 && model.Graph.Initial == a, "Histórico estrutural");
        model.Select(a, toMotion.Id);
        model.Update(model.Edge! with { Exit = .3 }, "exit");
        model.Update(model.Edge! with { Exit = .45 }, "exit");
        model.History(false);
        Near(model.Edge!.Exit, .2, "Coalescer campo numérico");
        Verify(project.ToJsonString() == untouched, "Edição do grafo alterou o ator antes de aplicar");

        actor["stateMachine"] = model.Document();
        File.WriteAllText("States.somnium", project.ToJsonString());
        var reopened = Read("States.somnium");
        using var game = new NativeSession(Path.Combine(root, "Runtime")) { Muted = true };
        var validated = await game.ValidateAsync(reopened);
        var liveScene = First(validated);
        var liveActor = Get(liveScene, id);
        Verify(JsonNode.DeepEquals(liveActor["stateMachine"], actor["stateMachine"]), "Grafo perdido na validação");
        var liveModel = new StateMachineModel(liveScene, liveActor);
        Verify(!liveModel.Modified && JsonNode.DeepEquals(liveModel.Document(), actor["stateMachine"]), "Reabrir grafo");
        var inputs = new MachineInputs(liveScene, liveActor);
        inputs.Variables["corrida"] = 1;
        var preview = new StateMachinePreview(liveModel, inputs);
        var before = validated.ToJsonString();
        await game.StartAsync(validated);
        for (int step = 1; step <= 191; step++)
        {
            preview.Step();
            await game.TickAsync(1, new GameInput());
            var actual = Get(game.Scene, id);
            foreach (int channel in new[] { 4, 6, 9 })
                Near(AnimationClip.Read(actual, channel), AnimationClip.Read(preview.Target, channel),
                    $"Controlador, passo {step}, canal {channel}", .0001);
            if (step == 12) Verify(preview.Active?.Id == b && preview.Blending, "Entrada após espera");
            if (step == 18) Near(preview.BlendProgress, .5, "Metade da mistura");
            if (step == 72) Verify(preview.Active?.Id == a, "Volta ao estado inicial");
        }
        Verify(preview.Changes >= 5 && before == validated.ToJsonString(), "Partida alterou grafo de origem");
        var withoutClip = Copy(validated);
        var recipient = Get(First(withoutClip), id);
        recipient.Remove("animator");
        var restart = new RuleEntry("click", "", "animate", "", "", false);
        Verify(restart.Advice(First(withoutClip), recipient) == null, "Conselho da regra com controlador ativo");
        var trigger = await RulesPreview.Run(withoutClip, First(withoutClip), recipient, restart, CancellationToken.None, Path.Combine(root, "Runtime"));
        Verify(trigger.Fired, "Simulação da regra de reinício do controlador");
        Console.WriteLine("OK grafo salvo, reaberto e validado, condições, prioridade, histórico e prévia comparada com 191 passos reais");

        var director = new DirectorSession(liveScene, id);
        director.AddTrack(id);
        var directed = director.Build(true);
        var paused = Get(directed, id);
        Verify(!paused["stateMachine"].B("enabled") && paused["stateMachine"].B("suspendedByDirector"), "Direção tem prioridade");
        var suspended = new StateMachineModel(directed, paused);
        Verify(suspended.Directed && suspended.Graph.Enabled && suspended.Document().B("suspendedByDirector"), "Abertura durante direção");
        var release = new DirectorSession(directed, id);
        release.Enable(false);
        Verify(JsonNode.DeepEquals(Get(release.Build(true), id)["stateMachine"], liveActor["stateMachine"]), "Restaurar controlador");
        suspended.Enable(false);
        var disabled = Copy(directed);
        Get(disabled, id)["stateMachine"] = suspended.Document();
        var released = new DirectorSession(disabled, id);
        released.RemoveLane();
        Verify(!Get(released.Build(true), id)["stateMachine"].B("enabled"), "Desativação explícita deve ser preservada");
        var exported = Copy(validated);
        directed.Remove("director");
        exported.A("scenes")[0] = directed;
        await game.ValidateAsync(exported);
        await game.StartAsync(exported);
        await game.TickAsync(6, new GameInput());
        Near(AnimationClip.Read(Get(game.Scene, id), 6), 5, "Exportação sem metadados de direção");
        Console.WriteLine("OK precedência da direção, retorno ao grafo e partida sem metadados de autoria");
        return validated;
    }
    static void CheckStateWindow(JsonObject project)
    {
        string original = project.ToJsonString();
        void CheckOne(JsonObject data, bool blank)
        {
            var scene = First(data);
            var actor = scene.Objects("entities").First(e => e.S("name") == "Explorador");
            if (blank) actor.Remove("stateMachine");
            using var editor = new StateMachineEditor(data, scene, actor, null, true)
            {
                StartPosition = FormStartPosition.Manual,
                Location = new Point(-16000, -16000)
            };
            Exception? error = null;
            // A janela cria o renderer em Shown. Fechá-la dentro do despacho
            // de BeginInvoke pode destruir o identificador dessa mesma chamada.
            // O primeiro Tick executa após o despacho inicial da janela.
            using var ready = new System.Windows.Forms.Timer { Interval = 1 };
            editor.Shown += (_, _) => ready.Start();
            ready.Tick += (_, _) =>
            {
                ready.Stop();
                try { editor.CheckWindow(blank); }
                catch (Exception failure) { error = failure; }
                finally { editor.Close(); }
            };
            Application.Run(editor);
            if (error != null) throw error;
        }
        CheckOne(project, false);
        CheckOne(Copy(project), true);
        Verify(project.ToJsonString() == original, "A janela alterou o grafo original");
        Console.WriteLine("OK controlador WinForms, arraste dos nós, conexão por porta, parâmetros, condições e prévia D3D12 em WARP");
    }
}

internal sealed partial class StateMachineBoard
{
    public void CheckDrag(string node, string? target = null)
    {
        var box = BoundsOf(node);
        var start = Point.Round(Center(box));
        var end = new Point(start.X + 27, start.Y + 40);
        if (target != null)
        {
            start.X = (int)box.Right;
            end = Point.Round(Center(BoundsOf(target)));
        }
        OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, start.X, start.Y, 0));
        OnMouseMove(new MouseEventArgs(MouseButtons.Left, 0, end.X, end.Y, 0));
        OnMouseUp(new MouseEventArgs(MouseButtons.Left, 1, end.X, end.Y, 0));
    }
}
internal sealed partial class StateMachineEditor
{
    public void CheckWindow(bool blank)
    {
        timer.Stop();
        if (renderer == null || renderError != null) throw new Exception(renderError ?? "Sem prévia");
        void Screenshot(string path)
        {
            Render();
            using var screen = renderer.Capture();
            using var screenshot = new Bitmap(Width, Height);
            DrawToBitmap(screenshot, new Rectangle(Point.Empty, Size));
            using var canvas = Graphics.FromImage(screenshot);
            var rect = RectangleToScreen(ClientRectangle);
            canvas.DrawImageUnscaled(screen, view.Left + rect.Left - Left, view.Top + rect.Top - Top);
            screenshot.Save(path, ImageFormat.Png);
            Console.WriteLine(Path.GetFullPath(path));
        }
        if (blank)
        {
            ((Button)inspector.Controls["starter"]!).PerformClick();
            AuthoringChecks.Verify(Model.Graph.States.Length == 2 && Model.Modified, "Criar exemplo");
            for (int i = 0; i < 12; ++i) Advance();
            AuthoringChecks.Verify(Player.Active?.Name == "Movimento", "Entrar em movimento");
            ((NumericUpDown)signals.Controls["velocityX"]!).Value = 0;
            for (int i = 0; i < 12; ++i) Advance();
            AuthoringChecks.Verify(Player.Active?.Name == "Parado", "Voltar ao repouso");
            History(false);
            AuthoringChecks.Verify(!Model.Modified, "Recuperar estado vazio");
            return;
        }
        var graph = Model.Graph;
        string a = graph.Initial, b = graph.States[1].Id, c = graph.States[2].Id;
        board.CheckDrag(a);
        AuthoringChecks.Verify(Model.Graph.State(a)!.Y != graph.State(a)!.Y, "Mover nó");
        History(false);
        board.CheckDrag(b, c);
        AuthoringChecks.Verify(Model.Graph.Transitions.Length == 4 && Model.Edge!.From == b && Model.Edge.To == c, "Conectar arrastando porta");
        History(false);
        SelectEdge(graph.Transitions[1].Id);
        ((Button)inspector.Controls["addCondition"]!).PerformClick();
        AuthoringChecks.Verify(Model.Edge!.Conditions.Length == 3, "Adicionar condição pela janela");
        ((ComboBox)inspector.Controls["condition2Source"]!).SelectedIndex = Array.IndexOf(MachineCondition.Sources, "grounded");
        AuthoringChecks.Verify(Model.Edge!.Conditions[2].Op == "eq" && Model.Edge.Conditions[2].Value == 1, "Condição de chão");
        History(false);
        History(false);
        ((TextBox)inspector.Controls["condition1Variable"]!).Text = "origem";
        AuthoringChecks.Verify(Model.Edge!.Conditions[1].Variable == "origem" && variable.SelectedItem?.ToString() == "origem",
            "Atualizar variável da prévia");
        History(false);
        ((NumericUpDown)inspector.Controls["blend"]!).Value = .33m;
        AuthoringChecks.Near(Model.Edge!.Blend, .33, "Editar mistura");
        History(false);
        AuthoringChecks.Verify(!Model.Modified && variable.Enabled, "Histórico da janela");
        variableValue.Value = 1;
        Render();
        using var first = renderer.Capture();
        for (int i = 0; i < 19; ++i) Advance();
        AuthoringChecks.Verify(Player.Active?.Id == b && Player.Blending, "Reproduzir grafo");
        Screenshot("States.png");
        using var second = renderer.Capture();
        int changes = 0;
        for (int i = 0; i < first.Width; i += 4)
            for (int j = 0; j < first.Height; j += 4)
                if (first.GetPixel(i, j) != second.GetPixel(i, j)) ++changes;
        AuthoringChecks.Verify(changes > 30 && renderError == null, "Prévia do grafo não mudou de pose");
        SelectNode(b);
        test.PerformClick();
        AuthoringChecks.Verify(Player.Frame == 0 && Player.Active?.Id == b && Model.Graph.Initial == a, "Testar estado sem alterar a entrada");
        Screenshot("StatesNode.png");
        ((CheckBox)inspector.Controls["loop"]!).Checked = true;
        AuthoringChecks.Verify(Model.State!.Clip.B("loop"), "Repetir clipe");
        apply.PerformClick();
        AuthoringChecks.Verify(DialogResult == DialogResult.OK && Model.Modified, "Aplicar controlador");
    }
}
