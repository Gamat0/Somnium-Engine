// SPDX-License-Identifier: MIT
namespace Somnium;

/// <summary>
/// Amostras de jogo. Os métodos estáticos usam uma sequência compartilhada
/// controlada por InitState e state. As instâncias mantêm a API de System.Random.
/// </summary>
public sealed class Random : System.Random
{
    // Preservam os usos de new Random() em namespaces filhos de Somnium.
    public Random() { }
    public Random(int Seed) : base(Seed) { }

    /// <summary>Posição exata na sequência, em duas partes que cabem em números JSON.</summary>
    [Serializable]
    public readonly record struct State(uint Low, uint High);

    private static readonly object gate = new();
    private static ulong cursor = (ulong)DateTime.UtcNow.Ticks;

    public static void InitState(int seed)
    {
        lock (gate) cursor = unchecked((ulong)(long)seed);
    }

    /// <summary>Copiar e restaurar este valor permite repetir a próxima amostra inteira.</summary>
    public static State state
    {
        get
        {
            lock (gate) return new(unchecked((uint)cursor), (uint)(cursor >> 32));
        }
        set
        {
            lock (gate) cursor = ((ulong)value.High << 32) | value.Low;
        }
    }

    // SplitMix64. Cada chamada pública mantém o bloqueio durante toda a
    // amostra, inclusive quando a distribuição exige mais de uma palavra.
    private static uint Word()
    {
        unchecked
        {
            cursor += 0x9E3779B97F4A7C15UL;
            ulong n = cursor;
            n = (n ^ (n >> 30)) * 0xBF58476D1CE4E5B9UL;
            n = (n ^ (n >> 27)) * 0x94D049BB133111EBUL;
            return (uint)((n ^ (n >> 31)) >> 32);
        }
    }

    private static double ClosedUnit() => (Word() >> 8) / 16777215d;
    private static double OpenUnit() => (Word() + .5d) / 4294967296d;

    /// <summary>Valor de zero a um, incluindo os dois limites.</summary>
    public static float value
    {
        get { lock (gate) return (float)ClosedUnit(); }
    }

    /// <summary>Inclui o primeiro limite e exclui o segundo, mesmo em ordem decrescente.</summary>
    public static int Range(int minInclusive, int maxExclusive)
    {
        if (minInclusive == maxExclusive) return minInclusive;
        long difference = (long)maxExclusive - minInclusive;
        uint width = (uint)Math.Abs(difference);
        // Restam apenas intervalos completos de largura width, sem viés de módulo.
        uint surplus = unchecked(0u - width) % width;
        lock (gate)
        {
            uint n;
            do { n = Word(); } while (n < surplus);
            long step = n % width;
            return (int)(minInclusive + (difference > 0 ? step : -step));
        }
    }

    private static float Between(float a, float b)
    {
        if (a == b) return a;
        double t = ClosedUnit();
        return (float)((1 - t) * a + t * b);
    }

    /// <summary>Os dois limites devem ser finitos e ambos podem sair no sorteio.</summary>
    public static float Range(float minInclusive, float maxInclusive)
    {
        if (!float.IsFinite(minInclusive)) throw new ArgumentOutOfRangeException(nameof(minInclusive));
        if (!float.IsFinite(maxInclusive)) throw new ArgumentOutOfRangeException(nameof(maxInclusive));
        lock (gate) return Between(minInclusive, maxInclusive);
    }

    private static Vector2 Circle(double radius)
    {
        double angle = Math.Tau * OpenUnit();
        return new((float)(radius * Math.Cos(angle)), (float)(radius * Math.Sin(angle)));
    }

    public static Vector2 onUnitCircle
    {
        get { lock (gate) return Circle(1); }
    }

    /// <summary>Amostragem uniforme por área do disco.</summary>
    public static Vector2 insideUnitCircle
    {
        get { lock (gate) return Circle(Math.Sqrt(OpenUnit())); }
    }

    private static Vector3 Sphere(double radius)
    {
        double y = 2 * OpenUnit() - 1;
        var ring = Circle(radius * Math.Sqrt(1 - y * y));
        return new(ring.x, (float)(radius * y), ring.y);
    }

    public static Vector3 onUnitSphere
    {
        get { lock (gate) return Sphere(1); }
    }

    /// <summary>Amostragem uniforme por volume da esfera.</summary>
    public static Vector3 insideUnitSphere
    {
        get { lock (gate) return Sphere(Math.Cbrt(OpenUnit())); }
    }

    /// <summary>Orientação uniforme obtida por uma amostra da esfera unitária em quatro dimensões.</summary>
    public static Quaternion rotationUniform
    {
        get
        {
            lock (gate)
            {
                double split = OpenUnit();
                var a = Circle(Math.Sqrt(1 - split));
                var b = Circle(Math.Sqrt(split));
                return new(a.x, a.y, b.x, b.y);
            }
        }
    }

    public static Quaternion rotation => rotationUniform;

    public static Color ColorHSV() => ColorHSV(0, 1);
    public static Color ColorHSV(float hueMin, float hueMax) => ColorHSV(hueMin, hueMax, 0, 1);
    public static Color ColorHSV(float hueMin, float hueMax, float saturationMin, float saturationMax) =>
        ColorHSV(hueMin, hueMax, saturationMin, saturationMax, 0, 1);
    public static Color ColorHSV(float hueMin, float hueMax, float saturationMin, float saturationMax,
        float valueMin, float valueMax) => ColorHSV(hueMin, hueMax, saturationMin, saturationMax, valueMin, valueMax, 1, 1);

    /// <summary>Sorteia cada canal dentro de seus limites, recortados ao intervalo de zero a um.</summary>
    public static Color ColorHSV(float hueMin, float hueMax, float saturationMin, float saturationMax,
        float valueMin, float valueMax, float alphaMin, float alphaMax)
    {
        static float Limit(float channel, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(channel))] string? name = null)
        {
            if (!float.IsFinite(channel)) throw new ArgumentOutOfRangeException(name);
            return Mathf.Clamp01(channel);
        }
        // Validar todos os canais antes do primeiro sorteio mantém a sequência em caso de erro.
        float h0 = Limit(hueMin), h1 = Limit(hueMax), s0 = Limit(saturationMin), s1 = Limit(saturationMax);
        float v0 = Limit(valueMin), v1 = Limit(valueMax), a0 = Limit(alphaMin), a1 = Limit(alphaMax);
        lock (gate)
        {
            Color color = Color.HSVToRGB(Between(h0, h1), Between(s0, s1), Between(v0, v1));
            color.a = Between(a0, a1);
            return color;
        }
    }
}
