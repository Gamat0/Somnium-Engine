// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Somnium.Windows;

internal sealed record AssetPayload(string Kind, string Name, string Content)
{
    public const int FileLimit = 32 * 1024 * 1024;
    const string Pictures = "*.png;*.jpg;*.jpeg;*.gif;*.webp;*.bmp;*.tif;*.tiff;*.ico";
    const string Models = "*.glb;*.gltf;*.fbx;*.obj";

    public static string Filter(string kind = "") => kind switch
    {
        "model" => "Modelos GLB, glTF, FBX e Wavefront OBJ|" + Models,
        "image" => "Imagens|" + Pictures,
        "audio" => "Áudio PCM|*.wav",
        "script" => "Scripts C#|*.cs",
        _ => "Todos os recursos|" + Pictures + ";" + Models + ";*.wav;*.cs|" + Filter("image") + "|" +
                Filter("model") + "|" + Filter("audio") + "|" + Filter("script")
    };

    public string Folder => Kind switch
    {
        "model" => "models",
        "audio" => "audio",
        "script" => "scripts",
        _ => "textures"
    };
    public string Collection => Kind == "script" ? "scripts" : "assets";
    public string ValueKey => Kind == "script" ? "code" : "data";
    public JsonObject Object(string id, string name)
    {
        var entry = new JsonObject { ["id"] = id, ["name"] = name, [ValueKey] = Content };
        if (Kind != "script") entry["kind"] = Kind;
        return entry;
    }

    public static AssetPayload From(JsonObject source) =>
        new(source.S("kind", "script"), source.S("name"), source["code"] == null ? source.S("data") : source.S("code"));

    public byte[] Bytes()
    {
        int index = Content.IndexOf(',');
        if (index < 0) throw new InvalidDataException("Dados de recurso incompletos.");
        return Convert.FromBase64String(Content[(index + 1)..]);
    }

    public static AssetPayload ReadFile(string path, ISet<string>? included = null)
    {
        var file = new FileInfo(path);
        string ext = file.Extension.ToLowerInvariant();
        // O leitor de glTF valida a origem local antes de consultar o arquivo.
        if (ext != ".gltf")
        {
            if (!file.Exists) throw new FileNotFoundException("Escolha um arquivo existente. " + file.Name);
            if (file.Length > FileLimit) throw new InvalidDataException(file.Name + " excede 32 MiB.");
        }
        string name = file.Name;
        if (ext == ".cs")
            return Source(name, File.ReadAllText(file.FullName, new UTF8Encoding(false, true)));
        if (ext == ".gltf") return ReadBytes(Path.ChangeExtension(name, ".glb"), GltfConverter.Read(file.FullName, included));
        return ReadBytes(name, File.ReadAllBytes(file.FullName));
    }

    static AssetPayload Source(string name, string code)
    {
        string normalized = ScriptWorkspace.FileName(name);
        ScriptWorkspace.Validate([new ScriptSource("check", normalized, code)]);
        return new("script", normalized, code);
    }

    // Não há resolvedor de arquivos nesta entrada. Um pacote só pode fornecer
    // os bytes do próprio recurso, nunca uma base para URIs de um glTF.
    internal static AssetPayload ReadBytes(string name, byte[] bytes)
    {
        if (bytes.Length > FileLimit) throw new InvalidDataException(name + " excede 32 MiB.");
        string ext = Path.GetExtension(name).ToLowerInvariant();
        string mime;
        switch (ext)
        {
            case ".cs":
                return Source(name, new UTF8Encoding(false, true).GetString(bytes).TrimStart('\uFEFF'));
            case ".fbx":
                bytes = FbxConverter.Convert(bytes);
                name = Path.ChangeExtension(name, ".glb");
                goto case ".glb";
            case ".obj":
                bytes = ObjConverter.Convert(bytes);
                name = Path.ChangeExtension(name, ".glb");
                goto case ".glb";
            case ".glb":
                ModelInfo.Inspect(bytes);
                mime = "model/gltf-binary";
                break;
            case ".wav":
                PcmInfo.Inspect(bytes);
                mime = "audio/wav";
                break;
            case ".png":
            case ".jpg":
            case ".jpeg":
            case ".gif":
            case ".webp":
            case ".bmp":
            case ".tif":
            case ".tiff":
            case ".ico":
                using (var image = TextureDecoder.Decode(bytes))
                {
                    // Só mantenha os bytes originais quando o conteúdo e o MIME
                    // correspondem ao arquivo. Os demais formatos viram PNG.
                    mime = ext switch
                    {
                        ".png" when bytes.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) => "image/png",
                        ".jpg" or ".jpeg" when bytes.AsSpan().StartsWith(new byte[] { 255, 216, 255 }) => "image/jpeg",
                        ".gif" when bytes.AsSpan().StartsWith("GIF8"u8) => "image/gif",
                        ".webp" when bytes.Length >= 12 && bytes.AsSpan(8, 4).SequenceEqual("WEBP"u8) => "image/webp",
                        _ => ""
                    };
                    if (mime == "")
                    {
                        using var output = new MemoryStream();
                        image.Save(output, ImageFormat.Png);
                        bytes = output.ToArray();
                        name = Path.ChangeExtension(name, ".png");
                        mime = "image/png";
                    }
                }
                break;
            default: throw new InvalidDataException("Formato não suportado. " + name);
        }
        if (bytes.Length > FileLimit) throw new InvalidDataException(name + " excede 32 MiB após a conversão.");
        string kind = mime[..mime.IndexOf('/')];
        return new(kind, name, $"data:{mime};base64,{Convert.ToBase64String(bytes)}");
    }
}

internal readonly record struct PcmInfo(int Channels, int Rate, int Bits, int Offset, int Frames)
{
    public static PcmInfo Inspect(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 12 || !bytes[..4].SequenceEqual("RIFF"u8) || !bytes.Slice(8, 4).SequenceEqual("WAVE"u8))
            throw new InvalidDataException("O arquivo deve ser um WAV PCM.");
        int channels = 0, rate = 0, bits = 0, offset = 0, length = 0, format = 0;
        for (int start = 12; start <= bytes.Length - 8;)
        {
            int size = ReadInt32LittleEndian(bytes[(start + 4)..]);
            if (size < 0 || size > bytes.Length - start - 8) throw new InvalidDataException("WAV truncado.");
            var key = bytes.Slice(start, 4);
            var part = bytes.Slice(start + 8, size);
            if (key.SequenceEqual("fmt "u8) && size >= 16)
            {
                format = ReadUInt16LittleEndian(part);
                channels = ReadUInt16LittleEndian(part[2..]);
                rate = ReadInt32LittleEndian(part[4..]);
                bits = ReadUInt16LittleEndian(part[14..]);
            }
            else if (key.SequenceEqual("data"u8)) { offset = start + 8; length = size; }
            start += size + 8 + (size & 1);
        }
        if (format != 1 || channels is < 1 or > 2 || bits is not (8 or 16 or 24 or 32) ||
            rate is < 8000 or > 192000 || length == 0 || length % (channels * (bits / 8)) != 0)
            throw new InvalidDataException("Use WAV PCM mono ou estéreo, de 8 a 192 kHz, com 8, 16, 24 ou 32 bits.");
        return new(channels, rate, bits, offset, length / (channels * (bits / 8)));
    }

    public float Sample(ReadOnlySpan<byte> bytes, int index)
    {
        var sample = bytes[(Offset + index * Channels * (Bits / 8))..];
        return Bits switch
        {
            8 => (sample[0] - 128) / 128f,
            16 => ReadInt16LittleEndian(sample) / 32768f,
            24 => (sample[2] << 24 | sample[1] << 16 | sample[0] << 8) / 2147483648f,
            _ => ReadInt32LittleEndian(sample) / 2147483648f
        };
    }
}

internal sealed record ModelInfo(int Vertices, int Triangles, Vector3 Center, float Radius, int Clips)
{
    public static ModelInfo Inspect(byte[] bytes)
    {
        static InvalidDataException Invalid() => new("GLB inválido. Use glTF 2.0 binário, geometria triangular e recursos incorporados.");
        int Read(int at) => ReadInt32LittleEndian(bytes.AsSpan(at, 4));
        if (bytes.Length < 28 || Read(0) != 0x46546c67 || Read(4) != 2 || Read(8) != bytes.Length ||
            Read(16) != 0x4e4f534a || Read(12) < 2 || Read(12) > bytes.Length - 28) throw Invalid();
        int jsonSize = Read(12);
        int binStart = 28 + jsonSize;
        int binSize = Read(binStart - 8);
        if (Read(binStart - 4) != 0x004e4942 || binSize <= 0 || binSize > bytes.Length - binStart) throw Invalid();
        var doc = JsonNode.Parse(bytes.AsSpan(20, jsonSize))?.AsObject() ?? throw Invalid();
        if (doc["asset"].S("version") != "2.0" || doc.A("buffers").Count != 1 ||
            doc.A("buffers")[0]?["uri"] != null || doc.A("nodes").Count == 0) throw Invalid();
        foreach (var img in doc.Objects("images"))
            if (img["uri"] != null && !img.S("uri").StartsWith("data:image/", StringComparison.Ordinal)) throw Invalid();

        static int Integer(JsonNode? value, int fallback = -1) =>
            value is JsonValue v && v.TryGetValue<int>(out int i) ? i : fallback;
        static JsonObject Entry(JsonArray list, int i) =>
            (uint)i < list.Count && list[i] is JsonObject item ? item : throw Invalid();

        (int Start, int Stride, int Count, int Type) Access(JsonNode? index, string type)
        {
            var accessor = Entry(doc.A("accessors"), Integer(index));
            var view = Entry(doc.A("bufferViews"), Integer(accessor["bufferView"]));
            int offset = Integer(view["byteOffset"], 0), length = Integer(view["byteLength"]);
            int at = Integer(accessor["byteOffset"], 0), count = Integer(accessor["count"]);
            int format = Integer(accessor["componentType"]);
            int size = type == "VEC3" && format == 5126 ? 12 :
                type == "SCALAR" ? format switch { 5121 => 1, 5123 => 2, 5125 => 4, _ => throw Invalid() } : throw Invalid();
            int stride = Integer(view["byteStride"], size);
            if (accessor.S("type") != type || accessor["sparse"] != null || Integer(view["buffer"]) != 0 ||
                offset < 0 || length <= 0 || (long)offset + length > binSize || at < 0 || stride < size ||
                count < 1 || (long)at + (count - 1L) * stride + size > length) throw Invalid();
            return (binStart + offset + at, stride, count, format);
        }

        var boxes = new List<(Vector3 min, Vector3 max)>();
        int vertexCount = 0, triangles = 0;
        foreach (var mesh in doc.Objects("meshes"))
        {
            Vector3 min = new(float.PositiveInfinity), max = new(float.NegativeInfinity);
            foreach (var primitive in mesh.Objects("primitives"))
            {
                if (Integer(primitive["mode"], 4) != 4) throw Invalid();
                var positions = Access(primitive["attributes"]?["POSITION"], "VEC3");
                vertexCount += positions.Count;
                if (positions.Count > 2_000_000 || vertexCount > 8_000_000) throw Invalid();
                for (int i = 0; i < positions.Count; i++)
                {
                    int start = positions.Start + i * positions.Stride;
                    var p = new Vector3(ReadSingleLittleEndian(bytes.AsSpan(start)), ReadSingleLittleEndian(bytes.AsSpan(start + 4)),
                        ReadSingleLittleEndian(bytes.AsSpan(start + 8)));
                    if (!float.IsFinite(p.LengthSquared())) throw Invalid();
                    min = Vector3.Min(min, p);
                    max = Vector3.Max(max, p);
                }
                int count = positions.Count;
                if (primitive["indices"] != null)
                {
                    var indices = Access(primitive["indices"], "SCALAR");
                    count = indices.Count;
                    for (int i = 0; i < count; i++)
                    {
                        int pos = indices.Start + i * indices.Stride;
                        int ix = indices.Type switch
                        {
                            5121 => bytes[pos],
                            5123 => ReadUInt16LittleEndian(bytes.AsSpan(pos)),
                            _ => Read(pos)
                        };
                        if ((uint)ix >= positions.Count) throw Invalid();
                    }
                }
                if (count % 3 != 0) throw Invalid();
                triangles += count / 3;
            }
            if (!float.IsFinite(min.X)) throw Invalid();
            boxes.Add((min, max));
        }

        // O enquadramento é calculado no espaço da cena glTF, incluindo nós
        // intermediários e malhas instanciadas sob transformações distintas.
        Vector3 lower = new(float.PositiveInfinity), upper = new(float.NegativeInfinity);
        HashSet<int> visited = [];
        void Visit(int index, Matrix4x4 parent, int depth)
        {
            if (depth > 128 || !visited.Add(index)) throw Invalid();
            var node = Entry(doc.A("nodes"), index);
            Matrix4x4 local;
            if (node["matrix"] is JsonArray { Count: 16 } matrix)
            {
                float N(int i) => SceneData.Number(matrix[i], float.NaN);
                local = new(N(0), N(1), N(2), N(3), N(4), N(5), N(6), N(7),
                    N(8), N(9), N(10), N(11), N(12), N(13), N(14), N(15));
            }
            else
            {
                var q = SceneData.Vec4(node["rotation"], Vector4.UnitW);
                var rotation = q.LengthSquared() > 1e-9f ? Quaternion.Normalize(new(q.X, q.Y, q.Z, q.W)) : Quaternion.Identity;
                local = Matrix4x4.CreateScale(SceneData.Vec(node["scale"], Vector3.One)) *
                    Matrix4x4.CreateFromQuaternion(rotation) * Matrix4x4.CreateTranslation(SceneData.Vec(node["translation"]));
            }
            var world = local * parent;
            if (node["mesh"] != null)
            {
                int mi = Integer(node["mesh"]);
                if ((uint)mi >= boxes.Count) throw Invalid();
                var (a, b) = boxes[mi];
                for (int j = 0; j < 8; j++)
                {
                    var corner = new Vector3((j & 1) == 0 ? a.X : b.X, (j & 2) == 0 ? a.Y : b.Y, (j & 4) == 0 ? a.Z : b.Z);
                    var point = Vector3.Transform(corner, world);
                    if (!float.IsFinite(point.LengthSquared())) throw Invalid();
                    lower = Vector3.Min(lower, point);
                    upper = Vector3.Max(upper, point);
                }
            }
            foreach (var child in node.A("children")) Visit(Integer(child), world, depth + 1);
        }
        var active = Entry(doc.A("scenes"), Integer(doc["scene"], 0));
        foreach (var root in active.A("nodes")) Visit(Integer(root), Matrix4x4.Identity, 0);
        if (triangles == 0 || !float.IsFinite(lower.X)) throw Invalid();
        return new(vertexCount, triangles, (lower + upper) * .5f, MathF.Max(.001f, (upper - lower).Length() * .5f),
            doc.A("animations").Count);
    }
}
