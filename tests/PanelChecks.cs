// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio : Form
{
    JsonObject project = new(), scene = new();
    string selected = "";
    string selectedAsset => "";
    bool CanEdit => true;
    JsonObject? ActiveEntity => scene.Item("entities", selected);
    public Studio(string[] args) { }
    public int ExitCode => 0;
    void Fit() { }
    void Remember() { }
    void SelectScene(string id, string selection) => scene = project.Item("scenes", id)!;
    void RefreshEditor() { }
    void ShowFolder(string id) { }
    void Change(Action change) => change();
    void Log(string message, bool error = false) { if (error) throw new InvalidDataException(message); }
}

internal static class PanelChecks
{
    public static void Check(bool valid, string why)
    {
        if (!valid) throw new InvalidDataException(why);
    }

    public static void Reject(Action operation)
    {
        try { operation(); }
        catch (InvalidDataException) { return; }
        throw new InvalidDataException("Entrada indevida aceita pela janela.");
    }

    public static void Prepare(Form panel)
    {
        panel.TopLevel = false;
        panel.FormBorderStyle = FormBorderStyle.None;
        panel.Visible = true;
        panel.CreateControl();
    }

    public static T Child<T>(Control panel, string name) where T : Control =>
        panel.Controls.Find(name, true).OfType<T>().Single();

    public static void Draw(Form panel, string key)
    {
        using var bitmap = new Bitmap(panel.Width, panel.Height);
        panel.DrawToBitmap(bitmap, new Rectangle(Point.Empty, panel.Size));
        Check(bitmap.GetPixel(10, 10) != bitmap.GetPixel(350, 10) ||
            bitmap.GetPixel(10, 10) != bitmap.GetPixel(350, panel.Height / 2), "Falha na composição de " + key);
        if (Environment.GetEnvironmentVariable("SOMNIUM_PANEL_PREVIEW") == "1")
            bitmap.Save(Path.GetFullPath("../panel-" + key + ".png"));
    }
}
