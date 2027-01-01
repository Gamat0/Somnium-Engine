// SPDX-License-Identifier: MIT
using System.Drawing.Imaging;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    static void SkyboxChecks(string root)
    {
        string input = Path.Combine("fixtures", "Sol.unity");
        File.WriteAllText(input, """
            --- !u!104 &1
            RenderSettings:
              m_SkyboxMaterial: {fileID: 10304, guid: 0000000000000000f000000000000000, type: 0}
              m_Sun: {fileID: 302}
            --- !u!1 &100
            GameObject:
              m_Name: Cam
            --- !u!4 &101
            Transform:
              m_GameObject: {fileID: 100}
            --- !u!20 &102
            Camera:
              m_GameObject: {fileID: 100}
              m_ClearFlags: 1
            --- !u!1 &200
            GameObject:
              m_Name: Luz mais forte
            --- !u!4 &201
            Transform:
              m_GameObject: {fileID: 200}
            --- !u!108 &202
            Light:
              m_GameObject: {fileID: 200}
              m_Type: 1
              m_Intensity: 5
            --- !u!1 &300
            GameObject:
              m_Name: Principal
            --- !u!4 &301
            Transform:
              m_GameObject: {fileID: 300}
              m_LocalRotation: {x: 0, y: 1, z: 0, w: 0}
            --- !u!108 &302
            Light:
              m_GameObject: {fileID: 300}
              m_Type: 1
              m_Intensity: 2
            """);
        var (plan, _) = Task.Run(() => ConvertPackage(root, [input])).GetAwaiter().GetResult();
        var imported = plan.Scenes.Single();
        Check(imported.S("sky") == "skybox" && imported.Item("entities", imported.S("sun")).S("name") == "Principal",
            "RenderSettings.m_Sun aponta para o componente Light, mesmo se outra luz for mais intensa.");
        const int w = 480, h = 270;
        using var view = new DirectView { Visible = false, Size = new(w,h) };
        foreach (bool warp in new[] { false, true })
        {
            var project = new JsonObject();
            var scene = JsonNode.Parse("""
                {"id":"test","name":"Skybox","mode":"3D","camera":"cam","sky":"skybox",
                 "sunSize":6,"skyExposure":-1.5,"skyClouds":0,"background":"#000000",
                 "entities":[
                   {"id":"cam","camera":{"fov":60,"projection":"perspective"}},
                   {"id":"sol","position":[5,25,1],"rotation":[-12,-160,0],
                    "light":{"type":"sun","power":2,"color":"#ffffff","shadows":true}},
                   {"id":"pai","rotation":[0,40,0],"scale":[-3,0.5,9]},
                   {"id":"forte","renderLayer":2,"active":false,"rotation":[-12,160,0],
                    "light":{"type":"sun","power":4,"color":"#ffffff"}},
                   {"id":"hud","camera":{"renderType":"overlay","cullingMask":4,"backgroundColor":"#ff00ff"}}
                 ]}
                """)!.AsObject();
            var cam = scene.Item("entities", "cam")!;
            var lens = cam["camera"]!;
            var sun = scene.Item("entities", "sol")!;
            var lamp = sun["light"]!;
            var parent = scene.Item("entities", "pai")!;
            var second = scene.Item("entities", "forte")!;
            using var gpu = new SceneRenderer(view.Handle, w,h,Path.Combine(Root,"Shaders"),warp);
            string label = "Skybox-" + (warp ? "WARP-" : "GPU-");
            Bitmap Draw(string key, bool preview = false)
            {
                gpu.Render(project,scene,0,null,preview ? cam : null);
                var pixels = gpu.Capture();
                pixels.Save(label + key + ".png", ImageFormat.Png);
                return pixels;
            }
            double Disc(string key, double x, double y = 82, bool preview = false)
            {
                using var frame = Draw(key, preview);
                int n = 0;
                double sumX = 0, sumY = 0;
                for (int j=0; j<h; ++j)
                    for (int i=0; i<w; ++i)
                    {
                        var c = frame.GetPixel(i,j);
                        if (c.R < 235 || c.G < 235 || c.B < 235) continue;
                        n++; sumX += i + .5; sumY += j + .5;
                    }
                Check(x < 0 ? n == 0 : n > 0 && Math.Abs(sumX/n-x)<1.5 && Math.Abs(sumY/n-y)<1.5,
                    label + key + $" disco em {sumX/n:0.0}, {sumY/n:0.0} com {n} pixels");
                return n;
            }
            double count = Disc("Esquerda",155);
            cam["position"] = new JsonArray(30,42,-50);
            sun["position"] = new JsonArray(-234,400,22);
            Check(count == Disc("Translacao",155, preview:true), "Translação do observador e da luz.");
            sun["rotation"] = new JsonArray(-12,160,0);
            Disc("Direita",325);
            sun["parent"] = "pai";
            Disc("Heranca",155);
            parent["active"] = false;
            Disc("Inativa",-1);
            parent["active"] = true;
            second["active"] = true;
            Disc("Automatica",325);
            scene["sun"] = "sol";
            Disc("Escolhida",155);
            lamp["enabled"] = false;
            Disc("ComponenteInativo",325);
            lamp["enabled"] = true;
            lens["cullingMask"] = 4;
            Disc("Mascara",325);
            lens["cullingMask"] = 1;
            lens["cameraStack"] = new JsonArray("hud");
            Disc("Pilha",155);
            lens.AsObject().Remove("cameraStack");
            lens["projection"] = "orthographic";
            lens["size"] = 100;
            Disc("Ortografica",155);
            lens["projection"] = "perspective";
            lamp["color"] = "#ff0000";
            using (var red = Draw("Vermelho"))
            {
                var c = red.GetPixel(155,82);
                Check(c.R > 240 && c.G < 150, "Cor da direcional " + c);
            }
            lamp["color"] = "#ffffff";
            lamp["power"] = 0;
            Disc("Apagada",-1);
            lamp["power"] = 2;
            scene["sunSize"] = 3;
            Check(Disc("Pequeno",155) < count*.35, "Diâmetro angular do sol");
            scene["sunSize"] = 0;
            Disc("Oculto",-1);
            scene["sunSize"] = 6;
            cam["rotation"] = new JsonArray(0,20,0);
            Disc("Camera",240,85);
            cam["rotation"] = new JsonArray(0,0,0);
            sun["rotation"] = new JsonArray(28,160,0);
            Disc("Noite",-1);
            lamp["power"] = 0;
            using (var dark = Draw("NoiteApagada"))
                Check(dark.GetPixel(240,80).B < 80, "O céu continua noturno com a potência em zero.");
            lamp["power"] = 2;
            lamp["color"] = "#000000";
            using (var black = Draw("NoitePreta"))
                Check(black.GetPixel(240,80).B < 80, "O céu continua noturno com o sol preto.");
            lamp["color"] = "#ffffff";
            sun["rotation"] = new JsonArray(-12,160,0);
            gpu.ShowSky = false;
            Disc("Fundo",-1);
            gpu.ShowSky = true;
            using var png = new Bitmap(128,64);
            using (var g = Graphics.FromImage(png))
            {
                g.Clear(Color.Lime);
                g.FillRectangle(Brushes.Blue,0,32,128,32);
                g.FillRectangle(Brushes.Red,80,0,32,64);
            }
            using var data = new MemoryStream();
            png.Save(data, ImageFormat.Png);
            project["assets"] = new JsonArray(new JsonObject { ["id"]="map", ["kind"]="image",
                ["data"]="data:image/png;base64," + Convert.ToBase64String(data.ToArray()) });
            scene["skyImage"] = "map";
            scene["skyExposure"] = 0;
            scene["sunSize"] = 0;
            using (var pano = Draw("Panorama"))
                Check(pano.GetPixel(240,80).G > 250 && pano.GetPixel(240,190).B > 250, "Orientação vertical do panorama");
            scene["skyRotation"] = 90;
            using (var rotated = Draw("Giro"))
                Check(rotated.GetPixel(240,135).R > 250, "Giro do panorama");
            scene["sunSize"] = 6;
            Disc("PanoramaSol",155);
            scene.Remove("skyImage");
            project["shadows"] = true;
            scene["power"] = .15;
            cam["position"] = new JsonArray(0,1.7,6);
            sun.Remove("parent");
            scene.A("entities").Add(JsonNode.Parse("""
                {"id":"piso","position":[0,-0.1,0],"scale":[32,0.2,32],
                 "mesh":{"shape":"box","color":"#ffffff","roughness":1,"receive":true}}
                """));
            scene.A("entities").Add(JsonNode.Parse("""
                {"id":"cubo","position":[0,0.5,0],"scale":[1,1,1],
                 "mesh":{"shape":"box","color":"#d87c39","roughness":1,"cast":true}}
                """));
            foreach (var sign in new[] {-1,1})
            {
                sun["rotation"] = new JsonArray(-12,sign*160,0);
                using var img = Draw("Sombra" + sign);
                int light = img.GetPixel(240+sign*36,230).G;
                int shadow = img.GetPixel(240-sign*36,230).G;
                Check(gpu.ShadowBatches>0 && light > shadow + 15, label + $"sombra oposta ao sol {sign} • {light} / {shadow}");
                var floor = Enumerable.Range(0, 90).Select(i => (int)img.GetPixel(240+sign*(60+i),230).G).ToArray();
                Check(floor.Max()-floor.Min() < 6, label + $"faixas na parte iluminada do piso: {floor.Min()} a {floor.Max()}");
            }
        }
        Console.WriteLine("Skybox Direct3D 12 • seleção, rotação, câmera, panorama e sombras na GPU e no WARP OK.");
    }
}
