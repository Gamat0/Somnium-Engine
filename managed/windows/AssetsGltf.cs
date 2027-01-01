// SPDX-License-Identifier: MIT
using static System.Buffers.Binary.BinaryPrimitives;

namespace Somnium.Windows;

// A ordem das views, dos accessors, das imagens e dos demais objetos é
// estável. Reposicionamos os buffers sem reconstruir os vértices, clipes,
// pesos ou materiais. Assim, inclusive os dados esparsos continuam intactos.
internal static partial class GltfConverter
{
    const int MaxBytes = AssetPayload.FileLimit;
    static int Align(int size) => (size + 3) & ~3;
    static InvalidDataException Invalid(string detail) => new("glTF inválido. " + detail);
    static InvalidDataException TooLarge() => new("O GLB resultante excede o limite de 32 MiB.");
    static int Index(JsonNode? node, int count = int.MaxValue) =>
        node is JsonValue v && v.TryGetValue<int>(out int n) && n >= 0 && n < count
            ? n : throw Invalid("Índice ou tamanho fora dos limites.");
    static int Offset(JsonObject entry) => entry["byteOffset"] == null ? 0 : Index(entry["byteOffset"]);
    static int Length(JsonObject entry)
    {
        int size = Index(entry["byteLength"]);
        return size > 0 ? size : throw Invalid("Um bloco de dados está vazio.");
    }
    static string UriOf(JsonNode? obj) => obj?["uri"] is JsonValue v && v.TryGetValue<string>(out var uri)
        ? uri : throw Invalid("A URI do recurso está ausente ou não é um texto.");
    static JsonArray List(JsonObject obj, string name, bool required = false)
    {
        if (obj[name] == null && !required) return [];
        return obj[name] is JsonArray a && (!required || a.Count != 0) && a.All(item => item is JsonObject)
            ? a : throw Invalid("Confira a lista " + name + ".");
    }

    public static byte[] Read(string path, ISet<string>? included = null)
    {
        try { return Assemble(new GltfSource(path, included)); }
        catch (Exception ex) when (ex is InvalidCastException or InvalidOperationException or FormatException or JsonException)
        {
            throw new InvalidDataException("O documento não segue a estrutura do glTF 2.0. " + ex.Message, ex);
        }
    }

    static byte[] Assemble(GltfSource source)
    {
        var bytes = source.Json.AsSpan();
        if (bytes.StartsWith(new byte[] { 0xef, 0xbb, 0xbf })) bytes = bytes[3..];
        var options = new JsonDocumentOptions { MaxDepth = 64, AllowDuplicateProperties = false };
        var reader = new Utf8JsonReader(bytes, new JsonReaderOptions { MaxDepth = options.MaxDepth });
        int tokens = 0;
        while (reader.Read())
            if (++tokens > 1_000_000) throw Invalid("O documento JSON é grande demais para o editor.");
        var doc = JsonNode.Parse(bytes, documentOptions: options) as JsonObject ?? throw Invalid("Esperava um objeto JSON.");
        if (doc["asset"]?["version"]?.GetValue<string>() != "2.0" ||
            doc["asset"]?["minVersion"]?.GetValue<string>() is not (null or "2.0"))
            throw Invalid("Selecione um modelo glTF 2.0.");
        foreach (var entry in doc.A("extensionsRequired"))
            if (entry?.GetValue<string>() is not ("KHR_materials_unlit" or "EXT_texture_webp"))
                throw Invalid("Extensão obrigatória sem suporte no editor. " + entry);

        var buffers = List(doc, "buffers", true);
        var views = List(doc, "bufferViews", true);
        var images = List(doc, "images");
        if (buffers.Count > 4096 || images.Count > 1024)
            throw Invalid("O editor admite até 4.096 buffers e 1.024 imagens por modelo.");
        int total = 0;
        var locations = new (int Start, int Size)[buffers.Count];
        for (int i = 0; i < buffers.Count; ++i)
        {
            int size = Length(buffers[i]!.AsObject());
            if (size > MaxBytes - 28 - total) throw TooLarge();
            locations[i] = (total, size);
            total += Align(size);
        }
        foreach (var view in views.Cast<JsonObject>())
        {
            if (view["extensions"]?["EXT_meshopt_compression"] != null)
                throw Invalid("Exporte os buffers sem compressão Meshopt.");
            var (start, size) = locations[Index(view["buffer"], buffers.Count)];
            int offset = Offset(view);
            if (offset > size - Length(view)) throw Invalid("A bufferView ultrapassa seu buffer de origem.");
            if (view["byteStride"] != null)
            {
                int stride = Index(view["byteStride"]);
                if (stride is < 4 or > 252 || stride % 4 != 0) throw Invalid("Passo inválido na bufferView.");
            }
            view["buffer"] = 0;
            view["byteOffset"] = start + offset;
        }
        ValidateData(doc, views);
        ValidateScene(doc);
        using var bin = new MemoryStream(total);
        for (int i = 0; i < buffers.Count; ++i)
        {
            var (start, size) = locations[i];
            bin.Position = start;
            bin.Write(source.Fetch(UriOf(buffers[i]), size, out _, size));
        }
        EmbedImages(source, images, views, bin);
        ValidateTextures(doc, images);
        doc["buffers"] = new JsonArray(new JsonObject { ["byteLength"] = (int)bin.Length });
        return Pack(doc, bin);
    }

    static void EmbedImages(GltfSource source, JsonArray images, JsonArray views, MemoryStream bin)
    {
        int existing = views.Count;
        var sources = new Dictionary<string, int>(StringComparer.Ordinal);
        var types = new Dictionary<int, string>();
        foreach (var image in images.Cast<JsonObject>())
        {
            bool external = image["uri"] != null;
            if (external == (image["bufferView"] != null))
                throw Invalid("Indique uma única origem por imagem.");
            int id;
            if (external)
            {
                string uri = UriOf(image);
                if (!sources.TryGetValue(uri, out id))
                {
                    int start = Align((int)bin.Length);
                    byte[] pixels = source.Fetch(uri, MaxBytes - 28 - start, out string declared);
                    var type = ImageType(pixels);
                    if (declared != "" && declared != type) throw Invalid("A URI não corresponde ao formato da imagem.");
                    id = views.Count;
                    sources.Add(uri, id);
                    types.Add(id, type);
                    views.Add(new JsonObject { ["buffer"] = 0, ["byteOffset"] = start, ["byteLength"] = pixels.Length });
                    bin.Position = start;
                    bin.Write(pixels);
                }
                image.Remove("uri");
                image["bufferView"] = id;
            }
            else
            {
                id = Index(image["bufferView"], existing);
                if (!types.ContainsKey(id))
                {
                    var view = views[id]!.AsObject();
                    if (view["byteStride"] != null) throw Invalid("A imagem deve ocupar um bloco contínuo.");
                    types.Add(id, ImageType(bin.GetBuffer().AsSpan(Offset(view), Length(view)).ToArray()));
                }
            }
            string mime = types[id];
            if (image["mimeType"] != null && !image.S("mimeType").Equals(mime, StringComparison.OrdinalIgnoreCase))
                throw Invalid("O MIME indicado não corresponde à imagem.");
            image["mimeType"] = mime;
        }
    }

    static string ImageType(byte[] bytes)
    {
        var data = bytes.AsSpan();
        string mime = data.StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) ? "image/png" :
            data.StartsWith(new byte[] { 255, 216, 255 }) ? "image/jpeg" :
            data.Length >= 12 && data.StartsWith("RIFF"u8) && data.Slice(8, 4).SequenceEqual("WEBP"u8) ? "image/webp" :
            throw Invalid("Textura desconhecida. Use PNG ou JPEG.");
        using var decoded = TextureDecoder.Decode(bytes);
        return mime;
    }

    static byte[] Pack(JsonObject doc, MemoryStream bin)
    {
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(doc);
        // Nenhuma referência de recurso externa deve sobreviver à importação.
        // O bloco extras é metadado livre, sem interpretação pelo carregador.
        var scan = new Utf8JsonReader(json);
        while (scan.Read())
        {
            if (scan.TokenType != JsonTokenType.PropertyName) continue;
            if (scan.ValueTextEquals("extras"u8)) scan.Skip();
            else if (scan.ValueTextEquals("uri"u8)) throw Invalid("Há uma referência de arquivo em uma extensão sem suporte.");
        }
        int jsonSize = Align(json.Length), binSize = Align((int)bin.Length), total = 28 + jsonSize + binSize;
        if (total > MaxBytes) throw TooLarge();
        byte[] glb = new byte[total];
        void Int(int at, int n) => WriteInt32LittleEndian(glb.AsSpan(at), n);
        Int(0, 0x46546c67);
        Int(4, 2);
        Int(8, total);
        Int(12, jsonSize);
        Int(16, 0x4e4f534a);
        json.CopyTo(glb, 20);
        glb.AsSpan(20 + json.Length, jsonSize - json.Length).Fill((byte)' ');
        Int(20 + jsonSize, binSize);
        Int(24 + jsonSize, 0x004e4942);
        bin.GetBuffer().AsSpan(0, (int)bin.Length).CopyTo(glb.AsSpan(28 + jsonSize));
        return glb;
    }
}
