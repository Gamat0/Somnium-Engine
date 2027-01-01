// SPDX-License-Identifier: MIT
using System.Drawing.Text;

namespace Somnium.Windows;

// Cada símbolo é composto em uma grade de 16 unidades. O atlas é criado localmente
// para a escala de desenho escolhida, sem arquivos da instalação de outro editor.
internal static class Symbols
{
    static readonly Dictionary<(string, int, int), Bitmap> atlas = [];
    public static void Draw(Graphics g, string name, int x, int y, int pixels = 16, Color? color = null)
    {
        if (name == "" || pixels < 1) return;
        var ink = color ?? Chrome.Text;
        var key = (name, pixels, ink.ToArgb());
        if (!atlas.TryGetValue(key, out var image)) atlas[key] = image = Create(name, pixels, ink);
        g.DrawImageUnscaled(image, x, y);
    }
    public static Bitmap Create(string name, int size, Color ink)
    {
        var image = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(image);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.ScaleTransform(size / 16f, size / 16f);
        using var p = new Pen(ink, 1.1f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var b = new SolidBrush(ink);
        void L(params float[] c) => g.DrawLines(p, Points(c));
        void F(params float[] c) => g.FillPolygon(b, Points(c));
        void B(float x, float y, float w, float h) => g.DrawRectangle(p, x, y, w, h);
        void R(float x, float y, float w, float h) => g.FillRectangle(b, x, y, w, h);
        void O(float x, float y, float r) => g.DrawEllipse(p, x - r, y - r, r * 2, r * 2);
        void D(float x, float y, float r) => g.FillEllipse(b, x - r, y - r, r * 2, r * 2);
        void Colorize(Color c) { p.Color = c; b.Color = c; }
        void TextMark(string v, float s)
        {
            using var f = new Font("Segoe UI", s, FontStyle.Bold, GraphicsUnit.Pixel);
            using var style = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoClip };
            g.DrawString(v, f, b, new RectangleF(-1, -1, 18, 17), style);
        }
        var divider = Hex("#262626");
        var cyan = Hex("#8BD8FB");
        var sun = Hex("#FFDF70");
        var green = Hex("#8BCC8B");
        var red = Hex("#F27B6A");
        switch (name)
        {
            case "play": F(4.7f, 2.3f, 13, 8, 4.7f, 13.7f); break;
            case "pause": R(3.5f, 3, 3, 10); R(9.5f, 3, 3, 10); break;
            case "stop": R(3.5f, 3.5f, 9, 9); break;
            case "step": F(3, 3, 10, 8, 3, 13); R(11, 3, 2, 10); break;
            case "more": D(8, 3.7f, 1); D(8, 8, 1); D(8, 12.3f, 1); break;
            case "dots": D(3.7f, 8, 1); D(8, 8, 1); D(12.3f, 8, 1); break;
            case "drop": F(3.5f, 6, 12.5f, 6, 8, 10.8f); break;
            case "right": F(6, 3, 11, 8, 6, 13); break;
            case "left": L(10, 3, 5, 8, 10, 13); break;
            case "next": L(6, 3, 11, 8, 6, 13); break;
            case "plus": p.Width = 1.6f; L(3, 8, 13, 8); L(8, 3, 8, 13); break;
            case "remove": L(3, 8, 13, 8); break;
            case "close": p.Width = 1.35f; L(4, 4, 12, 12); L(4, 12, 12, 4); break;
            case "check": p.Width = 1.6f; L(2.8f, 8.2f, 6.2f, 11.6f, 13.4f, 4.2f); break;
            case "pick": F(3, 2, 13, 8, 8, 9, 6, 14); L(7, 7, 12, 14); break;
            case "search": p.Width = 1.45f; O(6.6f, 6.4f, 4); L(9.8f, 9.5f, 13.6f, 13.5f); break;
            case "external": L(8, 3, 3, 3, 3, 13, 13, 13, 13, 9); L(8, 8, 14, 2); L(10, 2, 14, 2, 14, 6); break;
            case "undo":
            case "redo":
                if (name == "redo") { g.TranslateTransform(16, 0); g.ScaleTransform(-1, 1); }
                L(6, 3, 2, 7, 6, 11); g.DrawBezier(p, 2, 7, 10, 6, 12, 6, 14, 12); break;
            case "filter": F(1, 3, 15, 3, 9.5f, 9, 9.5f, 13, 6.5f, 14, 6.5f, 9); break;
            case "clear": L(1, 11, 8, 3, 13, 7, 8, 13, 4, 13, 1, 11); L(4, 8, 9, 12); L(10, 13, 15, 13); break;
            case "save": L(2, 2, 11, 2, 14, 5, 14, 14, 2, 14, 2, 2); B(5, 9, 6, 5); B(5, 2, 5, 4); break;
            case "export": B(2, 8, 12, 6); R(6.5f, 3, 3, 7); F(3.5f, 5.8f, 8, .8f, 12.5f, 5.8f); break;
            case "import": B(2, 11, 12, 3); R(6.5f, 1, 3, 6); F(3.5f, 6, 8, 10.2f, 12.5f, 6); break;
            case "history": g.DrawArc(p, 2, 2, 12, 12, 190, 308); F(.5f, 2, 5.2f, 6, .5f, 7.5f); L(8, 4, 8, 8, 11, 9); break;
            case "layout": B(1.5f, 2, 13, 12); L(5, 2, 5, 10, 11, 10, 11, 2); L(2, 10, 14, 10); break;
            case "layers": L(8, 1, 15, 5, 8, 9, 1, 5, 8, 1); L(1, 8, 8, 12, 15, 8); L(1, 11, 8, 15, 15, 11); break;
            case "panels": B(2, 2, 12, 12); L(5, 2, 5, 14); L(11, 2, 11, 14); L(5, 10, 11, 10); break;
            case "expand": L(2, 6, 2, 2, 6, 2); L(10, 2, 14, 2, 14, 6); L(14, 10, 14, 14, 10, 14); L(6, 14, 2, 14, 2, 10); break;
            case "settings":
                for (int i = 0; i < 3; i++) { int y = 4 + i * 4; L(2, y, 14, y); D(i == 1 ? 5 : 10, y, 1.6f); }
                break;
            case "component": B(2, 2, 12, 12); L(5, 8, 11, 8); L(8, 5, 8, 11); break;
            case "mesh":
                Colorize(cyan);
                L(1.2f, 5, 7.7f, 1.8f, 14.3f, 5, 13.4f, 11.6f, 8, 14.2f, 2.4f, 11.6f, 1.2f, 5);
                L(1.2f, 5, 8, 8, 14.3f, 5); L(7.7f, 1.8f, 8, 8, 8, 14.2f); L(2.4f, 11.6f, 8, 8, 13.4f, 11.6f); break;
            case "grid":
            case "scene":
                if (name == "scene") { L(4, 2, 4, 14); L(8, 2, 8, 14); L(12, 2, 12, 14); L(2, 4, 14, 4); L(2, 8, 14, 8); L(2, 12, 14, 12); }
                else { B(2, 2, 12, 12); for (int i = 6; i < 14; i += 4) { L(i, 2, i, 14); L(2, i, 14, i); } }
                break;
            case "game":
                g.FillEllipse(b, 1, 5, 14, 7); D(4, 9, 3.4f); D(12, 9, 3.4f);
                Colorize(divider); L(2.5f, 8.6f, 6.5f, 8.6f); L(4.5f, 6.7f, 4.5f, 10.4f); D(10.4f, 9, .92f); D(12.6f, 7.2f, .87f); break;
            case "hierarchy": L(3, 3, 3, 13); for (int i = 4; i <= 12; i += 4) { L(3, i, 5, i); R(6, i - .6f, i == 4 ? 8 : 6, 1.5f); } break;
            case "eye":
            case "hidden":
                g.DrawBezier(p, .8f, 8, 4, 2.2f, 12, 2.2f, 15.2f, 8); g.DrawBezier(p, .8f, 8, 4, 13.8f, 12, 13.8f, 15.2f, 8); D(8, 8, 2.5f);
                if (name == "hidden") { p.Width = 1.7f; L(2, 14, 14, 2); }
                break;
            case "lock":
            case "unlock":
                if (name == "lock") g.DrawArc(p, 5, 1.5f, 6, 7, 180, 180); else g.DrawArc(p, 5, 1.5f, 6, 7, 181, 115);
                L(5, 5, 5, 7); if (name == "lock") L(11, 5, 11, 7); B(3, 7, 10, 7); D(8, 10.4f, 1); break;
            case "pin": F(8, 1, 14, 7, 11, 7, 8, 12, 4, 8, 9, 5); L(2, 14, 7, 9); break;
            case "tag": F(2, 2, 9, 2, 15, 8, 8, 15, 2, 9); Colorize(divider); D(5.5f, 5.5f, 1.5f); break;
            case "folder":
            case "open":
                F(1.5f, 3, 6.3f, 3, 8, 5, 14, 5, 14, 13, 1.5f, 13); if (name == "open") { Colorize(divider); F(2, 13, 4, 6, 16, 6, 14, 13); Colorize(ink); F(2, 13, 4.6f, 7, 15.5f, 7, 13, 13); }
                break;
            case "star":
                var star = Enumerable.Range(0, 10).Select(i => new PointF(8 + MathF.Sin(i * MathF.PI / 5) * (i % 2 == 0 ? 7 : 3.25f), 8 - MathF.Cos(i * MathF.PI / 5) * (i % 2 == 0 ? 7 : 3.25f))).ToArray();
                g.FillPolygon(b, star); break;
            case "inspect":
            case "help":
            case "error":
            case "info":
                if (name == "error") Colorize(red);
                D(8, 8, 5.9f); Colorize(divider);
                if (name == "help") TextMark("?", 11); else if (name == "error") TextMark("!", 11); else { D(8, 4.9f, 1); R(7.1f, 7, 1.8f, 4.5f); }
                break;
            case "book":
            case "tutorial":
                L(1, 3, 5, 3, 8, 5, 11, 3, 15, 3, 15, 13, 11, 13, 8, 14, 5, 13, 1, 13, 1, 3); L(8, 5, 8, 14); break;
            case "script": Colorize(green); TextMark("C#", 10); break;
            case "console": B(2.5f, 2, 11, 12); L(3, 5, 13, 5); L(5, 8, 10, 8); L(5, 11, 9, 11); break;
            case "camera": B(1, 5, 10, 8); F(11, 8, 15, 5, 15, 13, 11, 10); D(4, 3, 1.8f); D(8, 3, 1.8f); break;
            case "sun":
                Colorize(sun); D(8, 8, 3.3f); p.Width = 1.25f;
                for (int i = 0; i < 8; i++)
                {
                    float t = i * MathF.PI / 4, x = MathF.Sin(t), y = MathF.Cos(t);
                    L(8 + x * 5, 8 + y * 5, 8 + x * 6.65f, 8 + y * 6.65f);
                }
                break;
            case "light":
                Colorize(sun); O(8, 5.8f, 4.15f);
                L(5.2f, 9, 6, 11, 10, 11, 10.8f, 9); L(6.4f, 13, 9.6f, 13); L(7.2f, 14.5f, 8.8f, 14.5f);
                L(6.6f, 5.2f, 8, 7.3f, 9.4f, 5.2f); break;
            case "spot":
                Colorize(sun); F(1.5f, 5.5f, 5.5f, 1.5f, 8, 4, 4, 8);
                L(4, 8, 8, 4, 14.8f, 9.3f, 9.3f, 14.8f, 4, 8); L(9, 14, 14, 9); break;
            case "ambient":
                Colorize(cyan); O(8, 8, 6.2f); g.FillPie(b, 3.3f, 3.3f, 9.4f, 9.4f, 180, 180);
                Colorize(sun); L(3, 9.5f, 13, 9.5f); L(5, 11.6f, 11, 11.6f); break;
            case "performance":
                L(2, 2, 2, 14, 14, 14);
                L(4, 10, 7, 6, 10, 9, 14, 3); break;
            case "graphics":
                B(1, 2.5f, 14, 9); L(8, 12, 8, 14); L(5, 14, 11, 14); break;
            case "scriptMonitor":
                B(1.5f, 2.5f, 13, 9.5f); L(5, 14, 11, 14); Colorize(green);
                L(3.5f, 7.8f, 5.4f, 7.8f, 7, 4.8f, 9.1f, 10, 10.5f, 7.2f, 12.5f, 7.2f); break;
            case "cube":
            case "model":
            case "prefab":
            case "project":
                if (name == "prefab" || name == "model") Colorize(cyan);
                L(1.8f, 4.8f, 8, 1.5f, 14.2f, 4.8f, 14.2f, 11.2f, 8, 14.5f, 1.8f, 11.2f, 1.8f, 4.8f); L(2, 5, 8, 8, 14, 5); L(8, 8, 8, 14.5f);
                if (name == "prefab" || name == "project") F(2.6f, 5, 8, 2.2f, 13.5f, 5, 8, 7.5f);
                break;
            case "material":
            case "ball":
                using (var path = new GraphicsPath())
                {
                    path.AddEllipse(1.4f, 1.4f, 13.2f, 13.2f);
                    using var radial = new PathGradientBrush(path)
                    {
                        CenterPoint = new PointF(5, 4),
                        CenterColor = Color.White,
                        SurroundColors = [name == "material" ? Hex("#176092") : Hex("#454545")]
                    };
                    g.FillPath(radial, path);
                }
                Colorize(name == "material" ? Hex("#71CAFA") : ink); O(8, 8, 6.45f); Colorize(Color.White); D(5.4f, 5, 1.55f); break;
            case "layer": F(1, 5, 8, 1, 15, 5, 8, 9); L(1, 8, 8, 12, 15, 8); L(1, 11, 8, 15, 15, 11); break;
            case "particles": D(5, 6, 3); D(10, 3, 1.5f); D(11, 10, 2.6f); D(5, 13, 1.8f); break;
            case "animation": case "animator": Colorize(cyan); B(2, 5, 12, 9); L(2, 5, 1, 2, 13, 1, 14, 4, 2, 5); F(6, 6.5f, 11, 9.5f, 6, 12.5f); break;
            case "ui": B(1, 2, 14, 10); L(6, 14, 10, 14); L(8, 12, 8, 14); break;
            case "image": Colorize(cyan); B(1, 2, 14, 12); D(11, 5.3f, 1.4f); F(2, 13, 6, 7, 9, 10, 11, 8, 14, 13); break;
            case "audio": case "sound": F(1, 6, 4, 6, 8, 3, 8, 13, 4, 10, 1, 10); g.DrawArc(p, 6, 4, 7, 8, -70, 140); g.DrawArc(p, 6, 2, 10, 12, -65, 130); break;
            case "collider": Colorize(green); B(2, 2, 12, 12); D(2, 2, 1.6f); D(14, 14, 1.6f); D(2, 14, 1.6f); D(14, 2, 1.6f); break;
            case "transform":
            case "empty":
                p.Width = 1.6f; Colorize(red); L(7, 10, 13.3f, 13.2f); F(15, 14, 11, 14, 13, 11);
                Colorize(green); L(7, 10, 7, 3); F(7, 1, 5, 5, 9, 5); Colorize(cyan); L(7, 10, 2, 13); F(1, 14, 4, 10, 5, 14);
                Colorize(ink); D(7, 10, 1.6f); break;
            case "duplicate": B(1.8f, 1.8f, 9, 9); Colorize(divider); R(5, 5, 9, 9); Colorize(ink); B(5, 5, 9, 9); break;
            case "link": L(6, 5, 9, 2, 12, 2, 14, 4, 14, 7, 11, 10); L(5, 6, 2, 9, 2, 12, 4, 14, 7, 14, 10, 11); L(5.4f, 10.6f, 10.6f, 5.4f); break;
            case "pipette": F(8, 6, 13, 1, 15, 3, 10, 8); L(1, 15, 3, 11, 8, 6, 10, 8, 5, 13, 1, 15); L(6, 4, 12, 10); break;
            case "target": O(8, 8, 5); D(8, 8, 2); L(1, 8, 4, 8); L(12, 8, 15, 8); L(8, 1, 8, 4); L(8, 12, 8, 15); break;
            case "isolate":
                L(5, 2, 2, 2, 2, 5); L(11, 2, 14, 2, 14, 5);
                L(5, 14, 2, 14, 2, 11); L(11, 14, 14, 14, 14, 11);
                L(4, 6, 8, 4, 12, 6, 12, 10, 8, 12, 4, 10, 4, 6);
                L(4, 6, 8, 8, 12, 6); L(8, 8, 8, 12); break;
            case "package": B(2, 5, 12, 9); B(1, 2, 14, 3); R(6, 7, 4, 1.5f); break;
            default: B(2.5f, 2.5f, 11, 11); L(5, 5, 11, 5); L(5, 8, 10, 8); L(5, 11, 8, 11); break;
        }
        return image;
    }

    static PointF[] Points(float[] raw)
    {
        var points = new PointF[raw.Length / 2];
        for (int i = 0; i < points.Length; i++) points[i] = new PointF(raw[i * 2], raw[i * 2 + 1]);
        return points;
    }
}
