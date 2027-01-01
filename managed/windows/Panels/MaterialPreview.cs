// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    readonly DirectView previewWindow = new() { Visible = false, Size = new Size(384, 384) };
    SceneRenderer? previewRenderer;
    string previewShape = "sphere", previewKey = "", previewMaterial = "";
    Bitmap? previewImage;
    double previewYaw = -12, previewPitch = 8, previewZoom = 1;
    double previewStartYaw, previewStartPitch;
    bool previewLit = true, previewCollapsed, previewRotating;
    int previewSize = 248;
    void BuildPreview()
    {
        previewPanel.Controls.Add(previewWindow);
        previewPanel.Wheel = (d, p) =>
        {
            if (p.Y <= 20) return;
            previewZoom = Math.Clamp(previewZoom + d * .002, .5, 2);
            needsFrame = true;
        };
    }
    void DisposePreview()
    {
        ReleaseCamera();
        previewRenderer?.Dispose(); previewRenderer = null; previewImage?.Dispose(); previewImage = null;
        previewMaterial = previewKey = ""; previewRotating = false;
    }
    void ArrangeInspector()
    {
        if (player || covers) return;
        int topY = ArrangeInspectorFilter(), h = right.Height - topY, w = right.Width;
        bool show = CurrentMaterial != null && h >= 335;
        int lower = show ? (previewCollapsed ? 21 : Math.Min(previewSize, (int)(h * .38))) : 0;
        details.SetBounds(0, topY, w, Math.Max(1, h - lower)); previewPanel.Visible = show;
        if (show) previewPanel.SetBounds(0, topY + h - lower, w, lower);
    }
    void PreviewShapeMenu()
    {
        void Set(string shape) { previewShape = shape; previewPitch = shape == "sphere" ? 8 : 18; previewYaw = shape == "sphere" ? -12 : -27; previewZoom = 1; needsFrame = true; Inspect(); }
        MenuAt(new[] { "sphere", "box", "cylinder", "torus", "capsule", "crystal", "cone" }.Select(n => (TitleOf(n), (Action)(() => Set(n)))));
    }
    void RenderPreview()
    {
        if (game != null || !previewPanel.Visible || previewCollapsed || CurrentMaterial is not JsonObject m) return;
        var key = m.ToJsonString() + FormattableString.Invariant($"|{previewYaw}|{previewPitch}|{previewShape}|{previewLit}|{previewZoom}");
        bool moving = m["graph"].Objects("nodes").Any(n => n.S("op") == "time");
        if (key == previewKey && !moving) return;
        previewKey = key;
        try
        {
            previewRenderer ??= new SceneRenderer(previewWindow.Handle, 384, 384, Path.Combine(Root, "Shaders"), warp);
            var mesh = Catalog["defaults"]!["mesh"]!.DeepClone().AsObject();
            CopySurface(mesh, m); mesh["shape"] = previewShape; mesh["cast"] = false;
            double framing = previewShape switch { "sphere" => 1.08, "capsule" => 1.16, "box" => 1.59, _ => 1.37 };
            var camera = new JsonObject
            {
                ["id"] = "eye",
                ["position"] = new JsonArray(0, 0, 3),
                ["camera"] = new JsonObject { ["projection"] = "orthographic", ["size"] = framing * previewZoom }
            };
            var ball = new JsonObject { ["id"] = "preview", ["rotation"] = new JsonArray(previewPitch, previewYaw, 0), ["mesh"] = mesh };
            var keyLight = new JsonObject
            {
                ["id"] = "sun",
                ["position"] = new JsonArray(-2, 2.7, 2.35),
                ["light"] = new JsonObject { ["type"] = "sun", ["power"] = 3.85, ["color"] = "#fffffd" }
            };
            var studio = new JsonObject
            {
                ["entities"] = new JsonArray(camera, ball, keyLight),
                ["ambient"] = "#ceced2",
                ["power"] = .32,
                ["background"] = "#535353",
                ["camera"] = "eye",
                ["mode"] = "3D"
            };
            previewRenderer.Lighting = previewLit;
            previewRenderer.Render(project, studio, moving ? clock.Elapsed.TotalSeconds : 0);
            using var frame = previewRenderer.Capture();
            previewImage?.Dispose(); previewImage = new Bitmap(frame);
            previewMaterial = m.S("id");
            previewPanel.Invalidate(); details.Invalidate();
        }
        catch (Exception ex)
        {
            if (Automated) throw;
            previewImage?.Dispose(); previewImage = null; Log("Falha na prévia do material. " + ex.Message, true);
        }
    }
    void PaintPreview(Sheet s)
    {
        var m = CurrentMaterial;
        if (m == null) return;
        int w = s.W, h = s.H;
        s.Fill(s.Bounds, Chrome.Button); s.Fill(new(0, 0, w, 20), Chrome.Row); s.Rule(0, 0, w);
        s.Icon(previewCollapsed ? "right" : "drop", 2, 3, 14, Chrome.Quiet);
        s.Label(m.S("name"), new(18, 0, w - 110, 20), Chrome.Light, 12.5f, true);
        s.Area(new(0, 0, w - 87, 21), "Recolher ou expandir a prévia", () => { previewCollapsed = !previewCollapsed; ArrangeInspector(); needsFrame = true; });
        s.IconButton(previewShape == "sphere" ? "ball" : "cube", new(w - 78, 1, 24, 19), "Forma da prévia", PreviewShapeMenu);
        s.IconButton("sun", new(w - 54, 1, 24, 19), "Alternar luz", () => { previewLit = !previewLit; needsFrame = true; }, !previewLit);
        void Reset() { previewPitch = 8; previewYaw = -12; previewZoom = 1; needsFrame = true; }
        s.IconButton("target", new(w - 29, 1, 24, 19), "Restaurar câmera", Reset);
        if (previewCollapsed) return;
        int size = h - 67;
        var area = new Rectangle(0, 21, w, size);
        if (previewImage != null && previewMaterial == m.S("id"))
        {
            s.Fill(area, previewImage.GetPixel(1, 1));
            s.G.InterpolationMode = InterpolationMode.HighQualityBicubic;
            s.G.DrawImage(previewImage, new Rectangle((w - size) / 2, area.Y, size, size));
        }
        s.Area(area, "Arraste para girar e use a roda para aproximar", null, Reset, slide: (a, b, done) =>
        {
            if (!previewRotating) { previewStartPitch = previewPitch; previewStartYaw = previewYaw; }
            previewRotating = !done; previewYaw = previewStartYaw + (b.X - a.X); previewPitch = previewStartPitch - (b.Y - a.Y);
            needsFrame = true;
        }, cursor: Cursors.SizeAll);
        s.Fill(new(0, h - 46, w, 46), Chrome.Body);
        s.Rule(0, h - 46, w); s.Icon("tag", w - 23, h - 42);
        s.Label("Biblioteca", new(6, h - 21, 82, 19));
        s.Button("Materiais", new(91, h - 21, w - 171, 18), "Pasta do material", () => { ShowFolder("materials"); selectedAsset = m.S("id"); }, drop: true);
        s.Button("Opções", new(w - 77, h - 21, 72, 18), "Opções do material", CanEdit ? () => MaterialMenu(m.S("id")) : null, drop: true);
    }
}
