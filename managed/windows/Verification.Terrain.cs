// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    async Task VerifyTerrain(Action<bool, string> check)
    {
        LoadProject(Read(Library("space.somnium")));
        ViewTab(false);
        PickEntity("");
        var obj = TerrainDraft();
        Change(() => { scene.A("entities").Add(obj); selected = obj.S("id"); });
        string id = selected;
        var data = new LandscapeData(obj, true);
        var recipe = new TerrainRecipe("mountains", 1.76, 6, .48, 2, -.55, .125, 3);
        data.ReplaceTerrain(64, 42, recipe, TerrainGenerator.Generate(64, 42, recipe), 28, 28, 2.45f, true);
        data.PaintElevation();
        Change(() => data.CommitTerrain(obj));
        check(obj["terrain"]!["heights"]!.AsArray().Count == 4225 && obj["terrain"].B("solid"),
            "Aplicar geração de terreno, camadas e colisão na cena");
        History(false);
        check(scene.Item("entities", id)!["terrain"]!["heights"] == null, "Desfazer a geração pelo histórico da cena");
        History(true);
        obj = scene.Item("entities", id)!;
        check(new LandscapeData(obj, true).Recipe == recipe, "Refazer recupera a receita de geração");
        obj["position"] = Coordinates(new(-14, 0, -14));
        obj["name"] = "Serra Oeste";
        project["name"] = "Serras do Horizonte";
        project["id"] = Id();
        JsonObject Neighbor(JsonObject from, int x, int z, string name)
        {
            var tile = TerrainNeighbors.Create(scene, from, x, z, Id());
            tile["name"] = name;
            from["terrain"]!["group"] = tile["terrain"].S("group");
            var paint = new LandscapeData(tile, true);
            paint.PaintElevation();
            paint.CommitTerrain(tile);
            scene.A("entities").Add(tile);
            return tile;
        }
        var east = Neighbor(obj, 1, 0, "Serra Leste");
        Neighbor(obj, 0, 1, "Vale Oeste");
        Neighbor(east, 0, 1, "Vale Leste");
        var camera = GameLens()!;
        camera["position"] = Coordinates(new(33, 25, 47));
        camera["rotation"] = Coordinates(new(-21, 35, 0));
        camera["camera"]!["fov"] = 49;
        scene["editorView"] = new JsonObject
        {
            ["position"] = camera["position"]!.DeepClone(), ["rotation"] = camera["rotation"]!.DeepClone(),
            ["camera"] = camera["camera"]!.DeepClone(),
            ["focusDepth"] = 61
        };
        scene["power"] = .94;
        var sun = scene.Objects("entities").First(o => o["light"] != null);
        sun["rotation"] = Coordinates(new(-38, -54, 0));
        sun["light"]!["power"] = 2.05;
        PickEntity("");
        CreateEntity("sphere");
        string ballId = selected;
        AddComponent("collider");
        var ball = ActiveEntity!;
        ball["name"] = "Esfera de teste";
        ball["mesh"]!["color"] = "#ff843c";
        ball["position"] = Coordinates(new(3, 11, 10));
        ball["collider"]!["type"] = "dynamic";
        ball["collider"]!["shape"] = "sphere";
        ball["collider"]!["gravity"] = 1;
        ball["collider"]!["bounce"] = .15;
        using var runtime = new NativeSession { Muted = true };
        var valid = await runtime.ValidateAsync(project);
        string path = Path.Combine(test!, "Serras-do-Horizonte.somnium");
        File.WriteAllText(path, valid.ToJsonString());
        LoadProject(Read(path));
        ViewTab(false); PickEntity(id); expanded.Add("terrain"); expanded.Remove("mesh");
        DrawFrame(); WindowShot("editor-terrenos");
        check(scene.Objects("entities").Count(e => e["terrain"] != null) == 4 && gpu!.TriangleCount >= 32768,
            "Reabrir quatro terrenos conectados no renderizador do Editor");
        await runtime.StartAsync(valid);
        var input = new GameInput();
        for (int i = 0; i < 15; i++) await runtime.TickAsync(12, input);
        float y = SceneData.Vec(runtime.Scene.Item("entities", ballId)!["position"]).Y;
        check(y > 0 && y < 9, $"A esfera cai sobre o relevo gerado no Player Windows (Y = {y:0.00})");
        if (!warp) await PublishFile(1, Path.Combine(test!, "Serras-do-Horizonte.html"), valid);
    }
}
