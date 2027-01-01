// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

// O shell real é independente destes testes. A cena, o editor de curvas, o
// código de prefabs, o runtime e o dispositivo D3D12 vêm da engine.
internal sealed partial class Studio : Form
{
    public Studio(string[] args) { }
    public int ExitCode => needsFrame ? 1 : 0;
    bool busy = false, warp = true, needsFrame = false;
    readonly System.Windows.Forms.Timer timer = new();
    NativeSession? game = null;
    JsonObject project = new(), scene = new();
    public readonly JsonObject Catalog = new();
    JsonObject? lens = null;
    string selected = "";
    JsonObject? ActiveEntity => scene.Item("entities", selected);
    void Log(string text, bool error = false) { }
    void Change(Action action) => action();
    void Failure(Exception error) => throw error;
    void PickEntity(string id) => selected = id;
    void SelectScene(string sceneId, string? selection = null) => scene = project.Item("scenes", sceneId)!;
    void MenuAt(IEnumerable<(string, Action)> entries) { }
    // Esta janela de teste não abre o painel de hierarquia nem fixa um pai de criação.
    const string UsageMenuLabel = "Localizar referências na cena…";
    void ShowSceneUses(string kind, string id) { }
    readonly Dictionary<string, JsonObject> treeById = [];
    string DefaultParent => "";
    string CreationParent(JsonObject item) => DefaultParent;
    void RevealInHierarchy() { }
    readonly Dictionary<string, JsonObject> scriptTypes = [];
    // A árvore e os metadados da janela isolada vêm do próprio teste.
    sealed record EventAnalysis(JsonObject NativeMethods);
    EventAnalysis? cachedAnalysis => null;
}

internal static partial class AuthoringChecks
{
    public static void Verify(bool test, string label)
    {
        if (!test) throw new InvalidOperationException(label);
    }

    public static void Near(double actual, double expected, string label, double epsilon = 1e-6) =>
        Verify(Math.Abs(actual - expected) < epsilon, $"{label} - esperado {expected}, recebido {actual}");

    static void Reject(Action action, string label)
    {
        try { action(); }
        catch (InvalidDataException) { return; }
        throw new InvalidOperationException($"Faltou recusar {label}.");
    }

    static JsonObject Catalog = [];
    static JsonObject Copy(JsonNode? n) => n!.DeepClone().AsObject();
    static JsonObject Default(string name) => Copy(Catalog["defaults"]![name]);
    static JsonObject Entity(JsonObject scene, string title, string parent = "")
    {
        var obj = Copy(Catalog["entity"]);
        obj["id"] = Id();
        obj["name"] = title;
        obj["parent"] = parent;
        obj["mesh"] = Default("mesh");
        scene.A("entities").Add(obj);
        return obj;
    }
    static JsonObject First(JsonObject p) => p.Objects("scenes").First();
    static JsonObject Get(JsonObject sc, string id) => sc.Item("entities", id)!;
    static JsonObject Child(JsonObject sc, string id) => sc.Objects("entities").First(o => o.S("parent") == id);
    static PrefabOperations Session(JsonObject p) => new(p, First(p).S("id"), (_, field) => field == "go" ? "GameObject" : "string");

    static void TestPrefabs(JsonObject p)
    {
        var main = First(p);
        var external = Entity(main, "Alvo externo");
        var root = Entity(main, "Braço");
        string a = root.S("id"), outId = external.S("id");
        var joint = Entity(main, "Cotovelo", a);
        string b = joint.S("id");
        var part = Entity(main, "Mão", b);
        string c = part.S("id");
        root["agent"] = Default("agent");
        root["agent"]!["target"] = outId;
        root["camera"] = Default("camera");
        root["camera"]!["follow"] = c;
        root["rules"] = new JsonArray(
            new JsonObject { ["when"] = "start", ["action"] = "message", ["target"] = b },
            new JsonObject { ["when"] = "start", ["action"] = "message", ["target"] = "$player" },
            new JsonObject { ["when"] = "start", ["action"] = "scene", ["target"] = main.S("id") });
        root["components"] = new JsonArray(new JsonObject
        {
            ["id"] = Id(),
            ["script"] = "sample",
            ["enabled"] = true,
            ["values"] = new JsonObject { ["go"] = c, ["label"] = c }
        });
        string original = p.ToJsonString();
        Reject(() => new PrefabOperations(p, main.S("id"), (_, _) => null).Capture(a, "Teste"), "referência C# desconhecida");
        var op = Session(p);
        var file = op.Capture(a, "Braço mecânico");
        Verify(p.ToJsonString() == original, "A operação modificou o documento de origem.");
        Verify(op.Outside == 1 && op.Added == 3, "Referência externa e três nós");
        var model = op.Project.Item("prefabs", file)!;
        Verify(model.Objects("entities").All(o => o.S("prefab") == "" && o["prefabLink"] == null), "A definição contém vínculo circular.");
        Verify(model.Objects("entities").First()["agent"].S("target") == "", "A definição contém referência externa.");
        var dup = op.Insert(file);
        var copy = Get(op.Scene, dup);
        var child = Child(op.Scene, dup);
        string dupB = child.S("id"), dupC = Child(op.Scene, dupB).S("id");
        Verify(dupB != b && dupC != c && dup != a, "IDs únicos");
        Verify(copy["camera"].S("follow") == dupC && copy["agent"].S("target") == "", "Referências da câmera e do agente");
        Verify(copy["rules"]![0].S("target") == dupB && copy["rules"]![1].S("target") == "$player" &&
            copy["rules"]![2].S("target") == main.S("id"), "Remapeamento de regras");
        Verify(copy["components"]![0]!["values"].S("go") == dupC && copy["components"]![0]!["values"].S("label") == c, "Campos de script tipados");
        string scriptId = copy["components"]![0].S("id");
        Verify(scriptId != root["components"]![0].S("id"), "ID do componente duplicado");
        Verify(PrefabOperations.Owner(op.Scene, child) == copy, "Selecionar raiz pelo filho");
        copy["name"] = "Braço direito";
        copy["position"]![0] = 8;
        child["name"] = "Nome local";
        child["scale"]![2] = 9;
        Get(op.Scene, b)["name"] = "Dobradiça";
        var other = Copy(main);
        other["id"] = Id();
        other["name"] = "Cenário 2";
        other["entities"] = new JsonArray();
        op.Project.A("scenes").Add(other);
        var across = new PrefabOperations(op.Project, other.S("id"), (_, field) => field == "go" ? "GameObject" : "string");
        string third = across.Insert(file);
        var apply = Session(across.Project);
        apply.Capture(a);
        Verify(Get(apply.Scene, dupB).S("name") == "Nome local", "Aplicar alterou uma cópia sem solicitação");
        var diff = Session(apply.Project);
        diff.Restore(file, dup);
        Verify(diff.Modified == 1 && diff.Differences.Single().Id == dupB, "Comparação de substituições locais");
        var update = Session(apply.Project);
        update.Restore(file);
        Verify(update.Instances == 3 && update.Scenes == 2, "Propagação entre cenas");
        Verify(Child(update.Project.Item("scenes", other.S("id"))!, third).S("name") == "Dobradiça", "Atualização da segunda cena");
        Verify(Get(update.Scene, dupB).S("name") == "Dobradiça" && Get(update.Scene, dup).S("name") == "Braço direito", "Preservação de nomes e IDs");
        Verify(Get(update.Scene, dup)["components"]![0].S("id") == scriptId, "ID de componente após atualização");
        Verify(Get(update.Scene, a)["agent"].S("target") == outId, "Vínculo externo após atualização");
        Near(AnimationClip.Read(Get(update.Scene, dup), 0), 8, "Posição local após atualização");
        Near(AnimationClip.Read(Get(update.Scene, dupB), 8), 1, "Escala do filho após atualização");
        var extra = Entity(update.Scene, "Filho temporário", dup);
        Get(update.Scene, outId)["camera"] = Default("camera");
        Get(update.Scene, outId)["camera"]!["follow"] = extra.S("id");
        var before = update.Project.ToJsonString();
        Reject(() => Session(update.Project).Restore(file, dup), "remover filho referenciado");
        Verify(before == update.Project.ToJsonString(), "Falha parcial");
        Get(update.Scene, outId)["camera"]!["follow"] = dupB;
        var revert = Session(update.Project);
        revert.Restore(file, dup);
        Verify(revert.Removed == 1 && revert.Instances == 1 && Get(revert.Scene, outId)["camera"].S("follow") == dupB, "Reversão local");
        var absent = Session(revert.Project);
        absent.Scene.A("entities").Remove(Get(absent.Scene, dupC));
        absent.Restore(file, dup);
        Verify(absent.Added == 1 && Get(absent.Scene, dup)["camera"].S("follow") == Child(absent.Scene, dupB).S("id"), "Referência restaurada para filho ausente");
        var camera = Session(revert.Project);
        camera.Scene["camera"] = dup;
        camera.Project.Item("prefabs", file)!.Objects("entities").First().Remove("camera");
        Reject(() => camera.Restore(file, dup), "remover a câmera principal");
        var nested = Session(revert.Project);
        Get(nested.Scene, dup)["parent"] = b;
        Reject(() => nested.Capture(a), "aninhamento acidental");
        var legacy = Session(revert.Project);
        foreach (var o in legacy.Scene.Objects("entities")) o.Remove("prefabLink");
        legacy.Restore(file, dup);
        Verify(legacy.Legacy && Get(legacy.Scene, dupB).S("name") == "Dobradiça", "Modelo legado");
        var variant = revert.Capture(dup, "Variante independente");
        Verify(variant != file && Get(revert.Scene, dup).S("prefab") == variant, "Variante");
        Reject(() => revert.Rename(file, "VARIANTE INDEPENDENTE"), "nome duplicado");
        revert.Unlink(dup);
        Verify(Get(revert.Scene, dup).S("prefab") == "" && Get(revert.Scene, dupC)["prefabLink"] == null, "Desvincular sem remover filhos");
        Get(revert.Scene, dup)["rules"]![0]!["action"] = "spawn";
        Get(revert.Scene, dup)["rules"]![0]!["target"] = file;
        Reject(() => Session(revert.Project).Delete(file), "excluir prefab usado em spawn");
        Get(revert.Scene, dup).Remove("rules");
        revert.Delete(file);
        Verify(revert.Project.Item("prefabs", file) == null && Get(revert.Scene, a).S("prefab") == "", "Excluir preservando objetos");
        Console.WriteLine("OK hierarquia, referências C#, regras, variantes, propagação e bloqueios");
    }

    static void TestClip(JsonObject obj)
    {
        obj["light"] = Default("light");
        var clip = new AnimationClip(obj, null);
        var preview = Copy(obj);
        clip.Preview(preview, 0);
        clip.Resize(1, false);
        clip.Put(new(0, 0, 0, 1));
        clip.Put(new(0, 1, 4, 0));
        clip.Put(new(1, 0, 1, 2));
        clip.Put(new(1, .5, 2, 0));
        var duplicate = clip.Put(new(1, .6, 3, 0));
        clip.Put(new(1, .5, 3, 0), duplicate);
        clip.Put(new(1, 1, 5, 0));
        for (int k = 2; k < 11; k++)
        {
            clip.Put(new(k, 0, 1, k % 3));
            clip.Put(new(k, 1, k is 9 or 10 ? -2 : k, 0));
        }
        Near(clip.Sample(0, .25), .625, "Curva suave");
        Near(clip.Sample(1, .25), 1, "Degrau");
        Near(clip.Sample(1, .5), 2, "Chaves coincidentes");
        Near(clip.Sample(1, .75), 4, "Saída de chaves coincidentes");
        foreach (bool loop in new[] { true, false })
            foreach (bool pingpong in new[] { true, false })
            {
                clip.Loop = loop;
                clip.PingPong = pingpong;
                for (int frame = 0; frame <= 156; ++frame)
                {
                    var t = frame / 60.0;
                    var cursor = clip.Preview(preview, t, true);
                    Verify(cursor == clip.Cursor(t), $"Relógio em {t}");
                    foreach (int k in clip.EnabledTracks)
                    {
                        double expected = clip.Sample(k, cursor.Time);
                        if (k >= 9) expected = Math.Max(0, expected);
                        Near(AnimationClip.Read(preview, k), expected, $"Canal {k} em {t}");
                    }
                }
            }
        clip.Resize(2, true);
        Near(clip.Sample(1, 1.5), 4, "Ajuste proporcional da duração");
        foreach (var index in clip.Lane(0).OrderDescending()) clip.Remove(index);
        clip.Preview(preview, 1);
        Near(AnimationClip.Read(preview, 0), AnimationClip.Read(obj, 0), "Remover a última chave restaura a base");
        Verify(JsonNode.DeepEquals(clip.Document(), new AnimationClip(obj, clip.Document()).Document()), "Ciclo do documento");
        Console.WriteLine("OK 11 trilhas em 628 amostras C++ com repetição, ida e volta e chaves coincidentes");
    }

    static async Task<JsonObject> TestGame(string baseDir, JsonObject project)
    {
        var sc = First(project);
        var obj = Entity(sc, "Caixa animada");
        var child = Entity(sc, "Filho", obj.S("id"));
        child["scale"] = new JsonArray(.6, .6, .6);
        child["position"] = new JsonArray(0, 1, 0);
        var clip = new AnimationClip(obj, null) { PingPong = true };
        clip.Resize(1, false);
        clip.Put(new(0, 0, 0, 1));
        clip.Put(new(0, .5, 2, 1));
        clip.Put(new(0, 1, -1, 1));
        clip.Put(new(4, 0, 0, 0));
        clip.Put(new(4, 1, 90, 0));
        clip.Put(new(1, 0, 0, 2));
        clip.Put(new(1, .5, 1, 2));
        obj["animator"] = clip.Document();
        var op = Session(project);
        string file = op.Capture(obj.S("id"), "Objeto animado");
        string second = op.Insert(file);
        File.WriteAllText("Project.somnium", op.Project.ToJsonString());
        var opened = Read("Project.somnium");
        Verify(JsonNode.DeepEquals(op.Project, opened), "Projeto salvo e reaberto");
        Verify(JsonNode.DeepEquals(Get(First(opened), second)["animator"], clip.Document()), "Instância com animação");

        using var session = new NativeSession(Path.Combine(baseDir, "Runtime")) { Muted = true };
        var validated = await session.ValidateAsync(opened);
        Verify(JsonNode.DeepEquals(Get(First(validated), second)["animator"], clip.Document()), "Clipe após validação");
        await session.StartAsync(opened);
        var preview = Copy(obj);
        for (int i = 0; i < 21; i++)
        {
            await session.TickAsync(7, new GameInput());
            double t = session.State.N("time");
            clip.Preview(preview, t, true);
            foreach (string id in new[] { obj.S("id"), second })
                foreach (int k in new[] { 0, 1, 4 })
                    Near(AnimationClip.Read(Get(session.Scene, id), k), AnimationClip.Read(preview, k), $"Jogo em {t} trilha {k}", 1e-4);
        }
        Console.WriteLine("OK validação, gravação e leitura, avaliação durante 147 passos de jogo");
        return opened;
    }

    [STAThread]
    public static int Main(string[] args)
    {
        string baseDir = Path.Combine(args[0], "build", "d3d12");
        string lib = Path.Combine(baseDir, "Library");
        Catalog = Read(Path.Combine(lib, "catalog.json"));
        var project = Read(Path.Combine(lib, "space.somnium"));
        if (args.Contains("--effects-only"))
        {
            CheckEffectsData(baseDir, project).GetAwaiter().GetResult();
            ApplicationConfiguration.Initialize();
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            CheckEffectsWindow(project);
            return 0;
        }
        if (args.Contains("--physics-only"))
        {
            var sample = CheckPhysicsData(baseDir, Read(Path.Combine(lib, "flat.somnium")), project).GetAwaiter().GetResult();
            ApplicationConfiguration.Initialize();
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            CheckPhysicsWindow(baseDir, sample);
            return 0;
        }
        var mode = args.FirstOrDefault(arg => arg is "--director-only" or "--states-only" or "--logic-only" or "--prefab-only");
        if (mode != null)
        {
            var session = mode switch
            {
                "--prefab-only" => CheckPrefabStageData(baseDir, project),
                "--logic-only" => CheckLogicData(baseDir, project),
                "--states-only" => CheckStateData(baseDir, project),
                _ => CheckDirectorData(baseDir, project)
            };
            var focused = session.GetAwaiter().GetResult();
            ApplicationConfiguration.Initialize();
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            switch (mode)
            {
                case "--prefab-only": CheckPrefabStageWindow(baseDir, focused); break;
                case "--logic-only": CheckLogicWindow(baseDir, focused); break;
                case "--states-only": CheckStateWindow(focused); break;
                default: CheckDirectorWindow(focused); break;
            }
            return 0;
        }
        var director = CheckDirectorData(baseDir, Copy(project)).GetAwaiter().GetResult();
        var states = CheckStateData(baseDir, Copy(project)).GetAwaiter().GetResult();
        var logic = CheckLogicData(baseDir, Copy(project)).GetAwaiter().GetResult();
        var prefab = CheckPrefabStageData(baseDir, Copy(project)).GetAwaiter().GetResult();
        TestClip(Entity(First(Copy(project)), "Teste de curvas"));
        TestPrefabs(Copy(project));
        var data = TestGame(baseDir, project).GetAwaiter().GetResult();
        CheckRuleRuntime(baseDir, Copy(data)).GetAwaiter().GetResult();
        var flat = Read(Path.Combine(lib, "flat.somnium"));
        CheckSpriteData(baseDir, flat).GetAwaiter().GetResult();
        var effects = Read(Path.Combine(lib, "space.somnium"));
        CheckEffectsData(baseDir, effects).GetAwaiter().GetResult();
        var physics = CheckPhysicsData(baseDir, Copy(flat), Read(Path.Combine(lib, "space.somnium"))).GetAwaiter().GetResult();
        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        var scene = First(data);
        var obj = scene.Objects("entities").First(o => o["animator"] != null);
        string original = data.ToJsonString();
        using var win = new AnimationEditor(data, scene, obj, scene["editorView"] as JsonObject, true)
        {
            StartPosition = FormStartPosition.Manual,
            Location = new Point(-16000, -16000)
        };
        Exception? error = null;
        win.Shown += (_, _) => win.BeginInvoke(new Action(() =>
        {
            try { win.CheckWindow(); }
            catch (Exception failure) { error = failure; }
            finally { win.Close(); }
        }));
        Application.Run(win);
        if (error != null) throw error;
        Verify(original == data.ToJsonString(), "A prévia alterou o projeto.");
        Console.WriteLine("OK editor WinForms e prévia D3D12 em WARP");
        CheckRuleWindow(data, scene, obj);
        CheckSpriteWindow(flat);
        CheckEffectsWindow(effects);
        CheckPhysicsWindow(baseDir, physics);
        CheckDirectorWindow(director);
        CheckStateWindow(states);
        CheckLogicWindow(baseDir, logic);
        CheckPrefabStageWindow(baseDir, prefab);
        return 0;
    }
}

internal sealed partial class AnimationEditor
{
    public void CheckWindow()
    {
        if (renderer == null || pendingError != null) throw new Exception(pendingError ?? "Renderizador ausente");
        AuthoringChecks.Verify(!Modified, "Editor iniciou modificado.");
        Seek(0, .25, -1);
        DrawFrame();
        AuthoringChecks.Near(AnimationClip.Read(target, 0), 1, "Prévia nativa na janela");
        using var frameA = renderer.Capture();
        Seek(0, .5, -1);
        value.Value = 4;
        DrawFrame();
        using var frameB = renderer.Capture();
        int changes = 0;
        for (int i = 0; i < frameA.Width; i += 3)
            for (int j = 0; j < frameA.Height; j += 3)
                if (frameA.GetPixel(i, j) != frameB.GetPixel(i, j)) ++changes;
        AuthoringChecks.Verify(changes > 20, "As duas prévias D3D12 são idênticas.");
        AuthoringChecks.Near(AnimationClip.Read(target, 0), 4, "Editar chave");
        AuthoringChecks.Verify(Modified, "Edição não registrada");
        Restore(false);
        AuthoringChecks.Verify(!Modified, "Desfazer não recuperou o estado inicial.");
        Restore(true);
        AuthoringChecks.Near(clip.Sample(0, .5), 4, "Refazer");
        Put();
        AuthoringChecks.Verify(clip.Keys.Count == 8, "Duplicar chave");
        DeleteKey();
        AuthoringChecks.Verify(clip.Keys.Count == 7, "Remover chave");
        duration.Value = 2;
        AuthoringChecks.Near(clip.Sample(0, 1), 4, "Redimensionar");
        projection.SelectedIndex = 2;
        Seek(0, 1, -1);
        SetCurves(true);
        DrawFrame();
        using var screenshot = new Bitmap(Width, Height);
        DrawToBitmap(screenshot, new Rectangle(Point.Empty, Size));
        using var rendered = renderer.Capture();
        using var graph = Graphics.FromImage(screenshot);
        var bounds = RectangleToScreen(ClientRectangle);
        graph.DrawImageUnscaled(rendered, display.Left + (bounds.Left - Left), display.Top + (bounds.Top - Top));
        screenshot.Save("Animation.png", ImageFormat.Png);
        Console.WriteLine(Path.GetFullPath("Animation.png"));
        SetCurves(false);
        Size = MinimumSize;
        DrawFrame();
        AuthoringChecks.Verify(pendingError == null, pendingError ?? "Falha na janela.");
    }
}
