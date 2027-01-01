// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    async Task VerifySelectionFollow(Action<bool, string> check)
    {
        LoadProject(Read(Library("space.somnium")));
        var profile = shortcuts;
        var layout = (paneSplit, viewRatio, maximizeOnPlay, showLessons, previewGame, immersive, maximizedDock);
        bool Key(Keys key) => EditorKeys(new KeyEventArgs(key));
        Vector3 Pivot() => Vector3.Transform(-Vector3.UnitZ * focusDepth, EyePose());
        static bool Near(Vector3 p, Vector3 q) => Vector3.Distance(p, q) < .0002f;
        const Keys follow = Keys.Shift | Keys.F;
        try
        {
            shortcuts = new ShortcutMap();
            maximizeOnPlay = false;
            Split(PaneSplit.Columns);
            ViewTab(false);
            CreateEntity("box");
            var target = ActiveEntity!;
            string id = target.S("id");
            target["collider"] = Catalog["defaults"]!["collider"]!.DeepClone();
            var body = target["collider"]!;
            body["type"] = "dynamic";
            body["velocity"] = Coordinates(new(6, 0, 0));
            body["gravity"] = 0;
            body["interpolation"] = "interpolate";
            DrawFrame();
            var history = (undo.Count, redo.Count);
            string original = project.ToJsonString();
            check(shortcuts.Find(Keys.F)?.Id == "frame" && shortcuts.Find(follow)?.Id == "followSelection" &&
                shortcuts.Find(follow | Keys.Control)?.Id == "camera" && Key(follow) && following != null,
                "F, Shift+F e Ctrl+Shift+F disparam comandos independentes da Cena");
            var repeat = Message.Create(Handle, 0x100, (IntPtr)Keys.F, (IntPtr)(1 << 30));
            check(ProcessCmdKey(ref repeat, follow) && following != null, "Segurar Shift+F mantém a trava");
            PickEntity(scene.S("camera"));
            check(following == null, "Trocar a seleção na Hierarquia libera a câmera imediatamente");
            PickEntity(id);
            shortcuts.Assign("followSelection", Keys.Control | Keys.F10);
            check(!Key(follow) && Key(Keys.Control | Keys.F10) && following != null,
                "Personalizar o atalho de acompanhamento libera a combinação anterior");
            var authored = EyePose();
            await StartGame();
            var session = game!;
            await session.TickAsync(6, input);
            delta = 1.0 / 120;
            DrawFrame();
            var live = session.Scene.Item("entities", id)!;
            Vector3 point = gpu!.ResolvedPosition(id) ?? throw new InvalidDataException("Alvo ausente na simulação");
            check(ViewingGame && secondHost.Visible && secondGpu != null && following != null && point.X > .1f &&
                point.X < SceneData.Vec(live["position"]).X && Near(Pivot(), point) &&
                secondGpu.ScreenPoint(point) is { } location &&
                Math.Abs(location.X - secondView.Width * .5) < 2 && Math.Abs(location.Y - secondView.Height * .5) < 2,
                "A Cena dividida acompanha o corpo interpolado enquanto Jogo usa a câmera da partida");
            WindowShot("editor-acompanhar");
            Pause(true);
            await SingleStep();
            check(paused && Near(Pivot(), SceneData.Vec(live["position"])) && Pivot().X > point.X,
                "Em pausa, avançar um quadro leva o pivô à posição exata da simulação");
            Stop(); DrawFrame();
            check(following != null && Near(EyePose().Translation, authored.Translation) &&
                project.ToJsonString() == original && history == (undo.Count, redo.Count),
                "Parar recupera o enquadramento de autoria sem alterar o projeto ou o histórico");
            check(Key(Keys.Control | Keys.F10) && following == null, "Destravar com o atalho personalizado");
            Key(Keys.Control | Keys.F10);
            await StartGame();
            await game!.TickAsync(6, input);
            DrawFrame();
            var moved = EyePose().Translation;
            game.Scene.Item("entities", id)!["active"] = false;
            DrawFrame();
            Stop();
            check(following == null && followBeforePlay == null && !Near(moved, authored.Translation) &&
                Near(EyePose().Translation, authored.Translation) && project.ToJsonString() == original,
                "Desativar o alvo libera a trava e Parar restaura a vista original imediatamente");
        }
        finally
        {
            if (game != null) Stop();
            ReleaseFollow();
            shortcuts = profile;
            (paneSplit, viewRatio, maximizeOnPlay, showLessons, previewGame, immersive, maximizedDock) = layout;
            DisposeSecondView();
            LayoutEditor();
        }
    }
}
