// SPDX-License-Identifier: MIT
using System.Numerics;
namespace Somnium.Windows;

internal sealed partial class Studio
{
    readonly DirectView cameraWindow = new() { Visible = false, Size = new Size(256, 144) };
    SceneRenderer? cameraRenderer;
    Bitmap? cameraImage;
    bool cameraVisible = true, largeCamera;
    string pinnedCamera = "", cameraSource = "";
    int cameraSignature;

    void ReleaseCamera(bool reset = true)
    {
        cameraRenderer?.Dispose(); cameraRenderer = null;
        cameraImage?.Dispose(); cameraImage = null;
        cameraSource = "";
        if (reset) { pinnedCamera = ""; largeCamera = false; cameraVisible = true; }
    }
    void TogglePreviewCamera()
    {
        cameraVisible = !cameraVisible;
        if (!cameraVisible) ReleaseCamera(false);
        needsFrame = true; Inspect();
    }
    void PinCamera(JsonObject source)
    {
        pinnedCamera = pinnedCamera == source.S("id") ? "" : source.S("id"); cameraVisible = true;
        needsFrame = true; Inspect();
    }
    JsonObject? CameraSource()
    {
        if (game != null || ViewingGame || !cameraVisible || view.Width < 298 || view.Height < 222) return null;
        if (pinnedCamera != "" && scene.Item("entities", pinnedCamera) is JsonObject pinned && pinned["camera"] != null) return pinned;
        pinnedCamera = "";
        return ActiveEntity?["camera"] == null ? null : ActiveEntity;
    }
    (Vector3 Eye, Quaternion Turn) DisplayCameraPose(JsonObject source) =>
        SceneData.CameraPose(scene, DisplayTransform(source), drafts: transformDrafts);
    JsonObject CameraOverride(JsonObject source)
    {
        var (eye, turn) = DisplayCameraPose(source);
        return new JsonObject
        {
            ["position"] = Coordinates(eye),
            ["rotation"] = Coordinates(SceneData.CameraAngles(turn)),
            ["camera"] = source["camera"]!.DeepClone()
        };
    }
    void LookThrough(JsonObject source)
    {
        if (orientationLock) { Log("Desbloqueie a orientação para olhar pela câmera."); return; }
        LeavePlanarView();
        lens = CameraOverride(source); focusDepth = 12; needsFrame = true;
        ViewTab(false);
    }
    void PreviewHash(ref HashCode overlay, JsonObject? source)
    {
        if (source == null)
        {
            if (cameraImage != null) ReleaseCamera(false);
            return;
        }
        var signature = new HashCode();
        signature.Add(source.S("id")); signature.Add(revision); signature.Add(source["camera"]!.ToJsonString());
        signature.Add(DisplayCameraPose(source)); signature.Add(view.Size); signature.Add(largeCamera);
        if (transformDrafts != null) signature.Add(transformSample);
        signature.Add(project.N("width")); signature.Add(project.N("height"));
        if (scene.Objects("entities").Any(o => o["particles"] != null || o["mesh"]?.S("shape") is "model" or "sprite") ||
            project.Objects("materials").Any(m => m["graph"].Objects("nodes").Any(n => n.S("op") == "time")))
            signature.Add(clock.ElapsedMilliseconds / 160);
        overlay.Add(signature.ToHashCode()); overlay.Add(pinnedCamera); overlay.Add(source.S("name"));
        overlay.Add(cameraImage == null);
        cameraSignature = signature.ToHashCode();
    }
    int renderedCamera;
    void CameraFrustum(Graphics g, JsonObject? source)
    {
        if (!showHandles || source == null || source.S("id") != selected || gpu == null) return;
        var (eye, turn) = DisplayCameraPose(source);
        var rotation = Matrix4x4.CreateFromQuaternion(turn); rotation.Translation = eye;
        var settings = source["camera"];
        bool ortho = settings.S("projection") == "orthographic";
        float aspect = (float)(project.N("width", 1280) / Math.Max(1, project.N("height", 720)));
        using var edge = new Pen(Color.FromArgb(181, 249, 249, 249), 1.1f);
        using var focus = new Pen(Color.FromArgb(151, 246, 199, 96), 1) { DashStyle = DashStyle.Dash };
        PointF? Point(float x, float y, float z) => gpu.ScreenPoint(Vector3.Transform(new Vector3(x, y, -z), rotation));
        void Line(PointF? a, PointF? b, Pen pen)
        {
            if (a == null || b == null || !float.IsFinite(a.Value.X + a.Value.Y + b.Value.X + b.Value.Y)) return;
            if (Math.Max(Math.Max(Math.Abs(a.Value.X), Math.Abs(a.Value.Y)), Math.Max(Math.Abs(b.Value.X), Math.Abs(b.Value.Y))) > 1e6f) return;
            g.DrawLine(pen, a.Value, b.Value);
        }
        PointF?[]? previous = null;
        foreach (float d in new[] { .15f, 3.5f })
        {
            float h = ortho ? (float)settings.N("size", 10) / 2 : LensTangent(settings) * d;
            float w = aspect * h;
            PointF?[] corners = [Point(-w, -h, d), Point(-w, h, d), Point(w, h, d), Point(w, -h, d)];
            for (int i = 0; i < 4; i++)
            {
                Line(corners[i], corners[(i + 1) % 4], edge);
                if (previous != null) Line(previous[i], corners[i], edge);
            }
            previous = corners;
        }
        Line(Point(0, 0, 0), Point(0, 0, 5), focus);
    }
    void CameraCard(Graphics g, JsonObject source)
    {
        double aspect = project.N("width", 1280) / Math.Max(1, project.N("height", 720));
        int link = source.S("id") == scene.S("camera") ? 1 : 0;
        int maxWidth = Math.Clamp((int)(view.Width * (largeCamera ? .54 : .35)), 174, largeCamera ? 660 : 355);
        int height = Math.Max(1, Math.Min((int)(view.Height * (largeCamera ? .55 : .335)), (int)Math.Round(maxWidth / aspect)));
        int width = Math.Clamp((int)Math.Round(height * aspect), 1, maxWidth);
        string id = source.S("id");
        try
        {
            if (cameraRenderer == null || cameraImage == null || cameraSignature != renderedCamera || cameraSource != id)
            {
                cameraWindow.Size = new Size(width, height);
                cameraRenderer ??= new SceneRenderer(cameraWindow.Handle, width, height, Path.Combine(Root, "Shaders"), warp);
                if (cameraRenderer.Width != width || cameraRenderer.Height != height) cameraRenderer.Resize(width, height);
                cameraRenderer.TransformDrafts = transformDrafts;
                cameraRenderer.Render(project, scene, clock.Elapsed.TotalSeconds, null, CameraOverride(source));
                using var fresh = cameraRenderer.Capture();
                cameraImage?.Dispose(); cameraImage = new Bitmap(fresh); cameraSource = id; renderedCamera = cameraSignature;
            }
        }
        catch (Exception e)
        {
            cameraVisible = false; ReleaseCamera(false); Log("Prévia da câmera indisponível. " + e.Message, true); return;
        }
        int cardWidth = Math.Max(174, width), left = view.Width - cardWidth - 9, top = OptionsTop - height - 8 - 24;
        var outer = new Rectangle(left, top, cardWidth, height + 24);
        Round(g, Color.FromArgb(240, 29, 29, 29), new RectangleF(left - 2, top - 1, cardWidth + 4, height + 28), 4);
        using (var bg = new SolidBrush(Chrome.Black)) g.FillRectangle(bg, left, top + 24, cardWidth, height);
        g.DrawImageUnscaled(cameraImage, left + (cardWidth - width) / 2, top + 24);
        Symbols.Draw(g, "camera", left + 4, top + 4, 16, link != 0 ? Accent : Chrome.Text);
        ViewText(g, source.S("name", "Câmera"), new RectangleF(left + 25, top, cardWidth - 97, 23), Chrome.Light, 12, true, true);
        viewButtons.Add(new("camera-inset", outer, "Olhar pela câmera sem alterar a cena", () => LookThrough(source)));
        void Button(int i, string icon, string tooltip, Action action, bool active = false)
        {
            var area = new RectangleF(outer.Right - i * 23, top + 1, 22, 21);
            string key = "camera-inset-" + i;
            if (hoverName == key || active) Round(g, hoverName == key ? ViewHot : ViewActive, area, 2);
            Symbols.Draw(g, icon, (int)area.X + 3, top + 4, 15, Chrome.Light);
            viewButtons.Add(new(key, area, tooltip, action));
        }
        Button(3, pinnedCamera == id ? "lock" : "unlock", pinnedCamera == id ? "Soltar prévia" : "Fixar prévia", () => PinCamera(source), pinnedCamera == id);
        Button(2, "external", "Ampliar ou reduzir prévia", () => largeCamera = !largeCamera, largeCamera);
        Button(1, "close", "Ocultar prévia de câmera", TogglePreviewCamera);
    }
}
