// SPDX-License-Identifier: MIT
using System.Text;
using static Somnium.Windows.PanelChecks;

namespace Somnium.Windows;

internal static class PlayTestChecks
{
    [STAThread]
    public static void Main(string[] args)
    {
        string library = Path.Combine(args[0], "build", "d3d12", "Library");
        var keys = args.Length == 1 ? new[] { "prism", "doors", "stars", "archipelago", "boreal", "orbit" } : args[1..];
        foreach (string key in keys)
        {
            var project = new PlayTestProject(Read(Path.Combine(library, key + ".somnium")));
            Task.Run(() => Routes(project, key)).GetAwaiter().GetResult();
        }
        var specimen = new PlayTestProject(Read(Path.Combine(library, "prism.somnium")));
        FileTests(specimen);
        ApplicationConfiguration.Initialize();
        GraphicsTest(specimen);
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        PanelTest(specimen);
        Console.WriteLine("Testes de jogo, arquivos, entradas e Direct3D 12 WARP passaram.");
    }

    static void FileTests(PlayTestProject project)
    {
        PhysicalInput(project);
        var item = project.Create("Controle", project.Source.S("start"));
        var game = new GameInput { Look = [3, -7], Pointer = [.25, -.5], Pad = [.125, -.9], RightStick = [.1, .4] };
        game.Touch(8, new(30, 20), new(100, 100), 0);
        game.Touch(12, new(20, 15), new(100, 100), 0);
        game.Consume();
        game.Touch(8, new(60, 10), new(100, 100), 1);
        game.Touch(12, default, new(100, 100), 4);
        game.Look = [3, -7];
        game.Press("pad:jump");
        game.Press(Keys.W);
        game.Press("Mouse2");
        game.Release(Keys.W);
        game.Clicks.Add("$aim");
        game.Clicks.Add("created");
        var scene = JsonNode.Parse("""{"entities":[{"id":"created","name":"A","tag":"coin"}]}""")!.AsObject();
        var packet = PlayTestStep.Capture(project, scene, game, 2);
        game.Clear();
        scene["entities"]![0]!["id"] = "fresh";
        var replay = packet.ToInput(scene);
        Check(replay.TouchSupported && replay.Contacts.Count == 2 && replay.Contacts[0].Phase == 1 &&
            Math.Abs(replay.Contacts[0].DX - .3) < 1e-6 && Math.Abs(replay.Contacts[0].DY - .1) < 1e-6 &&
            replay.Contacts[1].Phase == 4, "Toques simultâneos, deslocamento e cancelamento.");
        Check(replay.Clicks.SequenceEqual(["$aim", "fresh"]), "Identidade do objeto gerado perdida.");
        Check(replay.Look[1] == -7 && replay.Pointer[0] == .25 && replay.Pad[1] == -.9 && replay.RightStick[0] == .1,
            "Vetores de entrada perdidos.");
        Check(replay.Taps.Contains("KeyW") && !replay.Held.Contains("KeyW") && replay.Taps.Contains("pad:jump") &&
            replay.Held.Contains("Mouse2"), "Toques, botões ou teclas perdidos.");
        replay.Clear();
        Check(packet.Look[1] == -7, "Uma reprodução alterou o roteiro.");
        scene["entities"]![0]!["name"] = "B";
        Reject(() => packet.ToInput(scene));
        item.Steps.Add(packet);
        var book = new PlayTestBook { ProjectId = project.Id, Cases = [item] };
        byte[] bytes = PlayTestFile.Export(book, project);
        var text = Encoding.UTF8.GetString(bytes);
        void Invalid(string input) => Reject(() => PlayTestFile.Import(Encoding.UTF8.GetBytes(input), project));
        Invalid(text.Replace("\"version\":1", "\"version\":2"));
        Invalid(text.Replace("\"version\":1", "\"version\":1,\"version\":1"));
        Invalid(text.Replace("\"version\":1", "\"version\":1,\"script\":\"never\""));
        Invalid(text.Replace(project.Id, "mismatched"));
        Invalid(text.Replace("\"repeat\":1", "\"repeat\":36001"));
        Invalid(text.Replace("\"steps\":2", "\"steps\":0"));
        Invalid(text.Replace("\"pad\":[0.125", "\"pad\":[2"));
        Invalid(text.Replace("\"Mouse2\"", "null"));
        Invalid(text.Replace("\"KeyW\"", "\"Key W\""));
        var changed = project.Source.DeepClone().AsObject();
        changed["updated"] = project.Source.N("updated") + 100;
        Check(new PlayTestProject(changed).Revision == project.Revision, "Salvar sem editar alterou a revisão.");
        changed["name"] = "Versão diferente";
        var changedSource = new PlayTestProject(changed);
        var stale = PlayTestFile.Import(bytes, changedSource).Cases[0];
        Check(changedSource.Blocker(stale) != null, "Revisão alterada aceita sem confirmação.");
        Reject(() => { using var invalid = new PlayTestRun(changedSource, stale, false); });
        stale.Revision = changedSource.Revision;
        Check(changedSource.Blocker(stale) == null, "A nova revisão não foi vinculada.");
        stale.Scene = "missing";
        Check(changedSource.Blocker(stale) != null, "Cena ausente aceita.");
        var file = Path.GetFullPath("sample.somniumtest");
        PlayTestFile.Write(file, bytes);
        PlayTestFile.Write(file, bytes);
        Check(PlayTestFile.Read(file, project).Cases.Single().Steps[0].SameInput(packet), "Ida e volta do arquivo.");
        var expected = new PlayTestExpected { Status = "won", Score = 4, Health = 3 };
        Check(expected.Compare(new() { Status = "lost", Score = 2, Health = 3 }).Length == 2, "Diferenças não listadas.");
        Check(new PlayTestExpected { Status = "won" }.Compare(expected).Length == 0, "Critério parcial indevido.");
    }

    internal static void PhysicalInput(PlayTestProject project)
    {
        var input = new GameInput();
        input.MovePointer(new(40, 45), new(100, 100), false);
        input.MovePointer(new(50, 25), new(100, 100), false);
        input.MovePointer(new(47, 35), new(100, 100), true);
        Check(input.MouseDelta.SequenceEqual([7d, 10]) && input.Look.SequenceEqual([-3d, 10]), "Mouse independente da câmera.");
        input.Scroll = [-.25, .5];
        foreach (char c in "É🎮\b\r") input.Type(c);
        Check(input.InputString == "É🎮\b\r", "Texto e pares UTF-16.");
        Check(GameInput.PhysicalCode(Keys.ShiftKey, 0x36 << 16) == "ShiftRight" &&
            GameInput.PhysicalCode(Keys.ControlKey, 1 << 24) == "ControlRight" &&
            GameInput.PhysicalCode(Keys.Enter, 1 << 24) == "NumpadEnter", "Modificadores e teclado numérico.");
        var pad = GameInput.Snapshot(2, new GameInput.PadState
        {
            Buttons = 0x1004, LX = -32768, LY = 32767, RX = 1024, RY = -32768, LeftTrigger = 64, RightTrigger = 255
        });
        input.Gamepads[2] = pad;
        Check(pad.axes.SequenceEqual([-1d, -1, 1024d / 32767, 1, 64d / 255, 1]) && pad.buttons.Length == 16 &&
            pad.buttons[0] == 1 && pad.buttons[14] == 1 && pad.buttons[6] == pad.axes[4] && pad.buttons[7] == 1,
            "Valor bruto dos analógicos, sinais, gatilhos e botões XInput.");
        var scene = project.Source.A("scenes")[0]!.AsObject();
        var step = PlayTestStep.Capture(project, scene, input, 1);
        input.Consume();
        Check(input.Scroll.All(n => n == 0) && input.InputString == "" && input.MouseDelta.All(n => n == 0) &&
            input.Gamepads[2] == pad && input.Look.All(n => n == 0), "Consumir zera somente dados transitórios.");
        input.Type('\ud83c'); input.Consume(); input.Type('\udfae');
        Check(input.InputString == "🎮", "Par UTF-16 em dois quadros.");
        input.Clear();
        input.MovePointer(new(90, 95), new(100, 100), true);
        Check(input.ResetAxes && input.Gamepads.All(p => p == null) && input.MouseDelta.All(n => n == 0) &&
            input.Look.All(n => n == 0), "Perder foco não injeta movimento ao voltar.");
        input.Consume();
        Check(!input.ResetAxes, "Sinal de reinício dos eixos limitado a um pacote.");
        var replay = step.ToInput(scene);
        Check(replay.Gamepads[0] == null && replay.Gamepads[2]?.name == "XInput 3" && replay.InputString == "É🎮\b\r" &&
            replay.Scroll[1] == .5 && replay.MouseDelta[0] == 7 && step.SameInput(PlayTestStep.Capture(project, scene, replay, 1)),
            "Reprodução preserva índices, texto e deltas.");
        var item = project.Create("Entradas físicas", scene.S("id"));
        item.Steps.Add(step);
        var saved = PlayTestFile.Export(new PlayTestBook { ProjectId = project.Id, Cases = [item] }, project);
        Check(step.SameInput(PlayTestFile.Import(saved, project).Cases[0].Steps[0]), "Arquivo preserva entradas físicas.");
        Reject(() => (step with { Gamepads = [new("inválido", [2], [])] }).Validate());
        Reject(() => (step with { Scroll = [double.NaN, 0] }).Validate());
    }

    static async Task Routes(PlayTestProject source, string key)
    {
        var draft = source.Create(key, source.Source.S("start"));
        using var run = new PlayTestRun(source, draft, true);
        await run.StartAsync();
        Check(run.Game.Muted && run.Game.SaveDirectory == null, "Teste deve ser isolado e mudo.");
        var input = new GameInput();
        async Task Go(int frames)
        {
            while (frames > 0 && !run.Finished)
            {
                int n = Math.Min(frames, 8);
                await run.RecordAsync(input, n);
                frames -= n;
            }
        }
        async Task Hold(Keys key, int frames)
        {
            input.Press(key);
            await Go(frames);
            input.Release(key);
        }
        switch (key)
        {
            case "prism":
                await Go(18);
                foreach (var (direction, n) in new[] { (Keys.W, 38), (Keys.D, 128), (Keys.W, 85), (Keys.A, 128) })
                {
                    await Hold(direction, n - 32);
                    input.Press(Keys.Space);
                    await Hold(direction, 32);
                    input.Release(Keys.Space);
                    await Go(21);
                }
                break;
            case "doors":
                await Hold(Keys.W, 72); await Hold(Keys.A, 55); await Hold(Keys.W, 40); await Hold(Keys.E, 20);
                await Hold(Keys.D, 110);
                input.Press(Keys.E); input.Release(Keys.E);
                await Go(46); await Hold(Keys.W, 40);
                break;
            case "stars":
                await Go(30);
                foreach (int n in new[] { 50, 49, 51 })
                {
                    input.Press(Keys.Space);
                    await Hold(Keys.D, n);
                    input.Release(Keys.Space);
                    await Go(26);
                }
                break;
            case "archipelago":
                await Go(25); await Hold(Keys.A, 36); await Hold(Keys.D, 72); await Hold(Keys.W, 34);
                input.Press(Keys.Space); await Hold(Keys.W, 38); input.Release(Keys.Space);
                await Hold(Keys.A, 36); await Hold(Keys.W, 15);
                break;
            case "boreal":
                foreach (var (keyCode, frames) in new[] {
                    (Keys.A, 68), (Keys.W, 70), (Keys.E, 1), (Keys.D, 132), (Keys.E, 1),
                    (Keys.A, 60), (Keys.W, 155), (Keys.A, 70), (Keys.E, 1), (Keys.D, 60), (Keys.E, 1)
                }) await Hold(keyCode, frames);
                await Go(125);
                break;
            case "orbit":
                input.Clicks.Add(run.Game.Hud.OfType<JsonObject>().First(h => h.S("type") == "button").S("id"));
                await Go(1);
                input.Press(Keys.Space);
                await Go(70);
                foreach (int dx in new[] { -3, 6, -3, 4, -8 })
                {
                    int n = Math.Abs(dx) * 8;
                    await Hold(dx < 0 ? Keys.A : Keys.D, n);
                    await Go(75 - n);
                }
                await Go(50);
                break;
        }
        var recorded = run.Recorded(run.Complete());
        Check(recorded.Expected?.Status == "won", $"Sem vitória em {key}. {run.LastError}");
        var book = new PlayTestBook { ProjectId = source.Id, Cases = [recorded] };
        var copy = PlayTestFile.Import(PlayTestFile.Export(book, source), source);
        var item = copy.Cases[0];
        using var replay = new PlayTestRun(source, item, false);
        await replay.StartAsync();
        while (!replay.Finished) await replay.ReplayNextAsync();
        var result = item.Report = replay.Complete();
        Check(result.Kernel == "C++ x64", "Núcleo nativo ausente.");
        Check(result.Status == "Aprovado", key + " " + string.Join("\n", result.Errors.Concat(result.Differences)));
        Check(result.Steps == item.Duration && result.Actual!.Trace!.Length > 1, "Amostragem ausente.");
        var report = JsonNode.Parse(PlayTestReport.Export(copy, source))!.AsObject();
        Check(report.N("passed") == 1 && report.N("failed") == 0, "Resumo do relatório incorreto.");
        Console.WriteLine($"{key} · {result.Steps} passos · {item.Steps.Count} linhas · {result.Status}");
    }

    static void PanelTest(PlayTestProject source)
    {
        static void DrawEditor(Form editor, string name)
        {
            using var bitmap = new Bitmap(editor.Width, editor.Height);
            editor.DrawToBitmap(bitmap, editor.ClientRectangle);
            var colors = new HashSet<int>();
            for (int y = 0; y < bitmap.Height; y += 6)
                for (int x = 0; x < bitmap.Width; x += 6) colors.Add(bitmap.GetPixel(x, y).ToArgb());
            Check(colors.Count > 10, "Editor sem conteúdo. " + name);
            if (Environment.GetEnvironmentVariable("SOMNIUM_PANEL_PREVIEW") == "1")
                bitmap.Save(Path.GetFullPath("../panel-" + name + ".png"));
        }
        var first = source.Create("Entrada da arena", source.Source.S("start"));
        first.Steps.AddRange([
            new PlayTestStep { Steps = 3, Held = ["KeyW"], Taps = ["KeyW"] },
            new PlayTestStep { Steps = 3, Held = ["KeyW"], Repeat = 6 },
            new PlayTestStep { Steps = 2, Held = ["KeyW"], Taps = ["Space"] },
            new PlayTestStep { Steps = 1, Pointer = [.5, -.75], Look = [4, 2] },
            new PlayTestStep { Steps = 3, RightStick = [.2, .125], Pad = [.5, .25] },
            new PlayTestStep { Steps = 5, Repeat = 3 }
        ]);
        first.Expected = new() { Status = "playing", Score = 0 };
        var second = first.Duplicate("Verificar desvio");
        second.Expected = new() { Status = "lost", Score = -100 };
        var book = new PlayTestBook { ProjectId = source.Id, Cases = [first, second] };
        using (var panel = new PlayTestDialog(source.Source, first.Scene, book))
        {
            Prepare(panel);
            var verify = Child<Button>(panel, "verify");
            Check(verify.Enabled && Child<Button>(panel, "play").Enabled && Child<Button>(panel, "record").Enabled,
                "Botões do painel desabilitados.");
            verify.PerformClick();
            var timeout = Stopwatch.StartNew();
            while (verify.Text != "Verificar todos" && timeout.Elapsed.TotalSeconds < 100)
            {
                Application.DoEvents();
                Thread.Sleep(4);
            }
            Check(first.Report?.Status == "Aprovado" && second.Report?.Status == "Divergiu" &&
                second.Report.Differences.Length >= 2, "Verificação conjunta não detectou divergências. " +
                panel.LastSummary + " " + first.Report?.Status + " " + second.Report?.Status);
            Draw(panel, "playtests");
            panel.ClientSize = new Size(1008, 526);
            Draw(panel, "playtests-min");
            Check(Child<TextBox>(panel, "actual").Text.Contains("C++ x64"), "Resultado não exibido.");
            verify.PerformClick();
            Check(verify.Text == "Interromper" && verify.Enabled, "Segunda verificação não iniciada. " +
                verify.Text + " " + verify.Enabled + " " + panel.LastSummary);
            verify.PerformClick();
            timeout.Restart();
            while ((!verify.Enabled || !panel.LastSummary.Contains("interrompida")) && timeout.Elapsed.TotalSeconds < 20)
            {
                Application.DoEvents();
                Thread.Sleep(4);
            }
            Check(panel.LastSummary.Contains("interrompida"), "Cancelamento pendente. " +
                verify.Text + " " + verify.Enabled + " " + panel.LastSummary);
        }
        using (var editor = new PlayTestStepEditor(source, first.Steps[4]))
        {
            Prepare(editor);
            DrawEditor(editor, "playtest-step");
            var copy = editor.ReadValue();
            Check(copy.SameInput(first.Steps[4]), "Editar sem alterar perdeu entradas.");
            Child<TextBox>(editor, "held").Text = "KeyW Mouse2";
            Child<TextBox>(editor, "pointerY").Text = "0,75";
            Check(editor.ReadValue().Held.Length == 2 && editor.ReadValue().Pointer[1] == .75, "Edição dos campos.");
            Child<TextBox>(editor, "pointerY").Text = "2";
            Reject(() => editor.ReadValue());
        }
        using (var criteria = new PlayTestCriteriaEditor(source, first.Expected))
        {
            Prepare(criteria);
            DrawEditor(criteria, "playtest-criteria");
            Check(criteria.ReadValue().Status == "playing" && criteria.ReadValue().Score == 0, "Critérios diferentes.");
            Child<TextBox>(criteria, "score").Text = "0.25";
            Check(criteria.ReadValue().Score == .25, "Pontos editáveis.");
        }
        using var player = new PlayTestPlayer(source, first, true, PlayTestFile.MaxSteps);
        Check(!player.Receiving, "Leitura de teclas fora da área de jogo.");
    }

    static void GraphicsTest(PlayTestProject source)
    {
        using var window = new Form { ClientSize = new Size(480, 270) };
        using var view = new DirectView { Dock = DockStyle.Fill };
        window.Controls.Add(view);
        Prepare(window);
        using var gpu = new SceneRenderer(view.Handle, view.Width, view.Height, Path.Combine(Root, "Shaders"), true);
        gpu.Render(source.Source, source.Source.Objects("scenes").First(), 0);
        using var frame = gpu.Capture();
        Check(frame.Width == view.Width && gpu.DrawCount > 0, "Prévia espacial sem desenho.");
        var colors = new HashSet<int>();
        for (int y = 0; y < frame.Height; y += 20)
            for (int x = 0; x < frame.Width; x += 20) colors.Add(frame.GetPixel(x, y).ToArgb());
        Check(colors.Count > 3, "A prévia Direct3D 12 está vazia.");
    }
}
