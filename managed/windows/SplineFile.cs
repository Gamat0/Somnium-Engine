// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text;
using System.Text.Json.Serialization;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Somnium.Windows;

internal static class SplineFile
{
    public const int TextureLimit = 8 * 1024 * 1024;
    const string Generator = "Somnium Splines";
    static readonly JsonSerializerOptions Options = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    public static SplineTexture ImageAsset(JsonObject asset)
    {
        if (asset.S("kind") != "image") throw new InvalidDataException("Escolha uma imagem da biblioteca.");
        using var image = TextureDecoder.Decode(AssetPayload.From(asset).Bytes());
        using var stream = new MemoryStream();
        image.Save(stream, ImageFormat.Png);
        if (stream.Length > TextureLimit) throw new InvalidDataException("Escolha uma textura de até 8 MiB em PNG.");
        return new(asset.S("name"), stream.ToArray());
    }

    static float[] Array3(Vector3 p) => [p.X, p.Y, p.Z];

    // Os programas que não editam curvas precisam apenas do primeiro primitivo.
    // O caminho, suas tangentes e os parâmetros ficam nos extras do próprio GLB.
    public static byte[] Encode(SplineCurve path)
    {
        var result = new SplineMesh(path);
        var geometry = result.Geometry;
        using var bin = new MemoryStream();
        using var writer = new BinaryWriter(bin, Encoding.UTF8, true);
        Vector3 min = new(float.PositiveInfinity), max = -min;
        foreach (var vertex in geometry.Vertices)
        {
            var p = vertex.Position; var n = vertex.Normal; var uv = vertex.UV; var c = vertex.Color;
            min = Vector3.Min(min, p); max = Vector3.Max(max, p);
            writer.Write(p.X); writer.Write(p.Y); writer.Write(p.Z);
            writer.Write(n.X); writer.Write(n.Y); writer.Write(n.Z);
            writer.Write(uv.X); writer.Write(uv.Y);
            writer.Write(c.X); writer.Write(c.Y); writer.Write(c.Z); writer.Write(c.W);
        }
        int count = geometry.Vertices.Length;
        int indexStart = (int)bin.Position;
        foreach (int index in geometry.Indices) writer.Write(index);
        int imageStart = (int)bin.Position;
        var views = new List<object>
        {
            new { buffer = 0, byteLength = indexStart, byteStride = 48, target = 34962 },
            new { buffer = 0, byteOffset = indexStart, byteLength = imageStart - indexStart, target = 34963 }
        };
        if (path.Texture != null)
        {
            writer.Write(path.Texture.Png);
            views.Add(new { buffer = 0, byteOffset = imageStart, byteLength = path.Texture.Png.Length });
            while ((bin.Position & 3) != 0) writer.Write((byte)0);
        }
        var metadata = new
        {
            version = 1,
            shape = (int)path.Shape,
            closed = path.Closed,
            resolution = path.Resolution,
            sides = path.Sides,
            width = path.Width,
            height = path.Height,
            repeat = path.Repeat,
            color = path.Color,
            border = path.Border,
            stripe = path.Stripe,
            caps = path.Caps,
            level = path.Level,
            knots = path.Knots.Select(k => new
            {
                position = Array3(k.Point),
                incoming = Array3(k.In),
                outgoing = Array3(k.Out),
                mode = (int)k.Mode,
                scale = k.Scale,
                roll = k.Roll
            })
        };
        int length = (int)bin.Length;
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(new
        {
            asset = new { version = "2.0", generator = Generator },
            scene = 0,
            scenes = new[] { new { nodes = new[] { 0 } } },
            nodes = new[] { new { mesh = 0 } },
            meshes = new[] { new
            {
                primitives = new[] { new
                {
                    attributes = new { POSITION = 0, NORMAL = 1, TEXCOORD_0 = 2, COLOR_0 = 3 },
                    indices = 4, mode = 4, material = 0
                } },
                extras = new { somniumSpline = metadata }
            } },
            materials = new[] { new
            {
                doubleSided = path.Shape == SplineShape.Ribbon || (!path.Closed && !path.Caps),
                pbrMetallicRoughness = new
                {
                    metallicFactor = 0, roughnessFactor = .75,
                    baseColorTexture = path.Texture == null ? null : new { index = 0 }
                }
            } },
            textures = path.Texture == null ? null : new[] { new { source = 0, sampler = 0 } },
            samplers = path.Texture == null ? null : new[] { new { wrapS = 10497, wrapT = 10497 } },
            images = path.Texture == null ? null : new[] { new { name = path.Texture.Name, bufferView = 2, mimeType = "image/png" } },
            buffers = new[] { new { byteLength = length } },
            bufferViews = views,
            accessors = new object[]
            {
                new { bufferView = 0, byteOffset = 0, componentType = 5126, count, type = "VEC3", min = Array3(min), max = Array3(max) },
                new { bufferView = 0, byteOffset = 12, componentType = 5126, count, type = "VEC3" },
                new { bufferView = 0, byteOffset = 24, componentType = 5126, count, type = "VEC2" },
                new { bufferView = 0, byteOffset = 32, componentType = 5126, count, type = "VEC4" },
                new { bufferView = 1, componentType = 5125, count = geometry.Indices.Length, type = "SCALAR" }
            }
        }, Options);
        int padded = (json.Length + 3) & ~3;
        int total = 28 + padded + length;
        if (total > AssetPayload.FileLimit) throw new InvalidDataException("O GLB ultrapassa 32 MiB. Reduza a resolução ou a textura.");
        using var output = new MemoryStream(total);
        using var glb = new BinaryWriter(output);
        glb.Write(0x46546c67); glb.Write(2); glb.Write(total); glb.Write(padded); glb.Write(0x4e4f534a);
        glb.Write(json);
        while ((output.Length & 3) != 0) glb.Write((byte)' ');
        glb.Write(length); glb.Write(0x004e4942);
        bin.WriteTo(output);
        return output.ToArray();
    }

    public static SplineCurve? Decode(byte[] bytes)
    {
        ModelInfo.Inspect(bytes);
        int size = ReadInt32LittleEndian(bytes.AsSpan(12));
        var doc = JsonNode.Parse(bytes.AsSpan(20, size))!.AsObject();
        if (doc["asset"].S("generator") != Generator || doc.A("nodes").Count != 1 ||
            doc.A("meshes").Count != 1 || doc.A("meshes")[0]?["extras"] is not JsonObject extras ||
            extras["somniumSpline"] is not JsonObject info) return null;
        static InvalidDataException Bad() => new("Os parâmetros da curva estão ausentes ou corrompidos.");
        static int I(JsonNode? n) => n is JsonValue v && v.TryGetValue<int>(out int i) ? i : throw Bad();
        static bool Flag(JsonNode? n) => n is JsonValue v && v.TryGetValue<bool>(out bool b) ? b : throw Bad();
        static float Scalar(JsonNode? n) => n is JsonValue v && v.TryGetValue<float>(out float f) && float.IsFinite(f) ? f : throw Bad();
        static Vector3 Point(JsonNode? n) => n is JsonArray { Count: 3 } a ? new(Scalar(a[0]), Scalar(a[1]), Scalar(a[2])) : throw Bad();

        if (I(info["version"]) != 1 || info["knots"] is not JsonArray knots || knots.Count > SplineCurve.Limit) throw Bad();
        var values = new SplineKnot[knots.Count];
        for (int i = 0; i < values.Length; i++)
        {
            if (knots[i] is not JsonObject k) throw Bad();
            values[i] = new(Point(k["position"]), Point(k["incoming"]), Point(k["outgoing"]),
                (SplineMode)I(k["mode"]), Scalar(k["scale"]), Scalar(k["roll"]));
        }
        SplineTexture? texture = null;
        if (doc.A("images").Count != 0)
        {
            if (doc.A("images")[0] is not JsonObject image || image.S("mimeType") != "image/png") throw Bad();
            int id = I(image["bufferView"]);
            if ((uint)id >= doc.A("bufferViews").Count || doc.A("bufferViews")[id] is not JsonObject data) throw Bad();
            int offset = I(data["byteOffset"]), count = I(data["byteLength"]);
            int available = ReadInt32LittleEndian(bytes.AsSpan(size + 20));
            if (I(data["buffer"]) != 0 || offset < 0 || count is < 8 or > TextureLimit || offset > available - count) throw Bad();
            var png = bytes.AsSpan(28 + size + offset, count);
            if (!png.StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })) throw Bad();
            texture = new(image.S("name", "Textura incorporada"), png.ToArray());
            using var validation = TextureDecoder.Decode(texture.Png);
        }
        var path = new SplineCurve(values)
        {
            Shape = (SplineShape)I(info["shape"]),
            Closed = Flag(info["closed"]),
            Resolution = I(info["resolution"]),
            Sides = I(info["sides"]),
            Width = Scalar(info["width"]),
            Height = Scalar(info["height"]),
            Repeat = Scalar(info["repeat"]),
            Color = I(info["color"]),
            Border = I(info["border"]),
            Stripe = Flag(info["stripe"]),
            Caps = Flag(info["caps"]),
            Level = Flag(info["level"]),
            Texture = texture
        };
        path.Validate();
        return path;
    }

    public static SplineCurve Open(string path)
    {
        if (new FileInfo(path).Length > AssetPayload.FileLimit) throw new InvalidDataException("O arquivo excede 32 MiB.");
        return Decode(File.ReadAllBytes(path)) ?? throw new InvalidDataException("Este GLB não contém uma curva editável da Somnium.");
    }

    public static void Export(SplineCurve curve, string file)
    {
        var bytes = Encode(curve);
        ModelInfo.Inspect(bytes);
        string full = Path.GetFullPath(file);
        string temporary = Path.Combine(Path.GetDirectoryName(full)!, "somnium-" + Id() + ".tmp");
        try { File.WriteAllBytes(temporary, bytes); File.Move(temporary, full, true); }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}
