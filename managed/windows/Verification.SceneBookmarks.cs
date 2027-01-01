// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    sealed partial class SceneBookmarkPalette
    {
        internal void VerifyList(Action<bool, string> check, string folder)
        {
            void Key(Keys key)
            {
                Message msg = default;
                Expect(ProcessCmdKey(ref msg, key), "Tecla dos favoritos de câmera " + key);
            }
            void Paint(bool save = false)
            {
                using var image = new Bitmap(panel.Width, panel.Height);
                panel.DrawToBitmap(image, panel.ClientRectangle);
                if (save) image.Save(Path.Combine(folder, "editor-favoritos-camera.png"), ImageFormat.Png);
            }
            void Click(string text)
            {
                Paint();
                var r = panel.Targets.Last(h => h.Tip == text && h.Click != null).Area;
                panel.Exercise(new(r.Left + r.Width / 2, r.Top + r.Height / 2));
            }

            Paint();
            check(Count == 0 && panel.Targets.Any(h => h.Tip == "Restaurar   Enter" && h.Click == null),
                "Uma cena sem favoritos oferece salvar o primeiro enquadramento e desabilita restaurar");
            Key(Keys.Control | Keys.N);
            nameBox.Text = "   "; Key(Keys.Enter);
            check(mode == BookmarkAction.Save && notice != "" && Count == 0, "Recusar nome vazio sem criar um favorito");
            nameBox.Text = "  Entrada  "; Key(Keys.Enter);
            check(Browsing && Current?.Name == "Entrada", "Salvar o enquadramento pelo teclado");
            Key(Keys.F2); nameBox.Text = "Entrada principal"; Key(Keys.Enter);
            check(Current?.Name == "Entrada principal", "Renomear o favorito conserva sua posição na lista");
            var first = Current;
            studio.Dolly(2, Point.Empty);
            Key(Keys.Control | Keys.U); Key(Keys.Escape);
            check(Current == first && Browsing, "Esc cancela a atualização sem sobrescrever o enquadramento");
            Key(Keys.Control | Keys.U); Key(Keys.Enter);
            check(Current != first && Current == studio.CaptureSceneBookmark("Entrada principal"),
                "Atualização confirmada substitui apenas a câmera do favorito");
            studio.AlignView(2);
            Click("Salvar enquadramento   Ctrl + N");
            nameBox.Text = "ENTRADA PRINCIPAL"; Key(Keys.Enter);
            check(Count == 1 && notice != "", "Bloquear duplicatas mesmo com capitalização diferente");
            nameBox.Text = "Vista superior"; Key(Keys.Enter);
            studio.ApplyPlanarBookmark(true);
            studio.lens = new SceneBookmark("Mapa", 1, 2, 12, 0, 0, 0, true, 8, 50, 12, 0, true).Lens();
            studio.focusDepth = 12;
            Key(Keys.Control | Keys.N); nameBox.Text = "Mapa do cenário"; Key(Keys.Enter);
            check(Count == 3 && Current?.Planar == true, "Uma cena 3D aceita um enquadramento planar independente");
            Key(Keys.Home); Paint(true);
            Key(Keys.Down); Key(Keys.Delete); Key(Keys.Escape);
            check(Count == 3 && index == 1, "Cancelar a remoção mantém o favorito selecionado");
            Click("Remover   Del"); Key(Keys.Enter);
            check(Count == 2 && Current?.Name == "Mapa do cenário", "Confirmar remoção pelo menu mantém os outros favoritos");
            Key(Keys.D1);
        }
    }

    void VerifySceneBookmarks(Action<bool, string> check)
    {
        if (test == null) throw new InvalidOperationException("Use o perfil isolado de verificação.");
        var data = Read(Library("space.somnium"));
        string projectId = Id(), flatId = Id();
        data["id"] = projectId;
        var flat = Read(Library("flat.somnium")).Objects("scenes").First().DeepClone().AsObject();
        flat["id"] = flatId; data.A("scenes").Add(flat);
        LoadProject(data);
        ViewTab(false);
        string firstId = scene.S("id"), original = project.ToJsonString(), firstPath = bookmarkPath;
        int history = undo.Count;
        var paths = new HashSet<string> { firstPath };
        try
        {
            lens = null;
            var initial = CaptureSceneBookmark("Inicial");
            check(lens == null && initial.Valid() && Vector3.Distance(EyePose().Translation, new(initial.X, initial.Y, initial.Z)) < .0001f,
                "Ler a câmera inicial em coordenadas mundiais mantém a vista original");
            lens = new SceneBookmark("Entrada", 3, 5, 12, -15, 28, 0, false, 10, 63, 15, 0, false).Lens();
            focusDepth = 15;
            using (var palette = new SceneBookmarkPalette(this, false))
            {
                palette.Show(this); palette.VerifyList(check, test);
            }
            var first = sceneBookmarks[0];
            check(!FlatView && !IsOrtho && first == CaptureSceneBookmark(first.Name),
                "O número do favorito recupera posição, rotação, perspectiva e distância de foco");
            ResetSceneBookmarks();
            check(SceneBookmarkCount == 2 && sceneBookmarks[0] == first && sceneBookmarks[1].Planar,
                "Reabrir o perfil local restaura os enquadramentos e a ordem");
            orientationLock = true;
            check(RestoreSceneBookmark(1) != "" && orientationLock && CaptureSceneBookmark(first.Name) == first,
                "O cadeado impede trocar a orientação ou o modo pelo favorito");
            orientationLock = false;
            viewportDrag = DragKind.Look;
            check(!CanUseSceneBookmarks && RestoreSceneBookmark(1) != "" && viewportDrag == DragKind.Look,
                "Favoritos não interrompem o gesto de navegação livre");
            viewportDrag = DragKind.None;
            ViewTab(true);
            check(RestoreSceneBookmark(1) == "" && !previewGame && FlatView && IsOrtho && focusDepth == 12 &&
                SceneData.Vec(lens!["position"]) == new Vector3(1, 2, 12) && lens["camera"].N("size") == 8,
                "Restaurar pela prévia do jogo volta à Cena com o zoom e o plano 2D");
            TogglePlanarView();
            check(!FlatView && CaptureSceneBookmark(first.Name) == first,
                "Desligar o modo 2D após abrir um favorito planar conserva a última vista espacial");
            check(RestoreSceneBookmark(1) == "" && RestoreSceneBookmark(0) == "" && !FlatView,
                "O favorito 3D sai do modo planar");
            var pivot = Vector3.Transform(-Vector3.UnitZ * focusDepth, EyePose());
            Reorient(new(-33, 60, 0));
            check(Vector3.Distance(pivot, Vector3.Transform(-Vector3.UnitZ * focusDepth, EyePose())) < .0001f,
                "Orbitar depois de restaurar preserva o centro de foco");

            SelectScene(flatId);
            paths.Add(bookmarkPath);
            check(SceneBookmarkCount == 0 && bookmarkPath != firstPath && FlatView,
                "Uma cena 2D do mesmo projeto tem seus próprios favoritos");
            Dolly(1, Point.Empty);
            var saved = CaptureSceneBookmark("Mapa");
            check(ChangeSceneBookmark(BookmarkAction.Save, 0, saved.Name) == "" && saved.Planar,
                "Salvar a vista ortográfica de uma cena 2D");
            Dolly(3, Point.Empty);
            check(RestoreSceneBookmark(0) == "" && CaptureSceneBookmark(saved.Name) == saved,
                "A vista 2D recupera o tamanho anterior à aproximação");
            SelectScene(firstId);
            check(SceneBookmarkCount == 2 && bookmarkPath == firstPath && sceneBookmarks[0] == first,
                "Voltar à primeira cena recupera os dois favoritos originais");
            project["id"] = Id(); ResetSceneBookmarks();
            check(SceneBookmarkCount == 0 && bookmarkPath != firstPath, "Outro projeto com a mesma cena tem favoritos separados");
            project["id"] = projectId; ResetSceneBookmarks();
            check(project.ToJsonString() == original && undo.Count == history && redo.Count == 0,
                "Favoritos deixam o projeto, a câmera do jogo, a vista inicial e o histórico intactos");
            var file = File.ReadAllBytes(firstPath);
            File.WriteAllText(firstPath, "{");
            check(ChangeSceneBookmark(BookmarkAction.Remove, 0) != "" && SceneBookmarkCount == 2 && File.ReadAllText(firstPath) == "{",
                "Uma alteração externa impede sobrescrever a lista com dados antigos");
            ResetSceneBookmarks();
            check(SceneBookmarkCount == 0 && bookmarkError != "" && ChangeSceneBookmark(BookmarkAction.Save, 0, "Teste") != ""
                && File.ReadAllText(firstPath) == "{", "Arquivo inválido é preservado e não injeta uma câmera no editor");
            var malformed = new BookmarkFile(1, projectId, firstId, [first with { Depth = -1 }]);
            File.WriteAllBytes(firstPath, JsonSerializer.SerializeToUtf8Bytes(malformed));
            ResetSceneBookmarks();
            check(SceneBookmarkCount == 0 && bookmarkError != "" && RestoreSceneBookmark(0) != "",
                "Recusar um arquivo de favoritos com distância de foco inválida");
            File.WriteAllBytes(firstPath, file);
            ResetSceneBookmarks();
            check(SceneBookmarkCount == 2 && bookmarkError == "", "Reler os favoritos válidos recupera a lista após um erro de leitura");
        }
        finally
        {
            orientationLock = false; viewportDrag = DragKind.None;
            foreach (string path in paths) if (File.Exists(path)) File.Delete(path);
            ResetSceneBookmarks(); ViewTab(false);
        }
    }
}
