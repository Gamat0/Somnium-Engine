// SPDX-License-Identifier: MIT
using System.Globalization;

namespace Somnium;

public static partial class Mathf
{
    public const float PI = MathF.PI, Deg2Rad = PI / 180f, Rad2Deg = 180f / PI;
    public const float Infinity = float.PositiveInfinity, NegativeInfinity = float.NegativeInfinity;
    public static float Sin(float x) => MathF.Sin(x);
    public static float Cos(float x) => MathF.Cos(x);
    public static float Tan(float x) => MathF.Tan(x);
    public static float Asin(float x) => MathF.Asin(x);
    public static float Acos(float x) => MathF.Acos(x);
    public static float Atan(float x) => MathF.Atan(x);
    public static float Atan2(float y, float x) => MathF.Atan2(y, x);
    public static float Sqrt(float x) => MathF.Sqrt(x);
    public static float Pow(float x, float y) => MathF.Pow(x, y);
    public static float Exp(float x) => MathF.Exp(x);
    public static float Abs(float x) => MathF.Abs(x);
    public static int Abs(int x) => Math.Abs(x);
    public static float Sign(float x) => x < 0 ? -1 : 1;
    public static float Min(float a, float b) => MathF.Min(a, b);
    public static float Max(float a, float b) => MathF.Max(a, b);
    public static int Min(int a, int b) => Math.Min(a, b);
    public static int Max(int a, int b) => Math.Max(a, b);
    public static float Floor(float x) => MathF.Floor(x);
    public static int FloorToInt(float x) => (int)MathF.Floor(x);
    public static float Ceil(float x) => MathF.Ceiling(x);
    public static int CeilToInt(float x) => (int)MathF.Ceiling(x);
    public static float Round(float x) => MathF.Round(x);
    public static int RoundToInt(float x) => (int)MathF.Round(x);
    public static float Clamp(float x, float min, float max) => Math.Clamp(x, min, max);
    public static int Clamp(int x, int min, int max) => Math.Clamp(x, min, max);
    public static float Clamp01(float x) => Clamp(x, 0, 1);
    public static float Lerp(float a, float b, float t) => LerpUnclamped(a, b, Clamp01(t));
    public static float LerpUnclamped(float a, float b, float t) => a + (b - a) * t;
    public static float InverseLerp(float a, float b, float x) => a == b ? 0 : Clamp01((x - a) / (b - a));
    public static float SmoothStep(float from, float to, float t)
    {
        t = Clamp01(t);
        return LerpUnclamped(from, to, t * t * (3 - 2 * t));
    }
    public static float MoveTowards(float current, float target, float maxDelta) =>
        Abs(target - current) <= maxDelta ? target : current + Sign(target - current) * maxDelta;
    public static float Repeat(float t, float length) => length > 0 ? t - Floor(t / length) * length : 0;
    public static float PingPong(float t, float length) => length - Abs(Repeat(t, 2 * length) - length);
    public static float DeltaAngle(float current, float target)
    {
        float d = Repeat(target - current, 360);
        return d > 180 ? d - 360 : d;
    }
    public static float LerpAngle(float a, float b, float t) => a + DeltaAngle(a, b) * Clamp01(t);
    public static bool Approximately(float a, float b) =>
        a == b || Abs(a - b) <= 1e-6f * Max(1f, Max(Abs(a), Abs(b)));
}

public partial struct Vector2(float x, float y) : IEquatable<Vector2>
{
    public float x = x, y = y;
    public static Vector2 zero => default;
    public static Vector2 one => new(1, 1);
    public static Vector2 right => new(1, 0);
    public static Vector2 left => new(-1, 0);
    public static Vector2 up => new(0, 1);
    public static Vector2 down => new(0, -1);
    public readonly float sqrMagnitude => x * x + y * y;
    public readonly float magnitude => MathF.Sqrt(sqrMagnitude);
    public readonly Vector2 normalized => magnitude is var m && m > 1e-7f ? this / m : zero;
    public void Normalize() => this = normalized;
    public void Set(float x, float y) => (this.x, this.y) = (x, y);
    public static Vector2 operator +(Vector2 a, Vector2 b) => new(a.x + b.x, a.y + b.y);
    public static Vector2 operator -(Vector2 a, Vector2 b) => new(a.x - b.x, a.y - b.y);
    public static Vector2 operator -(Vector2 a) => new(-a.x, -a.y);
    public static Vector2 operator *(Vector2 v, float k) => new(v.x * k, v.y * k);
    public static Vector2 operator *(float k, Vector2 v) => v * k;
    public static Vector2 operator /(Vector2 v, float k) => new(v.x / k, v.y / k);
    public static implicit operator Vector3(Vector2 v) => new(v.x, v.y, 0);
    public static implicit operator Vector2(Vector3 v) => new(v.x, v.y);
    public static float Distance(Vector2 a, Vector2 b) => (b - a).magnitude;
    public static float Dot(Vector2 a, Vector2 b) => a.x * b.x + a.y * b.y;
    public static Vector2 Scale(Vector2 a, Vector2 b) => new(a.x * b.x, a.y * b.y);
    public static Vector2 Lerp(Vector2 a, Vector2 b, float t) => a + (b - a) * Mathf.Clamp01(t);
    public static Vector2 MoveTowards(Vector2 current, Vector2 target, float maxDistanceDelta)
    {
        var delta = target - current;
        float d = delta.magnitude;
        return d == 0 || d <= maxDistanceDelta ? target : current + delta * (maxDistanceDelta / d);
    }
    public static bool operator ==(Vector2 a, Vector2 b) => a.Equals(b);
    public static bool operator !=(Vector2 a, Vector2 b) => !a.Equals(b);
    public readonly bool Equals(Vector2 other) => x.Equals(other.x) && y.Equals(other.y);
    public override readonly bool Equals(object? obj) => obj is Vector2 v && Equals(v);
    public override readonly int GetHashCode() => HashCode.Combine(x, y);
    public override readonly string ToString() => FormattableString.Invariant($"({x}, {y})");
}

public partial struct Vector3(float x, float y, float z = 0) : IEquatable<Vector3>
{
    public float x = x, y = y, z = z;
    public static Vector3 zero => default;
    public static Vector3 one => new(1, 1, 1);
    public static Vector3 right => new(1, 0, 0);
    public static Vector3 left => new(-1, 0, 0);
    public static Vector3 up => new(0, 1, 0);
    public static Vector3 down => new(0, -1, 0);
    // A câmera e o raycast do Somnium olham para -Z.
    public static Vector3 forward => new(0, 0, -1);
    public static Vector3 back => new(0, 0, 1);
    public readonly float sqrMagnitude => x * x + y * y + z * z;
    public readonly float magnitude => MathF.Sqrt(sqrMagnitude);
    public readonly Vector3 normalized => magnitude is var m && m > 1e-7f ? this / m : zero;
    public void Normalize() => this = normalized;
    public void Set(float x, float y, float z) => (this.x, this.y, this.z) = (x, y, z);
    public static Vector3 operator +(Vector3 a, Vector3 b) => new(a.x + b.x, a.y + b.y, a.z + b.z);
    public static Vector3 operator -(Vector3 a, Vector3 b) => new(a.x - b.x, a.y - b.y, a.z - b.z);
    public static Vector3 operator -(Vector3 a) => new(-a.x, -a.y, -a.z);
    public static Vector3 operator *(Vector3 v, float k) => new(v.x * k, v.y * k, v.z * k);
    public static Vector3 operator *(float k, Vector3 v) => v * k;
    public static Vector3 operator /(Vector3 v, float k) => new(v.x / k, v.y / k, v.z / k);
    public static float Distance(Vector3 a, Vector3 b) => (b - a).magnitude;
    public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
    public static Vector3 Cross(Vector3 a, Vector3 b) =>
        new(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
    public static Vector3 Scale(Vector3 a, Vector3 b) => new(a.x * b.x, a.y * b.y, a.z * b.z);
    public static Vector3 Lerp(Vector3 a, Vector3 b, float t) => a + (b - a) * Mathf.Clamp01(t);
    public static Vector3 MoveTowards(Vector3 current, Vector3 target, float maxDistanceDelta)
    {
        var delta = target - current;
        float d = delta.magnitude;
        return d == 0 || d <= maxDistanceDelta ? target : current + delta * (maxDistanceDelta / d);
    }
    public static bool operator ==(Vector3 a, Vector3 b) => a.Equals(b);
    public static bool operator !=(Vector3 a, Vector3 b) => !a.Equals(b);
    public readonly bool Equals(Vector3 other) => x.Equals(other.x) && y.Equals(other.y) && z.Equals(other.z);
    public override readonly bool Equals(object? obj) => obj is Vector3 v && Equals(v);
    public override readonly int GetHashCode() => HashCode.Combine(x, y, z);
    public override readonly string ToString() => FormattableString.Invariant($"({x}, {y}, {z})");
}

public partial struct Color(float r, float g, float b, float a = 1) : IEquatable<Color>, IFormattable
{
    public float r = r, g = g, b = b, a = a;
    public static Color white => new(1, 1, 1);
    public static Color black => new(0, 0, 0);
    public static Color clear => default;
    public static Color red => new(1, 0, 0);
    public static Color green => new(0, 1, 0);
    public static Color blue => new(0, 0, 1);
    public static Color yellow => Rgb(0xffeb04);
    public static Color cyan => new(0, 1, 1);
    public static Color magenta => new(1, 0, 1);
    public static Color gray => new(.5f, .5f, .5f);
    public static Color Lerp(Color a, Color b, float t) => LerpUnclamped(a, b, Mathf.Clamp01(t));
    public static Color FromHex(string hex)
    {
        ReadOnlySpan<char> digits = hex.AsSpan();
        if (digits.StartsWith('#')) digits = digits[1..];
        if (digits.Length is not (6 or 8) ||
            !uint.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value))
            throw new FormatException("Use uma cor em #rrggbb ou #rrggbbaa.");
        if (digits.Length == 6) value = (value << 8) | 255;
        return new((value >> 24) / 255f, (value >> 16 & 255) / 255f, (value >> 8 & 255) / 255f, (value & 255) / 255f);
    }
    public readonly string ToHex(bool includeAlpha = false)
    {
        static int Channel(float v) => Mathf.RoundToInt(Mathf.Clamp01(v) * 255);
        var rgb = $"#{Channel(r):x2}{Channel(g):x2}{Channel(b):x2}";
        return includeAlpha ? $"{rgb}{Channel(a):x2}" : rgb;
    }
    // A igualdade visual usa a tolerância de um vetor RGBA. Equals e os hashes continuam exatos.
    public static bool operator ==(Color x, Color y) => ((Vector4)(x - y)).sqrMagnitude < 1e-5f * 1e-5f;
    public static bool operator !=(Color x, Color y) => !(x == y);
    public readonly bool Equals(Color other) =>
        r.Equals(other.r) && g.Equals(other.g) && b.Equals(other.b) && a.Equals(other.a);
    public override readonly bool Equals(object? obj) => obj is Color c && Equals(c);
    public override readonly int GetHashCode() => HashCode.Combine(r, g, b, a);
    public override readonly string ToString() => ToHex(true);
    public readonly string ToString(string? format) => ToString(format, null);
    public readonly string ToString(string? format, IFormatProvider? formatProvider)
    {
        if (string.IsNullOrEmpty(format)) return ToString();
        formatProvider ??= CultureInfo.InvariantCulture;
        return $"RGBA({r.ToString(format, formatProvider)}, {g.ToString(format, formatProvider)}, " +
            $"{b.ToString(format, formatProvider)}, {a.ToString(format, formatProvider)})";
    }
}
