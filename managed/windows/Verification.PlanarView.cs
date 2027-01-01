// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    void VerifyPlanarView(Action<bool, string> check)
    {
        void ClickMode()
        {
            using var image = new Bitmap(tools.Width, tools.Height);
            tools.DrawToBitmap(image, tools.ClientRectangle);
            var button = tools.Targets.Single(t => t.Tip == PlanarViewTip && t.Click != null);
            tools.Exercise(new(button.Area.Left + button.Area.Width / 2, button.Area.Top + button.Area.Height / 2));
            DrawFrame();
        }
        var initial = (lens, focusDepth, FlatView, spatialReturn, orientationLock, previewGame, viewportMenu,
            currentTool, gridVisible, showHandles, localAxes);
        string document = project.ToJsonString();
        var history = (undo.Count, redo.Count);
        try
        {
            orientationLock = localAxes = false;
            ViewTab(false); ResetViewCamera();
            currentTool = SceneTool.Transform; gridVisible = showHandles = true;
            string? home = lens?.ToJsonString();
            float depth = focusDepth;
            ClickMode();
            check(FlatView && IsOrtho && ViewBasis(EyePose()) == Matrix4x4.Identity && gpu!.GridXY == true && gpu.ShowGrid,
                "O botão 2D da Cena abre uma vista ortográfica com grade XY em um projeto 3D");
            FocusSelection(); DrawFrame();
            check(handles.Any(h => h.Key == "Move0") && handles.Any(h => h.Key == "Move1") &&
                handles.Any(h => h.Key == "ring2") && !handles.Any(h => h.Key is "Move2" or "Scale2" or "ring0" or "ring1"),
                "Alças de movimento e escala no plano e rotação em Z");
            WindowShot("editor-cena-2d");
            float size = ViewHeight(lens!["camera"]);
            Dolly(1, new(view.Width / 2, view.Height / 2));
            check(ViewHeight(lens!["camera"]) < size, "Zoom ortográfico na vista plana");
            ViewTab(true); DrawFrame();
            check(!gpu!.ShowGrid && gpu.GridXY == null, "A grade plana fica fora da prévia Jogo");
            ViewTab(false); ClickMode();
            check(!FlatView && home == lens?.ToJsonString() && focusDepth == depth && gpu.GridXY == false,
                "A segunda pressão restaura exatamente a câmera e o foco da Cena 3D");
            TogglePlanarView(); ToggleOrientationLock();
            string locked = lens!.ToJsonString();
            TogglePlanarView(); AlignView(1); SwitchProjection(); ViewGameCamera(); ResetViewCamera();
            check(FlatView && lens?.ToJsonString() == locked, "O cadeado preserva a orientação e o modo da Cena");
            ToggleOrientationLock(); ViewGameCamera();
            TogglePlanarView(); TogglePlanarView();
            check(!FlatView && lens == null, "Retorno à vista da câmera de jogo sem fabricar uma câmera de edição");
            TogglePlanarView(); LookThrough(GameLens()!);
            check(!FlatView && spatialReturn == null, "Olhar por uma câmera encerra a vista plana");
            TogglePlanarView(); ViewportKey(Keys.Home);
            check(!FlatView && home == lens?.ToJsonString() && document == project.ToJsonString() && history == (undo.Count, redo.Count),
                "Home recupera a vista inicial sem alterar cena, câmera, modo ou histórico");
        }
        finally
        {
            (lens, focusDepth, FlatView, spatialReturn, orientationLock, previewGame, viewportMenu,
                currentTool, gridVisible, showHandles, localAxes) = initial;
            LayoutEditor(); tools.Invalidate(); DrawFrame();
        }
    }
}
