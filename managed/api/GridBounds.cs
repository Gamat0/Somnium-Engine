// SPDX-License-Identifier: MIT
using System.Collections;
using System.Globalization;

namespace Somnium;

/// <summary>Região de células 2D. As bordas mínimas entram na região e as máximas ficam de fora.</summary>
public struct RectInt : IEquatable<RectInt>, IFormattable
{
    // Não normalizar os campos. O sinal do tamanho faz parte do valor, mesmo
    // quando duas regiões têm as mesmas células.
    private Vector2Int origin, extent;

    public RectInt(int xMin, int yMin, int width, int height) =>
        (origin, extent) = (new Vector2Int(xMin, yMin), new Vector2Int(width, height));
    public RectInt(Vector2Int position, Vector2Int size) : this(in position, in size) { }
    public RectInt(in Vector2Int position, in Vector2Int size) => (origin, extent) = (position, size);
    public static RectInt zero => default;
    public Vector2Int position { readonly get => origin; set => origin = value; }
    public Vector2Int size { readonly get => extent; set => extent = value; }
    public int x { readonly get => origin.x; set => origin.x = value; }
    public int y { readonly get => origin.y; set => origin.y = value; }
    public int width { readonly get => extent.x; set => extent.x = value; }
    public int height { readonly get => extent.y; set => extent.y = value; }
    public readonly Vector2 center => new(x + width * .5f, y + height * .5f);
    public int xMin { readonly get => Math.Min(x, x + width); set { width = xMax - value; x = value; } }
    public int yMin { readonly get => Math.Min(y, y + height); set { height = yMax - value; y = value; } }
    public int xMax { readonly get => Math.Max(x, x + width); set => width = value - x; }
    public int yMax { readonly get => Math.Max(y, y + height); set => height = value - y; }
    public Vector2Int min { readonly get => new(xMin, yMin); set => SetMinMax(value, max); }
    public Vector2Int max { readonly get => new(xMax, yMax); set => extent = value - origin; }
    public void SetMinMax(Vector2Int minPosition, Vector2Int maxPosition) => SetMinMax(in minPosition, in maxPosition);
    public void SetMinMax(in Vector2Int minPosition, in Vector2Int maxPosition) =>
        (origin, extent) = (minPosition, maxPosition - minPosition);
    public void ClampToBounds(RectInt bounds) => ClampToBounds(in bounds);
    public void ClampToBounds(in RectInt bounds)
    {
        var limit = bounds.max;
        origin.Clamp(bounds.min, limit);
        extent = Vector2Int.Min(extent, limit - origin);
    }
    public readonly bool Contains(Vector2Int position) => Contains(in position);
    public readonly bool Contains(in Vector2Int position) =>
        position.x >= xMin && position.x < xMax && position.y >= yMin && position.y < yMax;
    public readonly bool Overlaps(RectInt other) => Overlaps(in other);
    public readonly bool Overlaps(in RectInt other) =>
        xMin < other.xMax && other.xMin < xMax && yMin < other.yMax && other.yMin < yMax;
    public readonly PositionEnumerator allPositionsWithin => new(min, max);

    public struct PositionEnumerator : IEnumerator<Vector2Int>
    {
        private readonly Vector2Int first, limit;
        private Vector2Int cell;
        public PositionEnumerator(in Vector2Int min, in Vector2Int max)
        {
            first = min; limit = max; Reset();
        }
        public readonly PositionEnumerator GetEnumerator() => this;
        public readonly Vector2Int Current => cell;
        readonly object IEnumerator.Current => cell;
        public void Reset() => cell = new(unchecked(first.x - 1), first.y);
        public bool MoveNext()
        {
            if (cell.y >= limit.y) return false;
            cell.x = unchecked(cell.x + 1);
            if (cell.x < limit.x) return true;
            cell.x = first.x;
            return first.x < limit.x && ++cell.y < limit.y;
        }
        readonly void IDisposable.Dispose() { }
    }

    public static bool operator ==(RectInt lhs, RectInt rhs) => lhs.Equals(in rhs);
    public static bool operator !=(RectInt lhs, RectInt rhs) => !lhs.Equals(in rhs);
    public readonly bool Equals(RectInt other) => Equals(in other);
    public readonly bool Equals(in RectInt other) => origin == other.origin && extent == other.extent;
    public override readonly bool Equals(object? other) => other is RectInt rect && Equals(in rect);
    public override readonly int GetHashCode() => HashCode.Combine(origin, extent);
    public override readonly string ToString() => ToString(null, null);
    public readonly string ToString(string? format) => ToString(format, null);
    public readonly string ToString(string? format, IFormatProvider? formatProvider)
    {
        string Number(int value) => value.ToString(format, formatProvider ?? CultureInfo.InvariantCulture);
        return $"(x:{Number(x)}, y:{Number(y)}, width:{Number(width)}, height:{Number(height)})";
    }
}

/// <summary>Caixa de células 3D alinhada aos eixos. A enumeração avança por X, depois Y e Z.</summary>
public struct BoundsInt : IEquatable<BoundsInt>, IFormattable
{
    private Vector3Int origin, extent;

    public BoundsInt(int xMin, int yMin, int zMin, int sizeX, int sizeY, int sizeZ) =>
        (origin, extent) = (new Vector3Int(xMin, yMin, zMin), new Vector3Int(sizeX, sizeY, sizeZ));
    public BoundsInt(Vector3Int position, Vector3Int size) : this(in position, in size) { }
    public BoundsInt(in Vector3Int position, in Vector3Int size) => (origin, extent) = (position, size);
    public Vector3Int position { readonly get => origin; set => origin = value; }
    public Vector3Int size { readonly get => extent; set => extent = value; }
    public int x { readonly get => origin.x; set => origin.x = value; }
    public int y { readonly get => origin.y; set => origin.y = value; }
    public int z { readonly get => origin.z; set => origin.z = value; }
    public readonly Vector3 center => new(x + extent.x * .5f, y + extent.y * .5f, z + extent.z * .5f);
    public int xMin { readonly get => Math.Min(x, x + extent.x); set { extent.x = xMax - value; x = value; } }
    public int yMin { readonly get => Math.Min(y, y + extent.y); set { extent.y = yMax - value; y = value; } }
    public int zMin { readonly get => Math.Min(z, z + extent.z); set { extent.z = zMax - value; z = value; } }
    public int xMax { readonly get => Math.Max(x, x + extent.x); set => extent.x = value - x; }
    public int yMax { readonly get => Math.Max(y, y + extent.y); set => extent.y = value - y; }
    public int zMax { readonly get => Math.Max(z, z + extent.z); set => extent.z = value - z; }
    public Vector3Int min { readonly get => new(xMin, yMin, zMin); set => SetMinMax(value, max); }
    public Vector3Int max { readonly get => new(xMax, yMax, zMax); set => extent = value - origin; }
    public void SetMinMax(Vector3Int minPosition, Vector3Int maxPosition) => SetMinMax(in minPosition, in maxPosition);
    public void SetMinMax(in Vector3Int minPosition, in Vector3Int maxPosition) =>
        (origin, extent) = (minPosition, maxPosition - minPosition);
    public void ClampToBounds(BoundsInt bounds) => ClampToBounds(in bounds);
    public void ClampToBounds(in BoundsInt bounds)
    {
        var limit = bounds.max;
        origin.Clamp(bounds.min, limit);
        extent = Vector3Int.Min(extent, limit - origin);
    }
    public readonly bool Contains(Vector3Int position) => Contains(in position);
    public readonly bool Contains(in Vector3Int position) =>
        position.x >= xMin && position.x < xMax && position.y >= yMin && position.y < yMax &&
        position.z >= zMin && position.z < zMax;
    public readonly PositionEnumerator allPositionsWithin => new(min, max);

    public struct PositionEnumerator : IEnumerator<Vector3Int>
    {
        private readonly Vector3Int first, limit;
        private Vector3Int cell;
        public PositionEnumerator(in Vector3Int min, in Vector3Int max)
        {
            first = min; limit = max; Reset();
        }
        public readonly PositionEnumerator GetEnumerator() => this;
        public readonly Vector3Int Current => cell;
        readonly object IEnumerator.Current => cell;
        public void Reset() => cell = new(unchecked(first.x - 1), first.y, first.z);
        public bool MoveNext()
        {
            if (cell.z >= limit.z || cell.y >= limit.y) return false;
            cell.x = unchecked(cell.x + 1);
            if (cell.x < limit.x) return true;
            cell.x = first.x;
            if (first.x >= limit.x) return false;
            if (++cell.y < limit.y) return true;
            cell.y = first.y;
            return ++cell.z < limit.z;
        }
        readonly void IDisposable.Dispose() { }
    }

    public static bool operator ==(BoundsInt lhs, BoundsInt rhs) => lhs.Equals(in rhs);
    public static bool operator !=(BoundsInt lhs, BoundsInt rhs) => !lhs.Equals(in rhs);
    public readonly bool Equals(BoundsInt other) => Equals(in other);
    public readonly bool Equals(in BoundsInt other) => origin == other.origin && extent == other.extent;
    public override readonly bool Equals(object? other) => other is BoundsInt box && Equals(in box);
    public override readonly int GetHashCode() => HashCode.Combine(origin, extent);
    public override readonly string ToString() => ToString(null, null);
    public readonly string ToString(string? format) => ToString(format, null);
    public readonly string ToString(string? format, IFormatProvider? formatProvider)
    {
        string Number(int value) => value.ToString(format, formatProvider ?? CultureInfo.InvariantCulture);
        string Triple(Vector3Int value) => $"({Number(value.x)}, {Number(value.y)}, {Number(value.z)})";
        return $"Position: {Triple(origin)}, Size: {Triple(extent)}";
    }
}
