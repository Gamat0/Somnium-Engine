// SPDX-License-Identifier: MIT
using System.Drawing;
using System.Text.Json.Nodes;

namespace Somnium.Windows;

internal static class SolarShadowChecks
{
    // A fonte é independente do grupo. Só o enquadramento, a parede e a caixa se deslocam.
    internal static void Run(SceneRenderer renderer, Action<bool, string> check)
    {
        var project = new JsonObject { ["shadows"] = true };
        var scene = JsonNode.Parse("""
            {"power":0,"mode":"3D","background":"#000000","camera":"eye","sun":"sun","entities":[
              {"id":"eye","parent":"group","position":[0,0,8],"camera":{"projection":"orthographic","size":4,"cullingMask":1}},
              {"id":"wall","parent":"group","scale":[8,4,1],"mesh":{"shape":"plane","cast":false,"roughness":1}},
              {"id":"box","parent":"group","position":[-1,0,1.25],"scale":[0.44,0.95,0.24],"mesh":{"shape":"box","cast":true}},
              {"id":"sun","rotation":[0,-38.65981,0],"light":{"type":"sun","color":"#ffffff","power":2,"shadows":true}},
              {"id":"group"}
            ]}
            """)!.AsObject();
        var nodes = scene["entities"]!;
        var eye = nodes[0]!;
        var lamp = nodes[3]!["light"]!;
        var group = nodes[4]!.AsObject();
        int beforeW = renderer.Width, beforeH = renderer.Height;
        bool frustum = renderer.FrustumCulling;
        (int Center, int Side) Sample(string label)
        {
            renderer.Render(project, scene, 0);
            using Bitmap image = renderer.Capture();
            var center = image.GetPixel(160, 100).R;
            var side = image.GetPixel(160, 138).R;
            Console.WriteLine($"Sombras · {label} · centro {center}, lateral {side}");
            return (center, side);
        }
        void Occluded(string label)
        {
            var (center, side) = Sample(label);
            check(center <= 5 && side > 100, $"{label} · oclusão {center} e luz lateral {side}");
        }
        try
        {
            renderer.Resize(321, 201);
            Occluded("Origem");
            group["position"] = new JsonArray(84, -27, 125);
            Occluded("Sol e câmera transladada");
            // O receptor permanece no mundo. Alinhe a leitura ao deslocamento
            // de um pixel da câmera para medir a estabilidade da borda.
            int[] reference = new int[35];
            int largestDelta = 0;
            for (int step = 0; step <= 6; ++step)
            {
                eye["position"] = new JsonArray(step * 4f / 201, 0, 8);
                renderer.Render(project, scene, 0);
                using var image = renderer.Capture();
                for (int i = 0; i < reference.Length; ++i)
                {
                    int sample = image.GetPixel(160 + i - step, 100).R;
                    if (step == 0) reference[i] = sample;
                    else largestDelta = Math.Max(largestDelta, Math.Abs(reference[i] - sample));
                }
            }
            check(reference[0] <= 5 && reference[^1] > 100 && largestDelta <= 3,
                $"Variação máxima na borda solar em movimento de câmera · {largestDelta}");
            eye["position"] = new JsonArray(0, 0, 8);
            lamp["hardShadows"] = true;
            Occluded("Sol rígido");
            renderer.FrustumCulling = false;
            Occluded("Sem descarte de câmera");
            eye["camera"]!["renderShadows"] = false;
            check(Sample("Câmera sem sombras").Center > 100, "A câmera ainda pode desligar as sombras");
            eye["camera"]!["renderShadows"] = true;
            eye["position"] = new JsonArray(0, 0, 90);
            Occluded("Ortográfica distante");
            var entities = nodes.AsArray();
            entities.Add(JsonNode.Parse("""
                {"id":"edge","parent":"group","position":[3.08,0,87],"scale":[0.08,0.08,0.08],"mesh":{"shape":"box","cast":false}}
                """));
            Occluded("Objeto próximo na margem mantém a sombra do centro");
            entities.RemoveAt(entities.Count - 1);
            eye["position"] = new JsonArray(0, 0, 8);
            eye["camera"]!["projection"] = "perspective";
            eye["camera"]!["fov"] = 28;
            Occluded("Perspectiva transladada");
            group["position"] = new JsonArray(-53, 31, -92);
            Occluded("Mudança de região");
            group.Remove("position");
            Occluded("Retorno à origem");

            // O ponto emissor segue a transformação completa. A mira segue somente a rotação.
            eye["camera"]!["projection"] = "orthographic";
            entities.Add(JsonNode.Parse("""
                {"id":"holder","position":[-2,0,2.5]}
                """));
            nodes[3]!["parent"] = "holder";
            lamp["type"] = "spot";
            lamp["spotAngle"] = 24;
            lamp["range"] = 8;
            lamp["power"] = 20;
            nodes[2]!["active"] = false;
            var direct = Sample("Mira do holofote");
            check(direct.Center > 100 && direct.Side == 0, "Centro e limite do cone estreito");
            nodes[5]!["scale"] = new JsonArray(.2, 3, 4);
            check(Sample("Escala desigual") == direct, "Escala desigual mantém a mira");
            nodes[5]!["scale"] = new JsonArray(1, 1, -1);
            check(Sample("Escala negativa") == direct, "Reflexão do pai mantém a mira");
            nodes[2]!["active"] = true;
            check(Sample("Holofote ocluído").Center <= 5, "Projeção acompanha a direção real do cone");
            lamp["shadows"] = false;
            check(Sample("Holofote sem mapa") == direct, "Caminho direto usa a mesma mira");
            CheckDepth(renderer, check);
        }
        finally
        {
            renderer.FrustumCulling = frustum;
            renderer.Resize(beforeW, beforeH);
        }
    }

    static void CheckDepth(SceneRenderer renderer, Action<bool, string> check)
    {
        var scene = JsonNode.Parse("""
            {"mode":"3D","background":"#0000ff","camera":"main","entities":[
              {"id":"main","position":[0,0,10],"camera":{"projection":"orthographic","size":4,"cullingMask":1,"cameraStack":["over"]}},
              {"id":"over","position":[0,0,10],"camera":{"renderType":"overlay","projection":"orthographic","size":4,"cullingMask":2}},
              {"id":"near","position":[-0.5,0,8],"scale":[2,2,1],"mesh":{"shape":"plane","color":"#ff0000","unlit":true}},
              {"id":"far","position":[0.5,0,6],"scale":[2,2,1],"renderLayer":1,"mesh":{"shape":"plane","color":"#00ff00","unlit":true}}
            ]}
            """)!.AsObject();
        var project = new JsonObject();
        renderer.Resize(64, 64);
        foreach (bool clear in new[] { true, false, true })
        {
            scene["entities"]![1]!["camera"]!["clearDepth"] = clear;
            renderer.Render(project, scene, 0);
            using var image = renderer.Capture();
            int red = 0, green = 0, blue = 0;
            for (int y = 0; y < 64; ++y)
                for (int x = 0; x < 64; ++x)
                {
                    var pixel = image.GetPixel(x, y);
                    if (pixel.R > 250 && pixel.G < 5 && pixel.B < 5) ++red;
                    if (pixel.G > 250 && pixel.R < 5 && pixel.B < 5) ++green;
                    if (pixel.B > 250 && pixel.R < 5 && pixel.G < 5) ++blue;
                }
            check(red == (clear ? 512 : 1024) && green == (clear ? 1024 : 512) && blue == 2560,
                $"Pilha 64 × 64 · clearDepth={clear} · RGB {red}/{green}/{blue}");
        }
    }
}
