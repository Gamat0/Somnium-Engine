// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    async Task VerifySurfaceMaps(Action<bool, string> check)
    {
        using (var image = SurfaceBake.Build(5, 3, [new(null)], true))
        {
            var center = image.GetPixel(2, 1);
            check(center.R == 128 && center.G == 128 && center.B == 255, "Altura constante produz normal plana");
        }
        using (var image = SurfaceBake.Build(7, 11, [new(null, Value: 230), new(null, Invert: true, Value: 60), new(null, Value: 125)], false))
        {
            var center = image.GetPixel(3, 5);
            check(center.R == 230 && center.G == 195 && center.B == 125, "Combinar canais de dados e inverter suavidade");
        }
        var mat = CurrentMaterial!;
        var original = project.ToJsonString();
        string mid = mat.S("id"), baseMap = mat.S("asset");
        var asset = project.Item("assets", baseMap)!;
        async Task<JsonObject> Bake(bool normal)
        {
            using var lab = new SurfaceLab(project, mat, baseMap, warp);
            lab.StartPosition = FormStartPosition.Manual; lab.Location = new Point(-16000, -16000);
            lab.FormBorderStyle = FormBorderStyle.None; lab.Show(this); await Task.Yield();
            lab.Configure(normal, project.Objects("assets").Where(a => a.S("kind") == "image").ToList().IndexOf(asset) + 1);
            using var image = new Bitmap(lab.Width, lab.Height); lab.DrawToBitmap(image, lab.ClientRectangle);
            image.Save(Path.Combine(test!, normal ? "editor-normais.png" : "editor-orm.png"), ImageFormat.Png);
            lab.Generate();
            return lab.Result ?? throw new InvalidDataException("Falha ao gerar mapas de superfície.");
        }
        var normal = await Bake(true);
        check(project.ToJsonString() == original, "Prévia de normais sem alteração do projeto");
        AddSurfaceMap(normal, mat, true); DrawFrame();
        check(mat.S("normalMap") == normal.S("id") && AssetsLibrary.References(project, normal.S("id")).Count > 0, "Gravar e vincular o mapa de normais");
        History(false); check(project.ToJsonString() == original, "Desfazer a criação e vínculo do mapa");
        History(true); mat = project.Item("materials", mid)!; asset = project.Item("assets", baseMap)!;
        var orm = await Bake(false);
        AddSurfaceMap(orm, mat, false);
        SetSurface(mat, "emissionMap", baseMap);
        SetSurface(mat, "emission", "#504741");
        PickEntity(scene.Objects("entities").First(e => e.S("name") == "Piso").S("id")); ApplyMaterial(mid); DrawFrame();
        using var service = new NativeSession();
        var copy = await service.ValidateAsync(project);
        var mesh = copy.Item("scenes", scene.S("id"))!.Item("entities", selected)!["mesh"]!;
        check(mesh.S("normalMap") == normal.S("id") && mesh.S("metalRoughMap") == orm.S("id") && mesh.S("occlusionMap") == orm.S("id")
            && mesh.S("emissionMap") == baseMap, "Manter os quatro mapas na validação da malha");
        ChooseMaterial(mid); DrawFrame(); WindowShot("editor-pbr");
        var player = copy.DeepClone().AsObject();
        TrimBuild(player);
        var kept = player.Objects("assets").Select(a => a.S("id")).ToHashSet();
        check(new[] { baseMap, normal.S("id"), orm.S("id") }.All(kept.Contains) && player.A("materials").Count == 0,
            "O jogo Windows conserva todas as texturas após remover a biblioteca de materiais");
        await service.ValidateAsync(player);
        if (!warp && !args.Contains("--graph")) await PublishFile(1, Path.Combine(test!, "Web-PBR.html"), copy);
    }
}
