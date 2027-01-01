// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    void SpriteLightChecks()
    {
        int before = assertions;
        var renderer = gpu!;
        var mesh = new JsonObject { ["shape"] = "sprite", ["color"] = "#ffffff", ["opacity"] = .5 };
        var sprite = new JsonObject { ["id"] = "sprite", ["mesh"] = mesh };
        var parent = new JsonObject { ["id"] = "parent" };
        var source = new JsonObject { ["type"] = "global2d", ["color"] = "#800000", ["power"] = 1 };
        var entity = new JsonObject { ["id"] = "global", ["renderLayer"] = 3, ["parent"] = "parent", ["light"] = source };
        var lights = new JsonArray(sprite, parent, entity);
        var level = new JsonObject { ["mode"] = "2D", ["background"] = "#000000", ["entities"] = lights };
        var doc = new JsonObject();
        var camera = new JsonObject { ["projection"] = "orthographic", ["size"] = 3, ["cullingMask"] = 1 };
        var lens = new JsonObject { ["position"] = new JsonArray(0, 0, 5), ["camera"] = camera };
        Color Sample()
        {
            renderer.Render(doc, level, 0, cameraOverride: lens);
            using var frame = renderer.Capture();
            return frame.GetPixel(frame.Width / 2, frame.Height / 2);
        }
        static bool Near(Color a, Color b) =>
            Math.Abs(a.R - b.R) <= 2 && Math.Abs(a.G - b.G) <= 2 && Math.Abs(a.B - b.B) <= 2;
        void ExpectPixel(Color expected, string label)
        {
            var pixel = Sample();
            Check(Near(pixel, expected), $"{label} · {pixel} / {expected}");
        }
        var white = Sample();
        Check(white.G > 60 && white.R > 60, "Sprite sem adesão continua visível");
        mesh["color"] = "#800000";
        var red = Sample();
        Check(red.R > 30 && red.G < 4, "Referência translúcida em vermelho");
        mesh["color"] = "#ffffff";
        mesh["spriteLit"] = true;
        ExpectPixel(red, "Cor linear preserva alfa e ignora a camada de renderização da luz");
        camera["cullingMask"] = 65535;
        ExpectPixel(red, "A máscara da câmera não altera a luz global");
        Check(renderer.LocalLightCount == 0, "Uma Global 2D nunca vira fonte 3D");
        source["spriteLayers"] = new JsonArray();
        ExpectPixel(Color.Black, "Lista vazia não alcança o sprite");
        source["spriteLayers"] = new JsonArray(0);
        ExpectPixel(red, "A camada padrão é zero");
        mesh["spriteLayer"] = -2147483647;
        source["spriteLayers"] = new JsonArray(int.MinValue);
        ExpectPixel(Color.Black, "Camadas vizinhas preservam os 32 bits");
        source["spriteLayers"] = new JsonArray(-2147483647, -2147483647);
        ExpectPixel(red, "A mesma camada não soma duas vezes");
        source["enabled"] = false;
        ExpectPixel(Color.Black, "Luz desativada");
        source["enabled"] = true;
        parent["active"] = false;
        ExpectPixel(Color.Black, "Ancestral inativo");
        parent["active"] = true;
        renderer.Hidden.Add("parent");
        ExpectPixel(Color.Black, "Ancestral oculto no editor");
        renderer.Hidden.Remove("parent");
        source["power"] = .25;
        var other = source.DeepClone().AsObject();
        other["power"] = .75;
        other.Remove("spriteLayers");
        lights.Add(new JsonObject { ["id"] = "all", ["light"] = other });
        ExpectPixel(red, "Soma linear de luz da camada e de todas as camadas");
        renderer.Lighting = false;
        ExpectPixel(white, "Vista sem iluminação mantém a cor original");
        renderer.Lighting = true;
        mesh["spriteLit"] = false;
        ExpectPixel(white, "Sprite comum permanece intacto");
        CheckHarborLights();
        Console.WriteLine($"OK   Luz global de sprites · {assertions - before} verificações");
        CheckLocalSpriteLights();
    }

    void CheckLocalSpriteLights()
    {
        var renderer = gpu!;
        int before = assertions, w = renderer.Width, h = renderer.Height;
        // Um pixel a cada 0,02 unidade, com a origem no centro exato do pixel.
        var camera = new JsonObject { ["projection"] = "orthographic", ["size"] = 6.02, ["cullingMask"] = 1 };
        var lens = new JsonObject { ["position"] = new JsonArray(0, 0, 5), ["camera"] = camera };
        var mesh = new JsonObject { ["shape"] = "sprite", ["color"] = "#ffffff", ["spriteLit"] = true,
            ["spriteSize"] = new JsonArray(11.8, 5.6) };
        var sprite = new JsonObject { ["id"] = "wide", ["mesh"] = mesh };
        var parent = new JsonObject { ["id"] = "rig" };
        var spot = new JsonObject { ["type"] = "spot2d", ["power"] = 1, ["color"] = "#ff0000" };
        var lamp = new JsonObject { ["id"] = "lamp", ["parent"] = "rig", ["light"] = spot };
        var entities = new JsonArray(sprite, parent, lamp);
        var level = new JsonObject { ["mode"] = "2D", ["background"] = "#000000", ["power"] = 0,
            ["entities"] = entities };
        var doc = new JsonObject();
        Bitmap? frame = null;
        void Draw(string? file = null)
        {
            frame?.Dispose();
            renderer.Render(doc, level, 0, cameraOverride: lens);
            frame = renderer.Capture();
            if (file != null) frame.Save(file + ".png", System.Drawing.Imaging.ImageFormat.Png);
        }
        void Pixel(int dx, int dy, int red, int green, int blue, string name)
        {
            var actual = frame!.GetPixel(300 + dx, 150 - dy);
            Check(Math.Abs(actual.R - red) <= 2 && Math.Abs(actual.G - green) <= 2 && Math.Abs(actual.B - blue) <= 2,
                $"{name} · ({dx}, {dy}) {actual} / {red} {green} {blue}");
        }
        try
        {
            renderer.Resize(601, 301);
            Draw("local2d-raio");
            Pixel(0, 0, 255, 0, 0, "Centro de uma placa larga");
            Pixel(125, 0, 188, 0, 0, "Raio padrão 5, metade da energia");
            Pixel(-125, 0, 188, 0, 0, "Círculo completo");
            Pixel(275, 0, 0, 0, 0, "Fora do raio no mesmo sprite");
            Check(renderer.LocalLightCount == 0 && renderer.LightCells == 0, "Luz local 2D sem vaga na grade 3D");
            spot["range"] = 2;
            spot["innerRadius"] = 1;
            spot["falloff2D"] = 0;
            Draw();
            Pixel(40, 0, 255, 0, 0, "Núcleo constante");
            Pixel(75, 0, 137, 0, 0, "Atenuação quadrática");
            spot["falloff2D"] = 1;
            Draw();
            Pixel(75, 0, 219, 0, 0, "Atenuação pela raiz quadrada");
            spot["innerRadius"] = 3;
            spot["outerAngle2D"] = 120;
            spot["innerAngle2D"] = 60;
            Draw("local2d-cone");
            Pixel(0, 95, 255, 0, 0, "Raio interno limitado ao externo");
            Pixel(0, 105, 0, 0, 0, "Corte radial abrupto");
            Pixel(40, 40, 188, 0, 0, "Penumbra linear a 45 graus");
            Pixel(0, -45, 0, 0, 0, "Direção local +Y");
            spot["outerAngle2D"] = 0;
            Draw();
            Pixel(0, 20, 0, 0, 0, "Abertura zero");
            spot["outerAngle2D"] = 90;
            spot.Remove("innerAngle2D");
            parent["position"] = new JsonArray(1, 0, 0);
            parent["rotation"] = new JsonArray(0, 0, 90);
            lamp["position"] = new JsonArray(1, 0, 13);
            Draw();
            Pixel(0, 95, 255, 0, 0, "Pai gira origem e cone sem influência de Z");
            Pixel(0, 105, 0, 0, 0, "Borda angular nítida");
            lamp["rotation"] = new JsonArray(0, 0, -90);
            Draw();
            Pixel(50, 90, 255, 0, 0, "Rotação local compensa a do pai");
            parent["active"] = false;
            Draw();
            Pixel(50, 90, 0, 0, 0, "Pai inativo");
            parent["active"] = true;
            renderer.Hidden.Add("rig");
            Draw();
            Pixel(50, 90, 0, 0, 0, "Pai oculto");
            renderer.Hidden.Remove("rig");
            camera["cullingMask"] = 2;
            Draw();
            Pixel(50, 90, 0, 0, 0, "Câmera exclui o receptor");
            camera["cullingMask"] = 1;
            spot["outerAngle2D"] = 360;
            spot["range"] = 0;
            Draw();
            Pixel(50, 90, 0, 0, 0, "Raio zero");
            spot["range"] = 2;
            spot["spriteLayers"] = new JsonArray(int.MinValue);
            mesh["spriteLayer"] = int.MinValue + 1;
            Draw();
            Pixel(50, 90, 0, 0, 0, "Camada de 32 bits vizinha");
            spot["spriteLayers"] = new JsonArray(int.MinValue + 1, int.MinValue + 1);
            spot["power"] = .25;
            var sky = new JsonObject { ["type"] = "global2d", ["power"] = .25, ["color"] = "#ff00ff" };
            entities.Add(new JsonObject { ["id"] = "base", ["light"] = sky });
            mesh["opacity"] = .5;
            Draw("local2d-soma");
            Pixel(50, 90, 137, 0, 99, "Soma linear sem duplicar camada, preservando alfa");
            Pixel(-200, 0, 99, 0, 99, "Só iluminação global");
            mesh["opacity"] = 1;
            renderer.Shading = SceneShading.Albedo;
            Draw();
            Pixel(50, 90, 255, 255, 255, "Albedo sem contaminação da luz");
            renderer.Shading = SceneShading.Shaded;
            renderer.Lighting = false;
            Draw();
            Pixel(50, 90, 255, 255, 255, "Iluminação desligada na vista");
            renderer.Lighting = true;
            mesh["spriteLit"] = false;
            Draw();
            Pixel(50, 90, 255, 255, 255, "Sprite sem adesão");
            mesh["spriteLit"] = true;
            sky["enabled"] = false;
            spot["enabled"] = false;
            Draw();
            Pixel(50, 90, 0, 0, 0, "Remoção das fontes limpa o quadro");
            // Duas camadas no mesmo lote potencial e cinco fontes para forçar a grade 3D.
            mesh["spriteSize"] = new JsonArray(4, 4);
            sprite["position"] = new JsonArray(-2, 0, 0);
            var right = sprite.DeepClone().AsObject();
            right["id"] = "right";
            right["position"] = new JsonArray(2, 0, 0);
            right["mesh"]!["spriteLayer"] = 7;
            entities.Add(right);
            for (int i = 0; i < 5; i++)
                entities.Add(new JsonObject { ["id"] = $"point{i}", ["position"] = new JsonArray(0, 0, 1),
                    ["light"] = new JsonObject { ["type"] = "point", ["range"] = 5, ["power"] = .1, ["color"] = "#00ff00" } });
            for (int i = 0; i < 10; i++)
            {
                var local = new JsonObject { ["type"] = "spot2d", ["power"] = i is 0 or 9 ? 1 : .0625,
                    ["range"] = 9, ["innerRadius"] = 9, ["color"] = i == 0 ? "#00ff00" : i == 9 ? "#0000ff" : "#ff0000",
                    ["spriteLayers"] = new JsonArray(i == 0 ? 7 : int.MinValue + 1) };
                entities.Add(new JsonObject { ["id"] = $"local{i}", ["light"] = local });
            }
            Draw("local2d-camadas");
            Pixel(-100, 0, 188, 0, 0, "Oito locais válidas em ordem, nona descartada");
            Pixel(100, 0, 0, 255, 0, "Outra camada tem sua própria lista");
            Check(renderer.LocalLightCount == 5 && renderer.LightCells > 0, "Grade 3D independente");
            mesh["shape"] = "box";
            Draw();
            var lit3D = frame!.GetPixel(200, 150);
            Check(lit3D.G > 10 && lit3D.R == 0 && lit3D.B == 0, $"Caixa recebe apenas luz 3D · {lit3D}");
            right["mesh"]!["spriteLit"] = false;
            Draw();
            Check(frame!.GetPixel(200, 150) == lit3D, "Mesmo pixel 3D ao esvaziar a tabela 2D");
            Console.WriteLine($"OK   Luz local 2D · {assertions - before} verificações · caixa {lit3D}");
        }
        finally
        {
            frame?.Dispose();
            renderer.Hidden.Remove("rig");
            renderer.Lighting = true;
            renderer.Shading = SceneShading.Shaded;
            renderer.Resize(w, h);
        }
    }

    void CheckHarborLights()
    {
        var renderer = gpu!;
        var source = JsonNode.Parse(File.ReadAllText("cais.somnium"))!.AsObject();
        var level = source.Objects("scenes").Single();
        var lamps = level.Objects("entities").Where(obj => obj["light"] != null).Select(obj => obj["light"]!).ToArray();
        int width = renderer.Width, height = renderer.Height;
        (int Sky, int Water, int Lantern, int Sail, int Pier) Sample(string? save = null)
        {
            renderer.Render(source, level, 0);
            using var frame = renderer.Capture();
            if (save != null) frame.Save(save + ".png", System.Drawing.Imaging.ImageFormat.Png);
            int Sum(int x, int y)
            {
                var pixel = frame.GetPixel(x * 3 + 1, y * 3 + 1);
                return pixel.R + pixel.G + pixel.B;
            }
            return (Sum(247, 64), Sum(246, 140), Sum(111, 91), Sum(270, 132), Sum(115, 140));
        }
        try
        {
            renderer.Resize(1152, 648);
            var day = Sample("cais");
            lamps[0]["power"] = .08;
            var water = Sample();
            lamps[1]["power"] = .08;
            var night = Sample("cais-noite");
            Console.WriteLine($"Cais · soma RGB no céu, na baía e em uma lanterna · {day} {water} {night}");
            Check(day.Sky > 500 && day.Sky == water.Sky && water.Sky == night.Sky, "Céu sem luz de sprite");
            Check(water.Water * 2 < day.Water && water.Water == night.Water, "O luar afeta a baía");
            Check(night.Lantern * 2 < water.Lantern && water.Lantern == day.Lantern, "Luz das lanternas independente");
            lamps[0]["power"] = 1;
            lamps[1]["power"] = 1;
            Check(Sample() == day, "Intensidades originais restauradas");
            lamps[2]["power"] = 0;
            var off = Sample();
            Check(day.Sail > off.Sail + 50 && day.Water == off.Water && day.Lantern == off.Lantern && day.Sky == off.Sky,
                $"Luz do mastro restrita à vela · {day} / {off}");
            // Ilumine a vela em uma região da própria textura da baía.
            // A lanterna e o céu são outras camadas. A água do cais usa a mesma.
            lamps[0]["power"] = .25;
            var dim = Sample("cais-local-antes");
            var light = new JsonObject { ["type"] = "spot2d", ["power"] = 1.6, ["color"] = "#ffbc6b",
                ["range"] = 2.8, ["innerRadius"] = .4, ["spriteLayers"] = new JsonArray(1) };
            var boat = new JsonObject { ["id"] = "luz-do-barco", ["position"] = new JsonArray(3.7, -1.2, 1), ["light"] = light };
            level["entities"]!.AsArray().Add(boat);
            var warm = Sample("cais-local");
            Check(warm.Sail > dim.Sail + 120 && warm.Water > dim.Water && warm.Pier == dim.Pier,
                $"Iluminação parcial de uma textura larga · {dim} / {warm}");
            Check(warm.Sky == dim.Sky && warm.Lantern == dim.Lantern, "Outras camadas do Cais preservadas");
            boat["position"] = new JsonArray(-3.5, -1.5, 1);
            var moved = Sample();
            Check(moved.Sail == dim.Sail && moved.Pier > dim.Pier, "Luz em movimento sem resíduos no sprite");
            Console.WriteLine($"Cais local · soma RGB na vela {dim.Sail} → {warm.Sail} → {moved.Sail}, no cais {dim.Pier} → {warm.Pier} → {moved.Pier}");
        }
        finally { renderer.Resize(width, height); }
    }
}
