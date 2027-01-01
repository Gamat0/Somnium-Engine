// SPDX-License-Identifier: MIT
using System.Numerics;
namespace Somnium.Windows;

internal sealed partial class Studio
{
    void CheckFollowNavigation()
    {
        const Keys Follow = Keys.Shift | Keys.F;
        static bool Near(Vector3 p, Vector3 q) => Vector3.Distance(p, q) < .0002f;
        Vector3 Center() => Vector3.Transform(-Vector3.UnitZ * focusDepth, EyePose());
        LoadModel("space");
        ResizeView(820, 560);
        var parent = AddBox("base", new(-3, 1, 0), rotation: new(0, 25, 0), scale: new(2, 3, 1));
        var child = AddBox("alvo", new(1, 0, 0), "base");
        var second = AddBox("outro", new(4, 2, 0));
        var start = EyePose();
        int edits = commits;
        Check(ViewportKey(Follow) && following == null && EyePose() == start, "Shift+F sem seleção não muda a vista");
        PickFromViewport("alvo", false);
        ClickWidget("Camera"); ClickWidget("Acompanhar seleção");
        Check(following != null && Near(Center(), World(child)), "Acompanhar pelo menu inclui a matriz do pai");
        var pose = EyePose();
        var pivot = World(child);
        parent["position"] = Coordinates(new(-2, 4, 1));
        parent["rotation"] = Coordinates(new(0, 80, 0));
        DrawFrame();
        Check(Near(Center(), World(child)) && Near(EyePose().Translation - World(child), pose.Translation - pivot) &&
              ViewBasis(EyePose()) == ViewBasis(pose), "A câmera acompanha o pivô mundial sem copiar a rotação do pai");
        float depth = focusDepth;
        Dolly(1, new(130, 280)); DrawFrame();
        Check(following != null && Near(Center(), World(child)) && focusDepth < depth,
            "Zoom fora do centro conserva o pivô acompanhado");
        ModifierKeys = Keys.Alt;
        Press(new(382, 263)); Motion(new(416, 256)); EndEditDrag(); ModifierKeys = Keys.None;
        var orbited = EyePose();
        child["position"] = Coordinates(new(2, .2f, .05f)); DrawFrame();
        Check(following != null && Near(Center(), World(child)) && ViewBasis(orbited) == ViewBasis(EyePose()),
            "Orbitar durante o acompanhamento conserva o novo ângulo");
        Press(new(310, 244), MouseButtons.Middle); Motion(new(348, 270), MouseButtons.Middle); EndEditDrag();
        var manual = EyePose();
        parent["position"] = Coordinates(Vector3.Zero); DrawFrame();
        Check(following == null && EyePose() == manual, "Deslocamento manual libera a câmera");
        Check(ViewportKey(Follow) && ViewportKey(Follow) && following == null, "Segundo Shift+F libera sem reenquadrar");
        PickManyFromViewport(["alvo", "outro"], false); ViewportKey(Follow); DrawFrame();
        pose = EyePose();
        second["position"] = Coordinates(new(8, 4, 0)); DrawFrame();
        Check(Near(EyePose().Translation - pose.Translation, new(2, 1, 0)), "O grupo acompanha o centro dos pivôs");
        PickFromViewport("alvo", true); DrawFrame();
        Check(following == null && selected == "outro", "Mudar um membro do grupo libera a trava mesmo mantendo o ativo");
        ViewportKey(Follow);
        Press(new(360, 250), MouseButtons.Right); Motion(new(382, 240), MouseButtons.Right); EndEditDrag();
        Check(following == null, "Olhar livremente em perspectiva libera a câmera");
        ViewportKey(Follow); ViewportKey(Keys.F);
        Check(following == null && Near(Center(), World(second)), "F apenas enquadra e libera");
        ViewportKey(Follow); ViewportKey(Keys.Home);
        Check(following == null && commits == edits, "Home encerra o acompanhamento sem mexer no histórico");
        TogglePlanarView(); ViewportKey(Follow); DrawFrame();
        float height = ViewHeight(lens!["camera"]);
        second["position"] = Coordinates(new(6, 3, 0)); DrawFrame();
        Check(FlatView && following != null && Near(Center(), World(second)) && ViewHeight(lens["camera"]) == height,
            "Acompanhamento no plano XY mantém a altura ortográfica");
        var original = project.ToJsonString();
        Drag("Move0", 30, 0, cancel: true);
        Check(following != null && project.ToJsonString() == original && commits == edits,
            "Cancelar a alça de movimento preserva a trava e o documento");
        Drag("Move0", 30, 0);
        Check(following != null && Near(Center(), World(second)) && commits == edits + 1,
            "Ao soltar a alça a vista acompanha o objeto com uma única edição");
        gpu!.Hidden.Add("outro"); DrawFrame();
        Check(following == null, "Ocultar o alvo libera o acompanhamento");
        gpu.Hidden.Clear();
        LoadModel("space");
    }
}
