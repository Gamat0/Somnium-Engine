// SPDX-License-Identifier: MIT
using System.Drawing.Imaging;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    static JsonObject ScreenMaterial(string key, string op) => new()
    {
        ["id"] = key, ["name"] = key,
        ["graph"] = new JsonObject
        {
            ["output"] = "out",
            ["nodes"] = new JsonArray(
                new JsonObject { ["id"] = "source", ["op"] = "base", ["x"] = 0, ["y"] = 0 },
                new JsonObject { ["id"] = "out", ["op"] = op, ["a"] = "source", ["x"] = 160, ["y"] = 0 })
        }
    };

    static void ImportedScreens(JsonObject project)
    {
        // A entrada vermelha permite prever 1-t, t, t em RGB linear para o
        // material de inversão. A curva sRGB só entra depois do último passe.
        var materials = project.Objects("materials").ToDictionary(m => m.S("name"));
        string Id(string name) => materials[name].S("id");
        File.WriteAllText("Fullscreen-Importado.json", project.A("materials").ToJsonString());
        using var view = new DirectView { Visible = false, Size = new(192,128) };
        foreach (bool warp in new[] { false, true })
        {
            var lens = new JsonObject { ["backgroundColor"] = "#ff0000" };
            var cam = new JsonObject { ["id"] = "cam", ["active"] = true, ["camera"] = lens };
            var world = new JsonObject { ["entities"] = new JsonArray(cam), ["camera"] = "cam", ["id"] = "lab" };
            using var gpu = new SceneRenderer(view.Handle,192,128,Path.Combine(Root,"Shaders"),warp);
            foreach (var (key, rgb) in new[] { ("Fraco", (237,108,108)), ("Forte", (63,249,249)), ("Basico", (204,91,91)) })
            {
                lens["screenPasses"] = new JsonArray(new JsonObject { ["material"] = Id(key) });
                gpu.Render(project,world,0);
                using var frame = gpu.Capture();
                var c = frame.GetPixel(96,64);
                string title = "Fullscreen-" + (warp ? "WARP" : "GPU") + "-Importado-" + key;
                frame.Save(title + ".png", ImageFormat.Png);
                Check(gpu.ScreenPassCount == 1 && Math.Abs(c.R-rgb.Item1) <= 4 && Math.Abs(c.G-rgb.Item2) <= 4 &&
                    Math.Abs(c.B-rgb.Item3) <= 4,title + " " + c);
            }
        }
        Console.WriteLine("Fullscreen URP • cor da câmera + materiais importados na GPU e no WARP OK.");
    }

    static void ScreenChecks()
    {
        using var view = new DirectView { Visible = false, Size = new(192,128) };
        foreach (bool warp in new[] { false, true })
        {
            string prefix = warp ? "Passe-WARP-" : "Passe-GPU-";
            using var gpu = new SceneRenderer(view.Handle, 192,128,Path.Combine(Root,"Shaders"),warp);
            var project = new JsonObject();
            var materials = new JsonArray(ScreenMaterial("inv","invert"), ScreenMaterial("gray","gray"),
                ScreenMaterial("red","x"), ScreenMaterial("coord","uv"));
            project["materials"] = materials;
            var world = JsonNode.Parse("""
                {"id":"main","name":"Tela","background":"#000000","camera":"camera","entities":[
                    {"id":"camera","active":true,"position":[0,0,10],"camera":{"size":6,"backgroundColor":"#ff0000"}}
                ]}
                """)!.AsObject();
            var camera = world.Objects("entities").Single();
            var lens = camera["camera"]!.AsObject();
            JsonArray Passes(params string[] ids)
            {
                var list = new JsonArray();
                foreach (string id in ids) list.Add(new JsonObject { ["material"] = id });
                lens["screenPasses"] = list;
                return list;
            }
            void Test(string key, int count, int r, int g, int b, bool preview = false)
            {
                gpu.Render(project,world,1.25,null,preview ? camera : null);
                using var frame = gpu.Capture();
                var color = frame.GetPixel(96,64);
                frame.Save(prefix + key + ".png", ImageFormat.Png);
                Check(Math.Abs(color.R-r) < 5 && Math.Abs(color.G-g) < 5 && Math.Abs(color.B-b) < 5 &&
                    gpu.ScreenPassCount == count, prefix + key + " " + color + " passes " + gpu.ScreenPassCount);
                if (key == "UV")
                    Check(Math.Abs(frame.GetPixel(96,16).G - 100) < 5, "UV com origem superior esquerda.");
            }
            var inv = Passes("inv")[0]!;
            Test("negativo",1,0,255,255);
            inv["intensity"] = .5;
            Test("meia",1,188,188,188);
            Check(gpu.ScreenProgramCount == 1, "Alterar intensidade sem recompilar HLSL.");
            inv["enabled"] = false;
            Test("off",0,255,0,0);
            Passes("ausente","gray","red");
            Test("cinza",2,127,127,127);
            Passes("red","gray");
            Test("ordem",2,255,255,255);
            Passes("red","gray","inv","inv");
            Test("quatro",4,255,255,255);
            Test("cena",0,255,0,0,true);
            lens["postProcessing"] = false;
            Test("pos-off",0,255,0,0);
            lens["postProcessing"] = true;
            gpu.ShowEffects = false;
            Test("preview-off",0,255,0,0);
            gpu.ShowEffects = true;
            lens["fxaa"] = true;
            Passes("coord");
            Test("UV",1,188,188,0);
            gpu.ReloadShaders();
            Check(gpu.ScreenProgramCount == 0, "Limpar os programas ao recarregar.");
            Test("recarregar",1,188,188,0);
            gpu.ClearResources();
            Test("limpar",1,188,188,0);
            materials[3]!["graph"] = ScreenMaterial("novo","gray")["graph"]!.DeepClone();
            Test("editar",1,127,127,127);
            var bad = ScreenMaterial("ciclo","invert");
            bad["graph"]!["nodes"]![1]!["a"] = "out";
            materials.Add(bad);
            Passes("ciclo","inv");
            int notices = 0;
            gpu.Warning += _ => notices++;
            Test("ciclo",1,0,255,255);
            Check(notices == 1, "Uma falha em um grafo não deve apagar os outros passes.");
            Passes();
            Test("remover",0,255,0,0);
            // Em luz linear, vermelho passa a (0.5, 0.216, 0.216). O degrau inclui a igualdade.
            var math = JsonNode.Parse("""
                {"id":"math","name":"Math","graph":{"output":"n8","nodes":[
                  {"id":"n0","op":"base","x":0,"y":0},
                  {"id":"n1","op":"number","x":180,"y":0,"value":0.25},
                  {"id":"n2","op":"subtract","x":360,"y":0,"a":"n1","b":"n0"},
                  {"id":"n3","op":"abs","x":540,"y":0,"a":"n2"},
                  {"id":"n4","op":"number","x":720,"y":0,"value":0.5},
                  {"id":"n5","op":"min","x":900,"y":0,"a":"n3","b":"n4"},
                  {"id":"n6","op":"number","x":1080,"y":0,"value":0.3},
                  {"id":"n7","op":"max","x":1260,"y":0,"a":"n5","b":"n6"},
                  {"id":"n8","op":"smooth","x":1440,"y":0,"a":"n7"},
                  {"id":"n9","op":"step","x":1620,"y":0,"a":"n4","b":"n8"}
                ]}}
                """)!;
            materials.Add(math);
            Passes("math");
            Test("math",1,188,128,128);
            math["graph"]!["output"] = "n9";
            Test("degrau",1,255,0,0);
            math["graph"]!["nodes"]![1]!["value"] = .8;
            Test("parametro",1,0,255,255);
            Console.WriteLine(prefix + "18 quadros, HLSL, recarga, intensidade linear, UV e recuperação OK.");
        }
    }
}
