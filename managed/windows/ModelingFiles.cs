// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Somnium.Windows;

internal static class ModelingFiles
{
    // O GLB é independente. O material e os triângulos usam só glTF 2.0.
    // Uma vista extra sem target contém a topologia original para reedição.
    public static byte[] Encode(ModelingMesh mesh)
    {
        var geo = mesh.MakeGeometry();
        using var bin = new MemoryStream();
        using var writer = new BinaryWriter(bin, Encoding.UTF8, true);
        void Position(Vector3 p) { writer.Write(p.X); writer.Write(p.Y); writer.Write(p.Z); }
        foreach (var v in geo.Vertices)
        {
            Position(v.Position); Position(v.Normal);
            writer.Write(v.UV.X); writer.Write(v.UV.Y);
            writer.Write(v.Color.X); writer.Write(v.Color.Y); writer.Write(v.Color.Z); writer.Write(v.Color.W);
        }
        int indexStart = (int)bin.Position;
        foreach (int i in geo.Indices) writer.Write(i);
        int editStart = (int)bin.Position;
        writer.Write(mesh.Points.Length); writer.Write(mesh.Faces.Length); writer.Write(mesh.Smooth ? 1 : 0);
        foreach (var p in mesh.Points) Position(p);
        foreach (var face in mesh.Faces)
        {
            writer.Write(face.Loop.Length); writer.Write(face.Rgb & 0xffffff);
            foreach (int p in face.Loop) writer.Write(p);
        }

        int length = (int)bin.Length;
        int count = geo.Vertices.Length;
        static float[] XYZ(Vector3 p) => [p.X, p.Y, p.Z];
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(new
        {
            asset = new { version = "2.0", generator = "Somnium Modeler" },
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
                extras = new { somniumModeling = new { version = 1, bufferView = 2 } }
            } },
            // Uma borda livre indica uma superfície aberta, como um painel ou um piso.
            materials = new[] { new {
                doubleSided = mesh.Incidence.Values.Any(faces => faces.Count != 2),
                pbrMetallicRoughness = new { metallicFactor = 0, roughnessFactor = .72 }
            } },
            buffers = new[] { new { byteLength = length } },
            bufferViews = new object[]
            {
                new { buffer = 0, byteLength = indexStart, byteStride = 48, target = 34962 },
                new { buffer = 0, byteOffset = indexStart, byteLength = editStart - indexStart, target = 34963 },
                new { buffer = 0, byteOffset = editStart, byteLength = length - editStart }
            },
            accessors = new object[]
            {
                new { bufferView = 0, byteOffset = 0, componentType = 5126, count, type = "VEC3", min = XYZ(mesh.MinPoint), max = XYZ(mesh.MaxPoint) },
                new { bufferView = 0, byteOffset = 12, componentType = 5126, count, type = "VEC3" },
                new { bufferView = 0, byteOffset = 24, componentType = 5126, count, type = "VEC2" },
                new { bufferView = 0, byteOffset = 32, componentType = 5126, count, type = "VEC4" },
                new { bufferView = 1, componentType = 5125, count = geo.Indices.Length, type = "SCALAR" }
            }
        });
        int jsonLength = (json.Length + 3) & ~3;
        int total = 28 + jsonLength + length;
        if (total > AssetPayload.FileLimit) throw new InvalidDataException("O GLB ultrapassa 32 MiB.");
        using var output = new MemoryStream(total);
        using var glb = new BinaryWriter(output);
        glb.Write(0x46546c67); glb.Write(2); glb.Write(total); glb.Write(jsonLength); glb.Write(0x4e4f534a);
        glb.Write(json);
        while ((output.Length & 3) != 0) glb.Write((byte)' ');
        glb.Write(length); glb.Write(0x004e4942);
        bin.WriteTo(output);
        return output.ToArray();
    }

    public static ModelingMesh? Decode(byte[] glb) => ReadGlb(glb, false, out _);

    public static ModelingMesh? ReadGlb(byte[] glb, bool import, out bool editable)
    {
        ModelInfo.Inspect(glb);
        int size = ReadInt32LittleEndian(glb.AsSpan(12));
        var json = JsonNode.Parse(glb.AsSpan(20, size))!.AsObject();
        editable = false;
        if (json["asset"].S("generator") != "Somnium Modeler" || json.A("nodes").Count != 1 ||
            json.A("animations").Count != 0 || json.A("skins").Count != 0 ||
            json["meshes"] is not JsonArray { Count: 1 } meshes ||
            meshes[0]?["extras"] is not JsonObject extras || extras["somniumModeling"] is not JsonObject meta)
            return import ? SceneRenderer.ImportStaticMesh(json, glb.AsMemory(28 + size, ReadInt32LittleEndian(glb.AsSpan(20 + size)))) : null;
        editable = true;
        static InvalidDataException Invalid() => new("A topologia editável do GLB está incompleta ou corrompida.");
        static int Integer(JsonNode? n) => n is JsonValue v && v.TryGetValue<int>(out int i) ? i : throw Invalid();
        int view = Integer(meta["bufferView"]);
        if (Integer(meta["version"]) != 1 || (uint)view >= json.A("bufferViews").Count)
            throw Invalid();
        var node = json.A("bufferViews")[view] as JsonObject ?? throw Invalid();
        int offset = Integer(node["byteOffset"]), bytes = Integer(node["byteLength"]);
        int baseOffset = 28 + size;
        int length = ReadInt32LittleEndian(glb.AsSpan(baseOffset - 8));
        if (Integer(node["buffer"]) != 0 || offset < 0 || bytes < 12 || offset > length - bytes) throw Invalid();
        int end = baseOffset + offset + bytes, at = baseOffset + offset;
        int Read()
        {
            if (at > end - 4) throw Invalid();
            at += 4;
            return ReadInt32LittleEndian(glb.AsSpan(at - 4, 4));
        }
        float Scalar() => BitConverter.Int32BitsToSingle(Read());
        int n = Read(), m = Read(), smooth = Read();
        if (n is < 3 or > ModelingMesh.MaxPoints || m is < 1 or > ModelingMesh.MaxFaces ||
            smooth is not (0 or 1) || 12 * n + 20 * m > end - at) throw Invalid();
        Vector3[] points = new Vector3[n];
        for (int i = 0; i < n; i++) points[i] = new(Scalar(), Scalar(), Scalar());
        var faces = new ModelingFace[m];
        int limit = ModelingMesh.MaxCorners;
        for (int f = 0; f < m; ++f)
        {
            int count = Read(), rgb = Read();
            if (count is < 3 or > ModelingMesh.MaxSides || (limit -= count) < 0 || rgb is < 0 or > 0xffffff) throw Invalid();
            var loop = new int[count];
            for (int k = 0; k < count; k++) loop[k] = Read();
            faces[f] = new(loop, rgb);
        }
        if (at != end) throw Invalid();
        return new(points, faces, smooth != 0);
    }

    public static ModelingMesh Open(string path, int tint) => Open(path, tint, out _);
    public static ModelingMesh Open(string path, int tint, out bool editable)
    {
        if (Path.GetExtension(path).Equals(".gltf", StringComparison.OrdinalIgnoreCase))
            return ReadGlb(GltfConverter.Read(path), true, out editable)!;
        if (new FileInfo(path).Length > AssetPayload.FileLimit) throw new InvalidDataException("O arquivo excede 32 MiB.");
        var bytes = File.ReadAllBytes(path);
        editable = false;
        return Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".obj" => ReadObj(bytes, tint),
            ".fbx" => ReadGlb(FbxConverter.Convert(bytes), true, out editable)!,
            ".glb" => ReadGlb(bytes, true, out editable)!,
            _ => throw new InvalidDataException("Selecione um arquivo OBJ, FBX, GLB ou glTF estático.")
        };
    }

    // O importador comum valida referências e a triangulação. Aqui recuperamos
    // os índices originais em vez de unir posições iguais em superfícies distintas.
    static ModelingMesh ReadObj(byte[] bytes, int tint)
    {
        ObjConverter.Convert(bytes);
        using var input = new StreamReader(new MemoryStream(bytes), new UTF8Encoding(false, true));
        var points = new List<Vector3>();
        var faces = new List<ModelingFace>();
        int corners = 0;
        while (input.ReadLine() is { } line)
        {
            int comment = line.IndexOf('#');
            if (comment >= 0) line = line[..comment];
            string[] words = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) continue;
            if (words[0] == "v")
            {
                float F(int i) => float.Parse(words[i], NumberStyles.Float, CultureInfo.InvariantCulture);
                points.Add(new(F(1), F(2), F(3)));
            }
            if (words[0] == "f")
            {
                var ids = new List<int>();
                foreach (var word in words.Skip(1))
                {
                    int i = int.Parse(word.Split('/')[0], NumberStyles.Integer, CultureInfo.InvariantCulture);
                    ids.Add(i < 0 ? points.Count + i : i - 1);
                }
                if (ids[0] == ids[^1]) ids.RemoveAt(ids.Count - 1);
                faces.Add(new(ids.ToArray(), tint & 0xffffff));
                corners += ids.Count;
            }
            if (points.Count > ModelingMesh.MaxPoints || faces.Count > ModelingMesh.MaxFaces || corners > ModelingMesh.MaxCorners)
                throw new InvalidDataException("O OBJ é grande demais para edição.");
        }
        return ModelingMesh.Compact(points, faces, false);
    }
}
