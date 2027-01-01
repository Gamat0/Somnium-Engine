// SPDX-License-Identifier: MIT
namespace Somnium.ApiTests;

internal static partial class Program
{
    private static void GeometryQueries()
    {
        var ray = new Ray(4 * Vector3.up, 3 * Vector3.down);
        Near(ray.GetPoint(4), Vector3.zero);
        var floor = new Plane(Vector3.up, Vector3.up);
        Equal(floor.Raycast(ray, out var at), true);
        Near(at, 3);
        Near(floor.ClosestPointOnPlane(3 * Vector3.up), Vector3.up);
        Equal(floor.SameSide(Vector3.zero, Vector3.down), true);
        Equal(floor.GetSide(2 * Vector3.up), true);
        Equal(floor.flipped.GetSide(2 * Vector3.up), false);
        floor.Translate(Vector3.up);
        Near(floor.GetDistanceToPoint(2 * Vector3.up), 0);
        floor.Set3Points(Vector3.zero, Vector3.right, Vector3.up);
        Equal(floor.Raycast(ray, out at), false);
        var box = new Bounds(Vector3.zero, 4 * Vector3.one);
        Equal(box.IntersectRay(ray, out at), true);
        Near(at, 2);
        Equal(box.IntersectRay(new(Vector3.zero, Vector3.up), out at), true);
        Near(at, 0);
        Equal(box.IntersectRay(new(4 * Vector3.up, Vector3.up)), false);
        Equal(box.IntersectRay(new(3 * Vector3.right, Vector3.forward)), false);
        Equal(box.IntersectRay(new(Vector3.zero, Vector3.zero)), false);
        Equal(box.Contains(2 * Vector3.up), true);
        Equal(box.Contains(3 * Vector3.up), false);
        Near(box.SqrDistance(5 * Vector3.up), 9);
        Near(box.ClosestPoint(5 * Vector3.up), 2 * Vector3.up);
        var other = new Bounds(4 * Vector3.up, 2 * Vector3.one);
        Equal(box.Intersects(other), false);
        box.Expand(2);
        Equal(box.Intersects(other), true);
        box.Encapsulate(other);
        Near(box.max.y, 5);
        Near(box.min.y, -3);
        var rect = Rect.MinMaxRect(10, 20, 50, 40);
        Equal(Rect.PointToNormalized(rect, rect.center), .5f * Vector2.one);
        Equal(Rect.NormalizedToPoint(rect, Vector2.one), rect.max);
        Equal(rect.Contains(rect.min), true);
        Equal(rect.Contains(rect.max), false);
        Equal(rect.Overlaps(new(50, 30, 10, 10)), false);
        Equal(new Rect(6, 5, -4, -3).Contains(new(3, 3), true), true);
        rect.xMin = 30;
        Equal(rect.width, 20f);
        Equal(rect.xMax, 50f);
        Equal(Physics.Raycast(new Ray(Vector3.zero, Vector3.forward * 4), out var hit, 10, 3, false), true);
        Equal(Calls[^1].text, "3,0,10,0,0,-1");
        Equal(hit.distance, 1.5f);
        Equal(Physics.Linecast(Vector3.zero, Vector3.forward * 3, out hit, 4), true);
        Equal(Calls[^1].text, "4,1,3,0,0,-3");
        Equal(Physics.Linecast(Vector3.zero, Vector3.zero), false);
        Equal(Physics.CheckSphere(Vector3.zero, 1), true);
        Equal(Physics.CheckSphere(Vector3.zero, 1, 0), false);
        var planar = new Ray2D(Vector2.zero, 10 * Vector2.right);
        Near(planar.GetPoint(2), 2 * Vector3.right);
        Equal(Physics2D.Raycast(planar, out var hit2D, 3), true);
        Equal(Calls[^1].text, "65535,1,3,1,0,0");
        Equal(hit2D.distance, 2f);
        Equal(Physics2D.Linecast(Vector2.zero, Vector2.right * 4).hasHit, true);
        Equal(Calls[^1].text, "65535,1,4,4,0,0");
        Runtime.Reset();
    }

    private static void ColorAndGrid()
    {
        Color.RGBToHSV(Color.cyan, out var h, out var s, out var v);
        Near(h, .5f);
        Near(s, 1);
        Near(v, 1);
        Equal(Color.HSVToRGB(1, 1, 1), Color.red);
        Equal(Color.HSVToRGB(.5f, 1, 1), Color.cyan);
        Equal(Color.HSVToRGB(.5f, 0, 2), new Color(2, 2, 2));
        Equal(Color.HSVToRGB(.25f, .5f, 2, false), Color.white);
        Equal(Color.HSVToRGB(.25f, .5f, 2), new Color(1.5f, 2, 1));
        Equal(Color.yellow, new Color(1, 235 / 255f, 4 / 255f));
        Equal(Color.yellowNice, Color.yellow);
        Equal(Color.yellow.ToHex(), "#ffeb04");
        Equal(Color.softRed.ToHex(), "#dc3132");
        Equal(Color.rebeccaPurple.ToHex(), "#663399");
        Equal(Color.gray7, new Color(.7f, .7f, .7f));
        Equal(Color.maroon.ToHex(), "#b03060");
        Equal(ColorUtility.TryParseHtmlString("maroon", out var htmlMaroon), true);
        Equal(htmlMaroon.ToHex(), "#800000");
        Equal(Color.gray.ToString("F3"), "RGBA(0.500, 0.500, 0.500, 1.000)");
        Near(Mathf.GammaToLinearSpace(2), 4.5948f);
        Near(Mathf.LinearToGammaSpace(2), 1.3704f);
        Near(Color.HSVToRGB(.5f, 1, 2, true).maxColorComponent, 2);
        Color32 bytes = new(12, 80, 229, 99);
        Equal((Color32)(Color)bytes, bytes);
        Equal((Color32)((Color)bytes).linear.gamma, bytes);
        Equal(Color32.Lerp(new(0, 0, 0, 0), new(255, 255, 255, 255), .5f).r, (byte)127);
        Equal(((Color32)Color.Lerp(Color.clear, Color.white, .5f)).r, (byte)128);
        Equal(Color32.LerpUnclamped(new(4, 7, 10, 7), new(8, 11, 12, 20), 1.5f).a, (byte)26);
        Equal(bytes.ToString("D"), "RGBA(12, 80, 229, 99)");
        Equal(bytes.ToString(), "#0c50e563");
        for (int i = 0; i < 256; i++)
        {
            bytes[0] = bytes[1] = bytes[2] = (byte)i;
            bytes[3] = (byte)(255 - i);
            Color c = bytes;
            Equal((Color32)c.linear.gamma, bytes);
            Equal(ColorUtility.TryParseHtmlString("#" + ColorUtility.ToHtmlStringRGBA(c), out var html), true);
            Equal((Color32)html, bytes);
            Equal((Color)(Vector4)c, c);
        }
        for (int i = 0; i < 24; i++)
        {
            var input = Color.HSVToRGB(i / 24f, .4f, .8f);
            Color.RGBToHSV(input, out h, out s, out v);
            Near(h, i / 24f);
            Near(s, .4f);
            Near(v, .8f);
        }
        Near(Color.white.grayscale, 1);
        var vec = new Vector4(1, 2, 3, 4);
        Near(Vector4.Dot(vec, vec), 30);
        Near(vec.normalized.magnitude, 1);
        Equal(Vector4.Project(vec, new(0, 0, 0, 1)), new Vector4(0, 0, 0, 4));
        Equal((Vector4)(Color)vec, vec);
        Equal(Vector4.Lerp(vec, Vector4.zero, 2), Vector4.zero);
        Equal(Vector2Int.FloorToInt(new(-1.2f, .3f)), new Vector2Int(-2, 0));
        Equal(Vector2Int.CeilToInt(new(-1.2f, .3f)), new Vector2Int(-1, 1));
        Equal(Vector2Int.RoundToInt(new(-1.2f, .3f)), new Vector2Int(-1, 0));
        Near(Vector2Int.Distance(Vector2Int.zero, new(3, 4)), 5);
        var grid = new Vector3Int(-2, 4, 7);
        grid.Clamp(Vector3Int.zero, new(2, 3, 5));
        Equal(grid, new Vector3Int(0, 3, 5));
        grid[0] = 4;
        Equal((Vector2Int)grid, new Vector2Int(4, 3));
        Equal(Vector3Int.forward * 3, new Vector3Int(0, 0, -3));
    }
}
