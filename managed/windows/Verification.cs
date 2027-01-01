// SPDX-License-Identifier: MIT
using System.Security.Cryptography;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    static void Expect(bool pass, string reason)
    {
        if (!pass) throw new InvalidDataException(reason);
    }
    void HubShot(string name, Size size, bool models = false)
    {
        using var window = new HubWindow(Documents, warp) { ClientSize = size, StartPosition = FormStartPosition.Manual, Location = new(-16000, -16000), ShowInTaskbar = false };
        window.Show();
        if (models) window.LibraryPanel.ReloadTemplates(true);
        using var shot = new Bitmap(size.Width, size.Height);
        window.LibraryPanel.DrawToBitmap(shot, new Rectangle(Point.Empty, size));
        shot.Save(Path.Combine(test!, name + ".png"), ImageFormat.Png);
        window.Close();
    }
    Size lastTestSize;
    void WindowShot(string name)
    {
        // O Windows pode minimizar a janela de prova enquanto uma ferramenta
        // filha termina uma operação assíncrona. Reconstitua a área de teste.
        if (test != null && (WindowState == FormWindowState.Minimized || ClientSize.Width <= 0 || ClientSize.Height <= 0))
        {
            File.AppendAllText(Path.Combine(test, "janelas.txt"), $"{name} · {WindowState} · {ClientSize} → {lastTestSize}\n");
            WindowState = FormWindowState.Normal;
            Location = new Point(-16000, -16000);
            ClientSize = lastTestSize;
            LayoutEditor(); Fit(); DrawFrame();
        }
        var size = ClientSize;
        Expect(size.Width > 0 && size.Height > 0, $"Área de teste inválida em {name} · {size}");
        using var shot = new Bitmap(size.Width, size.Height);
        var panel = space;
        panel.DrawToBitmap(shot, panel.ClientRectangle);
        if (space.Visible && host.Visible)
        {
            using var sceneShot = gpu!.Capture();
            using var g = Graphics.FromImage(shot);
            g.DrawImageUnscaled(sceneShot, PointToClient(view.PointToScreen(Point.Empty)));
            if (secondHost.Visible && secondGpu != null)
            {
                using var secondary = secondGpu.Capture();
                g.DrawImageUnscaled(secondary, PointToClient(secondView.PointToScreen(Point.Empty)));
            }
            if (stats.Visible)
            {
                Expect(stats.Width > 0 && stats.Height > 0, $"Painel de estatísticas inválido em {name} · {stats.Size}");
                using var panelShot = new Bitmap(stats.Width, stats.Height);
                stats.DrawToBitmap(panelShot, stats.ClientRectangle);
                g.DrawImageUnscaled(panelShot, PointToClient(stats.PointToScreen(Point.Empty)));
            }
        }
        shot.Save(Path.Combine(test!, name + ".png"), ImageFormat.Png);
    }
    string CheckShot(string file)
    {
        using var image = gpu!.Capture();
        Expect(gpu.DrawCount > 0 && gpu.TriangleCount > 0, "Não houve desenho na cena " + file);
        Expect(image.Width == view.Width && image.Height == view.Height, "Resolução de captura incorreta.");
        HashSet<int> colors = [];
        for (int y = 4; y < image.Height; y += 7)
            for (int x = 4; x < image.Width; x += 7) colors.Add(image.GetPixel(x, y).ToArgb());
        Expect(colors.Count >= 16, "A captura da GPU não tem variação suficiente em " + file);
        var path = Path.Combine(test!, file + ".png");
        image.Save(path, ImageFormat.Png);
        return Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
    }

    async Task Verify()
    {
        string[] games = ["stars", "doors", "archipelago", "orbit", "boreal", "prism", "tides", "lookout"];
        if (covers)
        {
            ClientSize = new Size(832, 468);
            foreach (var key in games.Concat(StudyKeys))
            {
                project = Read(Library(key + ".somnium")); scene = project.Item("scenes", project.S("start"))!;
                if (key == "orbit") scene = project.Objects("scenes").Last();
                InitDevice();
                // A câmera da missão em primeira pessoa é calculada pela simulação.
                if (key == "boreal") await StartGame();
                // A capa do Prisma enquadra o explorador. A vista inicial do editor fica intacta.
                var coverCamera = key == "prism" ? new JsonObject
                {
                    ["position"] = new JsonArray(-2.0, 1.43, 9.95),
                    ["rotation"] = new JsonArray(-12, 21, 0),
                    ["camera"] = new JsonObject { ["projection"] = "perspective", ["fov"] = 50 }
                } : scene["editorView"] as JsonObject;
                gpu!.Render(project, game?.Scene ?? scene, .2, null, coverCamera, game?.State.S("hiddenId"));
                using var bmp = gpu.Capture();
                bmp.Save(Library(key + ".png"), ImageFormat.Png);
                if (games.Contains(key))
                {
                    foreach (var option in Catalog.Objects("looks"))
                    {
                        if (option["profile"] is not JsonObject preset) continue;
                        var variation = (game?.Scene ?? scene).DeepClone().AsObject();
                        TemplateLooks.Append(variation, preset);
                        gpu.Render(project, variation, .2, null, coverCamera, game?.State.S("hiddenId"));
                        using var preview = gpu.Capture();
                        using var scaled = new Bitmap(preview, 512, 288);
                        scaled.Save(Library(key + "-" + option.S("key") + ".png"), ImageFormat.Png);
                    }
                }
                game?.Dispose(); game = null;
            }
            return;
        }
        Directory.CreateDirectory(test!);
        if (!player && args.Contains("--diagnostic-checks"))
        {
            await VerifyDiagnostics();
            return;
        }
        if (!player && args.Contains("--physics-timing"))
        {
            ClientSize = new(1920, 1009);
            await VerifyPhysicsTiming(Expect);
            return;
        }
        if (!player && args.Contains("--camera-checks"))
        {
            var checks = new List<string>();
            await VerifyCameraTransform((ok, label) => { Expect(ok, label); checks.Add(label); });
            File.WriteAllText(Path.Combine(test!, "camera.json"), JsonSerializer.Serialize(new { passed = checks.Count, checks }, Pretty));
            return;
        }
        if (!player && Array.IndexOf(args, "--camera-scan") is int scan && scan >= 0)
        {
            ScanCameraRotation(args[scan + 1]);
            return;
        }
        if (!player && args.Contains("--code-checks"))
        {
            var checks = new List<string>();
            await VerifyCodeIntegration((ok, label) => { Expect(ok, label); checks.Add(label); });
            File.WriteAllText(Path.Combine(test!, "vscode.json"), JsonSerializer.Serialize(new { passed = checks.Count, checks }, Pretty));
            return;
        }
        if (player && args.Contains("--event-player"))
        {
            await VerifyExportedEvents();
            return;
        }
        if (!player && Array.IndexOf(args, "--event-checks") is int eventCheck && eventCheck >= 0)
        {
            await VerifyEventInspector(args[eventCheck + 1]);
            return;
        }
        if (Array.IndexOf(args, "--skybox-checks") is int skyCheck && skyCheck >= 0)
        {
            if (player)
            {
                await OpenGame();
                await VerifySolarPlayback();
            }
            else await VerifySkybox(args[skyCheck + 1]);
            return;
        }
        if(args.Contains("--lab-checks"))
        {
            await VerifyLabs();
            return;
        }
        if (args.Contains("--network-checks"))
        {
            await VerifyNetwork();
            return;
        }
        if (!player && args.Contains("--discovery-checks"))
        {
            ClientSize = new(1920, 1009);
            var tests = new List<string>();
            await VerifyDiscovery((ok, label) => { Expect(ok, label); tests.Add(label); });
            File.WriteAllText(Path.Combine(test!, "discovery.json"), JsonSerializer.Serialize(new { passed = tests.Count, checks = tests }));
            return;
        }
        if (!player && args.Contains("--hangar-checks"))
        {
            var tests = new List<string>();
            await VerifyHangar((ok, label) => { Expect(ok, label); tests.Add(label); });
            File.WriteAllText(Path.Combine(test!, "hangar.json"), JsonSerializer.Serialize(new { passed = tests.Count, checks = tests }));
            return;
        }
        if (!player && args.Contains("--transfer-checks"))
        {
            LoadProject(Read(Library("prism.somnium")));
            var tests = new List<string>();
            await VerifyTransfer((ok, label) => { Expect(ok, label); tests.Add(label); });
            File.WriteAllText(Path.Combine(test!, "transfer.json"), JsonSerializer.Serialize(new { passed = tests.Count, checks = tests }));
            return;
        }
        if (!player && args.Contains("--graph"))
        {
            LoadProject(Read(Library("prism.somnium")));
            await VerifyMaterialPrograms(Expect);
            return;
        }
        if (!player && (args.Contains("--editor-checks") || args.Contains("--workspace-checks")))
        {
            await VerifyEditor(workspaceOnly: args.Contains("--workspace-checks"));
            return;
        }
        if (!player && args.Contains("--design"))
        {
            FormBorderStyle = FormBorderStyle.None;
            ClientSize = new Size(1920, 1009);
            HubShot("hub", ClientSize);
            LoadProject(Read(Library("prism.somnium")));
            DrawFrame(); WindowShot("prisma"); CheckShot("cena");
            ClientSize = new Size(1440, 900); DrawFrame(); WindowShot("padrao");
            ClientSize = new Size(1100, 680); DrawFrame(); WindowShot("compacto");
            return;
        }
        if (!player)
        {
            HubShot("hub", ClientSize);
            await VerifyEditor();
            ClientSize = new Size(1440, 900);
            foreach (string model in new[] { "flat", "space" })
            {
                LoadProject(Read(Library(model + ".somnium")));
                int count = scene.A("entities").Count;
                CreateEntity("box"); AddComponent("collider");
                Expect(ActiveEntity?["collider"] != null, "Não foi possível criar um colisor.");
                History(false); Expect(ActiveEntity?["collider"] == null, "Falha ao desfazer.");
                History(true); Expect(ActiveEntity?["collider"] != null, "Falha ao refazer.");
                DrawFrame();
                var at = gpu!.ScreenPoint(System.Numerics.Vector3.Zero);
                Expect(at != null && gpu.Pick((int)at.Value.X, (int)at.Value.Y, true) == selected, "Objeto ausente na seleção.");
                var boxId = selected;
                Duplicate(); DeleteObject();
                Expect(scene.A("entities").Count == count + 1, "Duplicação e exclusão inconsistentes.");
                var file = Path.Combine(test!, model + ".somnium");
                SaveTo(file); SaveTo(file);
                using var worker = new NativeSession();
                var opened = await worker.ValidateAsync(Read(file));
                Expect(opened.Item("scenes", scene.S("id"))?.Item("entities", boxId)?["collider"] != null, "Falha ao reabrir.");
            }
        }
        else
        {
            await OpenGame();
            games = [project.S("template")];
        }
        var all = new JsonArray();
        foreach (var key in games)
        {
            if (!player)
            {
                LoadProject(Read(Library(key + ".somnium")));
                DrawFrame();
                if (key is "stars" or "archipelago" or "lookout" or "tides")
                {
                    WindowShot("editor-" + key);
                    ClientSize = new Size(1100, 680); DrawFrame();
                    WindowShot("compacto-" + key);
                    ClientSize = new Size(1440, 900); DrawFrame();
                }
                int exportIndex = Array.IndexOf(args, "--exports");
                if (exportIndex >= 0) await PublishGame(Path.GetFullPath(Path.Combine(args[exportIndex + 1], key)));
            }
            var before = project.ToJsonString();
            if (!player) { immersive = true; LayoutEditor(); await StartGame(); }
            var session = game!;
            Expect(session.State.S("kernel") == "C++ x64", "A simulação do Windows não usou o núcleo x64.");
            Expect(session.State.S("status") == "playing", "A partida não começou.");
            ClientSize = new Size(1130, 685); DrawFrame();
            Pause(true); DrawFrame();
            Expect(paused && hud.Hit(new Point(-1, -1)) == null, "A pausa não foi aplicada.");
            Pause(false); ClientSize = new Size(1280, 720); DrawFrame();
            if (key == "orbit")
            {
                var button = session.Hud.OfType<JsonObject>().First(e => e.S("type") == "button");
                var point = new Point((int)(view.Width * button.N("x") / 100), (int)(view.Height * button.N("y") / 100));
                Expect(hud.Hit(point) == button.S("id"), "A área do botão de entrada não coincide com o HUD.");
            }
            string initial = CheckShot(key + "-inicio");
            var stages = new HashSet<string> { session.Scene.S("name") };
            int frames = 0, maxDraws = 0, maxTriangles = 0;
            string mid = "";
            await session.RunExampleAsync(key, () =>
            {
                DrawFrame(); frames++;
                stages.Add(session.Scene.S("name"));
                maxDraws = Math.Max(maxDraws, gpu!.DrawCount);
                maxTriangles = Math.Max(maxTriangles, gpu.TriangleCount);
                if (frames == 12) mid = CheckShot(key + "-jogo");
                return Task.CompletedTask;
            });
            Expect(session.State.S("status") == "won" && frames >= 12 && initial != mid, "Não houve progresso na tela.");
            string final = CheckShot(key + "-vitoria");
            Expect(final != initial && final != mid, "A imagem da vitória coincide com outro quadro.");
            all.Add(new JsonObject
            {
                ["key"] = key,
                ["name"] = project.S("name"),
                ["previewStyle"] = templatePreview ? args[2] : null,
                ["status"] = session.State.S("status"),
                ["scenes"] = string.Join(" / ", stages),
                ["framesRendered"] = frames,
                ["drawsMax"] = maxDraws,
                ["trianglesMax"] = maxTriangles,
                ["simulationTime"] = session.State.N("time"),
                ["beginSHA256"] = initial,
                ["playSHA256"] = mid,
                ["winSHA256"] = final
            });
            await session.RestartAsync(); DrawFrame();
            Expect(session.State.S("status") == "playing", "Não reiniciou.");
            if (key == "stars") await VerifyTimer(session);
            if (!player)
            {
                Stop(); DrawFrame();
                Expect(project.ToJsonString() == before, "A simulação alterou o projeto.");
                ClientSize = new Size(1440, 900);
            }
        }
        var modules = Process.GetCurrentProcess().Modules.Cast<ProcessModule>().Select(m => m.ModuleName.ToLowerInvariant()).ToHashSet();
        Expect(modules.Contains("d3d12.dll") && modules.Contains("somnium.graphics.dll") &&
            !modules.Contains("webview2loader.dll") && !modules.Contains("libglesv2.dll"), "Backend gráfico inesperado.");
        var result = new JsonObject
        {
            ["mode"] = templatePreview ? "Prévia" : player ? "Jogar.exe" : "Somnium.exe",
            ["api"] = "Direct3D 12",
            ["adapter"] = gpu!.Adapter,
            ["kernel"] = "C++ x64",
            ["managedRuntime"] = ".NET 10 / WebAssembly",
            ["resizePauseRestart"] = true,
            ["timerAndKeyboard"] = games.Contains("stars"),
            ["games"] = all
        };
        File.WriteAllText(Path.Combine(test!, "result.json"), result.ToJsonString(Pretty));
    }

    // Exercita o relógio e os mesmos eventos do teclado usados na janela.
    // Os testes determinísticos acima avançam a simulação de forma explícita.
    async Task VerifyTimer(NativeSession session)
    {
        double X() => SceneData.Number(session.Scene.Objects("entities").First(e => e.S("tag") == "player")["position"]![0]);
        double before = X();
        Down(this, new KeyEventArgs(Keys.D));
        last = clock.Elapsed.TotalSeconds;
        delta = 0;
        var watch = Stopwatch.StartNew();
        timer.Start();
        try
        {
            while (game == session && session.State.N("frame") < 6 && watch.ElapsedMilliseconds < 8000)
                await Task.Delay(15);
            OnKeyUp(new KeyEventArgs(Keys.D));
            Down(this, new KeyEventArgs(Keys.P));
            while (ticking && watch.ElapsedMilliseconds < 10000) await Task.Delay(10);
            Expect(paused && X() > before && !input.Held.Contains("KeyD"), "Teclado ou relógio da partida sem resposta.");
            if (!player)
            {
                Expect(samples.Any(s => s.Playing && s.Steps > 0 && s.SimMs > 0 && s.DrawMs > 0), "Faltam amostras de simulação.");
                var prior = session.State.N("frame");
                await SingleStep();
                Expect(session.State.N("frame") == prior + 1 && paused, "O avanço manual não respeitou a pausa.");
            }
            var frame = session.State.N("frame");
            await Task.Delay(85);
            Expect(frame == session.State.N("frame"), "A pausa avançou a simulação.");
            Down(this, new KeyEventArgs(Keys.P));
            Expect(!paused, "Falha ao continuar a partida.");
        }
        finally { timer.Stop(); }
    }
}
