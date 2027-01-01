// SPDX-License-Identifier: MIT
using System.Media;
using System.Numerics;

namespace Somnium.Windows;

internal sealed class AssetsPreview : Panel
{
    readonly bool warp;
    readonly System.Windows.Forms.Timer refresh = new() { Interval = 33 };
    readonly Stopwatch elapsed = new();
    internal bool Animated { get; private set; }
    Bitmap? image;
    SoundPlayer? player;
    MemoryStream? stream;
    byte[]? wave;
    PcmInfo pcm;
    JsonObject? modelProject, modelScene, lens;
    SceneRenderer? renderer;
    string? problem;
    float yaw, pitch, distance;
    Point mouse;
    readonly TextBox script = new()
    {
        Multiline = true,
        ReadOnly = true,
        WordWrap = false,
        Dock = DockStyle.Fill,
        Font = Face(13, false, "Consolas"),
        ForeColor = Hex("#dedede"),
        BackColor = Hex("#222222"),
        BorderStyle = BorderStyle.None,
        ScrollBars = ScrollBars.Both,
        Visible = false
    };

    public AssetsPreview(bool warp)
    {
        this.warp = warp;
        refresh.Tick += (_, _) => Invalidate();
        Controls.Add(script);
        SetStyle(ControlStyles.Opaque | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.ResizeRedraw, true);
        MouseDown += (_, e) => { if (modelScene != null) { mouse = e.Location; Capture = true; } };
        MouseMove += (_, e) =>
        {
            if (modelScene == null || !Capture || e.Button == MouseButtons.None) return;
            yaw -= (e.X - mouse.X) * .012f;
            pitch = Math.Clamp(pitch - (e.Y - mouse.Y) * .012f, -1.55f, 1.55f);
            mouse = e.Location;
            Invalidate();
        };
        MouseUp += (_, _) => Capture = false;
        DoubleClick += (_, _) => { ResetCamera(); Invalidate(); };
        MouseWheel += (_, e) =>
        {
            if (modelScene == null) return;
            distance = Math.Clamp(distance * MathF.Pow(.85f, e.Delta / 120f), .05f, 500);
            Invalidate();
        };
    }

    void ResetCamera() { yaw = .2f; pitch = -.16f; distance = 3.25f; }

    void Release()
    {
        refresh.Stop();
        elapsed.Reset();
        Animated = false;
        if (player != null) { player.Stop(); player.Dispose(); player = null; }
        stream?.Dispose(); stream = null;
        wave = null;
        image?.Dispose(); image = null;
        renderer?.Dispose(); renderer = null;
        lens = modelScene = modelProject = null;
    }

    public string Display(AssetPayload payload)
    {
        Release();
        script.Visible = false;
        Cursor = Cursors.Default;
        problem = null;
        ResetCamera();
        Invalidate();
        if (payload.Kind == "script")
        {
            script.Text = payload.Content;
            script.Visible = true;
            return $"C#    ·    {script.Lines.Length:N0} linhas    ·    {payload.Content.Length:N0} caracteres";
        }
        byte[] bytes = payload.Bytes();
        string size = bytes.Length < 1024 * 1024 ? $"{bytes.Length / 1024.0:0.##} KiB" : $"{bytes.Length / 1048576.0:0.##} MiB";
        if (payload.Kind == "image")
        {
            image = TextureDecoder.Decode(bytes);
            return $"{image.Width} × {image.Height} px    ·    {size}";
        }
        if (payload.Kind == "audio")
        {
            pcm = PcmInfo.Inspect(bytes);
            wave = bytes;
            return $"{pcm.Frames / (double)pcm.Rate:0.##} s    ·    {pcm.Rate:N0} Hz    ·    {pcm.Bits} bits    ·    " +
                (pcm.Channels == 2 ? "Estéreo" : "Mono") + "    ·    " + size;
        }

        var model = ModelInfo.Inspect(bytes);
        Animated = model.Clips != 0;
        Cursor = Cursors.Hand;
        lens = new JsonObject
        {
            ["id"] = "camera",
            ["active"] = true,
            ["camera"] = new JsonObject { ["projection"] = "perspective", ["fov"] = 45 }
        };
        static JsonArray Vec(Vector3 p) => new(p.X, p.Y, p.Z);
        var mesh = new JsonObject
        {
            ["id"] = "modelo",
            ["active"] = true,
            ["position"] = Vec(-model.Center / model.Radius),
            ["scale"] = Vec(Vector3.One / model.Radius),
            ["mesh"] = new JsonObject { ["shape"] = "model", ["asset"] = "preview", ["color"] = "#ffffff" }
        };
        var sun = new JsonObject
        {
            ["id"] = "sol",
            ["active"] = true,
            ["position"] = new JsonArray(2, 4, 3),
            ["light"] = new JsonObject { ["type"] = "sun", ["color"] = "#ffffff", ["power"] = 3 }
        };
        modelProject = new JsonObject { ["shadows"] = false, ["assets"] = new JsonArray(payload.Object("preview", payload.Name)) };
        modelScene = new JsonObject
        {
            ["entities"] = new JsonArray(lens, mesh, sun),
            ["camera"] = "camera",
            ["mode"] = "3D",
            ["background"] = "#252525",
            ["ambient"] = "#ffffff",
            ["power"] = 1.35
        };
        return $"{model.Vertices:N0} vértices    ·    {model.Triangles:N0} triângulos    ·    {size}" +
            (Animated ? $"    ·    {model.Clips} clipe(s)" : "");
    }

    public void ShowError(string text)
    {
        Release();
        problem = text;
        Invalidate();
    }

    public void Play(bool start)
    {
        if (Animated)
        {
            if (start) { elapsed.Start(); refresh.Start(); }
            else { elapsed.Stop(); refresh.Stop(); }
            return;
        }
        if (wave == null) return;
        if (!start) { player?.Stop(); return; }
        stream ??= new MemoryStream(wave, false);
        player ??= new SoundPlayer(stream);
        player.Play();
    }

    void RenderModel()
    {
        if (modelScene == null || modelProject == null || lens == null) return;
        if (renderer == null)
        {
            renderer = new SceneRenderer(Handle, Width, Height, Path.Combine(Root, "Shaders"), warp);
            renderer.Warning += text => problem = text;
        }
        renderer.Resize(Width, Height);
        var eye = Vector3.Transform(Vector3.UnitZ * distance, Quaternion.CreateFromYawPitchRoll(yaw, pitch, 0));
        lens["position"] = new JsonArray(eye.X, eye.Y, eye.Z);
        lens["rotation"] = new JsonArray(pitch * 180 / MathF.PI, yaw * 180 / MathF.PI, 0);
        renderer.Render(modelProject, modelScene, elapsed.Elapsed.TotalSeconds, null);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        if (Width < 2 || Height < 2) return;
        if (problem == null && modelScene != null)
        {
            try { RenderModel(); if (problem == null) return; }
            catch (Exception ex) when (ex is GraphicsException or InvalidOperationException or InvalidDataException or DllNotFoundException)
            { problem = ex.Message; }
        }
        g.Clear(Hex("#252525"));
        if (problem != null)
        {
            PaintText(g, problem, Rectangle.Inflate(ClientRectangle, -14, -12), 13, Hex("#ffc195"), false, TextFormatFlags.WordBreak);
            return;
        }
        if (image != null)
        {
            using var checker = new HatchBrush(HatchStyle.LargeCheckerBoard, Hex("#363636"), Hex("#414141"));
            g.FillRectangle(checker, ClientRectangle);
            float scale = Math.Min((Width - 16f) / image.Width, (Height - 16f) / image.Height);
            float w = image.Width * scale, h = image.Height * scale;
            g.InterpolationMode = scale > 2 ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
            g.DrawImage(image, (Width - w) * .5f, (Height - h) * .5f, w, h);
        }
        if (wave != null)
        {
            using var pen = new Pen(Hex("#8bbae9"));
            float mid = Height / 2f;
            for (int x = 0; x < Width; x++)
            {
                int a = (int)((long)x * pcm.Frames / Width), b = (int)((long)(x + 1) * pcm.Frames / Width);
                float lo = 0, hi = 0;
                for (int i = a; i < Math.Max(a + 1, b); i += Math.Max(1, (b - a) / 128))
                {
                    float value = pcm.Sample(wave, i);
                    lo = Math.Min(lo, value);
                    hi = Math.Max(hi, value);
                }
                g.DrawLine(pen, x, mid - hi * mid * .9f, x, mid - lo * mid * .9f + 1);
            }
        }
    }

    internal Bitmap CaptureModel()
    {
        RenderModel();
        if (problem != null) throw new InvalidDataException(problem);
        return renderer!.Capture();
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        renderer?.Dispose();
        renderer = null;
        base.OnHandleDestroyed(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { Release(); refresh.Dispose(); }
        base.Dispose(disposing);
    }
}
