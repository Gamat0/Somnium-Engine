// SPDX-License-Identifier: MIT
using static Somnium.Windows.PanelChecks;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    bool player => false;
    bool covers => false;
    bool busy, paused;
    NativeSession? game;
    string PreviewLocale => "pt-BR";
    void Pause(bool value) => paused = value;
    void DrawFrame() { }
    void Stop() { game?.Dispose(); game = null; }
    void ShowScriptEditor(JsonObject file, bool create, int line, int column) { }
}

internal static class MonitorChecks
{
    static JsonObject Example(string root, string name = "space") =>
        Read(Path.Combine(root, "build", "d3d12", "Library", name + ".somnium"));

    static JsonObject Demo(string root)
    {
        var project = Example(root);
        project.A("scripts").Add(new JsonObject
        {
            ["id"] = "monitor", ["name"] = "Meter.cs", ["code"] = """
            using Somnium;
            public class Meter : SomniumBehaviour
            {
                [SerializeField, Range(1, 10), Tooltip("Unidades por passo")]
                private float speed = 2;
                private int ticks;
                public float distance;
                public Vector3 start = new Vector3(2, 4, 6);
                public Color tint = Color.blue;
                public GameObject buddy;
                public string caption = "Câmera principal";
                public bool running = true;
                [HideInInspector] public int hidden = 7;
                public readonly long large = 9007199254740993L;
                public int property => ticks;
                void Update()
                {
                    ticks++;
                    if (running) distance += speed;
                }
            }
            """
        });
        var scene = project.Item("scenes", project.S("start"))!;
        var obj = scene.Item("entities", scene.S("camera"))!;
        obj["components"] = new JsonArray(
            new JsonObject { ["id"] = "a", ["script"] = "monitor", ["enabled"] = true, ["values"] = new JsonObject() },
            new JsonObject { ["id"] = "b", ["script"] = "monitor", ["enabled"] = false, ["values"] = new JsonObject() });
        return project;
    }

    static async Task InvalidAsync(Func<Task> action)
    {
        try { await action(); }
        catch (InvalidDataException) { return; }
        throw new InvalidDataException("O monitor aceitou uma operação inválida.");
    }

    static async Task Model(string root, bool full)
    {
        using var session = new NativeSession { Muted = true };
        var monitor = new ScriptMonitor(session);
        await InvalidAsync(() => monitor.RefreshAsync());
        await session.StartAsync(Example(root));
        await monitor.RefreshAsync();
        Check(monitor.Instances.Length == 0 && monitor.Selected == null, "A cena vazia retornou instâncias.");
        var project = Demo(root);
        string before = project.ToJsonString();
        await session.StartAsync(project);
        await monitor.RefreshAsync();
        var script = monitor.Selected!;
        LiveValue Field(string name) => monitor.Fields.Single(v => v.Name == name);
        Check(monitor.Instances.Length == 2 && script.Component == "a" && script.Source == "monitor" &&
            script.Active && !monitor.Instances[1].Enabled && !script.Same(monitor.Instances[1]), "Mistura de instâncias.");
        Check(monitor.Fields.Length == 10 && !Field("ticks").Writable && !Field("hidden").Writable &&
            Field("speed").Writable && Field("speed").Max == 10 && Field("speed").Tooltip == "Unidades por passo",
            "Campos indevidos na inspeção.");
        Check(Field("large").Display() == "9007199254740993" &&
            Field("large").Match(">", Field("large").Parse("9007199254740992")), "Precisão de Int64.");
        await InvalidAsync(() => monitor.WriteAsync(Field("ticks").Key, "4"));
        await InvalidAsync(() => monitor.WriteAsync(Field("buddy").Key, "fora"));
        await InvalidAsync(() => monitor.WriteAsync(Field("start").Key, "1; 2"));
        var speed = await monitor.WriteAsync(Field("speed").Key, "50");
        Check(speed.Display() == "10", "Limites do Inspetor.");
        await monitor.WriteAsync(Field("speed").Key, "2,5");
        await monitor.WriteAsync(Field("start").Key, "-1; 2,5; 3");
        await monitor.WriteAsync(Field("tint").Key, "#ff800080");
        await monitor.WriteAsync(Field("buddy").Key, script.Owner);
        await monitor.WriteAsync(Field("caption").Key, "Dois\npassos");
        monitor.Condition = MonitorCondition.Arm(script, Field("ticks"), ">=", "5");
        Check(await monitor.AdvanceAsync(60) == 5 && monitor.Frame == 5 &&
            monitor.Condition == null && monitor.Hit?.Field.Name == "ticks", "Pausa não coincidiu com o quadro 5.");
        await monitor.RefreshAsync();
        Check(Field("distance").Display() == "12.5", "Update ignorou o campo ajustado.");
        Check(Field("tint").Match("==", Field("tint").Parse("#ff800080")), "Cor RGBA.");
        await monitor.WriteAsync(Field("running").Key, "false");
        monitor.Condition = MonitorCondition.Arm(script, Field("distance"), "Mudou", "");
        Check(await monitor.AdvanceAsync(2) == 2 && monitor.Hit == null, "Pausa indevida.");
        await monitor.WriteAsync(Field("running").Key, "true");
        Check(await monitor.AdvanceAsync(30) == 1 && monitor.Frame == 8 && monitor.Hit != null, "Pausa após alteração.");
        await monitor.RefreshAsync();
        await monitor.SelectAsync(monitor.Instances[1]);
        Check(Field("ticks").Display() == "0" && Field("speed").Display() == "2", "Alterou o segundo componente.");
        await monitor.SelectAsync(script);
        Reject(() => new MonitorCopy(project, script with { Owner = "spawn" }, [Field("speed")]));
        Reject(() => new MonitorCopy(project, script, [Field("buddy") with { Value = JsonValue.Create("spawn") }]));
        Reject(() => new MonitorCopy(project, script, [Field("caption") with { Value = JsonValue.Create(new string('a', 2049)) }]));
        Reject(() => new MonitorCopy(project, script, [Field("speed") with { Value = JsonValue.Create(-1) }]));
        await InvalidAsync(() => monitor.PrepareAsync(project, [Field("ticks").Key]));
        var copy = await monitor.PrepareAsync(project,
            new[] { "speed", "start", "tint", "buddy", "caption", "distance" }.Select(name => Field(name).Key));
        Check(copy.Count == 6 && project.ToJsonString() == before, "A prévia alterou o projeto original.");
        copy.Apply(project);
        var scene = project.Item("scenes", script.Scene)!;
        var values = script.FindComponent(scene)!["values"]!.AsObject();
        Check(values.N("speed") == 2.5 && values.N("distance") == 15 && values.S("buddy") == script.Owner &&
            values.S("caption") == "Dois\npassos" && values.A("tint").Count == 4 &&
            values.A("start")[1]!.ToString() == "2.5" && monitor.Instances[1].FindComponent(scene)!["values"]!.AsObject().Count == 0,
            "Cópia parcial ou trocada.");
        await monitor.RestartAsync(script.Owner);
        Check(monitor.Frame == 0 && Field("speed").Display() == "2", "Reinício contaminado pela cópia.");
        await session.StartAsync(project);
        await monitor.RefreshAsync(script.Owner);
        Check(Field("speed").Display() == "2.5" && Field("distance").Display() == "15" &&
            Field("buddy").Display() == script.Owner, "Valores não persistiram na nova execução.");
        var manual = Demo(root);
        string docs = File.ReadAllText(Path.Combine(root, "docs", "Monitor-CSharp-Windows.md"));
        string sample = docs.Split("```csharp")[1].Split("```")[0].Trim();
        manual.A("scripts")[0]!["name"] = "Medidor.cs";
        manual.A("scripts")[0]!["code"] = sample;
        await session.StartAsync(manual);
        await monitor.RefreshAsync();
        monitor.Condition = MonitorCondition.Arm(monitor.Selected!, Field("passos"), ">=", "5");
        await monitor.AdvanceAsync(60);
        await monitor.RefreshAsync();
        Check(monitor.Frame == 5 && Field("distancia").Display() == "10", "Exemplo do guia no quinto passo.");
        await monitor.WriteAsync(Field("velocidade").Key, "3,5");
        await monitor.AdvanceAsync(1);
        await monitor.RefreshAsync();
        Check(Field("distancia").Display() == "13.5", "Exemplo do guia após a edição.");
        if (full)
        {
            foreach (string key in new[] { "prism", "doors", "stars", "archipelago", "boreal", "orbit" })
            {
                var p = Example(root, key);
                await session.StartAsync(p);
                await monitor.RefreshAsync();
                await monitor.AdvanceAsync(6);
                await monitor.RefreshAsync();
                int fields = 0;
                foreach (var row in monitor.Instances)
                {
                    await monitor.SelectAsync(row);
                    fields += monitor.Fields.Length;
                }
                Console.WriteLine($"{key}   ·   {monitor.Instances.Length} instâncias, {fields} campos");
            }
        }
    }

    static void WaitFor(ScriptMonitorDialog form, Func<bool> done, string step)
    {
        var watch = Stopwatch.StartNew();
        while (!done() && watch.Elapsed.TotalSeconds < 30)
        {
            var context = SynchronizationContext.Current;
            Application.DoEvents();
            SynchronizationContext.SetSynchronizationContext(context);
            Thread.Sleep(2);
        }
        Check(done(), step + "   ·   " + Child<Label>(form, "status").Text);
    }

    static void Window(string root)
    {
        var project = Demo(root);
        string before = project.ToJsonString();
        using var panel = new ScriptMonitorDialog(project, project.S("start"), "", "pt-BR");
        Prepare(panel);
        Button Button(string id) => Child<Button>(panel, id);
        string Status() => Child<Label>(panel, "status").Text;
        void StepReady(string item) => WaitFor(panel, () => Button("step").Enabled, item);
        StepReady("Conexão");
        Draw(panel, "monitor");
        var scripts = Child<DockSurface>(panel, "instances");
        var table = Child<DockSurface>(panel, "fields");
        var search = Child<TextBox>(panel, "search");
        var live = Child<TextBox>(panel, "liveText");
        var op = Child<EditorChoice>(panel, "operator");
        var expected = Child<TextBox>(panel, "targetText");
        Check(scripts.Targets.Count == 2 && live.Text == "2", "Seleção inicial.");
        search.Text = "sem resultado";
        Draw(panel, "monitor-empty");
        Check(scripts.Targets.Count == 0, "O filtro não foi aplicado.");
        search.Clear();
        live.Text = "5";
        Check(Button("apply").Enabled && !Button("step").Enabled, "Edição pendente.");
        Button("reset").PerformClick();
        Check(live.Text == "2", "Reversão da caixa de texto.");
        live.Text = "3,5";
        Button("apply").PerformClick();
        StepReady("Escrita");
        Check(live.Text == "3.5" && !Button("apply").Enabled, "Valor real não voltou ao editor.");
        Button("mark").PerformClick();
        Check(Button("copy").Enabled, "Marcação em lote.");
        Button("mark").PerformClick();
        Check(!Button("copy").Enabled, "Desmarcação em lote.");
        Draw(panel, "monitor-edit");
        Hit Row(string fieldName) => table.Targets.Single(t => t.Tip.StartsWith("Meter." + fieldName + "\n"));
        Row("ticks").Click!();
        Check(live.ReadOnly && op.Enabled, "Inspeção de campo privado.");
        op.SelectedItem = ">=";
        expected.Text = "5";
        Button("arm").PerformClick();
        Check(Button("disarm").Enabled, "Não armou a condição.");
        Button("second").PerformClick();
        StepReady("Avanço com condição");
        Check(Status().Contains("quadro 5") && !Button("disarm").Enabled, "A condição não interrompeu o botão de avanço.");
        Button("step").PerformClick();
        StepReady("Passo");
        Check(Status().Contains("Quadro 6"), "Passo incorreto após a condição.");
        op.SelectedItem = ">=";
        expected.Text = "24";
        Button("arm").PerformClick();
        Button("play").PerformClick();
        WaitFor(panel, () => Status().Contains("quadro 24") && Button("step").Enabled, "Execução temporizada");
        Draw(panel, "monitor-break");
        panel.ClientSize = new Size(995, 545);
        Draw(panel, "monitor-min");
        Button("restart").PerformClick();
        StepReady("Reinício");
        Draw(panel, "monitor-restart");
        Row("speed").Double!();
        Check(panel.Source?.File.S("name") == "Meter.cs" && panel.Source.Line == 5 && panel.Source.Column > 1,
            "Duplo clique não localizou o campo.");
        Check(project.ToJsonString() == before, "A janela modificou o projeto sem confirmar.");
        var source = MonitorSource.FromDiagnostic(project, "Erro Meter.cs(25,12) CS1234");
        Check(source is { Line: 25, Column: 12 }, "Não localizou o diagnóstico.");
    }

    static void Attached(string root)
    {
        var project = Demo(root);
        string before = project.ToJsonString();
        using var session = new NativeSession { Muted = true };
        Task.Run(() => session.StartAsync(project)).GetAwaiter().GetResult();
        int changes = 0;
        using (var form = new ScriptMonitorDialog(project, project.S("start"), "", "pt-BR", session, true))
        {
            form.PreviewChanged += () => ++changes;
            Prepare(form);
            Button Command(string id) => Child<Button>(form, id);
            void Ready() => WaitFor(form, () => Command("step").Enabled, "Prévia existente");
            Ready();
            Draw(form, "monitor-attached");
            Check(form.ResumePreview && !Command("restart").Visible, "Prévia anexada não reconhecida.");
            var table = Child<DockSurface>(form, "fields");
            void Pick(string fieldName) => table.Targets.Single(t => t.Tip.StartsWith("Meter." + fieldName + "\n")).Click!();
            Pick("running");
            Child<EditorChoice>(form, "liveChoice").SelectedIndex = 0;
            Check(Command("apply").Enabled, "Opção booleana não editável.");
            Command("apply").PerformClick();
            Ready();
            Pick("buddy");
            Child<EditorChoice>(form, "liveChoice").SelectedIndex = 2;
            Command("apply").PerformClick();
            Ready();
            Pick("caption");
            Child<TextBox>(form, "liveText").Text = "Atualizado";
            Command("apply").PerformClick();
            Ready();
            Pick("ticks");
            Child<EditorChoice>(form, "operator").SelectedItem = "==";
            Child<TextBox>(form, "targetText").Text = "3";
            Command("arm").PerformClick();
            Command("second").PerformClick();
            Ready();
            Check(!form.ResumePreview && changes > 0 && session.State.N("frame") == 3, "Pausa na prévia existente.");
            form.Close();
        }
        Task.Run(async () =>
        {
            await session.TickAsync(1, new GameInput());
            var live = new ScriptMonitor(session);
            await live.RefreshAsync();
            string Value(string name) => live.Fields.Single(f => f.Name == name).Display();
            Check(live.Frame == 4 && Value("distance") == "0" && Value("caption") == "Atualizado" &&
                Value("buddy") == session.Scene.A("entities")[1].S("id"), "A prévia não reteve os campos.");
        }).GetAwaiter().GetResult();
        Check(project.ToJsonString() == before, "A prévia anexada alterou a cena de edição.");
    }

    static void Diagnostic(string root)
    {
        var project = Demo(root);
        project.A("scripts")[0]!["code"] = "using Somnium;\npublic class Meter : SomniumBehaviour\n{\n    public int broken = ;\n}";
        using var form = new ScriptMonitorDialog(project, project.S("start"), "", "pt-BR");
        Prepare(form);
        WaitFor(form, () => Child<Label>(form, "status").ForeColor == Chrome.Error, "Erro de compilação");
        var source = Child<Button>(form, "source");
        Check(source.Enabled, "Não foi possível abrir o diagnóstico de compilação.");
        source.PerformClick();
        Check(form.Source is { Line: 4, Column: > 1 }, "Linha e coluna incorretas no diagnóstico.");
    }

    [STAThread]
    public static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Task.Run(() => Model(args[0], args.Contains("--examples"))).GetAwaiter().GetResult();
        using var pump = new WindowsFormsSynchronizationContext();
        SynchronizationContext.SetSynchronizationContext(pump);
        Control.CheckForIllegalCrossThreadCalls = true;
        Window(args[0]);
        Attached(args[0]);
        Diagnostic(args[0]);
        Console.WriteLine("Monitor C#, valores em pausa, condições e cópia validados.");
    }
}
