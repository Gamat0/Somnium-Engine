// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    internal static void AttachTemplateForTest(JsonObject entity, JsonObject file) => Attach(entity, file);
}

internal static class TemplateChecks
{
    static void Check(bool success, string message)
    {
        if (!success) throw new InvalidDataException(message);
    }

    static JsonObject Blank(string root) => Read(Path.Combine(root, "build/d3d12/Library/space.somnium"));

    static void TestNames()
    {
        var project = new JsonObject
        {
            ["scripts"] = new JsonArray(
                new ScriptSource("a", "ITEMCOLETAVEL.cs", "class ItemColetavel2 {}").ToJson(),
                new ScriptSource("b", "Util.cs", "// class ItemColetavel3\nclass @Exemplo {}").ToJson())
        };
        var names = new ComponentTemplateNames(project);
        var item = ComponentTemplates.All.Single(t => t.Class == "ItemColetavel");
        var interruptor = ComponentTemplates.All.Single(t => t.Class == "Interruptor");
        Check(interruptor.Hint(project, new())!.Contains("cliques"), "Faltou a orientação de clique.");
        bool conflict = false;
        try { names.Create(interruptor, "aoAlternar"); }
        catch (InvalidDataException) { conflict = true; }
        Check(conflict, "A classe conflita com o campo do evento.");
        Check(names.Suggest(item) == "ItemColetavel3", "Colisão entre classe, arquivo e comentário.");
        var renamed = names.Create(item, "  MoedaAzul.cs  ");
        Check(renamed.Name == "MoedaAzul.cs" && renamed.Code.Contains("public class MoedaAzul : SomniumBehaviour"),
            "Renomeação do componente.");
        foreach (string bad in new[] { "", "class", "123", "CON", "Input", "Game", "Exemplo", "Util.cs", "Itemcoletavel",
            "TryGetComponent", "var", "file", "Destroy", "gameObject", "transform", "Time", "X\udc00",
            "itemcoletavel2", "etiqueta", "coletado", "OnTriggerEnter", "../Escape", "Pontos!", "Foo.Bar", new string('B', 81) })
        {
            try { names.Create(item, bad); }
            catch (InvalidDataException) { continue; }
            throw new InvalidDataException($"Nome aceito indevidamente: {bad}");
        }
    }

    static void TestSignalCompletion()
    {
        var index = ScriptCompletion.Index.Value;
        void Expect(string code, string text, int backtrack)
        {
            var results = index.Find(code, code.Length, out int start);
            Check(start > 0 && results.Any(s => s.Text == text && s.Backtrack == backtrack),
                $"Sugestão ausente em {code} para {text}.");
            Check(results.All(s => !s.Name.Contains('`')), "A lista expôs a notação interna de tipo genérico.");
        }
        Expect("using Somnium;\nUnityEv", "Somnium.Events.UnityEvent<>", 1);
        Expect("using UnityEngine;\nObjectPo", "UnityEngine.Pool.ObjectPool<>", 1);
        Expect("using Somnium.Pool;\nDictionaryP", "DictionaryPool<,>", 2);
        Expect("using UnityEngine.Events;\nUnityAct", "UnityAction<,,,>", 4);
        Expect("Somnium.Events.UnityEv", "UnityEvent", 0);
        Expect("public readonly Somnium.Events.UnityEvent<bool> aoAlternar = new();\naoAlternar.Ad", "AddListener()", 1);
        Expect("UnityEvent<int, float> pontos;\npontos.Inv", "Invoke()", 1);
        Expect("ObjectPool<GameObject> tiros;\ntiros.Re", "Release()", 1);
        Expect("ListPool<int>.Ge", "Get()", 0);
        Expect("DictionaryPool<int, List<string>>.Re", "Release()", 1);
        Expect("transform.TransformP", "TransformPoints()", 1);
        Expect("gameObject.Broad", "BroadcastMessage()", 1);
        Expect("Rigidbody corpo;\ncorpo.Add", "AddForce()", 1);
    }

    static async Task CompileAndPlay(string root)
    {
        var project = Blank(root);
        var names = new ComponentTemplateNames(project);
        var models = ComponentTemplates.All;
        string original = project.ToJsonString();
        var scripts = models.Select(t => names.Create(t, names.Suggest(t))).ToArray();
        Check(scripts.Length is >= 8 and <= 12 && scripts.Select(x => x.Name).Distinct().Count() == scripts.Length,
            "Quantidade de modelos ou nomes repetidos.");
        Check(original == project.ToJsonString(), "Preparar um script modificou o projeto.");
        ScriptWorkspace.Apply(project, scripts);
        using var session = new NativeSession { Muted = true };
        var errors = new List<string>();
        session.Log += (text, error) => { if (error) errors.Add(text); };
        var analysis = await ScriptAnalysis.Analyze(session, scripts);
        Check(analysis.Success, string.Join("\n", analysis.Issues));
        Check(analysis.Types.Count == scripts.Length, "Nem todas as classes foram reconhecidas.");
        foreach (var (file, t) in scripts.Zip(models))
        {
            Check(file.Name == t.Class + ".cs" && file.Code == t.Code(t.Class), t.Title);
            var metadata = analysis.Types[file.Id].Objects("fields").Select(f => ScriptField.From(f, new())).ToArray();
            Check(metadata.Length == t.Fields.Length, "Campos ausentes em " + t.Title);
            foreach (var f in t.Fields)
            {
                var compiled = metadata.Single(m => m.Name == f.Name);
                Check(compiled.Kind == f.Kind && compiled.Tooltip == f.Tip && compiled.Min.HasValue == (f.Range != ""),
                    $"Metadados divergentes em {t.Class}.{f.Name}");
            }
        }
        Console.WriteLine($"{scripts.Length} modelos compilados. {models.Sum(t => t.Fields.Length)} campos confirmados.");

        var scene = project.Item("scenes", project.S("start"))!;
        JsonObject BlankObject(string name, int x = 0)
        {
            var obj = scene.Item("entities", scene.S("camera"))!.DeepClone().AsObject();
            obj.Remove("camera");
            obj["id"] = name;
            obj["name"] = name;
            obj["position"] = new JsonArray(x, 0, 0);
            obj["rotation"] = new JsonArray(0, 0, 0);
            return obj;
        }
        JsonObject Instance(string className, JsonObject? values = null)
        {
            var script = scripts.Single(s => s.Name == className + ".cs");
            var obj = BlankObject(className);
            Studio.AttachTemplateForTest(obj, project.Item("scripts", script.Id)!);
            if (values != null) obj.A("components")[0]!["values"] = values;
            scene.A("entities").Add(obj);
            return obj;
        }
        Instance("MovimentoLivre");
        Instance("PortaDeslizante");
        Instance("PlataformaMovel");
        Instance("OlharParaAlvo", new() { ["alvo"] = "MovimentoLivre" });
        Instance("ContagemRegressiva", new() { ["segundos"] = 0.1 });
        Instance("LuzPulsante")["light"] = scene.Objects("entities").First(e => e["light"] != null)["light"]!.DeepClone();
        var signal = Instance("LuzPorSinal", new() { ["intensidade"] = 3.5 });
        signal["light"] = scene.Objects("entities").First(e => e["light"] != null)["light"]!.DeepClone();
        Instance("Interruptor", new() { ["destino"] = "LuzPorSinal" });
        JsonObject Body(bool sensor = false) => new()
        {
            ["shape"] = "box", ["type"] = sensor ? "static" : "dynamic", ["size"] = new JsonArray(1, 1, 1),
            ["offset"] = new JsonArray(0, 0, 0), ["velocity"] = new JsonArray(0, 0, 0),
            ["mass"] = 1, ["gravity"] = 0, ["bounce"] = 0, ["sensor"] = sensor, ["layer"] = 1, ["mask"] = 65535
        };
        var player = BlankObject("Heroi", 20);
        player["tag"] = "Player";
        player["collider"] = Body();
        scene.A("entities").Add(player);
        var item = Instance("ItemColetavel", new() { ["pontos"] = 7 });
        item["position"] = new JsonArray(20, 0, 0);
        item["collider"] = Body(true);
        Instance("Placar")["ui"] = new JsonObject
        {
            ["type"] = "label", ["text"] = "", ["x"] = 11, ["y"] = 8, ["width"] = 17, ["height"] = 7,
            ["color"] = "#fcffad", ["background"] = "#11344d", ["opacity"] = 0.9, ["size"] = 24,
            ["asset"] = "", ["align"] = "center"
        };
        var projectile = BlankObject("Tiro");
        projectile["collider"] = Body();
        project.A("prefabs").Add(new JsonObject
        {
            ["id"] = "bullet", ["name"] = "Projetil", ["entities"] = new JsonArray(projectile)
        });
        Instance("Lancador", new() { ["duracao"] = 0.8 });
        Instance("SomAoClicar")["sound"] = new JsonObject
        {
            ["asset"] = "", ["volume"] = 0.5, ["loop"] = false, ["autoplay"] = false,
            ["spatial"] = false, ["tone"] = "chime"
        };
        Check(!analysis.Bindings(project).Any(), "Vínculo inválido nos componentes do exercício.");
        string before = project.ToJsonString();
        await session.StartAsync(project);
        JsonObject Live(string id) => session.Scene.Item("entities", id)!;
        double Axis(string id, int n, string key = "position") => double.Parse(Live(id).A(key)[n]!.ToString(), CultureInfo.InvariantCulture);
        var input = new GameInput();
        await session.TickAsync(1, input);
        Check(session.State.N("score") == 7 && session.Scene.Item("entities", "ItemColetavel") == null,
            "Contato do sensor, pontuação e remoção do item.");
        Check(session.State.S("message") == "Item coletado", "Aviso da coleta.");
        Check(Live("LuzPorSinal")["light"].N("power") == 3.5, "Estado inicial da luz pelo evento.");
        input.Clicks.Add("Interruptor");
        input.Press(Keys.D);
        input.Press(Keys.F);
        input.Clicks.Add("PortaDeslizante");
        input.Clicks.Add("SomAoClicar");
        await session.TickAsync(1, input);
        Check(Live("LuzPorSinal")["light"].N("power") == 0, "O primeiro clique deveria apagar a luz.");
        input.Clicks.Add("Interruptor");
        async Task<double> NextSound()
        {
            string id = Live("SomAoClicar").A("components")[0].S("id");
            var data = await session.MonitorReadAsync("SomAoClicar", id);
            return data.Objects("rows").Single(f => f.S("name") == "proximo").N("value");
        }
        double deadline = await NextSound();
        Check(session.Muted && deadline > 0.25, "Evento de som no modo mudo.");
        input.Clicks.Add("SomAoClicar");
        await session.TickAsync(29, input);
        Check(Live("LuzPorSinal")["light"].N("power") == 3.5, "O segundo clique deveria acender a luz.");
        Check(await NextSound() == deadline, "O intervalo de som não bloqueou cliques próximos.");
        Check(Live("Placar")["ui"].S("text") == "Pontos 7", "Placar da coleta.");
        var shot = session.Scene.Objects("entities").Single(e => e.S("name") == "Tiro");
        Check(Axis(shot.S("id"), 2) < -6, "Velocidade do projétil na direção frontal.");
        Check(Math.Abs(Axis("MovimentoLivre", 0) - 2) < 0.01, "Deslocamento do jogador.");
        Check(Math.Abs(Axis("PortaDeslizante", 1) - 1.5) < 0.01, "Abertura por clique.");
        Check(Math.Abs(Axis("PlataformaMovel", 0) - 1) < 0.06, "Percurso da plataforma.");
        Check(Math.Abs(Axis("OlharParaAlvo", 1, "rotation")) > 40, "Acompanhamento do alvo.");
        Check(session.State.S("message") == "Tempo esgotado", "Cronômetro.");
        Check(Math.Abs(Live("LuzPulsante")["light"].N("power") - 1.25) < 0.1, "Intensidade da luz.");
        input.Release(Keys.D);
        input.Release(Keys.F);
        input.Clicks.Add("SomAoClicar");
        input.Clicks.Add("PortaDeslizante");
        await session.TickAsync(30, input);
        Check(await NextSound() > deadline, "O som não foi liberado depois da espera.");
        Check(!session.Scene.Objects("entities").Any(e => e.S("name") == "Tiro"), "Remoção do projétil.");
        Check(Math.Abs(Axis("PortaDeslizante", 1)) < 0.01, "Fechamento da porta.");
        Check(Math.Abs(Axis("MovimentoLivre", 0) - 2) < 0.01, "Movimento depois de soltar D.");
        Check(errors.Count == 0, string.Join("\n", errors));
        Check(project.ToJsonString() == before, "A simulação alterou a cena original.");
        Console.WriteLine("Simulação • movimento, porta, plataforma, rotação, tempo, luz, coleta, placar, lançamento e som em modo mudo.");
    }

    static void Capture(ComponentTemplatesDialog panel, string? file = null)
    {
        using var bitmap = new Bitmap(panel.Width, panel.Height);
        panel.DrawToBitmap(bitmap, new Rectangle(0, 0, bitmap.Width, bitmap.Height));
        if (file != null && Environment.GetEnvironmentVariable("SOMNIUM_PANEL_PREVIEW") == "1")
            bitmap.Save(Path.GetFullPath("../panel-" + file + ".png"), ImageFormat.Png);
    }

    static void TestPanel(string root)
    {
        var project = Blank(root);
        var entity = new JsonObject { ["name"] = "Moeda dourada" };
        string before = project.ToJsonString();
        using var panel = new ComponentTemplatesDialog(project, entity)
        {
            TopLevel = false, FormBorderStyle = FormBorderStyle.None,
            ClientSize = new(1180, 780), Visible = true
        };
        panel.CreateControl();
        T Find<T>(string name) where T : Control => (T)panel.Controls.Find(name, true).Single();
        var field = Find<TextBox>("className");
        var search = Find<TextBox>("search");
        var category = Find<ComboBox>("category");
        var list = Find<DockSurface>("models");
        var preview = Find<DockSurface>("code");
        var guide = Find<DockSurface>("guide");
        var open = Find<Button>("open");
        Capture(panel, "templates");
        Check(field.Text == "ItemColetavel" && open.Enabled && list.Targets.Count == ComponentTemplates.All.Length, "Modelo inicial.");
        field.Text = "class";
        Check(!open.Enabled, "A janela permitiu um nome reservado.");
        field.Text = "MoedaDourada";
        Check(open.Enabled && preview.AccessibleDescription!.Contains("public class MoedaDourada "), "Prévia não atualizada.");
        list.Targets[1].Click!();
        Check(field.Text == "PortaDeslizante", "Seleção na lista.");
        list.Targets[0].Click!();
        Check(field.Text == "MoedaDourada", "Nome perdido ao alternar modelos.");
        search.Text = "impossível encontrar";
        Check(!open.Enabled && !field.Enabled, "Resultado vazio.");
        search.Text = "projetil";
        Check(field.Text == "Lancador", "Busca sem acentos.");
        search.Clear();
        category.SelectedItem = "Cena";
        Check(field.Text == "LuzPulsante", "Filtro de categoria.");
        category.SelectedIndex = 0;
        panel.ClientSize = panel.MinimumSize;
        Capture(panel, "templates-min");
        category.SelectedItem = "Eventos";
        Capture(panel, "events");
        Check(list.Targets.Count == 2 && field.Text == "Interruptor", "Modelos da categoria Eventos.");
        Check(preview.AccessibleDescription!.Contains("UnityEvent<bool>"), "Prévia do evento.");
        search.Text = "BroadcastMessage";
        Check(field.Text == "LuzPorSinal", "Busca pelo método de mensagem.");
        search.Clear();
        category.SelectedIndex = 0;
        search.Text = "Lancador";
        Capture(panel);
        preview.Wheel!(500, Point.Empty);
        guide.Wheel!(500, Point.Empty);
        Check(preview.Offset > 0 && guide.Offset > 0, "Rolagem do código ou dos requisitos.");
        Capture(panel);
        search.Text = "ItemColetavel";
        open.PerformClick();
        Check(panel.DialogResult == DialogResult.OK && panel.Chosen?.Name == "MoedaDourada.cs" &&
            panel.Chosen.Code.Contains("public class MoedaDourada "), "Entrega ao editor de código.");
        Check(before == project.ToJsonString(), "A galeria modificou o projeto antes de aplicar.");
        var file = panel.Chosen!;
        using var workbench = new ScriptWorkbench([file], file.Id, true, entity.S("name"), null,
            (updates, analysis, disk) =>
            {
                Check(!disk, "Salvar sem pedido.");
                ScriptWorkspace.Apply(project, updates);
                Studio.AttachTemplateForTest(entity, project.Item("scripts", file.Id)!);
                return true;
            }, _ => { })
        {
            TopLevel = false, FormBorderStyle = FormBorderStyle.None, Visible = true
        };
        workbench.CreateControl();
        var buffer = workbench.Controls.OfType<Panel>().SelectMany(c => c.Controls.OfType<ScriptCodeBox>()).Single();
        Check(buffer.Text == file.Code, "Texto transferido ao editor C#.");
        buffer.LoadSource(buffer.Text.Replace("int pontos = 1;", "int pontos = 3;"));
        workbench.Controls.OfType<Panel>().SelectMany(c => c.Controls.OfType<Button>())
            .Single(b => b.Text == "Aplicar").PerformClick();
        Check(project.Item("scripts", file.Id).S("code").Contains("int pontos = 3;") &&
            entity.A("components").Single().S("script") == file.Id, "Aplicação do texto editado.");
        string applied = project.ToJsonString();
        using var second = new ComponentTemplatesDialog(project, null)
        {
            TopLevel = false, FormBorderStyle = FormBorderStyle.None, Visible = true
        };
        second.CreateControl();
        var next = (TextBox)second.Controls.Find("className", true).Single();
        var ready = (Button)second.Controls.Find("open", true).Single();
        string status = second.Controls.Find("status", true).Single().Text;
        Check(status.Contains("pasta Scripts") && !status.Contains("objeto selecionado"), "Destino sem objeto. " + status);
        next.Text = "moedadourada";
        Check(!ready.Enabled, "A galeria aceitou nome duplicado.");
        next.Text = new string('A', 80);
        Check(ready.Enabled, "Nome no limite permitido.");
        Capture(second);
        ((Button)second.Controls.Find("cancel", true).Single()).PerformClick();
        Check(second.DialogResult == DialogResult.Cancel && second.Chosen == null && applied == project.ToJsonString(),
            "Cancelar alterou o projeto ou criou um arquivo.");
        Console.WriteLine("Galeria • prévia, seleção, busca, categorias, nomes, rolagem, edição, aplicação e vínculo.");
    }

    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        TestNames();
        TestSignalCompletion();
        TestPanel(args[0]);
        Task.Run(() => CompileAndPlay(args[0])).GetAwaiter().GetResult();
    }
}
