// SPDX-License-Identifier: MIT
namespace Somnium;

public static partial class Mathf
{
    public const float Epsilon = float.Epsilon;
    public static float Log(float f) => MathF.Log(f);
    public static float Log(float f, float p) => MathF.Log(f, p);
    public static float Log10(float f) => MathF.Log10(f);
    public static bool IsPowerOfTwo(int value) => value > 0 && (value & (value - 1)) == 0;
    public static int NextPowerOfTwo(int value) =>
        value <= 0 || value > 1 << 30 ? 0 : (int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)value);
    public static int ClosestPowerOfTwo(int value)
    {
        if (value <= 0) return 0;
        int hi = NextPowerOfTwo(value);
        if (hi == 0) return 1 << 30;
        return hi - value <= value - (hi >> 1) ? hi : hi >> 1;
    }
    public static float MoveTowardsAngle(float current, float target, float maxDelta)
    {
        var delta = DeltaAngle(current, target);
        return Abs(delta) <= maxDelta ? target : current + Sign(delta) * maxDelta;
    }
    public static float SmoothDamp(float current, float target, ref float currentVelocity, float smoothTime,
        float maxSpeed = Infinity) => SmoothDamp(current, target, ref currentVelocity, smoothTime, maxSpeed, Time.deltaTime);
    public static float SmoothDamp(float current, float target, ref float currentVelocity, float smoothTime,
        float maxSpeed, float deltaTime)
    {
        if (deltaTime <= 0) return current;
        var step = new Damping(smoothTime, maxSpeed, deltaTime);
        float offset = Clamp(current - target, -step.Limit, step.Limit);
        float next = current + step.Change(offset, ref currentVelocity);
        if ((next - target) * (target - current) > 0)
        {
            currentVelocity = 0;
            return target;
        }
        return next;
    }
    public static float SmoothDampAngle(float current, float target, ref float currentVelocity, float smoothTime,
        float maxSpeed = Infinity) => SmoothDampAngle(current, target, ref currentVelocity, smoothTime, maxSpeed, Time.deltaTime);
    public static float SmoothDampAngle(float current, float target, ref float currentVelocity, float smoothTime,
        float maxSpeed, float deltaTime) =>
        SmoothDamp(current, current + DeltaAngle(current, target), ref currentVelocity, smoothTime, maxSpeed, deltaTime);

    // Solução analítica da mola com amortecimento crítico. Um fator por passo para todos os eixos.
    internal readonly struct Damping
    {
        public readonly float Limit;
        private readonly float omega, duration, decay;
        public Damping(float smoothTime, float maxSpeed, float deltaTime)
        {
            smoothTime = Max(.0001f, smoothTime);
            Limit = Max(0, maxSpeed) * smoothTime;
            omega = 2 / smoothTime;
            duration = deltaTime;
            decay = Exp(-omega * duration);
        }
        public float Change(float offset, ref float velocity)
        {
            float correction = (velocity + omega * offset) * duration;
            velocity = (velocity - omega * correction) * decay;
            return (offset + correction) * decay - offset;
        }
    }
}

public partial struct Vector2
{
    public static Vector2 positiveInfinity => new(Mathf.Infinity, Mathf.Infinity);
    public static Vector2 negativeInfinity => -positiveInfinity;
    public float this[int index]
    {
        readonly get => index switch { 0 => x, 1 => y, _ => throw new IndexOutOfRangeException() };
        set
        {
            if (index == 0) x = value;
            else if (index == 1) y = value;
            else throw new IndexOutOfRangeException();
        }
    }
    public static Vector2 operator *(Vector2 a, Vector2 b) => Scale(a, b);
    public static Vector2 operator /(Vector2 a, Vector2 b) => new(a.x / b.x, a.y / b.y);
    public void Scale(Vector2 scale) => this = Scale(this, scale);
    public static Vector2 Normalize(Vector2 value) => value.normalized;
    public static Vector2 Min(Vector2 a, Vector2 b) => new(MathF.Min(a.x, b.x), MathF.Min(a.y, b.y));
    public static Vector2 Max(Vector2 a, Vector2 b) => new(MathF.Max(a.x, b.x), MathF.Max(a.y, b.y));
    public static Vector2 LerpUnclamped(Vector2 a, Vector2 b, float t) => a + (b - a) * t;
    public static Vector2 ClampMagnitude(Vector2 vector, float maxLength) =>
        (Vector2)Vector3.ClampMagnitude(vector, maxLength);
    public static Vector2 Perpendicular(Vector2 inDirection) => new(-inDirection.y, inDirection.x);
    public static Vector2 Reflect(Vector2 inDirection, Vector2 inNormal) =>
        (Vector2)Vector3.Reflect(inDirection, inNormal);
    public static float Angle(Vector2 from, Vector2 to) => MathF.Abs(SignedAngle(from, to));
    public static float SignedAngle(Vector2 from, Vector2 to)
    {
        if (from.sqrMagnitude == 0 || to.sqrMagnitude == 0) return 0;
        float cross = from.x * to.y - from.y * to.x;
        return Mathf.Atan2(cross == 0 ? 0 : cross, Dot(from, to)) * Mathf.Rad2Deg;
    }
    public static Vector2 SmoothDamp(Vector2 current, Vector2 target, ref Vector2 currentVelocity, float smoothTime,
        float maxSpeed = Mathf.Infinity) =>
        SmoothDamp(current, target, ref currentVelocity, smoothTime, maxSpeed, Time.deltaTime);
    public static Vector2 SmoothDamp(Vector2 current, Vector2 target, ref Vector2 currentVelocity, float smoothTime,
        float maxSpeed, float deltaTime)
    {
        Vector3 velocity = currentVelocity;
        var next = Vector3.SmoothDamp(current, target, ref velocity, smoothTime, maxSpeed, deltaTime);
        currentVelocity = (Vector2)velocity;
        return (Vector2)next;
    }
}

public partial struct Vector3
{
    public static Vector3 positiveInfinity => new(Mathf.Infinity, Mathf.Infinity, Mathf.Infinity);
    public static Vector3 negativeInfinity => -positiveInfinity;
    public float this[int index]
    {
        readonly get => index switch { 0 => x, 1 => y, 2 => z, _ => throw new IndexOutOfRangeException() };
        set
        {
            if (index == 0) x = value;
            else if (index == 1) y = value;
            else if (index == 2) z = value;
            else throw new IndexOutOfRangeException();
        }
    }
    public void Scale(Vector3 scale) => this = Scale(this, scale);
    public static Vector3 Normalize(Vector3 value) => value.normalized;
    public static Vector3 Min(Vector3 a, Vector3 b) => new(MathF.Min(a.x, b.x), MathF.Min(a.y, b.y), MathF.Min(a.z, b.z));
    public static Vector3 Max(Vector3 a, Vector3 b) => new(MathF.Max(a.x, b.x), MathF.Max(a.y, b.y), MathF.Max(a.z, b.z));
    public static Vector3 LerpUnclamped(Vector3 a, Vector3 b, float t) => a + (b - a) * t;
    public static Vector3 ClampMagnitude(Vector3 vector, float maxLength)
    {
        if (maxLength <= 0) return zero;
        return vector.sqrMagnitude > maxLength * maxLength ? vector * (maxLength / vector.magnitude) : vector;
    }
    public static float Angle(Vector3 from, Vector3 to) =>
        from.sqrMagnitude == 0 || to.sqrMagnitude == 0 ? 0 :
        Mathf.Atan2(Cross(from, to).magnitude, Dot(from, to)) * Mathf.Rad2Deg;
    public static float SignedAngle(Vector3 from, Vector3 to, Vector3 axis) =>
        Angle(from, to) * Mathf.Sign(Dot(axis, Cross(from, to)));
    public static Vector3 Project(Vector3 vector, Vector3 onNormal)
    {
        float length2 = onNormal.sqrMagnitude;
        return length2 > 0 ? onNormal * (Dot(vector, onNormal) / length2) : zero;
    }
    public static Vector3 ProjectOnPlane(Vector3 vector, Vector3 planeNormal) => vector - Project(vector, planeNormal);
    public static Vector3 Reflect(Vector3 inDirection, Vector3 inNormal) => inDirection - 2 * Project(inDirection, inNormal);
    internal static Vector3 Orthogonal(Vector3 normal) =>
        Cross(normal, MathF.Abs(normal.y) < .9f ? up : right).normalized;
    public static void OrthoNormalize(ref Vector3 normal, ref Vector3 tangent)
    {
        normal.Normalize();
        if (normal == zero) normal = right;
        var axis = Cross(normal, tangent).normalized;
        tangent = axis == zero ? Orthogonal(normal) : Cross(axis, normal).normalized;
    }
    public static void OrthoNormalize(ref Vector3 normal, ref Vector3 tangent, ref Vector3 binormal)
    {
        OrthoNormalize(ref normal, ref tangent);
        var next = Cross(normal, tangent).normalized;
        binormal = Dot(next, binormal) < 0 ? -next : next;
    }

    public static Vector3 Slerp(Vector3 a, Vector3 b, float t) => SlerpUnclamped(a, b, Mathf.Clamp01(t));
    public static Vector3 SlerpUnclamped(Vector3 a, Vector3 b, float t)
    {
        float start = a.magnitude, end = b.magnitude;
        if (start <= 1e-7f || end <= 1e-7f) return LerpUnclamped(a, b, t);
        var turn = Quaternion.SlerpUnclamped(Quaternion.identity, Quaternion.FromToRotation(a, b), t);
        return turn * (a / start) * Mathf.LerpUnclamped(start, end, t);
    }
    public static Vector3 RotateTowards(Vector3 current, Vector3 target, float maxRadiansDelta, float maxMagnitudeDelta)
    {
        float start = current.magnitude, end = target.magnitude;
        if (start <= 1e-7f || end <= 1e-7f) return MoveTowards(current, target, maxMagnitudeDelta);
        var from = current / start;
        var to = target / end;
        var axis = Cross(from, to);
        float distance = Mathf.Atan2(axis.magnitude, Dot(from, to));
        float step = Mathf.Clamp(maxRadiansDelta, distance - Mathf.PI, distance);
        float length = Mathf.MoveTowards(start, end, maxMagnitudeDelta);
        if (step == distance) return to * length;
        if (axis.sqrMagnitude < 1e-12f) axis = Orthogonal(from);
        return Quaternion.AngleAxis(step * Mathf.Rad2Deg, axis) * from * length;
    }
    public static Vector3 SmoothDamp(Vector3 current, Vector3 target, ref Vector3 currentVelocity, float smoothTime,
        float maxSpeed = Mathf.Infinity) =>
        SmoothDamp(current, target, ref currentVelocity, smoothTime, maxSpeed, Time.deltaTime);
    public static Vector3 SmoothDamp(Vector3 current, Vector3 target, ref Vector3 currentVelocity, float smoothTime,
        float maxSpeed, float deltaTime)
    {
        if (deltaTime <= 0) return current;
        var step = new Mathf.Damping(smoothTime, maxSpeed, deltaTime);
        var offset = ClampMagnitude(current - target, step.Limit);
        var next = current + new Vector3(step.Change(offset.x, ref currentVelocity.x),
            step.Change(offset.y, ref currentVelocity.y), step.Change(offset.z, ref currentVelocity.z));
        if (Dot(next - target, target - current) > 0)
        {
            currentVelocity = zero;
            return target;
        }
        return next;
    }
}
