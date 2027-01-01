// SPDX-License-Identifier: MIT
using System.Numerics;
using static System.Numerics.Vector3;

namespace Somnium.Windows;

internal sealed partial class ScatterViewport
{
    static readonly Color Cyan = Hex("#65e2f1"), Red = Hex("#ff8576"), Gold = Hex("#ffc166");
    static readonly Color[] Axis = [Hex("#f56c65"), Hex("#a5d966"), Hex("#6da6fa")];
    static readonly Vector3[] Directions = [UnitX, UnitY, UnitZ];
    Vector2 Widget => new(Width - 64, 63);
    Vector2 WidgetPoint(int i) => Widget + camera.Pixels(Directions[i]) * 40;
    static PointF P(Vector2 v) => new(v.X, v.Y);

    int WidgetHit(Point p)
    {
        var v = new Vector2(p.X, p.Y);
        if (Vector2.Distance(v, Widget) <= 10 || Math.Abs(v.Y - Widget.Y - 61) < 13 && Math.Abs(v.X - Widget.X) < 34) return -1;
        for (int k = 0; k < 3; ++k)
            if (Vector2.Distance(v, WidgetPoint(k)) < 12) return k;
        return -2;
    }

    void DrawCompass(Graphics g)
    {
        var c = Widget;
        using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var shade = new SolidBrush(Color.FromArgb(208, 36, 38, 41));
        for (int i = 0; i < 3; ++i)
        {
            var back = c - camera.Pixels(Directions[i]) * 33;
            using var behind = new Pen(Color.FromArgb(150, Color.WhiteSmoke), 2);
            g.DrawLine(behind, P(c), P(back));
            g.FillEllipse(shade, back.X - 4, back.Y - 4, 8, 8);
        }
        foreach (int i in Enumerable.Range(0, 3).OrderBy(k => Dot(Directions[k], camera.Facing)))
        {
            var pt = WidgetPoint(i);
            if (Vector2.Distance(pt, c) < 11) continue;
            using var pen = new Pen(Axis[i], 3);
            using var fill = new SolidBrush(Axis[i]);
            g.DrawLine(pen, P(c), P(pt));
            g.FillEllipse(shade, pt.X - 11, pt.Y - 10, 22, 22);
            g.FillEllipse(fill, pt.X - 10, pt.Y - 10, 20, 20);
            g.DrawString("XYZ"[i].ToString(), Face(12, true), Brushes.Black, P(pt), format);
        }
        g.FillEllipse(shade, c.X - 9, c.Y - 9, 18, 18);
        g.FillEllipse(Brushes.Gainsboro, c.X - 6, c.Y - 6, 12, 12);
        g.FillRectangle(shade, c.X - 30, c.Y + 50, 60, 22);
        g.DrawString(camera.Ortho ? "Orto" : "Persp", Face(12, true), Brushes.WhiteSmoke, c.X, c.Y + 61, format);
    }

    static void Label(Graphics g, float x, float y, string title, Color accent, int width, bool strong = false)
    {
        var font = Face(12, strong);
        float w = Math.Min(width, g.MeasureString(title, font).Width + 23);
        using var bg = new SolidBrush(Color.FromArgb(212, 35, 37, 40));
        using var stroke = new SolidBrush(accent);
        using var format = new StringFormat
        {
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.NoWrap,
            LineAlignment = StringAlignment.Center
        };
        g.FillRectangle(bg, x, y, w, 26);
        g.FillRectangle(stroke, x, y, 3, 26);
        g.DrawString(title, font, Brushes.WhiteSmoke, new RectangleF(x + 10, y, w - 13, 26), format);
    }

    Bitmap DrawOverlay()
    {
        var result = new Bitmap(Width, Height, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(result);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        Color accent = Erasing ? Red : Cyan;
        string title = doc.Library.Sources[Brush.Source].Name;
        string tool = Tool == ScatterTool.Pan ? "Navegar" : Erasing ? "Apagar" : "Pintar";
        if (hover is { } h && Tool != ScatterTool.Pan)
        {
            try
            {
                Brush.Validate(doc.Library.Sources.Length);
                string blocked = Erasing || doc.Busy ? "" : doc.Blocked(Brush, h);
                if (blocked != "") accent = Gold;
                DrawBrush(g, h, accent, blocked);
            }
            catch (InvalidDataException ex) { transient = ex.Message; }
        }
        DrawCompass(g);
        int available = Math.Max(100, Width - 160);
        if (Sampling)
        {
            Label(g, 15, 15, Tool == ScatterTool.SampleSource ? "Escolher origem" : "Escolher superfície", Cyan, available, true);
            Label(g, 15, Height - 41, "Clique na malha    •    Esc   Cancelar", Cyan, available);
            return result;
        }
        Label(g, 15, 15, tool + "    •    " + (Erasing && !Brush.EraseType ? "Todas as origens" : title), accent, available, true);
        if (Tool != ScatterTool.Pan)
        {
            string extra = Erasing ? "Apenas esta pintura" : $"Até {Brush.Amount}    •    Espaço  {Brush.Gap:F2}";
            Label(g, 15, 42, $"Raio  {Brush.Radius:F2}    •    {extra}", accent, available);
        }
        Label(g, 15, Height - 41, "Alt   Orbitar     •     Meio   Deslocar     •     Roda   Zoom     •     Shift   Apagar",
            Hex("#97a8ba"), Math.Max(125, Width - 155));
        Label(g, Width - 129, Height - 41, $"{doc.Count} no grupo", Cyan, 116, true);
        return result;
    }

    void DrawBrush(Graphics g, ScatterHit h, Color accent, string blocked)
    {
        h.Basis(out var u, out var v);
        PointF? center = Project(h.Point);
        if (center is not { } c) return;
        using var fill = new SolidBrush(Color.FromArgb(37, accent));
        using var glow = new Pen(Color.FromArgb(156, 21, 27, 33), 4);
        using var line = new Pen(accent, 2);
        using var dash = new Pen(Color.FromArgb(212, accent), 1.25f) { DashStyle = DashStyle.Dash };
        using var white = new Pen(Color.WhiteSmoke, 1.35f);
        using var ink = new SolidBrush(accent);

        void Ring(float radius, bool outer)
        {
            const int count = 56;
            var ring = new PointF?[count];
            for (int k = 0; k < count; ++k)
            {
                float a = MathF.Tau * k / count;
                var pt = h.Point + radius * (MathF.Cos(a) * u + MathF.Sin(a) * v);
                if (doc.World.Project(h.Surface, pt, h.Normal, radius) is { } sample) ring[k] = Project(sample.Point);
            }
            if (outer && ring.All(p => p != null)) g.FillPolygon(fill, ring.Select(p => p!.Value).ToArray());
            for (int i = 0; i < count; ++i)
            {
                if (ring[i] is not { } p || ring[(i + 1) % count] is not { } q) continue;
                if (outer) g.DrawLine(glow, p, q);
                g.DrawLine(outer ? line : dash, p, q);
            }
        }

        Ring(Brush.Radius, true);
        if (Erasing)
        {
            foreach (var mark in doc.Marks)
                if (doc.InEraser(Brush, h, mark) && Project(mark.Pose.Position) is { } p)
                {
                    g.DrawEllipse(line, p.X - 9, p.Y - 9, 18, 18);
                    g.DrawLine(white, p.X - 4, p.Y - 4, p.X + 4, p.Y + 4);
                    g.DrawLine(white, p.X - 4, p.Y + 4, p.X + 4, p.Y - 4);
                }
        }
        else
        {
            if (Brush.Gap < Brush.Radius * .92f && Brush.Amount > 1) Ring(Brush.Gap, false);
            if (blocked == "" && !doc.Busy)
            {
                var ghost = doc.Ghost(Brush, h);
                var source = doc.Template(Brush.Source);
                PointF? Corner(int i) => Project(ghost.Position + Transform(source.Extent.Corner(i), ghost.Variation));
                for (int k = 0; k < 8; ++k)
                    for (int mask = 1; mask <= 4; mask *= 2)
                        if ((k & mask) == 0 && Corner(k) is { } a && Corner(k | mask) is { } b)
                            g.DrawLine(dash, a, b);
            }
            if (Project(h.Point + h.Normal * Brush.Radius * .47f) is { } end)
            {
                g.DrawLine(glow, c, end);
                g.DrawLine(white, c, end);
                g.FillEllipse(Brushes.WhiteSmoke, end.X - 2.5f, end.Y - 2.5f, 5, 5);
            }
        }

        g.DrawEllipse(glow, c.X - 6, c.Y - 6, 12, 12);
        g.DrawEllipse(white, c.X - 6, c.Y - 6, 12, 12);
        g.FillEllipse(ink, c.X - 2, c.Y - 2, 4, 4);
        if (blocked != "" && Width > 290)
            Label(g, Math.Clamp(c.X + 17, 12, Width - 270), Math.Max(76, c.Y - 37), blocked, accent, 260);
    }
}
