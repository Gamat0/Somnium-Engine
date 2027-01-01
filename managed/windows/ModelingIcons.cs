// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal static class ModelingIcons
{
    public static Bitmap Draw(string key, int size)
    {
        var image = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(image);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.ScaleTransform(size / 24f, size / 24f);
        using var ink = new Pen(Hex("#e2e3e5"), 1.6f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var accent = new Pen(Hex("#ffc071"), 2.3f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var fill = new SolidBrush(Hex("#ffc071"));
        void Line(params PointF[] pts) => g.DrawLines(ink, pts);
        void Dot(float x, float y) => g.FillEllipse(fill, x - 2.2f, y - 2.2f, 4.4f, 4.4f);
        switch (key)
        {
            case "Pan":
                g.DrawPolygon(ink, new PointF[] { new(8, 21), new(2, 12), new(4, 11), new(7, 14), new(6, 5),
                    new(8, 4), new(10, 11), new(10, 2), new(12.5f, 2), new(13, 11), new(15, 3),
                    new(17, 4), new(16, 12), new(19, 7), new(21, 8), new(19, 17), new(16, 21) });
                break;
            case "Move":
                for (int i = 0; i < 4; ++i)
                {
                    Line(new(12, 11), new(12, 2));
                    Line(new(9, 5), new(12, 2), new(15, 5));
                    g.TranslateTransform(12, 12); g.RotateTransform(90); g.TranslateTransform(-12, -12);
                }
                break;
            case "Rotate":
                g.DrawArc(ink, 3, 3, 18, 18, -29, 300);
                Line(new(8, 1), new(13, 3), new(10, 7));
                g.DrawEllipse(ink, 2, 9, 20, 6); Dot(12, 12);
                break;
            case "Scale":
                g.DrawRectangle(ink, 3, 3, 18, 18); g.DrawRectangle(ink, 3, 12, 9, 9);
                Line(new(10, 14), new(18, 6)); Line(new(13, 6), new(18, 6), new(18, 11));
                break;
            case "Extrude":
                Line(new(3, 12), new(3, 17), new(12, 21), new(21, 17), new(21, 12));
                Line(new(3, 10), new(12, 14), new(21, 10));
                Line(new(7, 12), new(7, 7), new(17, 7), new(17, 12)); Line(new(12, 14), new(12, 21));
                g.DrawLine(accent, 12, 6, 12, 1); g.DrawLine(accent, 9, 4, 12, 1); g.DrawLine(accent, 12, 1, 15, 4);
                break;
            case "Inset":
                g.DrawRectangle(ink, 3, 3, 18, 18); Line(new(3, 3), new(21, 21)); Line(new(3, 21), new(21, 3));
                g.FillRectangle(fill, 7, 7, 10, 10);
                break;
            case "Paint":
                g.DrawPolygon(ink, new PointF[] { new(19, 2), new(22, 5), new(11, 16), new(8, 13) });
                Line(new(11, 10), new(14, 13));
                g.FillPolygon(fill, new PointF[] { new(7, 13), new(11, 17), new(9, 20), new(2, 22), new(4, 16) });
                break;
            case "Object":
            case "Face":
            case "Vertex":
            case "Edge":
                PointF[] face = [new(3, 7), new(12, 12), new(12, 22), new(3, 17)];
                if (key == "Face") g.FillPolygon(fill, face);
                g.DrawPolygon(ink, face);
                Line(new(3, 7), new(12, 2), new(21, 7), new(21, 17), new(12, 22));
                Line(new(12, 12), new(21, 7));
                if (key == "Edge") g.DrawLine(accent, 12, 12, 12, 22);
                if (key == "Vertex") { Dot(3, 7); Dot(12, 12); Dot(21, 7); Dot(12, 22); }
                break;
            case "Undo":
            case "Redo":
                if (key == "Redo") { g.TranslateTransform(24, 0); g.ScaleTransform(-1, 1); }
                g.DrawBezier(ink, 4, 10, 14, 6, 19, 8, 21, 18);
                Line(new(7, 3), new(3, 10), new(10, 13));
                break;
        }
        return image;
    }

    public static Bitmap Shape(string shape)
    {
        var mesh = ModelingShapes.Make(shape, Vector3.One, shape == "stairs" ? 5 : 12, 0xffffff);
        var image = new Bitmap(54, 41, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(image);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var axis = Vector3.Normalize(new Vector3(-.75f, .56f, 1));
        var light = Vector3.Normalize(new Vector3(.62f, .87f, 1));
        var right = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, axis));
        var up = Vector3.Cross(axis, right);
        var screen = mesh.Points.Select(p => new PointF(27 + 23 * Vector3.Dot(p, right), 21 - 23 * Vector3.Dot(p, up))).ToArray();
        using var line = new Pen(Color.FromArgb(140, 30, 34, 38), .75f);
        foreach (int id in Enumerable.Range(0, mesh.Faces.Length).Where(i => Vector3.Dot(mesh.Normals[i], axis) > 0)
            .OrderBy(i => Vector3.Dot(mesh.FaceCenter(i), axis)))
        {
            float shade = .49f + Math.Max(-.16f, Vector3.Dot(mesh.Normals[id], light)) * .51f;
            using var brush = new SolidBrush(Color.FromArgb((int)(215 * shade), (int)(227 * shade), (int)(240 * shade)));
            var poly = mesh.Faces[id].Loop.Select(p => screen[p]).ToArray();
            g.FillPolygon(brush, poly);
            g.DrawPolygon(line, poly);
        }
        return image;
    }
}
