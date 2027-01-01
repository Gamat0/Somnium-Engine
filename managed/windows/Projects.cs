// SPDX-License-Identifier: MIT
using System.Security.Cryptography;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    string? filename;
    DateTime written;
    byte[]? portableDigest;
    string saved = "";
    // Um gesto de seleção guarda só os IDs. Desfazê-lo não recarrega a cena nem altera a revisão.
    sealed record EditSnapshot(string? Json, string Scene, string[] Members, string Primary, string Anchor);
    const int SelectionUndoLimit = 64;
    readonly List<EditSnapshot> undo = [], redo = [];
    EditSnapshot CaptureEdit(bool selectionOnly = false) =>
        new(selectionOnly ? null : project.ToJsonString(), scene.S("id"), SelectedIds.ToArray(), selected, selectionAnchor);
    string selected = "";
    JsonObject? ActiveEntity => scene.Item("entities", selected);
    string ProjectDirectory => Path.Combine(Documents, "Projetos");
    internal static string SafeName(string title)
    {
        string safe = string.Join("_", title.Split(Path.GetInvalidFileNameChars())).Trim().TrimEnd('.');
        return safe == "" ? "Projeto" : safe;
    }
    public void ShowDirectory()
    {
        Directory.CreateDirectory(ProjectDirectory);
        Process.Start(new ProcessStartInfo(ProjectDirectory) { UseShellExecute = true });
    }
    public void Guide() => GuideChapter(null);
    void GuideChapter(string? file)
    {
        try
        {
            using var window = new GuideWindow();
            if (file != null) window.OpenFile(file);
            window.ShowDialog(this);
        }
        catch (Exception e) { Failure(e); }
    }
    void LoadProject(JsonObject data, string? path = null)
    {
        codeWorkspace = null;
        if (path == null) { projectInstance?.Dispose(); projectInstance = null; }
        ForgetRecovery(); recentSearch.Clear(); maximizedDock = null;
        foldedEvents.Clear(); selectedListeners.Clear(); eventDrops.Clear(); hotEventDrop = null; movingListener = null;
        project = data; filename = path; portableDigest = null; sourceFolder = null; outsideChange = null; editLayers = 65535;
        saved = path == null ? "" : project.ToJsonString();
        undo.Clear(); redo.Clear(); ResetSelection(); ResetBrowser(); ResetViewport(); ResetLessons(); DisposePreview(); DisposeSecondView(); ResetPlayTools(); hud.Reset();
        SelectScene(project.S("start"), opening: true);
        InitDevice();
        SetMode(false);
        InitialLayout();
        DrawFrame();
        LogSceneSize(project.S("name"));
    }
    void LogSceneSize(string name)
    {
        int count = scene.A("entities").Count;
        Log($"Ao abrir {name}   ·   {scene.S("mode")}   ·   {count} {(count == 1 ? "objeto" : "objetos")}");
    }
    void SelectScene(string id, string? selection = null, bool opening = false, EditSnapshot? edit = null)
    {
        bool changed = scene.S("id") != id && !opening;
        if (changed)
        {
            ReleaseCamera();
            inspectLocked = false; materialId = ""; selectedAsset = ""; hiddenObjects.Clear(); folded.Clear(); hiddenDirty = true;
            details.Offset = left.Offset = 0; search.Clear(); treeExpanded = true;
            drawLimit = -1; hud.Reset();
        }
        scene = project.Item("scenes", id) ?? project.Objects("scenes").First();
        // A primeira atualização do Inspetor já deve encontrar a seleção inteira, inclusive se vazia.
        if (edit != null) RestoreSelection(edit.Members, edit.Primary, edit.Anchor);
        else SetSelectionOnly(selection ?? (scene["editorView"] != null ? "" :
            scene.Objects("entities").FirstOrDefault(e => e.S("tag") == "player").S("id")));
        CancelFlight();
        SelectViewportScene(changed || opening);
        ResetSceneBookmarks();
        RefreshEditor();
        if (changed) LogSceneSize(scene.S("name"));
    }
    bool MayLeave()
    {
        if (!space.Visible || player || Automated) return true;
        if (busy) return false;
        if (activeField?.Focused == true) view.Focus();
        if (project.ToJsonString() == saved) return true;
        var result = MessageBox.Show(this, "Salvar as alterações em " + project.S("name") + "?", "Somnium",
            MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        return result == DialogResult.No || (result == DialogResult.Yes && Save());
    }
    bool Save(bool choose = false)
    {
        if (activeField?.Focused == true) view.Focus();
        try
        {
            string? path = filename;
            if (path == null || choose)
            {
                Directory.CreateDirectory(ProjectDirectory);
                using var dlg = new SaveFileDialog
                {
                    Filter = "Projeto Somnium|*.somnium",
                    InitialDirectory = ProjectDirectory,
                    FileName = SafeName(project.S("name")) + ".somnium",
                    DefaultExt = "somnium",
                    OverwritePrompt = true
                };
                if (dlg.ShowDialog(this) != DialogResult.OK) return false;
                path = dlg.FileName;
            }
            SaveTo(path);
            return true;
        }
        catch (Exception e) { Failure(e); return false; }
    }
    void SaveTo(string path)
    {
        path = Path.GetFullPath(path);
        if (ProjectTree.Matches(path))
        {
            if (sourceFolder == null || !path.Equals(sourceFolder.Manifest, StringComparison.OrdinalIgnoreCase))
                throw new IOException("Use Salvar em pasta para criar a estrutura de arquivos.");
            SaveTree(sourceFolder); return;
        }
        WriteProject(path, () => SavePortable(path));
    }
    static JsonObject ReadPortable(string path, out byte[] digest)
    {
        // O leitor mantém a mesma versão do arquivo até concluir a leitura e a assinatura.
        using var stream = File.OpenRead(path);
        var data = Read(path);
        digest = SHA256.HashData(stream);
        return data;
    }
    void SavePortable(string path)
    {
        if (path.StartsWith(Library(""), StringComparison.OrdinalIgnoreCase))
            throw new IOException("Salve fora da pasta de modelos do editor.");
        var stamp = File.GetLastWriteTimeUtc(path);
        void VerifyStamp(DateTime expected)
        {
            if (File.GetLastWriteTimeUtc(path) != expected)
                throw new IOException("O arquivo foi alterado externamente. Use Salvar como para preservar as duas versões.");
        }
        bool sameFile = string.Equals(filename, path, StringComparison.OrdinalIgnoreCase);
        if (sameFile) VerifyStamp(written);
        var copyToSave = project.DeepClone().AsObject();
        copyToSave["updated"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        string data = copyToSave.ToJsonString();
        if (System.Text.Encoding.UTF8.GetByteCount(data) > 96L * 1024 * 1024)
            throw new IOException("O projeto excede 96 MiB. Reduza os recursos antes de salvar.");
        var tmp = path + "." + Id() + ".tmp";
        byte[] nextDigest;
        try
        {
            File.WriteAllText(tmp, data);
            using (var staged = File.OpenRead(tmp)) nextDigest = SHA256.HashData(staged);
            VerifyStamp(stamp);
            if (File.Exists(path))
            {
                // Uma sincronização externa pode trocar os bytes sem mudar tamanho nem data.
                using (var current = File.OpenRead(path))
                {
                    if (sameFile && portableDigest != null &&
                        (current.Length > 96L * 1024 * 1024 || !portableDigest.AsSpan().SequenceEqual(SHA256.HashData(current))))
                        throw new IOException("O conteúdo do projeto mudou fora do editor. Use Salvar como para preservar as duas versões.");
                    var folder = Directory.CreateDirectory(Path.Combine(Documents, "Backups"));
                    var copy = Path.Combine(folder.FullName, $"{Path.GetFileNameWithoutExtension(path)}-{DateTime.Now:yyyyMMdd-HHmmss-fffffff}.somnium");
                    File.Copy(path, copy);
                }
                VerifyStamp(stamp);
                File.Move(tmp, path, true);
            }
            else File.Move(tmp, path);
        }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
        portableDigest = nextDigest;
        sourceFolder = null; outsideChange = null; project["updated"] = copyToSave["updated"]!.DeepClone();
        filename = path; written = File.GetLastWriteTimeUtc(path); saved = data; ForgetRecovery(); UpdateTitle(); Log("Salvo em " + path);
    }
    bool unsavedProject;
    void UpdateTitle()
    {
        // A barra reutiliza a comparação do título. Repintar não serializa a cena.
        unsavedProject = saved != project.ToJsonString();
        Text = project.S("name") + (unsavedProject ? " *" : "") + (sourceFolder == null ? "" : "   ·   " + sourceFolder.DirectoryName) + "   —   Somnium Editor";
        if (!player && !covers) top.Invalidate();
    }
    static void PushHistory(List<EditSnapshot> stack, EditSnapshot entry)
    {
        stack.Add(entry);
        // A navegação frequente não deve expulsar as edições do projeto.
        if (entry.Json == null)
        {
            if (stack.Count > SelectionUndoLimit && stack.Count(s => s.Json == null) > SelectionUndoLimit)
                stack.RemoveAt(stack.FindIndex(s => s.Json == null));
            return;
        }
        int edits = stack.Count(s => s.Json != null);
        long size = stack.Sum(s => (long)(s.Json?.Length ?? 0));
        while (edits > 1 && (edits > 24 || size > 96L * 1024 * 1024))
        {
            int oldest = stack.FindIndex(s => s.Json != null);
            size -= stack[oldest].Json!.Length;
            stack.RemoveRange(0, oldest + 1);
            edits--;
        }
    }
    void RememberSelection(EditSnapshot before)
    {
        if (!CanEdit || before.Primary == selected && before.Anchor == selectionAnchor &&
            before.Members.SequenceEqual(SelectedIds)) return;
        PushHistory(undo, before);
        top.Invalidate();
    }
    void Remember()
    {
        revision++;
        PushHistory(undo, CaptureEdit());
        redo.Clear();
    }
    void History(bool forward)
    {
        var from = forward ? redo : undo; var to = forward ? undo : redo;
        if (game != null || busy || from.Count == 0) return;
        var snapshot = from[^1];
        PushHistory(to, CaptureEdit(selectionOnly: snapshot.Json == null));
        from.RemoveAt(from.Count - 1);
        if (snapshot.Json == null)
        {
            if (snapshot.Scene != scene.S("id")) SelectScene(snapshot.Scene, edit: snapshot);
            else
            {
                RestoreSelection(snapshot.Members, snapshot.Primary, snapshot.Anchor);
                FinishSelecting();
            }
            top.Invalidate();
            return;
        }
        revision++;
        project = JsonNode.Parse(snapshot.Json)!.AsObject();
        var currentView = snapshot.Scene == scene.S("id") ? lens : null;
        gpu?.ClearResources(); DisposeBrowser(); previewKey = ""; secondGpu?.ClearResources();
        SelectScene(snapshot.Scene, edit: snapshot);
        if (currentView != null) lens = currentView;
    }
    void Change(Action mutation)
    {
        if (busy || game != null) return;
        Remember(); mutation(); RefreshEditor();
    }
    async Task PublishGame(string folder, JsonObject? source = null)
    {
        folder = Path.GetFullPath(folder);
        if (Directory.Exists(folder) || folder.StartsWith(Root, StringComparison.OrdinalIgnoreCase))
            throw new IOException("Escolha uma pasta nova, fora da instalação da Somnium.");
        var payload = (source ?? project).DeepClone().AsObject();
        using var worker = new NativeSession();
        payload = await worker.ValidateAsync(payload);
        var compiled = await worker.CompileAsync(payload);
        compiled.Remove("types"); compiled.Remove("diagnostics"); compiled.Remove("nativeMethods");
        var individualInput = UsesSeats(payload);
        foreach (var script in payload.Objects("scripts")) script["code"] = "";
        TrimBuild(payload);
        var data = new JsonObject { ["project"] = payload, ["scripts"] = compiled, ["individualInput"] = individualInput }.ToJsonString();
        await Task.Run(() =>
        {
            var stage = folder + "." + Id() + ".tmp";
            Directory.CreateDirectory(stage);
            try
            {
                foreach (var item in Read(Path.Combine(Root, "Files.json")).A("player"))
                {
                    string relative = item!.ToString();
                    if (Path.IsPathRooted(relative) || relative.Contains(".."))
                        throw new InvalidDataException("Manifesto de exportação inválido.");
                    string file = Path.Combine(Root, relative);
                    var dest = Path.Combine(stage, relative == "Somnium.exe" ? "Jogar.exe" : relative);
                    Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                    File.Copy(file, dest);
                }
                File.WriteAllText(Path.Combine(stage, "Jogo.json"), data);
                Directory.Move(stage, folder);
            }
            catch { if (Directory.Exists(stage)) Directory.Delete(stage, true); throw; }
        });
    }
}
