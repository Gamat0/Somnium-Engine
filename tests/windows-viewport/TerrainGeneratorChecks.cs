// SPDX-License-Identifier: MIT
using System.Text.Json.Nodes;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    void TerrainGeneratorChecks()
    {
        var recipe = new TerrainRecipe("mountains", 3.4, 7, .64, 2.1, -.125, 1.75, 4, 7);
        Check(TerrainRecipe.FromJson(JsonNode.Parse(recipe.ToJson().ToJsonString())) == recipe &&
            TerrainRecipe.FromJson(null) == new TerrainRecipe(), "Persistir e ler os parâmetros de geração");
        Check(new TerrainRecipe("?", double.NaN, 9, -1, 5, 5000, -5000, 25, 1).Validated()
            == new TerrainRecipe("hills", 3, 8, 0, 4, 4096, -4096, 24, 0), "Limites dos parâmetros do terreno");
        Check(TerrainGenerator.Generate(2, -7, new("flat")).SequenceEqual(new float[9]),
            "Plano com duas subdivisões em cada eixo");
        const int detail = 65, side = detail + 1;
        foreach (string preset in new[] { "hills", "mountains", "dunes", "island" })
        {
            var r = new TerrainRecipe(preset);
            var h = TerrainGenerator.Generate(detail, 42, r);
            Check(h.Length == side * side && h.All(v => v is >= 0 and <= 1) && h.Max() - h.Min() > .15f
                && h.SequenceEqual(TerrainGenerator.Generate(detail, 42, r))
                && !h.SequenceEqual(TerrainGenerator.Generate(detail, -42, r)), $"Relevo reprodutível e sensível à semente em {preset}");
            if (preset == "island")
            {
                Check(Enumerable.Range(0, side).All(i => h[i] == 0 && h[i + detail * side] == 0 &&
                    h[i * side] == 0 && h[i * side + detail] == 0) && h[(detail / 2) * (side + 1)] > .1f,
                    "Máscara da ilha chega a zero nos quatro lados");
                continue;
            }
            foreach (var test in new[] { r, recipe with { Preset = preset } })
            {
                var a = TerrainGenerator.Generate(detail, -257, test);
                var east = TerrainGenerator.Generate(detail, -257, test with { OffsetX = test.OffsetX + 1 });
                var north = TerrainGenerator.Generate(detail, -257, test with { OffsetZ = test.OffsetZ - 1 });
                Check(Enumerable.Range(0, side).All(i => a[detail + i * side] == east[i * side] &&
                    a[i] == north[i + detail * side]), $"Blocos vizinhos sem costura em {preset} com {test.Erosion} passos de erosão");
            }
        }
        var initial = TerrainGenerator.Generate(128, int.MinValue, recipe with { Erosion = 0 });
        var eroded = TerrainGenerator.Generate(128, int.MinValue, recipe);
        Check(initial.Zip(eroded).Any(p => p.First > p.Second) && initial.Zip(eroded).Any(p => p.First < p.Second)
            && eroded.All(h => h is >= 0 and <= 1), "A erosão remove e deposita sedimento");
        uint hash = 2166136261;
        foreach (float h in TerrainGenerator.Generate(48, 42, new()))
            hash = unchecked((hash ^ BitConverter.SingleToUInt32Bits(h)) * 16777619u);
        Check(hash == 3874300089u, "Amostras de referência compartilhadas com o gerador Web");

        string file = Path.Combine(Path.GetTempPath(), "somnium-terrain-" + Guid.NewGuid().ToString("N"));
        string raw = file + ".raw", png = file + ".png";
        static bool Invalid(Action action)
        {
            try { action(); return false; }
            catch (InvalidDataException) { return true; }
        }
        try
        {
            float[] original = [0, .1f, .25f, .42f, .5f, .57f, .75f, .99f, 1];
            foreach (int bits in new[] { 8, 16 })
            foreach (string path in new[] { raw, png })
            foreach (bool flip in new[] { false, true })
            {
                TerrainHeightmap.Save(path, original, bits, flip, flip);
                var roundTrip = TerrainHeightmap.Load(path, 2, bits, flip, flip);
                var resized = TerrainHeightmap.Load(path, 4, bits, flip, !flip);
                double tolerance = bits == 8 ? .5 / 255 + 1e-7 : .5 / 65535 + 1e-7;
                Check(roundTrip.Zip(original).All(p => Math.Abs(p.First - p.Second) <= tolerance) &&
                    resized[0] == roundTrip[6] && resized[24] == roundTrip[2] &&
                    Math.Abs(resized[6] - (roundTrip[3] + roundTrip[4] + roundTrip[6] + roundTrip[7]) / 4) < 1e-6,
                    $"Mapa {Path.GetExtension(path)} de {bits} bits, interpolação e inversão vertical {flip}");
            }
            Check(File.ReadAllBytes(raw).AsSpan(8, 2).SequenceEqual(new byte[] { 128, 0 }),
                "RAW de 16 bits grava primeiro o byte alto na ordem big-endian");
            File.WriteAllBytes(raw, [0x00, 0x00, 0xff, 0xff, 0x00, 0x80, 0x34, 0x12]);
            var le = TerrainHeightmap.Load(raw, 2, 16, false, false);
            Check(le[0] == 0 && le[2] == 1 && le[6] == 32768f / 65535 && le[8] == 4660f / 65535,
                "Interpretar valores little-endian independentes do exportador");
            using (var stream = File.Create(raw))
            {
                stream.SetLength(4097L * 4097 * 2);
                stream.Position = (4097L * 4097 - 1);
                stream.Write([255, 255]);
            }
            var large = TerrainHeightmap.Load(raw, 128, 16, false, false);
            Check(large.Length == 129 * 129 && large[large.Length / 2] == 1 && large.Sum() == 1,
                "Reamostrar uma origem RAW de 4097 × 4097 sem perder o centro");
            // PNG cinza de 16 bits independente, dois IDAT e os cinco filtros de linha.
            var reference = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAMAAAAFEAAAAAD1itU9AAAAEklEQVR4nGNgYObRkghktGziUedRZ7LGKRokAAAAFklEQVSqB0Hm4gblYOVgFst6XnUedQBuyQb3jl7x1AAAAABJRU5ErkJggg==");
            File.WriteAllBytes(png, reference);
            var gray = TerrainHeightmap.Load(png, 4, 8, false, false);
            Check(Enumerable.Range(0, 25).All(i => Math.Abs(gray[i] - (3 + (i / 5) * 14719 + (i % 5) * 1555.5) / 65535) < 1e-7),
                "Ler os 16 bits reais do PNG retangular e manter os cinco filtros");
            reference[42] ^= 1;
            File.WriteAllBytes(png, reference);
            File.WriteAllBytes(raw, [0, 1, 2, 3, 4]);
            Check(Invalid(() => TerrainHeightmap.Load(png, 2, 16, false, false)) &&
                Invalid(() => TerrainHeightmap.Load(raw, 2, 8, false, false)) &&
                Invalid(() => TerrainHeightmap.Load(raw, 2, 16, false, false)),
                "Recusar PNG corrompido, RAW retangular e amostra incompleta");
            original[1] = float.NaN;
            Check(Invalid(() => TerrainHeightmap.Save(png, original, 16, false, false)) &&
                File.ReadAllBytes(png).SequenceEqual(reference), "Exportação inválida preserva o arquivo anterior");
        }
        finally { File.Delete(raw); File.Delete(png); }
    }
}
