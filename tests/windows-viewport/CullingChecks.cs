// SPDX-License-Identifier: MIT
using System.Text;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    // Um triângulo +Z em um nó espelhado. O mesmo recurso pode aparecer
    // com faces distintas na cena sem modificar seu material interno.
    static string FaceModel(bool doubleSided)
    {
        string json = """
            {"asset":{"version":"2.0"},"scenes":[{"nodes":[0]}],"nodes":[{"mesh":0,"scale":[-1,1,1]}],
             "buffers":[{"byteLength":36}],"bufferViews":[{"buffer":0,"byteLength":36}],
             "accessors":[{"bufferView":0,"componentType":5126,"count":3,"type":"VEC3","min":[-1,-1,0],"max":[1,1,0]}],
             "materials":[{"extensions":{"KHR_materials_unlit":{}}}],"extensionsUsed":["KHR_materials_unlit"],
             "meshes":[{"primitives":[{"attributes":{"POSITION":0},"material":0}]}]}
            """;
        if (doubleSided) json = json.Replace("\"extensions\":", "\"doubleSided\":true,\"extensions\":");
        json = json.PadRight((json.Length + 3) & ~3);
        using var data = new MemoryStream();
        using var writer = new BinaryWriter(data);
        writer.Write(0x46546c67); writer.Write(2); writer.Write(28 + json.Length + 36);
        writer.Write(json.Length); writer.Write(0x4e4f534a); writer.Write(Encoding.ASCII.GetBytes(json));
        writer.Write(36); writer.Write(0x004e4942);
        foreach (float n in new float[] { -1, -1, 0, 1, -1, 0, 0, 1, 0 }) writer.Write(n);
        return "data:model/gltf-binary;base64," + Convert.ToBase64String(data.ToArray());
    }

    void CullingChecks()
    {
        int before = assertions;
        var renderer = gpu!;
        var mesh = new JsonObject { ["shape"] = "box", ["color"] = "#ffffff", ["unlit"] = true };
        var parent = new JsonObject { ["id"] = "P" };
        var obj = new JsonObject { ["id"] = "M", ["parent"] = "P", ["mesh"] = mesh };
        var level = new JsonObject { ["mode"] = "3D", ["background"] = "#000000", ["entities"] = new JsonArray(parent, obj) };
        var file = new JsonObject { ["id"] = "glb", ["kind"] = "model", ["data"] = FaceModel(false) };
        var doc = new JsonObject { ["assets"] = new JsonArray(file) };
        var lens = new JsonObject { ["camera"] = new JsonObject { ["projection"] = "perspective" } };
        void Sample(float z, bool visible, string label, float x = 0)
        {
            lens["position"] = Coordinates(new(x, 0, z));
            lens["rotation"] = Coordinates(new(0, z < 0 ? 180 : 0, 0));
            renderer.Render(doc, level, 0, cameraOverride: lens);
            using var frame = renderer.Capture();
            int cx = frame.Width / 2, cy = frame.Height / 2;
            Color pixel = frame.GetPixel(cx, cy);
            Check((pixel.G > 100) == visible, $"{label} · cor {pixel}");
            Check((renderer.Pick(cx, cy, true) == "M") == visible, label + " · seleção por raio");
        }
        foreach (string shape in new[] { "box", "crystal", "sphere", "capsule", "cone", "cylinder", "torus" })
        {
            mesh["shape"] = shape;
            float x = shape == "torus" ? .455f : .011f;
            Sample(2, true, shape + " por fora", x);
            Sample(0, false, shape + " por dentro", x);
        }
        mesh["shape"] = "box";
        parent["scale"] = Coordinates(new(-1, 1, 1));
        Sample(2, true, "Frente sob pai espelhado");
        Sample(0, false, "Interior sob pai espelhado");
        mesh["cullFace"] = "none"; Sample(0, true, "Ambas as faces");
        mesh["cullFace"] = "front"; Sample(0, true, "Faces traseiras");
        level["mode"] = "2D";
        mesh["cullFace"] = "back"; Sample(0, false, "Opção explícita em 2D");
        mesh.Remove("cullFace"); Sample(0, true, "Padrão 2D");
        level["mode"] = "3D";
        foreach (string shape in new[] { "plane", "sprite", "circle" })
        {
            mesh["shape"] = shape;
            Sample(-2, true, "Verso de " + shape, .012f);
        }
        mesh["cullFace"] = "front";
        Sample(2, false, "Frente descartada");
        Sample(-2, true, "Verso preservado");
        mesh.Remove("cullFace");
        mesh["shape"] = "terrain";
        obj["terrain"] = new JsonObject { ["detail"] = 8, ["height"] = 0 };
        obj["rotation"] = Coordinates(new(90, 0, 0));
        Sample(2, true, "Terreno visto de cima", .02f);
        Sample(-2, false, "Terreno visto de baixo", .02f);
        obj.Remove("rotation"); obj.Remove("terrain");
        mesh["shape"] = "model"; mesh["asset"] = "glb";
        Sample(2, true, "GLB com duas reflexões");
        parent.Remove("scale");
        Sample(2, true, "GLB com nó espelhado");
        Sample(-2, false, "GLB sem doubleSided");
        mesh["cullFace"] = "none"; Sample(-2, true, "Substituição do material do GLB");
        mesh.Remove("cullFace"); Sample(-2, false, "Restaurar padrão do GLB em cache");
        file["data"] = FaceModel(true);
        Sample(-2, true, "GLB de duas faces");
        mesh["cullFace"] = "back"; Sample(-2, false, "Uma face em GLB originalmente duplo");
        Console.WriteLine($"{assertions - before} verificações de faces por pixel e por seleção");
        SolarShadowChecks.Run(renderer, Check);
        SpotConeChecks.Run(renderer, Check);
    }
}
