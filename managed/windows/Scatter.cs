// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    void OpenScatter()
    {
        if (busy || game != null || player || covers) return;
        busy = true;
        try
        {
            var document = new ScatterDocument(project, scene, Catalog, selected, gpu?.Hidden, gpu?.LayerMaskOverride ?? 65535);
            using var editor = new ScatterEditor(project, document, warp, name => ApplyScatter(document, name));
            editor.ShowDialog(this);
        }
        catch (Exception ex) when (ex is InvalidDataException or InvalidOperationException or ArgumentException or
            OverflowException or FormatException or JsonException)
        {
            MessageBox.Show(this, ex.Message, "Pincel de objetos   •   Somnium", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        finally { busy = false; }
    }

    async Task ApplyScatter(ScatterDocument document, string name)
    {
        var original = project;
        await UpdateAssets(() => document.Build(original, name));
        if (IsDisposed) return;
        if (ReferenceEquals(original, project)) throw new InvalidOperationException("O projeto foi alterado durante a pintura.");
        PickEntity(document.GroupId);
    }
}
