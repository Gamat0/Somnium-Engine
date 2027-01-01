// SPDX-License-Identifier: MIT
namespace Somnium;

public struct Vector4(float x, float y, float z = 0, float w = 0) : IEquatable<Vector4>
{
    public float x = x, y = y, z = z, w = w;
    public static Vector4 zero => default;
    public static Vector4 one => new(1, 1, 1, 1);
    public static Vector4 positiveInfinity => new(Mathf.Infinity, Mathf.Infinity, Mathf.Infinity, Mathf.Infinity);
    public static Vector4 negativeInfinity => -positiveInfinity;
    public readonly float sqrMagnitude => Dot(this, this);
    public readonly float magnitude => MathF.Sqrt(sqrMagnitude);
    public readonly Vector4 normalized => magnitude is var length && length > 1e-7f ? this / length : zero;
    public float this[int index]
    {
        readonly get => index switch { 0 => x, 1 => y, 2 => z, 3 => w, _ => throw new IndexOutOfRangeException() };
        set
        {
            switch (index)
            {
                case 0: x = value; break;
                case 1: y = value; break;
                case 2: z = value; break;
                case 3: w = value; break;
                default: throw new IndexOutOfRangeException();
            }
        }
    }
    public void Set(float x, float y, float z, float w) => (this.x, this.y, this.z, this.w) = (x, y, z, w);
    public void Normalize() => this = normalized;
    public static Vector4 Normalize(Vector4 value) => value.normalized;
    public static Vector4 operator +(Vector4 a, Vector4 b) => new(a.x + b.x, a.y + b.y, a.z + b.z, a.w + b.w);
    public static Vector4 operator -(Vector4 a, Vector4 b) => new(a.x - b.x, a.y - b.y, a.z - b.z, a.w - b.w);
    public static Vector4 operator -(Vector4 a) => new(-a.x, -a.y, -a.z, -a.w);
    public static Vector4 operator *(Vector4 v, float k) => new(v.x * k, v.y * k, v.z * k, v.w * k);
    public static Vector4 operator *(float k, Vector4 v) => v * k;
    public static Vector4 operator /(Vector4 v, float k) => new(v.x / k, v.y / k, v.z / k, v.w / k);
    public static implicit operator Vector4(Vector3 v) => new(v.x, v.y, v.z);
    public static implicit operator Vector4(Vector2 v) => new(v.x, v.y);
    public static explicit operator Vector3(Vector4 v) => new(v.x, v.y, v.z);
    public static explicit operator Vector2(Vector4 v) => new(v.x, v.y);
    public static float Distance(Vector4 a, Vector4 b) => (b - a).magnitude;
    public static float Dot(Vector4 a, Vector4 b) => a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w;
    public static Vector4 Scale(Vector4 a, Vector4 b) => new(a.x * b.x, a.y * b.y, a.z * b.z, a.w * b.w);
    public void Scale(Vector4 scale) => this = Scale(this, scale);
    public static Vector4 Min(Vector4 a, Vector4 b) =>
        new(MathF.Min(a.x, b.x), MathF.Min(a.y, b.y), MathF.Min(a.z, b.z), MathF.Min(a.w, b.w));
    public static Vector4 Max(Vector4 a, Vector4 b) =>
        new(MathF.Max(a.x, b.x), MathF.Max(a.y, b.y), MathF.Max(a.z, b.z), MathF.Max(a.w, b.w));
    public static Vector4 Lerp(Vector4 a, Vector4 b, float t) => LerpUnclamped(a, b, Mathf.Clamp01(t));
    public static Vector4 LerpUnclamped(Vector4 a, Vector4 b, float t) => a + (b - a) * t;
    public static Vector4 Project(Vector4 a, Vector4 b) =>
        b.sqrMagnitude > 0 ? b * (Dot(a, b) / b.sqrMagnitude) : zero;
    public static Vector4 MoveTowards(Vector4 current, Vector4 target, float maxDistanceDelta)
    {
        var delta = target - current;
        float d = delta.magnitude;
        return d == 0 || d <= maxDistanceDelta ? target : current + delta * (maxDistanceDelta / d);
    }
    public static bool operator ==(Vector4 a, Vector4 b) => a.Equals(b);
    public static bool operator !=(Vector4 a, Vector4 b) => !a.Equals(b);
    public readonly bool Equals(Vector4 other) =>
        x.Equals(other.x) && y.Equals(other.y) && z.Equals(other.z) && w.Equals(other.w);
    public override readonly bool Equals(object? obj) => obj is Vector4 v && Equals(v);
    public override readonly int GetHashCode() => HashCode.Combine(x, y, z, w);
    public override readonly string ToString() => FormattableString.Invariant($"({x}, {y}, {z}, {w})");
}
