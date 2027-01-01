// SPDX-License-Identifier: MIT
using System.Numerics;
using static System.Numerics.Vector3;

namespace Somnium.Windows;

internal sealed partial class SplineViewport
{
    static readonly Color[] AxisColors = [Hex("#ef6359"), Hex("#95cf62"), Hex("#559bf6")];
    static readonly Color Highlight = Hex("#ffbd55"), CurveInk = Hex("#8be5eb");
    GraphicsDevice? device;
    SplineMesh? uploaded;
    SplineTexture? texture;
    internal SplineObject? ObjectPreview;
    SplineObject? lastObject;
    string? failure;

    protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); dirty = true; }
    protected override void OnHandleDestroyed(EventArgs e)
    {
        device?.Dispose(); device = null;
        uploaded = null; texture = null; lastObject = null; dirty = true;
        base.OnHandleDestroyed(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width < 2 || Height < 2) return;
        if (failure == null)
            try { Render(); return; }
            catch (Exception ex) when (ex is GraphicsException or DllNotFoundException or EntryPointNotFoundException)
            { failure = "Prévia indisponível   •   " + ex.Message; }
        e.Graphics.Clear(BackColor);
        PaintText(e.Graphics, failure, ClientRectangle, 13, Ink, false, TextFormatFlags.WordBreak);
    }

    internal Bitmap Snapshot() { Render(); return device!.Capture(); }

    void Render()
    {
        Prepare();
        if (device == null)
        {
            device = new(Handle, Width, Height, Path.Combine(Root, "Shaders"), warp);
            device.Mesh(2, Geometry.Shape("overlay"));
            device.Mesh(3, Geometry.Shape("cone"));
            device.Mesh(4, Geometry.Shape("sphere"));
        }
        device.Resize(Width, Height);
        if (!ReferenceEquals(uploaded, Result))
        {
            device.Mesh(1, Result.Geometry);
            uploaded = Result;
            dirty = true;
        }
        if (!ReferenceEquals(texture, State.Path.Texture))
        {
            if (State.Path.Texture != null)
            {
                using var image = TextureDecoder.Decode(State.Path.Texture.Png);
                device.Texture(2, image);
            }
            texture = State.Path.Texture;
        }
        var frame = new FrameData
        {
            ViewProjection = Camera.ViewProjection,
            EyeTime = new(Camera.Eye, 0),
            BackgroundFog = new(.037f, .04f, .046f, 0),
            SkyPower = new(1.5f, 1.6f, 1.78f, 1),
            Ground = new(.76f, .71f, .68f, 0),
            SunDirection = new(Normalize(-UnitX + 2 * UnitY + 1.3f * UnitZ), 0),
            SunPower = new(1, .955f, .89f, 2.8f)
        };
        var draws = new List<DrawData>(Markers ? Placement.Copies + 5 : 5);
        if (Grid && !Clean)
        {
            float scale = Math.Max(Step, .01f);
            while (scale * 48 < Camera.Distance) scale *= 10;
            draws.Add(new(2, Camera.Basis)
            {
                Flags = DrawFlags.Overlay | DrawFlags.Backdrop | DrawFlags.Grid,
                Surface = new(Camera.Extent, Camera.Ortho ? 1 : 0, Math.Abs(Camera.Facing.Z) > .999f ? 1 : 0),
                VelocityGravity = new(scale, 0, 0, 0)
            });
        }
        if (ShowMesh || Clean)
            draws.Add(new(1, Matrix4x4.Identity) { Texture = texture == null ? 0 : 2, Flags = DrawFlags.Wrap | Display });

        if (!ReferenceEquals(ObjectPreview, lastObject))
        {
            if (ObjectPreview != null) device.Mesh(5, ObjectPreview.Geometry);
            lastObject = ObjectPreview;
        }
        void Marker(SplineFrame at, bool travel)
        {
            if (ObjectPreview != null && (!Markers || ObjectPreview.Geometry.Indices.Length * (long)Placement.Copies <= 6000000))
            {
                draws.Add(ObjectPreview.Draw(at, Placement, travel && Markers));
                return;
            }
            float w = State.Path.Width * at.Scale;
            float size = Math.Clamp(w * (travel ? .31f : .2f), .012f * Result.Radius, .14f * Result.Radius);
            var basis = at.Matrix;
            basis.Translation = Placement.Position(at) + at.Up * ((State.Path.Shape == SplineShape.Tube ? w * .5f : 0) + size * .67f);
            bool facing = Placement.Facing != SplineFacing.Keep;
            float rotation = Placement.Facing == SplineFacing.Back ? -MathF.PI / 2 : MathF.PI / 2;
            var world = Matrix4x4.CreateScale(size, facing ? 2 * size : size, size) * Matrix4x4.CreateRotationX(rotation) * basis;
            draws.Add(new(facing ? 3 : 4, world)
            {
                Color = travel ? new(1, .32f, .06f, 1) : new(.15f, .81f, .83f, 1),
                EmissionMetal = travel ? new(.18f, .03f, 0, 0) : new(0, .045f, .065f, 0)
            });
        }
        if (Markers)
            foreach (var at in Samples.Distribute(Placement.Copies, Placement.IncludeEnds)) Marker(at, false);
        if (Moving) Marker(Samples.Fraction(Phase), true);

        if (!Clean)
        {
            if (dirty)
            {
                using var bitmap = Overlay();
                device.Texture(1, bitmap);
                dirty = false;
            }
            draws.Add(new(2, Matrix4x4.Identity)
            { Texture = 1, Flags = DrawFlags.Overlay | DrawFlags.Unlit | DrawFlags.Alpha });
        }
        device.Render(frame, System.Runtime.InteropServices.CollectionsMarshal.AsSpan(draws), false);
    }

    static PointF P(Vector2 p) => new(p.X, p.Y);
    static Color InkBox => Color.FromArgb(199, 28, 30, 32);

    Bitmap Overlay()
    {
        var image = new Bitmap(Width, Height, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(image);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        if (ControlsVisible)
        {
            DrawCurve(g);
            DrawKnots(g);
        }
        if (stroke.Count > 0)
        {
            using var pen = new Pen(closeStroke ? Hex("#90e29a") : Highlight, 2.6f);
            for (int i = 1; i < stroke.Count; i++)
                if (Project(stroke[i - 1], out var a, 5000) && Project(stroke[i], out var b, 5000))
                    g.DrawLine(pen, P(a), P(b));
            g.DrawEllipse(pen, origin.X - 12, origin.Y - 12, 24, 24);
        }
        DrawNavigation(g);
        string type = State.Path.Shape switch { SplineShape.Road => "Estrada", SplineShape.Tube => "Tubo", _ => "Fita" };
        Badge(g, $"{type}    ·    {Samples.Length:0.00} u", 14, 14, true);
        Badge(g, $"{State.Path.Knots.Length} pontos     {Result.Geometry.Indices.Length / 3} triângulos", 14, 42);
        if (value != "") Badge(g, value, 14, Height - 39, true);
        else if (Width > 530) Badge(g, "Direito  Orbitar       Meio  Pan       Roda  Zoom       F  Focar       Duplo clique  Inserir", 14, Height - 39);
        return image;
    }

    static void Badge(Graphics g, string text, int x, int y, bool bold = false)
    {
        var font = Face(12, bold);
        Round(g, InkBox, new(x, y, g.MeasureString(text, font).Width + 17, 24), 4);
        using var fill = new SolidBrush(bold ? Hex("#efefef") : Hex("#cfd2d6"));
        g.DrawString(text, font, fill, x + 8, y + 4);
    }

    void DrawCurve(Graphics g)
    {
        using var line = new Pen(CurveInk, 1.7f);
        using var selected = new Pen(Highlight, 2.25f);
        using var shade = new Pen(Color.FromArgb(140, 24, 26, 28), 4.5f);
        using var tangent = new Pen(Hex("#9dda72"), 1.3f) { EndCap = LineCap.ArrowAnchor };
        using var right = new Pen(Hex("#ee7970"), 1.3f);
        var frames = Samples.Frames;
        for (int i = 0; i < frames.Length - 1; i++)
        {
            var frame = frames[i];
            if (!Project(frame.Point, out var p, 5000) || !Project(frames[i + 1].Point, out var q, 5000)) continue;
            var pen = frame.Segment == hover.Segment ? selected : line;
            g.DrawLine(shade, P(p), P(q));
            g.DrawLine(pen, P(p), P(q));
            if (i % Math.Max(1, State.Path.Resolution / 4) == 0 && FramesVisible)
            {
                g.DrawLine(tangent, P(p), P(p + Camera.Pixels(frame.Up) * 31));
                g.DrawLine(right, P(p), P(p + Camera.Pixels(frame.Right) * 24));
            }
            if (i % State.Path.Resolution != State.Path.Resolution / 2) continue;
            var direction = Camera.Pixels(frame.Forward);
            if (direction.LengthSquared() < .005f) continue;
            direction = Vector2.Normalize(direction);
            var side = new Vector2(direction.Y, -direction.X);
            g.DrawLines(pen, new PointF[] { P(p - direction * 6 + side * 5), P(p + direction * 4), P(p - direction * 6 - side * 5) });
        }
        if (hover.Segment >= 0 && Project(Samples.Cubics[hover.Segment].Point(hover.T), out var insertion))
        {
            g.FillEllipse(Brushes.WhiteSmoke, insertion.X - 7, insertion.Y - 7, 14, 14);
            g.DrawLine(Pens.Black, insertion.X - 4, insertion.Y, insertion.X + 4, insertion.Y);
            g.DrawLine(Pens.Black, insertion.X, insertion.Y - 4, insertion.X, insertion.Y + 4);
        }
    }

    void DrawKnots(Graphics g)
    {
        using var normal = new SolidBrush(CurveInk);
        using var hot = new SolidBrush(Highlight);
        using var dark = new SolidBrush(Hex("#25272b"));
        using var arm = new Pen(Color.FromArgb(249, 255, 220, 130), 1.8f) { DashStyle = DashStyle.Dash };
        using var shade = new Pen(Color.FromArgb(138, 25, 27, 29), 4);
        using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        var anchor = State.Knot;
        if (Project(anchor.Point, out var origin, 5000))
        {
            foreach (var part in new[] { SplinePart.Incoming, SplinePart.Outgoing })
            {
                if (!Project(anchor.Position(part), out var p, 5000)) continue;
                g.DrawLine(shade, P(origin), P(p)); g.DrawLine(arm, P(origin), P(p));
                bool highlighted = State.Part == part || hover.Knot == State.Index && hover.Part == part;
                PointF[] diamond = [new(p.X, p.Y - 7), new(p.X + 7, p.Y), new(p.X, p.Y + 7), new(p.X - 7, p.Y)];
                g.FillPolygon(highlighted ? hot : Brushes.WhiteSmoke, diamond);
                g.DrawPolygon(Pens.Black, diamond);
            }
        }
        if (Tool == SplineTool.Move && Project(State.Position, out var center))
        {
            for (int k = 0; k < 3; k++)
            {
                var end = AxisEnd(center, k);
                if (Vector2.Distance(center, end) < 15) continue;
                var d = Vector2.Normalize(end - center);
                var side = new Vector2(d.Y, -d.X);
                using var pen = new Pen(axis == k || hover.Axis == k ? Color.Gold : AxisColors[k], 2.5f);
                using var brush = new SolidBrush(pen.Color);
                g.DrawLine(pen, P(center), P(end));
                g.FillPolygon(brush, new PointF[] { P(end + d * 4), P(end - d * 11 + side * 5), P(end - d * 11 - side * 5) });
            }
        }
        for (int i = 0; i < State.Path.Knots.Length; i++)
        {
            if (!Project(State.Path.Knots[i].Point, out var p)) continue;
            bool current = i == State.Index;
            float radius = current ? 11 : hover.Knot == i ? 10 : 8;
            if (i >= 99) radius += 3;
            g.FillEllipse(dark, p.X - radius - 1, p.Y - radius - 1, 2 * radius + 2, 2 * radius + 2);
            g.FillEllipse(current ? hot : i == hover.Knot ? Brushes.White : normal, p.X - radius, p.Y - radius, radius * 2, radius * 2);
            g.DrawString((i + 1).ToString(), Face(10, true), Brushes.Black, P(p), format);
        }
    }

    void DrawNavigation(Graphics g)
    {
        var c = Widget;
        using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        for (int i = 5; i >= 0; i--)
        {
            var p = WidgetPoint(i);
            if (Vector2.Distance(c, p) <= 10) continue;
            Color color = hover.View == i ? Highlight : i < 3 ? AxisColors[i] : Hex("#9fa6ad");
            using var pen = new Pen(color, i < 3 ? 2 : 1);
            g.DrawLine(pen, P(c), P(p));
            using var brush = new SolidBrush(color);
            float radius = i < 3 ? 10 : 4;
            g.FillEllipse(brush, p.X - radius, p.Y - radius, radius * 2, radius * 2);
            if (i < 3) g.DrawString("XYZ"[i].ToString(), Face(12, true), Brushes.Black, P(p), format);
        }
        g.FillEllipse(hover.View == 6 ? Brushes.Gold : Brushes.LightGray, c.X - 8, c.Y - 8, 16, 16);
        Round(g, InkBox, new(c.X - 33, c.Y + 55, 66, 23), 5);
        g.DrawString(Camera.Ortho ? "Orto" : "Persp", Face(12, true), Brushes.WhiteSmoke, P(c + new Vector2(0, 67)), format);
    }
}
