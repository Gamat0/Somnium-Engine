// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    async Task VerifyComposition(Action<bool, string> check)
    {
        var data = Read(Library("forest.somnium"));
        LoadProject(data);
        var parts = project.Objects("scenes").ToArray();
        int baseCount = scene.A("entities").Count;
        int all = parts.Sum(item => item.A("entities").Count);
        var original = scene["additive"]!.DeepClone();
        var model = project.DeepClone();
        using var dialog = new CompositionWindow(project, scene, lens, warp);
        dialog.StartPosition = FormStartPosition.Manual; dialog.Location = new Point(-16000, -16000);
        dialog.FormBorderStyle = FormBorderStyle.None; dialog.Show(this); await Task.Yield();
        dialog.SelectPart(parts[2].S("id")); dialog.RenderNow();
        int total = dialog.Calls;
        check(total > 180 && dialog.Count == all && dialog.Lights == 20, "Composição 3D com 20 luzes e fontes isoladas");
        using var shot = new Bitmap(dialog.Width, dialog.Height);
        dialog.DrawToBitmap(shot, dialog.ClientRectangle);
        shot.Save(Path.Combine(test!, "editor-aditivas.png"), ImageFormat.Png);
        dialog.Toggle(); dialog.RenderNow();
        check(dialog.Calls < total && dialog.Lights == 0 && dialog.Count == all - parts[2].A("entities").Count,
            "Remover as lanternas na prévia deixa o bosque intacto");
        dialog.Toggle(); dialog.Offset(0, 1.5m); dialog.MoveLink(-1); dialog.RenderNow();
        check(JsonNode.DeepEquals(model, project) && dialog.Lights == 20, "Deslocamento e ordem não modificam as cenas originais");
        dialog.Hide(); ApplyComposition(dialog.Draft);
        check(scene.Objects("additive").First().S("scene") == parts[2].S("id") && SceneDependency(parts[2]) != null,
            "Aplicar composição e impedir exclusão da origem vinculada");
        using var runtime = new NativeSession { Muted = true };
        var valid = await runtime.ValidateAsync(project);
        await runtime.StartAsync(valid);
        var lamp = runtime.Scene.Objects("entities").First(e => e.S("name") == "Lampião 1");
        check(SceneData.Vec(lamp["position"]).X == -7.5f && runtime.Scene.A("entities").Count == all,
            "Deslocamento na raiz durante o jogo e carregamento único de cada cena");
        History(false);
        check(JsonNode.DeepEquals(scene["additive"], original), "Desfazer composição como uma única ação");
        valid = await runtime.ValidateAsync(project);
        string path = Path.Combine(test!, "Bosque-das-Lanternas.somnium");
        File.WriteAllText(path, valid.ToJsonString());
        await runtime.StartAsync(Read(path));
        using var target = new DirectView { Size = new Size(1280, 720), Visible = false };
        using var renderer = new SceneRenderer(target.Handle, 1280, 720, Path.Combine(Root, "Shaders"), warp);
        renderer.Render(valid, runtime.Scene, 0);
        using var capture = renderer.Capture();
        capture.Save(Path.Combine(test!, "editor-bosque.png"), ImageFormat.Png);
        check(renderer.Culled > 0 && renderer.LocalLightCount == 20 && runtime.Scene["additive"] == null,
            "O runtime entrega a composição resolvida sem duplicar a malha na GPU");
        renderer.FrustumCulling = false; renderer.Render(valid, runtime.Scene, 0);
        using var uncut = renderer.Capture();
        static byte[] Png(Bitmap image) { using var data = new MemoryStream(); image.Save(data, ImageFormat.Png); return data.ToArray(); }
        check(renderer.Culled == 0 && Png(capture).SequenceEqual(Png(uncut)), "Pixels idênticos no bosque com e sem descarte por câmera");
        renderer.FrustumCulling = true;
        var input = new GameInput();
        await runtime.TickAsync(2, input);
        input.Press(Keys.L); await runtime.TickAsync(1, input);
        input.Release(Keys.L); await runtime.TickAsync(1, input);
        renderer.Render(valid, runtime.Scene, runtime.State.N("time"));
        check(renderer.LocalLightCount == 0 && runtime.Scene.A("entities").Count == all - parts[2].A("entities").Count,
            "SceneManager descarrega a iluminação sem recarregar o cenário");
        input.Press(Keys.L); await runtime.TickAsync(1, input);
        input.Release(Keys.L); await runtime.TickAsync(1, input);
        renderer.Render(valid, runtime.Scene, runtime.State.N("time"));
        check(renderer.LocalLightCount == 20 && runtime.Scene.A("entities").Count == all && runtime.State.N("frame") == 6,
            "SceneManager reinsere as lanternas no mesmo relógio da partida");
        await runtime.RestartAsync();
        await runtime.RunExampleAsync("prism", () =>
        {
            renderer.Render(valid, runtime.Scene, runtime.State.N("time"));
            return Task.CompletedTask;
        }, 36);
        check(runtime.State.S("status") == "won" && scene.A("entities").Count == baseCount, "Vencer o mapa com as duas cenas aditivas ativas");
        if (!warp && !args.Contains("--graph")) await PublishFile(1, Path.Combine(test!, "Web-Bosque.html"), valid);
    }
}
