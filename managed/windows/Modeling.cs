// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    void OpenModeling()
    {
        if (busy || game != null || player || covers) return;
        try
        {
            var source = ModelingSource.Read(project, ActiveEntity, selectedAsset);
            using var editor = new ModelingEditor(source, scene.S("id"), ActiveEntity, warp, Save);
            if (editor.ShowDialog(this) == DialogResult.OK && editor.SavedTarget == ModelingTarget.Create) FocusSelection();
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or InvalidOperationException
            or FormatException or OverflowException or JsonException)
        {
            MessageBox.Show(this, ex.Message, "Modelagem   •   Somnium", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        async Task Save(ModelingSave save)
        {
            busy = true;
            try
            {
                await UpdateAssets(() => save.Build(project, Catalog));
                if (!IsDisposed && save.Target is ModelingTarget.Create or ModelingTarget.Assign)
                    PickEntity(save.ObjectId);
            }
            finally { busy = false; }
        }
    }
}
