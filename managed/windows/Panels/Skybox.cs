// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    // A barra de Cena sempre oferece acesso ao ambiente, inclusive com o
    // Inspetor fixado em outro objeto ou a Hierarquia recolhida.
    void SolarMenu() => MenuAt(SolarActions());
    List<(string Label, Action Run)> SolarActions()
    {
        var actions = new List<(string, Action)>();
        if (CanEdit)
        {
            actions.Add(("Luzes e efeitos…", OpenEffects));
            actions.Add(("Ambiente da cena", () =>
            {
                // Abaixo de 1270 px a aula compartilha o espaço do Inspetor.
                showInspector = true;
                if (space.Width < 1270 && lesson >= 0) showLessons = false;
                LayoutEditor();
                inspectLocked = false; expanded.Add("sceneSky"); PickEntity("");
            }));
            if (scene.S("sky") != "skybox") actions.Add(("Ativar Skybox", () => Change(() =>
            {
                scene["sky"] = "skybox";
                sceneSky = true;
            })));
            if (scene.Item("entities", gpu?.SunId ?? "") is { } solar)
                actions.Add(("Selecionar luz   /   " + solar.S("name"), () =>
                {
                    expanded.Add("light");
                    PickEntity(solar.S("id"));
                    currentTool = SceneTool.Rotate;
                    needsFrame = true;
                }));
            if (ActiveEntity is { } owner && owner["light"].S("type") == "sun" &&
                (scene.S("sun") != owner.S("id") || scene.S("sky") != "skybox"))
                actions.Add(("Usar seleção como sol", () => Change(() =>
                {
                    scene["sky"] = "skybox";
                    scene["sun"] = owner.S("id");
                    sceneSky = true;
                })));
            if (scene.S("sun") != "") actions.Add(("Usar sol automático", () => Change(() => scene.Remove("sun"))));
            actions.Add(("Criar sol direcional", CreateSkySun));
            actions.Add(("Volumes e pós-processamento…", OpenVolumes));
        }
        actions.Add((sceneLight ? "✓   Iluminação da cena" : "     Iluminação da cena",
            () => { sceneLight = !sceneLight; needsFrame = true; }));
        actions.Add((sceneSky ? "✓   Céu da cena" : "     Céu da cena",
            () => { sceneSky = !sceneSky; needsFrame = true; }));
        return actions;
    }
    void CreateSkySun()
    {
        if (!CanEdit) return;
        if (scene.A("entities").Count >= 8192) { Log("A cena já possui 8.192 objetos.", true); return; }
        var entity = Catalog["entity"]!.DeepClone().AsObject();
        var light = Catalog["defaults"]!["light"]!.DeepClone().AsObject();
        light["type"] = "sun"; light["power"] = 2; light["shadows"] = true;
        light["color"] = "#fff1dc"; light["aimFromRotation"] = true;
        entity["light"] = light;
        string name = "Sol";
        var names = scene.Objects("entities").Select(o => o.S("name")).ToHashSet();
        for (int n = 2; names.Contains(name); n++) name = "Sol " + n;
        entity["name"] = name; entity["id"] = Id();
        entity["position"] = new JsonArray(0, 2.5, 0);
        entity["rotation"] = new JsonArray(-10, -159, 0);
        Change(() =>
        {
            scene.A("entities").Add(entity);
            scene["sky"] = "skybox";
            scene["sun"] = selected = entity.S("id");
            sceneSky = sceneLight = true; currentTool = SceneTool.Rotate;
            search.Clear();
        });
    }
    void SkyboxRows(Rows rows)
    {
        void Mode(string mode) => Change(() =>
        {
            scene["sky"] = mode;
            if (mode == "skybox") sceneSky = true;
        });
        rows.Choice("Céu", scene.S("sky") switch { "lagoon" => "Lagoa", "skybox" => "Skybox", _ => "Cor sólida" },
            () => MenuAt([("Cor sólida", () => Mode("clear")), ("Lagoa", () => Mode("lagoon")), ("Skybox", () => Mode("skybox"))]));
        if (scene.S("sky") != "skybox") return;

        void Assign(string key, string id) => Change(() =>
        {
            if (id == "") scene.Remove(key);
            else scene[key] = id;
        });
        void Slider(string label, string key, double initial, double min, double max) =>
            rows.ScaleAt(rows.CaptionRow(label), label, scene.N(key, initial), min, max, v => Change(() => scene[key] = v));
        var lights = scene.Objects("entities").Where(o => o["light"].S("type") == "sun").ToList();
        var images = project.Objects("assets").Where(a => a.S("kind") == "image");
        var selected = lights.FirstOrDefault(o => o.S("id") == scene.S("sun"));
        var panorama = images.FirstOrDefault(a => a.S("id") == scene.S("skyImage"));
        rows.Choice("Sol", selected.S("name", "Automático"), () => MenuAt(lights.Select(o =>
            (o.S("name"), (Action)(() => Assign("sun", o.S("id"))))).Prepend(("Automático", () => Assign("sun", "")))),
            "O modo automático usa a direcional ativa mais intensa.");
        var source = selected ?? lights.FirstOrDefault(o => o.S("id") == gpu?.SunId) ?? lights.FirstOrDefault();
        if (source == null) rows.Button("Criar sol direcional", CreateSkySun, "sun");
        else rows.Button("Selecionar luz   /   " + source.S("name"), () =>
        {
            currentTool = SceneTool.Rotate;
            PickEntity(source.S("id"));
        }, "sun");
        Slider("Diâmetro (°)", "sunSize", 2.5, 0, 20);
        rows.Choice("Panorama", panorama.S("name", "Céu procedural"), () => MenuAt(images.Select(a =>
            (a.S("name"), (Action)(() => Assign("skyImage", a.S("id"))))).Prepend(("Céu procedural", () => Assign("skyImage", "")))
            .Append(("Importar imagem…", ImportFile))), "Imagem equirretangular de 360° no formato 2:1.");
        if (panorama != null) Slider("Giro (°)", "skyRotation", 0, -360, 360);
        else Slider("Nuvens", "skyClouds", .48, 0, 1);
        Slider("Bruma", "skyHaze", .35, 0, 1);
        Slider("Exposição (EV)", "skyExposure", 0, -4, 4);
        rows.Swatch(rows.CaptionRow("Tonalidade"), "Tonalidade", scene.S("skyTint", "#ffffff"), v => Change(() => scene["skyTint"] = v));
        rows.Button("Luzes e efeitos", OpenEffects, "sun");
    }
}
