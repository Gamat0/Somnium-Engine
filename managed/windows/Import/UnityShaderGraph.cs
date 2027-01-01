// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    internal sealed partial class UnityConversion
    {
        readonly Dictionary<UnityDocument, UnityShaderGraph> graphSources = new(ReferenceEqualityComparer.Instance);
        readonly HashSet<string> usedGraphs = [];

        UnityShaderGraph GraphSource(UnityDocument graph)
        {
            if (!graphSources.TryGetValue(graph, out var source))
                graphSources[graph] = source = new UnityShaderGraph(graph.GraphText!, ResolveSubgraph);
            return source;
        }

        UnityShaderGraph ResolveSubgraph(string guid)
        {
            if (!sources.TryGetValue(guid, out var doc) || doc.Extension != ".shadersubgraph")
                throw new InvalidDataException("Inclua o .shadersubgraph de GUID " + guid + " com seu .meta.");
            usedGraphs.Add(guid);
            return GraphSource(doc);
        }

        bool ReadGraph(JsonObject result, UnityDocument graph, UnityBlock material)
        {
            if (graph.Guid != "") usedGraphs.Add(graph.Guid);
            var title = result.S("name");
            void Warn(string reason) => Note(title + " · Shader Graph · " + reason);
            UnityShaderGraph.Surface surface;
            try
            {
                var shader = GraphSource(graph);
                if (shader.Fullscreen(material) is JsonObject screen)
                {
                    result["graph"] = screen;
                    result["color"] = "#ffffff";
                    result["unlit"] = true;
                    Warn("Grafo Fullscreen editável. Selecione este material em Passes de tela da câmera.");
                    return true;
                }
                surface = shader.Project(material, Warn);
            }
            catch (InvalidDataException e) { Warn("Material omitido. " + e.Message); return false; }
            catch (Exception e) when (e is JsonException or ArgumentException or InvalidOperationException or InvalidCastException or FormatException)
            {
                Warn("Material omitido. Estrutura JSON incompatível ou inválida."); return false;
            }
            var image = surface.Material.GuidOf("_BaseMap.m_Texture");
            if (image != "" && (!sources.TryGetValue(image, out var texture) || texture.Resource?.Kind != "image"))
            {
                Warn("Material omitido. Inclua a imagem do mapa base e seu .meta."); return false;
            }
            var glow = surface.Material.GuidOf("_EmissionMap.m_Texture");
            if (glow != "" && (!sources.TryGetValue(glow, out var emission) || emission.Resource?.Kind != "image"))
            {
                Warn("Emission omitido. Inclua a imagem da emissão e seu .meta.");
                surface.Material.Fields.Remove("_EmissionMap.m_Texture");
                surface.Material.Fields.Remove("_EmissionColor");
            }
            var normal = surface.Material.GuidOf("_BumpMap.m_Texture");
            if (normal != "" && (!sources.TryGetValue(normal, out var bump) || bump.Resource?.Kind != "image"))
            {
                Warn("NormalTS omitido. Inclua a textura da normal e seu .meta.");
                surface.Material.Fields.Remove("_BumpMap.m_Texture");
                surface.Material.Fields.Remove("_BumpScale");
            }
            ConvertSurface(result, surface.Material, surface.Model, surface.SampleAlpha);
            result["occlusion"] = surface.Occlusion;
            if (surface.Masks.Count != 0) ApplyGraphMasks(result, surface, Warn);
            return true;
        }

        void ApplyGraphMasks(JsonObject result, UnityShaderGraph.Surface surface, Action<string> warn)
        {
            (string Id, MaskInput Input, Range01 Gain) Mask(string field)
            {
                if (!surface.Masks.TryGetValue(field, out var mask)) return ("", default, default);
                string id = MediaId(mask.Guid, "image");
                if (id == "")
                {
                    warn(field + " omitido. Inclua a imagem da máscara e seu .meta.");
                    return ("", default, default);
                }
                // WIC oferece BGRA. A transparência nunca recebe a curva sRGB.
                int offset = mask.Channel switch { 4 => 2, 5 => 1, 6 => 0, 7 => 3, _ => throw new InvalidDataException() };
                bool srgb = offset != 3 && !sources[mask.Guid].LinearTexture;
                return (id, new(offset, srgb), new(0, mask.Factor));
            }
            var metal = Mask("Metallic"); var smooth = Mask("Smoothness"); var ao = Mask("Occlusion");
            if (metal.Id == "" && smooth.Id == "" && ao.Id == "") return;
            var orm = Bake(new("", metal.Id, smooth.Id, ao.Id, default,
                metal.Gain, smooth.Gain, ao.Gain, metal.Input, smooth.Input, ao.Input), result.S("name"));
            if (metal.Id != "" || smooth.Id != "") result["metalRoughMap"] = orm;
            if (metal.Id != "") result["metalness"] = 1;
            if (smooth.Id != "") result["roughness"] = 1;
            if (ao.Id != "") { result["occlusionMap"] = orm; result["occlusionStrength"] = 1; }
        }
    }
}

// GraphData v3 contém objetos JSON consecutivos. Percorremos apenas as
// expressões aceitas nos blocos de fragmento, com limites por saída.
// Nenhum nome de tipo, trecho de código, GUID ou caminho é executado ou aberto.
internal sealed partial class UnityShaderGraph
{
    internal readonly record struct Mask(string Guid, int Channel, float Factor);
    internal sealed record Surface(UnityBlock Material, string Model, bool SampleAlpha, float Occlusion,
        IReadOnlyDictionary<string, Mask> Masks);
    readonly record struct Target(bool Unlit, bool Transparent, bool Clip, int Blend, int Cull, bool Receive);
    readonly record struct Port(string Node, int Slot);
    const string GraphType = "UnityEditor.ShaderGraph.";
    readonly Dictionary<string, JsonObject> objects = new(StringComparer.Ordinal);
    readonly Dictionary<Port, Port> inputs = [];
    readonly Dictionary<string, HashSet<int>> connected = [];
    readonly HashSet<string> nodes = [], properties = [];
    readonly Dictionary<string, JsonObject> outputs = [];
    readonly JsonObject root;

    static string Key(JsonNode? entry, string key)
    {
        var text = entry?[key]?.GetValue<string>();
        return text is { Length: > 0 and <= 160 } ? text : throw new InvalidDataException("Identificador inválido.");
    }
    static string IdOf(JsonNode? item) => Key(item, "m_ObjectId");
    JsonObject Resolve(JsonNode? reference)
    {
        if (!objects.TryGetValue(Key(reference, "m_Id"), out var obj))
            throw new InvalidDataException("Referência interna ausente.");
        return obj;
    }
    static string Kind(JsonObject obj)
    {
        string type = Key(obj, "m_Type");
        return type.StartsWith(GraphType, StringComparison.Ordinal) ? type[GraphType.Length..] : "externo";
    }
    static float Number(JsonNode? value)
    {
        if (value is JsonValue number && number.TryGetValue<float>(out float f) && float.IsFinite(f)) return f;
        throw new InvalidDataException("Valor numérico ausente ou inválido.");
    }
    static int Integer(JsonObject entry, string key) => entry[key]?.GetValue<int>()
        ?? throw new InvalidDataException("Não há um valor inteiro para " + key + ".");
    static JsonArray ArrayOf(JsonNode? entry, string key, int limit = 8192) =>
        entry?[key] is JsonArray items && items.Count <= limit ? items : throw new InvalidDataException("Lista inválida em " + key + ".");

    readonly Func<string, UnityShaderGraph>? resolveSubgraph;

    internal UnityShaderGraph(string text, Func<string, UnityShaderGraph>? resolveSubgraph = null)
    {
        this.resolveSubgraph = resolveSubgraph;
        if (Encoding.UTF8.GetByteCount(text) > 4 * 1024 * 1024) throw new InvalidDataException("O grafo excede 4 MiB.");
        var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(text), new JsonReaderOptions { AllowMultipleValues = true, MaxDepth = 32 });
        while (reader.Read())
        {
            if (objects.Count >= 16384 || reader.TokenType != JsonTokenType.StartObject || JsonNode.Parse(ref reader) is not JsonObject obj)
                throw new InvalidDataException("Sequência JSON inválida ou mais de 16.384 objetos.");
            if (!objects.TryAdd(IdOf(obj), obj)) throw new InvalidDataException("Identificador de objeto repetido.");
            if (objects.Count == 1) root = obj;
        }
        if (root == null || Kind(root) != "GraphData" || Integer(root, "m_SGVersion") != 3)
            throw new InvalidDataException("Escolha um grafo GraphData versão 3.");
        foreach (var reference in ArrayOf(root, "m_Nodes"))
            if (!nodes.Add(IdOf(Resolve(reference)))) throw new InvalidDataException("Nó duplicado no grafo.");
        foreach (var reference in ArrayOf(root, "m_Properties"))
            if (!properties.Add(IdOf(Resolve(reference)))) throw new InvalidDataException("Propriedade duplicada no grafo.");
        Port Endpoint(JsonNode? raw)
        {
            if (raw is not JsonObject slot || !nodes.Contains(Key(slot["m_Node"], "m_Id")))
                throw new InvalidDataException("Aresta aponta para nó ausente.");
            return new(Key(slot["m_Node"], "m_Id"), Integer(slot, "m_SlotId"));
        }
        foreach (var edge in ArrayOf(root, "m_Edges"))
        {
            var port = Endpoint(edge?["m_InputSlot"]);
            if (!inputs.TryAdd(port, Endpoint(edge?["m_OutputSlot"])))
                throw new InvalidDataException("Mais de uma ligação para a mesma entrada.");
            if (!connected.TryGetValue(port.Node, out var slots)) connected[port.Node] = slots = [];
            slots.Add(port.Slot);
        }
        foreach (var reference in ArrayOf(root["m_FragmentContext"], "m_Blocks", 128))
        {
            var block = Resolve(reference);
            if (!nodes.Contains(IdOf(block)) || Kind(block) != "BlockNode" || !outputs.TryAdd(Key(block, "m_SerializedDescriptor"), block))
                throw new InvalidDataException("Bloco de fragmento ausente, duplicado ou incompatível.");
            if (HasOtherInputs(IdOf(block), 0, 0))
                throw new InvalidDataException("Ligação de bloco com porta desconhecida.");
        }
    }

    bool HasOtherInputs(string node, int first, int last) =>
        connected.TryGetValue(node, out var slots) && slots.Any(i => i < first || i > last);

    Target ReadTarget(UnityBlock mat)
    {
        var found = new HashSet<Target>();
        foreach (var reference in ArrayOf(root, "m_ActiveTargets", 12))
        {
            var pipeline = Resolve(reference);
            var sub = Resolve(pipeline["m_ActiveSubTarget"]);
            string name = Key(pipeline, "m_Type");
            const string rendering = "UnityEditor.Rendering.";
            bool hd = name == rendering + "HighDefinition.ShaderGraph.HDTarget";
            if (!hd && name != rendering + "Universal.ShaderGraph.UniversalTarget" && name != rendering + "BuiltIn.ShaderGraph.BuiltInTarget")
                throw new InvalidDataException("Pipeline de destino desconhecido.");
            string prefix = name[..^"Target".Length];
            bool unlit = Key(sub, "m_Type") switch
            {
                var x when x == prefix + "UnlitSubTarget" => true,
                var x when x == prefix + "LitSubTarget" => false,
                _ => throw new InvalidDataException("Somente destinos Lit e Unlit são compatíveis.")
            };
            if (hd)
            {
                bool any = false;
                foreach (var data in ArrayOf(pipeline, "m_Datas", 64).Select(Resolve)
                    .Where(d => d.S("m_Type") == rendering + "HighDefinition.ShaderGraph.SystemData"))
                {
                    bool transparent = Integer(data, "m_SurfaceType") == 1;
                    int cull = data.N("m_DoubleSidedMode") != 0 ? 0 : (int)data.N(transparent ? "m_TransparentCullMode" : "m_OpaqueCullMode", 2);
                    int blend = data.N("m_BlendMode") switch { 1 => 2, 0 => 0, _ => 1 };
                    found.Add(new(unlit, transparent, data.B("m_AlphaTest"), transparent ? blend : 0, cull, true));
                    any = true;
                }
                if (!any) throw new InvalidDataException("Configuração HDRP ausente.");
            }
            else
            {
                int Option(string key, int value) => pipeline.B("m_AllowMaterialOverride") ? (int)mat.Num(key, value) : value;
                bool transparent = Option("_Surface", Integer(pipeline, "m_SurfaceType")) == 1;
                found.Add(new(unlit, transparent, Option("_AlphaClip", pipeline.B("m_AlphaClip") ? 1 : 0) == 1,
                    transparent ? Option("_Blend", (int)pipeline.N("m_AlphaMode")) : 0, Option("_Cull", (int)pipeline.N("m_RenderFace", 2)),
                    Option("_ReceiveShadows", pipeline.B("m_ReceiveShadows", true) ? 1 : 0) != 0));
            }
        }
        return found.Count == 1 ? found.First() : throw new InvalidDataException("Destinos ausentes ou com configurações conflitantes.");
    }

    JsonObject Slot(JsonObject node, int index, bool output)
    {
        var slot = ArrayOf(node, "m_Slots", 32).Select(Resolve).SingleOrDefault(s => Integer(s, "m_Id") == index);
        return slot != null && Integer(slot, "m_SlotType") == (output ? 1 : 0)
            ? slot : throw new InvalidDataException("Porta ausente ou incompatível.");
    }

    (JsonObject Value, string Reference) Direct(Port source, bool local = false)
    {
        var node = objects[source.Node];
        if (source.Slot != 0 || connected.ContainsKey(source.Node))
            throw new InvalidDataException(Kind(node) + " não fornece um valor direto compatível.");
        Slot(node, 0, true);
        if (Kind(node) != "PropertyNode") return (node, "");
        var property = Resolve(node["m_Property"]);
        if (!properties.Contains(IdOf(property)) || property.B("overrideHLSLDeclaration"))
            throw new InvalidDataException("Propriedade externa ou ausente.");
        if (local || !property.B("m_GeneratePropertyBlock", true)) return (property, "");
        string key = property.S("m_OverrideReferenceName");
        if (key == "") key = property.S("m_DefaultReferenceName");
        if (key.Length is 0 or > 96 || key.StartsWith("m_", StringComparison.Ordinal) || key.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '_'))
            throw new InvalidDataException("Nome de referência ausente ou incompatível.");
        return (property, key);
    }

    float Scalar(JsonObject value, string key, UnityBlock mat)
    {
        if (Kind(value) is not ("Vector1MaterialSlot" or "Internal.Vector1ShaderProperty" or "Vector1Node"))
            throw new InvalidDataException("Esperava um escalar, recebeu " + Kind(value) + ".");
        if (key != "" && mat[key] != "")
        {
            float n = mat.Num(key, float.NaN);
            return float.IsFinite(n) ? n : throw new InvalidDataException("Valor do material incompatível com a propriedade.");
        }
        return Kind(value) == "Vector1Node" && ArrayOf(value, "m_Slots").Count > 1
            ? Number(Slot(value, 1, false)["m_Value"]) : Number(value["m_Value"]);
    }

    static float Srgb(float n) => n <= .0031308f ? n * 12.92f : 1.055f * MathF.Pow(n, 1 / 2.4f) - .055f;

    static Vector3 Color(JsonObject value, string key, UnityBlock mat, bool emission)
    {
        (JsonNode? data, bool linear, bool xyz) = Kind(value) switch
        {
            "ColorRGBMaterialSlot" or "ColorRGBAMaterialSlot" => (value["m_Value"], value.N("m_ColorMode") == 1, true),
            "Internal.ColorShaderProperty" => (value["m_Value"], value.N("m_ColorMode") == 1, false),
            "ColorNode" => (value["m_Color"]?["color"], value["m_Color"].N("mode") == 1, false),
            _ => throw new InvalidDataException("Esperava uma cor, recebeu " + Kind(value) + ".")
        };
        float Read(string channel, string axis)
        {
            float n = key != "" && mat[key] != "" ? mat.Read(key, channel, float.NaN) : Number(data?[xyz ? axis : channel]);
            if (!float.IsFinite(n)) throw new InvalidDataException("Cor incompatível com a propriedade.");
            if (linear == emission) return n;
            if (linear) return Srgb(n);
            return n <= .04045f ? n / 12.92f : MathF.Pow((Math.Min(1, n) + .055f) / 1.055f, 2.4f);
        }
        return new(Read("r", "x"), Read("g", "y"), Read("b", "z"));
    }

    internal Surface Project(UnityBlock mat, Action<string> warn)
    {
        var target = ReadTarget(mat);
        var result = new UnityBlock("Material", 0);
        void Put(string key, float value) => result.Fields[key] = value.ToString("R", CultureInfo.InvariantCulture);
        static string Tint(Vector3 v, float alpha) => FormattableString.Invariant($"{{r: {v.X:R}, g: {v.Y:R}, b: {v.Z:R}, a: {alpha:R}}}");
        Put("_Surface", target.Transparent ? 1 : 0); Put("_AlphaClip", target.Clip ? 1 : 0);
        Put("_Blend", target.Blend); Put("_Cull", target.Cull); Put("_ReceiveShadows", target.Receive ? 1 : 0);
        if (mat.Ref("m_Parent") != 0) warn("Variante sem herança de propriedades do pai.");
        if (!outputs.ContainsKey("SurfaceDescription.BaseColor")) throw new InvalidDataException("Bloco Base Color ausente.");
        if (target.Clip && !outputs.ContainsKey("SurfaceDescription.AlphaClipThreshold"))
            throw new InvalidDataException("Limiar de recorte de alfa ausente.");
        if (root["m_VertexContext"] != null && ArrayOf(root["m_VertexContext"], "m_Blocks", 64).Select(Resolve)
            .Any(vertex => connected.ContainsKey(IdOf(vertex)))) warn("Alterações no estágio de vértices foram omitidas.");
        Vector3 color = Vector3.One;
        float alpha = 1, ao = 1;
        string? imageNode = null, alphaNode = null;
        Image? albedo = null, glow = null, normal = null;
        var maskTextures = new Dictionary<string, (Image Image, int Channel, float Factor)>();
        foreach (var (descriptor, block) in outputs)
        {
            var input = new Port(IdOf(block), 0);
            bool linked = inputs.TryGetValue(input, out var port);
            if (descriptor == "SurfaceDescription.NormalTS")
            {
                if (linked && !target.Unlit)
                {
                    try
                    {
                        if (Kind(Slot(block, 0, false)) != "NormalMaterialSlot")
                            throw new InvalidDataException("Porta de normal incompatível.");
                        var map = new Expression(this, mat).Normal(port);
                        normal = map.Texture;
                        Put("_BumpScale", map.Scale);
                        if (map.Scale is > 0 and < 1)
                            warn("Normal Strength aproximado pela intensidade do mapa normal da Somnium.");
                    }
                    catch (InvalidDataException e) { warn("NormalTS omitido. " + e.Message); }
                }
                continue;
            }
            if (descriptor is not ("SurfaceDescription.BaseColor" or "SurfaceDescription.Emission" or "SurfaceDescription.Metallic"
                or "SurfaceDescription.Smoothness" or "SurfaceDescription.Alpha" or "SurfaceDescription.AlphaClipThreshold" or "SurfaceDescription.Occlusion"))
            {
                if (linked) warn(descriptor + " sem conversão.");
                continue;
            }
            string field = descriptor["SurfaceDescription.".Length..];
            if (field == "Alpha" && !target.Transparent && !target.Clip || field == "AlphaClipThreshold" && !target.Clip) continue;
            if (target.Unlit && field is "Metallic" or "Smoothness" or "Occlusion") continue;
            try
            {
                var slot = Slot(block, 0, false);
                float scalar;
                if (linked)
                {
                    var expression = new Expression(this, mat);
                    var factor = expression.Read(port);
                    if (factor.Sample is Texel sample)
                    {
                        if (field == "BaseColor" && sample.Slot == 0) { albedo = sample.Texture(); imageNode = sample.Key; }
                        else if (field == "Alpha" && sample.Slot == 7) alphaNode = sample.Key;
                        else if (field == "Emission" && sample.Slot == 0) glow = sample.Texture();
                        else if (field is "Metallic" or "Smoothness" or "Occlusion" && sample.Slot is >= 4 and <= 7 && factor.Width == 1)
                        {
                            var mask = sample.Texture();
                            maskTextures.Add(field, (mask, sample.Slot, factor.Value.X));
                            continue;
                        }
                        else throw new InvalidDataException("Amostra incompatível com " + field + ".");
                    }
                    var v = factor.Rgb;
                    if (field == "BaseColor")
                    {
                        var tint = Vector3.Clamp(v, Vector3.Zero, Vector3.One);
                        if (tint != v) warn("Cor base limitada ao intervalo de 0 a 1.");
                        color = new(Srgb(tint.X), Srgb(tint.Y), Srgb(tint.Z));
                        continue;
                    }
                    if (field == "Emission") { result.Fields["_EmissionColor"] = Tint(v, 1); continue; }
                    if (factor.Width != 1) throw new InvalidDataException("Entrada escalar ligada a vetor. Escolha um canal com Split.");
                    scalar = v.X;
                    if (field == "Alpha" && factor.Sample != null && scalar is < 0 or > 1)
                        warn("Multiplicador de alfa da textura limitado ao intervalo de 0 a 1.");
                }
                else
                {
                    if (field == "BaseColor") { color = Color(slot, "", mat, false); continue; }
                    if (field == "Emission") { result.Fields["_EmissionColor"] = Tint(Color(slot, "", mat, true), 1); continue; }
                    scalar = Scalar(slot, "", mat);
                }
                switch (field)
                {
                    case "Alpha": alpha = scalar; break;
                    case "AlphaClipThreshold": Put("_Cutoff", scalar); break;
                    case "Occlusion": ao = Math.Clamp(scalar, 0, 1); break;
                    default: Put("_" + field, scalar); break;
                }
            }
            catch (InvalidDataException e) when (field is "Emission" or "Metallic" or "Smoothness" or "Occlusion")
            {
                warn(field + " omitido. " + e.Message);
            }
        }
        if (alphaNode != null && alphaNode != imageNode) throw new InvalidDataException("Alfa separado da textura base.");
        if (glow != null && albedo != null && glow.Value.Uv != albedo.Value.Uv)
        {
            warn("Emission omitido. A textura da emissão precisa usar as mesmas UVs do mapa base.");
            result.Fields.Remove("_EmissionColor");
            glow = null;
        }
        if (albedo is Image rgb) result.Fields["_BaseMap.m_Texture"] = "{guid: " + rgb.Guid + "}";
        if (glow is Image emission) result.Fields["_EmissionMap.m_Texture"] = "{guid: " + emission.Guid + "}";
        if (normal is Image bump)
        {
            if ((albedo ?? glow) is Image reference && reference.Uv != bump.Uv)
            {
                warn("NormalTS omitido. A normal precisa usar as mesmas UVs das texturas de cor.");
                result.Fields.Remove("_BumpScale");
                normal = null;
            }
            else result.Fields["_BumpMap.m_Texture"] = "{guid: " + bump.Guid + "}";
        }
        var masks = new Dictionary<string, Mask>();
        Image? primary = albedo ?? glow ?? normal;
        foreach (string field in new[] { "Metallic", "Smoothness", "Occlusion" })
        {
            if (!maskTextures.TryGetValue(field, out var texture)) continue;
            primary ??= texture.Image;
            if (texture.Image.Uv != primary.Value.Uv)
            {
                warn(field + " omitido. A máscara precisa usar as mesmas UVs das outras texturas.");
                continue;
            }
            masks.Add(field, new(texture.Image.Guid, texture.Channel, texture.Factor));
        }
        if (primary is Image mapped)
        {
            static string Pair(Vector2 pair) => FormattableString.Invariant($"{{x: {pair.X:R}, y: {pair.Y:R}}}");
            result.Fields["_BaseMap.m_Scale"] = Pair(mapped.Uv.Scale);
            result.Fields["_BaseMap.m_Offset"] = Pair(mapped.Uv.Offset);
        }
        result.Fields["_BaseColor"] = Tint(color, alpha);
        return new(result, target.Unlit ? "Shader Graph / Unlit" : "Shader Graph / Lit", alphaNode != null, ao, masks);
    }
}
