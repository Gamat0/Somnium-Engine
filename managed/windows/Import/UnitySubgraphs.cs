// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class UnityShaderGraph
{
    // Dois nós que chamam o mesmo arquivo podem ler imagens diferentes. A origem
    // guarda o caminho da instância para associar alfa, cor, UV e máscaras.
    readonly record struct Texel(Expression Scope, string Node, int Slot)
    {
        public string Key => Scope.Identity(Node);
        public Image Texture() => Scope.Texture(new(Node, 0));
    }

    sealed partial class Expression
    {
        readonly record struct Link(Expression Scope, JsonObject Slot, Port? Source);
        readonly Expression? caller;
        readonly string callNode = "";
        readonly Dictionary<Guid, int> arguments = [];
        readonly Dictionary<string, Expression> children = [];
        readonly HashSet<Port> forwarding = [];
        UnityShaderGraph Graph => graph;

        Expression(UnityShaderGraph child, UnityBlock material, Expression parent, JsonObject node) : this(child, material)
        {
            caller = parent;
            callNode = IdOf(node);
            budget = parent.budget;
            int depth = 0;
            for (var frame = parent; frame != null; frame = frame.caller)
            {
                if (frame.Graph == child) throw new InvalidDataException("Ciclo entre arquivos de subgrafo.");
                if (++depth > 6) throw new InvalidDataException("Mais de seis níveis de subgrafos.");
            }
            // Os índices das duas listas correspondem entre si. A ordem de
            // m_Properties e o nome de exibição podem mudar de um arquivo a outro.
            var guids = ArrayOf(node, "m_PropertyGuids", 128);
            var ids = ArrayOf(node, "m_PropertyIds", 128);
            if (ids.Count != guids.Count) throw new InvalidDataException("Listas de parâmetros do subgrafo inconsistentes.");
            HashSet<int> mapped = [];
            for (int i = 0; i < guids.Count; i++)
            {
                if (ids[i] is not JsonValue raw || !raw.TryGetValue<int>(out int id) ||
                    !Guid.TryParseExact(guids[i]?.GetValue<string>(), "D", out var key) || key == Guid.Empty ||
                    !arguments.TryAdd(key, id) || !mapped.Add(id))
                    throw new InvalidDataException("GUID ou porta de parâmetro inválido ou duplicado no subgrafo.");
            }
            if (child.properties.Count > 128) throw new InvalidDataException("Mais de 128 propriedades no subgrafo.");
            var names = new HashSet<Guid>();
            var available = new HashSet<int>();
            foreach (string id in child.properties)
            {
                var property = child.objects[id];
                if (!property.B("m_GeneratePropertyBlock", true)) continue;
                if (!Guid.TryParseExact(property["m_Guid"]?["m_GuidSerialized"]?.GetValue<string>(), "D", out var key) ||
                    key == Guid.Empty || !names.Add(key))
                    throw new InvalidDataException("Propriedade do subgrafo com GUID ausente ou repetido.");
                if (arguments.TryGetValue(key, out int pin)) available.Add(pin);
            }
            if (parent.Graph.connected.TryGetValue(callNode, out var wired) && !wired.IsSubsetOf(available))
                throw new InvalidDataException("Ligação de entrada desconhecida no subgrafo.");
        }

        internal string Identity(string node) => (caller?.Identity(callNode) ?? "") + node.Length + ":" + node;

        Expression Child(JsonObject node)
        {
            string id = IdOf(node);
            if (children.TryGetValue(id, out var known)) return known;
            string raw = node.S("m_SerializedSubGraph");
            if (raw.Length is 0 or > 4096) throw new InvalidDataException("Referência de subgrafo ausente ou extensa.");
            string? guid;
            try { guid = JsonNode.Parse(raw)?["subGraph"]?["guid"]?.GetValue<string>(); }
            catch (Exception e) when (e is JsonException or InvalidOperationException)
            { throw new InvalidDataException("Referência de subgrafo inválida.", e); }
            if (!Guid.TryParseExact(guid, "N", out var key) || key == Guid.Empty)
                throw new InvalidDataException("GUID do subgrafo ausente ou inválido.");
            var source = graph.resolveSubgraph?.Invoke(key.ToString("N")) ??
                throw new InvalidDataException("Inclua o .shadersubgraph e seu arquivo .meta.");
            return children[id] = new Expression(source, mat, this, node);
        }

        static int VectorWidth(JsonObject slot) => Kind(slot) switch
        {
            "Vector1MaterialSlot" => 1,
            "Vector2MaterialSlot" => 2,
            "Vector3MaterialSlot" or "ColorRGBMaterialSlot" => 3,
            "Vector4MaterialSlot" or "ColorRGBAMaterialSlot" => 4,
            _ => 0
        };

        Link Input(JsonObject node, int index)
        {
            var slot = graph.Slot(node, index, false);
            return new(this, slot, graph.inputs.TryGetValue(new(IdOf(node), index), out var source) ? source : null);
        }

        // Entrada na instância pela saída solicitada, retorno pela propriedade
        // local. Só um ramo alcançável a partir do fragmento é percorrido.
        Link? Connection(Port port)
        {
            var node = graph.objects[port.Node];
            string type = Kind(node);
            if (type == "SubGraphNode")
            {
                var outer = graph.Slot(node, port.Slot, true);
                var instance = Child(node);
                var sub = instance.Graph;
                var end = sub.Resolve(sub.root["m_OutputNode"]);
                if (!sub.nodes.Contains(IdOf(end)) || Kind(end) != "SubGraphOutputNode")
                    throw new InvalidDataException("Saída do subgrafo ausente ou incompatível.");
                var link = instance.Input(end, port.Slot);
                if (Kind(link.Slot) != Kind(outer) && !(Kind(link.Slot) == "Texture2DInputMaterialSlot" && Kind(outer) == "Texture2DMaterialSlot"))
                    throw new InvalidDataException("O tipo de saída do subgrafo mudou.");
                return link;
            }
            if (type != "PropertyNode" || caller == null) return null;
            var (property, _) = graph.Direct(port, local: true);
            if (!property.B("m_GeneratePropertyBlock", true)) return null;
            if (!Guid.TryParseExact(property["m_Guid"]?["m_GuidSerialized"]?.GetValue<string>(), "D", out var guid) ||
                !arguments.TryGetValue(guid, out int input))
                throw new InvalidDataException("Parâmetro de subgrafo sem GUID ou sem porta correspondente.");
            var argument = caller.Input(caller.Graph.objects[callNode], input);
            string expected = Kind(property) switch
            {
                "Internal.Vector1ShaderProperty" => "Vector1MaterialSlot",
                "Internal.Vector2ShaderProperty" => "Vector2MaterialSlot",
                "Internal.Vector3ShaderProperty" => "Vector3MaterialSlot",
                "Internal.Vector4ShaderProperty" => "Vector4MaterialSlot",
                "Internal.ColorShaderProperty" => "ColorRGBAMaterialSlot",
                "Internal.Texture2DShaderProperty" => "Texture2DInputMaterialSlot",
                _ => throw new InvalidDataException("Parâmetro incompatível no subgrafo. " + Kind(property))
            };
            if (Kind(argument.Slot) != expected)
                throw new InvalidDataException("O tipo da entrada do subgrafo mudou.");
            return argument;
        }

        T Follow<T>(Port port, Link link, Func<Expression, Port, T> evaluate)
        {
            if (link.Source is not Port source) throw new InvalidDataException("Porta de subgrafo sem ligação.");
            if (!forwarding.Add(port)) throw new InvalidDataException("Ciclo nas portas do subgrafo.");
            try { return evaluate(link.Scope, source); }
            finally { forwarding.Remove(port); }
        }

        Factor Literal(JsonObject slot, int width)
        {
            if (slot.S("m_CustomBinding") != "") throw new InvalidDataException("A porta do subgrafo requer dados externos.");
            if (width == 1) return ScalarValue(Number(slot["m_Value"]));
            if (Kind(slot) is "ColorRGBAMaterialSlot" or "ColorRGBMaterialSlot")
                return Numeric(new(Color(slot, "", mat, true), width == 4 ? Number(slot["m_Value"]?["w"]) : 0), width);
            return PropertyVector(slot, "", mat, width);
        }

        Factor Swizzle(Port port)
        {
            var node = graph.objects[port.Node];
            string axes = node.S("convertedMask");
            if (axes.Length is < 1 or > 4 || axes.Any(c => !"xyzw".Contains(c)))
                throw new InvalidDataException("Máscara de Swizzle ausente ou incompatível.");
            Output(port, 1, "Vector" + axes.Length, 0, 0);
            Socket(port, 0, false, "DynamicVector");
            if (!Source(port, 0, out var source)) throw new InvalidDataException("Swizzle requer uma entrada.");
            var arg = Read(source);
            var v = Vector4.Zero;
            for (int i = 0; i < axes.Length; i++)
            {
                int index = "xyzw".IndexOf(axes[i]);
                if (index >= arg.Width) throw new InvalidDataException("Canal de Swizzle ausente.");
                v[i] = arg.Value[index];
            }
            if (arg.Sample is not Texel sample) return Numeric(v, axes.Length);
            if (sample.Slot == 0 && axes.Length == 1) sample = sample with { Slot = 4 + "xyzw".IndexOf(axes[0]) };
            else if (axes is not ("xyz" or "xyzw")) throw new InvalidDataException("Swizzle não representa canais originais da imagem.");
            return Numeric(v, axes.Length, sample);
        }

        Factor Normalize(Port port)
        {
            Output(port, 1, "DynamicVector", 0, 0);
            Socket(port, 0, false, "DynamicVector");
            if (!Source(port, 0, out var source)) throw new InvalidDataException("Normalize requer uma entrada.");
            var arg = Read(source);
            float size = arg.Value.Length();
            if (arg.Sample != null || arg.Width < 2 || size <= 0 || !float.IsFinite(size))
                throw new InvalidDataException("Normalize requer um vetor constante de comprimento finito e não nulo.");
            return Numeric(arg.Value / size, arg.Width);
        }
    }
}
