// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class UnityShaderGraph
{
    const string Universal = "UnityEditor.Rendering.Universal.ShaderGraph.Universal";
    const string Blit = "UnityEditor.Rendering.Universal.UniversalSampleBufferNode";

    // O passe lê exclusivamente o RGB da câmera. Qualquer estado que dependa
    // dos outros buffers ou de uma composição diferente requer adaptação manual.
    internal JsonObject? Fullscreen(UnityBlock material)
    {
        var targets = ArrayOf(root, "m_ActiveTargets", 12).Select(Resolve).ToArray();
        if (!targets.Any(t => Resolve(t["m_ActiveSubTarget"]).S("m_Type") == Universal + "FullscreenSubTarget"))
            return null;
        if (targets.Length != 1 || targets[0].S("m_Type") != Universal + "Target")
            throw new InvalidDataException("Fullscreen requer um único destino URP.");
        var pipeline = targets[0];
        var settings = ArrayOf(pipeline, "m_Datas", 64).Select(Resolve).SingleOrDefault(s =>
            s.S("m_Type") == "UnityEditor.Rendering.Fullscreen.ShaderGraph.FullscreenData");
        if (settings == null || Integer(settings, "m_fullscreenMode") != 0 || Integer(settings, "m_BlendMode") != 0 ||
            Integer(settings, "m_DepthTestMode") != 0 || settings["m_EnableStencil"]?.GetValue<bool>() != false ||
            settings["m_DepthWrite"]?.GetValue<bool>() != false || settings["m_AllowMaterialOverride"]?.GetValue<bool>() != false ||
            pipeline.B("m_AllowMaterialOverride") || pipeline.B("m_AlphaClip") || material.Ref("m_Parent") != 0)
            throw new InvalidDataException("Fullscreen requer passe opaco sem blend, profundidade, stencil ou substituição de estados.");
        if ((root["m_VertexContext"] != null && ArrayOf(root["m_VertexContext"], "m_Blocks").Count != 0) ||
            (root["m_Keywords"] != null && ArrayOf(root, "m_Keywords").Count != 0) ||
            (root["m_Dropdowns"] != null && ArrayOf(root, "m_Dropdowns").Count != 0))
            throw new InvalidDataException("Fullscreen com vértices ou variantes não suportado.");
        if (outputs.Keys.Any(k => k is not ("SurfaceDescription.BaseColor" or "SurfaceDescription.Alpha")) ||
            !outputs.TryGetValue("SurfaceDescription.BaseColor", out var color) ||
            Kind(Slot(color, 0, false)) != "ColorRGBMaterialSlot" || !inputs.TryGetValue(new(IdOf(color), 0), out var source))
            throw new InvalidDataException("Fullscreen requer uma ligação para Base Color e somente saídas RGB e Alpha.");
        if (outputs.TryGetValue("SurfaceDescription.Alpha", out var alpha) &&
            (connected.ContainsKey(IdOf(alpha)) || Scalar(Slot(alpha, 0, false), "", material) != 1))
            throw new InvalidDataException("Fullscreen requer alfa fixo em 1.");

        var graph = new ScreenGraph(this, material).Build(source);
        _ = MaterialProgram.Generate(graph);
        return graph;
    }

    sealed class ScreenGraph(UnityShaderGraph graph, UnityBlock material)
    {
        readonly record struct Node(string Id, int Column, bool Scalar);
        readonly Dictionary<Port, Node> mapped = [];
        readonly HashSet<Port> active = [];
        readonly JsonArray list = [];
        readonly int[] rows = new int[49];
        const string Dynamic = "DynamicVectorMaterialSlot", Float = "Vector1MaterialSlot", Rgb = "Vector3MaterialSlot";

        internal JsonObject Build(Port source)
        {
            var result = Read(source);
            return new JsonObject { ["output"] = result.Id, ["nodes"] = list };
        }

        // Nem identificadores nem fragmentos de código externos entram no grafo.
        Node Add(string op, Node? a = null, Node? b = null, float? value = null, string? color = null)
        {
            int x = 1 + Math.Max(a?.Column ?? -1, b?.Column ?? -1);
            if (list.Count >= 64 || x >= rows.Length) throw new InvalidDataException("Grafo Fullscreen excede 64 nós ou 49 colunas.");
            if (value is < -10000 or > 10000 || value is float n && !float.IsFinite(n))
                throw new InvalidDataException("Valor Fullscreen fora do intervalo de -10000 a 10000.");
            string id = "pass" + list.Count;
            JsonObject entry = new() { ["id"] = id, ["op"] = op, ["x"] = 30 + x * 200, ["y"] = 30 + rows[x]++ * 125 };
            if (a.HasValue) entry["a"] = a.Value.Id;
            if (b.HasValue) entry["b"] = b.Value.Id;
            if (value.HasValue) entry["value"] = value.Value;
            if (color != null) entry["color"] = color;
            list.Add(entry);
            bool scalar = op is "number" or "time" or "x" or "y" or "z" or "gray" || a?.Scalar == true && b?.Scalar != false;
            return new(id, x, scalar);
        }

        Node NumberNode(float amount) => Add("number", value: amount);

        Node Blend(Node a, Node b, float t)
        {
            // Lerp do Shader Graph extrapola. Mix da Somnium limita o fator.
            return t is >= 0 and <= 1 ? Add("mix", a, b, t)
                : Add("add", a, Add("multiply", Add("subtract", b, a), NumberNode(t)));
        }

        Node Read(Port port)
        {
            if (mapped.TryGetValue(port, out var existing)) return existing;
            if (!active.Add(port)) throw new InvalidDataException("Ciclo no passe Fullscreen.");
            if (active.Count > 32) throw new InvalidDataException("Expressão Fullscreen excede 32 níveis.");
            var result = Convert(port);
            active.Remove(port);
            return mapped[port] = result;
        }

        Node Convert(Port port)
        {
            var node = graph.objects[port.Node];
            string type = Kind(node);
            var slot = Kind(graph.Slot(node, port.Slot, true));
            void Check(int output, string expected, int count)
            {
                if (port.Slot != output || slot != expected || graph.HasOtherInputs(port.Node, 0, count - 1))
                    throw new InvalidDataException("Porta Fullscreen incompatível em " + type + ".");
            }
            JsonObject Socket(int index, string expected)
            {
                var input = graph.Slot(node, index, false);
                return Kind(input) == expected ? input : throw new InvalidDataException("Entrada Fullscreen incompatível em " + type + ".");
            }
            Node Input(int index, string expected = Dynamic)
            {
                Socket(index, expected);
                return graph.inputs.TryGetValue(new(port.Node, index), out var link) ? Read(link)
                    : throw new InvalidDataException("Falta uma ligação Fullscreen em " + type + ".");
            }
            float Factor(int index, string expected)
            {
                var input = Socket(index, expected);
                if (graph.inputs.TryGetValue(new(port.Node, index), out var link))
                {
                    var (source, key) = graph.Direct(link);
                    if (Kind(graph.Slot(graph.objects[link.Node], link.Slot, true)) != Float)
                        throw new InvalidDataException("O fator Fullscreen precisa ser um escalar constante.");
                    return graph.Scalar(source, key, material);
                }
                if (expected == Float) return Number(input["m_Value"]);
                var v = input["m_Value"];
                float f = Number(v?["x"]);
                if (f != Number(v?["y"]) || f != Number(v?["z"]))
                    throw new InvalidDataException("O escalar Fullscreen deve ser igual nos canais RGB em " + type + ".");
                return f;
            }
            Node Operand(int index) => graph.inputs.ContainsKey(new(port.Node, index))
                ? Input(index) : NumberNode(Factor(index, Dynamic));
            Node Divide(Node numerator, float denominator)
            {
                // O divisor da Somnium é protegido contra zero. Aceitar somente
                // valores para os quais essa proteção não muda o resultado.
                if (MathF.Abs(denominator) < .0001f)
                    throw new InvalidDataException("Divisor Fullscreen nulo ou de módulo inferior a 0,0001.");
                return Add("divide", numerator, NumberNode(denominator));
            }

            if (node.S("m_Type") == Blit)
            {
                Check(2, "ColorRGBAMaterialSlot", 1);
                var uv = Socket(0, "ScreenPositionMaterialSlot");
                if (Integer(node, "m_BufferType") != 2 || Integer(uv, "m_ScreenSpaceType") != 0)
                    throw new InvalidDataException("Fullscreen requer BlitSource nas coordenadas padrão da tela.");
                if (graph.inputs.TryGetValue(new(port.Node, 0), out var link))
                {
                    var position = graph.objects[link.Node];
                    if (Kind(position) != "ScreenPositionNode" || Integer(position, "m_ScreenSpaceType") != 0 ||
                        link.Slot != 0 || Kind(graph.Slot(position, 0, true)) != "Vector4MaterialSlot" || graph.connected.ContainsKey(link.Node))
                        throw new InvalidDataException("BlitSource com deslocamento de UV não suportado.");
                }
                return Add("base");
            }
            switch (type)
            {
                case "PropertyNode" or "Vector1Node" or "ColorNode":
                    var (source, key) = graph.Direct(port);
                    if (slot == Float) return NumberNode(graph.Scalar(source, key, material));
                    if (slot is not ("Vector4MaterialSlot" or "ColorRGBAMaterialSlot"))
                        throw new InvalidDataException("Propriedade Fullscreen sem conversão.");
                    var rgb = Color(source, key, material, false);
                    static int Byte(float x) => x is >= 0 and <= 1 ? (int)MathF.Round(x * 255)
                        : throw new InvalidDataException("Cor de parâmetro Fullscreen fora da faixa RGB.");
                    return Add("color", color: $"#{Byte(rgb.X):x2}{Byte(rgb.Y):x2}{Byte(rgb.Z):x2}");
                case "TimeNode":
                    Check(0, Float, 0);
                    return Add("time", value: 1);
                case "UVNode":
                    Check(0, "Vector4MaterialSlot", 0);
                    if (Integer(node, "m_OutputChannel") != 0) throw new InvalidDataException("Fullscreen aceita somente UV0.");
                    return Add("uv");
                case "SplitNode" when port.Slot is >= 1 and <= 3:
                    Check(port.Slot, Float, 1);
                    var vector = Input(0);
                    if (vector.Scalar) throw new InvalidDataException("Split Fullscreen requer um vetor.");
                    return Add("xyz"[port.Slot - 1].ToString(), vector);
                case "LerpNode":
                    Check(3, Dynamic, 3);
                    return Blend(Input(0), Input(1), Factor(2, Dynamic));
                case "SaturationNode":
                    Check(2, Rgb, 2);
                    var tint = Input(0, Rgb);
                    return Blend(Add("gray", tint), tint, Factor(1, Float));
                case "ContrastNode":
                    Check(2, Rgb, 2);
                    var image = Input(0, Rgb);
                    var mid = NumberNode(MathF.Pow(.5f, 2.2f));
                    return Add("add", Add("multiply", Add("subtract", image, mid), NumberNode(Factor(1, Float))), mid);
                case "SmoothstepNode":
                    Check(3, Dynamic, 3);
                    float start = Factor(0, Dynamic), end = Factor(1, Dynamic);
                    if (start >= end || start < -10000 || end > 10000)
                        throw new InvalidDataException("Smoothstep Fullscreen requer limites crescentes entre -10000 e 10000.");
                    var t = Operand(2);
                    if (start != 0) t = Add("subtract", t, NumberNode(start));
                    if (end - start != 1) t = Divide(t, end - start);
                    return Add("smooth", t);
                case "ClampNode":
                    Check(3, Dynamic, 3);
                    float lower = Factor(1, Dynamic), upper = Factor(2, Dynamic);
                    if (lower > upper) throw new InvalidDataException("Limites invertidos em Clamp Fullscreen.");
                    return Add("min", Add("max", Operand(0), NumberNode(lower)), NumberNode(upper));
                case "DivideNode":
                    Check(2, Dynamic, 2);
                    return Divide(Operand(0), Factor(1, Dynamic));
                case "MinimumNode" or "MaximumNode" or "StepNode" or "AddNode" or "SubtractNode":
                    Check(2, Dynamic, 2);
                    string op = type switch
                    {
                        "MinimumNode" => "min", "MaximumNode" => "max", "StepNode" => "step",
                        "AddNode" => "add", _ => "subtract"
                    };
                    return Add(op, Operand(0), Operand(1));
                case "MultiplyNode":
                    const string socket = "DynamicValueMaterialSlot";
                    Check(2, socket, 2);
                    return Add("multiply", Input(0, socket), Input(1, socket));
                case "NegateNode" or "AbsoluteNode":
                    Check(1, Dynamic, 1);
                    var operand = Operand(0);
                    return type == "NegateNode" ? Add("subtract", NumberNode(0), operand) : Add("abs", operand);
                case "OneMinusNode" or "SaturateNode" or "FractionNode" or "SineNode":
                    Check(1, Dynamic, 1);
                    var arg = Input(0);
                    // Sine da Somnium remapeia o resultado para [0,1].
                    if (type == "SineNode") return Add("subtract", Add("multiply", Add("sine", arg, value: 1), NumberNode(2)), NumberNode(1));
                    return Add(type == "OneMinusNode" ? "invert" : type == "SaturateNode" ? "clamp" : "fraction", arg);
                default: throw new InvalidDataException("Nó ou porta Fullscreen sem conversão. " + type + ".");
            }
        }
    }
}
