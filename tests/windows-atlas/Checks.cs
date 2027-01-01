// SPDX-License-Identifier: MIT
using static Somnium.Windows.AtlasChecks;

namespace Somnium.Windows;

internal sealed partial class Studio : Form
{
    public Studio(string[] args) { }
    public int ExitCode => needsFrame ? 1 : 0;
    bool busy = false, warp = true, needsFrame = false;
    readonly System.Windows.Forms.Timer timer = new();
    NativeSession? game = null;
    JsonObject project = [], scene = [];
    public readonly JsonObject Catalog = [];
    JsonObject? lens = null;
    string selected = "";
    JsonObject? ActiveEntity => scene.Item("entities", selected);
    int revision;
    readonly OrderedSelection selection = new();
    IReadOnlyCollection<string> SelectedIds => selection;
    string selectionAnchor = "", lastPrimary = "", materialId = "";
    bool inspectLocked = false;
    SceneRenderer? gpu = null, secondGpu = null;
    string previewKey = "";
    void DisposeBrowser() { }
    bool CanEdit => !busy && game == null;
    Control top => this;
    void CheckFollowSelection() { }
    void FinishSelecting() => SyncSelection();
    void RefreshEditor() => SyncSelection();
    void SelectScene(string id, EditSnapshot edit)
    {
        scene = project.Item("scenes", id)!;
        RestoreSelection(edit.Members, edit.Primary, edit.Anchor);
        RefreshEditor();
    }
    void Log(string text, bool error = false) { }
    void Failure(Exception error) => throw error;

    public void TestHistory(AtlasPlan plan)
    {
        project = plan.Original; scene = plan.OriginalScene;
        string originalSelection = scene.Objects("entities").First().S("id");
        var members = scene.Objects("entities").Take(2).Select(e => e.S("id")).ToArray();
        RestoreSelection(members, originalSelection, members[^1]);
        string before = project.ToJsonString(), after = plan.Project.ToJsonString();
        ApplyAtlas(plan);
        Check(undo.Count == 1 && redo.Count == 0 && revision == 1 && project.ToJsonString() == after, "Uma entrada de histórico");
        Check(selected == (plan.Target?.S("id") ?? originalSelection) && materialId == "", "Seleção após criar");
        History(false);
        Check(undo.Count == 0 && redo.Count == 1 && previewKey == "" && project.ToJsonString() == before && selected == originalSelection, "Desfazer");
        Check(selection.SequenceEqual(members) && selectionAnchor == members[^1], "Desfazer restaura a ordem do grupo e a âncora");
        History(true);
        Check(undo.Count == 1 && redo.Count == 0 && project.ToJsonString() == after && selected == (plan.Target?.S("id") ?? originalSelection), "Refazer");
        bool refused = false;
        try { ApplyAtlas(plan); } catch (InvalidOperationException) { refused = true; }
        Check(refused && undo.Count == 1, "Rejeitar plano desatualizado");
        if (plan.Target != null)
        {
            var sprite = CaptureEdit(selectionOnly: true);
            int currentRevision = revision;
            SetSelectionOnly(originalSelection);
            RememberSelection(sprite);
            History(false);
            Check(selected == plan.Target.S("id") && revision == currentRevision && project.ToJsonString() == after,
                "Desfazer a seleção mantém o sprite e a folha");
            History(true);
            Check(selected == originalSelection && revision == currentRevision && project.ToJsonString() == after,
                "Refazer a seleção preserva a importação");
        }
    }
}

internal static class AtlasChecks
{
    public static void Check(bool success, string title)
    {
        if (!success) throw new InvalidOperationException(title);
    }
    static void Invalid(Action action, string title)
    {
        try { action(); } catch (InvalidDataException) { return; }
        throw new InvalidOperationException("Faltou recusar " + title);
    }
    static JsonObject Asset(string file) => new()
    {
        ["kind"] = "image",
        ["name"] = Path.GetFileName(file),
        ["id"] = Id(),
        ["data"] = "data:image/png;base64," + Convert.ToBase64String(File.ReadAllBytes(file))
    };
    static void TestPixels(JsonObject project, JsonObject scene, JsonObject catalog)
    {
        using var src = new Bitmap(3, 2, PixelFormat.Format32bppArgb);
        int[] samples = [0x001f81ed, 0x01010fff, 0x1190ff33, 0x7f0d9eea, unchecked((int)0xfe2211c8), unchecked((int)0xffabcdef)];
        for (int i = 0; i < samples.Length; i++) src.SetPixel(i % 3, i / 3, Color.FromArgb(samples[i]));
        src.Save("Quadro 10.png", ImageFormat.Png);
        using var mini = new Bitmap(1, 1, PixelFormat.Format32bppArgb);
        mini.SetPixel(0, 0, Color.Orange);
        mini.Save("Quadro 2.png", ImageFormat.Png);
        var raw = File.ReadAllBytes("Quadro 10.png");
        using var doc = new AtlasDocument();
        Invalid(() => new AtlasGrid(doc.Frames, new()), "lista vazia");
        File.WriteAllText("Falso.png", "texto");
        Invalid(() => doc.AddFiles(["Quadro 2.png", "Falso.png"]), "lote contendo arquivo inválido");
        Check(doc.Frames.Count == 0 && !doc.CanUndo, "Lote cancelado não altera a lista");
        doc.AddFiles(["Quadro 10.png"]);
        doc.AddTextures([Asset("Quadro 2.png")]);
        Check(doc.Frames.Count == 2 && doc.Frames[1].PathOnDisk == null && doc.Frames[0].PathOnDisk != null, "Origens diferentes");
        doc.Sort(); Check(doc.Frames[0].Name == "Quadro 2.png", "Ordem numérica");
        doc.Reverse(); Check(doc.Frames[0].Name == "Quadro 10.png", "Inversão");
        doc.Move(0); Check(doc.Selected == 0 && doc.Frames[0].Name == "Quadro 2.png", "Reordenar");
        doc.Undo(false); Check(doc.Frames[0].Name == "Quadro 10.png", "Desfazer local");
        doc.Undo(true); Check(doc.Frames[0].Name == "Quadro 2.png", "Refazer local");
        doc.Move(1); doc.Duplicate(); Check(doc.Frames.Count == 3 && doc.Frames[2] == doc.Frames[1], "Duplicar sem copiar pixels");
        doc.Remove(); doc.Undo(false); doc.Clear(); doc.Undo(false);
        Check(doc.Frames.Count == 3, "Recuperar após limpar");
        using var grid = new AtlasGrid(doc.Frames, new(Border: 1, Anchor: AtlasAnchor.Bottom));
        Check(grid.Cell == new Size(5, 4) && grid.Size == new Size(10, 8), "Dimensões automáticas");
        Check(grid.Layout.Columns == 2 && grid.Layout.Rows == 2 && grid.Layout.End == 2, "Grade parcial");
        Check(grid.Destination(1) == new Rectangle(7, 2, 1, 1) && grid.Destination(2) == new Rectangle(2, 6, 1, 1), "Posições na célula");
        grid.Save("Pixels.png", false);
        using var png = TextureDecoder.Decode(File.ReadAllBytes("Pixels.png"));
        for (int y = 0; y < png.Height; y++) for (int x = 0; x < png.Width; x++)
        {
            int expected = grid.Destination(0).Contains(x, y) ? samples[(y - 1) * 3 + x - 1] :
                grid.Destination(1).Contains(x, y) || grid.Destination(2).Contains(x, y) ? Color.Orange.ToArgb() : 0;
            int actual = png.GetPixel(x, y).ToArgb();
            Check(expected == actual, $"RGBA ({x},{y}) esperado {expected:x8}, recebido {actual:x8}");
        }
        Invalid(() => grid.Save("Quadro 10.png", true), "sobrescrever entrada");
        Invalid(() => grid.Save("Pixels.jpg", true), "extensão");
        Check(File.ReadAllBytes("Quadro 10.png").SequenceEqual(raw), "Origem intocada");
        using var scaled = new AtlasGrid(doc.Frames, new(3, 6, 6, Fit: AtlasFit.Contain, Anchor: AtlasAnchor.Top));
        Check(scaled.Destination(0) == new Rectangle(0, 0, 6, 4), "Proporção ao ajustar");
        var rescaled = scaled.Pixels;
        for (int y = 0; y < 4; y++) for (int x = 0; x < 6; x++)
            Check(rescaled.GetPixel(x, y).ToArgb() == samples[y / 2 * 3 + x / 2], "Vizinho mais próximo");
        using var stretched = new AtlasGrid(doc.Frames, new(3, 2, 3, Fit: AtlasFit.Stretch));
        Check(stretched.Destination(0) == new Rectangle(0, 0, 2, 3), "Esticar na célula");
        using var wide = new AtlasGrid(doc.Frames, new(4, 4096, 1024, Fit: AtlasFit.Stretch));
        Check(wide.Pixels.Width == 16384 && wide.Pixels.GetPixel(12287, 1023).ToArgb() == Color.Orange.ToArgb()
            && wide.Pixels.GetPixel(12288, 1023).ToArgb() == 0, "Último pixel e célula vazia na dimensão máxima");
        wide.Playback(33.3, true, true);
        Check(wide.Layout.PingPong && wide.Layout.Fps == 33.3, "Alterar apenas o tempo da folha");
        Invalid(() => new AtlasGrid(Enumerable.Repeat(doc.Frames[0], 513).ToArray(), new(1)), "linhas");
        Invalid(() => new AtlasGrid(doc.Frames, new(Width: 2)), "corte no modo original");
        Invalid(() => new AtlasGrid(doc.Frames, new(Width: 4, Border: 2)), "margem impossível");
        Invalid(() => new AtlasGrid(doc.Frames, new(Columns: 513)), "colunas");
        Invalid(() => new AtlasGrid(doc.Frames, new(3, 7000)), "limite de dimensão");
        Invalid(() => new AtlasGrid(doc.Frames, new(2, 4500, 4500)), "limite de pixels");
        Invalid(() => new AtlasGrid(doc.Frames, new(Fps: 121)), "taxa inválida");
        Invalid(() => AtlasPlan.FileName("../fora"), "nome de arquivo");
        var original = project.ToJsonString();
        var texture = new AtlasPlan(project, scene, catalog, grid, "Cores", false);
        Check(texture.Target == null && JsonNode.DeepEquals(scene, texture.Scene) && texture.Project.A("assets").Count == project.A("assets").Count + 1, "Somente a textura");
        Invalid(() => new AtlasPlan(texture.Project, texture.Scene, catalog, grid, "CORES.png", true), "colisão de nomes");
        using (var shell = new Studio([])) shell.TestHistory(texture);
        var plan = new AtlasPlan(project, scene, catalog, grid, "Movimento.png", true);
        var mesh = plan.Target!["mesh"]!.AsObject();
        Check(mesh.S("asset") == plan.Image.S("id") && mesh.S("shape") == "sprite" && mesh.B("unlit") && mesh.S("color") == "#ffffff", "Componente");
        Check(SpriteLayout.From(mesh) == grid.Layout && AnimationClip.Read(plan.Target!, 6) == 1.25, "Grade e proporção");
        for (int i = 0; i < 15; i++) Check(grid.Layout.Frame(mesh, i / 12d) == i % 3, "Ignorar células vazias");
        Check(original == project.ToJsonString(), "Projeto preservado antes da confirmação");
        using (var shell = new Studio([])) shell.TestHistory(plan);
        Console.WriteLine("OK RGBA8, transparência, grade, alinhamento, escala, limites, componente e histórico do Studio");
    }

    // Desenhos originais deste teste. A inclinação das asas, o voo do corpo e os
    // reflexos mudam a cada quadro. Não há dependência de arquivos externos.
    static string Bird(int frame)
    {
        string file = $"Beija-flor {frame + 1:00}.png";
        using var bird = new Bitmap(96, 96, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bird);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        float phase = 2 * MathF.PI * frame / 12;
        float rise = MathF.Sin(phase);
        float flap = -MathF.Cos(phase);
        void Poly(string color, params PointF[] points) { using var brush = new SolidBrush(Hex(color)); g.FillPolygon(brush, points); }
        void Oval(string color, float x, float y, float w, float h) { using var brush = new SolidBrush(Hex(color)); g.FillEllipse(brush, x, y, w, h); }
        void Spark(float x, float y, float length)
        {
            Poly("#FFEFA8", new(x, y - length), new(x + 1, y - 1), new(x + length, y), new(x + 1, y + 1), new(x, y + length), new(x - 1, y + 1), new(x - length, y), new(x - 1, y - 1));
        }
        Spark(76, 20, 3 + 1.5f * rise); Spark(68, 72, 3 - flap); Spark(16, 16, 2 - rise);
        g.TranslateTransform(1.5f * flap, 2.5f * rise);
        void Wing(float angle, bool front)
        {
            var state = g.Save();
            g.TranslateTransform(front ? 44 : 51, front ? 51 : 48);
            g.RotateTransform(angle);
            Poly("#18204D", new(3, 2), new(-9, 9), new(-22, 5), new(-30, 0), new(-27, -2), new(-38, -7), new(-33, -8), new(-41, -16), new(-20, -11), new(-9, -7));
            Poly(front ? "#6753E6" : "#5148AF", new(1, 1), new(-10, 7), new(-21, 4), new(-28, 0), new(-18, 0), new(-34, -6), new(-23, -6), new(-38, -14), new(-19, -9), new(-8, -5));
            Poly(front ? "#BA99FF" : "#8274DA", new(-38, -14), new(-21, -10), new(-10, -5), new(-3, 1), new(-23, -6));
            Poly(front ? "#4BE3F4" : "#41A6D2", new(-3, 2), new(-23, -5), new(-14, -5), new(-7, -3));
            Poly(front ? "#51BFFF" : "#6292CB", new(-28, 0), new(-10, 1), new(-3, 4), new(-10, 6));
            Poly("#FFF3FC", new(-37, -14), new(-26, -11), new(-30, -10));
            g.Restore(state);
        }
        Wing(28 - flap * 42, false);
        Poly("#16254E", new(39, 52), new(31, 63), new(7, 78), new(30, 74), new(21, 85), new(48, 65), new(52, 55));
        Poly("#7E65FF", new(43, 55), new(32, 64), new(12, 76), new(32, 71));
        Poly("#58DCF4", new(42, 56), new(26, 81), new(44, 65));
        Poly("#17224C", new(25, 65), new(35, 47), new(49, 37), new(57, 26), new(65, 25), new(71, 29), new(73, 35), new(91, 38), new(72, 40), new(65, 48), new(60, 59), new(51, 65), new(39, 68));
        Poly("#06A6A3", new(28, 64), new(37, 48), new(50, 38), new(57, 28), new(65, 27), new(70, 30), new(72, 38), new(60, 50), new(53, 60), new(38, 66));
        Poly("#62F3D4", new(31, 61), new(38, 48), new(52, 38), new(58, 28), new(65, 27), new(70, 31), new(59, 32), new(53, 43));
        Poly("#2183CA", new(28, 64), new(44, 57), new(58, 42), new(63, 46), new(56, 58), new(41, 66));
        Poly("#FFF0CA", new(34, 65), new(50, 59), new(60, 44), new(64, 45), new(59, 57), new(51, 63), new(41, 66));
        Poly("#FF467C", new(54, 51), new(59, 40), new(70, 38), new(64, 47), new(60, 53));
        Poly("#FF9B9F", new(58, 46), new(61, 41), new(69, 40), new(62, 46));
        Poly("#FFB550", new(71, 36), new(90, 38), new(71, 39));
        Oval("#17224A", 60, 32, 7, 7); Oval("#FFFFFF", 62, 33, 2.5f, 2.5f);
        Wing(14 - flap * 47, true);
        bird.Save(file, ImageFormat.Png);
        return file;
    }

    [STAThread]
    public static int Main(string[] args)
    {
        string lib = Path.Combine(args[0], "Library"), runtime = Path.Combine(args[0], "Runtime");
        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        var project = Read(Path.Combine(lib, "flat.somnium"));
        var scene = project.Objects("scenes").First();
        var catalog = Read(Path.Combine(lib, "catalog.json"));
        TestPixels(project, scene, catalog);
        string[] files = Enumerable.Range(0, 12).Select(Bird).ToArray();
        var sources = files.Take(2).Select(Asset).ToArray();
        foreach (var source in sources) project.A("assets").Add(source);
        string original = project.ToJsonString();
        using var editor = new AtlasEditor(project, scene, catalog)
        {
            StartPosition = FormStartPosition.Manual,
            Location = new(-16000, -16000),
        };
        Exception? error = null;
        editor.Shown += (_, _) => editor.BeginInvoke(async () =>
        {
            try
            {
                var plan = await editor.TestWindow(runtime, sources, files.Skip(2).ToArray());
                editor.CheckD3D(plan);
                Check(project.ToJsonString() == original, "O editor só aplicará o resultado ao confirmar");
                Check(SceneData.Decode(plan.Image.S("data")).SequenceEqual(File.ReadAllBytes("AtlasFolha.png")), "PNG idêntico ao recurso");
                File.WriteAllText("Folha.somnium", plan.Project.ToJsonString());
                var reopened = Read("Folha.somnium");
                Check(JsonNode.DeepEquals(reopened, plan.Project), "Gravar e reabrir o projeto");
                using var sim = new NativeSession(runtime) { Muted = true };
                var validated = await sim.ValidateAsync(reopened);
                await sim.StartAsync(validated);
                string id = plan.Target!.S("id");
                var expected = SpriteLayout.From(plan.Target!["mesh"]!.AsObject());
                var visited = new HashSet<int>();
                for (int i = 0; i < 60; i++)
                {
                    await sim.TickAsync(2, new GameInput());
                    var mesh = sim.Scene.Item("entities", id)!["mesh"]!.AsObject();
                    Check(SpriteLayout.From(mesh) == expected && mesh.S("asset") == plan.Image.S("id"), "Configuração no jogo");
                    visited.Add(expected.Frame(mesh, sim.State.N("time")));
                }
                Check(visited.SetEquals(Enumerable.Range(0, 12)), "Percorrer a sequência no runtime");
                Console.WriteLine("OK sessão do editor, PNG, recurso, validação, gravação, leitura e 120 passos no jogo");
                Console.WriteLine(Path.GetFullPath("Atlas.png"));
                Console.WriteLine(Path.GetFullPath("AtlasFolha.png"));
            }
            catch (Exception ex) { error = ex; }
            finally { editor.Close(); }
        });
        Application.Run(editor);
        if (error != null) throw new InvalidOperationException("Teste da janela", error);
        return 0;
    }
}

internal sealed partial class AtlasEditor
{
    public void CheckD3D(AtlasPlan plan)
    {
        CheckD3D(plan,false);
        CheckD3D(plan,true);
    }

    void CheckD3D(AtlasPlan plan,bool software)
    {
        using var viewport = new DirectView { Size = new(256, 256) };
        Controls.Add(viewport);
        using var renderer = new SceneRenderer(viewport.Handle, 256, 256, Path.Combine(Root, "Shaders"), software);
        var cameraTest = plan.Scene.DeepClone().AsObject();
        cameraTest.Objects("entities").First(e => e["camera"] != null)["camera"]!["size"] = 1.2;
        var images = new List<string>();
        for (int i = 0; i <= 12; i++)
        {
            renderer.Render(plan.Project, cameraTest, i / 12.0);
            using var frame = renderer.Capture();
            using var png = new MemoryStream();
            frame.Save(png, ImageFormat.Png);
            images.Add(Convert.ToBase64String(png.ToArray()));
        }
        Check(images.Distinct().Count() == 12 && images[0] == images[12], "Doze poses diferentes e retorno à primeira no D3D12");
        Console.WriteLine("OK 12 quadros e retorno ao primeiro em Direct3D 12 com " + renderer.Adapter);
    }

    public async Task<AtlasPlan> TestWindow(string runtime, JsonObject[] textures, string[] paths)
    {
        Check(grid == null && !accept.Enabled && !export.Enabled && !createSprite.Checked, "Janela começa sem importação");
        Check(columns.Text == "Auto" && width.Text == "Auto" && height.Text == "Auto", "Valores automáticos");
        using (var picker = new AtlasPicker(project))
        {
            picker.CheckFilter(textures);
            Edit(() => document.AddTextures(picker.Selection));
        }
        Edit(() => document.AddFiles(paths));
        Check(document.Frames.Count == 12 && grid != null, "Lote misto");
        Check(grid!.Size == new Size(384, 288), "Folha automática");
        canvas.DragForTest(2, 7);
        Check(document.Selected == 7 && document.Frames[7].Name.EndsWith("03.png"), "Arrastar para reordenar");
        undo.PerformClick();
        name.Text = "Beija-flor";
        columns.Value = 4; width.Value = 96; height.Value = 96;
        width.Value = 90;
        Check(grid == null && !accept.Enabled && !export.Enabled, "Desabilitar saída quando há corte");
        width.Value = 96;
        SelectFrame(4); up.PerformClick(); Check(document.Selected == 3, "Subir");
        undo.PerformClick(); Check(document.Selected == 4, "Desfazer da janela");
        redo.PerformClick(); down.PerformClick(); Check(document.Selected == 4, "Refazer e descer");
        width.Value = 0;
        Check(width.Text == "Auto" && grid != null, "Voltar à dimensão automática");
        width.Value = 96;
        fps.Value = 12; loop.Checked = true; createSprite.Checked = true;
        TogglePlay();
        PreviewTime(6.5 / 12);
        Check(timer.Enabled && frame == 6, "Prévia temporal");
        TogglePlay();
        Check(!timer.Enabled, "Prévia em pausa");
        ping.Checked = true; loop.Checked = false;
        TogglePlay();
        PreviewTime(13.5 / 12); Check(timer.Enabled && frame == 9, "Ida e volta após o último quadro");
        PreviewTime(22.5 / 12); Check(!timer.Enabled && frame == 0, "Encerrar a volta no início");
        ping.Checked = false; loop.Checked = true;
        SelectFrame(5);
        Check(!timer.Enabled && frame == 5, "Selecionar quadro e pausar");
        var normal = Size;
        Size = MinimumSize;
        Check(preview.Height > 80 && accept.Right < footer.Width && accept.Left > cancel.Right && detail.Bottom <= center.Height,
            "Controles essenciais visíveis em janela compacta");
        Size = normal;
        var active = grid ?? throw new InvalidOperationException(hint.Text);
        Check(active.Size == new Size(384, 288) && active.Layout.End == 11, "Dimensões da janela");
        active.Save("AtlasFolha.png", false);
        using var png = TextureDecoder.Decode(File.ReadAllBytes("AtlasFolha.png"));
        for (int i = 0; i < 12; i++)
        {
            var expected = document.Frames[i].Pixels;
            var bounds = active.Bounds(i);
            for (int y = 0; y < 96; y++) for (int x = 0; x < 96; x++)
                Check(png.GetPixel(bounds.X + x, bounds.Y + y).ToArgb() == expected.GetPixel(x, y).ToArgb(), "Quadro com pixels divergentes");
        }
        canvas.Focus();
        Refresh();
        using (var shot = new Bitmap(Width, Height))
        {
            DrawToBitmap(shot, new Rectangle(Point.Empty, Size));
            shot.Save("Atlas.png", ImageFormat.Png);
        }
        return await Prepare(runtime);
    }
}

internal sealed partial class AtlasPicker
{
    public void CheckFilter(JsonObject[] expected)
    {
        Check(Selection.Length == 0 && !confirm.Enabled && list.Items.Count == 2, "Nenhum recurso pré-marcado");
        list.SetItemChecked(1, true);
        search.Text = "01.png";
        Check(list.Items.Count == 1, "Filtro de texturas");
        CheckAll(true);
        Check(Selection.SequenceEqual(expected.Reverse()), "Preservar ordem de marcação, inclusive ao filtrar");
        search.Clear();
        CheckAll(false);
        CheckAll(true);
        Check(Selection.SequenceEqual(expected) && confirm.Enabled, "Marcar todos");
    }
}

internal sealed partial class AtlasCanvas
{
    public void DragForTest(int first, int last)
    {
        MouseEventArgs At(int i)
        {
            var view = SheetBounds();
            var layout = grid!.Layout;
            return new(MouseButtons.Left, 1,
                (int)(view.Left + (i % layout.Columns + .5) * view.Width / layout.Columns),
                (int)(view.Top + (i / layout.Columns + .5) * view.Height / layout.Rows), 0);
        }
        OnMouseDown(At(first)); OnMouseMove(At(last)); OnMouseUp(At(last));
    }
}
