// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    static Color Pixel(JsonObject p, JsonObject mat, string slot, int x = 0)
    {
        using var image = TextureDecoder.Decode(SceneData.Decode(p.Item("assets", mat.S(slot)).S("data")));
        return image.GetPixel(x, 0);
    }
    static bool Near(double a, double b) => Math.Abs(a - b) < .001;

    static void Pipelines(string root)
    {
        string Image(int id, Color a, Color b, bool flip = false)
        {
            string file = Path.Combine("fixtures", id + ".png");
            using var image = new Bitmap(2, 1, PixelFormat.Format32bppArgb);
            image.SetPixel(0, 0, a); image.SetPixel(1, 0, b);
            image.Save(file, ImageFormat.Png);
            File.WriteAllText(file + ".meta", $"guid: {GuidOf(id)}\nTextureImporter:\n  flipGreenChannel: {(flip ? 1 : 0)}");
            return file;
        }
        string Material(int id, string title, string shader, string properties)
        {
            string file = Path.Combine("fixtures", title + ".mat");
            var block = """
                --- !u!21 &2100000
                Material:
                  m_Name: NAME
                  m_Shader: {fileID: SID, guid: SHADER, type: 3}
                  m_ValidKeywords:
                  - _EMISSION
                  m_SavedProperties:
                    m_TexEnvs:
                    - MAIN:
                        m_Texture: {fileID: 2800000, guid: BASE, type: 3}
                """.Replace("NAME", title).Replace("SID", shader == "std" ? "46" : "4800000")
                .Replace("SHADER", shader == "std" ? "0000000000000000f000000000000000" : shader)
                .Replace("MAIN", shader == "std" ? "_MainTex" : "_BaseMap").Replace("BASE", GuidOf(1));
            File.WriteAllText(file, block + "\n    " + properties.ReplaceLineEndings("\n    ")
                .Replace("MASK", GuidOf(2)).Replace("NORMAL", GuidOf(3)).Replace("AOFILE", GuidOf(4)));
            File.WriteAllText(file + ".meta", "guid: " + GuidOf(id));
            return file;
        }
        string scene = Path.Combine("fixtures", "Teste.unity");
        File.WriteAllText(scene, """
            --- !u!104 &1
            RenderSettings:
              m_Fog: 1
              m_FogMode: 1
              m_LinearFogStart: 1
              m_LinearFogEnd: 5
              m_FogColor: {r: 0, g: 1, b: 0, a: 1}
              m_AmbientMode: 3
              m_AmbientSkyColor: {r: 0.5, g: 0.2, b: 1, a: 1}
            --- !u!1 &100
            GameObject:
              m_Name: Cam
            --- !u!4 &101
            Transform:
              m_GameObject: {fileID: 100}
              m_LocalPosition: {x: 0, y: 0, z: -3}
            --- !u!20 &102
            Camera:
              m_GameObject: {fileID: 100}
              m_ClearFlags: 2
              m_BackGroundColor: {r: 0, g: 0, b: 0, a: 1}
            """);
        const string lit = "933532a4fcc9baf4fa0491de14d08ed7", unlit = "650dd9526735d5b46b79224bc6e94025";
        string[] files = [
            scene,
            Image(1, Color.FromArgb(0, 255, 0, 0), Color.Red),
            Image(2, Color.FromArgb(0, 150, 3, 66), Color.FromArgb(128, 220, 50, 99)),
            Image(3, Color.FromArgb(128, 210, 230), Color.FromArgb(128, 210, 230), true),
            Image(4, Color.FromArgb(20, 197, 41), Color.FromArgb(0, 88, 22)),
            Material(5, "Metal", "std", """
                - _MetallicGlossMap:
                    m_Texture: {fileID: 2800000, guid: MASK, type: 3}
                - _OcclusionMap:
                    m_Texture: {fileID: 2800000, guid: AOFILE, type: 3}
                - _GlossMapScale: 0.5
                - _Metallic: 0
                - _OcclusionStrength: 0.6
                - _Mode: 1
                - _Cutoff: 0.34
                """),
            Material(6, "Brilho", lit, """
                    m_Scale: {x: 2, y: 2.5}
                    m_Offset: {x: 0.2, y: 0.3}
                - _BumpMap:
                    m_Texture: {fileID: 2800000, guid: NORMAL, type: 3}
                - _EmissionMap:
                    m_Texture: {fileID: 2800000, guid: AOFILE, type: 3}
                - _SmoothnessTextureChannel: 1
                - _Smoothness: 0.8
                - _Metallic: 0.25
                - _EmissionColor: {r: 2, g: 0.5, b: 0, a: 1}
                """),
            Material(7, "Sólido", unlit, "- _Surface: 0"),
            Material(8, "Corte", unlit, "- _AlphaClip: 1\n- _Cutoff: 0.55\n- _Cull: 0"),
            Material(11, "Interior", unlit, "- _Cull: 1"),
            Material(9, "Vidro", unlit, "- _Surface: 1\n- _BaseColor: {r: 1, g: 1, b: 1, a: 0.5}"),
            Material(10, "Ausente", GuidOf(50), "- _BumpMap:\n    m_Texture: {fileID: 2800000, guid: ausente, type: 3}")
        ];
        var (plan, valid) = Task.Run(() => ConvertPackage(root, files)).GetAwaiter().GetResult();
        JsonObject Mat(string title) => valid.Objects("materials").Single(m => m.S("name") == title);
        Check(Mat("Sólido").S("cullFace") == "back" && Mat("Corte").S("cullFace") == "none" &&
            Mat("Interior").S("cullFace") == "front" && !Mat("Ausente").ContainsKey("cullFace"),
            "Respeitar o descarte declarado e manter o modo automático quando falta o shader.");
        var metal = Mat("Metal");
        var p = Pixel(valid, metal, "metalRoughMap");
        var q = Pixel(valid, metal, "metalRoughMap", 1);
        Check((p.R, p.G, p.B) == (197, 255, 150) && (q.R, q.G, q.B) == (88, 191, 220),
            $"Canais do Standard e metal onde A=0. {p} {q}");
        Check(Near(metal.N("alphaCut"), .34) && Near(metal.N("occlusionStrength"), .6), "Corte e oclusão.");
        var bright = Mat("Brilho");
        Check(Pixel(valid, bright, "metalRoughMap", 1).G == 51 && Near(bright.N("metalness"), .25) &&
            !bright.B("normalYUp", true) && bright.S("normalMap") != "" && bright.S("emissionMap") != "" &&
            Math.Abs(SceneData.Rgb(bright["emission"]).Y * bright.N("emissionIntensity") - .5) < .01,
            "Suavidade pelo alfa do albedo, normal invertida e emissão HDR.");
        Check(Near(bright.N("tileY"), 2.5) && Near(SceneData.Number(bright["offsetUV"]![1]), -1.8), "UV superior.");
        Check(plan.Notes.Keys.Any(n => n.Contains("Shader ausente")) && plan.Notes.Keys.Any(n => n.Contains("Textura ausente")), "Avisos de conversão.");
        var world = valid.Objects("scenes").Last();
        Check(world.S("ambientGround") == "#8033ff" && world.S("background") == "#000000" && world.S("fogColor") == "#00ff00", "Ambiente plano e fundo separado da neblina.");
        var plane = new JsonObject { ["id"] = Id(), ["scale"] = new JsonArray(2, 2, 2) };
        world.A("entities").Add(plane);
        using var view = new DirectView { Visible = false, Size = new(192, 128) };
        using var gpu = new SceneRenderer(view.Handle, 192, 128, Path.Combine(Root, "Shaders"), true);
        (Color Left, Color Right) Sample(string title)
        {
            var mesh = Mat(title).DeepClone().AsObject();
            mesh["shape"] = "plane"; plane["mesh"] = mesh;
            gpu.Render(valid, world, 0);
            using var frame = gpu.Capture();
            return (frame.GetPixel(78, 64), frame.GetPixel(114, 64));
        }
        var fog = Sample("Sólido");
        Check(fog.Right.G is > 155 and < 215 && fog.Right.R is > 155 and < 215, "Neblina linear. " + fog);
        world["fog"] = 0;
        var solid = Sample("Sólido"); var cut = Sample("Corte"); var glass = Sample("Vidro");
        Check(solid.Left.R >= 240 && cut.Left.R < 10 && cut.Right.R > 230 && glass.Right.R is > 150 and < 215,
            $"Direct3D 12 opaco, recorte e transparência. {solid} {cut} {glass}");
        Mat("Sólido")["cullFace"] = "front";
        Check(Sample("Sólido").Right.R < 10, "Descartar a face frontal.");
        Mat("Sólido")["cullFace"] = "back";
        plane["scale"] = new JsonArray(-2, 2, 2);
        Check(Sample("Sólido").Right.R > 230, "Preservar a frente da malha com escala espelhada.");
        Console.WriteLine("Mapas, alfa e neblina confirmados por pixel em " + gpu.Adapter);
        LocalVolumes(root);
        ImportedSpotCurves(root);
        ShaderGraphs(root);
    }

    // Gere apenas a topologia mínima das ligações consumidas pelo importador.
    // A prova opcional lê exemplos externos no lugar onde foram instalados.
    static void ShaderGraphs(string root)
    {
        byte[] Make(bool sample, bool broken = false, bool collision = false, string product = "")
        {
            const string graph = "UnityEditor.ShaderGraph.", urp = "UnityEditor.Rendering.Universal.ShaderGraph.Universal";
            List<JsonObject> data = [];
            JsonArray nodes = [], properties = [], edges = [], blocks = [];
            JsonObject Ref(string id) => new() { ["m_Id"] = id };
            JsonObject Obj(string id, string type)
            {
                var entry = new JsonObject { ["m_ObjectId"] = id, ["m_Type"] = type.StartsWith("UnityEditor.") ? type : graph + type };
                data.Add(entry); return entry;
            }
            void Node(string id, string type, params (int Index, string Kind, bool Input, JsonNode? Value)[] slots)
            {
                var entry = Obj(id, type);
                nodes.Add(Ref(id));
                var ports = new JsonArray();
                foreach (var slot in slots)
                {
                    string key = id + "-" + slot.Index;
                    var port = Obj(key, slot.Kind);
                    port["m_Id"] = slot.Index; port["m_SlotType"] = slot.Input ? 0 : 1;
                    if (slot.Value != null) port["m_Value"] = slot.Value;
                    ports.Add(Ref(key));
                }
                entry["m_Slots"] = ports;
            }
            JsonObject Port(string id, int slot) => new() { ["m_Node"] = Ref(id), ["m_SlotId"] = slot };
            void Connect(string origin, int output, string destination, int input = 0)
                => edges.Add(new JsonObject { ["m_OutputSlot"] = Port(origin, output), ["m_InputSlot"] = Port(destination, input) });
            void Multiply(string name, string left, int slot, string? right, int rightSlot = 0)
            {
                const string dynamicSlot = "DynamicValueMaterialSlot";
                Node(name, "MultiplyNode", (0, dynamicSlot, true, null),
                    (1, dynamicSlot, true, right == null ? new JsonObject { ["e00"] = 3, ["e01"] = 1, ["e02"] = 1 } : null),
                    (2, dynamicSlot, false, null));
                Connect(left, slot, name);
                if (right != null) Connect(right, rightSlot, name, 1);
            }
            JsonObject Channels(double x, double y = 0, double z = 0, double w = 0) =>
                new() { ["x"] = x, ["y"] = y, ["z"] = z, ["w"] = w };

            // Um nome ou (nome, porta) cria uma ligação. Um número ou vetor é
            // o valor literal da porta dinâmica na serialização do Shader Graph.
            void MathNode(string id, string type, params object[] sources)
            {
                const string dynamicSlot = "DynamicVectorMaterialSlot";
                var ports = new List<(int, string, bool, JsonNode?)>();
                for (int i = 0; i < sources.Length; i++)
                {
                    JsonObject? literal = null;
                    switch (sources[i])
                    {
                        case (string origin, int index): Connect(origin, index, id, i); break;
                        case string source: Connect(source, 0, id, i); break;
                        case double value: literal = Channels(value); break;
                        case JsonObject vector: literal = vector; break;
                        default: throw new ArgumentException("Entrada de prova inválida.");
                    }
                    ports.Add((i, type == "RemapNode" && i > 0 ? "Vector2MaterialSlot" : dynamicSlot, true, literal));
                }
                ports.Add((sources.Length, type is "DotProductNode" or "LengthNode" ? "Vector1MaterialSlot" : dynamicSlot, false, null));
                Node(id, type, ports.ToArray());
            }
            void Split(string id, string source)
            {
                Node(id, "SplitNode", (0, "DynamicVectorMaterialSlot", true, null),
                    (1, "Vector1MaterialSlot", false, null), (2, "Vector1MaterialSlot", false, null),
                    (3, "Vector1MaterialSlot", false, null), (4, "Vector1MaterialSlot", false, null));
                Connect(source, 0, id);
            }
            void TextureSample(string id, bool tiled, string property = "file")
            {
                Node(id, "SampleTexture2DNode", (0, "Vector4MaterialSlot", false, null),
                    (1, "Texture2DInputMaterialSlot", true, null), (2, "UVMaterialSlot", true, null),
                    (4, "Vector1MaterialSlot", false, null), (5, "Vector1MaterialSlot", false, null),
                    (6, "Vector1MaterialSlot", false, null), (7, "Vector1MaterialSlot", false, null));
                Connect(property, 0, id, 1);
                if (tiled) Connect("uv", 3, id, 2);
            }
            void Block(string name, JsonNode value)
            {
                Node(name, "BlockNode", (0, value is JsonObject ? "ColorRGBMaterialSlot" : "Vector1MaterialSlot", true, value));
                data[^2]["m_SerializedDescriptor"] = "SurfaceDescription." + name;
                blocks.Add(Ref(name));
            }
            void Property(string id, string key, string kind, JsonNode? value)
            {
                string token = id + "-property";
                Node(id, "PropertyNode", (0, kind + "MaterialSlot", false, null));
                data[^2]["m_Property"] = Ref(token);
                var prop = Obj(token, "Internal." + kind + "ShaderProperty");
                prop["m_DefaultReferenceName"] = "_Ignored";
                prop["m_OverrideReferenceName"] = key;
                prop["m_GeneratePropertyBlock"] = true;
                prop["m_Value"] = value;
                properties.Add(Ref(token));
            }
            static string Parameter(int id) => Guid.ParseExact(GuidOf(id), "N").ToString("D");
            void ParameterNode(string name, int id, string type)
            {
                // Referência propositalmente igual à do material pai.
                Property(name, "_Brilho", type, null);
                data[^1]["m_Guid"] = new JsonObject { ["m_GuidSerialized"] = Parameter(id) };
            }
            JsonObject Sub(string id, string guid, (int Pin, string Guid, string Type, JsonNode? Value)[] args,
                params (int Pin, string Type)[] returns)
            {
                Node(id, "SubGraphNode", [
                    ..args.Select(p => (p.Pin, p.Type + "MaterialSlot", true, p.Value)),
                    ..returns.Select(p => (p.Pin, p.Type + "MaterialSlot", false, (JsonNode?)null))
                ]);
                var node = data.Single(n => n.S("m_ObjectId") == id);
                node["m_SerializedSubGraph"] = new JsonObject { ["subGraph"] = new JsonObject { ["guid"] = guid } }.ToJsonString();
                node["m_PropertyIds"] = new JsonArray(args.Select(p => (JsonNode)JsonValue.Create(p.Pin)!).ToArray());
                node["m_PropertyGuids"] = new JsonArray(args.Select(p => (JsonNode)JsonValue.Create(p.Guid)!).ToArray());
                return node;
            }
            byte[] Save() => System.Text.Encoding.UTF8.GetBytes(string.Join("\n\n", data.Select(n => n.ToJsonString())));
            // Os mesmos IDs internos reaparecem em arquivos distintos.
            JsonObject Tone(string id, int document, double r, double g, double alpha)
                => Sub(id, GuidOf(document), [(-7, Parameter(2), "Vector1", alpha), (25, Parameter(1), "Vector3", Channels(r, g))],
                    (2, "Vector3"), (9, "Vector1"));
            var graphData = Obj("root", "GraphData");
            graphData["m_SGVersion"] = 3;
            graphData["m_ActiveTargets"] = new JsonArray(Ref("pipeline"));
            graphData["m_Nodes"] = nodes; graphData["m_Edges"] = edges;
            graphData["m_Properties"] = properties;
            graphData["m_FragmentContext"] = new JsonObject { ["m_Blocks"] = blocks };
            if (product.StartsWith("child", StringComparison.Ordinal))
            {
                graphData["m_OutputNode"] = Ref("end");
                graphData["m_ActiveTargets"] = new JsonArray();
                if (product == "child-sample")
                {
                    ParameterNode("file", 3, "Texture2D");
                    TextureSample("sample", false);
                    Node("end", "SubGraphOutputNode", (1, "Vector4MaterialSlot", true, null), (2, "Vector1MaterialSlot", true, null));
                    Connect("sample", 0, "end", 1); Connect("sample", 7, "end", 2);
                }
                else
                {
                    ParameterNode("rgb", 1, "Vector3"); ParameterNode("power", product == "child-duplicate" ? 1 : 2, "Vector1");
                    Node("end", "SubGraphOutputNode", (2, "Vector3MaterialSlot", true, null), (9, "Vector1MaterialSlot", true, null));
                    if (product is "child" or "child-duplicate")
                    {
                        Connect("rgb", 0, "end", 2);
                        MathNode("attenuate", "DivideNode", "power", 2.0);
                        Connect("attenuate", 2, "end", 9);
                    }
                    else
                    {
                        Tone("inner", int.Parse(product["child-".Length..]), 1, 0, 1);
                        Connect("rgb", 0, "inner", 25); Connect("power", 0, "inner", -7);
                        Connect("inner", 2, "end", 2); Connect("inner", 9, "end", 9);
                    }
                }
                return Save();
            }
            var target = Obj("pipeline", urp + "Target");
            if (product.StartsWith("screen", StringComparison.Ordinal))
            {
                target["m_ActiveSubTarget"] = Ref("lighting");
                Obj("lighting", urp + "FullscreenSubTarget");
                target["m_Datas"] = new JsonArray(Ref("state"));
                var state = Obj("state", "UnityEditor.Rendering.Fullscreen.ShaderGraph.FullscreenData");
                state["m_fullscreenMode"] = 0; state["m_BlendMode"] = product == "screen-blend" ? 1 : 0;
                state["m_DepthTestMode"] = 0; state["m_DepthWrite"] = product == "screen-depth";
                state["m_EnableStencil"] = product == "screen-stencil"; state["m_AllowMaterialOverride"] = false;
                Block("BaseColor", Channels(.5, .5, .5)); Block("Alpha", 1);
                Node("pixel", "UnityEditor.Rendering.Universal.UniversalSampleBufferNode",
                    (0, "ScreenPositionMaterialSlot", true, null), (2, "ColorRGBAMaterialSlot", false, null));
                data[^3]["m_BufferType"] = product == "screen-buffer" ? 1 : 2;
                data[^2]["m_ScreenSpaceType"] = 0;
                Property("amount", "_Brilho", "Vector1", product == "screen-limit" ? 10001.0 : .25);
                if (product == "screen-alpha") Connect("amount", 0, "Alpha");
                if (product == "screen-uv") Connect("amount", 0, "pixel");
                if (product.StartsWith("screen-curve", StringComparison.Ordinal))
                {
                    JsonObject Uniform(double n) => Channels(n, n, n, n);
                    MathNode("neg", "NegateNode", ("pixel", 2));
                    MathNode("quotient", "DivideNode", ("neg", 1), product switch
                    {
                        "screen-curve-zero" => Uniform(0),
                        "screen-curve-tiny" => Uniform(.00001),
                        "screen-curve-variable" => ("pixel", 2),
                        _ => Uniform(-2)
                    });
                    MathNode("mag", "AbsoluteNode", ("quotient", 2));
                    MathNode("low", "MaximumNode", ("mag", 1), Uniform(.125));
                    MathNode("high", "MinimumNode", ("low", 2), Uniform(.875));
                    MathNode("ramp", "SmoothstepNode", "amount", product switch
                    {
                        "screen-curve-flat" => Uniform(.25),
                        "screen-curve-reverse" => Uniform(.125),
                        "screen-curve-rgb" => Channels(.75, .625, .75),
                        _ => Uniform(.75)
                    }, ("high", 2));
                    MathNode("gate", "StepNode", "amount", ("ramp", 3));
                    MathNode("bounds", "ClampNode", ("gate", 2), Uniform(0),
                        Uniform(product == "screen-curve-clamp" ? -1 : 1));
                    Connect("bounds", 3, "BaseColor");
                    return Save();
                }
                if (product == "screen-basic")
                {
                    Node("tint", "ColorNode", (0, "Vector4MaterialSlot", false, null));
                    data[^2]["m_Color"] = new JsonObject
                    {
                        ["mode"] = 0,
                        ["color"] = new JsonObject { ["r"] = 1, ["g"] = .5, ["b"] = 0, ["a"] = 1 }
                    };
                    Multiply("tinted", "pixel", 2, "tint");
                    void Adjust(string key, string type, string source, double value)
                    {
                        Node(key, type, (0, "Vector3MaterialSlot", true, null),
                            (1, "Vector1MaterialSlot", true, value), (2, "Vector3MaterialSlot", false, null));
                        Connect(source, 2, key);
                    }
                    Adjust("saturation", "SaturationNode", "tinted", .4);
                    Adjust("contrast", "ContrastNode", "saturation", 1.25);
                    Connect("contrast", 2, "BaseColor");
                    return Save();
                }
                if (product == "screen-time")
                {
                    Node("uv", "UVNode", (0, "Vector4MaterialSlot", false, null));
                    data[^2]["m_OutputChannel"] = 0; Split("channel", "uv");
                    Node("clock", "TimeNode", (0, "Vector1MaterialSlot", false, null));
                    MathNode("wave", "SineNode", "clock");
                    MathNode("plus", "AddNode", ("channel", 2), ("wave", 1));
                    MathNode("band", "FractionNode", ("plus", 2));
                    Multiply("scan", "pixel", 2, "band", 1);
                    Connect("scan", 2, "BaseColor");
                    return Save();
                }
                MathNode("negative", product == "screen-custom" ? "CustomFunctionNode" : "OneMinusNode",
                    product == "screen-cycle" ? ("negative", 1) : ("pixel", 2));
                MathNode("mix", "LerpNode", ("pixel", 2), ("negative", 1), "amount");
                Connect("mix", 3, "BaseColor");
                return Save();
            }
            target["m_SurfaceType"] = 1;
            target["m_ActiveSubTarget"] = Ref("lighting");
            Obj("lighting", urp + (sample ? "UnlitSubTarget" : "LitSubTarget"));
            Block("BaseColor", new JsonObject { ["x"] = .9, ["y"] = .2, ["z"] = .5 });
            Block("Alpha", 1);
            if (product != "")
            {
                Node("half", "Vector1Node", (0, "Vector1MaterialSlot", false, null));
                data[^2]["m_Value"] = .5;
                Property("dye", "CorDoMetal", "Color", new JsonObject { ["r"] = 1, ["g"] = 0, ["b"] = 1 });
            }
            if (product is "curve" or "curveHD")
            {
                if (product == "curveHD")
                {
                    const string hd = "UnityEditor.Rendering.HighDefinition.ShaderGraph.HD";
                    target["m_Type"] = hd + "Target";
                    data.Single(o => o.S("m_ObjectId") == "lighting")["m_Type"] = hd + "LitSubTarget";
                    Obj("settings", "UnityEditor.Rendering.HighDefinition.ShaderGraph.SystemData")["m_SurfaceType"] = 1;
                    target["m_Datas"] = new JsonArray(Ref("settings"));
                }
                Property("start", "_Raw", "Vector3", Channels(-.5, -.75, .75));
                Property("range", "_Range", "Vector2", Channels(1, 0));
                MathNode("frac", "FractionNode", "start");
                MathNode("mask", "StepNode", "half", ("frac", 1));
                Connect("mask", 2, "BaseColor");
                MathNode("map", "RemapNode", ("frac", 1), Channels(0, 1), "range");
                MathNode("ease", "SmoothstepNode", Channels(0), Channels(1, 1, 1), ("map", 3));
                MathNode("square", "PowerNode", ("ease", 3), Channels(2, 2, 2));
                Block("Emission", Channels(0)); Connect("square", 2, "Emission");
                Property("v", "_V", "Vector2", Channels(.3, .4));
                MathNode("unit", "NormalizeNode", "v");
                MathNode("dot", "DotProductNode", ("unit", 1), Channels(1, 0));
                Connect("dot", 2, "Alpha");
                MathNode("length", "LengthNode", "v");
                Block("Occlusion", 1); Connect("length", 1, "Occlusion");
            }
            else if (product.StartsWith("call-", StringComparison.Ordinal))
            {
                var node = Tone("first", product switch
                {
                    "call-loop" => 703, "call-deep" => 710, "call-missing" => 755, "call-duplicate" => 705, _ => 701
                },
                    1, 0, .7);
                switch (product)
                {
                    case "call-feedback": Connect("first", 2, "first", 25); break;
                    case "call-guid": node["m_PropertyGuids"]![1] = Parameter(2); break;
                    case "call-input": node["m_PropertyIds"]![0] = 25; break;
                    case "call-target": node["m_SerializedSubGraph"] = "{\"subGraph\":{\"guid\":\"../fora\"}}"; break;
                    case "call-output": data.Single(o => o.S("m_ObjectId") == "first-2")["m_Type"] = graph + "Vector4MaterialSlot"; break;
                }
                Connect("first", 2, "BaseColor");
                Connect("first", 9, "Alpha");
                Tone("next", 701, 0, 1, .1);
                Property("strength", "_Brilho", "Vector1", .2);
                Connect("strength", 0, "next", -7);
                Block("Emission", Channels(0)); Connect("next", 2, "Emission");
                Block("Metallic", 0); Connect("next", 9, "Metallic");
            }
            else if (product is "callTexture" or "mixedTexture")
            {
                Property("file", "_Image", "Texture2D", new JsonObject { ["m_Guid"] = GuidOf(504) });
                data[^1]["useTilingAndOffset"] = true;
                foreach (var name in new[] { "first", "next" })
                {
                    Sub(name, GuidOf(702), [(407, Parameter(3), "Texture2DInput", null)], (1, "Vector4"), (2, "Vector1"));
                    Connect("file", 0, name, 407);
                }
                Connect("first", 1, "BaseColor");
                Connect(product == "mixedTexture" ? "next" : "first", 2, "Alpha");
            }
            else if (product == "math")
            {
                // Reproduz as portas de Add, Lerp e Saturate em Built-in Lit.
                // T é escalar. A tem 4 componentes e B tem 3.
                const string builtin = "UnityEditor.Rendering.BuiltIn.ShaderGraph.BuiltIn";
                target["m_Type"] = builtin + "Target";
                data.Single(o => o.S("m_ObjectId") == "lighting")["m_Type"] = builtin + "LitSubTarget";
                Property("start", "_Raw", "Vector4", Channels(0, 0, 0, 0));
                Node("end", "Vector3Node", (0, "Vector3MaterialSlot", false, null), (1, "Vector1MaterialSlot", true, .5),
                    (2, "Vector1MaterialSlot", true, 1), (3, "Vector1MaterialSlot", true, 0));
                MathNode("mix", "LerpNode", "start", "end", "half");
                MathNode("gain", "AddNode", ("mix", 3), Channels(-1, .25, .25));
                MathNode("cap", "SaturateNode", ("gain", 2));
                MathNode("wire", "RedirectNodeData", ("cap", 1));
                Connect("wire", 1, "BaseColor");
                Split("rgba", "dye");
                MathNode("alpha", "OneMinusNode", ("rgba", 4));
                Connect("alpha", 1, "Alpha");
                Block("Smoothness", 0);
                Property("polish", "_Brilho", "Vector1", .25);
                MathNode("subtract", "SubtractNode", "polish", .1);
                MathNode("clamp", "ClampNode", ("subtract", 2), .05, .6);
                Connect("clamp", 3, "Smoothness");
                Block("Metallic", 0);
                MathNode("negative", "NegateNode", "half");
                MathNode("absolute", "AbsoluteNode", ("negative", 1));
                MathNode("quotient", "DivideNode", ("absolute", 1), 2.0);
                MathNode("min", "MinimumNode", ("quotient", 2), .4);
                MathNode("max", "MaximumNode", ("min", 2), .2);
                Connect("max", 2, "Metallic");
                Block("Emission", Channels(0));
                Node("rgb", "CombineNode", (0, "Vector1MaterialSlot", true, 3), (1, "Vector1MaterialSlot", true, 2),
                    (2, "Vector1MaterialSlot", true, 0), (3, "Vector1MaterialSlot", true, 1), (5, "Vector3MaterialSlot", false, null));
                Connect("half", 0, "rgb", 2);
                Connect("rgb", 5, "Emission");
            }
            else if (product is "mask" or "colorMask" or "missingMask")
            {
                Property("map", "_Mask", "Texture2D", new JsonObject
                {
                    ["m_Guid"] = GuidOf(product switch { "mask" => 531, "colorMask" => 532, _ => 999 })
                });
                TextureSample("channels", false, "map");
                Block("Metallic", 0);
                Block("Smoothness", 0);
                Block("Occlusion", 0);
                Multiply("metalFactor", "channels", 6, "half");
                Connect("metalFactor", 2, "Metallic");
                Split("splitMask", "channels");
                Connect("splitMask", 4, "Smoothness");
                Connect("channels", 4, "Occlusion");
            }
            else if (product is "uv" or "uv1" or "uvcycle" or "uvconflict" or "sampleadd" or "normal" or "worldnormal" or "normaluv" or "missingnormal")
            {
                const string hd = "UnityEditor.Rendering.HighDefinition.ShaderGraph.HD";
                target["m_Type"] = hd + "Target";
                data.Single(o => o.S("m_ObjectId") == "lighting")["m_Type"] = hd + "LitSubTarget";
                var settings = Obj("settings", "UnityEditor.Rendering.HighDefinition.ShaderGraph.SystemData");
                settings["m_SurfaceType"] = 1;
                target["m_Datas"] = new JsonArray(Ref("settings"));
                Property("file", "_Image", "Texture2D", new JsonObject { ["m_Guid"] = GuidOf(504) });
                data[^1]["useTilingAndOffset"] = true;
                Property("repeat", "_Repeat", "Vector2", Channels(1, 1));
                Node("meshUv", "UVNode", (0, "Vector4MaterialSlot", false, null));
                data[^2]["m_OutputChannel"] = product == "uv1" ? 1 : 0;
                Node("shift", "Vector2Node", (0, "Vector2MaterialSlot", false, null),
                    (1, "Vector1MaterialSlot", true, .1), (2, "Vector1MaterialSlot", true, .25));
                Node("uv", "TilingAndOffsetNode", (0, "UVMaterialSlot", true, null),
                    (1, "Vector2MaterialSlot", true, null), (2, "Vector2MaterialSlot", true, null), (3, "Vector2MaterialSlot", false, null));
                if (product == "uvcycle") Connect("uv", 3, "uv");
                else Connect("meshUv", 0, "uv");
                Connect("repeat", 0, "uv", 1);
                Connect("shift", 0, "uv", 2);
                TextureSample("sample", true);
                if (product == "sampleadd")
                {
                    MathNode("colorSum", "AddNode", "sample", "half");
                    Connect("colorSum", 2, "BaseColor");
                }
                else Connect("sample", 0, "BaseColor");
                Split("axes", "sample");
                Connect("axes", 4, "Alpha");
                Block("Emission", Channels(0));
                TextureSample("emissive", product != "uvconflict");
                MathNode("boost", "DivideNode", "emissive", "half");
                Connect("boost", 2, "Emission");
                Node("NormalTS", "BlockNode", (0, "NormalMaterialSlot", true, null));
                data[^2]["m_SerializedDescriptor"] = "SurfaceDescription.NormalTS";
                blocks.Add(Ref("NormalTS"));
                if (product == "missingnormal")
                    Property("lost", "_Lost", "Texture2D", new JsonObject { ["m_Guid"] = GuidOf(999) });
                TextureSample("bump", product != "normaluv", product == "missingnormal" ? "lost" : "file");
                var bump = data.Single(n => n.S("m_ObjectId") == "bump");
                bump["m_TextureType"] = 1;
                bump["m_NormalMapSpace"] = product == "worldnormal" ? 1 : 0;
                if (product == "uv")
                {
                    Node("strength", "NormalStrengthNode", (0, "Vector3MaterialSlot", true, null),
                        (1, "Vector1MaterialSlot", true, .8), (2, "Vector3MaterialSlot", false, null));
                    Connect("bump", 0, "strength");
                    Connect("half", 0, "strength", 1);
                    Connect("strength", 2, "NormalTS");
                }
                else Connect("bump", 0, "NormalTS");
            }
            else if (product is "edges" or "power" or "range" or "zero" or "texstep" or "dotport")
            {
                if (product == "edges") MathNode("trigger", "SmoothstepNode", .5, .5, "half");
                if (product == "power") MathNode("trigger", "PowerNode", -1.0, "half");
                if (product == "range") MathNode("trigger", "RemapNode", "half", Channels(1, 1), Channels(1, 0));
                if (product == "zero")
                {
                    Property("nullVec", "_V", "Vector2", Channels(0));
                    MathNode("trigger", "NormalizeNode", "nullVec");
                }
                if (product == "texstep")
                {
                    Property("file", "_Image", "Texture2D", new JsonObject());
                    TextureSample("read", false);
                    MathNode("trigger", "StepNode", "half", "read");
                }
                if (product == "dotport")
                {
                    MathNode("trigger", "DotProductNode", "half", "half");
                    data[^1]["m_Type"] = graph + "DynamicVectorMaterialSlot";
                }
                Connect("trigger", product is "edges" or "range" ? 3 : product == "zero" ? 1 : 2, "BaseColor");
            }
            else if (product is "divide" or "limits" or "vector" or "badport" or "mathcycle")
            {
                if (product == "divide") MathNode("trigger", "DivideNode", "half", 0.0);
                if (product == "limits") MathNode("trigger", "ClampNode", "half", .7, .1);
                if (product == "badport") MathNode("trigger", "OneMinusNode", "half");
                if (product == "mathcycle") MathNode("trigger", "AddNode", ("trigger", 2), "half");
                if (product == "vector") Connect("dye", 0, "Alpha");
                else Connect("trigger", product == "limits" ? 3 : 2, "BaseColor");
            }
            else if (sample)
            {
                Property("file", "_Image", "Texture2D", new JsonObject());
                data[^1]["useTilingAndOffset"] = true;
                TextureSample("read", false);
                if (product == "") { Connect("read", 0, "BaseColor"); Connect("read", 7, "Alpha"); }
                else
                {
                    Multiply("tint", "read", 0, product == "double" ? "read" : "dye");
                    Multiply("opacity", "half", 0, "read", 7);
                    Connect("tint", 2, "BaseColor"); Connect("opacity", 2, "Alpha");
                }
            }
            else
            {
                if (broken)
                {
                    Node("custom", "CustomFunctionNode", (0, "Vector4MaterialSlot", false, null));
                    data[^2]["m_FunctionBody"] = "Indisponível";
                    Connect("custom", 0, "BaseColor");
                }
                else if (product == "cycle")
                {
                    Multiply("cycle", "cycle", 2, "half");
                    Connect("cycle", 2, "BaseColor");
                }
                else if (product == "depth")
                {
                    Multiply("step0", "dye", 0, "half");
                    for (int i = 1; i < 9; i++) Multiply("step" + i, "step" + (i - 1), 2, "half");
                    Connect("step8", 2, "BaseColor");
                }
                else if (product == "budget")
                {
                    Multiply("branch0", "dye", 0, "dye");
                    for (int i = 1; i < 6; i++)
                    {
                        string previous = "branch" + (i - 1);
                        Multiply("branch" + i, previous, 2, previous, 2);
                    }
                    Connect("branch5", 2, "BaseColor");
                }
                else if (product == "overflow")
                {
                    Node("huge", "Vector1Node", (0, "Vector1MaterialSlot", false, null));
                    data[^2]["m_Value"] = 1e30;
                    Multiply("overflow", "huge", 0, "huge");
                    Connect("overflow", 2, "BaseColor");
                }
                else if (product != "")
                {
                    Multiply("tint", "dye", 0, "half"); Connect("tint", 2, "BaseColor");
                }
                else
                {
                    Property("color", "CorDoMetal", "Color", new JsonObject { ["r"] = 1, ["g"] = 0, ["b"] = 1, ["a"] = 1 });
                    Connect("color", 0, "BaseColor");
                }
                Block("Metallic", .42);
                Block("Smoothness", 1);
                Property("polish", "_Brilho", "Vector1", .25);
                if (product == "") Connect("polish", 0, "Smoothness");
                else
                {
                    Multiply("balance", "polish", 0, "half"); Connect("balance", 2, "Smoothness");
                }
                Block("Emission", new JsonObject { ["x"] = 0, ["y"] = 0, ["z"] = 0 });
                Node("glow", "ColorNode", (0, "Vector4MaterialSlot", false, null));
                data[^2]["m_Color"] = new JsonObject
                {
                    ["mode"] = 1, ["color"] = new JsonObject { ["r"] = 2.5, ["g"] = .5, ["b"] = 0 }
                };
                if (product == "") Connect("glow", 0, "Emission");
                else
                {
                    if (product == "unsupported") Node("custom", "CustomFunctionNode", (0, "Vector4MaterialSlot", false, null));
                    Multiply("power", "glow", 0, product == "unsupported" ? "custom" : "polish");
                    Multiply("light", "power", 2, null);
                    Connect("light", 2, "Emission");
                }
                Node("fade", "Vector1Node", (0, "Vector1MaterialSlot", false, null));
                data[^2]["m_Value"] = .67; Connect("fade", 0, "Alpha");
            }
            if (collision) Obj("pipeline", "PropertyNode");
            return Save();
        }

        byte[] Mat(string title, int graphId) => System.Text.Encoding.UTF8.GetBytes("""
            --- !u!21 &2100000
            Material:
              m_Name: TITLE
              m_Shader: {fileID: -6465566751694194690, guid: GRAPHID, type: 3}
              m_SavedProperties:
                m_TexEnvs:
                - _Image:
                    m_Texture: {fileID: 2800000, guid: IMAGEID, type: 3}
                    m_Scale: {x: 3, y: 1}
                    m_Offset: {x: 0.2, y: 0.3}
                m_Floats:
                - _Brilho: 0.8
                - _Metallic: 1
                m_Colors:
                - CorDoMetal: {r: 1, g: 0.2, b: 0.4, a: 0.1}
                - _Repeat: {r: 2, g: 4, b: 0, a: 0}
                - _Raw: {r: 0.5, g: 0.5, b: 1, a: 0.3}
            """.Replace("TITLE", title).Replace("GRAPHID", GuidOf(graphId)).Replace("IMAGEID", GuidOf(504)));
        string fixture = Package("Grafos", [
            ..Group(500, "Assets/Cor.shadergraph", Make(false)),
            ..Group(501, "Assets/Metal.mat", Mat("Metal", 500)),
            ..Group(502, "Assets/Amostra.shadergraph", Make(true)),
            ..Group(503, "Assets/Cartaz.mat", Mat("Cartaz", 502)),
            ..Group(504, "Assets/Cor.png", Png()),
            ..Group(505, "Assets/Funcao.shadergraph", Make(false, true)),
            ..Group(506, "Assets/Conflito.shadergraph", Make(false, false, true)),
            ..Group(507, "Assets/Quebrado.shadergraph", "{\"m_Type\":"u8.ToArray())
        ]);
        var (plan, valid) = Task.Run(() => ConvertPackage(root, [fixture])).GetAwaiter().GetResult();
        var lit = valid.Objects("materials").Single(m => m.S("name") == "Metal");
        var sign = valid.Objects("materials").Single(m => m.S("name") == "Cartaz");
        Check(lit.S("color") == "#ff3366" && !lit.B("unlit") && Near(lit.N("metalness"), .42) &&
            Near(lit.N("roughness"), .2) && Near(lit.N("emissionIntensity"), 2.5) && Near(lit.N("opacity"), .67),
            "Propriedades, constantes e independência do alfa no Shader Graph.");
        Check(sign.B("unlit") && sign.S("alphaMode") == "blend" && Near(sign.N("tile"), 3) &&
            Pixel(valid, sign, "asset").A == 0 && valid.A("assets").Count == 1, "Amostra Texture2D e saída A.");
        Check(plan.Materials.Count == 2 && plan.Notes.Keys.Count(n => n.Contains("Material omitido.")) == 3 &&
            plan.Notes.Keys.Any(n => n.Contains("CustomFunctionNode")), "Recusar função, ID repetido e JSON incompleto.");
        Console.WriteLine("Shader Graph Lit e Unlit • propriedades do material, constantes, textura e rejeições OK.");

        string products = Package("Produtos", [
            ..Group(510, "Assets/Produto.shadergraph", Make(false, product: "lit")),
            ..Group(511, "Assets/Tinta.mat", Mat("Tinta", 510)),
            ..Group(512, "Assets/Amostra.shadergraph", Make(true, product: "unlit")),
            ..Group(513, "Assets/Impresso.mat", Mat("Impresso", 512)),
            ..Group(504, "Assets/Cor.png", Png()),
            ..Group(514, "Assets/Ciclo.shadergraph", Make(false, product: "cycle")),
            ..Group(515, "Assets/Excesso.shadergraph", Make(false, product: "depth")),
            ..Group(516, "Assets/Dupla.shadergraph", Make(true, product: "double")),
            ..Group(517, "Assets/Parcial.shadergraph", Make(false, product: "unsupported")),
            ..Group(518, "Assets/Ramos.shadergraph", Make(false, product: "budget")),
            ..Group(519, "Assets/Estouro.shadergraph", Make(false, product: "overflow"))
        ]);
        var (productPlan, converted) = Task.Run(() => ConvertPackage(root, [products])).GetAwaiter().GetResult();
        var tint = converted.Objects("materials").Single(m => m.S("name") == "Tinta");
        var print = converted.Objects("materials").Single(m => m.S("name") == "Impresso");
        Check(tint.S("color") == "#bc2349" && Near(tint.N("roughness"), .6) && Near(tint.N("emissionIntensity"), 6),
            "Multiply em luz linear, suavidade e emissão HDR com literal vetorial. " + tint);
        Check(print.S("color") == "#ff3366" && Near(print.N("opacity"), .5) && Near(print.N("tile"), 3) &&
            Pixel(converted, print, "asset").A == 0, "Multiply de textura com RGB e saída A independente.");
        var notes = string.Join(" / ", productPlan.Notes.Keys);
        Check(productPlan.Materials.Count == 3 && notes.Contains("Ciclo em Multiply") && notes.Contains("oito níveis")
            && notes.Contains("duas amostras") && notes.Contains("Emission omitido") && notes.Contains("CustomFunctionNode")
            && notes.Contains("64 visitas") && notes.Contains("não finito"),
            "Limites de Multiply e diagnóstico por canal. " + notes);
        Console.WriteLine("Shader Graph Multiply • cor linear, HDR, textura, alfa, ciclos e limites OK.");

        using var maskBitmap = new Bitmap(2, 1, PixelFormat.Format32bppArgb);
        maskBitmap.SetPixel(0, 0, Color.FromArgb(64, 128, 16, 200));
        maskBitmap.SetPixel(1, 0, Color.FromArgb(0, 130, 40, 100));
        using var maskPng = new MemoryStream();
        maskBitmap.Save(maskPng, ImageFormat.Png);
        string expressions = Package("Operacoes", [
            ..Group(520, "Assets/Operacoes.shadergraph", Make(false, product: "math")),
            ..Group(521, "Assets/Mistura.mat", Mat("Mistura", 520)),
            ..Group(522, "Assets/Repetir.shadergraph", Make(false, product: "uv")),
            ..Group(523, "Assets/Neon.mat", Mat("Neon", 522)),
            ..Group(504, "Assets/Cor.png", Png()),
            ..Group(524, "Assets/Desalinhado.shadergraph", Make(false, product: "uvconflict")),
            ..Group(525, "Assets/Tangente.shadergraph", Make(false, product: "normal")),
            ..Group(526, "Assets/Mundo.shadergraph", Make(false, product: "worldnormal")),
            ..Group(527, "Assets/OutraUV.shadergraph", Make(false, product: "normaluv")),
            ..Group(528, "Assets/SemMapa.shadergraph", Make(false, product: "missingnormal")),
            ..Group(531, "Assets/Mascara.png", maskPng.ToArray(), "TextureImporter:\n  mipmaps:\n    sRGBTexture: 0"),
            ..Group(532, "Assets/Albedo.png", maskPng.ToArray(), "TextureImporter:\n  mipmaps:\n    sRGBTexture: 1"),
            ..Group(533, "Assets/Canais.shadergraph", Make(false, product: "mask")),
            ..Group(534, "Assets/CanaisSRGB.shadergraph", Make(false, product: "colorMask")),
            ..Group(535, "Assets/Pendente.shadergraph", Make(false, product: "missingMask"))
        ]);
        var (mathPlan, materialSet) = Task.Run(() => ConvertPackage(root, [expressions])).GetAwaiter().GetResult();
        var surfaces = materialSet.Objects("materials").ToDictionary(m => m.S("name"));
        var messages = string.Join(" / ", mathPlan.Notes.Keys);
        Check(surfaces.Count == 10 && surfaces.ContainsKey("Mistura") && surfaces.ContainsKey("Neon") &&
            surfaces.ContainsKey("Desalinhado"), "Faltam materiais na prova de expressões. " + messages);
        var linear = surfaces["Canais"];
        var srgb = surfaces["CanaisSRGB"];
        var maskA = Pixel(materialSet, linear, "metalRoughMap");
        var maskB = Pixel(materialSet, linear, "occlusionMap", 1);
        var maskColor = Pixel(materialSet, srgb, "metalRoughMap");
        Check(linear.S("metalRoughMap") == linear.S("occlusionMap") && Near(linear.N("roughness"), 1) && Near(linear.N("metalness"), 1) &&
            (maskA.R, maskA.G, maskA.B) == (128, 191, 100) && (maskB.R, maskB.G, maskB.B) == (130, 255, 50) &&
            (maskColor.R, maskColor.G, maskColor.B) == (55, 191, 74),
            $"Separação de RGB linear e sRGB, canal A sem curva e fator metálico. {maskA} {maskB} {maskColor}");
        Check(surfaces["Pendente"].S("metalRoughMap") == "" && messages.Contains("Inclua a imagem da máscara"),
            "Manter o material sem os canais cuja imagem falta.");
        var mix = surfaces["Mistura"];
        Check(mix.S("color") == "#00ffe1" && Near(mix.N("opacity"), .9) && Near(mix.N("metalness"), .25) &&
            Near(mix.N("roughness"), .4) && Near(mix.N("emissionIntensity"), 3),
            "Composição de vetores, expressão linear e limites numéricos. " + mix);
        var neon = surfaces["Neon"];
        Check(Near(neon.N("tile"), 6) && Near(neon.N("tileY"), 4) &&
            Near(SceneData.Number(neon["offsetUV"]![0]), .5) && Near(SceneData.Number(neon["offsetUV"]![1]), -3.55) &&
            neon.S("asset") != "" && neon.S("asset") == neon.S("emissionMap") && Near(neon.N("emissionIntensity"), 2) &&
            Pixel(materialSet, neon, "asset").A == 0, "Coordenação das UVs da textura com a emissão e o alfa. " + neon);
        Check(neon.S("asset") == neon.S("normalMap") && Near(neon.N("normalScale"), .5) && neon.B("normalYUp") &&
            surfaces["Tangente"].S("normalMap") != "" && Near(surfaces["Tangente"].N("normalScale"), 1),
            "Normal tangente aplicada diretamente e com Normal Strength.");
        Check(surfaces["Mundo"].S("normalMap") == "" && surfaces["OutraUV"].S("normalMap") == "" &&
            surfaces["SemMapa"].S("normalMap") == "" && messages.Contains("espaço tangente") &&
            messages.Contains("mesmas UVs das texturas de cor") && messages.Contains("Inclua a textura da normal"),
            "Ignorar só o canal da normal ausente ou incompatível. " + messages);
        var mismatch = surfaces["Desalinhado"];
        Check(mismatch.S("asset") != "" && mismatch.S("emissionMap") == "" && messages.Contains("mesmas UVs"),
            "Preservar a base quando a textura emissiva precisa de outras UVs. " + messages);
        foreach (string variant in new[] { "curve", "curveHD" })
        {
            var reader = new UnityShaderGraph(System.Text.Encoding.UTF8.GetString(Make(false, product: variant)));
            var surface = reader.Project(new UnityBlock("Material", 0), _ => { });
            var m = surface.Material;
            Check(Near(m.Read("_BaseColor", "r"), 1) && Near(m.Read("_BaseColor", "g", 1), 0) &&
                Near(m.Read("_BaseColor", "b"), 1) && Near(m.Read("_BaseColor", "a"), .6) && Near(surface.Occlusion, .5) &&
                Near(m.Read("_EmissionColor", "r"), .25) && Near(m.Read("_EmissionColor", "g"), .84375 * .84375) &&
                Near(m.Read("_EmissionColor", "b"), .15625 * .15625), "Curva, máscara e reduções vetoriais de " + variant);
        }
        foreach (var (variant, expected) in new[]
        {
            ("uv1", "Somente UV0"), ("uvcycle", "Ciclo"), ("sampleadd", "incompatível com Add"),
            ("edges", "limites crescentes"), ("power", "expoente inválido"), ("range", "entrada nulo"),
            ("zero", "Normalize requer"), ("texstep", "incompatível com Step"), ("dotport", "Porta 2 incompatível"),
            ("divide", "Divisão por zero"), ("limits", "Limites invertidos"), ("vector", "Escolha um canal"),
            ("badport", "Ligação incompatível"), ("mathcycle", "Ciclo em Add")
        })
        {
            var reader = new UnityShaderGraph(System.Text.Encoding.UTF8.GetString(Make(false, product: variant)));
            string reason = "";
            try { reader.Project(new UnityBlock("Material", 0), _ => { }); }
            catch (InvalidDataException e) { reason = e.Message; }
            Check(reason.Contains(expected), "Rejeição de " + variant + ". " + reason);
        }
        Console.WriteLine("Shader Graph • curvas URP e HDRP, vetores, UV0, máscaras lineares e sRGB, normal, emissão e 14 rejeições OK.");

        var filesSub = new List<Member>();
        void Include(int id, string name, string variant) => filesSub.AddRange(Group(id,
            "Assets/Grafos/" + name + (variant.StartsWith("child", StringComparison.Ordinal) ? ".shadersubgraph" : ".shadergraph"),
            Make(false, product: variant)));
        Include(700, "Propriedades", "child");
        Include(701, "Aninhado", "child-700");
        Include(702, "Amostra", "child-sample");
        Include(703, "LoopA", "child-704"); Include(704, "LoopB", "child-703");
        Include(705, "Repeticao", "child-duplicate");
        for (int n = 710; n <= 715; n++) Include(n, "Chamada" + n, "child-" + (n + 1));
        Include(716, "Fim", "child");
        Include(720, "Composto", "call-values"); Include(721, "Imagem", "callTexture");
        Include(722, "Troca", "mixedTexture");
        int number = 723;
        foreach (string mode in new[] { "guid", "input", "target", "output", "loop", "missing", "deep", "duplicate", "feedback" })
            Include(number++, "Invalido" + mode, "call-" + mode);
        filesSub.AddRange(Group(735, "Assets/Editorial.mat", Mat("Editorial", 720)));
        filesSub.AddRange(Group(736, "Assets/Estampa.mat", Mat("Estampa", 721)));
        filesSub.AddRange(Group(504, "Assets/Estampa.png", Png()));
        string packageSub = Package("Subgrafos", [..filesSub]);
        var nested = Task.Run(() => ConvertPackage(root, [packageSub])).GetAwaiter().GetResult();
        var projected = nested.Valid.Objects("materials").ToDictionary(m => m.S("name"));
        string diagnostics = string.Join(" / ", nested.Plan.Notes.Keys);
        Check(projected.Count == 2 && projected.ContainsKey("Editorial") && projected.ContainsKey("Estampa"),
            "Somente os materiais raiz compatíveis devem ser criados. " + diagnostics);
        var instance = projected["Editorial"];
        Check(instance.S("color") == "#ff0000" && instance.S("emission") == "#00ff00" && Near(instance.N("opacity"), .35)
            && Near(instance.N("metalness"), .4), "Parâmetros isolados, subgrafo aninhado e valor substituído pelo .mat. " + instance);
        var picture = projected["Estampa"];
        Check(picture.S("asset") != "" && Near(picture.N("tile"), 3) && Pixel(nested.Valid, picture, "asset").A == 0,
            "UVs, cor e transparência da textura no subgrafo. " + picture);
        foreach (string reason in new[] { "Alfa separado", "duplicado no subgrafo", "GUID do subgrafo", "tipo de saída",
            "Ciclo entre arquivos", GuidOf(755), "seis níveis", "Ciclo nas portas", "GUID ausente ou repetido" })
            Check(diagnostics.Contains(reason), "Faltou o diagnóstico " + reason + ". " + diagnostics);
        Check(nested.Plan.Notes.Keys.Count(n => n.Contains("Material omitido.")) == 10, "Rejeições de subgrafos. " + diagnostics);
        Console.WriteLine("Subgrafos • parâmetros, instâncias, aninhamento, textura e 10 rejeições OK.");

        static void CheckInvert(JsonObject material, double intensity)
        {
            var graph = material["graph"]!.AsObject();
            var list = graph.Objects("nodes").ToArray();
            Check(list.Length == 3 && list[0].S("op") == "base" &&
                list[1].S("op") == "invert" && list[1].S("a") == list[0].S("id") &&
                list[2].S("op") == "mix" && Near(list[2].N("value"), intensity) &&
                list[2].S("a") == list[0].S("id") && list[2].S("b") == list[1].S("id") &&
                list[2].S("id") == graph.S("output") && MaterialProgram.Generate(graph).Contains("lerp("),
                "Fullscreen · reuso do BlitSource, inversão e intensidade. " + graph);
        }
        string passes = Package("Passes", [
            ..Group(760, "Assets/Inverter.shadergraph", Make(false, product: "screen")),
            ..Group(761, "Assets/Negativo.mat", Mat("Negativo", 760)),
            ..Group(762, "Assets/Faixas.shadergraph", Make(false, product: "screen-time")),
            ..Group(763, "Assets/Outro.shadergraph", Make(false, product: "screen-buffer")),
            ..Group(764, "Assets/UV.shadergraph", Make(false, product: "screen-uv")),
            ..Group(765, "Assets/Alpha.shadergraph", Make(false, product: "screen-alpha")),
            ..Group(766, "Assets/Mascara.shadergraph", Make(false, product: "screen-stencil")),
            ..Group(767, "Assets/Profundidade.shadergraph", Make(false, product: "screen-depth")),
            ..Group(768, "Assets/Mistura.shadergraph", Make(false, product: "screen-blend")),
            ..Group(769, "Assets/Loop.shadergraph", Make(false, product: "screen-cycle")),
            ..Group(770, "Assets/Funcao.shadergraph", Make(false, product: "screen-custom")),
            ..Group(771, "Assets/Intervalo.shadergraph", Make(false, product: "screen-limit"))
        ]);
        var screen = Task.Run(() => ConvertPackage(root, [passes])).GetAwaiter().GetResult();
        var screenDiagnostics = string.Join(" / ", screen.Plan.Notes.Keys);
        Check(screen.Plan.Materials.Count == 2 && screen.Plan.Notes.Keys.Count(k => k.Contains("Material omitido.")) == 9 &&
            screenDiagnostics.Contains("Passes de tela") && screenDiagnostics.Contains("Ciclo no passe") && screenDiagnostics.Contains("CustomFunctionNode") &&
            screenDiagnostics.Contains("BlitSource") && screenDiagnostics.Contains("alfa fixo") && screenDiagnostics.Contains("stencil"), "Fullscreen. " + screenDiagnostics);
        var filters = screen.Valid.Objects("materials").ToDictionary(m => m.S("name"));
        CheckInvert(filters["Negativo"], .8);
        var animation = filters["Faixas"]["graph"]!.AsObject();
        var operations = animation.Objects("nodes").Select(n => n.S("op")).ToHashSet();
        Check(operations.SetEquals(["base", "uv", "y", "time", "sine", "multiply", "number", "subtract", "add", "fraction"]) &&
            MaterialProgram.Generate(animation).Contains("sin("), "Tempo e coordenadas no grafo de tela. " + animation);
        JsonObject ScreenCurve(string variant)
        {
            var source = Make(false, product: "screen-curve" + variant);
            var reader = new UnityShaderGraph(System.Text.Encoding.UTF8.GetString(source));
            return reader.Fullscreen(new UnityBlock("Material", 0)) ?? throw new Exception("Faltou o passe URP.");
        }
        var curveGraph = ScreenCurve("");
        var curveNodes = curveGraph.Objects("nodes").ToDictionary(n => n.S("id"));
        JsonObject ReadOp(string id, string expected)
        {
            var n = curveNodes[id];
            Check(n.S("op") == expected, "Operação Fullscreen esperada " + expected + ". " + n);
            return n;
        }
        JsonObject RightNumber(JsonObject n, double expected)
        {
            Check(Near(ReadOp(n.S("b"), "number").N("value"), expected), "Operando de " + n);
            return curveNodes[n.S("a")];
        }
        var cap = RightNumber(ReadOp(curveGraph.S("output"), "min"), 1);
        var gate = RightNumber(ReadOp(cap.S("id"), "max"), 0);
        Check(gate.S("op") == "step" && Near(ReadOp(gate.S("a"), "number").N("value"), .25),
            "A entrada A de Step é o limiar.");
        var smooth = ReadOp(gate.S("b"), "smooth");
        var shifted = RightNumber(ReadOp(smooth.S("a"), "divide"), .5);
        var high = RightNumber(ReadOp(shifted.S("id"), "subtract"), .25);
        var low = RightNumber(ReadOp(high.S("id"), "min"), .875);
        var absolute = RightNumber(ReadOp(low.S("id"), "max"), .125);
        var negative = RightNumber(ReadOp(ReadOp(absolute.S("id"), "abs").S("a"), "divide"), -2);
        Check(negative.S("op") == "subtract" && Near(ReadOp(negative.S("a"), "number").N("value"), 0)
            && ReadOp(negative.S("b"), "base") != null && MaterialProgram.Generate(curveGraph).Contains("smoothstep("),
            "Negate, Divide e Smoothstep com entrada de câmera.");
        foreach (var (variant, message) in new[]
        {
            ("-flat", "limites crescentes"), ("-reverse", "limites crescentes"), ("-rgb", "canais RGB"),
            ("-zero", "Divisor Fullscreen"), ("-tiny", "Divisor Fullscreen"), ("-variable", "valor direto"),
            ("-clamp", "Limites invertidos")
        })
        {
            string reason = "";
            try { ScreenCurve(variant); }
            catch (InvalidDataException e) { reason = e.Message; }
            Check(reason.Contains(message), "Rejeição de Fullscreen " + variant + ". " + reason);
        }
        Console.WriteLine("Fullscreen URP • inversão, curvas por pixel, tempo, UV e 16 rejeições OK.");

        // Dois materiais compartilham o mesmo grafo, com intensidade independente.
        // O terceiro colore o quadro e ajusta saturação e contraste antes de exibi-lo.
        byte[] ScreenSettings(string title, int id, double intensity) =>
            System.Text.Encoding.UTF8.GetBytes(FormattableString.Invariant($$"""
                --- !u!21 &2100000
                Material:
                  m_Name: {{title}}
                  m_Shader: {fileID: -6465566751694194690, guid: {{GuidOf(id)}}, type: 3}
                  m_SavedProperties:
                    m_Floats:
                    - _Brilho: {{intensity}}
                """));
        var screenMaterials = Package("MateriaisDeTela", [
            ..Group(780, "Assets/Inversao.shadergraph", Make(false, product: "screen")),
            ..Group(781, "Assets/Fraco.mat", ScreenSettings("Fraco", 780, .15)),
            ..Group(782, "Assets/Forte.mat", ScreenSettings("Forte", 780, .95)),
            ..Group(783, "Assets/Basico.mat", ScreenSettings("Basico", 784, 1)),
            ..Group(784, "Assets/Colorir.shadergraph", Make(false, product: "screen-basic"))
        ]);
        var imported = Task.Run(() => ConvertPackage(root, [screenMaterials])).GetAwaiter().GetResult();
        var effects = imported.Valid.Objects("materials").ToDictionary(m => m.S("name"));
        Check(effects.Count == 3, "Materiais de tela. " + string.Join(" / ", imported.Plan.Notes.Keys));
        CheckInvert(effects["Fraco"], .15);
        CheckInvert(effects["Forte"], .95);
        var full = effects["Basico"]["graph"]!.AsObject();
        var fx = full.Objects("nodes").ToArray();
        Check(fx.Count(n => n.S("op") == "base") == 1 && fx.Single(n => n.S("op") == "color").S("color") == "#ff8000" &&
            Near(fx.Single(n => n.S("op") == "mix").N("value"), .4) && fx.Any(n => n.S("op") == "gray") &&
            fx.Any(n => n.S("op") == "number" && Near(n.N("value"), 1.25)) && MaterialProgram.Generate(full).Contains("dot("),
            "Fullscreen • tonalidade, saturação e contraste. " + full);
        ImportedScreens(imported.Valid);
    }

    static void ImportedSpotCurves(string root)
    {
        string file = Path.Combine("fixtures", "Cones.unity");
        string Source(int id, string name, int kind, string inner) => $$"""
            --- !u!1 &{{id}}
            GameObject:
              m_Name: {{name}}
            --- !u!4 &{{id + 1}}
            Transform:
              m_GameObject: {fileID: {{id}}}
            --- !u!108 &{{id + 2}}
            Light:
              m_GameObject: {fileID: {{id}}}
              m_Type: {{kind}}
              m_SpotAngle: 64
              {{inner}}
            """ + "\n";
        File.WriteAllText(file, Source(10, "Sala", 0, "m_InnerSpotAngle: 16") +
            Source(20, "Eixo", 0, "m_InnerSpotAngle: 0") + Source(30, "Antiga", 0, "") +
            Source(40, "Ponto", 2, "m_InnerSpotAngle: 16") + Source(50, "Fechada", 0, "m_InnerSpotAngle: 80") +
            Source(60, "Curta", 0, "m_ShapeRadius: 0.012") + Source(70, "Longa", 2, "m_ShapeRadius: 0.125") +
            Source(80, "Zero", 0, "m_ShapeRadius: 0") + Source(90, "Sol", 1, "m_ShapeRadius: 0.037") +
            Source(100, "Inválida", 2, "m_ShapeRadius: -1") + Source(110, "Área", 3, "m_ShapeRadius: 2") +
            Source(120, "Infinita", 2, "m_ShapeRadius: .inf") + Source(130, "Sombra", 2, "m_ShadowRadius: 0.5") +
            Source(140, "Ampla", 2, "m_ShapeRadius: 1001"));
        var (_, valid) = Task.Run(() => ConvertPackage(root, [file])).GetAwaiter().GetResult();
        var world = JsonNode.Parse(valid.ToJsonString())!.AsObject().Objects("scenes").Last();
        JsonNode Lamp(string name) => world.Objects("entities").Single(e => e.S("name") == name)["light"]!;
        Check(Lamp("Sala").B("quadraticSpot") && Near(Lamp("Sala").N("penumbra"), .75) &&
            Lamp("Eixo").B("quadraticSpot") && Near(Lamp("Eixo").N("penumbra"), 1) &&
            Near(Lamp("Fechada").N("penumbra"), 0), "Curva e ângulos do holofote após reimportação.");
        Check(Lamp("Antiga")["quadraticSpot"] == null && Near(Lamp("Antiga").N("penumbra"), .2) &&
            Lamp("Ponto")["quadraticSpot"] == null, "Preservar luzes pontuais e o cone sem ângulo interno.");
        Check(Near(Lamp("Curta").N("sourceRadius"), .012) && Near(Lamp("Longa").N("sourceRadius"), .125) &&
            Lamp("Zero")["sourceRadius"] != null && Lamp("Zero").N("sourceRadius") == 0,
            "Raio explícito em metros na luz pontual e no holofote, inclusive zero.");
        foreach (string name in new[] { "Sol", "Ponto", "Antiga", "Inválida", "Área", "Infinita", "Sombra", "Ampla" })
            Check(Lamp(name)["sourceRadius"] == null, "Preservar raio implícito em " + name);
        Console.WriteLine("Curvas Spot e raio da fonte na importação, reabertura e reimportação OK.");
    }

    static void LocalVolumes(string root)
    {
        string scene = Path.Combine("fixtures", "Volumes.unity");
        string profile = Path.Combine("fixtures", "Cor.asset");
        File.WriteAllText(profile + ".meta", "guid: " + GuidOf(51));
        File.WriteAllText(profile, """
            --- !u!114 &11400000
            MonoBehaviour:
              m_Script: {fileID: 11500000, guid: d7fd9488000d3734a9e00ee676215985, type: 3}
              components:
              - {fileID: -55}
            --- !u!114 &-55
            MonoBehaviour:
              m_Script: {fileID: 11500000, guid: 66f335fb1ffd8684294ad653bf1c7564, type: 3}
              saturation:
                m_OverrideState: 0
                m_Value: 57
              postExposure:
                m_OverrideState: 1
                m_Value: 1.25
            """);
        File.WriteAllText(scene, """
            --- !u!1 &10
            GameObject:
              m_Name: Sala
            --- !u!4 &11
            Transform:
              m_GameObject: {fileID: 10}
              m_LocalPosition: {x: 3, y: 0, z: 8}
              m_LocalRotation: {x: 0, y: 0.7071068, z: 0, w: 0.7071068}
            --- !u!65 &12
            BoxCollider:
              m_GameObject: {fileID: 10}
              m_Size: {x: 8, y: 4, z: 2}
              m_IsTrigger: 1
            --- !u!114 &13
            MonoBehaviour:
              m_GameObject: {fileID: 10}
              m_Script: {fileID: 11500000, guid: 172515602e62fb746b5d573b38a5fe58, type: 3}
              m_IsGlobal: 0
              blendDistance: 2
              weight: 0.6
              sharedProfile: {fileID: 11400000, guid: PROFILE, type: 2}
            """.Replace("PROFILE", GuidOf(51)));
        var (plan, valid) = Task.Run(() => ConvertPackage(root, [scene, profile])).GetAwaiter().GetResult();
        var world = valid.Objects("scenes").Last();
        var local = world.Objects("volumes").Single();
        Check(local.A("overrides").Count == 1 && local.S("name") == "Sala" && local.B("local") &&
            !plan.Notes.Keys.Any(n => n.Contains("script omitido")), "Perfil importado sem C# do usuário.");
        Check(Near(ColorVolume.Blend(world, new(3, 0, -11)).Grade.X, .75) &&
            Near(ColorVolume.Blend(world, new(5, 0, -8)).Grade.X, .5625) &&
            ColorVolume.Blend(world, new(7, 0, -8)) == default, "Caixa girada, peso e distância quadrática.");
        Check(local["additionalShapes"] == null, "O volume simples conserva o formato original.");
        string rooms = Path.Combine("fixtures", "Salas.unity");
        File.WriteAllText(rooms, File.ReadAllText(scene) + "\n" + """
            --- !u!135 &14
            SphereCollider:
              m_GameObject: {fileID: 10}
              m_Center: {x: 0, y: 8, z: 0}
              m_Radius: 1
            --- !u!135 &15
            SphereCollider:
              m_GameObject: {fileID: 10}
              m_Center: {x: 0, y: -8, z: 0}
              m_Enabled: 0
              m_Radius: 2
            --- !u!65 &16
            BoxCollider:
              m_GameObject: {fileID: 10}
              m_Center: {x: 0, y: 16, z: 0}
              m_Size: {x: 6, y: 2, z: 1}
            --- !u!135 &17
            SphereCollider:
              m_GameObject: {fileID: 10}
              m_Center: {x: 0, y: 1, z: 0}
              m_Radius: 1
            """);
        var (_, combined) = Task.Run(() => ConvertPackage(root, [rooms, profile])).GetAwaiter().GetResult();
        var saved = JsonNode.Parse(combined.ToJsonString())!.AsObject().Objects("scenes").Last();
        var joined = saved.Objects("volumes").Single();
        float Sample(float x, float y, float z = -8) => ColorVolume.Blend(saved, new(x, y, z)).Grade.X;
        Check(joined.A("additionalShapes").Count == 3 && Near(Sample(3, 1), .75) && Near(Sample(3, 8), .75) &&
            Near(Sample(3, 6), .5625) && Near(Sample(3, 5), 0) && Near(Sample(3, -8), 0) &&
            Near(Sample(3, 16, -10), .75) && Near(Sample(4.5f, 16), .5625),
            "Uma camada, formas ativas, menor distância e mistura única na interseção.");
        var pose = System.Numerics.Matrix4x4.CreateScale(2, 1, 1) * System.Numerics.Matrix4x4.CreateTranslation(12, 0, 0);
        float Moved(float x, bool active = true) => ColorVolume.Blend(saved, new(x, 8, 0), 65535,
            _ => new ColorVolume.Owner(pose, active, 0)).Grade.X;
        Check(Near(Moved(14), .75) && Near(Moved(15), .5625) && Near(Moved(12, false), 0),
            "O centro e o raio da esfera adicional acompanham o dono.");
        Console.WriteLine("União de quatro formas, colisor desativado, reabertura e transformação do dono OK.");
        var free = ColorVolume.Neutral("Livre");
        free["local"] = true; free["radius"] = .5; free["falloff"] = 0; free["exposure"] = 2;
        var linked = free.DeepClone().AsObject();
        free["additionalShapes"] = new JsonArray(new JsonObject { ["center"] = new JsonArray(7, 0, 0), ["radius"] = 1 });
        linked["owner"] = "raiz"; linked["exposure"] = 1;
        var layers = new List<ColorVolume.Layer>();
        ColorVolume.Collect(layers, new JsonObject { ["volumes"] = new JsonArray(free, linked) },
            "@extra/", new(10, 0, 0));
        float Exposure(float x) => ColorVolume.BlendLayers(layers, new(x, 0, 0), 65535,
            id => id == "@extra/raiz" ? new ColorVolume.Owner(System.Numerics.Matrix4x4.CreateTranslation(14, 0, 0), true, 0) : null,
            false).Grade.X;
        Check(Near(Exposure(10), 2) && Near(Exposure(14), 1) && Near(Exposure(0), 0) && Near(Exposure(24), 0) &&
            Near(Exposure(17), 2) && Near(Exposure(7), 0),
            "Volumes aditivos com deslocamento único e identidade de cena na prévia.");
        Console.WriteLine("Volume local com perfil .asset avulso, rotação e máscara de parâmetros confirmados.");
        LensProfiles(root, scene, profile);
        LiftGammaGainProfiles(root, scene, profile);
    }

    static void VerifyWheel(JsonObject layer, string wheel, bool enabled, params double[] expected)
    {
        var channels = layer.A("overrides").Select(item => item!.ToString()).ToHashSet();
        for (int i = 0; i < 4; i++)
        {
            string key = wheel + "RGBW"[i];
            Check(channels.Contains(key) == enabled && layer[key] != null && Near(layer.N(key), expected[i]),
                "Valor e máscara de " + key + " no perfil LiftGammaGain.");
        }
    }

    static void VerifyActiveWheels(JsonObject layer)
    {
        VerifyWheel(layer, "lift", true, 1, .875, .75, -.125);
        VerifyWheel(layer, "gamma", true, .75, 1, .875, .0625);
        VerifyWheel(layer, "gain", true, .875, .75, 1, .25);
    }

    static void LiftGammaGainProfiles(string root, string scene, string profile)
    {
        foreach (string mode in new[] { "URP", "HDRP", "sem canais", "parcial" })
        {
            bool full = mode is "URP" or "HDRP";
            bool partial = mode == "parcial";
            string script = mode == "HDRP" ? "da5ab44aadfb1804db5fd470983ac1b8" : "5485954d14dfb9a4c8ead8edb0ded5b1";
            string gain = partial ? "{x: 3, y: -1, w: 4}" : "{x: 0.875, y: 0.75, z: 1, w: 0.25}";
            File.WriteAllText(profile, $$"""
                --- !u!114 &11400000
                MonoBehaviour:
                  m_Script: {fileID: 11500000, guid: d7fd9488000d3734a9e00ee676215985, type: 3}
                  components:
                  - {fileID: -1}
                --- !u!114 &-1
                MonoBehaviour:
                  m_Script: {fileID: 11500000, guid: {{script}}, type: 3}
                  lift:
                    m_OverrideState: {{(full || partial ? 1 : 0)}}
                    m_Value: {x: 1, y: 0.875, z: 0.75, w: {{(partial ? "-3" : "-0.125")}} }
                  gamma:
                    m_OverrideState: {{(full ? 1 : 0)}}
                    m_Value: {x: 0.75, y: 1, z: 0.875, w: 0.0625}
                  gain:
                    m_OverrideState: {{(full || partial ? 1 : 0)}}
                    m_Value: {{gain}}
                """);
            var (plan, valid) = Task.Run(() => ConvertPackage(root, [scene, profile])).GetAwaiter().GetResult();
            var layer = valid.Objects("scenes").Last().Objects("volumes").Single();
            Check(!plan.Notes.Keys.Any(n => n.Contains("sem conversão")) && layer.A("effects").Single()!.ToString() == "LiftGammaGain"
                && layer.A("overrides").Count == (full ? 12 : partial ? 8 : 0), "Perfil LiftGammaGain " + mode);
            if (full) VerifyActiveWheels(layer);
            else
            {
                VerifyWheel(layer, "gamma", false, 1, 1, 1, 0);
                VerifyWheel(layer, "lift", partial, partial ? [1, .875, .75, -1] : [1, 1, 1, 0]);
                VerifyWheel(layer, "gain", partial, partial ? [2, 0, 1, 1] : [1, 1, 1, 0]);
            }
        }
        Console.WriteLine("LiftGammaGain URP e HDRP • valores, limites e máscaras completas, parciais e vazias OK.");
    }

    static void LensProfiles(string root, string scene, string profile)
    {
        foreach (bool hd in new[] { false, true })
        {
            File.WriteAllText(profile, """
                --- !u!114 &11400000
                MonoBehaviour:
                  m_Script: {fileID: 11500000, guid: d7fd9488000d3734a9e00ee676215985, type: 3}
                  components:
                  - {fileID: -1}
                  - {fileID: -2}
                  - {fileID: -3}
                --- !u!114 &-1
                MonoBehaviour:
                  m_Script: {fileID: 11500000, guid: LENS, type: 3}
                  intensity:
                    m_OverrideState: 0
                    m_Value: 0.9
                  center:
                    m_OverrideState: 1
                    m_Value: {x: 0.625, y: 0.125}
                  xMultiplier:
                    m_OverrideState: 1
                    m_Value: 0.25
                  yMultiplier:
                    m_OverrideState: 1
                    m_Value: 0.75
                  scale:
                    m_OverrideState: 1
                    m_Value: 1.375
                --- !u!114 &-2
                MonoBehaviour:
                  m_Script: {fileID: 11500000, guid: GLOW, type: 3}
                  tint:
                    m_OverrideState: 1
                    m_Value: {r: 0.25, g: 0.5, b: 1, a: 1}
                --- !u!114 &-3
                MonoBehaviour:
                  m_Script: {fileID: 11500000, guid: GRAIN, type: 3}
                  response:
                    m_OverrideState: 1
                    m_Value: 0.375
                """
                .Replace("LENS", hd ? "9c1bfcd0f0fa7b8468f281d6bbbaf320" : "c5e1dc532bcb41949b58bc4f2abfbb7e")
                .Replace("GLOW", hd ? "24f077503be6ae942a1e1245dbd53ea9" : "0b2db86121404754db890f4c8dfe81b2")
                .Replace("GRAIN", hd ? "5a6b00fcf518bb94a90b408492e07b44" : "29fa0085f50d5e54f8144f766051a691"));
            var (plan, valid) = Task.Run(() => ConvertPackage(root, [scene, profile])).GetAwaiter().GetResult();
            var layer = valid.Objects("scenes").Last().Objects("volumes").Single();
            Check(!plan.Notes.Keys.Any(n => n.Contains("sem conversão")) && layer.A("overrides").Count == 7 &&
                layer.N("distortion") == 0, "Importar apenas as substituições marcadas no perfil.");
            VerifyLensProfile(layer);
        }
        Console.WriteLine("Centro, eixos, escala, cor do brilho e resposta do grão confirmados em URP e HDRP.");
    }

    static void VerifyLensProfile(JsonObject layer)
    {
        var channels = layer.A("overrides").Select(c => c!.ToString()).ToHashSet();
        Check(channels.IsSupersetOf(["lensX", "lensY", "lensAxisX", "lensAxisY", "lensScale", "bloomTint", "grainResponse"]) &&
            Near(layer.N("lensX"), .625) && Near(layer.N("lensY"), .875) &&
            Near(layer.N("lensAxisX"), .25) && Near(layer.N("lensAxisY"), .75) &&
            Near(layer.N("lensScale"), 1.375) && layer.S("bloomTint") == "#4080ff" &&
            Near(layer.N("grainResponse"), .375), "Conversão do perfil de lente, brilho e grão.");
    }

    static void PipelinePackage(UnityConversion plan, JsonObject valid)
    {
        var scene = valid.Objects("scenes").Single(s => s.S("name") == "Pipelines");
        JsonObject Mesh(string name) => scene.Objects("entities").Single(e => e.S("name") == name)["mesh"]!.AsObject();
        var standard = Mesh("Standard"); var lit = Mesh("URP-Lit"); var hd = Mesh("HDRP-Lit");
        Check(plan.MaterialOrigins.Values.Distinct().Count() == 6 && !plan.MaterialOrigins.Values.Any(s => s.Contains("desconhecido")),
            "Seis shaders reconhecidos.");
        Check(Mesh("URP-Unlit").B("unlit") && Mesh("HDRP-Unlit").B("unlit") && Mesh("URP-SimpleLit").S("alphaMode") == "blend" &&
            Near(lit.N("alphaCut"), .57) && Near(hd.N("emissionIntensity"), 2.6) && hd.B("normalYUp") &&
            Near(hd.N("normalScale"), .8) && Near(lit.N("occlusionStrength"), .55), "Aplicar os parâmetros dos seis materiais por GUID.");
        var orm = Pixel(valid, hd, "metalRoughMap");
        int x = orm.B > 100 ? 0 : 1;
        var a = Pixel(valid, standard, "metalRoughMap", x);
        var b = Pixel(valid, lit, "metalRoughMap", x);
        var c = Pixel(valid, hd, "metalRoughMap", x);
        Check((a.R, a.G, a.B) == (132, 55, 224) && (b.R, b.G, b.B) == (132, 105, 224) &&
            (c.R, c.G, c.B) == (158, 81, 173), $"Conversão das máscaras. {a} {b} {c}");
        using var view = new DirectView { Visible = false, Size = new(960, 540) };
        foreach (bool warp in new[] { false, true })
        {
            using var gpu = new SceneRenderer(view.Handle, 960, 540, Path.Combine(Root, "Shaders"), warp) { InspectCommands = true };
            gpu.Render(valid, scene, 0);
            using var frame = gpu.Capture();
            // A cena usa o material de céu padrão (fileID 10304).
            // O fundo procedural tem uma chamada própria e não usa textura.
            var objects = gpu.DrawEvents.Where(d => d.SubjectId.Length != 0).ToArray();
            var sky = gpu.DrawEvents.Where(d => d.SubjectId.Length == 0).ToArray();
            Check(scene.S("sky") == "skybox" && gpu.DrawCount == 7 && sky.Length == 1 &&
                sky[0].Stage == "Sobreposição" && sky[0].Texture == 0 && sky[0].Triangles == 2,
                $"Skybox procedural no fundo das seis malhas de Pipelines • {gpu.DrawCount} comandos, {sky.Length} fundos.");
            Check(objects.Length == 6 && objects.Select(d => d.SubjectId).Distinct().Count() == 6 &&
                objects.Count(d => d.Stage == "Transparente") == 3 && objects.All(d => d.Texture > 0),
                "Seis malhas texturizadas e três superfícies transparentes.");
            frame.Save(warp ? "Pipelines-WARP.png" : "Pipelines-GPU.png", ImageFormat.Png);
            Console.WriteLine("Seis materiais do Unity Editor confirmados em " + gpu.Adapter);
        }
        valid["start"] = scene.S("id");
        File.WriteAllText("Pipelines.somnium", valid.ToJsonString());
    }

    static void VolumePackage(JsonObject valid)
    {
        var world = valid.Objects("scenes").Single(s => s.S("name") is "Volume-URP" or "Volume-HDRP");
        string name = world.S("name");
        bool hd = name == "Volume-HDRP";
        var layers = world.Objects("volumes").ToArray();
        Check(layers.Length == 2 && layers[0].B("enabled") && !layers[1].B("enabled") &&
            layers[1].N("bloom") == 0 && layers[1].A("overrides").Count == 1, "Prioridades e parâmetros inativos.");
        // A distorção de lente é opcional nos perfis importados.
        if (layers[0].A("effects").Any(e => e!.ToString() == "LensDistortion")) VerifyLensProfile(layers[0]);
        var effect = ColorVolume.Blend(world, default);
        // Perfis sem as três rodas de cor devem manter a curva neutra.
        if (layers[0].A("effects").Any(e => e!.ToString() == "LiftGammaGain"))
        {
            VerifyActiveWheels(layers[0]);
            Check(effect.GrainSettings.Y == 1 &&
                Near(effect.LiftGrade.X, 1) && Near(effect.LiftGrade.Y, .9) &&
                Near(effect.LiftGrade.Z, .8) && Near(effect.LiftGrade.W, -.1) &&
                Near(effect.GammaGrade.X, .8) && Near(effect.GammaGrade.Y, 1) &&
                Near(effect.GammaGrade.Z, .9) && Near(effect.GammaGrade.W, .05) &&
                Near(effect.GainGrade.X, .9) && Near(effect.GainGrade.Y, .8) &&
                Near(effect.GainGrade.Z, 1) && Near(effect.GainGrade.W, .2), "Mistura de LiftGammaGain a 80%.");
            Console.WriteLine(name + " • LiftGammaGain importado e 12 canais ponderados a 80% OK.");
        }
        else Check(effect.GrainSettings.Y == 0, "Perfil antigo deve preservar a curva neutra.");
        Check(Near(effect.Grade.X, .8 * (hd ? -.27 : .45)) && Near(effect.Grade.Y, .8 * (hd ? -.08 : .16)) &&
            Near(effect.Grade.Z, .8 * (hd ? .14 : -.23)) && Near(effect.Grade.W, .8 * (hd ? -.32 : .23)) &&
            Near(effect.Balance.X, .8 * (hd ? .07 : -.11)) && Near(effect.Film.W, hd ? .4 : .8) &&
            Near(effect.Glare.X, .8 * (hd ? .71 : .83)) && Near(effect.Lens.X, .8 * (hd ? .32 : .35)) &&
            Near(effect.EdgeColor.W, .44 * .2 + .8 * (hd ? .6 : .43)), "Canais do perfil " + name);
        layers[1]["enabled"] = true;
        var blend = ColorVolume.Blend(world, default);
        Check(blend.Grade == effect.Grade && blend.Glare == effect.Glare && blend.Lens.X > .9f,
            "O segundo perfil só substitui a vinheta.");
        layers[1]["enabled"] = false;
        using var view = new DirectView { Visible = false, Size = new(960, 540) };
        foreach (bool warp in new[] { false, true })
        {
            using var gpu = new SceneRenderer(view.Handle, 960, 540, Path.Combine(Root, "Shaders"), warp);
            gpu.Render(valid, world, 0);
            using var frame = gpu.Capture();
            Check(gpu.PostProcessPasses == 4 && gpu.ColorEffects == effect, "Quatro passes com bloom.");
            gpu.ShowEffects = false;
            gpu.Render(valid, world, 0);
            using var raw = gpu.Capture();
            Check(gpu.PostProcessPasses == 1 && frame.GetPixel(15, 15) != raw.GetPixel(15, 15), "Efeito visual ausente.");
            frame.Save(name + (warp ? "-WARP.png" : "-GPU.png"), ImageFormat.Png);
            Console.WriteLine(name + " em " + gpu.Adapter + " • efeito e comparação antes/depois.");
        }
        valid["start"] = world.S("id");
        File.WriteAllText(name + ".somnium", valid.ToJsonString());
    }
}
