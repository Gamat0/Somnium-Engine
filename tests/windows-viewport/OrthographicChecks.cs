// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    void CheckOrthographicOrbit(FlightCursorStub cursor, Action begin, Action<string> released)
    {
        Vector3 Pivot() => Vector3.Transform(-Vector3.UnitZ * focusDepth, EyePose());
        Vector3 Angles() => SceneData.Vec(EditingCamera()["rotation"]);
        float Height() => ViewHeight(EditingCamera()["camera"]);
        var oldSelection = SelectedIds.ToArray();
        string active = selected;
        var tool = currentTool;
        int history = commits;
        var point = new Point(330, 260);
        ResetViewCamera();
        var block = scene.Objects("entities").First(e => e.S("name").Contains("Bloco_Verde"));
        PickFromViewport(block.S("id"), false);
        Check(ViewportKey(Keys.NumPad1) && ViewportKey(Keys.F) && IsOrtho && !FlatView,
            "Vista frontal ortográfica continua tridimensional após enquadrar");
        var center = Pivot();
        Press(point, MouseButtons.Middle);
        Motion(new(402, 214), MouseButtons.Middle); EndEditDrag();
        var pivot = Pivot();
        var pose = EyePose();
        float depth = focusDepth, size = Height();
        float tolerance = Math.Max(.0005f, depth * .00002f);
        bool FixedPivot() => Vector3.Distance(Pivot(), pivot) < tolerance && focusDepth == depth && Height() == size;
        Check(Vector3.Distance(center, pivot) > tolerance, "Deslocar o pivô com o botão central antes da órbita");

        // Mudar a seleção sem pedir outro enquadramento não deve recentralizar a vista.
        PickManyFromViewport(oldSelection, false); selected = active;
        begin();
        Check(viewportDrag == DragKind.Orbit && flightPointer?.Raw == true && cursor.Visibility == -1 &&
            cursor.Registrations == 1 && cursor.Clip == new Rectangle(cursor.Position, new Size(1, 1)) && FixedPivot(),
            "Botão direito em 3D ortográfico captura o mouse na borda e conserva o foco anterior");
        var angles = Angles();
        flightPointer!.AddMotion(50, -20);
        MoveEditDrag(new(MouseButtons.Right, 0, 1, 1, 0), -370, -212);
        FlightStep(.016f);
        Check(Math.Abs(Angles().X - angles.X - 20 * flight.Sensitivity) < .001f &&
            Math.Abs(MathF.IEEERemainder(Angles().Y - angles.Y + 50 * flight.Sensitivity, 360)) < .001f &&
            Vector3.Distance(EyePose().Translation, pose.Translation) > tolerance && FixedPivot(),
            "Órbita relativa em dois eixos move o olho sem duplicar eventos nem deslocar o pivô");
        var turned = EyePose();
        bool stable = true;
        float excursion = 0;
        for (int i = 0; i < 90; i++)
        {
            flightPointer.AddMotion(100, 0);
            FlightStep(.016f);
            stable &= FixedPivot();
            excursion = Math.Max(excursion, Vector3.Distance(turned.Translation, EyePose().Translation));
        }
        Check(stable && excursion > depth * 1.9f && Vector3.Distance(turned.Translation, EyePose().Translation) < tolerance &&
            Vector3.Distance(Vector3.TransformNormal(Vector3.UnitZ, turned), Vector3.TransformNormal(Vector3.UnitZ, EyePose())) < .0001f,
            "Cinco voltas ortográficas completas mantêm o raio, o pivô, o zoom e a orientação");
        var stationary = EyePose();
        var speed = flight.Speed;
        bool stationaryKeys = true;
        foreach (var key in new[] { Keys.W, Keys.A, Keys.S, Keys.D, Keys.Q, Keys.E })
        {
            ViewportKey(key); FlightStep(.05f);
            stationaryKeys &= EyePose() == stationary && flightKeys.Count == 0 && currentTool == tool;
            ViewportKeyUp(key);
        }
        Zoom(120);
        Check(stationaryKeys && EyePose() == stationary && FixedPivot() && tool == currentTool && flight.Speed == speed &&
            flightVelocity == Vector3.Zero && flightKeys.Count == 0,
            "A órbita ortográfica não permite voo, mudança de ferramenta ou zoom pela roda");
        flightPointer.AddMotion(35, 0);
        EndEditDrag();
        Check(EyePose().Translation != stationary.Translation && FixedPivot(),
            "A última amostra antes da soltura ainda orbita sobre o mesmo pivô");
        released("Soltar a órbita ortográfica devolve o cursor ao ponto de partida");

        // Uma vista restaurada pode ter uma distância focal diferente da distância à seleção.
        focusDepth = FocusDistance(EyePose()) * .75f;
        depth = focusDepth; pivot = Pivot(); stationary = EyePose();
        begin(); flightPointer!.AddMotion(77, 5); CancelFlight();
        Check(EyePose() == stationary && FixedPivot(), "Perder o foco descarta o movimento ortográfico ainda não aplicado");
        released("Perder o foco restaura cursor e recorte após a órbita");
        begin(); view.Capture = false; FlightStep(.016f);
        released("Perder a captura encerra a órbita ortográfica");
        begin(); Check(ViewportKey(Keys.Escape), "Esc encerra a órbita ortográfica");
        released("Esc restaura a visibilidade do cursor na órbita");

        cursor.AllowRaw = false; begin();
        var middle = cursor.Position;
        cursor.Position = new(middle.X + 40, middle.Y);
        MoveEditDrag(new(MouseButtons.Right, 0, point.X, point.Y, 0), 40, 0);
        FlightStep(.016f);
        Check(cursor.Position == middle && EyePose().Translation != stationary.Translation && FixedPivot(),
            "A órbita sem entrada relativa recentraliza o ponteiro sem mover o pivô");
        EndEditDrag(); cursor.AllowRaw = true;
        released("O modo de tela também restaura o cursor ao terminar a órbita");

        int hides = cursor.Hides;
        ModifierKeys = Keys.Alt;
        Press(point); pivot = Pivot(); depth = focusDepth; stationary = EyePose();
        Motion(new(369, 238));
        Check(viewportDrag == DragKind.Orbit && EyePose().Translation != stationary.Translation && FixedPivot(),
            "Alt e botão esquerdo continuam orbitando em projeção ortográfica");
        EndEditDrag();
        Press(point, MouseButtons.Right); Motion(new(372, 242), MouseButtons.Right);
        Check(viewportDrag == DragKind.Dolly && Height() < size && cursor.Hides == hides && flightPointer == null,
            "Alt e botão direito ajustam o zoom ortográfico sem captura relativa");
        EndEditDrag(); ModifierKeys = Keys.None;
        ViewportKey(Keys.NumPad7);
        pivot = Pivot(); depth = focusDepth; size = Height(); stationary = EyePose();
        begin(); flightPointer!.AddMotion(0, -75); FlightStep(.016f); EndEditDrag();
        Check(IsOrtho && !FlatView && FixedPivot() && Vector3.Distance(stationary.Translation, EyePose().Translation) > tolerance,
            "A órbita também funciona partindo da vista superior");
        ViewportKey(Keys.NumPad5); stationary = EyePose();
        begin(); flightPointer!.AddMotion(25, 0); FlightStep(.016f);
        Check(!IsOrtho && EyePose() != stationary && EyePose().Translation == stationary.Translation,
            "Voltar à perspectiva restaura o olhar livre em torno do olho");
        EndEditDrag();
        released("Alternar entre órbita e voo preserva a restauração do mouse");
        Check(history == commits && currentTool == tool && selected == active && selection.SetEquals(oldSelection),
            "A navegação ortográfica mantém seleção, ferramenta e histórico");
        ResetViewCamera();
    }
}
