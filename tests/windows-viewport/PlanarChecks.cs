// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    void CheckPlanarNavigation()
    {
        LoadModel("space");
        var box = AddBox("Plano XY", Vector3.Zero);
        PickFromViewport(box.S("id"), false);
        FocusSelection(); DrawFrame();
        string projectBefore = project.ToJsonString(), before = lens!.ToJsonString();
        float depth = focusDepth;
        int history = commits;
        ClickWidget("Camera"); ClickWidget("Vista 2D no plano XY");
        Check(FlatView && IsOrtho && gpu!.GridXY == true && ViewBasis(EyePose()) == Matrix4x4.Identity, "Modo 2D em cena 3D");
        var start = new Point(401, 279);
        var pose = EyePose();
        Press(start, MouseButtons.Right);
        Check(viewportDrag == DragKind.Pan && flightPointer == null && !Flying && !ViewportKey(Keys.W),
            "Botão direito na vista 2D desloca sem voo ou captura relativa");
        Motion(new(421, 292), MouseButtons.Right); EndEditDrag();
        var delta = EyePose().Translation - pose.Translation;
        Check(delta.X < 0 && delta.Y > 0 && delta.Z == 0 && ViewBasis(EyePose()) == Matrix4x4.Identity, "Pan em XY");
        ModifierKeys = Keys.Alt;
        Press(start); Motion(new(381, 266));
        Check(viewportDrag == DragKind.Pan && ViewBasis(EyePose()) == Matrix4x4.Identity, "Alt e arraste não orbitam no modo 2D");
        EndEditDrag(); ModifierKeys = Keys.None;
        var point = new Point(427, 296);
        var target = gpu!.WorldPoint(point.X, point.Y, Vector3.Zero);
        float height = ViewHeight(lens!["camera"]);
        Dolly(1, point); DrawFrame();
        Check(ViewHeight(lens["camera"]) < height && gpu.ScreenPoint(target) is { } cursor &&
            Vector2.Distance(V2(cursor), V2(point)) < 1.5f, "A roda preserva o ponto do plano sob o cursor");
        ClickWidget("Transform"); SaveShot("scene-xy");
        Check(handles.Any(h => h.Key == "ring2") && handles.All(h => h.Key is not ("Move2" or "Scale2" or "ring0" or "ring1")),
            "Somente alças planas na ferramenta combinada");
        TogglePlanarView(); DrawFrame();
        Check(!FlatView && before == lens?.ToJsonString() && focusDepth == depth && gpu.GridXY == false,
            "Retorno 3D exato depois de pan e zoom");
        AlignView(2);
        string top = lens!.ToJsonString();
        TogglePlanarView(); TogglePlanarView();
        Check(!FlatView && IsOrtho && lens?.ToJsonString() == top, "Distinguir vista superior ortográfica de vista 2D");
        TogglePlanarView(); ClickWidget("Camera"); ClickWidget("Vista da câmera de jogo");
        Check(!FlatView && lens == null && spatialReturn == null, "Menu da câmera descarta o retorno planar");
        TogglePlanarView(); ClickWidget("projection");
        Check(!FlatView && !IsOrtho && spatialReturn == null, "Mudar a projeção manualmente encerra o modo 2D");
        TogglePlanarView(); ViewportKey(Keys.NumPad7);
        Check(!FlatView && IsOrtho && spatialReturn == null, "Mudar o eixo manualmente encerra o modo 2D");
        TogglePlanarView(); SelectViewportScene(false);
        Check(FlatView && spatialReturn != null, "Atualizar a mesma cena mantém a navegação");
        ClickWidget("Unlock"); TogglePlanarView(); ViewportKey(Keys.Home);
        Check(FlatView, "Orientação bloqueada durante a vista plana");
        ClickWidget("Lock"); ViewportKey(Keys.Home);
        Check(!FlatView && spatialReturn == null && projectBefore == project.ToJsonString() && history == commits,
            "Home, menu e troca de modo preservam o projeto e o histórico");

        TogglePlanarView(); FocusSelection(); ClickWidget("Scale");
        Drag("pivot", 0, -30);
        var scale = SceneData.Vec(box["scale"]);
        Check(scale.X > 1 && scale.Y == scale.X && scale.Z == 1, "Escala plana não altera a espessura do objeto 3D");
        box["rotation"] = Coordinates(new(25, 45, 0));
        localAxes = true; ClickWidget("Move"); Drag("Move0", 38, 0);
        Check(Math.Abs(World(box).Z) < .0001f && World(box).X > 0, "Eixo local de um objeto inclinado permanece no plano XY");
        LoadModel("flat");
        projectBefore = project.ToJsonString();
        Check(FlatView && IsOrtho && spatialReturn == null, "Abrir uma cena 2D limpa a vista 3D anterior");
        TogglePlanarView();
        Check(!FlatView && !IsOrtho, "Uma cena 2D também pode ser examinada em perspectiva");
        ViewportKey(Keys.Home);
        Check(FlatView && IsOrtho && project.ToJsonString() == projectBefore, "Home nativo de uma cena 2D");
    }
}
