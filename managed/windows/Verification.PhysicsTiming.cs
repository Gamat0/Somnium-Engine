// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    // F04/F05. Só a origem de tempo é sintética. A janela, a sessão, a entrada e o passo são os de Play.
    async Task VerifyPhysicsTiming(Action<bool, string> check)
    {
        if (test == null || player || game != null || timer.Enabled || ticking || busy)
            throw new InvalidOperationException("Execute o ensaio de tempo no Editor de teste ocioso.");
        var sample = Read(Library("flat.somnium"));
        var level = sample.Item("scenes", sample.S("start"))!;
        level["gravity"] = 0;
        JsonObject Box(string name)
        {
            var obj = Catalog["entity"]!.DeepClone().AsObject();
            obj["name"] = name; obj["id"] = Id();
            obj["collider"] = Catalog["defaults"]!["collider"]!.DeepClone();
            level.A("entities").Add(obj);
            return obj;
        }
        var sensor = Box("Área");
        sensor["collider"]!["sensor"] = true;
        sensor["collider"]!["size"] = new JsonArray(10, 4, 2);
        var body = Box("Corpo");
        body["collider"]!["type"] = "dynamic";
        body["collider"]!["velocity"] = new JsonArray(2, 0, 0);
        // O placar é observado em cada quadro. Unidades para Stay, centenas para Enter,
        // milhares para a tecla, dezenas e centenas de milhar para Began e Ended.
        var script = new ScriptSource(Id(), "SondaTempo.cs", """
            using Somnium;
            public class SondaTempo : SomniumBehaviour
            {
                void OnTriggerEnter2D(Collider2D area) { Game.AddScore(100); }
                void OnTriggerStay2D(Collider2D area) { Game.AddScore(1); }
                void OnTriggerExit2D(Collider2D area) { Game.Lose("Saída inesperada"); }
                void Update()
                {
                    if (Input.GetKeyDown(KeyCode.Space)) Game.AddScore(1000);
                    if (Input.touchCount == 0) return;
                    var touch = Input.GetTouch(0);
                    if (touch.phase == TouchPhase.Began) Game.AddScore(10000);
                    if (touch.phase == TouchPhase.Ended) Game.AddScore(100000);
                }
            }
            """).ToJson();
        sample.A("scripts").Add(script);
        Attach(body, script);
        var saved = (gamePointer, confineOnPlay, input.CursorLock, input.TouchSupported, playRate);
        var results = new List<object>();
        try
        {
            gamePointer = new GamePointer(new TestGameCursor());
            confineOnPlay = false;
            LoadProject(sample);
            string original = project.ToJsonString();
            playRate = 1;
            foreach (int fps in new[] { 30, 60, 144 })
            {
                await StartGame();
                var session = game!;
                double Steps() => session.State.N("frame", -1);
                double Score() => session.State.N("score", -1);
                float Position() => SceneData.Vec(session.Scene.Item("entities", body.S("id"))!["position"]).X;
                check(session.State.S("kernel") == "C++ x64" && Steps() == 0 && Score() == 0,
                    $"F05 · Play limpo a {fps} fps");
                const double start = 10;
                last = start;
                input.Press("Space"); input.Release("Space");
                input.Touch(7, new(8, 8), new(16, 16), 0);
                int? releaseAfter = null;
                for (int i = 1; i <= fps; i++)
                {
                    await FrameAt(start + i / (double)fps);
                    int count = i * 60 / fps;
                    // A 144 Hz um quadro pode apenas apresentar a última pose.
                    // Ended fica pendente até o próximo passo da simulação.
                    int expected = count == 0 ? 0 : 11100 + count - 1 + (count > releaseAfter ? 100000 : 0);
                    Expect(Steps() == count && Score() == expected && session.State.S("status") == "playing",
                        $"F04 · {fps} fps, quadro {i}, passos {Steps()}/{count}, placar {Score()}/{expected}");
                    if (releaseAfter == null && count > 0)
                    {
                        input.Touch(7, new(8, 8), new(16, 16), 3);
                        releaseAfter = count;
                    }
                }
                check(Math.Abs(Position() - 2) < .0001 && Math.Abs(session.State.N("time") - 1) < .00001 &&
                    delta < 1e-9 && input.Contacts.Count == 0 && input.Taps.Count == 0,
                    $"F04 · {fps} fps, 60 passos, dois metros, tecla breve e um toque completo");
                results.Add(new { fps, steps = Steps(), x = Position(), score = Score(), remainder = delta });

                await FrameAt(start + 1.5);
                check(Steps() == 68 && Math.Abs(delta - (.14 - 8.0 / 60)) < 1e-9,
                    $"F04 · {fps} fps, de 500 ms aceita 140 ms e processa oito passos");
                await FrameAt(start + 1.51);
                check(Steps() == 69 && delta < 1e-9, "F04 · recupera a fração com mais 10 ms");

                pendingRestart = true;
                double stale = clock.Elapsed.TotalSeconds - 5;
                await FrameAt(stale);
                check(last > stale && delta == 0 && Steps() == 0 && Score() == 0 && !paused,
                    "F05 · reinício descarta o tempo de espera e limpa o contato");
                await FrameAt(last + 1.0 / 60);
                check(Steps() == 1 && Score() == 100, "F05 · uma entrada nova após reinício");
                Pause(true);
                float frozen = Position();
                await FrameAt(last + 30);
                check(paused && Steps() == 1 && Score() == 100 && Position() == frozen && delta == 0,
                    "F05 · 30 s de pausa sem movimento nem callbacks");
                // A janela de medição de FPS é independente dos quadros em pausa.
                long before = presentedFrames;
                await SingleStep();
                check(paused && presentedFrames == before + 1 && Steps() == 2 && Score() == 101 && Position() > frozen,
                    $"F05 · um passo, uma apresentação e um Stay em pausa · pausa {paused}, " +
                    $"quadros {presentedFrames - before}, passos {Steps()}, placar {Score()}, X {frozen} → {Position()}");
                check(!perf.Contains("fps") && perf == $"{gpu!.ColorBatches} lotes   ·   {gpu.TriangleCount:N0} triângulos",
                    "F05 · contadores do quadro apresentado sem taxa de reprodução durante a pausa");
                Pause(false);
                double resume = last;
                await FrameAt(resume + 1.0 / 120);
                check(Steps() == 2 && Score() == 101, "F05 · retomar sem recuperar a pausa");
                await FrameAt(resume + 1.0 / 60);
                check(Steps() == 3 && Score() == 102, "F05 · contato contínuo após retomar");
                Stop();
                check(project.ToJsonString() == original, "F05 · parar preserva a cena de autoria");
            }
            File.WriteAllText(Path.Combine(test, "physics-timing.json"), JsonSerializer.Serialize(results, Pretty));
        }
        finally
        {
            if (game != null) Stop();
            (gamePointer, confineOnPlay, input.CursorLock, input.TouchSupported, playRate) = saved;
        }
    }
}
