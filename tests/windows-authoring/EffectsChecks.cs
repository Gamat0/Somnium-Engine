// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal static partial class AuthoringChecks
{
    static async Task CheckEffectsData(string root, JsonObject p)
    {
        var sc = First(p);
        sc["background"] = "#152139";
        sc["ambient"] = "#98caff";
        sc["power"] = .8;
        var camera = Get(sc, sc.S("camera"));
        camera["position"] = new JsonArray(0, 3, 8);
        camera["rotation"] = new JsonArray(-17, 0, 0);
        var stand = Entity(sc, "Plataforma");
        stand["position"] = new JsonArray(0, -.85, 0);
        stand["scale"] = new JsonArray(7, .35, 5);
        stand["mesh"]!["color"] = "#6584a2";
        var obj = Entity(sc, "Cristal");
        obj["scale"] = new JsonArray(1, 1.5, 1);
        obj["mesh"]!["shape"] = "crystal";
        foreach (int sign in new[] { -1, 1 })
        {
            var column = Entity(sc, "Coluna");
            column["position"] = new JsonArray(sign * 2.1, .1, -1);
            column["scale"] = new JsonArray(.6, 1.5, .6);
            column["mesh"]!["color"] = "#5487ae";
        }
        var original = p.ToJsonString();
        var session = new EffectsSession(p, sc, Catalog, obj.S("id"));
        var item = session.Target!;
        var mesh = item["mesh"]!.AsObject();
        Reject(() => session.Field(obj, "active", false), "edição no projeto original");
        Reject(() => session.Field(session.Scene, "fog", 1.1), "névoa acima do limite");
        Reject(() => session.Field(Get(session.Scene, sc.S("camera")), "active", false), "desativar a câmera");
        session.Field(mesh, "emission", "#c86835");
        Verify(mesh.S("emission") == "#c86835", "Cor de emissão");
        session.History(false);
        Verify(!session.Modified && mesh.S("emission") == "#000000", "Desfazer emissão");
        session.History(true);
        Verify(mesh.S("emission") == "#c86835", "Refazer emissão");
        mesh["material"] = "shared";
        Reject(() => session.Field(mesh, "color", "#ffffff"), "alterar material vinculado sem desvincular");
        session.Unlink();
        Verify(mesh["material"] == null, "Desvincular localmente");
        session.History(false);
        Verify(mesh.S("material") == "shared", "Desfazer desvinculação");
        session.History(true);
        for (int i = 0; i < EffectsSession.Worlds.Length; i++) session.EnvironmentPreset(i);
        session.Field(session.Scene, "fog", .1, true);
        session.Field(session.Scene, "fog", .2, true);
        session.History(false);
        Near(session.Scene.N("fog"), .073, "Agrupamento dos ajustes de arraste");
        session.Create("particles", attach: true);
        var particles = item["particles"]!.AsObject();
        for (int i = 0; i < EffectsSession.Emitters.Length; i++) session.EmitterPreset(i);
        session.Axis(particles, "velocity", 1, 1.5);
        Reject(() => session.Field(particles, "count", 2001), "partículas acima do limite");
        Reject(() => session.Field(particles, "lifetime", 0), "tempo de vida nulo");
        session.Remove("particles");
        Verify(item["particles"] == null, "Remover componente");
        session.History(false);
        Verify(item["particles"] == particles, "Recuperar componente com todas as propriedades");
        foreach (string type in EffectsSession.LightTypes.Keys) session.Create("light", type);
        Verify(session.LightCount == 7 && session.LocalLights == 2 && session.Sun != null, "Seis tipos de luz");
        var local = session.Scene.Objects("entities").Single(o => o["light"].S("type") == "spot2d");
        var cone = local["light"]!.AsObject();
        Verify(cone.S("color") == "#ffffff" && cone.N("power") == 1 && !cone.B("shadows", true) &&
            cone.N("range") == 5 && cone.N("innerRadius", -1) == 0 && cone.N("innerAngle2D") == 360 &&
            cone.N("outerAngle2D") == 360 && cone.N("falloff2D") == .5, "Padrões da luz local de sprites");
        var originalCone = cone.DeepClone();
        foreach (var field in EffectsSession.Local2DFields)
        {
            Reject(() => session.Field(cone, field.Key, -.001), "Luz local negativa em " + field.Key);
            Reject(() => session.Field(cone, field.Key, field.Max + .001), "Excesso em " + field.Key);
        }
        session.Field(cone, "innerRadius", .25, true);
        session.Field(cone, "innerRadius", 1.3754, true);
        session.History(false);
        Verify(JsonNode.DeepEquals(cone, originalCone), "Desfazer o ajuste contínuo do raio em um passo");
        session.History(true);
        session.Field(cone, "range", 3.1875);
        session.Field(cone, "outerAngle2D", 45.75);
        session.Field(cone, "innerAngle2D", 87.5);
        session.Field(cone, "falloff2D", .0625);
        session.SetLayers(cone, "-2147483648, 0, 2147483647, 0");
        Verify(EffectsSession.LayerIds(cone) == "-2147483648, 0, 2147483647", "Camadas preservam 32 bits e não se repetem");
        var tuned = cone.DeepClone();
        Reject(() => session.SetLayers(cone, "0,2147483648"), "ID de ordenação inválido");
        Reject(() => session.SetLayers(cone, string.Join(",", Enumerable.Range(0, 257))), "Excesso de camadas");
        session.SetLayers(cone, "");
        Verify(cone["spriteLayers"] is JsonArray { Count: 0 }, "Nenhuma camada");
        session.SetLayers(cone, "*");
        Verify(!cone.ContainsKey("spriteLayers"), "Todas as camadas");
        session.History(false);
        session.History(false);
        session.Field(cone, "type", "global2d");
        Verify(cone.N("range") == 0 && cone.A("spriteLayers").Count == 3, "Troca de luz 2D preserva as camadas");
        session.History(false);
        Verify(JsonNode.DeepEquals(cone, tuned), "Desfazer recupera os limites e a precisão da luz local");
        var global = session.Scene.Objects("entities").Single(o => o["light"].S("type") == "global2d");
        var light = global["light"]!.AsObject();
        Verify(light.N("power") == 1 && light.N("range") == 0 && !light.B("shadows"), "Luz Global 2D sem alcance nem sombra");
        session.Field(light, "spriteLayers", new JsonArray(int.MinValue, 0, int.MaxValue));
        session.Field(light, "type", "sun");
        session.Field(light, "shadows", true);
        session.Field(light, "range", 25);
        session.Field(light, "type", "global2d");
        Verify(!light.B("shadows") && light.N("range") == 0, "Trocar para Global 2D neutraliza os campos 3D");
        session.History(false);
        Verify(light.S("type") == "sun" && light.B("shadows") && light.N("range") == 25, "Desfazer a troca em uma etapa");
        session.History(true);
        session.Create("light", "point");
        session.Create("light", "spot");
        session.Create("light", "point");
        Verify(session.LocalLights == 5 && session.LightWarning() == null, "Quinta fonte ativa pela grade de luzes");
        session.Field(session.Target!, "active", false);
        Verify(session.LocalLights == 4, "Ativação de fonte");
        session.History(false);
        session.History(false);
        Verify(session.LocalLights == 4, "Desfazer a criação de fonte");
        Verify(original == p.ToJsonString(), "Edição de efeitos modificou a origem");
        File.WriteAllText("Effects.somnium", session.Project.ToJsonString());
        using var runtime = new NativeSession(Path.Combine(root, "Runtime")) { Muted = true };
        var loaded = Read("Effects.somnium");
        var validated = await runtime.ValidateAsync(loaded);
        var restored = Get(First(validated), item.S("id"));
        Verify(JsonNode.DeepEquals(Get(First(validated), local.S("id"))["light"], tuned), "Cone e camadas após validar e reabrir");
        Verify(JsonNode.DeepEquals(Get(First(validated), global.S("id"))["light"], light), "Luz e IDs de ordenação preservados");
        Verify(JsonNode.DeepEquals(restored["particles"], particles), "Emissor restaurado após validação");
        await runtime.StartAsync(loaded);
        await runtime.TickAsync(15, new GameInput());
        Verify(Get(runtime.Scene, item.S("id"))["mesh"].S("emission") == "#c86835", "Emissão na partida");
        Console.WriteLine("OK ambiente, limites de luzes, vínculo de materiais, emissores, histórico, validação e partida");
    }
    static void CheckEffectsWindow(JsonObject project)
    {
        var before = project.ToJsonString();
        var scene = First(project);
        var shape = scene.Objects("entities").First(o => o.S("name") == "Cristal");
        using var window = new EffectsEditor(project, scene, Catalog, shape, null, true)
        {
            StartPosition = FormStartPosition.Manual,
            Location = new Point(-16000, -16000)
        };
        Exception? error = null;
        window.Shown += (_, _) => window.BeginInvoke(new Action(() =>
        {
            try { window.CheckWindow(); }
            catch (Exception failure) { error = failure; }
            finally { window.Close(); }
        }));
        Application.Run(window);
        if (error != null) throw error;
        Verify(before == project.ToJsonString(), "A prévia de iluminação modificou a cena original.");
        Console.WriteLine("OK janela de efeitos, comparação D3D12 e partículas animadas em dois instantes do shader");
    }
}

internal sealed partial class EffectsEditor
{
    static int Different(Bitmap a, Bitmap b)
    {
        int count = 0;
        for (int x = 0; x < a.Width; x += 2)
            for (int y = 0; y < a.Height; y += 2)
                if (a.GetPixel(x, y) != b.GetPixel(x, y)) count++;
        return count;
    }
    public void CheckWindow()
    {
        if (renderer == null || graphicsError != null) throw new Exception(graphicsError ?? "Prévia indisponível");
        clock.Stop();
        Render();
        using var previous = renderer.Capture();
        var crystal = Session.Selected;
        OpenSection(Section.World);
        ((NumericUpDown)inspector.Controls["fog"]!).Value = .9m;
        Render();
        using var fog = renderer.Capture();
        AuthoringChecks.Verify(Different(previous, fog) > 500, "A névoa não alterou os pixels do HLSL");
        Compare();
        Render();
        using var reference = renderer.Capture();
        AuthoringChecks.Verify(Different(previous, reference) == 0, "Exibir o original");
        Compare();
        History(false);
        SelectTarget(crystal);
        ((TextBox)inspector.Controls["emission"]!).Text = "#f68024";
        Render();
        using var glow = renderer.Capture();
        AuthoringChecks.Verify(Different(previous, glow) > 100, "Emissão na malha");
        Create("light", "point");
        ((NumericUpDown)inspector.Controls["power"]!).Value = 70;
        ((TextBox)inspector.Controls["color"]!).Text = "#ff951c";
        Render();
        using var lit = renderer.Capture();
        AuthoringChecks.Verify(Different(lit, glow) > 100, "Luz pontual sem efeito");
        var box = inspector.Controls.OfType<AuthoringChoice>().First();
        box.SelectedIndex = 1;
        AuthoringChecks.Verify(Session.Target?["light"].S("type") == "spot", "Troca do tipo de luz");
        History(false);
        var picker = inspector.Controls.OfType<AuthoringChoice>().First();
        picker.SelectedIndex = Array.IndexOf(EffectsSession.LightTypes.Keys.ToArray(), "global2d");
        AuthoringChecks.Verify(Session.Target?["light"].S("type") == "global2d" &&
            !inspector.Controls.ContainsKey("range") && !inspector.Controls.ContainsKey("shadows"),
            "Global 2D omite alcance e sombras no painel de luz");
        History(false);
        AuthoringChecks.Verify(Session.Target?["light"].S("type") == "point" && inspector.Controls.ContainsKey("range"),
            "Desfazer restaura o controle da luz pontual");
        inspector.Controls.OfType<AuthoringChoice>().First().SelectedIndex = Array.IndexOf(EffectsSession.LightTypes.Keys.ToArray(), "spot2d");
        AuthoringChecks.Verify(Session.Target?["light"].S("type") == "spot2d" &&
            !inspector.Controls.ContainsKey("shadows") && !inspector.Controls.ContainsKey("spotAngle") &&
            EffectsSession.Local2DFields.All(f => inspector.Controls[f.Key] is NumericUpDown value &&
                value.Minimum == 0 && value.Maximum == (decimal)f.Max && value.Value == (decimal)f.Default),
            "Painel de efeitos mostra os campos e limites da Local 2D");
        ((NumericUpDown)inspector.Controls["falloff2D"]!).Value = .4321m;
        AuthoringChecks.Near(Session.Target!["light"].N("falloff2D"), .4321, "Precisão da atenuação");
        using (var localPanel = new Bitmap(inspector.Width, inspector.Height))
        {
            inspector.DrawToBitmap(localPanel, inspector.ClientRectangle);
            localPanel.Save("Luz-local-2D.png", ImageFormat.Png);
            Console.WriteLine(Path.GetFullPath("Luz-local-2D.png"));
        }
        History(false);
        History(false);
        AuthoringChecks.Verify(Session.Target?["light"].S("type") == "point" && !inspector.Controls.ContainsKey("falloff2D"),
            "Desfazer restaura o painel 3D");
        SelectTarget(crystal);
        Create("particles");
        inspector.Controls.OfType<AuthoringChoice>().First().SelectedIndex = 1;
        ((NumericUpDown)inspector.Controls["count"]!).Value = 260;
        ((NumericUpDown)inspector.Controls["size"]!).Value = .22m;
        clock.Restart();
        pause.Text = "Pausar";
        Render();
        using var particles = renderer.Capture();
        renderer.Render(Session.Project, Session.Scene, .43, null, Lens());
        using var moved = renderer.Capture();
        AuthoringChecks.Verify(Different(particles, moved) > 100, "A animação de partículas não mudou com o tempo de shader.");
        using var screenshot = new Bitmap(Width, Height);
        DrawToBitmap(screenshot, new Rectangle(Point.Empty, Size));
        using var canvas = Graphics.FromImage(screenshot);
        var area = RectangleToScreen(ClientRectangle);
        canvas.DrawImageUnscaled(moved, view.Left + area.Left - Left, view.Top + area.Top - Top);
        screenshot.Save("Effects.png", ImageFormat.Png);
        Console.WriteLine(Path.GetFullPath("Effects.png"));
        active.Checked = false;
        AuthoringChecks.Verify(!Session.Target.B("active"), "Desativação de objeto no editor");
        History(false);
        AuthoringChecks.Verify(Session.Target.B("active"), "Reversão de estado ativo");
        ResetClock();
        Toggle();
        Render();
        AuthoringChecks.Verify(Modified && graphicsError == null, "Aplicabilidade da edição");
    }
}
