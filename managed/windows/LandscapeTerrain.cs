// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class LandscapeData
{
    public bool HasHeights => source["heights"] != null || !Elevation.SequenceEqual(original);
    internal void PreviewSurface(TerrainSurface originalSurface) => Surface = originalSurface.Copy(Detail);

    public static float[] Resample(float[]? values, int detail, float seed)
    {
        int side = detail + 1;
        if (values?.Length == side * side) return (float[])values.Clone();
        var result = new float[side * side];
        for (int z = 0; z <= detail; z++)
            for (int x = 0; x <= detail; x++)
                result[x + z * side] = Geometry.TerrainSample((float)x / detail - .5f, (float)z / detail - .5f, seed, values);
        return result;
    }

    float[] Baseline() => Recipe == null ? Resample(null, Detail, Seed) : TerrainGenerator.Generate(Detail, (int)Seed, Recipe);

    public void SetLayer(int layer, string color)
    {
        if (!Terrain || InStroke || Surface.Layers[layer] == color) return;
        Record(Capture());
        Surface.Layers[layer] = color;
    }

    public void PaintElevation()
    {
        if (!Terrain || InStroke) return;
        var before = Capture();
        static float Ramp(float lo, float hi, float h)
        {
            float t = Math.Clamp((h - lo) / (hi - lo), 0, 1);
            return t * t * (3 - 2 * t);
        }
        for (int i = 0; i < Elevation.Length; i++)
        {
            float h = Elevation[i];
            Surface.Brush(i, 1, 1);
            Surface.Brush(i, 0, Ramp(.06f, .22f, h));
            Surface.Brush(i, 2, Ramp(.36f, .62f, h));
            Surface.Brush(i, 3, Ramp(.57f, .81f, h));
        }
        if (!(before.Surface.Paint ?? []).SequenceEqual(Surface.Paint ?? [])) Record(before);
    }

    public void ReplaceTerrain(int detail, float seed, TerrainRecipe? recipe, float[] values, float width, float length,
        float height, bool solid, bool record = true)
    {
        if (!Terrain || InStroke) return;
        if (detail is < 2 or > 128 || values.Length != (detail + 1) * (detail + 1)
            || values.Any(x => !float.IsFinite(x) || Math.Abs(x) > 1e6f))
            throw new InvalidDataException("Mapa de alturas inválido.");
        var scale = new Vector3(width, Scale.Y, length);
        solid &= CanCollide;
        if (Detail == detail && Height == height && Solid == solid && Recipe == recipe && Seed == seed &&
            scale == Scale && values.AsSpan().SequenceEqual(Elevation)) return;
        if (record) Record(Capture());
        if (Detail != detail) Surface = Surface.Copy(detail);
        bool reset = Detail != detail || Seed != seed || Recipe != recipe;
        Scale = scale;
        Detail = detail;
        Seed = seed;
        Recipe = recipe;
        if (reset) procedural = Baseline();
        Height = height;
        Solid = solid;
        Elevation = (float[])values.Clone();
        Notice = "";
    }

    public void CommitTerrain(JsonObject entity)
    {
        var next = Result();
        if (entity["terrain"]?["group"] is JsonValue group) next["group"] = group.DeepClone();
        entity["terrain"] = next;
        entity["mesh"]!["color"] = Bottom;
        var scale = SceneData.Vec(entity["scale"], Vector3.One);
        if (Vector3.Abs(scale) != Scale)
            entity["scale"] = new JsonArray(MathF.CopySign(Scale.X, scale.X), scale.Y, MathF.CopySign(Scale.Z, scale.Z));
    }

    public JsonObject PreviewEntity() => new()
    {
        ["scale"] = new JsonArray(Scale.X, Scale.Y, Scale.Z),
        ["mesh"] = new JsonObject { ["shape"] = "terrain", ["color"] = Bottom },
        ["terrain"] = Result()
    };
}
