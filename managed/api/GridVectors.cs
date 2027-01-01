// SPDX-License-Identifier: MIT
namespace Somnium;

public struct Vector2Int(int x, int y) : IEquatable<Vector2Int>
{
    public int x = x, y = y;
    public static Vector2Int zero => default;
    public static Vector2Int one => new(1, 1);
    public static Vector2Int right => new(1, 0);
    public static Vector2Int left => -right;
    public static Vector2Int up => new(0, 1);
    public static Vector2Int down => -up;
    public readonly int sqrMagnitude => x * x + y * y;
    public readonly float magnitude => ((Vector2)this).magnitude;
    public int this[int index]
    {
        readonly get => index switch { 0 => x, 1 => y, _ => throw new IndexOutOfRangeException() };
        set
        {
            if (index == 0) x = value;
            else if (index == 1) y = value;
            else throw new IndexOutOfRangeException();
        }
    }
    public void Set(int x, int y) => (this.x, this.y) = (x, y);
    public void Clamp(Vector2Int min, Vector2Int max) => this = Min(Max(this, min), max);
    public void Scale(Vector2Int scale) => this = Scale(this, scale);
    public static Vector2Int Scale(Vector2Int a, Vector2Int b) => new(a.x * b.x, a.y * b.y);
    public static Vector2Int Min(Vector2Int a, Vector2Int b) =>
        new(Math.Min(a.x, b.x), Math.Min(a.y, b.y));
    public static Vector2Int Max(Vector2Int a, Vector2Int b) =>
        new(Math.Max(a.x, b.x), Math.Max(a.y, b.y));
    public static float Distance(Vector2Int a, Vector2Int b) => Vector2.Distance(a, b);
    public static Vector2Int FloorToInt(Vector2 v) =>
        new(Mathf.FloorToInt(v.x), Mathf.FloorToInt(v.y));
    public static Vector2Int CeilToInt(Vector2 v) =>
        new(Mathf.CeilToInt(v.x), Mathf.CeilToInt(v.y));
    public static Vector2Int RoundToInt(Vector2 v) =>
        new(Mathf.RoundToInt(v.x), Mathf.RoundToInt(v.y));
    public static implicit operator Vector2(Vector2Int v) => new(v.x, v.y);
    public static explicit operator Vector3Int(Vector2Int v) => new(v.x, v.y, 0);
    public static Vector2Int operator +(Vector2Int a, Vector2Int b) => new(a.x + b.x, a.y + b.y);
    public static Vector2Int operator -(Vector2Int a, Vector2Int b) => new(a.x - b.x, a.y - b.y);
    public static Vector2Int operator -(Vector2Int v) => new(-v.x, -v.y);
    public static Vector2Int operator *(Vector2Int a, Vector2Int b) => Scale(a, b);
    public static Vector2Int operator *(Vector2Int v, int k) => new(v.x * k, v.y * k);
    public static Vector2Int operator *(int k, Vector2Int v) => v * k;
    public static Vector2Int operator /(Vector2Int v, int k) => new(v.x / k, v.y / k);
    public static bool operator ==(Vector2Int a, Vector2Int b) => a.Equals(b);
    public static bool operator !=(Vector2Int a, Vector2Int b) => !a.Equals(b);
    public readonly bool Equals(Vector2Int other) => x == other.x && y == other.y;
    public override readonly bool Equals(object? obj) => obj is Vector2Int v && Equals(v);
    public override readonly int GetHashCode() => HashCode.Combine(x, y);
    public override readonly string ToString() => FormattableString.Invariant($"({x}, {y})");
}

public struct Vector3Int(int x, int y, int z) : IEquatable<Vector3Int>
{
    public int x = x, y = y, z = z;
    public static Vector3Int zero => default;
    public static Vector3Int one => new(1, 1, 1);
    public static Vector3Int right => new(1, 0, 0);
    public static Vector3Int left => -right;
    public static Vector3Int up => new(0, 1, 0);
    public static Vector3Int down => -up;
    public static Vector3Int forward => new(0, 0, -1);
    public static Vector3Int back => -forward;
    public readonly int sqrMagnitude => x * x + y * y + z * z;
    public readonly float magnitude => ((Vector3)this).magnitude;
    public int this[int index]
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
    public void Set(int x, int y, int z) => (this.x, this.y, this.z) = (x, y, z);
    public void Clamp(Vector3Int min, Vector3Int max) => this = Min(Max(this, min), max);
    public void Scale(Vector3Int scale) => this = Scale(this, scale);
    public static Vector3Int Scale(Vector3Int a, Vector3Int b) => new(a.x * b.x, a.y * b.y, a.z * b.z);
    public static Vector3Int Min(Vector3Int a, Vector3Int b) =>
        new(Math.Min(a.x, b.x), Math.Min(a.y, b.y), Math.Min(a.z, b.z));
    public static Vector3Int Max(Vector3Int a, Vector3Int b) =>
        new(Math.Max(a.x, b.x), Math.Max(a.y, b.y), Math.Max(a.z, b.z));
    public static float Distance(Vector3Int a, Vector3Int b) => Vector3.Distance(a, b);
    public static Vector3Int FloorToInt(Vector3 v) =>
        new(Mathf.FloorToInt(v.x), Mathf.FloorToInt(v.y), Mathf.FloorToInt(v.z));
    public static Vector3Int CeilToInt(Vector3 v) =>
        new(Mathf.CeilToInt(v.x), Mathf.CeilToInt(v.y), Mathf.CeilToInt(v.z));
    public static Vector3Int RoundToInt(Vector3 v) =>
        new(Mathf.RoundToInt(v.x), Mathf.RoundToInt(v.y), Mathf.RoundToInt(v.z));
    public static implicit operator Vector3(Vector3Int v) => new(v.x, v.y, v.z);
    public static explicit operator Vector2Int(Vector3Int v) => new(v.x, v.y);
    public static Vector3Int operator +(Vector3Int a, Vector3Int b) => new(a.x + b.x, a.y + b.y, a.z + b.z);
    public static Vector3Int operator -(Vector3Int a, Vector3Int b) => new(a.x - b.x, a.y - b.y, a.z - b.z);
    public static Vector3Int operator -(Vector3Int v) => new(-v.x, -v.y, -v.z);
    public static Vector3Int operator *(Vector3Int a, Vector3Int b) => Scale(a, b);
    public static Vector3Int operator *(Vector3Int v, int k) => new(v.x * k, v.y * k, v.z * k);
    public static Vector3Int operator *(int k, Vector3Int v) => v * k;
    public static Vector3Int operator /(Vector3Int v, int k) => new(v.x / k, v.y / k, v.z / k);
    public static bool operator ==(Vector3Int a, Vector3Int b) => a.Equals(b);
    public static bool operator !=(Vector3Int a, Vector3Int b) => !a.Equals(b);
    public readonly bool Equals(Vector3Int other) => x == other.x && y == other.y && z == other.z;
    public override readonly bool Equals(object? obj) => obj is Vector3Int v && Equals(v);
    public override readonly int GetHashCode() => HashCode.Combine(x, y, z);
    public override readonly string ToString() => FormattableString.Invariant($"({x}, {y}, {z})");
}
