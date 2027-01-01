// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Text.Json.Nodes;

namespace Somnium.Windows;

internal sealed record TerrainRecipe(string Preset = "hills", double Frequency = 3, int Octaves = 5,
    double Persistence = .5, double Lacunarity = 2, double OffsetX = 0, double OffsetZ = 0,
    int Erosion = 0, int Terraces = 0)
{
    public TerrainRecipe Validated()
    {
        static double Limit(double value, double min, double max, double fallback = 0) =>
            double.IsFinite(value) ? Math.Clamp(value, min, max) : fallback;
        return this with
        {
            Preset = Preset is "mountains" or "dunes" or "island" or "flat" ? Preset : "hills",
            Frequency = Limit(Frequency, .125, 32, 3), Octaves = Math.Clamp(Octaves, 1, 8),
            Persistence = Limit(Persistence, 0, 1, .5), Lacunarity = Limit(Lacunarity, 1, 4, 2),
            OffsetX = Limit(OffsetX, -4096, 4096), OffsetZ = Limit(OffsetZ, -4096, 4096),
            Erosion = Math.Clamp(Erosion, 0, 24), Terraces = Terraces < 2 ? 0 : Math.Min(Terraces, 64)
        };
    }

    public JsonObject ToJson()
    {
        var r = Validated();
        return new()
        {
            ["preset"] = r.Preset, ["frequency"] = r.Frequency, ["octaves"] = r.Octaves,
            ["persistence"] = r.Persistence, ["lacunarity"] = r.Lacunarity,
            ["offsetX"] = r.OffsetX, ["offsetZ"] = r.OffsetZ,
            ["erosion"] = r.Erosion, ["terraces"] = r.Terraces
        };
    }

    public static TerrainRecipe FromJson(JsonNode? node)
    {
        if (node is not JsonObject obj) return new();
        double Read(string key, double fallback = 0) => obj[key] is JsonValue value &&
            double.TryParse(value.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double number)
            && double.IsFinite(number) ? number : fallback;
        int Integer(string key, int fallback = 0) => (int)Math.Clamp(Read(key, fallback), int.MinValue, int.MaxValue);
        return new TerrainRecipe(obj["preset"] is JsonValue preset ? preset.ToString() : "hills",
            Read("frequency", 3), Integer("octaves", 5), Read("persistence", .5), Read("lacunarity", 2),
            Read("offsetX"), Read("offsetZ"), Integer("erosion"), Integer("terraces")).Validated();
    }
}

internal static class TerrainGenerator
{
    static double Smooth(double a, double b, double x)
    {
        double t = Math.Clamp((x - a) / (b - a), 0, 1);
        return t * t * (3 - 2 * t);
    }
    static double Fade(double t) => t * t * t * (t * (t * 6 - 15) + 10);
    static double Gradient(uint seed, int i, int j, double x, double z)
    {
        uint h = unchecked(seed ^ ((uint)i * 0x9e3779b1u) ^ ((uint)j * 0x85ebca77u));
        h = unchecked((h ^ (h >> 16)) * 0x7feb352du);
        h = unchecked((h ^ (h >> 15)) * 0x846ca68bu);
        const double diag = .7071067811865476;
        return ((h ^ (h >> 16)) & 7) switch
        {
            0 => x, 1 => -x, 2 => z, 3 => -z,
            4 => (x + z) * diag, 5 => (x - z) * diag, 6 => (z - x) * diag, _ => (-x - z) * diag
        };
    }
    static double Noise(uint seed, double x, double z)
    {
        int i = (int)Math.Floor(x), j = (int)Math.Floor(z);
        x -= i; z -= j;
        double t = Fade(x);
        double a = Gradient(seed, i, j, x, z), b = Gradient(seed, i + 1, j, x - 1, z);
        double c = Gradient(seed, i, j + 1, x, z - 1), d = Gradient(seed, i + 1, j + 1, x - 1, z - 1);
        double low = a + t * (b - a), high = c + t * (d - c);
        return 1.4 * (low + Fade(z) * (high - low));
    }

    static double Sample(uint seed, TerrainRecipe r, int detail, int ix, int iz)
    {
        double x = ((r.OffsetX * detail + ix) / detail) * r.Frequency + 7.31;
        double z = ((r.OffsetZ * detail + iz) / detail) * r.Frequency - 4.63;
        // Deforme as coordenadas com duas frequências baixas para quebrar o alinhamento da grade.
        double warp = Noise(seed ^ 0x3ba1u, x * .47, z * .47);
        double drift = Noise(seed ^ 0x571du, x * .39, z * .39);
        double u = x + .56 * warp, v = z + .56 * drift;
        double sum = 0, weight = 0, ridges = 0, gain = 1, freq = r.Frequency;
        for (int k = 0; k < r.Octaves; ++k)
        {
            // Atenue as oitavas menores que um par de amostras antes de reamostrar.
            double w = k == 0 ? gain : gain * (1 - Smooth(.28, .60, freq / detail));
            if (w == 0) break;
            double n = Noise(seed + unchecked((uint)k * 7919u), u, v);
            double ridge = 1 - Math.Abs(n);
            sum += n * w; ridges += ridge * ridge * w; weight += w;
            (u, v) = ((.8 * u + .6 * v) * r.Lacunarity, (.8 * v - .6 * u) * r.Lacunarity);
            gain *= r.Persistence;
            freq *= r.Lacunarity;
        }
        double hills = sum / weight, crest = ridges / weight;
        double height = .46 + .62 * hills + .28 * warp;
        if (r.Preset == "mountains")
            height = .035 + .97 * crest * crest * (.72 + .28 * Smooth(-.4, .45, drift)) + .12 * hills;
        else if (r.Preset == "dunes")
        {
            double phase = 1.54 * (x + .29 * z) + .64 * warp + .16 * hills;
            double t = phase - Math.Floor(phase);
            double wave = t < .74 ? Smooth(0, .74, t) : 1 - Smooth(.74, 1, t);
            height = .17 + .11 * hills + .13 * drift + wave * (.39 + .14 * warp);
        }
        else if (r.Preset == "island")
        {
            double a = 2.0 * ix / detail - 1, b = 2.0 * iz / detail - 1;
            double radius = Math.Sqrt(a * a + b * b);
            double mask = 1 - Smooth(.38, .96, radius + .22 * drift * (1 - Smooth(.6, 1, radius)));
            height = mask * (.23 + .63 * crest * crest + .21 * hills + .10 * warp);
        }
        height = Math.Clamp(height, 0, 1);
        if (r.Terraces < 2) return height;
        double bands = height * r.Terraces, step = Math.Floor(bands);
        return (step + Smooth(.32, .68, bands - step)) / r.Terraces;
    }

    public static float[] Generate(int detail, int seed, TerrainRecipe recipe)
    {
        if (detail is < 2 or > 128) throw new ArgumentOutOfRangeException(nameof(detail));
        var r = recipe.Validated();
        int side = detail + 1;
        if (r.Preset == "flat") return new float[side * side];
        // Cada iteração só consulta a vizinhança imediata. A margem permite
        // gerar os blocos separadamente sem travar o relevo nas bordas.
        int pad = r.Erosion, stride = side + 2 * pad;
        var heights = new float[stride * stride];
        for (int z = 0; z < stride; z++)
            for (int x = 0; x < stride; x++)
                heights[x + z * stride] = (float)Sample(unchecked((uint)seed), r, detail, x - pad, z - pad);
        if (pad == 0) return heights;
        var next = new float[heights.Length];
        double talus = 1.15 / detail;
        double Flux(double d) => Math.Sign(d) * Math.Max(0, Math.Abs(d) - talus);
        for (int step = 1; step <= pad; ++step)
        {
            for (int z = step; z < stride - step; z++)
                for (int x = step; x < stride - step; x++)
                {
                    int i = x + z * stride;
                    double h = heights[i];
                    // O excesso perdido pelo ponto mais alto é depositado no mais baixo.
                    double transport = Flux(heights[i - 1] - h) + Flux(heights[i + 1] - h)
                        + Flux(heights[i - stride] - h) + Flux(heights[i + stride] - h);
                    next[i] = (float)(h + .18 * transport);
                }
            (heights, next) = (next, heights);
        }
        var result = new float[side * side];
        for (int z = 0; z < side; z++)
            Array.Copy(heights, (z + pad) * stride + pad, result, z * side, side);
        return result;
    }
}
