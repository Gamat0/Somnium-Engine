// SPDX-License-Identifier: MIT
using System.Globalization;

namespace Somnium.ApiTests;

internal static partial class Program
{
    private static void GridBoundsQueries()
    {
        var start = new Vector2Int(3, -1);
        var extent = new Vector2Int(-2, 2);
        var rect = new RectInt(in start, in extent);
        var other = new RectInt(1, -1, 2, 2);
        Equal(rect.min, other.min);
        Equal(rect.max, other.max);
        Equal(rect != other, true);
        Equal(rect.Equals(in other), false);
        Equal(rect.center, new Vector2(2, 0));
        Equal(rect.Overlaps(in other), true);
        Equal(rect.Contains(in start), false);
        Equal(rect.Contains(new Vector2Int(1, -1)), true);
        Equal(rect.Equals((object)new RectInt(3, -1, -2, 2)), true);
        Equal(rect.GetHashCode(), new RectInt(start, extent).GetHashCode());
        var signs = new NumberFormatInfo { NegativeSign = "!" };
        Equal(rect.ToString("D2", signs), "(x:03, y:!01, width:!02, height:02)");

        var points = new List<Vector2Int>();
        foreach (var p in rect.allPositionsWithin) points.Add(p);
        Equal(points.SequenceEqual([new(1, -1), new(2, -1), new(1, 0), new(2, 0)]), true);
        var row = new RectInt(int.MinValue, int.MaxValue - 1, 2, 1).allPositionsWithin;
        Equal(row.MoveNext(), true);
        Equal(row.Current.x, int.MinValue);
        Equal(row.MoveNext(), true);
        Equal(row.Current.x, int.MinValue + 1);
        Equal(row.MoveNext(), false);
        Equal(row.MoveNext(), false);
        rect.SetMinMax(in start, in extent);
        Equal(rect.size, new Vector2Int(-5, 3));
        rect.min = new(1, 0);
        Equal(rect.size, new Vector2Int(2, 2));
        rect.max = new(6, 5);
        rect.ClampToBounds(in other);
        Equal(rect, new RectInt(1, 0, 2, 1));
        Equal(new RectInt(0, 0, 0, 4).allPositionsWithin.MoveNext(), false);
        Equal(new RectInt(0, 0, 4, 0).allPositionsWithin.MoveNext(), false);

        var corner = new Vector3Int(3, -1, -4);
        var span = new Vector3Int(-2, 2, 2);
        var box = new BoundsInt(in corner, in span);
        var same = new BoundsInt(3, -1, -4, -2, 2, 2);
        Equal(box.Equals(in same), true);
        Equal(box.GetHashCode(), same.GetHashCode());
        Equal(box.center, new Vector3(2, 0, -3));
        Equal(box.Contains(in corner), false);
        Equal(box.Contains(box.min), true);
        Equal(box.ToString("D2", signs), "Position: (03, !01, !04), Size: (!02, 02, 02)");
        var cells = box.allPositionsWithin;
        box.position = Vector3Int.zero;
        Equal(cells.MoveNext(), true);
        var copy = cells.GetEnumerator();
        Equal(copy.MoveNext(), true);
        Equal(copy.Current, new Vector3Int(2, -1, -4));
        Equal(cells.Current, new Vector3Int(1, -1, -4));
        cells.Reset();
        var volume = new List<Vector3Int>();
        foreach (var p in cells) volume.Add(p);
        Equal(volume.Count, 8);
        Equal(volume[2], new Vector3Int(1, 0, -4));
        Equal(volume[4], new Vector3Int(1, -1, -3));
        Equal(volume[^1], new Vector3Int(2, 0, -3));
        foreach (var size in new[] { new Vector3Int(0, 2, 2), new Vector3Int(2, 0, 2), new Vector3Int(2, 2, 0) })
            Equal(new BoundsInt(corner, size).allPositionsWithin.MoveNext(), false);
        box.SetMinMax(in corner, in span);
        Equal(box.size, new Vector3Int(-5, 3, 6));
        box.min = new(1, -1, -3);
        box.max = new(4, 8, 0);
        box.ClampToBounds(in same);
        Equal(box, new BoundsInt(1, -1, -3, 2, 2, 1));
    }
}
