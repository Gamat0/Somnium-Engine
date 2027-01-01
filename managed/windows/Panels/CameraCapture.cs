// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    bool CameraBranchActive(JsonObject obj)
    {
        for (int i = 0; i <= 64; i++)
        {
            if (!obj.B("active", true)) return false;
            if (obj.S("parent") == "") return true;
            if (scene.Item("entities", obj.S("parent")) is not { } parent) return false;
            obj = parent;
        }
        return false;
    }

    Bitmap RenderCameraStill(JsonObject obj)
    {
        if (!CanEdit || obj.Root != project || !CameraStackEdit.Base(obj) || !CameraBranchActive(obj) ||
            !obj["camera"].B("enabled", true))
            throw new InvalidOperationException("Ative a câmera Base e seus pais para salvar a imagem.");

        // A prévia reduzida do editor ignora a pilha. Renderizar a cópia como cena de jogo
        // inclui sobreposições e efeitos e preserva a câmera principal e a vista em edição.
        var source = scene.DeepClone().AsObject();
        source["camera"] = obj.S("id");
        int width = (int)project.N("width", 1280), height = (int)project.N("height", 720);
        using var surface = new DirectView { Size = new Size(width, height), Visible = false };
        using var renderer = new SceneRenderer(surface.Handle, width, height, Path.Combine(Root, "Shaders"), warp);
        renderer.Render(project, source, clock.Elapsed.TotalSeconds);
        return renderer.Capture();
    }

    void SaveCameraStill(JsonObject obj)
    {
        if (!obj["camera"].B("enabled", true) || !CameraBranchActive(obj))
        {
            Log("Ative a câmera Base e seus pais para salvar a imagem.", true); return;
        }
        using var dialog = new SaveFileDialog
        {
            Title = "Salvar imagem da câmera", Filter = "Imagem PNG|*.png", DefaultExt = "png",
            FileName = SafeName(obj.S("name")) + ".png", OverwritePrompt = true
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        using var image = RenderCameraStill(obj);
        image.Save(dialog.FileName, ImageFormat.Png);
        Log($"Imagem da câmera salva em {dialog.FileName} · {image.Width} × {image.Height}");
    }
}
