// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json.Nodes;
using static Somnium.Windows.SceneData;

namespace Somnium.Windows;

// Um texel por vértice, quatro coberturas independentes. Os buracos usam
// as células entre os vértices, com origem no canto mínimo em X e Z.
internal sealed class TerrainSurface(int detail)
{
    public int Detail { get; } = detail;
    public string[] Layers { get; private set; } = ["#678446", "#ba9463", "#6b716d", "#edf4fb"];
    public HashSet<int> Holes { get; private set; } = [];
    public byte[]? Paint { get; private set; }
    public bool Empty => Holes.Count == Detail * Detail;

    public static TerrainSurface Read(JsonNode? data, int detail)
    {
        var result = new TerrainSurface(detail);
        if (data?["layers"] is JsonArray {Count: 4} layers)
            for (int i = 0; i < 4; i++) result.Layers[i] = Text(layers[i], result.Layers[i]);
        if (data?["holes"] is JsonArray holes)
            foreach (var cell in holes)
            {
                int k = (int)Number(cell, -1);
                if (k >= 0 && k < detail * detail) result.Holes.Add(k);
            }
        string raw = Text(data?["paint"]);
        if (raw.Length != 0)
        {
            var bytes = new byte[(detail + 1) * (detail + 1) * 4];
            if (!Convert.TryFromBase64String(raw, bytes, out int written) || written != bytes.Length)
                throw new InvalidDataException("Os pesos da pintura não correspondem à resolução do terreno.");
            result.Paint = bytes;
        }
        return result;
    }

    public void Write(JsonObject data)
    {
        if (Holes.Count > 0) data["holes"] = System.Text.Json.JsonSerializer.SerializeToNode(Holes.Order());
        else data.Remove("holes");
        if (Paint != null && Paint.Any(w => w != 0)) data["paint"] = Convert.ToBase64String(Paint);
        else data.Remove("paint");
        if (data["paint"] != null || data["layers"] != null || !Layers.SequenceEqual(new TerrainSurface(Detail).Layers))
            data["layers"] = System.Text.Json.JsonSerializer.SerializeToNode(Layers);
    }

    public TerrainSurface Copy(int detail)
    {
        var next = new TerrainSurface(detail) { Layers = (string[])Layers.Clone() };
        if (detail == Detail)
        {
            next.Holes = new(Holes);
            next.Paint = (byte[]?)Paint?.Clone();
            return next;
        }
        double ratio = (double)Detail / detail;
        if (Holes.Count > 0)
            for (int z = 0; z < detail; z++)
                for (int x = 0; x < detail; x++)
                    if (Holes.Contains((int)((z + .5) * ratio) * Detail + (int)((x + .5) * ratio)))
                        next.Holes.Add(z * detail + x);
        if (Paint != null)
        {
            next.Paint = new byte[4 * (detail + 1) * (detail + 1)];
            for (int z = 0; z <= detail; z++)
                for (int x = 0; x <= detail; x++)
                {
                    int i = (int)(z * ratio + .5) * (Detail + 1) + (int)(x * ratio + .5);
                    Array.Copy(Paint, i * 4, next.Paint, (z * (detail + 1) + x) * 4, 4);
                }
        }
        return next;
    }

    public bool Brush(int vertex, int layer, float strength)
    {
        if (layer < 0 && Paint == null) return false;
        Paint ??= new byte[4 * (Detail + 1) * (Detail + 1)];
        bool changed = false;
        for (int c = 0; c < 4; c++)
        {
            int i = vertex * 4 + c;
            byte value = (byte)MathF.Round(float.Lerp(Paint[i], c == layer ? 255 : 0, Math.Clamp(strength, 0, 1)));
            if (value == Paint[i]) continue;
            Paint[i] = value;
            changed = true;
        }
        return changed;
    }

    public Vector3 ColorAt(int vertex, Vector3 tint, Vector3[] palette)
    {
        if (Paint == null) return tint;
        int i = vertex * 4;
        int count = Paint[i] + Paint[i + 1] + Paint[i + 2] + Paint[i + 3];
        if (count == 0) return tint;
        var mixed = tint * Math.Max(0, 255 - count);
        for (int c = 0; c < 4; c++) mixed += palette[c] * Paint[i + c];
        return mixed / Math.Max(count, 255);
    }
}
