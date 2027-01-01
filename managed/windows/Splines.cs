// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    void OpenSplines()
    {
        if (busy || game != null || player || covers) return;
        bool focus = false;
        busy = true;
        try
        {
            var source = SplineSource.Read(project, ActiveEntity, selectedAsset);
            using var editor = new SplineEditor(source, project, scene, selected, warp, Save);
            if (editor.ShowDialog(this) == DialogResult.OK)
                focus = editor.Saved == SplineOutput.Scene;
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or InvalidOperationException
            or FormatException or OverflowException or JsonException)
        {
            MessageBox.Show(this, ex.Message, "Curvas   •   Somnium", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally { busy = false; }
        if (focus && !IsDisposed) FocusSelection();

        async Task Save(SplineSave request)
        {
            await UpdateAssets(() => request.Build(project, Catalog));
            if (IsDisposed) return;
            if (request.Target is SplineOutput.Scene or SplineOutput.Scatter) PickEntity(request.ObjectId);
            if (request.Target == SplineOutput.Animate) PickEntity(request.Placement.EntityId);
        }
    }
}
