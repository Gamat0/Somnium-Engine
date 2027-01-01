// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class UnityShaderGraph
{
    // Um fator pode representar um valor constante ou um valor multiplicado
    // por uma única amostra. A textura nunca é avaliada como cor constante.
    readonly record struct Factor(Vector4 Value, int Width, Texel? Sample = null)
    {
        public Vector3 Rgb => new(Value.X, Value.Y, Value.Z);
    }

    readonly record struct Mapping(Vector2 Scale, Vector2 Offset)
    {
        public static Mapping Identity => new(Vector2.One, Vector2.Zero);
        public Mapping Then(Vector2 scale, Vector2 offset)
        {
            var combined = new Mapping(Scale * scale, Offset * scale + offset);
            if (!float.IsFinite(combined.Scale.X) || !float.IsFinite(combined.Scale.Y) ||
                !float.IsFinite(combined.Offset.X) || !float.IsFinite(combined.Offset.Y))
                throw new InvalidDataException("Transformação UV não finita.");
            return combined;
        }
    }

    readonly record struct Image(string Guid, Mapping Uv);

    // Uma instância por bloco de fragmento. O orçamento inclui as entradas
    // repetidas, mesmo quando os ramos conduzem à mesma propriedade.
    sealed partial class Expression(UnityShaderGraph graph, UnityBlock mat)
    {
        readonly HashSet<string> active = [];
        sealed class Budget { internal int Visits; }
        readonly Budget budget = new();

        void Visit()
        {
            if (++budget.Visits > 64) throw new InvalidDataException("Expressão excede 64 visitas.");
        }

        void Enter(Port port, string operation)
        {
            if (!active.Add(port.Node)) throw new InvalidDataException("Ciclo em " + operation + ".");
            if (active.Count > 8) throw new InvalidDataException("Mais de oito níveis de operações.");
        }

        bool Source(Port port, int input, out Port source) => graph.inputs.TryGetValue(new(port.Node, input), out source);

        JsonObject Socket(Port port, int index, bool output, string kind)
        {
            var slot = graph.Slot(graph.objects[port.Node], index, output);
            return Kind(slot) == kind + "MaterialSlot" ? slot :
                throw new InvalidDataException($"Porta {index} incompatível em {Kind(graph.objects[port.Node])}.");
        }

        void Output(Port port, int index, string kind, int first, int last)
        {
            if (port.Slot != index || graph.HasOtherInputs(port.Node, first, last))
                throw new InvalidDataException("Ligação incompatível em " + Kind(graph.objects[port.Node]) + ".");
            Socket(port, index, true, kind);
        }

        static Factor Numeric(Vector4 v, int width, Texel? sample = null)
        {
            for (int i = 0; i < width; i++)
                if (!float.IsFinite(v[i])) throw new InvalidDataException("Resultado não finito na expressão.");
            if (width == 1) v = new(v.X);
            else for (int i = width; i < 4; i++) v[i] = 0;
            return new(v, width, sample);
        }

        static Factor ScalarValue(float value) => Numeric(new(value), 1);

        static Factor PropertyVector(JsonObject value, string key, UnityBlock mat, int width)
        {
            Vector4 v = default;
            for (int i = 0; i < width; i++)
            {
                string axis = "xyzw"[i].ToString();
                v[i] = key != "" && mat[key] != ""
                    ? mat.Read(key, "rgba"[i].ToString(), mat.Read(key, axis, float.NaN))
                    : Number(value["m_Value"]?[axis]);
            }
            return Numeric(v, width);
        }

        Factor DirectValue(Port port)
        {
            var (value, key) = graph.Direct(port);
            switch (Kind(value))
            {
                case "ColorNode":
                case "Internal.ColorShaderProperty":
                    var data = Kind(value) == "ColorNode" ? value["m_Color"]?["color"] : value["m_Value"];
                    float alpha = key != "" && mat[key] != "" ? mat.Read(key, "a", 1) :
                        data?["a"] is JsonNode channel ? Number(channel) : 1;
                    return Numeric(new(Color(value, key, mat, true), alpha), 4);
                case "Vector1Node":
                case "Internal.Vector1ShaderProperty":
                    return ScalarValue(graph.Scalar(value, key, mat));
                case "Internal.Vector2ShaderProperty": return PropertyVector(value, key, mat, 2);
                case "Internal.Vector3ShaderProperty": return PropertyVector(value, key, mat, 3);
                case "Internal.Vector4ShaderProperty": return PropertyVector(value, key, mat, 4);
                default: throw new InvalidDataException(Kind(value) + " sem conversão numérica.");
            }
        }

        Factor Construct(Port port, int width, bool combine)
        {
            int first = combine ? 0 : 1;
            Output(port, combine ? 8 - width : 0, "Vector" + width, first, combine ? 3 : width);
            Vector4 value = default;
            Texel? texture = null;
            for (int i = 0; i < width; i++)
            {
                int index = first + i;
                var input = Socket(port, index, false, "Vector1");
                var channel = Source(port, index, out var source) ? Read(source) : ScalarValue(Number(input["m_Value"]));
                if (channel.Width != 1) throw new InvalidDataException("A composição vetorial exige escalares.");
                // Split seguido de Combine preserva uma única amostra apenas
                // quando todos os canais originais voltam à mesma posição.
                if (channel.Sample is Texel sampled)
                {
                    if (sampled.Slot != i + 4 || (i > 0 && texture?.Key != sampled.Key))
                        throw new InvalidDataException("Canais de textura incompatíveis na composição vetorial.");
                    texture ??= sampled with { Slot = 0 };
                }
                else if (texture != null)
                    throw new InvalidDataException("A composição vetorial mistura textura e constante.");
                value[i] = channel.Value.X;
            }
            return Numeric(value, width, texture);
        }

        Factor Split(Port port)
        {
            Output(port, port.Slot, "Vector1", 0, 0);
            Socket(port, 0, false, "DynamicVector");
            if (port.Slot is < 1 or > 4 || !Source(port, 0, out var source))
                throw new InvalidDataException("Split requer uma entrada e saída R, G, B ou A.");
            var input = Read(source);
            if (port.Slot > input.Width) throw new InvalidDataException("Canal de Split ausente na entrada.");
            var value = input.Value[port.Slot - 1];
            if (input.Sample is not Texel sample) return ScalarValue(value);
            if (sample.Slot == 0) return Numeric(new(value), 1, sample with { Slot = port.Slot + 3 });
            throw new InvalidDataException("Split requer a saída RGBA da textura.");
        }

        static float Smoothstep(float edge1, float edge2, float input)
        {
            if (edge1 >= edge2) throw new InvalidDataException("Smoothstep exige limites crescentes.");
            float t = Math.Clamp((input - edge1) / (edge2 - edge1), 0f, 1f);
            return t * t * (3 - 2 * t);
        }

        static float Apply(string op, float x, float y, float z) => op switch
        {
            "Multiply" => x * y,
            "Divide" => y != 0 ? x / y : throw new InvalidDataException("Divisão por zero em Divide."),
            "Add" => x + y,
            "Subtract" => x - y,
            "Minimum" => Math.Min(x, y),
            "Maximum" => Math.Max(x, y),
            "Step" => y >= x ? 1 : 0,
            "Smoothstep" => Smoothstep(x, y, z),
            "Power" => x < 0 || (x == 0 && y <= 0)
                ? throw new InvalidDataException("Base ou expoente inválido em Power.") : MathF.Pow(x, y),
            "Fraction" => x - MathF.Floor(x),
            "Lerp" => x + (y - x) * z,
            "Clamp" => y <= z ? Math.Clamp(x, y, z) : throw new InvalidDataException("Limites invertidos em Clamp."),
            "OneMinus" => 1 - x,
            "Saturate" => Math.Clamp(x, 0, 1),
            "Absolute" => Math.Abs(x),
            "Negate" => -x,
            "Redirect" => x,
            _ => throw new InvalidDataException(op + " sem operação numérica.")
        };

        Factor Operation(Port port, string op, int arity)
        {
            string type = op == "Multiply" ? "DynamicValue" : "DynamicVector";
            Output(port, arity, op is "DotProduct" or "Length" ? "Vector1" : type, 0, arity - 1);
            // Em Remap só In é dinâmico. Os dois intervalos têm largura fixa.
            var args = new Factor[op == "Remap" ? 1 : arity];
            int width = 1;
            Texel? sample = null;
            for (int i = 0; i < args.Length; i++)
            {
                if (!Source(port, i, out var source)) continue;
                var arg = args[i] = Read(source);
                // As portas dinâmicas truncam no menor vetor conectado.
                // Escalares se repetem em cada componente do vetor.
                if (arg.Width > 1) width = width == 1 ? arg.Width : Math.Min(width, arg.Width);
                if (arg.Sample == null) continue;
                if (sample != null) throw new InvalidDataException("Operação com duas amostras de textura.");
                if (op is not ("Multiply" or "Redirect") && !(op == "Divide" && i == 0))
                    throw new InvalidDataException("Amostra de textura incompatível com " + op + ".");
                sample = arg.Sample;
            }
            if (args.All(v => v.Width == 0) && op is "Multiply" or "Redirect")
                throw new InvalidDataException(op + " sem entrada de tipo conhecido.");
            for (int i = 0; i < args.Length; i++)
            {
                var raw = Socket(port, i, false, type)["m_Value"];
                if (args[i].Width != 0) continue;
                // Em Multiply, o vetor literal ocupa a linha zero da matriz serializada.
                Vector4 literal = default;
                for (int k = 0; k < width; k++)
                {
                    var item = raw?[op == "Multiply" ? "e0" + k : "xyzw"[k].ToString()];
                    literal[k] = k == 3 && item == null ? 0 : Number(item);
                }
                args[i] = Numeric(literal, width);
            }
            if (op is "Length" or "DotProduct")
            {
                // Um escalar é replicado em Value, mas conta uma única vez se width == 1.
                var a = args[0].Value;
                var b = op == "Length" ? a : args[1].Value;
                float sum = 0;
                for (int i = 0; i < width; i++) sum += a[i] * b[i];
                return ScalarValue(op == "Length" ? MathF.Sqrt(sum) : sum);
            }
            if (op == "Remap")
            {
                var from = Pair(port, 1, op);
                var to = Pair(port, 2, op);
                if (from.X == from.Y) throw new InvalidDataException("Intervalo de entrada nulo em Remap.");
                return Numeric(new Vector4(to.X) + (args[0].Value - new Vector4(from.X)) *
                    (to.Y - to.X) / (from.Y - from.X), width);
            }
            Vector4 v = default;
            for (int i = 0; i < width; i++)
                v[i] = Apply(op, args[0].Value[i], arity > 1 ? args[1].Value[i] : 0, arity > 2 ? args[2].Value[i] : 0);
            return Numeric(v, width, sample);
        }

        internal Factor Read(Port port)
        {
            Visit();
            var node = graph.objects[port.Node];
            string kind = Kind(node);
            if (Connection(port) is Link link)
            {
                int width = VectorWidth(link.Slot);
                if (width == 0) throw new InvalidDataException("Porta de subgrafo sem valor numérico.");
                if (link.Source == null) return Literal(link.Slot, width);
                var input = Follow(port, link, static (scope, origin) => scope.Read(origin));
                if (input.Width != 1 && input.Width < width)
                    throw new InvalidDataException("Faltam canais na entrada do subgrafo.");
                if (input.Sample is Texel sample && input.Width > 1 && width == 1)
                    return Numeric(new(input.Value.X), 1, sample with { Slot = 4 });
                return Numeric(input.Value, width, input.Sample);
            }
            if (kind == "SampleTexture2DNode")
            {
                if (port.Slot is not (0 or >= 4 and <= 7)) throw new InvalidDataException("Canal da textura incompatível.");
                Socket(port, port.Slot, true, port.Slot == 0 ? "Vector4" : "Vector1");
                return new(Vector4.One, port.Slot == 0 ? 4 : 1, new Texel(this, port.Node, port.Slot));
            }
            if (kind is "ColorNode" or "PropertyNode" || kind == "Vector1Node" && ArrayOf(node, "m_Slots").Count == 1)
                return DirectValue(port);
            string op = kind.EndsWith("Node", StringComparison.Ordinal) ? kind[..^4] : kind;
            Enter(port, op);
            var result = kind switch
            {
                "Vector1Node" or "Vector2Node" or "Vector3Node" or "Vector4Node" => Construct(port, kind[6] - '0', false),
                "CombineNode" when port.Slot is 4 or 5 or 6 => Construct(port, 8 - port.Slot, true),
                "SplitNode" => Split(port),
                "SwizzleNode" => Swizzle(port),
                "NormalizeNode" => Normalize(port),
                "RedirectNodeData" => Operation(port, "Redirect", 1),
                "FractionNode" or "LengthNode" or "OneMinusNode" or "SaturateNode" or "AbsoluteNode" or "NegateNode" => Operation(port, op, 1),
                "StepNode" or "PowerNode" or "DotProductNode" => Operation(port, op, 2),
                "MultiplyNode" or "DivideNode" or "AddNode" or "SubtractNode" or "MinimumNode" or "MaximumNode" => Operation(port, op, 2),
                "SmoothstepNode" or "RemapNode" or "LerpNode" or "ClampNode" => Operation(port, op, 3),
                _ => throw new InvalidDataException(kind + " sem conversão numérica.")
            };
            active.Remove(port.Node);
            return result;
        }

        Vector2 Pair(Port port, int index, string operation = "Tiling And Offset")
        {
            var slot = Socket(port, index, false, "Vector2");
            if (!Source(port, index, out var source)) return new(Number(slot["m_Value"]?["x"]), Number(slot["m_Value"]?["y"]));
            var value = Read(source);
            if (value.Sample != null) throw new InvalidDataException("Amostra de textura incompatível com " + operation + ".");
            return new(value.Value.X, value.Value.Y);
        }

        Mapping Uv(Port node, int index)
        {
            var slot = Socket(node, index, false, "UV");
            if (!Source(node, index, out var port))
                return slot.N("m_Channel") == 0 ? Mapping.Identity : throw new InvalidDataException("Somente UV0 é aceito.");
            return Coordinates(port);
        }

        Mapping Coordinates(Port port)
        {
            Visit();
            if (Connection(port) is Link link)
            {
                if (link.Source == null || VectorWidth(link.Slot) < 2)
                    throw new InvalidDataException("O subgrafo de UV requer uma entrada ligada a UV0.");
                return Follow(port, link, static (scope, origin) => scope.Coordinates(origin));
            }
            var input = graph.objects[port.Node];
            if (Kind(input) == "UVNode")
            {
                Output(port, 0, "Vector4", 0, -1);
                return input.N("m_OutputChannel") == 0 ? Mapping.Identity : throw new InvalidDataException("Somente UV0 é aceito.");
            }
            if (Kind(input) != "TilingAndOffsetNode") throw new InvalidDataException("Esperava UV0 ou Tiling And Offset.");
            Enter(port, "Tiling And Offset");
            Output(port, 3, "Vector2", 0, 2);
            var combined = Uv(port, 0).Then(Pair(port, 1), Pair(port, 2));
            active.Remove(port.Node);
            return combined;
        }

        internal (Image Texture, float Scale) Normal(Port source)
        {
            Visit();
            if (Connection(source) is Link link)
            {
                if (link.Source == null || VectorWidth(link.Slot) < 3)
                    throw new InvalidDataException("O subgrafo de normal requer uma amostra tangente ligada.");
                return Follow(source, link, static (scope, origin) => scope.Normal(origin));
            }
            var node = graph.objects[source.Node];
            if (Kind(node) == "RedirectNodeData")
            {
                Enter(source, "Redirect");
                Output(source, 1, "DynamicVector", 0, 0);
                Socket(source, 0, false, "DynamicVector");
                if (!Source(source, 0, out var input)) throw new InvalidDataException("Desvio de normal sem entrada.");
                var redirected = Normal(input);
                active.Remove(source.Node);
                return redirected;
            }
            if (Kind(node) == "SampleTexture2DNode") return (Texture(source, true), 1);
            if (Kind(node) != "NormalStrengthNode")
                throw new InvalidDataException("Esperava uma textura normal tangente ou Normal Strength.");
            Enter(source, "Normal Strength");
            Output(source, 2, "Vector3", 0, 1);
            Socket(source, 0, false, "Vector3");
            var strength = Socket(source, 1, false, "Vector1");
            if (!Source(source, 0, out var sample))
                throw new InvalidDataException("Normal Strength sem textura de entrada.");
            var factor = Source(source, 1, out var number) ? Read(number) : ScalarValue(Number(strength["m_Value"]));
            if (factor.Sample != null || factor.Width != 1 || factor.Value.X < 0)
                throw new InvalidDataException("Normal Strength requer uma intensidade escalar não negativa.");
            var map = Normal(sample);
            if (map.Scale != 1) throw new InvalidDataException("Normal Strength em cascata sem conversão.");
            active.Remove(source.Node);
            return (map.Texture, factor.Value.X);
        }

        (JsonNode? Texture, string Key, bool Tiled) TextureInput(Port source)
        {
            Visit();
            if (Connection(source) is Link link)
            {
                if (Kind(link.Slot) is not ("Texture2DInputMaterialSlot" or "Texture2DMaterialSlot"))
                    throw new InvalidDataException("Esperava Texture2D na entrada do subgrafo.");
                return link.Source != null
                    ? Follow(source, link, static (scope, origin) => scope.TextureInput(origin))
                    : (link.Slot["m_Texture"], "", false);
            }
            var (property, key) = graph.Direct(source);
            if (Kind(property) != "Internal.Texture2DShaderProperty")
                throw new InvalidDataException("A entrada da amostra exige uma propriedade Texture2D.");
            return (property["m_Value"], key, property.B("useTilingAndOffset"));
        }

        internal Image Texture(Port source, bool normal = false)
        {
            var node = graph.objects[source.Node];
            if (source.Slot != 0 || Kind(node) != "SampleTexture2DNode" ||
                node.N("m_MipSamplingMode") != 0 || graph.HasOtherInputs(source.Node, 1, 2))
                throw new InvalidDataException("A textura requer Sample Texture 2D com saída RGBA, UV0 e amostrador padrão.");
            Socket(source, 0, true, "Vector4");
            if (normal ? node.N("m_TextureType") != 1 || node.N("m_NormalMapSpace") != 0 : node.N("m_TextureType") != 0)
                throw new InvalidDataException(normal ? "A normal requer uma amostra em espaço tangente." : "A cor requer uma amostra comum.");
            var uv = Uv(source, 2);
            var texture = Socket(source, 1, false, "Texture2DInput");
            string guid = "";
            JsonNode? value = texture["m_Texture"];
            if (Source(source, 1, out var connection))
            {
                var (textureValue, key, tiled) = TextureInput(connection);
                value = textureValue;
                if (key != "")
                {
                    guid = mat.GuidOf(key + ".m_Texture");
                    if (tiled)
                    {
                        Vector2 ReadPair(string suffix, float fallback) => new(
                            mat.Read(key + suffix, "x", fallback), mat.Read(key + suffix, "y", fallback));
                        uv = uv.Then(ReadPair(".m_Scale", 1), ReadPair(".m_Offset", 0));
                    }
                }
            }
            if (guid == "")
            {
                var serialized = value.S("m_SerializedTexture");
                guid = value.S("m_Guid");
                if (guid == "" && serialized != "") guid = JsonNode.Parse(serialized)?["texture"].S("guid") ?? "";
            }
            if (!Guid.TryParseExact(guid, "N", out _)) throw new InvalidDataException("Textura sem GUID de imagem.");
            return new(guid, uv);
        }
    }
}
