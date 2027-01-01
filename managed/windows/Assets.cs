// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    void ImportFile()
    {
        if (busy || game != null || player || covers) return;
        using var dialog = new OpenFileDialog
        {
            Title = "Importar recursos",
            Filter = AssetPayload.Filter().Replace("Todos os recursos|", "Recursos e pacotes|*.unitypackage;", StringComparison.Ordinal)
                + "|Pacote da Unity|*.unitypackage",
            Multiselect = true,
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) == DialogResult.OK) ImportFiles(dialog.FileNames);
    }

    void ImportFiles(string[] paths)
    {
        if (busy || game != null || player || covers || paths.Length == 0) return;
        if (paths.Any(path => Path.GetExtension(path).ToLowerInvariant() is ".unity" or ".prefab" or ".mat" or
            ".physicmaterial" or ".physicsmaterial" or ".physicsmaterial2d" or ".unitypackage"))
        {
            ImportTextFiles(paths); return;
        }
        Run("Importando recursos…", () => UpdateAssets(() => AssetsLibrary.Import(project, paths)));
    }

    void ManageAsset(string id)
    {
        if (busy || game != null || player || covers) return;
        var file = AssetsLibrary.Find(project, id);
        if (file == null) { Log("O recurso não está mais no projeto.", true); return; }
        using var editor = new AssetsEditor(project, file, warp);
        var result = editor.ShowDialog(this);
        if (editor.Jump is { } link) { SelectScene(link.SceneId, link.EntityId); return; }
        if (result != DialogResult.OK) return;
        string name = editor.NewName;
        var replacement = editor.Replacement;
        bool remove = editor.Remove;
        Run("Verificando recurso…", () => UpdateAssets(() => AssetsLibrary.Revise(project, id, name, replacement, remove)));
    }

    async Task UpdateAssets(Func<AssetChange> prepare)
    {
        var source = project;
        var plan = await Task.Run(prepare);
        if (IsDisposed || !ReferenceEquals(source, project)) return;
        if (plan.Changed)
        {
            using var service = new NativeSession();
            var valid = await service.ValidateAsync(plan.Draft);
            if (IsDisposed || !ReferenceEquals(source, project)) return;
            string sceneId = scene.S("id");
            var camera = lens;
            Remember();
            project = valid;
            gpu?.ClearResources();
            DisposeBrowser();
            SelectScene(sceneId, selected);
            lens = camera;
        }
        ShowFolder(plan.Folder);
        selectedAsset = plan.Selected;
        Log(plan.Message);
    }
}
