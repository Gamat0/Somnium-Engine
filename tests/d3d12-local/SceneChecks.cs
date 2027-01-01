// SPDX-License-Identifier: MIT
using Somnium.Windows;

internal static class SceneChecks
{
    [STAThread] static void Main()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        foreach (bool warp in new[] { false, true })
        {
            using var host = new Form { ClientSize = new(401, 213) };
            using var gpu = new SceneRenderer(host.Handle, 401, 213, Path.GetFullPath("shaders/d3d12"), warp);
            Console.WriteLine($"SceneRenderer / {gpu.Adapter}");
            gpu.Warning += message => throw new InvalidDataException(message);
            foreach (string type in new[] { "spot", "point", "sun" }) CheckLight(gpu, type);
            CheckSkyAndStack(gpu);
            CheckModes(gpu);
        }
    }

    // Quadrado verde com duas primitivas glTF no mesmo recurso. O recorte e
    // o modo de projeção vêm do objeto da cena sem modificar o material GLB.
    static string GreenPanel()
    {
        string json = """
        {"asset":{"version":"2.0"},"scenes":[{"nodes":[0]}],"nodes":[{"mesh":0}],
         "buffers":[{"byteLength":72}],"bufferViews":[{"buffer":0,"byteLength":72}],
         "accessors":[{"bufferView":0,"componentType":5126,"count":3,"type":"VEC3","min":[-0.5,-0.5,0],"max":[0.5,0.5,0]},
                      {"bufferView":0,"byteOffset":36,"componentType":5126,"count":3,"type":"VEC3","min":[-0.5,-0.5,0],"max":[0.5,0.5,0]}],
         "extensionsUsed":["KHR_materials_unlit"],
         "materials":[{"extensions":{"KHR_materials_unlit":{}},"pbrMetallicRoughness":{"baseColorFactor":[0,1,0,1]}}],
         "meshes":[{"primitives":[{"attributes":{"POSITION":0},"material":0},{"attributes":{"POSITION":1},"material":0}]}]}
        """;
        var header = System.Text.Encoding.ASCII.GetBytes(json.PadRight((json.Length + 3) & ~3));
        using var data = new MemoryStream();
        using var writer = new BinaryWriter(data);
        writer.Write(0x46546c67); writer.Write(2); writer.Write(28 + header.Length + 72);
        writer.Write(header.Length); writer.Write(0x4e4f534a); writer.Write(header);
        writer.Write(72); writer.Write(0x004e4942);
        foreach (float n in new float[] { -1,-1,0, 1,-1,0, 1,1,0, -1,-1,0, 1,1,0, -1,1,0 }) writer.Write(n * .5f);
        return "data:model/gltf-binary;base64," + Convert.ToBase64String(data.ToArray());
    }

    static void CheckModes(SceneRenderer gpu)
    {
        var project = new JsonObject { ["shadows"] = true, ["assets"] = new JsonArray(
            new JsonObject { ["id"] = "panel", ["kind"] = "model", ["data"] = GreenPanel() }) };
        var scene = JsonNode.Parse("""
        {"power":0,"entities":[
          {"id":"cam","position":[0,0,5],"camera":{"projection":"orthographic","size":3}},
          {"id":"mask","position":[0,0,1],"mesh":{"cast":true,"color":"#00ff00","unlit":true}},
          {"id":"receiver","scale":[6,3,1],"mesh":{"shape":"plane","cast":false,"roughness":1}},
          {"id":"lamp","position":[0,0,2],"light":{"color":"#ff0000","range":6,"shadows":true}}
        ]}
        """)!.AsObject();
        var entities = scene["entities"]!;
        var mesh = entities[1]!["mesh"]!;
        var lamp = entities[3]!["light"]!;
        (Color a, Color b) draw()
        {
            gpu.Render(project, scene, 0);
            using var frame = gpu.Capture();
            return (frame.GetPixel(185,106), frame.GetPixel(215,106));
        }
        foreach (string shape in new[] { "plane", "model" })
        foreach (string type in new[] { "sun", "point", "spot" })
        {
            mesh["shape"] = shape;
            mesh["asset"] = shape == "model" ? "panel" : "";
            mesh["cullFace"] = "back";
            mesh["shadowMode"] = "only";
            lamp["type"] = type;
            lamp["power"] = type == "sun" ? 1.5f : 6f;
            if (shape == "plane")
            {
                entities[0]!["camera"]!["size"] = 1.5f;
                int[] row(bool enabled, bool hard)
                {
                    project["shadows"] = enabled;
                    lamp["hardShadows"] = hard;
                    gpu.Render(project, scene, 0);
                    using var image = gpu.Capture();
                    return Enumerable.Range(15,371).Select(x => (int)image.GetPixel(x,106).R).ToArray();
                }
                var reference = row(false, false);
                var soft = row(true, false);
                var hard = row(true, true);
                int count(int[] samples) => samples.Where((v,i) => v > 1 && v + 1 < reference[i]).Count();
                Console.WriteLine($"{type} / edge samples Soft={count(soft)} Hard={count(hard)}");
                if (count(soft) < 2 || count(hard) != 0 || hard[185] != 0 || hard[0] < 40 ||
                    !soft.SequenceEqual(row(true, false))) throw new InvalidDataException($"{type} / filter");
                entities[0]!["camera"]!["size"] = 3;
            }
            project["shadows"] = false;
            var lit = draw();
            if (lit.a.R < 120 || lit.b.R < 120 || lit.a.G != 0 || lit.b.G != 0 || gpu.Pick(185,106,true) != "mask")
                throw new InvalidDataException($"{shape} {type} / ShadowsOnly color, depth or picking {lit}");
            project["shadows"] = true;
            var dark = draw();
            if (dark.a.R > 1 || dark.b.R > 1 || dark.a.G != 0 || dark.b.G != 0)
                throw new InvalidDataException($"{shape} {type} / ShadowsOnly {dark}");
            mesh["cullFace"] = "front";
            mesh["shadowMode"] = "";
            if (draw() != lit) throw new InvalidDataException($"{shape} {type} / front culling");
            mesh["shadowMode"] = "twoSided";
            if (draw() != dark) throw new InvalidDataException($"{shape} {type} / TwoSided");
            mesh["cullFace"] = "back";
            if (draw().a.G != 255) throw new InvalidDataException($"{shape} {type} / TwoSided color");
            Console.WriteLine($"{shape} {type} / red={lit.a.R},{lit.b.R} -> {dark.a.R},{dark.b.R} / picking + both modes OK");
        }
    }

    static void CheckSkyAndStack(SceneRenderer gpu)
    {
        var project = new JsonObject { ["shadows"] = true };
        var scene = JsonNode.Parse("""
        {"power":0,"sky":"skybox","camera":"base","entities":[
          {"id":"base","position":[0,0,5],"camera":{"projection":"orthographic","size":3,"cullingMask":1,"cameraStack":["extra"]}},
          {"id":"extra","position":[0,0,5],"camera":{"projection":"orthographic","size":3,"cullingMask":2,"renderType":"overlay"}},
          {"id":"sun","rotation":[0,180,0],"light":{"type":"sun","shadows":true,"power":2}}
        ]}
        """)!.AsObject();
        var entities = scene["entities"]!.AsArray();
        var sun = entities[2]!["light"]!;
        byte[] sky(float strength)
        {
            sun["shadowStrength"] = strength;
            gpu.Render(project, scene, 0);
            using var bitmap = gpu.Capture();
            using var data = new MemoryStream();
            bitmap.Save(data, ImageFormat.Bmp);
            return data.ToArray();
        }
        byte[] reference = sky(0);
        if (!reference.SequenceEqual(sky(.5f)) || !reference.SequenceEqual(sky(1)))
            throw new InvalidDataException("Shadow strength changed the procedural sky.");
        sun["hardShadows"] = true;
        if (!reference.SequenceEqual(sky(0)) || !reference.SequenceEqual(sky(.5f)) || !reference.SequenceEqual(sky(1)))
            throw new InvalidDataException("Hard shadow changed the procedural sky.");
        sun["enabled"] = false;
        if (reference.SequenceEqual(sky(1))) throw new InvalidDataException("Sky ignores the sun.");
        var objects = JsonNode.Parse("""
        [
          {"id":"left","scale":[1.8,1.5,1],"position":[-1.2,0,0],"mesh":{"shape":"plane","cast":false,"roughness":1}},
          {"id":"leftBox","position":[-0.5,0,1],"scale":[0.45,0.9,0.3],"mesh":{"shape":"box"}},
          {"id":"red","position":[0.2,0,2],"light":{"type":"spot","power":9,"color":"#ff0000","shadows":true}},
          {"id":"right","renderLayer":1,"scale":[1.8,1.5,1],"position":[1.2,0,0],"mesh":{"shape":"plane","cast":false,"roughness":1}},
          {"id":"rightBox","renderLayer":1,"position":[1.9,0,1],"scale":[0.45,0.9,0.3],"mesh":{"shape":"box"}},
          {"id":"green","renderLayer":1,"position":[2.6,0,2],"light":{"type":"point","power":9,"color":"#00ff00","shadows":true}}
        ]
        """)!.AsArray();
        foreach (var item in objects) entities.Add(item!.DeepClone());
        Color? corner = null;
        foreach (var (left, right) in new[] { (false,false), (true,false), (false,true), (true,true), (false,false) })
        {
            entities[0]!["camera"]!["renderShadows"] = left;
            entities[1]!["camera"]!["renderShadows"] = right;
            gpu.Render(project, scene, 0);
            using var image = gpu.Capture();
            Color a = image.GetPixel(115,106), b = image.GetPixel(285,106);
            corner ??= image.GetPixel(0,0);
            if (gpu.RenderedCameras != 2 || a.G != 0 || b.R != 0 || image.GetPixel(0,0) != corner ||
                (left ? a.R > 1 : a.R < 120) || (right ? b.G > 1 : b.G < 120))
                throw new InvalidDataException($"Camera stack {left}/{right} gave {a}/{b}.");
            Console.WriteLine($"stack {left}/{right} / base R={a.R}, overlay G={b.G}, batches={gpu.ShadowBatches}");
        }
        Console.WriteLine("Procedural sky, sun, masks, stack, shadow toggles and frame recovery OK");
    }

    static void CheckLight(SceneRenderer gpu, string type)
    {
        var project = new JsonObject { ["shadows"] = true };
        var camera = JsonNode.Parse("""{"position":[0,0,5],"camera":{"projection":"orthographic","size":3,"renderShadows":true}}""")!.AsObject();
        var scene = JsonNode.Parse("""
        {"power":0,"entities":[
          {"id":"floor","scale":[6,3,1],"mesh":{"shape":"plane","cast":false,"roughness":1}},
          {"id":"box","parent":"parent","position":[0.7,0,1],"scale":[0.45,0.9,0.3],"mesh":{"shape":"box","cast":true}},
          {"id":"parent"},
          {"id":"lamp","position":[1.4,0,2],"light":{"color":"#ff0000","spotAngle":120,"range":10,"shadows":true}}
        ]}
        """)!.AsObject();
        var entities = scene["entities"]!;
        var light = entities[3]!["light"]!;
        light["type"] = type;
        light["power"] = type == "sun" ? 1.5f : 9f;
        int sample()
        {
            gpu.Render(project, scene, 0, cameraOverride: camera);
            using var image = gpu.Capture();
            return image.GetPixel(200, 106).R;
        }
        void expect(bool ok, string label)
        {
            if (!ok) throw new InvalidDataException($"{type} / {label}");
        }
        int standard = sample();
        light["shadowStrength"] = 0;
        int lit = sample(), batches0 = gpu.ShadowBatches;
        light["shadowStrength"] = .5f;
        int half = sample();
        light["shadowStrength"] = 1;
        int full = sample(), batches1 = gpu.ShadowBatches;
        double linear = Math.Pow((half + .055 * 255) / (lit + .055 * 255), 2.4);
        Console.WriteLine($"{type} / sRGB 0, 0.5, 1 = {lit}, {half}, {full} / default={standard} / ratio={linear:F4} / batches={batches0},{batches1}");
        expect(lit > 110 && full <= 1 && standard == full && batches1 > 0, "projection");
        expect(Math.Abs(linear - .5) < .013 && batches0 == 0, "strength");
        light["hardShadows"] = true;
        expect(sample() == full, "hard full projection");
        light["shadowStrength"] = .5f;
        expect(sample() == half, "hard half projection");
        light["shadowStrength"] = 0;
        expect(sample() == lit && gpu.ShadowBatches == 0, "hard strength zero");
        light["shadowStrength"] = 1;
        light["hardShadows"] = false;
        expect(sample() == standard, "default filter is Soft");
        void bypass(JsonNode target, string field, bool value)
        {
            target[field] = value;
            int color = sample();
            target[field] = !value;
            expect(color == lit, $"{field}={value}, {color} != {lit}");
        }
        bypass(project, "shadows", false);
        bypass(camera["camera"]!, "renderShadows", false);
        bypass(light, "shadows", false);
        bypass(entities[0]!["mesh"]!, "receive", false);
        bypass(entities[1]!["mesh"]!, "cast", false);
        bypass(entities[2]!, "active", false);
        gpu.Hidden.Add("box");
        expect(sample() == lit, "hidden caster");
        gpu.Hidden.Clear();
        expect(sample() == full, "restored");
        entities[0]!["mesh"]!["graph"] = JsonNode.Parse("""{"nodes":[{"id":"c","op":"base"}],"output":"c"}""");
        expect(sample() == full, "graph shadow");
        light["shadowStrength"] = -1;
        expect(sample() == lit, "graph shadow disabled and clamped");
        light["shadowStrength"] = 2;
        expect(sample() == full, "graph shadow clamped");
        Console.WriteLine("project, camera, source, receive, cast, parent, hidden, reset and graph OK");
    }
}
