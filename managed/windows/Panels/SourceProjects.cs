// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    ProjectTree? sourceFolder;
    string? outsideChange;
    internal static bool IsProjectPath(string path) => path.EndsWith(".somnium", StringComparison.OrdinalIgnoreCase)
        || ProjectTree.Matches(path) || (Directory.Exists(path) && File.Exists(Path.Combine(path, ProjectTree.Entry)));

    void InspectSourceFolder()
    {
        if (!CanEdit || sourceFolder == null || !space.Visible || Automated) return;
        try
        {
            var file = sourceFolder.ChangedFile();
            if (file != null && file != outsideChange) Log("Alteração externa em " + file + ". Use Arquivo > Recarregar pasta.");
            outsideChange = file;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException) { Log(e.Message, true); }
    }
    void OpenCurrentDirectory()
    {
        var dir = sourceFolder?.DirectoryName ?? (filename == null ? ProjectDirectory : Path.GetDirectoryName(filename)!);
        if (Directory.Exists(dir)) Process.Start(new ProcessStartInfo(dir) { UseShellExecute = true });
        else ShowDirectory();
    }
    void ExportTree()
    {
        if (!CanEdit) return;
        if (activeField?.Focused == true) view.Focus();
        try
        {
            Directory.CreateDirectory(ProjectDirectory);
            using var dlg = new FolderBrowserDialog
            {
                Description = "Escolha a pasta onde a Somnium criará uma subpasta para o projeto.",
                UseDescriptionForTitle = true,
                InitialDirectory = ProjectDirectory
            };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            string basePath = Path.Combine(dlg.SelectedPath, SafeName(project.S("name")));
            string path = basePath;
            for (int i = 2; Directory.Exists(path) || File.Exists(path); i++) path = basePath + " " + i;
            SaveTree(new ProjectTree(path));
        }
        catch (Exception ex) { Failure(ex); }
    }
    void SaveTree(ProjectTree tree) => WriteProject(tree.Manifest, () => WriteTree(tree));
    void WriteTree(ProjectTree tree)
    {
        if (tree.Manifest.StartsWith(Library(""), StringComparison.OrdinalIgnoreCase))
            throw new IOException("Escolha uma pasta fora da biblioteca de modelos.");
        bool resave = ReferenceEquals(sourceFolder, tree);
        var next = project.DeepClone().AsObject();
        next["updated"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        string snapshot = next.ToJsonString();
        tree.Save(next, () =>
        {
            if (!resave || saved == "") return;
            var folder = Directory.CreateDirectory(Path.Combine(Documents, "Backups"));
            var name = $"{SafeName(project.S("name"))}-{DateTime.Now:yyyyMMdd-HHmmss-fffffff}.somnium";
            File.WriteAllText(Path.Combine(folder.FullName, name), saved);
        });
        project["updated"] = next["updated"]!.DeepClone();
        sourceFolder = tree; outsideChange = null; filename = tree.Manifest;
        written = File.GetLastWriteTimeUtc(filename); saved = snapshot;
        ForgetRecovery(); UpdateTitle();
        Log($"Projeto salvo em {tree.DirectoryName}   ·   {tree.Count} arquivos");
    }
    void ReloadFolder()
    {
        if (!CanEdit) return;
        if (sourceFolder == null) { Log("Abra um projeto em pasta ou use Arquivo > Salvar em pasta."); return; }
        if (activeField?.Focused == true) view.Focus();
        if (project.ToJsonString() != saved && MessageBox.Show(this,
            "Substituir as alterações locais pela versão da pasta? Você poderá desfazer com Ctrl+Z.",
            "Recarregar pasta", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        Run("Verificando a pasta…", ReloadFolderAsync);
    }
    async Task ReloadFolderAsync()
    {
        if (sourceFolder == null) return;
        var tree = new ProjectTree(sourceFolder.DirectoryName);
        using var service = new NativeSession();
        var data = await service.ValidateAsync(tree.ReadProject());
        if (IsDisposed) return;
        if (data.S("id") != project.S("id")) throw new InvalidDataException("O identificador mudou. Abra a pasta como outro projeto.");
        string oldScene = scene.S("id"), oldObject = selected;
        string nextScene = data.Item("scenes", oldScene) != null ? oldScene : data.S("start");
        Remember();
        sourceFolder = tree; outsideChange = null; written = File.GetLastWriteTimeUtc(tree.Manifest);
        project = data; saved = data.ToJsonString();
        ForgetRecovery(); ResetSelection(); DisposeBrowser(); ResetBrowser(); DisposePreview(); ReleaseCamera(); ResetPlayTools();
        gpu?.ClearResources(); secondGpu?.ClearResources();
        SelectScene(nextScene, data.Item("scenes", nextScene)?.Item("entities", oldObject) != null ? oldObject : null);
        UpdateTitle(); DrawFrame();
        Log($"Pasta recarregada   ·   {tree.Count} arquivos   ·   Ctrl+Z restaura o estado anterior");
    }
}
