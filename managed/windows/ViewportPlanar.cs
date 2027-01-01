// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    // Uma vista ortográfica também pode ser lateral, superior ou inclinada.
    // Guarde o modo de navegação separadamente da projeção e do tipo de cena.
    sealed record SpatialView(JsonObject? Camera, float Depth);
    SpatialView? spatialReturn;
    bool FlatView { get; set; }
    string PlanarViewTip => orientationLock ? "Desbloqueie a orientação para alternar a vista 2D"
        : FlatView ? "Voltar à vista 3D" : "Vista 2D no plano XY";

    void SelectViewportScene(bool reset)
    {
        // Recriar os objetos da mesma cena ao desfazer deve preservar a navegação.
        if (!reset) return;
        ReleaseFollow();
        lens = InitialLens(); focusDepth = 12;
        DefaultViewMode();
        if (lens == null) return;
        float savedDepth = (float)lens.N("focusDepth");
        lens.Remove("focusDepth");
        if (float.IsFinite(savedDepth) && savedDepth > 0)
            focusDepth = Math.Clamp(savedDepth, .05f, 4500);
        else if (IsOrtho && !FlatView)
            // Vistas antigas não gravavam a profundidade. Use o plano da origem, sem saltar para a seleção.
            focusDepth = FocusDistance(SceneData.Transform(lens), useSelection: false);
    }
    void DefaultViewMode()
    {
        spatialReturn = null;
        FlatView = scene.S("mode") == "2D" && IsOrtho && ViewBasis(EyePose()) == Matrix4x4.Identity;
        tools.Invalidate(); needsFrame = true;
    }
    void LeavePlanarView()
    {
        FlatView = false; spatialReturn = null;
        tools.Invalidate(); needsFrame = true;
    }
    // Também usado antes de trocar a câmera por um favorito. Um segundo
    // favorito 2D não deve substituir a última vista espacial.
    void ApplyPlanarBookmark(bool planar)
    {
        if (!planar) { LeavePlanarView(); return; }
        if (!FlatView) spatialReturn = new(lens?.DeepClone().AsObject(), focusDepth);
        FlatView = true;
        tools.Invalidate(); needsFrame = true;
    }
    void TogglePlanarView()
    {
        if (!EditingView || orientationLock || viewportDrag != DragKind.None) return;
        ReleaseFollow();
        viewportMenu = ViewMenu.None;
        if (FlatView)
        {
            var previous = spatialReturn;
            LeavePlanarView();
            if (previous != null) { lens = previous.Camera; focusDepth = previous.Depth; }
            else SwitchProjection(); // Uma cena originalmente 2D ainda não tem vista 3D.
        }
        else
        {
            var eye = EyePose();
            float depth = lens == null ? FocusDistance(eye) : focusDepth;
            var center = eye.Translation - Vector3.TransformNormal(Vector3.UnitZ * depth, ViewBasis(eye));
            var settings = (lens ?? GameLens())?["camera"]?.DeepClone().AsObject() ?? new JsonObject();
            float aspect = view.Width / (float)Math.Max(1, view.Height);
            float fit = Math.Max(1, (float)lens.N("fitAspect") / Math.Max(.01f, aspect));
            float height = IsOrtho ? ViewHeight(settings) : 2 * depth * Math.Min(LensTangent(settings) * fit, LensTangentMax);
            ApplyPlanarBookmark(true);
            settings["projection"] = "orthographic";
            settings["size"] = Math.Clamp(height, .1f, 10000);
            // Deixe espaço à frente do pivô mesmo após aproximar a vista 3D.
            focusDepth = Math.Clamp(Math.Max(depth, 12 - center.Z), 12, 4500);
            lens = EditingLens(new JsonObject
            {
                ["position"] = Coordinates(center + Vector3.UnitZ * focusDepth),
                ["rotation"] = Coordinates(Vector3.Zero), ["camera"] = settings
            });
        }
        view.Focus();
    }
    static readonly float LensTangentMax = MathF.Tan(165 * MathF.PI / 360);
    void ViewGameCamera()
    {
        if (orientationLock) return;
        ReleaseFollow();
        lens = null; focusDepth = 12;
        DefaultViewMode();
    }
    void ToggleOrientationLock()
    {
        orientationLock = !orientationLock;
        tools.Invalidate(); needsFrame = true;
    }
}
