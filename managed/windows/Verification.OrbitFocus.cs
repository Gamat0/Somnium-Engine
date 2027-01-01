// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    void VerifyOrbitFocus(Action<bool, string> check)
    {
        var data = Read(Library("prism.somnium"));
        var level = data.Item("scenes", data.S("start")) ?? data.Objects("scenes").First();
        level["editorView"] = new JsonObject
        {
            ["camera"] = new JsonObject { ["projection"] = "orthographic", ["size"] = 12, ["fov"] = 50 },
            ["position"] = Coordinates(new(100, 20, 31)), ["rotation"] = Coordinates(Vector3.Zero)
        };
        LoadProject(data); ViewTab(false);
        Vector3 Pivot() => Vector3.Transform(-Vector3.UnitZ * focusDepth, EyePose());
        bool Near(Vector3 a, Vector3 b) => Vector3.Distance(a, b) < .0001f;
        check(IsOrtho && !FlatView && Near(Pivot(), new(100, 20, 0)) && Near(EyePose().Translation, new(100, 20, 31)),
            "Uma vista antiga sem distância salva usa o plano da origem e conserva o olho");
        string gameCamera = GameLens()!.ToJsonString();
        var block = scene.Objects("entities").Single(o => o.S("name") == "01_Bloco_Verde");
        PickEntity(block.S("id"));
        FocusSelection();
        var center = Pivot();
        var at = new Point(view.Width / 2, view.Height / 2);
        void Drag(MouseButtons button, int x, int y)
        {
            PointerDown(view, new(button, 1, at.X, at.Y, 0));
            PointerMove(view, new(button, 0, at.X + x, at.Y + y, 0));
            PointerUp(view, new(button, 1, at.X + x, at.Y + y, 0));
        }
        // A prova injeta deltas no controle da Cena sem capturar o cursor físico da máquina.
        var cursor = flightCursor;
        flightCursor = null;
        try
        {
            Drag(MouseButtons.Middle, 70, -40);
            var pivot = Pivot();
            var distance = focusDepth;
            float height = ViewHeight(lens!["camera"]);
            Drag(MouseButtons.Right, 125, -40);
            var pose = EyePose();
            check(!Near(center, pivot) && Near(Pivot(), pivot) && focusDepth == distance && ViewHeight(lens!["camera"]) == height,
                "Enquadrar, deslocar e orbitar preserva o novo pivô e o zoom ortográfico");
            SetHomeCamera();
            string savedView = project.ToJsonString();
            check(scene["editorView"].N("focusDepth") > 0 && GameLens()!.ToJsonString() == gameCamera,
                "Salvar a vista registra a distância fora do componente de câmera do jogo");
            Drag(MouseButtons.Right, -80, 28);
            var after = EyePose();
            ResetViewCamera();
            check(Near(Pivot(), pivot) && Near(EyePose().Translation, pose.Translation) && focusDepth == distance,
                "Home restaura a posição e o centro da órbita depois de um deslocamento");
            LoadProject(JsonNode.Parse(savedView)!.AsObject()); ViewTab(false);
            Drag(MouseButtons.Right, -80, 28);
            check(Near(Pivot(), pivot) && Near(EyePose().Translation, after.Translation) && focusDepth == distance &&
                project.ToJsonString() == savedView && GameLens()!.ToJsonString() == gameCamera && undo.Count == 0,
                "Reabrir o projeto e repetir a órbita reproduz a trajetória sem criar edição");
            AlignView(2);
            var topView = EyePose();
            PointerDown(view, new(MouseButtons.Right, 1, at.X, at.Y, 0));
            PointerUp(view, new(MouseButtons.Left, 1, at.X, at.Y, 0));
            check(RelativeNavigation && viewportDrag == DragKind.Orbit, "Soltar outro botão não encerra a órbita");
            PointerMove(view, new(MouseButtons.Right, 0, at.X + 60, at.Y, 0));
            PointerUp(view, new(MouseButtons.Right, 1, at.X + 60, at.Y, 0));
            check(!RelativeNavigation && Near(topView.Translation, EyePose().Translation) && Near(Pivot(), pivot),
                "Um giro horizontal no polo não inclina a vista superior nem desloca o olho");
        }
        finally { EndEditDrag(true); flightCursor = cursor; }
    }
}
