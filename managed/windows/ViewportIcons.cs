// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    // Ícones vetoriais da Somnium. Coordenadas normalizadas em uma área 18 × 18.
    static void SceneIcon(Graphics g, ViewIcon icon, float x, float y, float side, Color tint)
    {
        var state = g.Save();
        g.TranslateTransform(x, y);
        g.ScaleTransform(side / 18, side / 18);
        using var p = new Pen(tint, 1.25f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        using var fill = new SolidBrush(tint);
        void Line(float x1, float y1, float x2, float y2) => g.DrawLine(p, x1, y1, x2, y2);
        void Ring(float x1, float y1, float diameter) => g.DrawEllipse(p, x1 - diameter / 2, y1 - diameter / 2, diameter, diameter);
        void Dot(float x1, float y1, float d) => g.FillEllipse(fill, x1 - d / 2, y1 - d / 2, d, d);
        void Head(params PointF[] points) => g.FillPolygon(fill, points);
        void Arrow(float endX, float endY)
        {
            var d = new Vector2(endX - 9, endY - 9);
            var unit = Vector2.Normalize(d);
            var center = new Vector2(endX, endY) - unit * 3;
            var normal = new Vector2(-unit.Y, unit.X) * 2.2f;
            Line(9, 9, center.X, center.Y);
            Head(new(endX, endY), new(center.X - normal.X, center.Y - normal.Y), new(center.X + normal.X, center.Y + normal.Y));
        }
        switch (icon)
        {
            case ViewIcon.Space:
            case ViewIcon.Local:
                if (icon == ViewIcon.Local) { g.TranslateTransform(9, 9); g.RotateTransform(24); g.TranslateTransform(-9, -9); }
                g.DrawPolygon(p, new PointF[] { new(9, 1.5f), new(16, 5), new(16, 13), new(9, 16.5f), new(2, 13), new(2, 5) });
                Line(2, 5, 9, 8.4f); Line(9, 8.4f, 16, 5); Line(9, 8.4f, 9, 16.5f);
                break;
            case ViewIcon.Hand:
                using (var hand = new GraphicsPath())
                {
                    hand.AddLines(new PointF[]{new(6,16),new(5,13),new(1,8),new(1,7),new(2,6),new(5.5f,9),
                        new(4,3),new(5,2),new(6,3),new(7.5f,7.4f),new(7.5f,1.8f),new(8.6f,.8f),new(9.5f,1.8f),new(10,7),
                        new(11.3f,2),new(12.4f,1),new(13.3f,2),new(12.5f,7.7f),new(14.8f,4),new(16,3.5f),new(16.5f,4.7f),
                        new(14.5f,12.5f),new(13,16)});
                    hand.CloseFigure(); g.FillPath(fill, hand);
                }
                break;
            case ViewIcon.Move:
                Arrow(1, 9); Arrow(9, 1); Arrow(17, 9); Arrow(9, 17);
                break;
            case ViewIcon.Rotate:
                g.DrawArc(p, 2, 2, 14, 14, 201, 132); g.DrawArc(p, 2, 2, 14, 14, 21, 132);
                Head(new(11.7f, 5.8f), new(16.2f, 7), new(16, 2));
                Head(new(6.3f, 12.2f), new(1.8f, 11), new(2, 16));
                break;
            case ViewIcon.Scale:
                g.DrawRectangle(p, 2, 10, 6, 6); Line(2, 7, 2, 2); Line(2, 2, 16, 2); Line(16, 2, 16, 16); Line(16, 16, 11, 16);
                Line(7, 11, 13, 5); Line(9, 5, 13, 5); Line(13, 5, 13, 9); break;
            case ViewIcon.Rect:
                p.DashStyle = DashStyle.Dash;
                g.DrawRectangle(p, 2.5f, 3, 13, 12);
                foreach (int i in new[] { 1, 14 }) foreach (int j in new[] { 1, 13 }) g.FillRectangle(fill, i, j, 3, 3);
                break;
            case ViewIcon.Transform:
                Ring(9, 9, 13); Arrow(9, 1); Arrow(17, 9); Line(9, 9, 4, 14); g.FillRectangle(fill, 2, 12, 4, 4);
                g.DrawEllipse(p, 6, 2, 6, 13); break;
            case ViewIcon.Snap:
                p.Color = Hex("#9bdaaf"); Ring(6, 5, 5); p.Color = tint;
                Line(13, 5, 13, 11); Line(10, 8, 16, 8);
                Head(new(5, 8), new(5, 17), new(8, 14), new(12, 14));
                break;
            case ViewIcon.Pivot:
                Arrow(9, 1); Arrow(17, 9); Line(9, 9, 3, 15); Ring(9, 9, 6); Dot(3, 15, 3); break;
            case ViewIcon.Focus:
                foreach (int i in new[] { 2, 16 }) foreach (int j in new[] { 2, 16 })
                {
                    Line(i, j, i == 2 ? 6 : 12, j); Line(i, j, i, j == 2 ? 6 : 12);
                }
                Ring(9, 9, 7); Dot(9, 9, 2); break;
            case ViewIcon.Options:
                foreach (int j in new[] { 4, 9, 14 })
                {
                    int at = j == 9 ? 5 : 12;
                    Line(2, j, at - 2, j); Line(at + 2, j, 16, j); Ring(at, j, 3.4f);
                }
                break;
            case ViewIcon.Grid:
                foreach (int i in new[] { 4, 9, 14 }) { Line(2, i, 16, i); Line(i, 2, i, 16); }
                break;
            case ViewIcon.Lighting:
                Ring(9, 9, 13); g.FillPie(fill, 2.5f, 2.5f, 13, 13, -90, 180); break;
            case ViewIcon.Sky:
                Dot(6, 4, 4);
                g.DrawLines(p, new PointF[] { new(1, 15), new(6, 10), new(8, 12), new(12, 7), new(17, 15), new(1, 15) }); break;
            case ViewIcon.Effects:
                Ring(8, 7, 5); Line(8, 2, 8, 12); Line(3, 7, 13, 7);
                Line(13, 11, 13, 17); Line(10, 14, 16, 14); Dot(4, 14, 2); Dot(14, 4, 2); break;
            case ViewIcon.Gizmos:
                g.DrawRectangle(p, 4, 4, 10, 10); Ring(9, 9, 5);
                foreach (int i in new[] { 2, 13 }) foreach (int j in new[] { 2, 13 }) g.FillRectangle(fill, i, j, 3, 3);
                break;
            case ViewIcon.Camera:
                g.FillRectangle(fill, 1, 4, 10, 9);
                Head(new(12, 7), new(17, 4), new(17, 13), new(12, 10));
                g.DrawArc(p, 5, 10, 8, 6, 0, 180); Dot(8, 15, 2); break;
            case ViewIcon.Lock:
            case ViewIcon.Unlock:
                g.FillRectangle(fill, 5, 8, 8, 6.5f);
                if (icon == ViewIcon.Lock) g.DrawArc(p, 6.5f, 3, 5, 7, 150, 230);
                else g.DrawArc(p, 6.5f, 3, 5.5f, 7, 150, 176);
                break;
        }
        g.Restore(state);
    }

    static string DirectionName(int direction) => direction switch
    {
        1 => "Direita", -1 => "Esquerda", 2 => "Superior", -2 => "Inferior", 3 => "Frontal", -3 => "Traseira", _ => ""
    };

    int AlignedDirection()
    {
        var basis = Matrix4x4.Transpose(EyePose());
        for (int i = 0; i < 3; i++)
        {
            float depth = Vector3.TransformNormal(AxisVector(i), basis).Z;
            if (Math.Abs(depth) > .9999f) return Math.Sign(depth) * (i + 1);
        }
        return 0;
    }

    void DrawOrientation(Graphics g)
    {
        int x = view.Width - 61, y = 57;
        var basis = Matrix4x4.Transpose(EyePose());
        Vector3 Axis(int i) => Vector3.TransformNormal(AxisVector(i % 3), basis);
        PointF Project(Vector3 v) => new(x + v.X, y - v.Y);
        var axes = Enumerable.Range(0, 3).SelectMany(i => new[] { 1, -1 }.Select(sign =>
            (i, sign, v: Axis(i) * sign))).OrderBy(a => a.v.Z).ToArray();

        void Arrows(bool front)
        {
            foreach (var (i, sign, v) in axes)
            {
                if ((v.Z > 0) != front || Math.Abs(v.Z) >= .91f) continue;
                int d = (i + 1) * sign;
                string key = "orientation" + d;
                var color = Hover(key) && !orientationLock ? Color.White : sign > 0 ? AxisColors[i] : Hex("#e0e6ed");
                Vector3 a = Axis(i + 1) * 5.5f, b = Axis(i + 2) * 5.5f, c = v * 13;
                Vector3[] ring = [c + a + b, c + a - b, c - a - b, c - a + b];
                var end = Project(v * (sign > 0 ? 35 : 32));
                using var fill = new SolidBrush(color);
                using var edge = new Pen(Color.FromArgb(62, 28, 34, 39), .7f);
                foreach (int j in Enumerable.Range(0, 4).OrderBy(j => ring[j].Z + ring[(j + 1) % 4].Z))
                {
                    var u = ring[j]; var w = ring[(j + 1) % 4];
                    PointF[] face = [Project(u), Project(w), end];
                    g.FillPolygon(fill, face);
                    using var tint = new SolidBrush(Color.FromArgb(Math.Clamp((int)(33 - (u.Y + w.Y - 2 * c.Y) * 4), 0, 79), 23, 30, 42));
                    g.FillPolygon(tint, face);
                }
                g.DrawPolygon(edge, ring.Select(Project).ToArray());
                float length = MathF.Sqrt(v.X * v.X + v.Y * v.Y);
                var anchor = Project(v * Math.Max(23, 17 / length));
                if (!orientationLock)
                    viewButtons.Add(new(key, new(anchor.X - 8, anchor.Y - 8, 16, 16),
                        "Vista " + DirectionName(d).ToLowerInvariant() + "   " + (sign > 0 ? "+" : "−") + "XYZ"[i], () => AlignView(d)));
                if (sign < 0) continue;
                var label = Project(v * Math.Max(43, 30 / length));
                string name = "XYZ"[i].ToString();
                ViewText(g, name, new(label.X - 8, label.Y - 6, 16, 14), Color.FromArgb(200, 20, 24, 29), 11, false, true);
                ViewText(g, name, new(label.X - 8, label.Y - 7, 16, 14), Color.White, 11, false, true);
            }
        }
        Arrows(false);
        using var outline = new Pen(Color.FromArgb(155, 51, 59, 70), .8f);
        foreach (var (i, _, v) in axes)
        {
            if (v.Z <= .0001f) continue;
            var a = Axis(i + 1) * 8; var b = Axis(i + 2) * 8; var c = v * 8;
            PointF[] face = [Project(c + a + b), Project(c + a - b), Project(c - a - b), Project(c - a + b)];
            int l = Math.Clamp((int)(190 + v.Y * 47 + v.Z * 27 - v.X * 21), 119, 245);
            using var shade = new SolidBrush(Hover("projection") && !orientationLock ? Color.White : Color.FromArgb(l, l + 5, l + 10));
            g.FillPolygon(shade, face);
            g.DrawPolygon(outline, face);
        }
        Arrows(true);
        const string tip = "Alternar perspectiva e ortográfica    Num 5";
        viewButtons.Add(new("projection", new(x - 9, y - 9, 18, 18), tip, SwitchProjection));
        var zone = new RectangleF(x - 52, y + 50, 104, 21);
        Round(g, Color.FromArgb(188, 40, 40, 40), zone, 4);
        var button = new RectangleF(zone.X, zone.Y, 84, zone.Height);
        var menu = new RectangleF(button.Right, zone.Y, 20, zone.Height);
        if (Hover("projection")) Round(g, ViewHot, button, 3);
        if (Hover("orientation-menu") || viewportMenu == ViewMenu.Orientation) Round(g, ViewActive, menu, 3);
        using var glyph = new Pen(Color.White, 1.1f);
        for (int i = -1; i <= 1; i++)
            g.DrawLine(glyph, zone.X + 6, zone.Y + 10 + i * (IsOrtho ? 3 : 5), zone.X + 17, zone.Y + 10 + i * (IsOrtho ? 3 : 2));
        int aligned = AlignedDirection();
        string labelText = FlatView ? "2D · XY" : !IsOrtho ? "Persp" : aligned != 0 ? DirectionName(aligned) : "Orto";
        ViewText(g, labelText, new(zone.X + 18, zone.Y, 66, zone.Height), Color.White, 12);
        g.DrawLines(glyph, new PointF[] { new(menu.X + 6, menu.Y + 9), new(menu.X + 10, menu.Y + 13), new(menu.X + 14, menu.Y + 9) });
        viewButtons.Add(new("projection", button, tip, SwitchProjection));
        viewButtons.Add(new("orientation-menu", menu, "Vistas e projeção", () => ToggleMenu(ViewMenu.Orientation)));
    }
    bool Hover(string key) => key == hoverName;
}
