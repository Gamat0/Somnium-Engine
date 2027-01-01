// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    // Nunca restrinja o cursor do usuário durante uma verificação fora da tela.
    sealed class TestGameCursor : IFlightCursor
    {
        public Rectangle Clip { get; set; } = new(-40000, -40000, 80000, 80000);
        public Point Position { get; set; } = new(18, 12);
        public bool AllowRaw = true, Registered;
        public int Hidden;
        public void Hide() => Hidden++;
        public void Show() => Hidden--;
        public bool Register(nint target) => Registered = AllowRaw;
        public void Unregister() => Registered = false;
    }

    async Task VerifyPlayWorkspace(Action<bool, string> check)
    {
        LoadProject(Read(Library("prism.somnium")));
        var initial = (maximizeOnPlay, immersive, previewGame, maximizedDock);
        string document = project.ToJsonString();
        var edits = (undo.Count, redo.Count);
        var profile = shortcuts;
        var prevPointer = gamePointer;
        var previousLock = input.CursorLock;
        var oldSetting = confineOnPlay;
        var cursor = new TestGameCursor();
        var desktop = cursor.Clip;
        var origin = cursor.Position;
        gamePointer = new GamePointer(cursor);
        confineOnPlay = true;
        shortcuts = new ShortcutMap();
        void Press(Keys keys)
        {
            Down(this, new KeyEventArgs(keys));
            OnKeyUp(new KeyEventArgs(keys));
        }
        try
        {
            ViewTab(true);
            var script = project.Objects("scripts").First();
            string code = script.S("code");
            script["code"] = "#error falha intencional de entrada\n" + code;
            string badLayout = SerializeLayout();
            bool failed = false;
            try { await StartGame(); }
            catch (InvalidDataException) { failed = true; }
            finally { script["code"] = code; }
            check(!MouseConfined && cursor.Clip == desktop && cursor.Position == origin,
                "Uma falha de compilação não captura o mouse");
            check(failed && game == null && beforePlay == null && previewGame && SerializeLayout() == badLayout &&
                project.ToJsonString() == document, "Falha de compilação preserva a prévia, o layout e a cena de autoria");

            for (int n = 0; n < 2; n++)
            {
                maximizeOnPlay = n == 0;
                ViewTab(n == 0);
                if (n == 1) ToggleDock(right);
                var prior = (previewGame, immersive, maximizedDock);
                var layout = JsonNode.Parse(SerializeLayout())!.AsObject();
                layout["previewGame"] = false;
                await StartGame();
                var session = game!;
                check(ViewingGame && !paused && maximizedDock == null && immersive == maximizeOnPlay && beforePlay == prior,
                    $"Iniciar partida {n + 1} a partir da vista e do painel escolhidos");
                Rectangle SurfaceBounds() => view.RectangleToScreen(view.ClientRectangle);
                check(MouseConfined && cursor.Clip == SurfaceBounds() && cursor.Clip.Contains(cursor.Position),
                    "Jogar restringe o mouse visível à imagem do jogo");
                if (n == 0)
                {
                    var oldFormat = gameFormat;
                    gameFormat = AspectFormats[^1]; Fit(); SyncGamePointer();
                    check(cursor.Clip == SurfaceBounds() && cursor.Clip.Width < host.Width,
                        "O formato retrato exclui as faixas pretas ao redimensionar");
                    input.Press("Mouse0");
                    Press(Keys.Escape);
                    check(game == session && !MouseConfined && cursor.Clip == desktop && cursor.Position == origin &&
                        !input.Held.Contains("Mouse0"), "Esc solta o mouse sem encerrar a partida e limpa os botões");
                    var heldEsc = Message.Create(Handle, 0x100, (IntPtr)Keys.Escape, (IntPtr)(1 << 30));
                    check(ProcessCmdKey(ref heldEsc, Keys.Escape) && game == session, "Segurar Esc não interrompe a simulação");
                    gameFormat = oldFormat; Fit(); SyncGamePointer();
                    check(!MouseConfined && cursor.Clip == desktop, "Redimensionar não recaptura depois de Esc");
                    void ClickView()
                    {
                        cursor.Position = view.PointToScreen(new Point(8, 8));
                        var click = new MouseEventArgs(MouseButtons.Left, 1, 8, 8, 0);
                        PointerDown(view, click); PointerUp(view, click);
                    }
                    ClickView();
                    check(MouseConfined && cursor.Clip == SurfaceBounds(), "Clique no jogo volta a confinar");
                    ToggleGamePointer(); ClickView();
                    check(!MouseConfined && cursor.Clip == desktop, "A opção de mouse livre respeita os cliques no jogo");
                    ToggleGamePointer();
                    ViewTab(false);
                    check(!MouseConfined && cursor.Clip == desktop, "Trocar para Cena libera o mouse");
                    ViewTab(true); ClickView();
                    var other = new Rectangle(10, 10, 80, 80);
                    cursor.Clip = other; SyncGamePointer();
                    check(!MouseConfined && cursor.Clip == other, "Outra janela conserva seu próprio limite de cursor");
                    cursor.Clip = desktop;
                    project["fpsMouse"] = true;
                    ClickView();
                    var center = view.PointToScreen(new Point(view.Width / 2, view.Height / 2));
                    check(cursor.Registered && cursor.Hidden == 1 && cursor.Position == center &&
                        cursor.Clip == new Rectangle(center, new Size(1, 1)) && !input.Taps.Contains("Mouse0"),
                        "FPS centraliza e oculta o mouse. Recapturar não dispara.");
                    gamePointer.Relative!.AddMotion(2400, -82);
                    gamePointer.Relative.AddMotion(120, 2);
                    SyncGamePointer(); SyncGamePointer();
                    check(input.Pointer.SequenceEqual([0d, 0d]) && input.Look.SequenceEqual([2520d, -80d]) &&
                        input.MouseDelta.SequenceEqual([2520d, 80d]), "FPS acumula uma vez, sem o botão direito");
                    Press(Keys.Escape);
                    check(!MouseConfined && cursor.Hidden == 0 && !cursor.Registered && cursor.Clip == desktop &&
                        input.Look.SequenceEqual([0d, 0d]), "Esc devolve o cursor e descarta o movimento FPS");
                    cursor.AllowRaw = false;
                    ClickView();
                    cursor.Position = new Point(center.X + 12, center.Y - 7);
                    var move = new MouseEventArgs(MouseButtons.None, 0, 0, 0, 0);
                    PointerMove(view, move); PointerMove(view, move); SyncGamePointer();
                    check(cursor.Position == center && cursor.Hidden == 1 && input.Look.SequenceEqual([12d, -7d]),
                        "FPS sem entrada bruta ignora o movimento de recentralização");
                    Pause(true);
                    check(cursor.Hidden == 0 && cursor.Clip == desktop, "A pausa libera a captura FPS");
                    Pause(false);
                    check(cursor.Hidden == 1 && cursor.Position == center, "Continuar recentraliza o mouse");
                    cursor.Clip = other; SyncGamePointer();
                    check(cursor.Hidden == 0 && !MouseConfined && cursor.Clip == other, "FPS respeita a captura de outra janela");
                    cursor.Clip = desktop;
                    project.Remove("fpsMouse");
                    ClickView();
                    void Request(int? mode, bool visible = true, JsonObject? shape = null)
                    {
                        session.ScriptCursor = new JsonObject { ["mode"] = mode, ["visible"] = visible, ["shape"] = shape };
                        SyncGamePointer();
                    }
                    Request(0, false);
                    check(!MouseConfined && input.CursorLock == 0 && gameCursor != null && cursor.Hidden == 0 &&
                        cursor.Clip == desktop, "Cursor.visible oculta só na vista e None conserva o movimento livre");
                    Press(Keys.Escape); SyncGamePointer();
                    check(game == session && gameCursor == null, "Esc devolve o cursor livre invisível sem parar");
                    Request(1);
                    check(input.CursorLock == 1 && cursor.Hidden == 1 && gameCursor == null && cursor.Position == center,
                        "Locked prevalece sobre visible e ativa a mira relativa");
                    Press(Keys.Escape); Request(1, false); SyncGamePointer();
                    check(input.CursorLock == 0 && cursor.Clip == desktop && cursor.Hidden == 0 && gameCursor == null,
                        "Escrever o mesmo modo ou alterar visible não recaptura após Esc");
                    ClickView(); Request(2, false);
                    check(input.CursorLock == 2 && cursor.Clip == SurfaceBounds() && cursor.Hidden == 0 && gameCursor != null,
                        "Confined substitui Locked sem duplicar a ocultação");
                    JsonObject IconData(bool software) => new()
                    {
                        ["width"] = 2, ["height"] = 2, ["hotX"] = 1, ["hotY"] = 0, ["software"] = software,
                        ["rgba"] = Convert.ToBase64String(new byte[] { 255, 0, 0, 255, 0, 255, 0, 255, 0, 0, 255, 255, 0, 0, 0, 0 })
                    };
                    Request(2, true, IconData(false));
                    check(gameCursor is { Software: null } && gameCursor.Native.HotSpot == new Point(1, 0),
                        "SetCursor cria um cursor do Windows com o ponto de clique informado");
                    Request(0, true, IconData(true));
                    cursor.Position = view.PointToScreen(new Point(8, 8));
                    DrawFrame();
                    using (var frameImage = gpu!.Capture())
                    {
                        var red = frameImage.GetPixel(7, 8);
                        var green = frameImage.GetPixel(8, 8);
                        var blue = frameImage.GetPixel(7, 9);
                        check(red.R > 245 && red.G < 10 && green.G > 245 && green.B < 10 && blue.B > 245 && blue.R < 10,
                            "ForceSoftware desenha RGBA no quadro de jogo deslocado pelo ponto de clique");
                    }
                    cursor.Position = new Point(SurfaceBounds().Right + 2, SurfaceBounds().Bottom);
                    check(SoftwarePointer() == null, "O cursor por software desaparece fora do jogo");
                    Request(0);
                    check(gameCursor == null && gpu.SoftwarePointer == null, "SetCursor(null) restaura o cursor padrão");
                    Request(null, false);
                    check(input.CursorLock == 2 && gameCursor != null, "Visibilidade isolada mantém a preferência do editor");
                    ReleaseGamePointer(); SyncGamePointer();
                    check(gameCursor == null && input.CursorLock == 0 && cursor.Clip == desktop, "Perda de foco suspende o cursor do jogo");
                    session.ScriptCursor = null;
                    ClickView();
                }
                if (n == 1)
                {
                    shortcuts.Assign("pause", Keys.Control | Keys.F8);
                    shortcuts.Assign("step", Keys.Control | Keys.F10);
                    shortcuts.Assign("playAlt", Keys.Control | Keys.F12);
                }
                Press(Keys.Control | Keys.Alt | Keys.Shift | Keys.P);
                check(game == session && !paused, "Modificadores adicionais não acionam Pausar ou Parar");
                Press(shortcuts["pause"]);
                check(paused && game == session && !MouseConfined && cursor.Clip == desktop,
                    "Pausar libera o mouse e mantém a partida " + (n + 1));
                var repeat = Message.Create(Handle, 0x100, (IntPtr)(shortcuts["pause"] & Keys.KeyCode), (IntPtr)(1 << 30));
                check(ProcessCmdKey(ref repeat, shortcuts["pause"]) && paused, "Segurar o atalho não retoma o jogo");
                var priorKeys = shortcuts;
                shortcuts = new ShortcutMap { Unity = true };
                var selectedBefore = selection.ToArray();
                Press(Keys.Control | Keys.Shift | Keys.R);
                Press(Keys.Shift | Keys.D);
                Press(Keys.Control | Keys.Shift | Keys.N);
                Press(Keys.L);
                check(paused && !pendingRestart && game == session && selection.SequenceEqual(selectedBefore) &&
                    project.ToJsonString() == document, "Na pausa, comandos de edição não reiniciam a sessão nem alteram a cena");
                shortcuts = priorKeys;
                double frame = session.State.N("frame");
                Press(shortcuts["step"]);
                for (int attempt = 0; busy && attempt < 1000; attempt++) await Task.Delay(10);
                check(game == session && session.State.N("frame") == frame + 1 && paused,
                    $"Avançar exatamente um quadro em pausa no ciclo {n + 1}");
                Press(shortcuts["pause"]);
                check(game == session && !paused && MouseConfined && cursor.Clip == SurfaceBounds(),
                    "Continuar conserva a sessão e restaura o limite do mouse");
                if (n == 1)
                {
                    Press(Keys.Control | Keys.P);
                    check(game == session && !paused, "Reatribuir o atalho libera a combinação anterior");
                }
                Press(shortcuts["playAlt"]);
                check(!MouseConfined && cursor.Clip == desktop, "Parar devolve o mouse à área de trabalho");
                check(game == null && !paused && beforePlay == null && !previewGame &&
                    prior.immersive == immersive && prior.maximizedDock == maximizedDock &&
                    JsonNode.DeepEquals(JsonNode.Parse(SerializeLayout()), layout) && (n == 0 || right.Visible && !host.Visible),
                    $"Parar retorna à Cena e preserva o painel e as proporções no ciclo {n + 1}");
                check(document == project.ToJsonString() && edits == (undo.Count, redo.Count),
                    $"O ciclo {n + 1} preserva a cena e o histórico de autoria");
            }
            await VerifyCursorScript(check, cursor, desktop);
        }
        finally
        {
            shortcuts = profile;
            if (game != null) Stop();
            gamePointer = prevPointer;
            input.CursorLock = previousLock;
            confineOnPlay = oldSetting;
            (maximizeOnPlay, immersive, previewGame, maximizedDock) = initial;
            LayoutEditor();
        }
    }

    // Exercita o caminho completo do C# ao cursor simulado. A visão e a entrada
    // usam a mesma sessão nativa de uma partida normal, sem prender o mouse real.
    async Task VerifyCursorScript(Action<bool, string> check, TestGameCursor cursor, Rectangle desktop)
    {
        var sample = Read(Library("space.somnium"));
        sample["fpsMouse"] = true;
        var stage = sample.Item("scenes", sample.S("start"))!;
        var owner = stage.Item("entities", stage.S("camera"))!;
        var file = new ScriptSource(Id(), "ControleCursor.cs", """
            using UnityEngine;
            public class ControleCursor : MonoBehaviour
            {
                void Start() { Cursor.lockState = CursorLockMode.None; }
                void Update()
                {
                    if (Input.GetKeyDown(KeyCode.L)) Cursor.lockState = CursorLockMode.Locked;
                    if (Input.GetKeyDown(KeyCode.C) && Cursor.lockState == CursorLockMode.None)
                    {
                        var image = new Texture2D(2, 2);
                        image.SetPixel(1, 1, new Color(1f, 0f, 0f, 1f));
                        image.Apply();
                        Cursor.SetCursor(image, new Vector2(1, 0), CursorMode.ForceSoftware);
                        Cursor.lockState = CursorLockMode.Confined;
                    }
                    if (Input.GetKeyDown(KeyCode.V)) Cursor.visible = !Cursor.visible;
                }
            }
            """).ToJson();
        sample.A("scripts").Add(file);
        owner["components"] = new JsonArray(new JsonObject
        {
            ["id"] = Id(), ["script"] = file.S("id"), ["enabled"] = true, ["values"] = new JsonObject()
        });
        LoadProject(sample);
        await StartGame();
        async Task Tick(string key = "")
        {
            if (key.Length > 0) input.Press(key);
            await game!.TickAsync(1, input);
            if (key.Length > 0) input.Release(key);
            SyncGamePointer();
        }
        await Tick();
        check(input.CursorLock == 0 && !MouseConfined && cursor.Clip == desktop, "C# None substitui o modo FPS salvo");
        await Tick("KeyL");
        check(input.CursorLock == 1 && cursor.Hidden == 1, "C# Locked chega ao cursor relativo do Windows");
        Down(this, new KeyEventArgs(Keys.Escape));
        OnKeyUp(new KeyEventArgs(Keys.Escape));
        await Tick("KeyC");
        check(input.CursorLock == 2 && cursor.Hidden == 0 && gameCursor?.Hotspot == new Point(1, 0) &&
            gameCursor.Software?.GetPixel(2, 1).R == 255, "C# lê a soltura por Esc e aplica a imagem RGBA com hotspot");
        await Tick("KeyV");
        check(gameCursor != null && gameCursor.Software == null && MouseConfined, "C# visible oculta sem perder Confined");
        await Tick("KeyV");
        check(gameCursor?.Software != null, "C# visible restaura a mesma imagem");
        Stop();
        check(gameCursor == null && cursor.Clip == desktop && cursor.Hidden == 0, "Parar limpa imagem e captura do script");
    }
}
