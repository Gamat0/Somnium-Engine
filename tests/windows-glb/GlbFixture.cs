// SPDX-License-Identifier: MIT
global using System.Numerics;
global using System.Text.Json;
global using System.Text.Json.Nodes;
using System.Runtime.InteropServices;

namespace Somnium.Windows;

internal sealed class GlbFixture
{
    readonly MemoryStream bin = new();
    readonly JsonArray views = [], accessors = [], animations = [];
    public readonly JsonObject Document;

    public GlbFixture()
    {
        Document = new JsonObject
        {
            ["asset"] = new JsonObject { ["version"] = "2.0", ["generator"] = "Somnium tests" },
            ["scene"] = 0, ["accessors"] = accessors, ["bufferViews"] = views, ["animations"] = animations,
            ["materials"] = new JsonArray(new JsonObject
            {
                ["extensions"] = new JsonObject { ["KHR_materials_unlit"] = new JsonObject() }
            }),
            ["extensionsUsed"] = new JsonArray("KHR_materials_unlit")
        };
    }

    int View(ReadOnlySpan<byte> bytes)
    {
        while ((bin.Position & 3) != 0) bin.WriteByte(0);
        int start = (int)bin.Position;
        bin.Write(bytes);
        views.Add(new JsonObject { ["buffer"] = 0, ["byteOffset"] = start, ["byteLength"] = bytes.Length });
        return views.Count - 1;
    }

    int Add(ReadOnlySpan<byte> bytes, string type, int component, int count, bool normalized = false)
    {
        var a = new JsonObject
        {
            ["bufferView"] = View(bytes), ["componentType"] = component, ["count"] = count, ["type"] = type
        };
        if (normalized) a["normalized"] = true;
        accessors.Add(a);
        return accessors.Count - 1;
    }

    int Floats(string type, params float[] values)
    {
        int width = type switch { "MAT4" => 16, "VEC4" => 4, "VEC3" => 3, "VEC2" => 2, _ => 1 };
        return Add(MemoryMarshal.AsBytes(values.AsSpan()), type, 5126, values.Length / width);
    }

    int Sparse(int count, byte[] indices, params float[] values)
    {
        var a = new JsonObject
        {
            ["count"] = count, ["componentType"] = 5126, ["type"] = "VEC3",
            ["sparse"] = new JsonObject
            {
                ["count"] = indices.Length,
                ["indices"] = new JsonObject { ["bufferView"] = View(indices), ["componentType"] = 5121 },
                ["values"] = new JsonObject { ["bufferView"] = View(MemoryMarshal.AsBytes(values.AsSpan())) }
            }
        };
        accessors.Add(a);
        return accessors.Count - 1;
    }

    public byte[] Bytes()
    {
        while ((bin.Length & 3) != 0) bin.WriteByte(0);
        Document["buffers"] = new JsonArray(new JsonObject { ["byteLength"] = (int)bin.Length });
        var json = JsonSerializer.SerializeToUtf8Bytes(Document);
        int padded = (json.Length + 3) & ~3;
        using var output = new MemoryStream();
        using var w = new BinaryWriter(output);
        w.Write(0x46546c67);
        w.Write(2);
        w.Write(28 + padded + (int)bin.Length);
        w.Write(padded);
        w.Write(0x4e4f534a);
        w.Write(json);
        while ((output.Length & 3) != 0) w.Write((byte)' ');
        w.Write((int)bin.Length);
        w.Write(0x004e4942);
        bin.WriteTo(output);
        return output.ToArray();
    }

    void Clip(string name, params (int node, string path, int keys, int values, string interpolation)[] tracks)
    {
        JsonArray samplers = [], channels = [];
        foreach (var (node, path, keys, values, interpolation) in tracks)
        {
            channels.Add(new JsonObject
            {
                ["sampler"] = samplers.Count,
                ["target"] = new JsonObject { ["node"] = node, ["path"] = path }
            });
            samplers.Add(new JsonObject { ["input"] = keys, ["output"] = values, ["interpolation"] = interpolation });
        }
        animations.Add(new JsonObject { ["name"] = name, ["samplers"] = samplers, ["channels"] = channels });
    }

    public JsonObject Mesh => Document["meshes"]![0]!.AsObject();
    public JsonObject Primitive => Mesh["primitives"]![0]!.AsObject();
    public JsonObject Attributes => Primitive["attributes"]!.AsObject();
    public JsonObject Item(int index) => Document["nodes"]![index]!.AsObject();
    public JsonObject Skin => Document["skins"]![0]!.AsObject();
    public JsonObject Access(JsonNode? index) => accessors[index!.GetValue<int>()]!.AsObject();

    // Bandeira sintética com costura, sete ossos, pesos inteiros normalizados,
    // dobras locais e dois clipes. Todos os dados são gerados neste teste.
    public GlbFixture Flag()
    {
        const int nx = 96, ny = 60, count = (nx + 1) * (ny + 1), bones = 7;
        const float width = 2.6f, height = 1.62f;
        var xy = new float[count * 3];
        var uv = new float[count * 2];
        var cloth = new float[xy.Length];
        var tint = new byte[count * 4];
        var ids = new byte[count * 4];
        var weights = new ushort[count * 4];
        var indices = new List<ushort>();
        for (int j = 0; j <= ny; j++)
            for (int i = 0; i <= nx; i++)
            {
                float u = i / (float)nx, v = j / (float)ny;
                int k = i + j * (nx + 1);
                float x = (u - .5f) * width, y = (v - .5f) * height;
                xy[k * 3] = x; xy[k * 3 + 1] = y;
                uv[2 * k] = u; uv[2 * k + 1] = 1 - v;
                cloth[k * 3 + 1] = MathF.Sin(u * 5 * MathF.PI) * .075f * u;
                cloth[k * 3 + 2] = MathF.Sin((u * 5 + v * .4f) * MathF.Tau) * (.03f + .08f * u);
                float joint = u * (bones - 1);
                int a = Math.Min((int)joint, bones - 2);
                ids[4 * k] = (byte)a;
                ids[4 * k + 1] = (byte)(a + 1);
                weights[4 * k] = (ushort)MathF.Round((1 - (joint - a)) * 65535);
                weights[4 * k + 1] = (ushort)(65535 - weights[4 * k]);
                var color = Vector3.Lerp(new(.04f, .08f, .3f), new(.016f, .46f, .52f), .7f * u + .3f * v);
                float radius = MathF.Sqrt(x * x + y * y);
                float star = MathF.Pow(MathF.Abs(x), .5f) + MathF.Pow(MathF.Abs(y), .5f);
                float ring = Math.Clamp((.052f - Math.Abs(radius - .46f)) / .03f, 0, 1);
                float edge = Math.Clamp((.043f - Math.Abs(Math.Abs(y) - .755f)) / .02f, 0, 1);
                color = Vector3.Lerp(color, new(1, .55f, .1f), Math.Max(ring, edge));
                float spark = Math.Clamp((.86f - star) * 12, 0, 1);
                float line = Math.Clamp((Math.Abs(x) - .64f) * 12, 0, 1) * Math.Clamp((.046f - Math.Abs(y)) * 40, 0, 1);
                color = Vector3.Lerp(color, new(.98f, .92f, .57f), Math.Max(spark, line));
                if (i == 0 || j == 0 || i == nx || j == ny) color *= .45f;
                tint[k * 4] = (byte)(color.X * 255);
                tint[k * 4 + 1] = (byte)(color.Y * 255);
                tint[k * 4 + 2] = (byte)(color.Z * 255);
                tint[k * 4 + 3] = 255;
                if (i == nx || j == ny) continue;
                int next = k + nx + 1;
                indices.AddRange([(ushort)k, (ushort)(k + 1), (ushort)next, (ushort)next, (ushort)(k + 1), (ushort)(next + 1)]);
            }
        int positions = Floats("VEC3", xy);
        Access(positions)["min"] = new JsonArray(-width * .5f, -height * .5f, 0);
        Access(positions)["max"] = new JsonArray(width * .5f, height * .5f, 0);
        int deltas = Floats("VEC3", cloth);
        Access(deltas)["min"] = new JsonArray(0, -.075f, -.11f);
        Access(deltas)["max"] = new JsonArray(0, .075f, .11f);
        var attr = new JsonObject
        {
            ["POSITION"] = positions, ["COLOR_0"] = Add(tint, "VEC4", 5121, count, true),
            ["TEXCOORD_0"] = Floats("VEC2", uv),
            ["JOINTS_0"] = Add(ids, "VEC4", 5121, count),
            ["WEIGHTS_0"] = Add(MemoryMarshal.AsBytes(weights.AsSpan()), "VEC4", 5123, count, true)
        };
        var primitive = new JsonObject
        {
            ["attributes"] = attr, ["material"] = 0,
            ["indices"] = Add(MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(indices)), "SCALAR", 5123, indices.Count),
            ["targets"] = new JsonArray(new JsonObject { ["POSITION"] = deltas })
        };
        Document["meshes"] = new JsonArray(new JsonObject
        {
            ["primitives"] = new JsonArray(primitive), ["weights"] = new JsonArray(0)
        });
        Document.Remove("extensionsUsed");
        Document["materials"] = new JsonArray(new JsonObject
        {
            ["pbrMetallicRoughness"] = new JsonObject { ["metallicFactor"] = 0, ["roughnessFactor"] = .82f }
        });
        var children = new JsonArray();
        var nodes = new JsonArray(new JsonObject { ["mesh"] = 0, ["skin"] = 0 },
            new JsonObject { ["name"] = "Armação", ["children"] = children });
        var bind = new Matrix4x4[bones];
        for (int i = 0; i < bones; i++)
        {
            float x = (i / (float)(bones - 1) - .5f) * width;
            children.Add(nodes.Count);
            nodes.Add(new JsonObject { ["name"] = $"Haste {i}", ["translation"] = new JsonArray(x, 0, 0) });
            bind[i] = Matrix4x4.CreateTranslation(-x, 0, 0);
        }
        Document["nodes"] = nodes;
        Document["skins"] = new JsonArray(new JsonObject
        {
            ["skeleton"] = 1, ["joints"] = children.DeepClone(),
            ["inverseBindMatrices"] = Add(MemoryMarshal.AsBytes(bind.AsSpan()), "MAT4", 5126, bones)
        });
        Document["scenes"] = new JsonArray(new JsonObject { ["nodes"] = new JsonArray(0, 1) });
        float[] time = Enumerable.Range(0, 17).Select(i => i * .125f).ToArray();
        int keys = Floats("SCALAR", time);
        Access(keys)["min"] = new JsonArray(0);
        Access(keys)["max"] = new JsonArray(2);
        foreach (int sign in new[] { 1, -1 })
        {
            var tracks = new List<(int, string, int, int, string)>();
            for (int i = 0; i < bones; i++)
            {
                float u = i / (float)(bones - 1);
                var move = new List<float>();
                var turn = new List<float>();
                foreach (float t in time)
                {
                    float angle = MathF.Tau * (t * .5f - u * .86f);
                    float bend = MathF.Sin(angle) * sign;
                    float tip = MathF.Cos(angle) * sign;
                    move.AddRange([(u - .5f) * width, bend * (.1f + .24f * u), tip * .45f]);
                    var q = Quaternion.CreateFromYawPitchRoll(-bend * .58f, 0, -tip * (.1f + .44f * u));
                    turn.AddRange([q.X, q.Y, q.Z, q.W]);
                }
                tracks.Add((i + 2, "translation", keys, Floats("VEC3", move.ToArray()), "LINEAR"));
                tracks.Add((i + 2, "rotation", keys, Floats("VEC4", turn.ToArray()), "LINEAR"));
            }
            var amplitude = time.Select(t => .52f + .35f * sign * MathF.Sin(MathF.Tau * t)).ToArray();
            tracks.Add((0, "weights", keys, Floats("SCALAR", amplitude), "LINEAR"));
            Clip(sign == 1 ? "Vento" : "Retorno", tracks.ToArray());
        }
        return this;
    }

    // Seis vértices em duas fileiras. O lado esquerdo permanece na raiz, o
    // direito segue a segunda articulação e a faixa central mistura as duas.
    public GlbFixture Strip(bool secondSet = false, bool invalidJoint = false, bool invalidSparse = false)
    {
        var positions = Floats("VEC3", -1, -.3f, 0, 0, -.3f, 0, 1, -.3f, 0, -1, .3f, 0, 0, .3f, 0, 1, .3f, 0);
        Access(positions)["min"] = new JsonArray(-1, -.3, 0);
        Access(positions)["max"] = new JsonArray(1, .3, 0);
        var normals = Floats("VEC3", 0,0,1, 0,0,1, .70710677f,.70710677f,0, 0,0,1, 0,0,1, 0,0,1);
        var joints = new byte[24];
        for (int i = 0; i < 6; i++) joints[i * 4 + 1] = 1;
        if (invalidJoint) joints[5 * 4 + 1] = 2;
        var attr = new JsonObject
        {
            ["POSITION"] = positions, ["NORMAL"] = normals,
            ["JOINTS_0"] = Add(joints, "VEC4", 5121, 6),
            ["WEIGHTS_0"] = Floats("VEC4", 1,0,0,0, .5f,.5f,0,0, 0,1,0,0, 1,0,0,0, .5f,.5f,0,0, 0,1,0,0),
            ["COLOR_0"] = Add([80,184,255,255, 39,230,170,255, 255,175,74,255,
                100,120,230,255, 145,249,245,255, 255,95,125,255], "VEC4", 5121, 6, true)
        };
        if (secondSet)
        {
            ushort[] extra = new ushort[24];
            extra[0] = 1;
            attr["JOINTS_1"] = Add(MemoryMarshal.AsBytes(extra.AsSpan()), "VEC4", 5123, 6);
            byte[] weight = new byte[24];
            weight[0] = 255;
            attr["WEIGHTS_1"] = Add(weight, "VEC4", 5121, 6, true);
        }
        int right = Sparse(6, [invalidSparse ? (byte)6 : (byte)5], .15f, .2f, 0);
        int tilt = Sparse(6, [5], 0, .5f, 0);
        int bottom = Floats("VEC3", 0,0,0, 0,0,0, .1f,-.1f,0, 0,0,0, 0,0,0, 0,0,0);
        var primitive = new JsonObject
        {
            ["attributes"] = attr, ["material"] = 0,
            ["indices"] = Add([0,1,3, 3,1,4, 1,2,4, 4,2,5], "SCALAR", 5121, 12),
            ["targets"] = new JsonArray(
                new JsonObject { ["POSITION"] = right, ["NORMAL"] = tilt },
                new JsonObject { ["POSITION"] = bottom })
        };
        Document["meshes"] = new JsonArray(new JsonObject
        {
            ["primitives"] = new JsonArray(primitive), ["weights"] = new JsonArray(1, 0)
        });
        Document["nodes"] = new JsonArray(
            new JsonObject { ["mesh"] = 0, ["skin"] = 0, ["weights"] = new JsonArray(0, 0), ["translation"] = new JsonArray(8, 3, 0) },
            new JsonObject { ["children"] = new JsonArray(2) },
            new JsonObject { ["translation"] = new JsonArray(.5f, 0, 0) });
        Document["scenes"] = new JsonArray(new JsonObject { ["nodes"] = new JsonArray(0, 1) });
        Document["skins"] = new JsonArray(new JsonObject
        {
            ["skeleton"] = 1, ["joints"] = new JsonArray(1, 2),
            ["inverseBindMatrices"] = Floats("MAT4",
                1,0,0,0, 0,1,0,0, 0,0,1,0, 0,0,0,1,
                1,0,0,0, 0,1,0,0, 0,0,1,0, -.5f,0,0,1)
        });
        int keys = Floats("SCALAR", 0, 1);
        int up = Floats("VEC3", .5f,0,0, .5f,1,0);
        int down = Floats("VEC3", .5f,0,0, .5f,-1,0);
        int rotation = Floats("VEC4", 0,0,0,1, 0,0,.70710677f,.70710677f);
        int scale = Floats("VEC3", 1,1,1, 2,.5f,1);
        int rise = Floats("SCALAR", 0,0, 1,.5f);
        Clip("Alta", (2, "translation", keys, up, "LINEAR"));
        Clip("Baixa", (2, "translation", keys, down, "LINEAR"));
        Clip("Giro", (2, "rotation", keys, rotation, "LINEAR"));
        Clip("Escala", (2, "scale", keys, scale, "LINEAR"));
        Clip("Relevo", (0, "weights", keys, rise, "LINEAR"));
        Clip("Misto", (2, "rotation", keys, rotation, "LINEAR"), (0, "weights", keys, rise, "LINEAR"));
        Clip("Degrau", (2, "translation", Floats("SCALAR", 0, .5f, 1),
            Floats("VEC3", .5f,0,0, .5f,1,0, .5f,0,0), "STEP"));
        Clip("Curva", (0, "weights", keys, Floats("SCALAR", 0,0, 0,0, 2,0, 0,0, 1,1, 0,0), "CUBICSPLINE"));
        Clip("Raiz", (1, "translation", keys, Floats("VEC3", 0,0,0, .5f,.5f,0), "LINEAR"));
        return this;
    }
}
