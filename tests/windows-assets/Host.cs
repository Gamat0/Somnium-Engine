// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

// O hospedeiro liga as operações reais de importação e validação ao projeto de
// teste e registra as trocas de pasta, eventos de histórico e a seleção.
internal sealed partial class Studio : Form
{
    // Os formatos de cena têm um conjunto de testes próprio em Verification.Transfer.
    void ImportTextFiles(string[] paths) => throw new InvalidOperationException("Rota de importação de cenas inesperada.");
    public int ExitCode => 0;
    bool busy = false, warp, player = false, covers = false;
    object? game = null;
    JsonObject project = new(), scene = new();
    JsonObject? lens;
    SceneRenderer? gpu = null;
    string selected = "", selectedAsset = "";
    public Studio(string[] args) => warp = args.Contains("--warp");
    void Log(string message, bool error = false) => Console.WriteLine(message);
    Task? current;
    int saved;
    string folder = "";
    void Run(string message, Func<Task> task) => current = task();
    void WaitForImport()
    {
        if (current == null) throw new InvalidOperationException("A importação não começou.");
        while (!current.IsCompleted) { Application.DoEvents(); Thread.Sleep(1); }
        current.GetAwaiter().GetResult();
        current = null;
    }
    void SelectScene(string sceneId, string item = "") { scene = project.Item("scenes", sceneId)!; selected = item; }
    void ShowFolder(string id) => folder = id;
    void DisposeBrowser() { }
    void Remember() => saved++;

    [STAThread]
    static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        using var win = new Studio(args);
        try { win.Tests(); return 0; }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}
