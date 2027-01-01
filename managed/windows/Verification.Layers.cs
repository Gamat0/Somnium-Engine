// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    async Task VerifyLayers(Action<bool, string> check)
    {
        const int layer = 7;
        var target = scene.Objects("entities").First(e => e.S("name") == "01_Bloco_Verde");
        string camera = scene.S("camera");
        SetObjectLayer([target], layer);
        var names = Enumerable.Range(0, 16).Select(LayerName).ToArray();
        using var dlg = new LayerWindow(names, scene, editLayers, camera);
        dlg.StartPosition = FormStartPosition.Manual; dlg.Location = new Point(-16000, -16000);
        dlg.FormBorderStyle = FormBorderStyle.None; dlg.Show(this); await Task.Yield();
        dlg.Configure(layer, "Cenário", true, false); dlg.Configure(11, "Colisores de teste", false, false);
        dlg.Configure(3, "Personagens", true, true); dlg.Configure(4, "Decoração", true, true);
        using var snap = new Bitmap(dlg.Width, dlg.Height);
        dlg.DrawToBitmap(snap, dlg.ClientRectangle);
        snap.Save(Path.Combine(test!, "editor-camadas.png"), ImageFormat.Png); dlg.Hide();
        ApplyLayers(names, dlg);
        int filtered = 65535 ^ (1 << layer) ^ (1 << 11);
        check(LayerName(layer) == "Cenário" && LayerIndex(target) == layer && editLayers == (65535 ^ (1 << 11)) &&
            scene.Item("entities", camera)!["camera"].N("cullingMask") == filtered, "Nomes de camadas e máscaras independentes de edição e de câmera");
        check(MatchHierarchy(target, "l:7") && MatchHierarchy(target, "camada:cenario") && MatchHierarchy(target, "t:mesh")
            && !MatchHierarchy(target, "l:2"), "Filtrar hierarquia por camada e componente");
        using var win = new DirectView { Size = new Size(640, 360), Visible = false };
        using var draw = new SceneRenderer(win.Handle, 640, 360, Path.Combine(Root, "Shaders"), warp);
        draw.Render(project, scene, 0); int reduced = draw.DrawCount;
        draw.LayerMaskOverride = editLayers; draw.Render(project, scene, 0);
        check(draw.DrawCount == reduced + 1, "Ocultar a malha da camada com a câmera e manter o filho de outra camada");
        using var worker = new NativeSession();
        var validated = await worker.ValidateAsync(project);
        check(validated["layerNames"]![layer]!.ToString() == "Cenário" &&
            validated.Item("scenes", scene.S("id"))!.Item("entities", target.S("id")).N("renderLayer") == layer, "Validar camadas de renderização");
        History(false);
        check(project["layerNames"] == null && scene.Item("entities", camera)!["camera"]!["cullingMask"] == null,
            "Desfazer a edição das camadas e máscaras em uma operação");
        History(true);
        if (!warp && !args.Contains("--graph")) await PublishFile(1, Path.Combine(test!, "Web-Camadas.html"), validated);
    }
}
