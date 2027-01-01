// SPDX-License-Identifier: MIT
namespace Somnium;

public struct Ray
{
    private Vector3 axis;
    public Ray(Vector3 origin, Vector3 direction) => (this.origin, axis) = (origin, direction.normalized);
    public Vector3 origin { readonly get; set; }
    public Vector3 direction { readonly get => axis; set => axis = value.normalized; }
    public readonly Vector3 GetPoint(float distance) => origin + axis * distance;
    public override readonly string ToString() => $"{origin} → {axis}";
}

public struct Ray2D
{
    private Vector2 axis;
    public Ray2D(Vector2 origin, Vector2 direction) => (this.origin, axis) = (origin, direction.normalized);
    public Vector2 origin { readonly get; set; }
    public Vector2 direction { readonly get => axis; set => axis = value.normalized; }
    public readonly Vector2 GetPoint(float distance) => origin + axis * distance;
    public override readonly string ToString() => $"{origin} → {axis}";
}

/// <summary>Plano descrito por Dot(normal, ponto) + distance = 0.</summary>
public struct Plane
{
    private Vector3 axis;
    public Plane(Vector3 inNormal, float d) => (axis, distance) = (inNormal.normalized, d);
    public Plane(Vector3 inNormal, Vector3 inPoint) => SetNormalAndPosition(inNormal, inPoint);
    public Plane(Vector3 a, Vector3 b, Vector3 c) => Set3Points(a, b, c);
    public Vector3 normal { readonly get => axis; set => axis = value.normalized; }
    public float distance { readonly get; set; }
    public readonly Plane flipped => new(-normal, -distance);
    public void Flip() => this = flipped;
    public void Set3Points(Vector3 a, Vector3 b, Vector3 c) => SetNormalAndPosition(Vector3.Cross(b - a, c - a), a);
    public void SetNormalAndPosition(Vector3 inNormal, Vector3 inPoint)
    {
        normal = inNormal;
        distance = -Vector3.Dot(normal, inPoint);
    }
    public void Translate(Vector3 translation) => distance -= Vector3.Dot(translation, normal);
    public static Plane Translate(Plane plane, Vector3 translation)
    {
        plane.Translate(translation);
        return plane;
    }
    public readonly float GetDistanceToPoint(Vector3 point) => Vector3.Dot(normal, point) + distance;
    public readonly Vector3 ClosestPointOnPlane(Vector3 point) => point - GetDistanceToPoint(point) * normal;
    public readonly bool GetSide(Vector3 point) => GetDistanceToPoint(point) > 0;
    public readonly bool SameSide(Vector3 a, Vector3 b) => GetSide(a) == GetSide(b);
    public readonly bool Raycast(Ray ray, out float enter)
    {
        float along = Vector3.Dot(normal, ray.direction);
        if (MathF.Abs(along) < 1e-7f) { enter = 0; return false; }
        enter = -GetDistanceToPoint(ray.origin) / along;
        return enter > 0;
    }
}

/// <summary>Caixa alinhada aos eixos, com os limites incluídos.</summary>
public struct Bounds : IEquatable<Bounds>
{
    public Bounds(Vector3 center, Vector3 size) => (this.center, extents) = (center, size * .5f);
    public Vector3 center { readonly get; set; }
    public Vector3 extents { readonly get; set; }
    public Vector3 size { readonly get => 2 * extents; set => extents = value * .5f; }
    public Vector3 min { readonly get => center - extents; set => SetMinMax(value, max); }
    public Vector3 max { readonly get => center + extents; set => SetMinMax(min, value); }
    public void SetMinMax(Vector3 min, Vector3 max)
    {
        extents = (max - min) * .5f;
        center = min + extents;
    }
    public void Encapsulate(Vector3 point) => SetMinMax(Vector3.Min(min, point), Vector3.Max(max, point));
    public void Encapsulate(Bounds bounds) => SetMinMax(Vector3.Min(min, bounds.min), Vector3.Max(max, bounds.max));
    public void Expand(float amount) => Expand(amount * Vector3.one);
    public void Expand(Vector3 amount) => extents += amount * .5f;

    public readonly bool Contains(Vector3 point)
    {
        var delta = point - center;
        return MathF.Abs(delta.x) <= extents.x && MathF.Abs(delta.y) <= extents.y && MathF.Abs(delta.z) <= extents.z;
    }
    public readonly bool Intersects(Bounds bounds) => new Bounds(center, size + bounds.size).Contains(bounds.center);
    public readonly Vector3 ClosestPoint(Vector3 point) => Vector3.Min(Vector3.Max(point, min), max);
    public readonly float SqrDistance(Vector3 point) => (ClosestPoint(point) - point).sqrMagnitude;
    public readonly bool IntersectRay(Ray ray) => IntersectRay(ray, out _);
    public readonly bool IntersectRay(Ray ray, out float distance)
    {
        distance = 0;
        if (ray.direction == Vector3.zero) return false;
        float near = 0, far = float.PositiveInfinity;
        var delta = center - ray.origin;
        for (int i = 0; i < 3; i++)
        {
            float d = ray.direction[i], length = extents[i];
            if (length < 0) return false;
            if (d == 0)
            {
                if (MathF.Abs(delta[i]) > length) return false;
                continue;
            }
            float a = (delta[i] - length) / d, b = (delta[i] + length) / d;
            near = MathF.Max(near, MathF.Min(a, b));
            far = MathF.Min(far, MathF.Max(a, b));
            if (near > far) return false;
        }
        distance = near;
        return true;
    }
    public static bool operator ==(Bounds a, Bounds b) => a.Equals(b);
    public static bool operator !=(Bounds a, Bounds b) => !a.Equals(b);
    public readonly bool Equals(Bounds other) => center == other.center && extents == other.extents;
    public override readonly bool Equals(object? obj) => obj is Bounds box && Equals(box);
    public override readonly int GetHashCode() => HashCode.Combine(center, extents);
    public override readonly string ToString() => $"({center}, {size})";
}

public struct Rect : IEquatable<Rect>
{
    public Rect(float x, float y, float width, float height) =>
        (this.x, this.y, this.width, this.height) = (x, y, width, height);
    public Rect(Vector2 position, Vector2 size) : this(position.x, position.y, size.x, size.y) { }
    public static Rect zero => default;
    public float x { readonly get; set; }
    public float y { readonly get; set; }
    public float width { readonly get; set; }
    public float height { readonly get; set; }
    public float xMin { readonly get => x; set { width += x - value; x = value; } }
    public float yMin { readonly get => y; set { height += y - value; y = value; } }
    public float xMax { readonly get => x + width; set => width = value - x; }
    public float yMax { readonly get => y + height; set => height = value - y; }
    public Vector2 min { readonly get => new(xMin, yMin); set => (xMin, yMin) = (value.x, value.y); }
    public Vector2 max { readonly get => new(xMax, yMax); set => (xMax, yMax) = (value.x, value.y); }
    public Vector2 position { readonly get => new(x, y); set => (x, y) = (value.x, value.y); }
    public Vector2 size { readonly get => new(width, height); set => (width, height) = (value.x, value.y); }
    public Vector2 center { readonly get => position + .5f * size; set => position = value - .5f * size; }
    public void Set(float x, float y, float width, float height) => this = new(x, y, width, height);
    public static Rect MinMaxRect(float xmin, float ymin, float xmax, float ymax) =>
        new(xmin, ymin, xmax - xmin, ymax - ymin);
    public readonly bool Contains(Vector2 point, bool allowInverse = false)
    {
        var rect = allowInverse ? Ordered() : this;
        return point.x >= rect.xMin && point.x < rect.xMax && point.y >= rect.yMin && point.y < rect.yMax;
    }
    public readonly bool Overlaps(Rect other, bool allowInverse = false)
    {
        if (allowInverse) return Ordered().Overlaps(other.Ordered());
        return xMax > other.xMin && other.xMax > xMin && yMax > other.yMin && other.yMax > yMin;
    }
    private readonly Rect Ordered() => new(Vector2.Min(min, max), new(MathF.Abs(width), MathF.Abs(height)));
    public static Vector2 PointToNormalized(Rect rectangle, Vector2 point) =>
        new(Mathf.InverseLerp(rectangle.xMin, rectangle.xMax, point.x),
            Mathf.InverseLerp(rectangle.yMin, rectangle.yMax, point.y));
    public static Vector2 NormalizedToPoint(Rect rectangle, Vector2 normalized) =>
        new(Mathf.Lerp(rectangle.xMin, rectangle.xMax, normalized.x),
            Mathf.Lerp(rectangle.yMin, rectangle.yMax, normalized.y));
    public static bool operator ==(Rect a, Rect b) => a.Equals(b);
    public static bool operator !=(Rect a, Rect b) => !a.Equals(b);
    public readonly bool Equals(Rect other) => position == other.position && size == other.size;
    public override readonly bool Equals(object? obj) => obj is Rect rect && Equals(rect);
    public override readonly int GetHashCode() => HashCode.Combine(position, size);
    public override readonly string ToString() => $"({position}, {size})";
}
