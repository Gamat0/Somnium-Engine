// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

// A prévia chama HudLayer.Component sem iniciar a simulação.
internal sealed class NativeSession
{
    public bool Replica => false;
    public JsonObject State { get; } = new();
    public JsonArray Hud { get; } = [];
}

// O teste liga o renderer, a UI e as ferramentas reais a uma janela fora da tela.
// O pequeno hospedeiro substitui apenas o histórico, a seleção e o loop do editor.
internal sealed partial class Studio : Form
{
    public Studio(string[]? args = null) { }
    public int ExitCode => 0;
    protected override bool ShowWithoutActivation => true;
    new static Keys ModifierKeys { get; set; }
    bool busy = false, player = false, covers = false, needsFrame = true;
    object? game = null;
    object? gameCursor => null;
    bool previewGame = false, warp;
    bool ViewingGame => previewGame || player || covers;
    readonly Panel space = new() { Dock = DockStyle.Fill };
    readonly DockSurface tools = new();
    readonly DirectView view = new();
    JsonObject project = new(), scene = new();
    readonly JsonObject Catalog = Read(Library("catalog.json"));
    JsonObject? lens;
    string selected = "";
    SceneRenderer? gpu;
    JsonObject? ActiveEntity => scene.Item("entities", selected);
    HashSet<string> selection = [];
    IReadOnlyCollection<string> SelectedIds => selection;
    int commits = 0;
    int revision=>commits;
    readonly Stopwatch clock=Stopwatch.StartNew();
    void Inspect()=>RefreshEditor();
    void ViewTab(bool gameView){previewGame=gameView;RefreshEditor();}
    void Log(string message,bool error=false){
        if(error)throw new InvalidOperationException(message);
        Console.WriteLine(message);
    }
    void PickManyFromViewport(IEnumerable<string> ids, bool add)
    {
        if (!add) selection.Clear();
        foreach (string id in ids) { selection.Add(id); selected = id; }
        if (selection.Count == 0) selected = "";
        needsFrame = true;
    }
    void PickFromViewport(string id, bool toggle)
    {
        if (toggle && selection.Remove(id)) selected = selection.LastOrDefault() ?? "";
        else PickManyFromViewport(id == "" ? [] : [id], toggle);
        needsFrame = true;
    }
    void SetSelectionOnly(string id) => PickFromViewport(id, false);
    void RefreshEditor() => needsFrame = true;
    void Change(Action a) { Remember(); a(); RefreshEditor(); }
    void Remember() => commits++;
    void DrawFrame()
    {
        if (gpu == null) throw new Exception();
        if (gpu.Width != view.Width || gpu.Height != view.Height) gpu.Resize(view.Width, view.Height);
        gpu.PrepareView(project, scene, lens, following == null ? null : FollowSelectionFrame);
        gpu.SelectedId = selected;
        gpu.Render(project, scene, 0, ViewportOverlay(), lens);
        needsFrame = false;
    }
    static string library => Path.Combine(AppContext.BaseDirectory, "Library");
    void LoadModel(string key)
    {
        project = Read(Path.Combine(library, key + ".somnium"));
        scene = project.Objects("scenes").First();
        selected = ""; selection.Clear();
        ResetViewport(); SelectViewportScene(true);
        gpu?.ClearResources();
        DrawFrame();
    }

    void SaveShot(string name)
    {
        DrawFrame();
        using var shot = gpu!.Capture();
        shot.Save(name + ".png", ImageFormat.Png);
    }

    [STAThread]
    static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        using var win = new Studio();
        win.FormBorderStyle = FormBorderStyle.None;
        win.StartPosition = FormStartPosition.Manual;
        win.Location = new(-16000, -16000);
        win.ShowInTaskbar = false;
        win.ClientSize = new(788, 573);
        win.Controls.Add(win.space); win.space.Controls.Add(win.view);
        win.view.Bounds = win.space.ClientRectangle;
        win.Show();
        win.warp = args.Contains("--warp");
        win.gpu = new SceneRenderer(win.view.Handle, win.view.Width, win.view.Height, Path.Combine(Root, "Shaders"), win.warp);
        try
        {
            if (!args.Contains("--landscape-only") && !args.Contains("--canvas-only"))
            {
                win.SpriteLightChecks();
                win.CullingChecks();
                win.LoadModel("prism"); win.SaveShot("prism");
                win.Tests();
            }
            if (!args.Contains("--canvas-only")) win.LandscapeChecks();
            if (!args.Contains("--landscape-only")) win.CheckCanvas();
            Console.WriteLine($"{win.assertions} verificações totais");
            Console.WriteLine("OK   " + win.gpu.Adapter);
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
        finally { win.DisposeViewport();win.ReleaseCamera();win.cameraWindow.Dispose(); win.tools.Dispose(); win.gpu.Dispose(); win.Close(); }
    }
}
