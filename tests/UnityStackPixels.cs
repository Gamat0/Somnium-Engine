// SPDX-License-Identifier: MIT
using System.Drawing.Imaging;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    static void StackPixels(JsonObject valid)
    {
        var original = valid.Objects("scenes").Single(s => s.S("name") == "Pilha-URP");
        using var view = new DirectView { Visible = false, Size = new(384, 256) };
        foreach (bool warp in new[] { false, true })
        {
            var scene = original.DeepClone().AsObject();
            JsonObject Node(string name) => scene.Objects("entities").Single(o => o.S("name") == name);
            JsonObject Lens(string name) => Node(name)["camera"]!.AsObject();
            string Id(string name) => Node(name).S("id");
            string prefix = "Pilha-URP-" + (warp ? "WARP" : "GPU") + "-Unity-";
            using var gpu = new SceneRenderer(view.Handle, 384, 256, Path.Combine(Root, "Shaders"), warp);
            void Pixel(Color c, int r, int g, int b, string key) =>
                Check(Math.Abs(c.R - r) < 12 && Math.Abs(c.G - g) < 12 && Math.Abs(c.B - b) < 12,
                    prefix + key + " RGB esperado " + r + "," + g + "," + b + " obtido " + c);
            void Frame(string key, int cameras, int r, int g, int b, JsonObject? preview = null, bool border = true)
            {
                gpu.Render(valid, scene, 0, null, preview);
                using var frame = gpu.Capture();
                frame.Save(prefix + key + ".png", ImageFormat.Png);
                Check(gpu.RenderedCameras == cameras, prefix + key + " câmeras " + gpu.RenderedCameras);
                Pixel(frame.GetPixel(192, 128), r, g, b, key);
                if (!border) return;
                Pixel(frame.GetPixel(80, 128), 255, 0, 0, key + " borda");
                Pixel(frame.GetPixel(4, 128), 0, 0, 0, key + " fundo");
            }
            var lens = Lens("Base");
            var hud = Lens("HUD");
            var weapon = Lens("Arma");
            var map = Lens("Mapa");
            Frame("inicio", 3, 0, 255, 0);
            // O passe da Base deve ver todas as camadas e executar uma única vez.
            valid.A("materials").Add(ScreenMaterial("screen-inv", "invert"));
            lens["screenPasses"] = new JsonArray(new JsonObject { ["material"] = "screen-inv" });
            lens["postProcessing"] = true;
            lens["fxaa"] = true;
            Frame("negativo", 3, 255, 0, 255, border: false);
            lens["screenPasses"]![0]!["intensity"] = .5;
            Frame("parcial", 3, 188, 188, 188, border: false);
            lens["screenPasses"]![0]!["intensity"] = 1;
            lens["postProcessing"] = false;
            hud["screenPasses"] = lens["screenPasses"]!.DeepClone();
            hud["postProcessing"] = true;
            Frame("sem-efeito-overlay", 3, 0, 255, 0);
            valid.A("materials").RemoveAt(valid.A("materials").Count - 1);
            lens.Remove("screenPasses");
            hud.Remove("screenPasses");
            gpu.InspectCommands = true;
            Frame("eventos", 3, 0, 255, 0);
            var events = gpu.DrawEvents.Where(e => e.Name.StartsWith("Alvo ")).ToArray();
            Check(events.Select(e => e.Name).SequenceEqual(["Alvo Base", "Alvo HUD", "Alvo Arma"]) &&
                events.All(e => e.Stage.StartsWith(e.Name[5..] + " · ")) &&
                gpu.DrawEvents.Select(e => e.Number).SequenceEqual(Enumerable.Range(1, gpu.DrawEvents.Count)),
                "Depurador deve registrar as camadas em ordem.");
            gpu.CommandLimit = events[0].Number;
            Frame("limite", 3, 255, 0, 0);
            Check(gpu.DrawCount == gpu.CommandLimit && gpu.DrawEvents.Count >= 3, "Limite global do depurador.");
            gpu.CommandLimit = -1;
            gpu.InspectCommands = false;
            hud["enabled"] = false;
            Frame("preservar", 2, 255, 0, 0);
            weapon["clearDepth"] = true;
            Frame("limpar", 2, 0, 0, 255);
            hud["enabled"] = true;
            Frame("ordem", 3, 0, 0, 255);
            lens["cameraStack"] = new JsonArray(Id("Arma"), Id("HUD"), Id("Mapa"));
            Frame("inverter", 3, 0, 255, 0);
            // CorMapa.mat exporta Color.yellow como #ffeb04.
            map["enabled"] = true;
            Frame("mapa", 4, 255, 235, 4);
            lens["postProcessing"] = true;
            lens["fxaa"] = true;
            Frame("fxaa", 4, 255, 235, 4);
            Frame("cena", 1, 255, 0, 0, Node("Base"));
            Frame("retorno", 4, 255, 235, 4);
            lens["cameraStack"] = new JsonArray("ausente", Id("Base"), Id("Arma"), Id("Arma"), Id("Mapa"));
            Frame("referencias", 3, 255, 235, 4);
            Node("Mapa")["parent"] = Id("HUD");
            Node("Mapa")["position"] = new JsonArray(0, 0, 0);
            Node("HUD")["position"] = new JsonArray(1.25, 0, 10);
            Frame("pai", 3, 0, 0, 255);
            Node("HUD")["active"] = false;
            Frame("inativo", 2, 0, 0, 255);
            lens["enabled"] = false;
            weapon["renderType"] = "base";
            Frame("substituta", 1, 0, 0, 255, border: false);
            weapon["enabled"] = false;
            Frame("sem-camera", 0, 0, 0, 0, border: false);
            Console.WriteLine(prefix + "pilha, profundidade, máscara, ordem, depurador, FXAA, hierarquia e troca aprovados.");
        }
    }
}
