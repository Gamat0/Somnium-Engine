// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text;

namespace Somnium.Windows;

// OBJ é convertido em memória para o mesmo glTF binário usado pelo runtime.
// Nenhuma referência mtllib ou textura externa é aberta pelo importador.
internal static class ObjConverter
{
    readonly record struct Corner(Vector3 Position, Vector3 Normal, Vector2 Uv);

    public static byte[] Convert(byte[] source)
    {
        var positions = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        using var input = new StreamReader(new MemoryStream(source), new UTF8Encoding(false, true));
        using var bin = new MemoryStream();
        using var writer = new BinaryWriter(bin, Encoding.UTF8, true);
        Vector3 min = new(float.PositiveInfinity), max = new(float.NegativeInfinity);
        int line = 0;
        InvalidDataException Error(string reason) => new($"OBJ na linha {line}. {reason}");

        float Scalar(string text)
        {
            if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float n) ||
                !float.IsFinite(n) || MathF.Abs(n) > 1e9f) throw Error("Número inválido ou fora da faixa.");
            return n;
        }

        int Index(string text, int count)
        {
            if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i) || i == 0 || i > count || i < -count)
                throw Error("Índice de vértice, UV ou normal inválido.");
            return i < 0 ? count + i : i - 1;
        }

        Corner Parse(string value)
        {
            var parts = value.Split('/');
            if (parts.Length > 3) throw Error("Referência de vértice inválida.");
            var p = positions[Index(parts[0], positions.Count)];
            var uv = parts.Length >= 2 && parts[1].Length > 0 ? uvs[Index(parts[1], uvs.Count)] : Vector2.Zero;
            var n = parts.Length >= 3 && parts[2].Length > 0 ? normals[Index(parts[2], normals.Count)] : Vector3.Zero;
            return new(p, n, uv);
        }

        void Add(Corner vertex, Vector3 faceNormal)
        {
            var p = vertex.Position;
            var n = vertex.Normal == Vector3.Zero ? faceNormal : vertex.Normal;
            min = Vector3.Min(min, p);
            max = Vector3.Max(max, p);
            writer.Write(p.X); writer.Write(p.Y); writer.Write(p.Z);
            writer.Write(n.X); writer.Write(n.Y); writer.Write(n.Z);
            writer.Write(vertex.Uv.X); writer.Write(vertex.Uv.Y);
        }

        void Triangle(Corner a, Corner b, Corner c)
        {
            var n = Vector3.Cross(b.Position - a.Position, c.Position - a.Position);
            if (n.LengthSquared() <= 1e-24f) throw Error("A face tem vértices coincidentes ou colineares.");
            n = Vector3.Normalize(n);
            Add(a, n); Add(b, n); Add(c, n);
            if (bin.Length > AssetPayload.FileLimit - 2048) throw Error("O GLB convertido excede 32 MiB.");
        }

        while (input.ReadLine() is { } raw)
        {
            line++;
            if (raw.Length > 131072) throw Error("Linha muito extensa.");
            int comment = raw.IndexOf('#');
            if (comment >= 0) raw = raw[..comment];
            string[] parts = raw.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) continue;
            switch (parts[0])
            {
                case "v":
                case "vn":
                    if (parts.Length < 4) throw Error("São necessárias três coordenadas.");
                    var vector = new Vector3(Scalar(parts[1]), Scalar(parts[2]), Scalar(parts[3]));
                    if (parts[0] == "v") positions.Add(vector);
                    else normals.Add(vector.LengthSquared() > 1e-20f ? Vector3.Normalize(vector) : Vector3.Zero);
                    break;
                case "vt":
                    if (parts.Length < 2) throw Error("UV ausente.");
                    uvs.Add(new(Scalar(parts[1]), parts.Length > 2 ? 1 - Scalar(parts[2]) : 0));
                    break;
                case "f":
                    if (parts.Length < 4 || parts.Length > 513) throw Error("Cada face deve ter entre 3 e 512 vértices.");
                    if (parts.Length == 4) Triangle(Parse(parts[1]), Parse(parts[2]), Parse(parts[3]));
                    else Triangulate(parts.Skip(1).Select(Parse).ToList(), Triangle, Error);
                    break;
            }
        }
        if (bin.Length == 0) throw new InvalidDataException("Nenhuma face encontrada no OBJ.");
        return Pack(bin, min, max);
    }

    // Corte de orelhas na projeção dominante. Mantém a ordem das faces e
    // evita os triângulos externos que um leque cria em polígonos côncavos.
    static void Triangulate(List<Corner> corners, Action<Corner, Corner, Corner> triangle, Func<string, Exception> error)
    {
        if (corners.Count > 3 && corners[^1].Position == corners[0].Position) corners.RemoveAt(corners.Count - 1);
        Vector3 normal = Vector3.Zero;
        for (int i = 1; i < corners.Count - 1; i++)
            normal += Vector3.Cross(corners[i].Position - corners[0].Position, corners[i + 1].Position - corners[0].Position);
        var n = Vector3.Abs(normal);
        Vector2 Project(Vector3 p) => n.X > n.Y && n.X > n.Z ? new(p.Y, p.Z) : n.Y > n.Z ? new(p.X, p.Z) : new(p.X, p.Y);
        static double Cross(Vector2 a, Vector2 b, Vector2 c) =>
            (double)(b.X - a.X) * (c.Y - a.Y) - (double)(b.Y - a.Y) * (c.X - a.X);

        var points = corners.Select(c => Project(c.Position)).ToList();
        double area = 0;
        for (int i = 1; i < points.Count - 1; i++) area += Cross(points[0], points[i], points[i + 1]);
        if (area == 0) throw error("Polígono sem área.");
        int sign = Math.Sign(area);
        while (points.Count > 3)
        {
            bool cut = false;
            for (int i = 0; i < points.Count; i++)
            {
                int a = (i + points.Count - 1) % points.Count, b = (i + 1) % points.Count;
                if (sign * Cross(points[a], points[i], points[b]) <= 0) continue;
                bool contains = false;
                for (int k = 0; k < points.Count; k++)
                {
                    if (k == a || k == b || k == i) continue;
                    var p = points[k];
                    if (sign * Cross(points[a], points[i], p) >= 0 && sign * Cross(points[i], points[b], p) >= 0 &&
                        sign * Cross(points[b], points[a], p) >= 0) { contains = true; break; }
                }
                if (contains) continue;
                triangle(corners[a], corners[i], corners[b]);
                points.RemoveAt(i);
                corners.RemoveAt(i);
                cut = true;
                break;
            }
            if (!cut) throw error("Não foi possível triangular uma face. Verifique cruzamentos e vértices duplicados.");
        }
        triangle(corners[0], corners[1], corners[2]);
    }

    static byte[] Pack(MemoryStream bin, Vector3 min, Vector3 max)
    {
        int length = (int)bin.Length;
        int count = length / 32;
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(new
        {
            asset = new { version = "2.0", generator = "Somnium" },
            scene = 0,
            scenes = new[] { new { nodes = new[] { 0 } } },
            nodes = new[] { new { mesh = 0 } },
            meshes = new[] { new { primitives = new[] { new { attributes = new { POSITION = 0, NORMAL = 1, TEXCOORD_0 = 2 }, mode = 4, material = 0 } } } },
            materials = new[] { new { pbrMetallicRoughness = new { metallicFactor = 0, roughnessFactor = .7 } } },
            buffers = new[] { new { byteLength = length } },
            bufferViews = new[] { new { buffer = 0, byteLength = length, byteStride = 32, target = 34962 } },
            accessors = new object[]
            {
                new { bufferView = 0, byteOffset = 0, componentType = 5126, count, type = "VEC3",
                    min = new[] {min.X, min.Y, min.Z}, max = new[] {max.X, max.Y, max.Z} },
                new { bufferView = 0, byteOffset = 12, componentType = 5126, count, type = "VEC3" },
                new { bufferView = 0, byteOffset = 24, componentType = 5126, count, type = "VEC2" }
            }
        });
        int jsonLength = (json.Length + 3) & ~3;
        int total = 28 + jsonLength + length;
        using var output = new MemoryStream(total);
        using var writer = new BinaryWriter(output);
        writer.Write(0x46546c67); writer.Write(2); writer.Write(total);
        writer.Write(jsonLength); writer.Write(0x4e4f534a); writer.Write(json);
        while ((output.Length & 3) != 0) writer.Write((byte)' ');
        writer.Write(length); writer.Write(0x004e4942);
        bin.WriteTo(output);
        return output.ToArray();
    }
}
