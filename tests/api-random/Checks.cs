// SPDX-License-Identifier: MIT
global using System;

namespace Exemplo
{
    using Somnium;

    // Mesmas importações de um script do jogo.
    public sealed class Chuva : SomniumBehaviour
    {
        public static Vector3 Ponto(int seed)
        {
            Random.InitState(seed);
            return Random.insideUnitSphere * Random.Range(1f, 4f);
        }
    }
}

namespace Somnium.ApiTests
{
    using System.Text.Json;
    using System.Threading.Tasks;

    internal static class Checks
    {
        private static void Verify(bool ok, string title)
        {
            if (!ok) throw new InvalidOperationException(title);
        }

        private static void Reject(Action draw)
        {
            Random.State saved = Random.state;
            try { draw(); }
            catch (ArgumentOutOfRangeException)
            {
                Verify(saved == Random.state, "Entrada inválida mudou o estado");
                return;
            }
            throw new InvalidOperationException("Faltou recusar um número não finito");
        }

        private static void Repeatability()
        {
            Random.InitState(0);
            foreach (int expected in new[] { 791033, 398634, 532184, 906344 })
                Verify(Random.Range(0, 1000000) == expected, "Sequência de referência da Somnium");
            var saved = Random.state;
            var local = new Random(29);
            var reference = new System.Random(29);
            for (int i = 0; i < 128; i++)
                Verify(local.NextSingle() == reference.NextSingle(), "Compatibilidade de new Random(29)");
            _ = Random.Shared.Next();
            Verify(Random.state == saved, "Instância local interferiu na sequência estática");

            static (int, float, Vector2, Vector3, Quaternion, Color) Sample() =>
                (Random.Range(int.MaxValue, int.MinValue), Random.value, Random.onUnitCircle,
                 Random.insideUnitSphere, Random.rotation, Random.ColorHSV());
            foreach (int seed in new[] { 0, 1, -1, int.MinValue, int.MaxValue, 123456789 })
            {
                Random.InitState(seed);
                var first = Sample();
                var checkpoint = JsonSerializer.Serialize(Random.state);
                var second = Sample();
                var after = Random.state;
                Random.state = JsonSerializer.Deserialize<Random.State>(checkpoint);
                Verify(second.Equals(Sample()) && Random.state == after, "Retomar estado serializado");
                Random.InitState(seed);
                Verify(first.Equals(Sample()) && second.Equals(Sample()), "Repetir uma semente");
            }
            Verify(Exemplo.Chuva.Ponto(98) == Exemplo.Chuva.Ponto(98), "Script de exemplo");
            Random.InitState(42);
            Parallel.For(0, 4000, _ => { var orientation = Random.rotationUniform; });
            var parallel = Random.state;
            Random.InitState(42);
            for (int i = 0; i < 4000; i++) _ = Random.rotationUniform;
            Verify(parallel == Random.state, "Contagem de avanços concorrentes da sequência");
            Console.WriteLine("OK semente, reinício, estado JSON, instâncias locais e concorrência");
        }

        private static void Intervals()
        {
            Random.InitState(207);
            var state = Random.state;
            Verify(Random.Range(9, 9) == 9 && Random.Range(3.25f, 3.25f) == 3.25f && Random.state == state,
                "Limites iguais não consomem valores");
            Reject(() => Random.Range(float.NaN, 0f));
            Reject(() => Random.Range(0f, float.PositiveInfinity));
            Reject(() => Random.ColorHSV(0, 1, 0, 1, 0, 1, float.NegativeInfinity, 1));
            int[] counts = new int[7];
            bool low = false, high = false;
            double average = 0;
            for (int i = 0; i < 70000; i++)
            {
                int r = Random.Range(3, -4);
                Verify(r is >= -3 and <= 3, "Inteiro decrescente");
                counts[r + 3]++;
                Verify(Random.Range(-42, -41) == -42 && Random.Range(10, 9) == 10, "Um único inteiro");
                Verify(Random.Range(int.MinValue, int.MaxValue) < int.MaxValue &&
                       Random.Range(int.MaxValue, int.MinValue) > int.MinValue, "Largura maior que int.MaxValue");
                Verify(Random.Range(int.MinValue, 1) <= 0 && Random.Range(int.MaxValue, -2) >= -1, "Faixas com rejeição");
                float extreme = Random.Range(float.MaxValue, float.MinValue);
                Verify(float.IsFinite(extreme), "Intervalo de floats extremos");
                low |= extreme < 0;
                high |= extreme > 0;
                float v = Random.value;
                Verify(v is >= 0 and <= 1, "Valor unitário");
                average += v;
            }
            foreach (int n in counts) Verify(Math.Abs(n - 10000) < 450, "Histograma de inteiros");
            Verify(low && high && Math.Abs(average / 70000 - .5) < .006, "Média da sequência");
            Verify(Random.ColorHSV(0, 0, 1, 1, 1, 1, .25f, .25f) == new Color(1, 0, 0, .25f), "HSV fixo");
            Verify(Random.ColorHSV(0, 1).a == 1 && Random.ColorHSV(0, 1, 0, 0).a == 1 &&
                Random.ColorHSV(0, 1, 0, 0, 1, 1) == Color.white, "Sobrecargas HSV");
            for (int i = 0; i < 1024; i++)
            {
                Color c = Random.ColorHSV(.1f, .5f, .2f, .8f, .4f, .9f, .7f, .5f);
                Color.RGBToHSV(c, out float h, out float s, out float v);
                Verify(h is >= .09999f and <= .50001f && s is >= .19999f and <= .80001f &&
                    v is >= .4f and <= .9f && c.a is >= .5f and <= .7f, "Limites de HSV e alfa");
            }
            Console.WriteLine("OK intervalos inteiros e reais, extremos, valores inválidos e HSV");
        }

        private static void Geometry()
        {
            Random.InitState(-2026);
            const int count = 50000;
            double disk = 0, ball = 0, vertical = 0, direction = 0;
            Vector3 sum = default, turns = default;
            for (int i = 0; i < count; i++)
            {
                var c = Random.insideUnitCircle;
                var p = Random.insideUnitSphere;
                var n = Random.onUnitSphere;
                var q = Random.rotationUniform;
                var v = q * Vector3.forward;
                Verify(c.sqrMagnitude <= 1.000001f && p.sqrMagnitude <= 1.000001f, "Pontos internos");
                Verify(MathF.Abs(Random.onUnitCircle.sqrMagnitude - 1) < .000001f &&
                    MathF.Abs(n.sqrMagnitude - 1) < .000001f &&
                    MathF.Abs(Quaternion.Dot(q, q) - 1) < .000001f, "Normas unitárias");
                disk += c.sqrMagnitude;
                ball += p.sqrMagnitude;
                vertical += n.y * n.y;
                direction += v.z * v.z;
                sum += n;
                turns += v;
            }
            Verify(Math.Abs(disk / count - .5) < .008 && Math.Abs(ball / count - .6) < .008,
                "Distribuição uniforme por área e por volume");
            Verify(sum.magnitude / count < .015 && turns.magnitude / count < .015 &&
                Math.Abs(vertical / count - 1d / 3) < .009 && Math.Abs(direction / count - 1d / 3) < .009,
                "Direções e rotações equilibradas");
            Console.WriteLine("OK 50.000 amostras de disco, círculo, esfera, superfície e rotação");
        }

        private static void Html()
        {
            static void Parse(string text, string value)
            {
                Verify(ColorUtility.TryParseHtmlString(text, out var color) &&
                    ColorUtility.ToHtmlStringRGBA(color) == value && ColorUtility.ToHtmlStringRGB(color) == value[..6], text);
            }
            Parse("#f08", "FF0088FF");
            Parse("#120C", "112200CC");
            Parse("  #aAbBcC\t", "AABBCCFF");
            Parse("#aAbBcC07", "AABBCC07");
            Parse("transparent", "00000000");
            Parse("GrEy", "808080FF");
            Parse("DarkSlateGrey", "2F4F4FFF");
            Parse("LiMe", "00FF00FF");
            Parse("green", "008000FF");
            Parse("rebeccapurple", "663399FF");
            Parse("CornflowerBlue", "6495EDFF");
            Verify(ColorUtility.ToHtmlStringRGBA(new(-1, .5f, 2, 0)) == "0080FF00", "Conversão Color32");
            foreach (string? bad in new string?[] { null, "", "   ", "#", "#12", "#12345", "#1234567", "#123456789",
                         "ff00ff", "#F 0", "#F0Z", "rgb(0,0,0)", "ActiveCaption", " FF ", "#abcd\0", "#12\u0661", "semcor" })
                Verify(!ColorUtility.TryParseHtmlString(bad, out Color result) && result == Color.clear, "Entrada indevida " + bad);
            for (int digits = 0; digits <= ushort.MaxValue; digits++)
            {
                string code = digits.ToString("X4");
                string full = string.Create(8, code, (span, chars) =>
                {
                    for (int j = 0; j < 8; j++) span[j] = chars[j / 2];
                });
                Parse("#" + code, full);
                Parse("#" + full, full);
            }
            Console.WriteLine("OK nomes de cores, formatos HTML, erros e 65.536 combinações RGBA abreviadas");
        }

        public static void Main()
        {
            Repeatability();
            Intervals();
            Geometry();
            Html();
        }
    }
}
