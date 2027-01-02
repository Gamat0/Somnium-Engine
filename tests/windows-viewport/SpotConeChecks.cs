// SPDX-License-Identifier: MIT
using System.Text.Json.Nodes;

namespace Somnium.Windows;

internal static class SpotConeChecks
{
    // A fonte gira sem mudar a distância, a normal ou a posição do pixel central.
    internal static void Run(SceneRenderer renderer, Action<bool, string> check)
    {
        var project = new JsonObject { ["shadows"] = true };
        var scene = JsonNode.Parse("""
            {"power":0,"mode":"3D","background":"#000000","camera":"eye","entities":[
              {"id":"eye","position":[0,0,8],"camera":{"projection":"orthographic","size":1}},
              {"id":"wall","scale":[2,2,1],"mesh":{"shape":"plane","cast":false,"roughness":1,"color":"#ffffff"}},
              {"id":"spot","position":[0,0,2],"light":{"type":"spot","range":20,"power":8,
               "spotAngle":60,"color":"#ffffff","shadows":false}}
            ]}
            """)!.AsObject();
        var emitter = scene["entities"]![2]!;
        var lamp = emitter["light"]!.AsObject();
        int w = renderer.Width, h = renderer.Height;
        static double Linear(byte channel)
        {
            double x = channel / 255.0;
            return x <= .04045 ? x / 12.92 : Math.Pow((x + .055) / 1.055, 2.4);
        }
        System.Drawing.Color Read(double degrees)
        {
            emitter["rotation"] = new JsonArray(0, degrees, 0);
            renderer.Render(project, scene, 0);
            using var pixels = renderer.Capture();
            return pixels.GetPixel(32, 32);
        }
        double Sample(double degrees) => Linear(Read(degrees).G);
        static double Cos(double degrees) => Math.Cos(degrees * Math.PI / 180);
        try
        {
            renderer.Resize(65, 65);
            lamp["penumbra"] = 2.0 / 3;
            double peak = Sample(0);
            check(peak is > .25 and < .95, "Centro Spot iluminado e sem saturação");
            foreach (var (quadratic, halfInner) in new[] { (false, 10), (true, 10), (true, 0) })
            {
                if (quadratic) lamp["quadraticSpot"] = true;
                lamp["penumbra"] = 1 - halfInner / 30.0;
                foreach (double a in new[] { 0, 5, 10, 12.5, 15, 17.5, 20, 22.5, 25, 27.5, 29, 30, 32, 45 })
                {
                    double t = Math.Clamp((Cos(a) - Cos(30)) / (Cos(halfInner) - Cos(30)), 0, 1);
                    double target = t * t * (quadratic ? 1 : 3 - 2 * t);
                    double ratio = Sample(a) / peak;
                    check(Math.Abs(ratio - target) < .016,
                        $"Spot quadrática={quadratic}, interior={halfInner * 2}, desvio={a}°, razão {ratio:F8}, alvo {target:F8}");
                }
            }
            lamp["penumbra"] = 0;
            check(Sample(29) == peak && Sample(31) == 0, "Cone rígido sem grade");
            lamp["shadows"] = true;
            check(Sample(29) == peak && Sample(31) == 0, "Cone rígido com projeção");
            lamp["penumbra"] = 2.0 / 3;
            double soft = Sample(20);
            lamp["shadows"] = false;
            check(soft > 0 && Sample(20) == soft, "Projetar sombras mantém o cone");
            emitter["position"] = new JsonArray(0, 0, 4);
            var far = Sample(0);
            lamp.Remove("quadraticSpot");
            check(far == Sample(0) && far > peak * .2 && far < peak * .3, "Manter a mesma queda de intensidade com a distância");
            emitter["position"] = new JsonArray(0, 0, 2);
            var native = Sample(20);
            lamp["color"] = "#ff0000";
            var second = emitter.DeepClone().AsObject();
            second["id"] = "outro";
            second["light"]!["color"] = "#00ff00";
            second["light"]!["quadraticSpot"] = true;
            scene["entities"]!.AsArray().Add(second);
            foreach (bool first in new[] { true, false })
            {
                lamp["shadows"] = first;
                second["light"]!["shadows"] = !first;
                var mixed = Read(20);
                check(Linear(mixed.R) == native && Linear(mixed.G) == soft,
                    "Duas curvas independentes ao trocar a fonte com sombras");
            }
            // Compense d² na potência e normalize cada curva por sua própria
            // leitura distante, de modo que a unidade fotométrica seja livre.
            var objects = scene["entities"]!.AsArray();
            objects.RemoveAt(3);
            var eye = objects[0]!;
            var camera = eye["camera"]!.AsObject();
            lamp["color"] = "#ffffff";
            lamp["shadows"] = false;
            lamp["penumbra"] = 0;
            double Radial(double d, double range)
            {
                emitter["position"] = new JsonArray(0, 0, d);
                lamp["power"] = d == 0 ? 1 : .6 * d * d;
                lamp["range"] = range;
                return Sample(0);
            }
            foreach (var type in new[] { "point", "spot" })
            {
                lamp["type"] = type;
                foreach (var profile in new[] { "urp", "hdrp", "" })
                {
                    if (profile == "") camera.Remove("pipelineData");
                    else camera["pipelineData"] = profile;
                    double radius = profile == "hdrp" ? .025 : 0;
                    double reference = Radial(.5, 0) * (1 + 4 * radius * radius);
                    check(reference is > .05 and < .9, "Luz local sem saturação");
                    foreach (double d in new[] { 0, .002, .01, .02, .05, .1, .5, .9, 1, 1.2 })
                    {
                        double window = Math.Max(0, 1 - Math.Pow(d, 4));
                        double expected = d * d / Math.Max(profile == "" ? .01 : .0001, d * d + radius * radius);
                        double value = Radial(d, 1) / reference;
                        check(Math.Abs(value - expected * window * window) < .022, $"Alcance {type} {profile} d={d}");
                    }
                }
            }

            // Raio físico da fonte HDRP em metros. A janela de alcance continua geométrica.
            foreach (var type in new[] { "point", "spot" })
            {
                lamp["type"] = type;
                camera["pipelineData"] = "hdrp";
                double defaultLevel = Radial(.03, 0);
                double reference = Radial(.5, 0) * (1 + 4 * .025 * .025);
                foreach (double radius in new[] { 0, .00075, .012, .025, .037, .125 })
                {
                    lamp["sourceRadius"] = radius;
                    foreach (double d in new[] { .002, .01, .03, .5 })
                    {
                        double value = Radial(d, 0);
                        double expected = d * d / Math.Max(.0001, d * d + radius * radius);
                        check(Math.Abs(value / reference - expected) < .022, $"Raio HDRP {type} r={radius} d={d}");
                        if (radius == .025 && d == .03)
                            check(value == defaultLevel, "O raio padrão explícito mantém o pixel original");
                    }
                    check(Radial(.1, .1) == 0, "O raio da fonte não altera o alcance");
                }
                // A mesma posição e potência nos três raios isolam o efeito do denominador.
                // Compense a janela no sinal de entrada para evitar quantização perto do alcance.
                foreach (int reachMM in new[] { 750, 1750, 5250 })
                foreach (int pct in new[] { 4, 30, 65, 89 })
                {
                    double d = reachMM * pct / 100000.0;
                    emitter["position"] = new JsonArray(0, 0, d);
                    lamp["range"] = reachMM / 1000.0;
                    lamp["power"] = .6 * d * d / Math.Pow(1 - Math.Pow(pct / 100.0, 4), 2);
                    lamp["sourceRadius"] = .012;
                    double scale = Sample(0);
                    foreach (int radiusMM in new[] { 37, 125 })
                    {
                        double radius = radiusMM / 1000.0;
                        lamp["sourceRadius"] = radius;
                        double ratio = Sample(0) / scale;
                        double expected = (d * d + .012 * .012) / (d * d + radius * radius);
                        check(Math.Abs(ratio - expected) < .022, FormattableString.Invariant(
                            $"Razão HDRP {type} {reachMM} {pct} {radiusMM} {ratio:R}"));
                    }
                }
                // Dois canais no mesmo desenho. O modo da sombra e a posição no atlas não devem mudar o raio.
                lamp["sourceRadius"] = .012;
                double nearRed = Radial(.03, 0);
                lamp["sourceRadius"] = .125;
                double nearGreen = Sample(0);
                var pair = emitter.DeepClone().AsObject();
                pair["id"] = "raio-verde";
                pair["light"]!["color"] = "#00ff00";
                lamp["sourceRadius"] = .012;
                lamp["color"] = "#ff0000";
                objects.Add(pair);
                foreach (bool first in new[] { true, false })
                {
                    lamp["shadows"] = first;
                    lamp["hardShadows"] = first;
                    pair["light"]!["shadows"] = !first;
                    var both = Read(0);
                    check(Linear(both.R) == nearRed && Linear(both.G) == nearGreen, "Raios independentes com sombras");
                }
                objects.RemoveAt(3);
                lamp["color"] = "#ffffff";
                lamp["shadows"] = false;
                lamp.Remove("hardShadows");
                if (type == "spot")
                {
                    lamp["penumbra"] = 2.0 / 3;
                    lamp["quadraticSpot"] = true;
                    double t = (Cos(20) - Cos(30)) / (Cos(10) - Cos(30));
                    double center = Radial(.07, 0);
                    check(Math.Abs(Sample(20) / center - t * t) < .022, "Raio HDRP conserva a curva quadrática");
                    lamp.Remove("quadraticSpot");
                    lamp["penumbra"] = 0;
                }
                lamp.Remove("sourceRadius");
                check(Radial(.03, 0) == defaultLevel, "Remover o raio restaura o padrão HDRP");
                foreach (string profile in new[] { "urp", "" })
                {
                    if (profile == "") camera.Remove("pipelineData");
                    else camera["pipelineData"] = profile;
                    double original = Radial(.03, 0);
                    lamp["sourceRadius"] = .125;
                    check(Radial(.03, 0) == original, $"Raio ignorado em {profile} {type}");
                    lamp.Remove("sourceRadius");
                }
            }

            // O recorte testa o alfa original. O fragmento sobrevivente é opaco.
            objects.RemoveAt(2);
            var wall = objects[1]!;
            wall["scale"] = new JsonArray(10, 10, 1);
            var mesh = wall["mesh"]!;
            mesh["unlit"] = true;
            mesh["alphaMode"] = "opaque";
            mesh["alphaCut"] = .5;
            mesh["opacity"] = .5;
            var cut = Read(0);
            check(cut.G == 255 && cut.A == 255, "Recorte opaco na igualdade");
            mesh["opacity"] = .49;
            check(Read(0).G == 0, "Recorte abaixo do limiar");
            mesh["opacity"] = .5;
            mesh["alphaMode"] = "blend";
            check(Math.Abs(Sample(0) - .5) < .01, "Mistura conserva cobertura fracionária");
            mesh["alphaMode"] = "opaque";
            mesh["opacity"] = 1;
            scene["fog"] = .22;
            scene["fogStart"] = 1;
            scene["fogEnd"] = 7;
            eye["position"] = new JsonArray(0, 0, 4);
            camera["size"] = 3;
            foreach (string projection in new[] { "orthographic", "perspective" })
            foreach (string mode in new[] { "linear", "exp", "exp2" })
            foreach (double near in new[] { .25, 1.5 })
            {
                camera["projection"] = projection;
                camera["nearClip"] = near;
                scene["fogMode"] = mode;
                double z = 4 - near;
                double visibility = mode switch {
                    "linear" => (7 - z) / 6,
                    "exp" => Math.Exp(-.22 * z * Math.Sqrt(Math.Log(2))),
                    _ => Math.Exp(-Math.Pow(.22 * z, 2)),
                };
                renderer.Render(project, scene, 0);
                using var pixels = renderer.Capture();
                var center = pixels.GetPixel(32, 32).G;
                check(Math.Abs(Linear(center) - visibility) < .01 && pixels.GetPixel(6, 9).G == center,
                    $"Névoa axial {mode} {projection} perto={near}");
            }
        }
        finally { renderer.Resize(w, h); }
    }
}
