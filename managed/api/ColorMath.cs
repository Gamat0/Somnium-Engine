// SPDX-License-Identifier: MIT
using System.Globalization;

namespace Somnium;

public static partial class Mathf
{
    // A curva sRGB vale até o branco de referência. Para intensidades HDR,
    // o par de funções usa potências recíprocas de 2,2.
    public static float GammaToLinearSpace(float value) =>
        value <= .04045f ? value / 12.92f :
        value < 1f ? Pow((value + .055f) / 1.055f, 2.4f) : Pow(value, 2.2f);
    public static float LinearToGammaSpace(float value) =>
        value <= 0 ? 0 : value <= .0031308f ? 12.92f * value :
        value < 1f ? 1.055f * Pow(value, 1 / 2.4f) - .055f : Pow(value, 1 / 2.2f);
}

public partial struct Color
{
    public static Color grey => gray;
    public readonly float grayscale => .299f * r + .587f * g + .114f * b;
    public readonly float maxColorComponent => MathF.Max(r, MathF.Max(g, b));
    public readonly Color linear =>
        new(Mathf.GammaToLinearSpace(r), Mathf.GammaToLinearSpace(g), Mathf.GammaToLinearSpace(b), a);
    public readonly Color gamma =>
        new(Mathf.LinearToGammaSpace(r), Mathf.LinearToGammaSpace(g), Mathf.LinearToGammaSpace(b), a);
    public float this[int index]
    {
        readonly get => index switch { 0 => r, 1 => g, 2 => b, 3 => a, _ => throw new IndexOutOfRangeException() };
        set
        {
            switch (index)
            {
                case 0: r = value; break;
                case 1: g = value; break;
                case 2: b = value; break;
                case 3: a = value; break;
                default: throw new IndexOutOfRangeException();
            }
        }
    }
    public static Color operator +(Color x, Color y) => new(x.r + y.r, x.g + y.g, x.b + y.b, x.a + y.a);
    public static Color operator -(Color x, Color y) => new(x.r - y.r, x.g - y.g, x.b - y.b, x.a - y.a);
    public static Color operator *(Color x, Color y) => new(x.r * y.r, x.g * y.g, x.b * y.b, x.a * y.a);
    public static Color operator *(Color x, float k) => new(x.r * k, x.g * k, x.b * k, x.a * k);
    public static Color operator *(float k, Color x) => x * k;
    public static Color operator /(Color x, float k) => new(x.r / k, x.g / k, x.b / k, x.a / k);
    public static Color LerpUnclamped(Color a, Color b, float t) => a + (b - a) * t;
    public static implicit operator Vector4(Color color) => new(color.r, color.g, color.b, color.a);
    public static implicit operator Color(Vector4 vector) => new(vector.x, vector.y, vector.z, vector.w);

    public static void RGBToHSV(Color rgbColor, out float H, out float S, out float V)
    {
        float r = rgbColor.r, g = rgbColor.g, b = rgbColor.b;
        V = rgbColor.maxColorComponent;
        float range = V - MathF.Min(r, MathF.Min(g, b));
        S = V > 0 ? range / V : 0;
        if (range == 0 || V == 0) { H = 0; return; }
        float sector = V == r ? (g - b) / range : V == g ? 2 + (b - r) / range : 4 + (r - g) / range;
        H = Mathf.Repeat(sector / 6, 1);
    }
    public static Color HSVToRGB(float H, float S, float V) => HSVToRGB(H, S, V, true);
    public static Color HSVToRGB(float H, float S, float V, bool hdr)
    {
        float h = Mathf.Repeat(H, 1) * 6;
        float low = V * (1 - S);
        float mid = low + (V - low) * Mathf.PingPong(h, 1);
        Color color = (int)h switch
        {
            0 => new(V, mid, low),
            1 => new(mid, V, low),
            2 => new(low, V, mid),
            3 => new(low, mid, V),
            4 => new(mid, low, V),
            _ => new(V, low, mid)
        };
        // Em SDR, limitar V antes da conversão mudaria também os outros canais.
        return hdr ? color : new(Mathf.Clamp01(color.r), Mathf.Clamp01(color.g), Mathf.Clamp01(color.b));
    }
}

public struct Color32(byte r, byte g, byte b, byte a) : IEquatable<Color32>, IFormattable
{
    public byte r = r, g = g, b = b, a = a;
    public byte this[int index]
    {
        readonly get => index switch { 0 => r, 1 => g, 2 => b, 3 => a, _ => throw new IndexOutOfRangeException() };
        set
        {
            switch (index)
            {
                case 0: r = value; break;
                case 1: g = value; break;
                case 2: b = value; break;
                case 3: a = value; break;
                default: throw new IndexOutOfRangeException();
            }
        }
    }
    public static implicit operator Color(Color32 c) => new(c.r / 255f, c.g / 255f, c.b / 255f, c.a / 255f);
    public static implicit operator Color32(Color c)
    {
        static byte Byte(float channel) => (byte)Mathf.RoundToInt(Mathf.Clamp01(channel) * 255);
        return new(Byte(c.r), Byte(c.g), Byte(c.b), Byte(c.a));
    }
    public static Color32 Lerp(Color32 a, Color32 b, float t) => LerpUnclamped(a, b, Mathf.Clamp01(t));
    public static Color32 LerpUnclamped(Color32 a, Color32 b, float t)
    {
        // A interpolação direta de bytes trunca. A conversão de Color para Color32 arredonda.
        static byte Mix(byte x, byte y, float amount) => unchecked((byte)(x + (y - x) * amount));
        return new(Mix(a.r, b.r, t), Mix(a.g, b.g, t), Mix(a.b, b.b, t), Mix(a.a, b.a, t));
    }
    public static bool operator ==(Color32 a, Color32 b) => a.Equals(b);
    public static bool operator !=(Color32 a, Color32 b) => !a.Equals(b);
    public readonly bool Equals(Color32 other) => r == other.r && g == other.g && b == other.b && a == other.a;
    public override readonly bool Equals(object? obj) => obj is Color32 color && Equals(color);
    public override readonly int GetHashCode() => HashCode.Combine(r, g, b, a);
    public override readonly string ToString() => ((Color)this).ToHex(true);
    public readonly string ToString(string? format) => ToString(format, null);
    public readonly string ToString(string? format, IFormatProvider? formatProvider)
    {
        if (string.IsNullOrEmpty(format)) return ToString();
        formatProvider ??= CultureInfo.InvariantCulture;
        return $"RGBA({r.ToString(format, formatProvider)}, {g.ToString(format, formatProvider)}, " +
            $"{b.ToString(format, formatProvider)}, {a.ToString(format, formatProvider)})";
    }
}
