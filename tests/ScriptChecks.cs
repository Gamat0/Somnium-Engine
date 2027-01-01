// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

// O restante do editor não é necessário para testar estas ferramentas. As janelas
// são controles internos em memória, sem interação com a sessão do usuário.
internal sealed partial class Studio : Form
{
    readonly JsonObject project = new(), scene = new();
    JsonObject? ActiveEntity => null;
    object? game => null;
    bool busy => false;
    bool checkingCode => false;
    bool player => false;
    bool covers => false;
    readonly Surface space = new();
    string Documents => Path.GetFullPath(".");
    public Studio(string[] args) { }
    public int ExitCode => 0;
    void Change(Action action) => action();
    void Run(string title, Func<Task> action) => throw new NotSupportedException();
    void Log(string text, bool error = false) { if (error) throw new InvalidDataException(text); }
    void LogDiagnostic(ScriptIssue issue) => Log(issue.ToString(), issue.Error);
    void ShowTab(int index) { }
    void Inspect() { }
    bool Save() => false;
    void Remember() { }
    void RefreshEditor() { }
    // Este teste observa o pedido de navegação sem abrir programas externos.
    (string name, bool create, int line, int column)? requestedEditor;
    void ShowScriptEditor(JsonObject file, bool create, int line, int column) =>
        requestedEditor = (file.S("name"), create, line, column);

    public void TestInstance(ScriptAnalysis analysis)
    {
        project["scripts"] = new JsonArray(analysis.Sources[0].ToJson());
        ScriptChecks.Check(OpenScriptDiagnostic("[C#] Movimento.cs(12,9) CS1002") &&
            requestedEditor == ("Movimento.cs", false, 12, 9), "Abrir erro no arquivo, linha e coluna corretos");
        requestedEditor = null;
        ScriptChecks.Check(!OpenScriptDiagnostic("Ausente.cs(1,1)") && requestedEditor == null,
            "Diagnóstico sem arquivo correspondente não deve abrir um editor");
        project["scenes"] = new JsonArray(scene);
        var entity = new JsonObject { ["id"] = "hero" };
        scene["entities"] = new JsonArray(entity);
        Attach(entity, project.A("scripts")[0]!.AsObject());
        Attach(entity, project.A("scripts")[0]!.AsObject());
        AcceptAnalysis(analysis, false);
        var first = entity.A("components")[0]!.AsObject();
        var second = entity.A("components")[1]!.AsObject();
        ScriptField Field(JsonObject component, string key) => ScriptFields(component).Single(f => f.Name == key);
        ScriptChecks.Check(ScriptFieldKind(first.S("script"), "target") == "GameObject", "Tipo do vínculo");
        SetScriptValue(first, Field(first, "speed"), 999);
        ScriptChecks.Check(Field(first, "speed").Value!.ToString() == "15" &&
            Field(second, "speed").Value!.ToString() == "4", "Valor por instância e Range");
        SetScriptValue(first, Field(first, "speed"), null);
        ScriptChecks.Check(!Field(first, "speed").Overridden, "Redefinição");
        SetScriptValue(first, Field(first, "target"), "hero");
        ScriptChecks.Check(first["values"].S("target") == "hero", "Referência");
        SetScriptValue(first, Field(first, "tint"), "#102030");
        ScriptChecks.Check(first["values"].S("tint") == "#10203080", "Cor e alfa");
    }
}

internal static class ScriptChecks
{
    public static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidDataException(message);
    }
    static void Reject(Action operation)
    {
        try { operation(); }
        catch (InvalidDataException) { return; }
        throw new InvalidDataException("Entrada inválida aceita.");
    }

    static readonly ScriptSource source = new("movement", "Movimento.cs", """
        using Somnium;
        public class Movimento : SomniumBehaviour
        {
            [SerializeField, Header("Motor"), Tooltip("Em metros"), Range(0, 15)]
            private int speed = 4;
            public Color tint = new Color(1, 0.5f, 0, 0.5f);
            public GameObject target;
            public Vector3 axis = Vector3.up;
            public Vector2 offset = new Vector2(2, 3);
            public bool visible = true;
            public string text = "Bônus";
            public float distance = 0.5f;
            public double dynamicValue = Compute();
            [HideInInspector] public int hidden = 7;
            private int bonus = 2;
            public int Score() => speed + bonus;
            static double Compute() { throw new System.Exception(); }
        }
        """);

    [STAThread]
    public static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        string runtime = Path.Combine(Root, "Runtime");
        using var session = new NativeSession();
        var analysis = ScriptAnalysis.Analyze(session, [source]).GetAwaiter().GetResult();
        Check(analysis.Success, string.Join("\n", analysis.Issues));
        var specs = analysis.Types[source.Id].Objects("fields").ToArray();
        var fields = specs.Select(s => ScriptField.From(s, new())).ToDictionary(f => f.Name);
        Check(fields.Count == 9 && fields["speed"].Header == "Motor" && fields["speed"].Tooltip == "Em metros",
            "Atributos de serialização");
        Check(fields["axis"].Value!.ToJsonString() == "[0,1,0]" && fields["offset"].Value!.ToJsonString() == "[2,3]" &&
            fields["visible"].Value!.GetValue<bool>() && fields["text"].Value!.ToString() == "Bônus" &&
            fields["dynamicValue"].Initial == null, "Valores iniciais sem executar código");
        Reject(() => fields["target"].Normalize("outro", new()));
        Reject(() => fields["axis"].Normalize(new JsonArray(1, 2), new()));
        Reject(() => fields["visible"].Normalize("true", new()));
        var broken = ScriptAnalysis.Analyze(session, [source with { Code = source.Code.Replace("= 4;", "= ;") }])
            .GetAwaiter().GetResult();
        var error = broken.Issues.First(i => i.Error);
        Check(!broken.Success && error.File == source.Name && error.Line == 5 && error.Column > 10, "Localização do erro");

        foreach (string key in new[] { "prism", "doors", "stars", "archipelago", "boreal", "orbit" })
        {
            var project = Read(Path.Combine(args[0], "build/d3d12/Library", key + ".somnium"));
            var files = project.Objects("scripts").Select(ScriptSource.Read).ToArray();
            var compiled = session.CompileAsync(project).GetAwaiter().GetResult();
            var checkedFiles = ScriptAnalysis.Analyze(session, files).GetAwaiter().GetResult();
            Check(checkedFiles.Types.Count == compiled.A("types").Count && checkedFiles.Success &&
                !checkedFiles.Bindings(project).Any(), "Compatibilidade com " + key);
            Console.WriteLine($"{key}   {files.Length} arquivos   {checkedFiles.Types.Count} componentes C#");
        }
        foreach (string key in new[] { "pipelines", "impact" })
            TestUnityWorkspace(session, runtime, Read(Path.Combine(args[0], "build/d3d12/Library", key + ".somnium")), key);
        using var studio = new Studio([]);
        studio.TestInstance(analysis);
        TestWorkspace(runtime);
        TestText(analysis);
    }

    static void TestUnityWorkspace(NativeSession session, string runtime, JsonObject project, string key)
    {
        var script = project.Objects("scripts").Select(ScriptSource.Read).Single(s => s.Code.Contains("MonoBehaviour"));
        var directory = ScriptWorkspace.Export(project, Directory.GetCurrentDirectory(), runtime);
        string path = Path.Combine(directory, "Scripts", script.Name);
        Check(File.ReadAllText(path) == script.Code && File.Exists(Path.Combine(directory, "Somnium.Compiler.dll")),
            key + " · fontes originais e adaptador");
        Check(ScriptWorkspace.Compare(project, directory).Count == 0, "Exportação alterou fontes");
        Directory.CreateDirectory(Path.Combine(directory, "Gerados"));
        File.WriteAllText(Path.Combine(directory, "Gerados", script.Name), "cópia fora de Scripts");
        var changed = script.Code.Insert(script.Code.IndexOf('{') + 1, "\n    public int revisaoExterna = 41;");
        File.WriteAllText(path, changed);
        var incoming = ScriptWorkspace.Compare(project, directory).Single();
        Check(!incoming.Created && !incoming.Conflict && incoming.Source.Id == script.Id && incoming.Source.Code == changed,
            "Reimportar somente o original editado");
        ScriptWorkspace.Apply(project, [incoming.Source]);
        var compiled = ScriptAnalysis.Analyze(session, project.Objects("scripts").Select(ScriptSource.Read).ToArray())
            .GetAwaiter().GetResult();
        Check(compiled.Success && !compiled.Bindings(project).Any() &&
            compiled.Types[script.Id].Objects("fields").Any(f => f.S("name") == "revisaoExterna" && f.N("initial") == 41),
            "A edição externa deve compilar e preservar as referências na cena");
        File.WriteAllText("ide-" + key + ".txt", path);
    }

    static void TestWorkspace(string runtime)
    {
        Reject(() => ScriptWorkspace.FileName("../A.cs"));
        Reject(() => ScriptWorkspace.FileName("CON.cs"));
        Reject(() => ScriptWorkspace.Validate([source, source with { Name = "MOVIMENTO.cs" }]));
        var project = new JsonObject { ["id"] = "fixture", ["scripts"] = new JsonArray(source.ToJson()) };
        string folder = ScriptWorkspace.Export(project, Directory.GetCurrentDirectory(), runtime);
        var raw = Path.Combine(folder, "Scripts");
        var file = Path.Combine(raw, source.Name);
        File.WriteAllText("export.txt", folder);
        File.WriteAllText(file, source.Code.ReplaceLineEndings("\r\n"));
        Check(ScriptWorkspace.Compare(project, folder).Count == 0, "Quebras de linha");
        project.A("scripts")[0]!["code"] = source.Code + "\n// local";
        Check(ScriptWorkspace.Compare(project, raw).Count == 0, "Alteração local protegida");
        File.WriteAllText(file, source.Code + "\n// remoto");
        var diff = ScriptWorkspace.Compare(project, raw);
        Check(diff.Single().Conflict, "Conflito");
        using var compare = new ScriptCompare(project, diff);
        Check(compare.Controls.OfType<CheckedListBox>().Single().CheckedItems.Count == 0,
            "Conflito exige decisão explícita");
        project.A("scripts")[0]!["code"] = source.Code;
        File.WriteAllText(Path.Combine(raw, "Extra.cs"), "class Extra { }");
        diff = ScriptWorkspace.Compare(project, raw);
        Check(diff.Count == 2 && diff.All(d => !d.Conflict) && diff.Count(d => d.Created) == 1, "Novos scripts");
        ScriptWorkspace.Apply(project, diff.Select(d => d.Source).ToArray());
        Check(project.A("scripts").Count == 2 && project.Item("scripts", source.Id).S("code").EndsWith("// remoto"),
            "Aplicação preserva IDs");
        File.Delete(Path.Combine(raw, "Extra.cs"));
        Check(ScriptWorkspace.Compare(project, raw).Count == 0, "Ausência não exclui script");
    }

    static void TestText(ScriptAnalysis analysis)
    {
        using var text = new ScriptCodeBox();
        text.CreateControl();
        text.LoadSource("primeiro\r\nsegundo\nterceiro");
        text.Locate(2, 2, 3);
        Check(text.SelectedText == "egu", "Linha e coluna");
        text.SelectedText = "EGU";
        text.Colorize();
        text.Replay(false);
        Check(text.Text == "primeiro\nsegundo\nterceiro", "Histórico sem formatação");
        text.Replay(true);
        Check(text.Text.Contains("sEGUndo") && text.FindText("PRIMEIRO", true), "Refazer e busca");
        text.LoadSource("a\nb");
        text.SelectAll();
        text.Command(Keys.Tab);
        Check(text.Text == "    a\n    b", "Recuo em bloco");
        text.Command(Keys.Shift | Keys.Tab);
        Check(text.Text == "a\nb", "Remoção de recuo");
        text.Command(Keys.Control | Keys.OemQuestion);
        Check(text.Text == "// a\n// b", "Comentar várias linhas");
        text.Command(Keys.Control | Keys.OemQuestion);
        Check(text.Text == "a\nb", "Descomentar");
        text.LoadSource("    {}");
        text.Select(5, 0);
        text.Command(Keys.Enter);
        Check(text.Text == "    {\n        \n    }" && text.SelectionStart == 14, "Bloco e posição do cursor");
        var tokens = new HashSet<Color>();
        CSharpColors.Colorize(source.Code, 0, source.Code.Length, (_, _, color) => tokens.Add(color));
        Check(tokens.Contains(CSharpColors.Keywords) && tokens.Contains(CSharpColors.Strings) &&
            tokens.Contains(CSharpColors.Numbers), "Cores");
        var index = ScriptCompletion.Index.Value;
        Check(index.Find("transform.Rot", 13, out int start).Any(s => s.Text == "Rotate()") && start == 10,
            "Sugestão de membro de instância");
        Check(index.Find("Time.de", 7, out _).Any(s => s.Text == "deltaTime"), "Sugestão estática");
        Check(index.Find("    Upd", 7, out _).Any(s => s.Text.StartsWith("void Update()")), "Evento de script");
        string body = "Rigidbody corpo;\ncorpo.Add";
        Check(index.Find(body, body.Length, out _).Any(s => s.Text == "AddForce()"), "Tipo de uma variável local");
        using var panel = new ScriptWorkbench([source], source.Id, false, "Teste", analysis,
            (_, _, _) => true, _ => { });
        panel.TopLevel = false;
        panel.FormBorderStyle = FormBorderStyle.None;
        panel.Visible = true;
        panel.CreateControl();
        var editor = panel.Controls.OfType<Panel>().SelectMany(p => p.Controls.OfType<ScriptCodeBox>()).Single();
        editor.Colorize();
        Check(editor.Text == source.Code.ReplaceLineEndings("\n"), "Texto colorido sem perder caracteres");
        Check(editor.Command(Keys.Control | Keys.Space), "Atalho para sugestões");
        editor.Command(Keys.Escape);
        Check(!panel.Text.StartsWith('*'), "Abertura de arquivo não altera o texto");
        using var image = new Bitmap(panel.Width, panel.Height);
        panel.DrawToBitmap(image, new Rectangle(Point.Empty, panel.Size));
        Check(image.GetPixel(10, 300) != image.GetPixel(260, 300), "O painel de arquivos foi desenhado");
    }
}
