// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    void VerifySpriteGuide(Action<bool, string> check)
    {
        if (test == null) throw new InvalidOperationException("A verificação exige um perfil de teste.");
        LoadProject(Read(Library("flat.somnium")));
        ViewTab(false);
        JsonObject Add(string name, string field, JsonArray position)
        {
            var obj = Catalog["entity"]!.DeepClone().AsObject();
            obj["id"] = Id(); obj["name"] = name; obj["position"] = position;
            obj[field] = Catalog["defaults"]![field]!.DeepClone();
            scene.A("entities").Add(obj);
            return obj;
        }
        var sprite = Add("Painel", "mesh", new JsonArray(0, 0, 0))["mesh"]!;
        sprite["shape"] = "sprite"; sprite["spriteSize"] = new JsonArray(16, 9);
        sprite["color"] = "#ffffff"; sprite["spriteLit"] = true;
        var fill = Add("Luar", "light", new JsonArray(0, 0, 0))["light"]!;
        fill["type"] = "global2d"; fill["power"] = .3; fill["color"] = "#4974ba";
        var obj = Add("Luz do palco", "light", new JsonArray(-1, 2, 0));
        obj["rotation"] = new JsonArray(0, 0, 200);
        var id = obj.S("id");
        var light = obj["light"]!;
        light["type"] = "spot2d"; light["color"] = "#ffac56"; light["power"] = 1;
        light["range"] = 4.5; light["innerRadius"] = 1.5;
        light["outerAngle2D"] = 85; light["innerAngle2D"] = 42;
        RefreshEditor(); PickEntity(id); DrawFrame();
        var first = toolsImage;
        check(first != null && gpu!.SpriteGuide(id) is { } guide && guide.DirectionAngles.Y < -.9f &&
            Math.Abs(guide.CenterRadii.W - 4.5f) < .001f, "Luz 2D • contorno na direção e no raio de renderização");
        WindowShot("editor-luz-local");
        light["range"] = 2.5;
        DrawFrame();
        check(toolsImage != null && !ReferenceEquals(first, toolsImage), "Luz 2D • o raio atualiza o contorno sem trocar a seleção");
        light["power"] = 0; obj["rotation"] = new JsonArray(0, 0, 90);
        DrawFrame();
        check(gpu!.SpriteGuide(id) is { } rotated && rotated.DirectionAngles.X < -.99f &&
            Math.Abs(rotated.CenterRadii.W - 2.5f) < .001f, "Luz 2D • giro da fonte com intensidade zero");
        ViewTab(true); DrawFrame();
        using var gameBefore = gpu.Capture();
        light["range"] = 4.5; light["outerAngle2D"] = 360;
        DrawFrame();
        using var gameAfter = gpu.Capture();
        bool stable = true;
        for (int y = 0; y < gameBefore.Height; y += 3)
            for (int x = 0; x < gameBefore.Width; x += 3)
                if (gameBefore.GetPixel(x, y) != gameAfter.GetPixel(x, y)) stable = false;
        check(stable, "Luz 2D • trocar o contorno com a luz apagada preserva a vista Jogo");
        ViewTab(false);
    }

    async Task VerifySkybox(string path)
    {
        using var compiler = new NativeSession();
        var data = await compiler.ValidateAsync(Read(path));
        ClientSize = new(1600, 920);
        LoadProject(data);
        async Task WaitForModels()
        {
            var models = VisibleProjectItems();
            Expect(models.Count == 12, "Biblioteca de modelos da enseada.");
            using (var panel = new Bitmap(bottom.Width, bottom.Height))
            {
                var waiting = System.Diagnostics.Stopwatch.StartNew();
                do
                {
                    bottom.DrawToBitmap(panel, bottom.ClientRectangle);
                    if (modelThumbs.Count == models.Count) break;
                    await Task.Delay(25);
                } while (waiting.Elapsed.TotalSeconds < 15);
            }
            Expect(models.All(m => modelThumbs.GetValueOrDefault(m.Id)?.Image != null),
                "Miniaturas na biblioteca • " + modelThumbs.Values.Count(t => t.Image != null) + " de " + models.Count);
        }
        WelcomeStudy("skybox");
        AcceptAnalysis(await ScriptAnalysis.Analyze(compiler, ScriptSnapshot()), false);
        await WaitForModels();
        Expect(lesson == 14 && currentTool == SceneTool.Rotate && selected == scene.S("sun"),
            "A aula abre na primeira etapa com a luz selecionada.");
        DrawFrame(); WindowShot("Tutorial");
        showLessons = false;
        LayoutEditor();
        var sun = scene.Objects("entities").First(e => e["light"].S("type") == "sun");
        var id = sun.S("id");
        var edit = new EffectsSession(project, scene, Catalog, id);
        edit.Create("light", "sun");
        edit.Field(edit.Target!["light"]!.AsObject(), "power", 20);
        edit.AssignSun(id);
        Expect(edit.Sun.S("id") == id, "Escolha manual da direcional.");
        edit.AssignSun("");
        Expect(edit.Sun.S("id") != id, "Seleção automática da luz mais intensa.");
        edit.History(false);
        Expect(edit.Sun.S("id") == id, "Desfazer a troca de sol.");
        foreach (var (field, value) in new[] { ("skyClouds", .3), ("skyExposure", -.25), ("sunSize", 4.2), ("skyHaze", .18) })
            edit.Field(edit.Scene, field, value);
        edit.Field(edit.Scene, "skyTint", "#c4e4ff");
        var valid = await compiler.ValidateAsync(edit.Project);
        var settings = valid.Item("scenes", scene.S("id"))!;
        Expect(settings.S("sun") == id && settings.S("skyTint") == "#c4e4ff" && settings.N("sunSize") == 4.2,
            "Persistência dos parâmetros do Skybox.");
        PickEntity("");
        ViewTab(false); DrawFrame();
        var intact = project.ToJsonString();
        void Solar(string name) => SolarActions().Single(a => a.Label.StartsWith(name, StringComparison.Ordinal)).Run();
        void PressTool(string key)
        {
            DrawFrame();
            var button = viewButtons.Single(b => b.Key == key);
            var at = Point.Round(new PointF(button.Area.X + button.Area.Width / 2, button.Area.Y + button.Area.Height / 2));
            Expect(view.ClientRectangle.Contains(at) && ButtonAt(at) == button, "Alvo da barra da Cena • " + key);
            button.Run(); DrawFrame();
        }
        Expect(gpu!.SunId == id, "A luz indicada no painel coincide com a fonte da GPU.");
        Solar("Selecionar luz");
        Expect(selected == id && currentTool == SceneTool.Rotate, "Atalho da luz e ferramenta de rotação.");
        Solar("Criar sol direcional");
        DrawFrame();
        Expect(selected != id && scene.S("sun") == selected && gpu.SunId == selected &&
            scene.Item("entities", selected)?["light"].S("type") == "sun", "Nova luz selecionada e vinculada.");
        History(false); DrawFrame();
        Expect(project.ToJsonString() == intact && gpu.SunId == id, "Desfazer criação e vínculo em um passo.");
        PressTool("Space"); PressTool("Eixos locais");
        Expect(localAxes, "Troca para os eixos locais.");
        PressTool("Local"); PressTool("Eixos globais");
        PressTool("Pivot"); PressTool("Pivot");
        PressTool("Sky");
        Expect(!gpu.ShowSky, "Ocultar apenas o céu na vista da cena.");
        PressTool("Sky"); PressTool("Lighting");
        Expect(gpu.ShowSky && !gpu.Lighting, "Iluminação e fundo são independentes.");
        PressTool("Lighting");
        PressTool("options"); PressTool("options");
        PressTool("tools"); PressTool("tools");
        Expect(!localAxes && centerMode && gpu.Lighting && !compactTools && !compactOptions &&
            project.ToJsonString() == intact, "Os controles da vista preservam o projeto.");
        PickEntity("");
        DrawFrame();
        WindowShot("Ambiente");
        PickEntity(id);
        currentTool = SceneTool.Rotate;
        DrawFrame();
        WindowShot("Direcional");
        Instructions(14).Single(step => step.Label == "Mostrar modelos em grade").Run();
        await WaitForModels();
        DrawFrame(); WindowShot("Modelos");
        ShowFolder("scripts"); SetAssetSpacing(16);
        ClientSize = new(1100,680);
        LayoutEditor(); DrawFrame();
        WindowShot("Compacto");
        showLessons = true; LayoutEditor();
        Solar("Ambiente da cena");
        Expect(right.Visible && !tutorials.Visible && selected == "", "Ambiente visível no lugar da aula em janela estreita.");
        Solar("Selecionar luz");
        PressTool("Space"); PressTool("Pivô ativo");
        Expect(!centerMode, "Pivô na vista compacta.");
        PressTool("Pivot"); PressTool("Grid"); PressTool("Grid");
        PressTool("Rotate");
        Expect(centerMode && gridVisible && currentTool == SceneTool.Rotate, "Barra de ferramentas compacta.");
        ClientSize = new(1600,920);
        LayoutEditor(); ViewTab(true); DrawFrame();
        WindowShot("Jogo");
        if (args.Contains("--ship")) await PublishGame(Path.Combine(test!, "Windows"));
        string before = project.ToJsonString();
        immersive = true; LayoutEditor();
        ClientSize = new(1280,720);
        await StartGame();
        await VerifySolarPlayback();
        Stop();
        Expect(before == project.ToJsonString(), "O ciclo solar alterou o projeto.");
    }

    async Task VerifySolarPlayback()
    {
        Expect(view.Width == 1280 && view.Height == 720, "Resolução da prova do Skybox.");
        var live = game!;
        var errors = new List<string>();
        live.Log += (m, error) => { if (error) errors.Add(m); };
        var hashes = new JsonObject();
        async Task Step(string key, string name)
        {
            input.Clear();
            if (key != "") input.Press(key);
            await live.TickAsync(3, input);
            input.Clear();
            await live.TickAsync(1, input);
            Expect(errors.Count == 0, "Ciclo solar • " + string.Join(", ", errors));
            DrawFrame();
            hashes[name] = CheckShot(name);
        }
        await Step("Digit1", "Manha");
        await Step("Digit2", "Meio-dia");
        await Step("Digit3", "Entardecer");
        await Step("Digit4", "Noite");
        await Step("", "Pausa");
        Expect(hashes.Take(4).Select(k => k.Value!.ToString()).Distinct().Count() == 4 &&
            hashes.S("Noite") == hashes.S("Pausa"), "Os quatro horários devem ser distintos e manter a pausa.");
        await Step("ArrowRight", "Manual");
        await Step("Space", "Continuar");
        Expect(hashes.S("Pausa") != hashes.S("Manual") && hashes.S("Manual") != hashes.S("Continuar"),
            "Ajuste manual e retorno ao ciclo automático.");
        File.WriteAllText(Path.Combine(test!, "Skybox.json"), new JsonObject {
            ["gpu"] = gpu!.Adapter, ["player"] = player, ["sha256"] = hashes }.ToJsonString(Pretty));
    }

    async Task VerifyLighting(Action<bool, string> check)
    {
        var study = Read(Library("space.somnium"));
        study["name"] = "Laboratório de luzes"; study["id"] = Id();
        var stage = study.Objects("scenes").First();
        stage["name"] = "Reflexos"; stage["power"] = .038; stage["ambient"] = "#829ace";
        stage["sky"] = "clear";
        stage["background"] = "#0b0e17"; stage["fog"] = .015;
        var camera = stage.Objects("entities").First(e => e["camera"] != null);
        camera["position"] = new JsonArray(7.2, 8.5, 13.1); camera["rotation"] = new JsonArray(-31, 29, 0);
        camera["camera"]!["fov"] = 47;
        var items = stage.A("entities"); items.Clear(); items.Add(camera);
        JsonObject Add(string name, string field, JsonArray position)
        {
            var obj = Catalog["entity"]!.DeepClone().AsObject();
            obj["id"] = Id(); obj["name"] = name; obj["position"] = position;
            obj[field] = Catalog["defaults"]![field]!.DeepClone(); items.Add(obj); return obj;
        }
        JsonObject Body(string name, string shape, JsonArray position, JsonArray scale, double rough, double metal, string color)
        {
            var obj = Add(name, "mesh", position); obj["scale"] = scale;
            var m = obj["mesh"]!.AsObject(); m["shape"] = shape; m["roughness"] = rough; m["metalness"] = metal; m["color"] = color;
            return obj;
        }
        Body("Base", "box", new JsonArray(0, -.25, 0), new JsonArray(16, .5, 10), .33, .12, "#a5a6b7");
        string[] colors = ["#218dff", "#1bd3ff", "#2affc1", "#ebff61", "#ffbd39", "#ff6830", "#ff275f", "#ca2dff", "#5546ff"];
        var lights = new List<JsonObject>();
        for (int j = 0; j < 5; j++) for (int i = 0; i < 9; i++)
        {
            double x = (i - 4) * 1.65, z = (j - 2) * 1.8;
            string label = $"{i + 1} · {j + 1}";
            Body("Esfera " + label, "sphere", new JsonArray(x, .565, z), new JsonArray(1.13, 1.13, 1.13), .13 + j * .155, .07 + .18 * j, "#ededed");
            var lamp = Add("Luz " + label, "light", new JsonArray(x + .36, 1.49, z + .43));
            var l = lamp["light"]!.AsObject();
            l["range"] = 2.85; l["color"] = colors[i]; l["power"] = 2.4;
            if (j == 2)
            {
                l["type"] = "spot"; l["spotAngle"] = 105; l["penumbra"] = .47;
                lamp["rotation"] = new JsonArray(-90, 0, 0);
            }
            lights.Add(lamp);
        }
        using var session = new NativeSession();
        var valid = await session.ValidateAsync(study);
        var restored = valid.Objects("scenes").First();
        check(restored.Item("entities", lights[19].S("id"))!["light"].N("penumbra") == .47, "Persistir penumbra e abertura do refletor");
        File.WriteAllText(Path.Combine(test!, "Laboratorio-de-luzes.somnium"), valid.ToJsonString());
        using var surface = new DirectView { Visible = false, Size = new Size(1280, 720) };
        using var renderer = new SceneRenderer(surface.Handle, 1280, 720, Path.Combine(Root, "Shaders"), warp);
        renderer.Render(valid, restored, 0);
        using var frame = renderer.Capture();
        frame.Save(Path.Combine(test!, "editor-iluminacao.png"), ImageFormat.Png);
        check(renderer.LocalLightCount == 45 && renderer.LightCells > 0 && renderer.LightCells < 45 * 40 * 23, "Grade de iluminação com 45 fontes pontuais e refletores");
        foreach (var lamp in lights.Skip(4)) restored.Item("entities", lamp.S("id"))!["active"] = false;
        renderer.Render(valid, restored, 0);
        using var few = renderer.Capture();
        long gains = 0;
        for (int y = 0; y < 720; y += 11) for (int x = 0; x < 1280; x += 11)
            if (frame.GetPixel(x, y).GetBrightness() > few.GetPixel(x, y).GetBrightness() + .07f) gains++;
        check(gains > 100 && renderer.LocalLightCount == 4 && renderer.LightCells == 0, "Desligar 41 luzes muda os pixels e restaura o caminho direto");
    }
}
