// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class DirectorEditor
{
    bool poseMode;
    Point startOfGesture;
    MouseButtons gesture;
    DirectorShot? poseDraft;
    string posedId = "";

    // A tomada fica temporariamente separada dos clipes. Assim, durante o
    // arraste, o renderer recebe só uma câmera substituta e o histórico ganha
    // uma única entrada ao soltar o botão.
    static JsonObject DraftLens(JsonObject camera, DirectorShot shot) => new()
    {
        ["position"] = JsonSerializer.SerializeToNode(shot.Position),
        ["rotation"] = JsonSerializer.SerializeToNode(shot.Rotation),
        ["camera"] = camera["camera"]!.DeepClone()
    };
    void UpdatePose()
    {
        var shot = Session.Shot;
        pose.Enabled = renderer != null && shot != null && Session.Camera is { Enabled: true } camera &&
            Session.IsDirected(camera.Target);
        if (poseMode && (!pose.Enabled || posedId != shot?.Id || Session.Cursor != shot.Time))
            StopPose();
    }
    void TogglePose()
    {
        if (poseMode) { StopPose(); return; }
        if (!pose.Enabled || Session.Shot is not { } shot) return;
        Pause();
        error = null;
        posedId = shot.Id;
        poseMode = true;
        Session.Seek(shot.Time);
        RefreshTime();
        pose.Text = "Concluir pose";
        pose.BackColor = Highlight;
        viewChoice.SelectedIndex = 0;
        viewChoice.Enabled = false;
        view.Cursor = Cursors.SizeAll;
        UpdateStatus();
        view.Focus();
    }
    void StopPose()
    {
        FinishPoseDrag(false);
        poseMode = false;
        posedId = "";
        pose.Text = "Editar pose";
        pose.BackColor = Hex("#505050");
        viewChoice.Enabled = true;
        view.Cursor = Cursors.Default;
        Session.EndEdit();
        UpdateStatus();
    }
    void ViewPress(object? sender, MouseEventArgs e)
    {
        if (renderer == null) return;
        if (!poseMode)
        {
            if (e.Button == MouseButtons.Left && renderer.Pick(e.X, e.Y) is { } picked)
            {
                if (Session.Data.Tracks.FirstOrDefault(t => t.Target == picked) is { } track)
                {
                    Pause();
                    Session.Select(track.Id);
                    Session.SelectAt(Session.Cursor);
                    error = null;
                    RefreshFields(true, false);
                }
                else
                {
                    for (int i = 0; i < candidates.Items.Count; ++i)
                    {
                        if (candidates.Items[i] is not Choice item || item.Id != picked) continue;
                        candidates.SelectedIndex = i;
                        status.Text = $"Use + Faixa para dirigir o objeto “{item.Label}”.";
                        status.ForeColor = Letters;
                        break;
                    }
                }
            }
            board.Focus();
            return;
        }
        if (gesture != MouseButtons.None || e.Button is not (MouseButtons.Left or MouseButtons.Right or MouseButtons.Middle)) return;
        Session.EndEdit();
        gesture = e.Button;
        startOfGesture = e.Location;
        view.Focus();
        view.Capture = true;
    }
    static double Sensitivity => ModifierKeys.HasFlag(Keys.Shift) ? .2 : 1;
    static double Depth(DirectorShot shot) => Math.Clamp(Math.Sqrt(shot.Position.Sum(v => v * v)), 1, 5000);
    static DirectorShot Translate(DirectorShot shot, double dx, double dy, double dz)
    {
        const double toRad = Math.PI / 180;
        var r = shot.Rotation;
        var basis = Quaternion.CreateFromYawPitchRoll((float)(r[1] * toRad), (float)(r[0] * toRad), (float)(r[2] * toRad));
        var move = Vector3.Transform(new Vector3((float)dx, (float)dy, (float)dz), basis);
        var p = shot.Position;
        return shot with { Position = [p[0] + move.X, p[1] + move.Y, p[2] + move.Z] };
    }
    void ViewMotion(object? sender, MouseEventArgs e)
    {
        if (!poseMode || gesture == MouseButtons.None || Session.Shot is not { } original) return;
        double x = (e.X - startOfGesture.X) * Sensitivity;
        double y = (e.Y - startOfGesture.Y) * Sensitivity;
        if (gesture == MouseButtons.Right)
        {
            double[] r = [.. original.Rotation];
            r[0] -= y * .2;
            r[1] -= x * .2;
            poseDraft = original with { Rotation = r };
        }
        else
        {
            var lens = Session.Target?["camera"];
            double height = lens.S("projection") == "orthographic" ? Math.Clamp(lens.N("size", 10), .1, 10000)
                : 2 * Depth(original) * Math.Tan(Math.Clamp(lens.N("fov", 50), 5, 165) * Math.PI / 360);
            double factor = height / Math.Max(1, view.Height);
            poseDraft = Translate(original, -x * factor, y * factor, 0);
        }
        dirty = true;
    }
    void FinishPoseDrag(bool commit)
    {
        if (gesture == MouseButtons.None) return;
        var shot = poseDraft;
        gesture = MouseButtons.None;
        poseDraft = null;
        if (view.Capture) view.Capture = false;
        dirty = true;
        if (commit && shot != null && shot.Id == Session.Shot?.Id)
            Run(() => Session.PutShot(shot));
    }
    void ViewWheel(object? sender, MouseEventArgs e)
    {
        if (!poseMode || gesture != MouseButtons.None || Session.Shot is not { } shot) return;
        var result = Translate(shot, 0, 0, -e.Delta / 120d * Depth(shot) * .08 * Sensitivity);
        Run(() => Session.PutShot(result, "dolly"));
        view.Focus();
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape)
        {
            if (gesture != MouseButtons.None) { FinishPoseDrag(false); return true; }
            if (board.Dragging) { board.CancelDrag(); return true; }
            if (poseMode) { StopPose(); return true; }
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
