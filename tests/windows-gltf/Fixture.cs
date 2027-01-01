// SPDX-License-Identifier: MIT
using System.Text;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    static (JsonObject Doc, byte[] Bin) Unpack(byte[] glb)
    {
        int jsonSize = ReadInt32LittleEndian(glb.AsSpan(12));
        var doc = JsonNode.Parse(glb.AsSpan(20, jsonSize))!.AsObject();
        return (doc, glb[(28 + jsonSize)..]);
    }

    static byte[] Slice(JsonNode? view, byte[] block)
    {
        int from = view?["byteOffset"]?.GetValue<int>() ?? 0;
        return block.AsSpan(from, view!["byteLength"]!.GetValue<int>()).ToArray();
    }

    static byte[] ImageBytes(int slot)
    {
        using var tile = new Bitmap(96, 96);
        for (int y = 0; y < tile.Height; ++y)
            for (int x = 0; x < tile.Width; ++x)
            {
                bool alt = ((x / 12) + (y / 12)) % 2 == 0;
                float dx = (x % 12 - 5.5f) / 6, dy = (y % 12 - 5.5f) / 6;
                bool rim = dx * dx + dy * dy > .8;
                tile.SetPixel(x, y, slot switch
                {
                    0 => alt ? Color.FromArgb(206, 245, 248) : Color.FromArgb(255, 224, 184),
                    1 => rim ? Color.FromArgb((int)(128+57*dx), (int)(128+57*dy), 235) : Color.FromArgb(128,128,255),
                    2 => alt ? Color.FromArgb(255,196,42) : Color.FromArgb(255,108,95),
                    3 => rim ? Color.FromArgb(140,140,140) : Color.White,
                    _ => rim ? Color.FromArgb(234,145,71) : Color.FromArgb(24,31,70)
                });
            }
        using var data = new MemoryStream();
        tile.Save(data, slot is 0 or 3 ? ImageFormat.Jpeg : ImageFormat.Png);
        return data.ToArray();
    }

    // Distribui as views de uma amostra independente por três buffers,
    // com bytes extras no fim para testar o realinhamento no GLB final.
    static (JsonObject Doc, byte[][] Chunks, byte[][] Images) FlagFiles()
    {
        var (doc, original) = Unpack(new GlbFixture().Flag().Bytes());
        Directory.CreateDirectory("fonte/mapas da ilha");
        var streams = new[] { new MemoryStream(), new MemoryStream(), new MemoryStream() };
        var views = doc.A("bufferViews");
        var chunks = views.Select(view => Slice(view, original)).ToArray();
        void Put(int i, JsonObject view, byte[] bytes)
        {
            var dest = streams[i];
            while ((dest.Position & 3) != 0) dest.WriteByte(0);
            view["buffer"] = i;
            view["byteOffset"] = (int)dest.Position;
            view["byteLength"] = bytes.Length;
            dest.Write(bytes);
        }
        for (int i = 0; i < views.Count; ++i)
            Put(i % 3, views[i]!.AsObject(), chunks[i]);
        var images = Enumerable.Range(0, 5).Select(ImageBytes).ToArray();
        File.WriteAllBytes("fonte/mapas da ilha/Linho âmbar.jpg", images[0]);
        File.WriteAllBytes("fonte/normal.png", images[1]);
        var imageView = new JsonObject();
        Put(1, imageView, images[3]);
        views.Add(imageView);
        JsonArray sources = [];
        for (int i = 0; i < streams.Length; ++i)
        {
            using var stream = streams[i];
            stream.WriteByte((byte)(10 + i));
            var bytes = stream.ToArray();
            string uri;
            if (i == 0)
            {
                File.WriteAllBytes("fonte/vértices.bin", bytes);
                uri = "./v%C3%A9rtices.bin";
            }
            else if (i == 1)
            {
                File.WriteAllBytes("fonte/outros dados.bin", bytes);
                uri = "outros%20dados.bin";
            }
            else uri = "data:application/gltf-buffer;base64," + Convert.ToBase64String(bytes);
            sources.Add(new JsonObject { ["byteLength"] = bytes.Length, ["uri"] = uri });
        }
        doc["buffers"] = sources;
        File.WriteAllText("fonte/geometria.gltf", doc.ToJsonString());
        doc["images"] = new JsonArray(
            new JsonObject { ["name"] = "Linho", ["uri"] = "mapas%20da%20ilha/Linho%20%C3%A2mbar.jpg" },
            new JsonObject { ["uri"] = "./normal.png", ["mimeType"] = "image/png" },
            new JsonObject { ["uri"] = "data:image/png;base64," + Convert.ToBase64String(images[2]) },
            new JsonObject { ["bufferView"] = views.Count - 1, ["mimeType"] = "image/jpeg" },
            new JsonObject { ["uri"] = "data:image/png," + string.Concat(images[4].Select(b => "%" + b.ToString("X2"))) },
            new JsonObject { ["uri"] = "./normal.png" });
        doc["samplers"] = new JsonArray(new JsonObject { ["wrapS"] = 10497, ["wrapT"] = 10497 });
        var textures = new JsonArray();
        for (int i = 0; i < 5; i++) textures.Add(new JsonObject { ["source"] = i, ["sampler"] = 0 });
        doc["textures"] = textures;
        doc["materials"] = new JsonArray(new JsonObject
        {
            ["name"] = "Linho quente", ["emissiveFactor"] = new JsonArray(.31f, .21f, .14f),
            ["normalTexture"] = new JsonObject { ["index"] = 1, ["scale"] = .65f },
            ["occlusionTexture"] = new JsonObject { ["index"] = 3, ["strength"] = .45f },
            ["emissiveTexture"] = new JsonObject { ["index"] = 4 },
            ["pbrMetallicRoughness"] = new JsonObject
            {
                ["metallicFactor"] = .3f, ["roughnessFactor"] = .9f,
                ["baseColorTexture"] = new JsonObject { ["index"] = 0, ["texCoord"] = 0 },
                ["metallicRoughnessTexture"] = new JsonObject { ["index"] = 2 }
            }
        });
        doc["extras"] = new JsonObject { ["autor"] = "Somnium", ["uri"] = "metadado" };
        File.WriteAllText("fonte/tecido.GLTF", doc.ToJsonString(), new UTF8Encoding(true));
        return (doc, chunks, images);
    }

    static (JsonObject Doc, byte[] Bin) Triangle()
    {
        var bytes = new byte[39];
        float[] p = [0,1,0, -1,-1,0, 1,-1,0];
        for (int i = 0; i < 9; ++i) WriteSingleLittleEndian(bytes.AsSpan(i*4), p[i]);
        bytes[37] = 1;
        bytes[38] = 2;
        File.WriteAllBytes("fonte/base.bin", bytes);
        File.WriteAllBytes("externa/base.bin", bytes);
        var doc = JsonNode.Parse("""
        {
            "asset":{"version":"2.0"},
            "buffers":[{"uri":"base.bin","byteLength":39}],
            "bufferViews":[{"buffer":0,"byteLength":36},{"buffer":0,"byteOffset":36,"byteLength":3}],
            "accessors":[{"bufferView":0,"type":"VEC3","componentType":5126,"count":3,"min":[-1,-1,0],"max":[1,1,0]},
                         {"bufferView":1,"type":"SCALAR","componentType":5121,"count":3}],
            "meshes":[{"primitives":[{"attributes":{"POSITION":0},"indices":1}]}],
            "nodes":[{"mesh":0}]
        }
        """)!.AsObject();
        File.WriteAllText("fonte/triângulo.gltf", doc.ToJsonString());
        return (doc, bytes);
    }
}
