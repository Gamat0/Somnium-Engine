// SPDX-License-Identifier: MIT
namespace Somnium;

/// <summary>Rotação por quatérnio. As funções de ângulo usam graus e a orientação da cena YXZ.</summary>
public struct Quaternion(float x, float y, float z, float w) : IEquatable<Quaternion>
{
    public float x = x, y = y, z = z, w = w;
    public static Quaternion identity => new(0, 0, 0, 1);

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
    public readonly Quaternion normalized => Normalize(this);
    public void Normalize() => this = normalized;
    public static Quaternion Normalize(Quaternion q)
    {
        double n = q.NormSquared();
        return n > 0 && double.IsFinite(n) ? q.Scaled(1 / Math.Sqrt(n)) : identity;
    }
    public static Quaternion Inverse(Quaternion q)
    {
        double n = q.NormSquared();
        if (!(n > 0 && double.IsFinite(n))) return identity;
        return new Quaternion(-q.x, -q.y, -q.z, q.w).Scaled(1 / n);
    }
    private readonly double NormSquared() => (double)x * x + (double)y * y + (double)z * z + (double)w * w;
    private readonly Quaternion Scaled(double k) => new((float)(x * k), (float)(y * k), (float)(z * k), (float)(w * k));
    public static float Dot(Quaternion a, Quaternion b) => a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w;

    // Em a * b, a orientação b atua primeiro.
    public static Quaternion operator *(Quaternion a, Quaternion b) => new(
        a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y,
        a.w * b.y + a.y * b.w + a.z * b.x - a.x * b.z,
        a.w * b.z + a.z * b.w + a.x * b.y - a.y * b.x,
        a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z);

    public static Vector3 operator *(Quaternion q, Vector3 point)
    {
        double n = q.NormSquared();
        if (!(n > 0 && double.IsFinite(n))) return point;
        if (n < .5 || n > 2)
        {
            q = q.Scaled(1 / Math.Sqrt(n));
            n = 1;
        }
        var axis = new Vector3(q.x, q.y, q.z);
        var turn = Vector3.Cross(axis, point);
        return point + (float)(2 / n) * (q.w * turn + Vector3.Cross(axis, turn));
    }

    public static Quaternion Euler(Vector3 euler) => Euler(euler.x, euler.y, euler.z);
    public static Quaternion Euler(float x, float y, float z)
    {
        const double half = Math.PI / 360;
        var (sx, cx) = Math.SinCos(x * half);
        var (sy, cy) = Math.SinCos(y * half);
        var (sz, cz) = Math.SinCos(z * half);
        return new((float)(cy * sx * cz + sy * cx * sz), (float)(sy * cx * cz - cy * sx * sz),
            (float)(cy * cx * sz - sy * sx * cz), (float)(cy * cx * cz + sy * sx * sz));
    }
    public Vector3 eulerAngles
    {
        readonly get
        {
            double n = NormSquared();
            if (!(n > 0 && double.IsFinite(n))) return Vector3.zero;
            // Elementos da matriz de rotação em precisão dupla, sem dividir pela norma comum.
            double a = x, b = y, c = z, d = w;
            double sinX = 2 * (a * d - b * c);
            double m02 = 2 * (a * c + b * d), m22 = n - 2 * (a * a + b * b);
            double cosX = Math.Sqrt(m02 * m02 + m22 * m22);
            double yaw, roll;
            if (cosX > n * 1e-6)
            {
                yaw = Math.Atan2(m02, m22);
                roll = Math.Atan2(2 * (a * b + c * d), n - 2 * (a * a + c * c));
            }
            else
            {
                // Nos polos há infinitas representações equivalentes. Fixamos Z em zero.
                yaw = Math.Atan2(2 * (b * d - a * c), n - 2 * (b * b + c * c));
                roll = 0;
            }
            static float Degrees(double radians)
            {
                var deg = (float)(radians * (180 / Math.PI));
                if (deg < 0) deg += 360;
                return deg >= 360 ? 0 : deg;
            }
            return new(Degrees(Math.Atan2(sinX, cosX)), Degrees(yaw), Degrees(roll));
        }
        set => this = Euler(value);
    }

    public static Quaternion AngleAxis(float angle, Vector3 axis)
    {
        axis.Normalize();
        if (axis == Vector3.zero) return identity;
        var (s, c) = Math.SinCos(angle * (Math.PI / 360));
        return new((float)(s * axis.x), (float)(s * axis.y), (float)(s * axis.z), (float)c);
    }
    public readonly void ToAngleAxis(out float angle, out Vector3 axis)
    {
        var q = normalized;
        if (q.w < 0) q = q.Scaled(-1);
        axis = new(q.x, q.y, q.z);
        float length = axis.magnitude;
        angle = 2 * Mathf.Atan2(length, q.w) * Mathf.Rad2Deg;
        axis = length > 0 ? axis / length : Vector3.right;
    }
    public static Quaternion FromToRotation(Vector3 fromDirection, Vector3 toDirection)
    {
        var a = fromDirection.normalized;
        var b = toDirection.normalized;
        if (a == Vector3.zero || b == Vector3.zero) return identity;
        var axis = Vector3.Cross(a, b);
        float sin = axis.magnitude, cos = Vector3.Dot(a, b);
        if (sin < 1e-6f) return cos >= 0 ? identity : AngleAxis(180, Vector3.Orthogonal(a));
        return AngleAxis(Mathf.Atan2(sin, cos) * Mathf.Rad2Deg, axis);
    }
    public void SetFromToRotation(Vector3 fromDirection, Vector3 toDirection) =>
        this = FromToRotation(fromDirection, toDirection);

    public static Quaternion LookRotation(Vector3 forward) => LookRotation(forward, Vector3.up);
    public static Quaternion LookRotation(Vector3 forward, Vector3 upwards)
    {
        // A câmera e Vector3.forward apontam para -Z. As colunas da base são +X, +Y, +Z.
        var back = -forward.normalized;
        if (back == Vector3.zero) return identity;
        var right = Vector3.Cross(upwards.normalized, back).normalized;
        if (right == Vector3.zero) return FromToRotation(Vector3.forward, forward);
        var up = Vector3.Cross(back, right);
        float trace = right.x + up.y + back.z;
        Quaternion q;
        if (trace > 0)
            q = new(up.z - back.y, back.x - right.z, right.y - up.x, trace + 1);
        else if (right.x >= up.y && right.x >= back.z)
            q = new(1 + right.x - up.y - back.z, up.x + right.y, back.x + right.z, up.z - back.y);
        else if (up.y >= back.z)
            q = new(up.x + right.y, 1 + up.y - right.x - back.z, back.y + up.z, back.x - right.z);
        else
            q = new(back.x + right.z, back.y + up.z, 1 + back.z - right.x - up.y, right.y - up.x);
        return q.normalized;
    }
    public void SetLookRotation(Vector3 view) => this = LookRotation(view);
    public void SetLookRotation(Vector3 view, Vector3 up) => this = LookRotation(view, up);

    public static float Angle(Quaternion a, Quaternion b)
    {
        a.Normalize();
        b.Normalize();
        if (Dot(a, b) < 0) b = b.Scaled(-1);
        // A distância da corda é estável inclusive para rotações quase iguais.
        var chord = new Quaternion(a.x - b.x, a.y - b.y, a.z - b.z, a.w - b.w);
        return MathF.Min(180, (float)(Math.Asin(Math.Sqrt(chord.NormSquared()) * .5) * (720 / Math.PI)));
    }
    public static Quaternion Lerp(Quaternion a, Quaternion b, float t) => LerpUnclamped(a, b, Mathf.Clamp01(t));
    public static Quaternion LerpUnclamped(Quaternion a, Quaternion b, float t)
    {
        a.Normalize();
        b.Normalize();
        return Blend(a, b, 1 - t, Dot(a, b) < 0 ? -t : t);
    }
    public static Quaternion Slerp(Quaternion a, Quaternion b, float t) => SlerpUnclamped(a, b, Mathf.Clamp01(t));
    public static Quaternion SlerpUnclamped(Quaternion a, Quaternion b, float t)
    {
        a.Normalize();
        b.Normalize();
        float dot = Dot(a, b);
        if (dot < 0) b = b.Scaled(-1);
        if (a == b || t == 0) return a;
        if (t == 1) return b;
        // Potência da rotação relativa em precisão dupla. Evita subtrair dois pesos
        // enormes ao extrapolar um giro pequeno em RotateTowards com passo negativo.
        double x = (double)a.w * b.x - (double)a.x * b.w - (double)a.y * b.z + (double)a.z * b.y;
        double y = (double)a.w * b.y - (double)a.y * b.w - (double)a.z * b.x + (double)a.x * b.z;
        double z = (double)a.w * b.z - (double)a.z * b.w - (double)a.x * b.y + (double)a.y * b.x;
        double length = Math.Sqrt(x * x + y * y + z * z);
        if (length == 0) return a;
        var (sin, cos) = Math.SinCos(Math.Atan2(length, Math.Abs(dot)) * t);
        double scale = sin / length;
        return (a * new Quaternion((float)(x * scale), (float)(y * scale), (float)(z * scale), (float)cos)).normalized;
    }
    private static Quaternion Blend(Quaternion a, Quaternion b, double u, double v) =>
        new Quaternion((float)(a.x * u + b.x * v), (float)(a.y * u + b.y * v),
            (float)(a.z * u + b.z * v), (float)(a.w * u + b.w * v)).normalized;
    public static Quaternion RotateTowards(Quaternion from, Quaternion to, float maxDegreesDelta)
    {
        float angle = Angle(from, to);
        if (angle == 0 || maxDegreesDelta >= angle) return to.normalized;
        return SlerpUnclamped(from, to, MathF.Max(angle - 180, maxDegreesDelta) / angle);
    }

    public static bool operator ==(Quaternion a, Quaternion b) => a.Equals(b);
    public static bool operator !=(Quaternion a, Quaternion b) => !a.Equals(b);
    public readonly bool Equals(Quaternion other) =>
        x.Equals(other.x) && y.Equals(other.y) && z.Equals(other.z) && w.Equals(other.w);
    public override readonly bool Equals(object? obj) => obj is Quaternion q && Equals(q);
    public override readonly int GetHashCode() => HashCode.Combine(x, y, z, w);
    public override readonly string ToString() => FormattableString.Invariant($"({x}, {y}, {z}, {w})");
}
