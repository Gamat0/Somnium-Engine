// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    sealed class FlightCursorStub : IFlightCursor
    {
        public Rectangle Clip { get; set; }
        public Point Position { get; set; }
        public bool AllowRaw { get; set; } = true;
        public int Visibility, Registrations, Hides;
        public void Hide() { Visibility--; Hides++; }
        public void Show() => Visibility++;
        public bool Register(nint target)
        {
            if (!AllowRaw) return false;
            Registrations++;
            return true;
        }
        public void Unregister() => Registrations--;
    }

    void FlightInertia(Action begin)
    {
        Check(!flight.Smooth && flight.Boost == 3, "Voo instantâneo e impulso de 3× por padrão");
        UpdateFlight(new(Smooth: true), false);
        (Vector3 Accelerated, Vector3 Braking, Vector3 Stopped) Traverse(int fps)
        {
            ResetViewCamera(); begin();
            var origin = EyePose().Translation;
            ViewportKey(Keys.E);
            for (int i = 0; i < fps / 4; ++i) FlightStep(1f / fps);
            var fast = EyePose().Translation - origin;
            Check(fast.Y > 0 && fast.Y < 2 && flightVelocity.Y < 8, "Aceleração progressiva a " + fps + " quadros/s");
            ViewportKeyUp(Keys.E);
            var speed = flightVelocity.Y;
            for (int i = 0; i < fps / 10; ++i) FlightStep(1f / fps);
            var slowing = EyePose().Translation - origin;
            Check(Flying && slowing.Y > fast.Y && flightVelocity.Y > 0 && flightVelocity.Y < speed,
                "Frenagem gradual a " + fps + " quadros/s");
            for (int i = 0; i < fps; ++i) FlightStep(1f / fps);
            var rest = EyePose().Translation - origin;
            Check(!Flying && flightVelocity == Vector3.Zero && rest.Y > slowing.Y, "Frenagem até o repouso");
            EndEditDrag();
            return (fast, slowing, rest);
        }
        var slow = Traverse(20);
        var quick = Traverse(120);
        Check(Vector3.Distance(slow.Accelerated, quick.Accelerated) < .0001f &&
            Vector3.Distance(slow.Braking, quick.Braking) < .0001f && Vector3.Distance(slow.Stopped, quick.Stopped) < .0001f,
            "Aceleração, frenagem e posição de repouso equivalentes a 20 e 120 quadros/s");
        ResetViewCamera(); begin();
        var turn = SceneData.Vec(EditingCamera()["rotation"]);
        flightPointer!.AddMotion(25, 0); FlightStep(.01f);
        Check(Math.Abs(SceneData.Vec(EditingCamera()["rotation"]).Y - turn.Y + 5) < .001f,
            "Suavizar deslocamento mantém a mira imediata");
        void Coast()
        {
            ViewportKey(Keys.W); FlightStep(.05f); ViewportKeyUp(Keys.W);
        }
        Coast();
        var stopped = EyePose();
        UpdateFlight(flight with { Smooth = false }, false); FlightStep(.05f);
        Check(EyePose() == stopped && !Flying, "Desligar a suavização zera toda a inércia");
        UpdateFlight(flight with { Smooth = true }, false);
        Coast(); stopped = EyePose();
        EndEditDrag(); begin(); FlightStep(.05f);
        Check(EyePose() == stopped && !Flying, "Soltar o botão não transfere inércia ao próximo voo");
        Coast(); view.Capture = false; FlightStep(.05f);
        Check(flightVelocity == Vector3.Zero && viewportDrag == DragKind.None, "Perda da captura cancela a inércia");
        begin(); Coast(); previewGame = true; FlightStep(.05f); previewGame = false;
        Check(flightVelocity == Vector3.Zero && viewportDrag == DragKind.None, "Trocar para Jogo interrompe a frenagem");
        begin(); Coast(); CancelFlight();
        Check(flightVelocity == Vector3.Zero && !Flying, "Cancelar por perda de foco interrompe a frenagem");
        UpdateFlight(new(Boost: 5), false); begin();
        var start = EyePose().Translation;
        ModifierKeys = Keys.Shift; ViewportKey(Keys.E); FlightStep(.05f); ModifierKeys = Keys.None;
        Check(Vector3.Distance(EyePose().Translation, start + Vector3.UnitY * 2) < .001f, "Impulso de Shift configurável");
        EndEditDrag();
        Check(new FlightSettings(Boost: 99).Validated().Boost == 8 && new FlightSettings(Boost: -1).Validated().Boost == 1,
            "Limites do impulso");
        UpdateFlight(new(), false);
        ResetViewCamera();
    }

    void FlightChecks()
    {
        var start = new Point(view.Width - 2, 220);
        var screen = view.PointToScreen(start);
        var desktop = Rectangle.Inflate(view.RectangleToScreen(view.ClientRectangle), 100, 100);
        var cursor = new FlightCursorStub { Clip = desktop, Position = screen };
        string preferences = Path.GetFullPath("PreferenciasDeTeste");
        var before = project.ToJsonString();
        var previousLens = lens;
        var oldTool = currentTool;
        void Begin()
        {
            cursor.Position = screen;
            BeginEditDrag(new MouseEventArgs(MouseButtons.Right, 1, start.X, start.Y, 0));
        }
        void Released(string label) => Check(cursor.Position == screen && cursor.Clip == desktop &&
            cursor.Visibility == 0 && cursor.Registrations == 0 && viewportDrag == DragKind.None &&
            flightPointer == null && flightKeys.Count == 0, label);

        try
        {
            InitializeFlight(cursor, preferences);
            ResetViewCamera();
            Begin();
            Check(cursor.Visibility == -1 && cursor.Clip == new Rectangle(screen, new Size(1, 1)) &&
                cursor.Registrations == 1, "Voo captura o cursor no clique à borda da vista");
            var pose = EyePose();
            var angles = SceneData.Vec(EditingCamera()["rotation"]);
            for (int i = 0; i < 90; ++i)
            {
                flightPointer!.AddMotion(100, 0);
                FlightStep(.015f);
            }
            var forward = Vector3.TransformNormal(-Vector3.UnitZ, pose);
            Check(Vector3.Distance(forward, Vector3.TransformNormal(-Vector3.UnitZ, EyePose())) < .00001f &&
                EyePose().Translation == pose.Translation, "Cinco voltas completas conservam posição e rumo");
            flightPointer!.AddMotion(15, -2000);
            flightPointer.AddMotion(15, 0);
            MoveEditDrag(new(MouseButtons.Right, 0, 1, 1, 0), -400, -300);
            FlightStep(.02f);
            var next = SceneData.Vec(EditingCamera()["rotation"]);
            Check(next.X == 89.9f && Math.Abs(MathF.IEEERemainder(next.Y - angles.Y + 6, 360)) < .001f,
                "Entrada relativa acumulada sem duplicar movimento do Windows");
            flightPointer.AddMotion(-20, 10000);
            EndEditDrag();
            Check(SceneData.Vec(EditingCamera()["rotation"]).X == -89.9f, "Último movimento antes de soltar o botão");
            Released("Restaurar cursor e recorte original na soltura");

            ResetViewCamera(); Begin();
            pose = EyePose();
            Check(ViewportKey(Keys.W) && ViewportKey(Keys.D) && oldTool == currentTool,
                "Teclas de voo preservam ferramentas de edição");
            BeginEditDrag(new(MouseButtons.Left, 1, 10, 35, 0));
            Check(viewportDrag == DragKind.Look && cursor.Registrations == 1, "Outro botão não aciona alças durante o voo");
            for (int i = 0; i < 60; i++) FlightStep(1f / 60);
            var diagonal = EyePose().Translation;
            Check(Math.Abs(Vector3.Distance(pose.Translation, diagonal) - 8) < .001f, "Velocidade diagonal normalizada");
            EditingCamera()["position"] = Coordinates(pose.Translation);
            focusDepth = 4000;
            for (int i = 0; i < 20; i++) FlightStep(1f / 20);
            Check(Vector3.Distance(EyePose().Translation, diagonal) < .001f,
                "Distância de voo independente do foco e da taxa de quadros");
            ViewportKeyUp(Keys.W); ViewportKeyUp(Keys.D);
            ViewportKey(Keys.Q); ModifierKeys = Keys.Shift;
            FlightStep(.05f);
            Check(Vector3.Distance(EyePose().Translation, diagonal - 1.2f * Vector3.UnitY) < .001f, "Shift acelera a descida em Y global");
            ModifierKeys = Keys.None;
            ViewportKeyUp(Keys.Q); ViewportKey(Keys.E);
            FlightStep(.05f);
            Check(Vector3.Distance(EyePose().Translation, diagonal - .8f * Vector3.UnitY) < .001f, "E sobe em Y global");
            var stationary = EyePose();
            FlightStep(float.NaN); FlightStep(-1);
            Check(stationary == EyePose(), "Rejeitar intervalos inválidos");
            Zoom(120);
            Check(Math.Abs(flight.Speed - 9.6f) < .001f && stationary == EyePose(), "Roda altera somente a velocidade durante o voo");
            Check(ViewportKey(Keys.Escape), "Esc encerra o voo");
            Released("Restaurar cursor ao cancelar com Esc");
            Begin(); FlightStep(.08f);
            Check(stationary == EyePose(), "Não conservar teclas de um voo anterior");
            view.Capture = false;
            FlightStep(.01f);
            Released("Restaurar cursor ao perder captura");
            Begin();
            CancelFlight(); CancelFlight();
            Released("Cancelar repetidamente não desequilibra a visibilidade");

            cursor.AllowRaw = false;
            Begin();
            Check(cursor.Clip == view.RectangleToScreen(view.ClientRectangle) && cursor.Position != screen,
                "Alternativa de voo sem dispositivo relativo");
            var center = cursor.Position;
            cursor.Position = new Point(center.X + 50, center.Y);
            flightPointer!.ScreenMotion();
            flightPointer.ScreenMotion();
            Check(flightPointer.TakeMotion() == new Vector2(50, 0) && cursor.Position == center,
                "Reposicionar o apontador sem gerar um retorno fictício");
            CancelFlight();
            Released("Restaurar a posição do cursor na alternativa por tela");

            Begin();
            cursor.Clip = desktop;
            CancelFlight();
            Released("Retomar posição original se o Windows já tiver liberado o cursor");
            cursor.AllowRaw = true;
            Begin();
            flightPointer!.UseScreenMotion();
            EndEditDrag();
            Released("Dispositivo absoluto devolve a inscrição de entrada relativa");
            Begin();
            var otherWindow = new Rectangle(screen.X - 10, screen.Y - 20, 50, 50);
            cursor.Clip = otherWindow;
            CancelFlight();
            Check(cursor.Clip == otherWindow && cursor.Visibility == 0, "Respeitar o recorte de outra janela");
            cursor.Clip = desktop;
            int captures = cursor.Hides;
            ModifierKeys = Keys.Shift; Begin();
            Check(viewportDrag == DragKind.Pan, "Shift já pressionado desloca a vista");
            EndEditDrag();
            ModifierKeys = Keys.Alt; Begin();
            Check(viewportDrag == DragKind.Dolly, "Alt e botão direito preservam o zoom");
            EndEditDrag();
            ModifierKeys = Keys.None; orientationLock = true; Begin();
            Check(viewportDrag == DragKind.Pan, "Vista bloqueada continua com pan");
            EndEditDrag();
            orientationLock = false;
            string mode = scene.S("mode");
            scene["mode"] = "2D";
            if (!IsOrtho) SwitchProjection();
            Begin();
            Check(viewportDrag == DragKind.Pan && cursor.Hides == captures, "Pan em 2D e demais gestos não escondem o cursor");
            EndEditDrag();
            scene["mode"] = mode;
            ResetViewCamera();
            ClickWidget("Camera"); ClickWidget("Navegação livre…");
            ClickWidget("flight-speed+"); ClickWidget("flight-sensitivity-"); ClickWidget("flight-invert");
            ClickWidget("flight-boost+"); ClickWidget("flight-smooth");
            SaveShot("flight-settings");
            var previousSize = view.ClientSize;
            ResizeView(164, 110);
            var header = viewButtons.Single(b => b.Key == "flight-back");
            var reset = viewButtons.Single(b => b.Key == "flight-reset");
            Check(header.Area.Top >= 0 && reset.Area.Bottom <= view.Height - 26 &&
                ButtonAt(Mid(header.Area)) == header && ButtonAt(Mid(reset.Area)) == reset, "Menu de voo íntegro na menor altura da vista");
            SaveShot("flight-compact");
            ResizeView(previousSize.Width, previousSize.Height);
            var changed = flight;
            flight = new();
            InitializeFlight(cursor, preferences);
            Check(flight == changed && flight.InvertY && flight.Speed > 9.6f && flight.Sensitivity < .2f &&
                flight.Smooth && flight.Boost == 4,
                "Preferências de voo persistem fora do projeto");
            ClickWidget("flight-reset"); ClickWidget("flight-back");
            Check(flight == new FlightSettings() && viewportMenu == ViewMenu.Camera, "Restaurar configurações do voo");
            viewportMenu = ViewMenu.None;
            Check(new FlightSettings(float.NaN, -1).Validated() == new FlightSettings(8, MinSensitivity),
                "Valores de navegação fora dos limites");
            FlightInertia(Begin);
            CheckOrthographicOrbit(cursor, Begin, Released);
            File.WriteAllText(flightFile!, """{"Speed":11,"Sensitivity":0.1,"InvertY":true}""");
            InitializeFlight(cursor, preferences);
            Check(flight == new FlightSettings(11, .1f, true), "Preferências antigas conservam velocidade e usam suavização desligada");
            File.WriteAllText(flightFile!, "{");
            InitializeFlight(cursor, preferences);
            Check(flight == new FlightSettings(), "Preferências inválidas voltam ao padrão");
            if (GameLens() is { } source)
            {
                var actual = CameraOverride(source);
                actual["camera"]!["nearClip"] = 100;
                actual["camera"]!["farClip"] = 110;
                lens = actual.DeepClone().AsObject();
                Begin();
                Check(lens["camera"]!["nearClip"] == null && lens["camera"]!["farClip"] == null && actual["camera"]!["nearClip"] != null,
                    "Voo restaura intervalo de edição no clone da câmera");
                EndEditDrag();
            }
            Check(before == project.ToJsonString(),
                "Controles e preferências preservam o projeto e a vista inicial");
        }
        finally
        {
            ModifierKeys = Keys.None;
            EndEditDrag(true);
            flightFile = null;
            flightCursor = null;
            flight = new();
            lens = previousLens;
            viewportMenu = ViewMenu.None;
            orientationLock = false;
        }
    }
}
