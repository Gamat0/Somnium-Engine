// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal static partial class AuthoringChecks
{
    static async Task<JsonObject> CheckDirectorData(string root, JsonObject project)
    {
        var scene = First(project);
        var main = Get(scene, scene.S("camera"));
        var output = Entity(scene, "Câmera de saída");
        output.Remove("mesh");
        output["camera"] = main["camera"]!.DeepClone();
        output["position"] = main["position"]!.DeepClone();
        output["rotation"] = main["rotation"]!.DeepClone();
        string outputId = output.S("id");
        var source = Entity(scene, "Plano lateral");
        source.Remove("mesh");
        source["camera"] = main["camera"]!.DeepClone();
        source["position"] = new JsonArray(-2, 3, 9);
        source["rotation"] = new JsonArray(-17, 350, 0);
        var rig = Entity(scene, "Suporte");
        rig.Remove("mesh");
        rig["position"] = new JsonArray(2, 0, 0);
        var nested = Entity(scene, "Câmera filha", rig.S("id"));
        nested.Remove("mesh");
        nested["camera"] = main["camera"]!.DeepClone();
        nested["position"] = new JsonArray(1, 4, 8);
        nested["rotation"] = new JsonArray(-22, 10, 0);

        var actor = Entity(scene, "Explorador");
        var other = Entity(scene, "Anel");
        string a = actor.S("id"), b = other.S("id");
        actor["position"] = new JsonArray(-3, 0, 0);
        actor["mesh"]!["color"] = "#fcb46d";
        other["position"] = new JsonArray(0, 0, -2);
        other["mesh"]!["shape"] = "torus";
        other["mesh"]!["color"] = "#a9e2ff";
        var motion = new AnimationClip(actor, null) { Loop = false, Auto = false };
        motion.Resize(1, false);
        motion.Put(new(0, 0, -2, 1));
        motion.Put(new(0, 1, 2, 0));
        motion.Put(new(1, 0, 0, 2));
        motion.Put(new(1, .5, 1, 2));
        motion.Put(new(1, 1, .3, 2));
        motion.Put(new(4, 0, 0, 0));
        motion.Put(new(4, 1, 90, 0));
        motion.Put(new(9, 0, .7, 0));
        motion.Put(new(9, 1, 1, 0));
        actor["animator"] = motion.Document();
        var ring = new AnimationClip(other, null) { PingPong = true };
        ring.Resize(1.5, false);
        ring.Put(new(1, 0, .4, 1));
        ring.Put(new(1, 1.5, 2, 0));
        ring.Put(new(3, 0, 0, 0));
        ring.Put(new(3, 1.5, 270, 0));
        other["animator"] = ring.Document();
        string untouched = project.ToJsonString();

        var boundary = new DirectorSession(scene, a);
        boundary.AddTrack(a);
        var duplicate = motion.Document();
        duplicate.A("keys").Add(new JsonObject { ["track"] = "x", ["time"] = .5, ["value"] = 3, ["ease"] = "linear" });
        duplicate.A("keys").Add(new JsonObject { ["track"] = "x", ["time"] = .5, ["value"] = 5, ["ease"] = "linear" });
        boundary.EditBlock(boundary.Block! with { Clip = duplicate, Start = 2, Reverse = true });
        var dupPreview = new DirectorPreview(boundary);
        dupPreview.Seek(2.5);
        Near(AnimationClip.Read(Get(dupPreview.Scene, a), 0), 3, "Chaves coincidentes na inversão com início deslocado");
        var shortClip = new AnimationClip(actor, motion.Document());
        shortClip.Resize(.6, false);
        boundary.EditBlock(boundary.Block! with { Clip = shortClip.Document(), Reverse = false, Duration = .6, Start = 0 });
        var clipped = new DirectorPreview(boundary);
        for (int i = 0; i <= 40; ++i)
        {
            double t = .6 * i / 40;
            clipped.Seek(t);
            Near(AnimationClip.Read(Get(clipped.Scene, a), 0), shortClip.Sample(0, t), "Suave com fim fora da régua", .00008);
        }
        Reject(() => boundary.EditBlock(boundary.Block! with { Repeats = 128 }), "mais de 10.000 chaves após composição");

        var d = new DirectorSession(scene, a);
        Verify(d.Data.Tracks.Length == 0 && !d.Modified && d.Data.Camera == null && !d.CanUndo, "Legado sem sequência");
        Verify(JsonNode.DeepEquals(d.Build(true), scene), "A abertura alterou o documento de origem.");
        d.AddTrack(a);
        Verify(d.Block?.Duration == 1 && d.Target == actor, "Importar clipe do ator");
        Reject(() => d.AddTrack(a), "duas faixas para um objeto");
        d.EditBlock(d.Block! with { Name = "Travessia", Start = .5 });
        d.Duplicate();
        var second = d.Block!;
        d.EditBlock(second with { Name = "Retorno", Start = 2, Duration = 2, Reverse = true, Repeats = 2 });
        var before = d.Data;
        Reject(() => d.EditBlock(d.Block! with { Start = 1 }), "sobreposição");
        Reject(() => d.Resize(3, false), "cortar bloco existente");
        Reject(() => d.EditBlock(d.Block! with { Repeats = 129 }), "limite de ciclos");
        Reject(() => d.EditBlock(d.Block! with { Start = double.NaN }), "tempo inválido");
        Verify(ReferenceEquals(before, d.Data), "Falha parcial ao rejeitar uma edição");
        d.ImportAll();
        Verify(d.Data.Tracks.Length == 2 && d.Target == other && d.Block?.Duration == 3, "Importar todos com ida e volta");
        d.EditBlock(d.Block! with { Name = "Órbita", Duration = 6, Repeats = 2 });
        var trackB = d.Track!;
        Reject(() => d.Rebind(a), "destino já dirigido");
        d.MoveTrack(-1);
        Verify(d.Data.Tracks[0] == trackB, "Subir faixa");
        d.History(false);
        Verify(d.Data.Tracks[1] == trackB && d.CanRedo, "Desfazer ordem");
        d.History(true);
        d.MoveTrack(1);
        d.Copy(false);
        d.Select(d.Data.Tracks[0].Id, "", 1.75);
        d.Paste();
        Near(d.Block!.Start, 4, "Anexar cópia sem sobrepor blocos");
        Verify(!ReferenceEquals(d.Block.Clip, trackB.Blocks[0].Clip) && JsonNode.DeepEquals(d.Block.Clip, trackB.Blocks[0].Clip),
            "Bloco colado deve ser independente");
        d.History(false);
        d.EndEdit();
        d.AddCamera(outputId);
        d.PutShot(DirectorShot.Capture(scene, main, 0) with { Name = "Plano geral" });
        d.PutShot(DirectorShot.Capture(scene, source, 1.75));
        var final = DirectorShot.Capture(scene, nested, 3.5) with { Ease = "smooth", Blend = 1.5, Name = "Aproximação" };
        Near(final.Position[0], 3, "Posição mundial da câmera filha");
        Near(final.Rotation[1], 10, "Rotação mundial da câmera filha", .00001);
        d.PutShot(final);
        Reject(() => d.PutShot(final with { Id = Id() }), "duas tomadas no mesmo instante");
        Reject(() => d.Rebind(nested.S("id")), "saída filha");
        d.Resize(12, true);
        Near(d.Shot!.Time, 7, "Redimensionar todas as tomadas");
        Near(d.Shot!.Blend, 3, "Redimensionar mistura");
        Near(d.Data.Tracks[0].Blocks[1].Start, 4, "Redimensionar blocos");
        d.EndEdit();
        d.History(false);
        d.Loop(true);
        d.Loop(false);
        d.Jump(false);
        Near(d.Cursor, 1.75, "Voltar ao corte");
        d.Jump(true);
        Near(d.Cursor, 3.5, "Avançar à tomada");
        d.Copy(true);
        Verify(d.Camera!.Shots.Length == 2, "Recortar tomada");
        d.Seek(4);
        d.Paste();
        Verify(d.Camera!.Shots[^1].Id != final.Id && d.Shot!.Time == 4, "Colar tomada com ID próprio");
        d.History(false);
        d.History(false);
        Verify(project.ToJsonString() == untouched, "A criação da sequência alterou a origem.");

        var preview = new DirectorPreview(d);
        void At(double t, string id, int channel, double expected, string description)
        {
            preview.Seek(t);
            Near(AnimationClip.Read(Get(preview.Scene, id), channel), expected, description, .0001);
        }
        At(0, a, 0, -3, "Antes do primeiro bloco");
        At(.5, a, 0, -2, "Início do bloco");
        At(.75, a, 0, -1.375, "Curva suave");
        At(1.8, a, 0, 2, "Sustentar pose no intervalo");
        At(2, a, 1, .3, "Primeira pose inversa");
        At(2.01, a, 1, 1, "Degrau inverso após a borda");
        At(2.5, a, 1, 1, "Degrau inverso no instante exato");
        At(2.51, a, 1, 0, "Segundo intervalo do degrau inverso");
        At(2.75, a, 0, -1.375, "Suave no sentido inverso");
        At(3, a, 0, 2, "Fronteira dos ciclos");
        At(4.6, a, 0, -2, "Sustentar a pose final");
        At(1.5, b, 1, 2, "Ida da segunda faixa");
        At(2.25, b, 3, 135, "Volta da segunda faixa");
        At(4.5, b, 3, 270, "Repetição de ida e volta");
        At(1.74, outputId, 0, 0, "Antes do corte");
        At(1.75, outputId, 0, -2, "Corte exato");
        At(2.75, outputId, 0, .5, "Transição entre poses");
        At(2.75, outputId, 4, 360, "Caminho angular curto");
        At(5, outputId, 0, 3, "Manter pose final");
        Verify(preview.Scene.S("camera") == outputId && preview.Scene["director"] == null, "Saída da prévia");

        var applied = d.Build(true);
        Verify(applied["director"] != null && applied.S("camera") == outputId, "Sequência aplicada");
        Verify(Get(applied, a)["animator"].B("auto") && !Get(applied, a)["animator"].B("loop"), "Gerar reprodução automática");
        project.A("scenes")[0] = applied;
        File.WriteAllText("Director.somnium", project.ToJsonString());
        var opened = Read("Director.somnium");
        using var runtime = new NativeSession(Path.Combine(root, "Runtime")) { Muted = true };
        var validated = await runtime.ValidateAsync(opened);
        Verify(JsonNode.DeepEquals(First(validated)["director"], applied["director"]), "O runtime não preservou os dados de direção.");
        var reloaded = new DirectorSession(First(validated), a);
        Verify(reloaded.Recovery.Count == 0 && !reloaded.Modified, "Falso conflito após salvar e abrir");
        Verify(JsonNode.DeepEquals(reloaded.Build(true), First(validated)), "Reabrir e aplicar não é estável");
        await runtime.StartAsync(opened);
        Verify(runtime.Scene.S("camera") == outputId, "O jogo ignorou a câmera de saída.");
        for (int pass = 0; pass < 78; ++pass)
        {
            await runtime.TickAsync(5, new GameInput());
            double time = runtime.State.N("time");
            preview.Seek(time);
            foreach (var id in new[] { a, b, outputId })
                foreach (int channel in new[] { 0, 1, 2, 3, 4, 5, 9 })
                    Near(AnimationClip.Read(Get(runtime.Scene, id), channel),
                        AnimationClip.Read(Get(preview.Scene, id), channel), $"Divergência em jogo, tempo {time} canal {channel}", .0001);
        }
        Console.WriteLine("OK direção multipista, inversão, ciclos, câmera filha, cortes e transição em 390 passos reais após gravação e leitura");

        reloaded.Enable(false);
        Verify(JsonNode.DeepEquals(Get(reloaded.Build(true), a)["animator"], motion.Document()), "Desativação não recuperou a base");
        reloaded.Select(DirectorSession.CameraRow);
        reloaded.RemoveLane();
        Verify(reloaded.Build(true).S("camera") == scene.S("camera"), "Recuperação da câmera anterior");
        while (reloaded.Data.Tracks.Length != 0) reloaded.RemoveLane();
        Verify(JsonNode.DeepEquals(reloaded.Build(true), scene), "Remover todas as faixas não restaurou os originais");

        var orphaned = Copy(applied);
        var clone = Copy(Get(orphaned, a));
        string alternate = Id();
        clone["id"] = alternate;
        orphaned.A("entities").Add(clone);
        var cloned = new DirectorSession(orphaned, alternate);
        Verify(!cloned.Bound(alternate) && cloned.Original(alternate) != null, "Duplicação alterou a faixa do objeto original");
        orphaned.A("entities").Remove(Get(orphaned, a));
        orphaned.A("entities").Remove(Get(orphaned, source.S("id")));
        var missing = new DirectorSession(orphaned, a);
        Verify(missing.Recovery.Count != 0 && missing.Track is { Enabled: false } && missing.Target == null, "Destino ausente");
        Reject(() => missing.Enable(true), "reativar vínculo órfão");
        missing.Rebind(alternate);
        missing.Enable(true);
        Verify(missing.Track!.Blocks.Length == 2 && missing.IsDirected(alternate), "Religar faixa órfã");
        missing.Select(DirectorSession.CameraRow, missing.Data.Camera!.Shots[1].Id);
        Verify(missing.Advice()?.Contains("removida") == true, "Avisar origem ausente");
        var recovered = new DirectorPreview(missing);
        recovered.Seek(1.75);
        Near(AnimationClip.Read(Get(recovered.Scene, outputId), 0), -2, "A pose desapareceu com a origem");
        var stale = Copy(applied);
        var edited = Get(stale, a);
        edited["animator"] = ring.Document();
        var conflict = new DirectorSession(stale, a);
        Verify(conflict.Recovery.Count == 1 && conflict.Track is { Enabled: false }, "Proteger alteração externa");
        conflict.Loop(true);
        Verify(JsonNode.DeepEquals(Get(conflict.Build(true), a)["animator"], edited["animator"]), "Perda da alteração externa");
        conflict.Enable(true);
        var propagated = conflict.Build(true);
        var again = new DirectorSession(propagated, a);
        again.RemoveLane();
        Verify(JsonNode.DeepEquals(Get(again.Build(true), a)["animator"], ring.Document()), "Base alterada não restaurada");
        var followed = Copy(scene);
        Get(followed, outputId)["camera"]!["follow"] = a;
        Reject(() => new DirectorSession(followed, a).AddCamera(outputId), "saída com acompanhamento");
        Console.WriteLine("OK conflitos de clipe, duplicação, exclusão, recuperação de vínculos e restauração dos originais");
        return validated;
    }
    static void CheckDirectorWindow(JsonObject project)
    {
        string original = project.ToJsonString();
        var scene = First(project);
        string target = DirectorSequence.Read(scene).Tracks[0].Target;
        using var editor = new DirectorEditor(project, scene, target, null, true)
        {
            StartPosition = FormStartPosition.Manual,
            Location = new Point(-16000, -16000)
        };
        Exception? error = null;
        editor.Shown += (_, _) => editor.BeginInvoke(new Action(() =>
        {
            try { editor.CheckWindow(); }
            catch (Exception failure) { error = failure; }
            finally { editor.Close(); }
        }));
        Application.Run(editor);
        if (error != null) throw error;
        Verify(original == project.ToJsonString(), "A janela de direção alterou a origem.");
        Console.WriteLine("OK prévia de direção D3D12 em WARP, arraste e ajuste de blocos e tomadas na janela");
    }
}
internal sealed partial class DirectorBoard
{
    public void CheckDrag(int lane, double from, double to)
    {
        int y = TopBar + lane * RowHeight + RowHeight / 2;
        OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, X(from), y, 0));
        OnMouseMove(new MouseEventArgs(MouseButtons.Left, 0, X(to), y, 0));
        OnMouseUp(new MouseEventArgs(MouseButtons.Left, 1, X(to), y, 0));
    }
}
internal sealed partial class DirectorEditor
{
    public void CheckWindow()
    {
        timer.Stop();
        if (renderer == null || renderError != null) throw new Exception(renderError ?? "Renderizador indisponível");
        void Screenshot(string filename)
        {
            Render();
            using var screen = renderer.Capture();
            using var screenshot = new Bitmap(Width, Height);
            DrawToBitmap(screenshot, new Rectangle(Point.Empty, Size));
            using var canvas = Graphics.FromImage(screenshot);
            var rect = RectangleToScreen(ClientRectangle);
            canvas.DrawImageUnscaled(screen, view.Left + rect.Left - Left, view.Top + rect.Top - Top);
            screenshot.Save(filename, ImageFormat.Png);
            Console.WriteLine(Path.GetFullPath(filename));
        }
        AuthoringChecks.Verify(!Session.Modified && Session.Recovery.Count == 0, "A janela abriu alterada");
        board.CheckDrag(1, .8, 1.05);
        AuthoringChecks.Near(Session.Block!.Start, .75, "Arrastar o corpo do bloco");
        board.CheckDrag(1, 1.74, 1.89);
        AuthoringChecks.Near(Session.Block!.Duration, 1.15, "Esticar borda", .02);
        History(false);
        History(false);
        AuthoringChecks.Verify(!Session.Modified, "Histórico de arraste");
        ((NumericUpDown)inspector.Controls["cycles"]!).Value = 2;
        AuthoringChecks.Verify(Session.Block!.Repeats == 2, "Editar ciclos");
        History(false);
        Seek(.85);
        Screenshot("Director.png");
        using var a = renderer.Capture();
        board.CheckDrag(0, 1.9, 2.15);
        AuthoringChecks.Near(Session.Shot!.Time, 2, "Deslocar tomada");
        History(false);
        var final = Session.Data.Camera!.Shots[^1];
        Choose(DirectorSession.CameraRow, final.Id, 2.85);
        ((NumericUpDown)inspector.Controls["Posição X"]!).Value = 2.5m;
        AuthoringChecks.Near(Session.Shot!.Position[0], 2.5, "Editar pose");
        History(false);
        Seek(2.85);
        Screenshot("DirectorCamera.png");
        using var b = renderer.Capture();
        TogglePose();
        AuthoringChecks.Verify(poseMode && !viewChoice.Enabled && Session.Cursor == final.Time, "Modo de enquadramento de tomada");
        ViewPress(null, new MouseEventArgs(MouseButtons.Right, 1, 80, 60, 0));
        ViewMotion(null, new MouseEventArgs(MouseButtons.Right, 0, 110, 65, 0));
        Render();
        AuthoringChecks.Near(Session.Shot!.Rotation[1], final.Rotation[1], "Arraste temporário alterou o documento.");
        FinishPoseDrag(true);
        AuthoringChecks.Near(Session.Shot!.Rotation[1], final.Rotation[1] - 6, "Arraste para girar");
        ViewPress(null, new MouseEventArgs(MouseButtons.Left, 1, 80, 60, 0));
        ViewMotion(null, new MouseEventArgs(MouseButtons.Left, 0, 110, 65, 0));
        FinishPoseDrag(false);
        AuthoringChecks.Near(Session.Shot!.Position[0], final.Position[0], "Cancelar movimento da câmera");
        ViewWheel(null, new MouseEventArgs(MouseButtons.None, 0, 80, 60, 120));
        AuthoringChecks.Verify(Session.Shot!.Position[2] < final.Position[2], "Avançar a câmera");
        History(false);
        History(false);
        AuthoringChecks.Verify(!Session.Modified, "Desfazer o enquadramento de câmera");
        StopPose();
        int changes = 0;
        for (int i = 0; i < a.Width; i += 4)
            for (int j = 0; j < a.Height; j += 4)
                if (a.GetPixel(i, j) != b.GetPixel(i, j)) ++changes;
        AuthoringChecks.Verify(changes > 30 && renderError == null, "A prévia de direção não mudou de pose.");
        board.Magnify(2);
        board.Fit();
        Seek(4.25);
        insert.PerformClick();
        AuthoringChecks.Verify(Session.Camera!.Shots.Length == 4, "Capturar nova tomada");
        apply.PerformClick();
        AuthoringChecks.Verify(Applied != null && DirectorSequence.Read(Applied).Camera!.Shots.Length == 4, "Aplicar nova tomada");
    }
}
