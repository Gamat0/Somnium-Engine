// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    Action<ContextMenuStrip>? verifyEventMenu;
    Action<List<(string, Action)>>? verifyCallsMenu;

    // --event-checks recebe a cena Eventos.somnium. Interaja com os mesmos
    // alvos de ponteiro do editor, sem enviar teclas ao computador do usuário.
    async Task VerifyEventInspector(string path)
    {
        var results = new List<string>();
        void Check(bool ok, string label) { Expect(ok, label); results.Add(label); }
        ClientSize = new Size(1512, 944);
        LoadProject(Read(path));
        ResetAnalyzer();
        using var session = new NativeSession();
        var analysis = await ScriptAnalysis.Analyze(session, ScriptSnapshot());
        Expect(analysis.Success, string.Join(Environment.NewLine, analysis.Issues));
        AcceptAnalysis(analysis, false);
        Check(analysis.NativeMethods?.Count >= 9, "Catálogo de métodos nativos");
        JsonObject Find(string label) => scene.Objects("entities").Single(o => o.S("name") == label);
        JsonObject Script() => Find("Botão Âmbar").Objects("components").Single();
        JsonArray Calls() => Script()["events"]!["aoAlternar"]!.AsArray();
        void SelectEmitter()
        {
            PickEntity(Find("Botão Âmbar").S("id"));
            SetSections(false, "component-" + Script().S("id"));
            details.Offset = 0;
            DrawFrame();
        }
        static void Paint(DockSurface panel, string? output = null)
        {
            using var bitmap = new Bitmap(panel.Width, panel.Height);
            panel.DrawToBitmap(bitmap, panel.ClientRectangle);
            if (output != null) bitmap.Save(output, ImageFormat.Png);
        }
        static Point Center(Rectangle r) => new(r.Left + r.Width / 2, r.Top + r.Height / 2);
        Hit ControlAt(string tip)
        {
            Paint(details);
            return details.Targets.LastOrDefault(t => t.Tip.StartsWith(tip, StringComparison.Ordinal)) ??
                throw new InvalidDataException("Faltou " + tip + " em " + string.Join(", ", details.Targets.Select(t => t.Tip)));
        }
        void Press(string tip) => details.Exercise(Center(ControlAt(tip).Area));
        void DragObject(string label, string tip)
        {
            var dest = left.PointToClient(details.PointToScreen(Center(ControlAt(tip).Area)));
            var item = Find(label);
            folded.Remove(item.S("parent")); RebuildTree();
            int index = hierarchy.FindIndex(row => row.obj == item);
            Expect(index >= 0, "Objeto visível na árvore " + label);
            left.Offset = Math.Max(0, (index - 4) * TreeRow);
            Paint(left);
            var row = left.Targets.Last(t => t.Tip.StartsWith(label, StringComparison.Ordinal) && t.Slide != null);
            left.Exercise(Center(row.Area), dest);
        }
        void Choose(string group, string method, string mode, int index = 4)
        {
            bool picked = false;
            verifyEventMenu = menu =>
            {
                var options = menu.Items.OfType<ToolStripMenuItem>().Single(i => i.Text == group).DropDownItems;
                var item = options.OfType<ToolStripMenuItem>().Single(i =>
                    i.Tag is ScriptEvents.Method action && action.Name == method && action.Mode == mode);
                item.PerformClick(); picked = true;
            };
            try { Press("Função " + index); }
            finally { verifyEventMenu = null; }
            Expect(picked, "Menu de funções de " + group);
        }
        SelectEmitter();
        string before = project.ToJsonString();
        Paint(details, Path.Combine(test!, "inspetor.png"));
        WindowShot("editor-eventos");
        Check(before == project.ToJsonString(), "Exibir o Inspetor preserva o documento");
        inspectorFilter.Text = "aoAlternar";
        Check(ControlAt("Adicionar vínculo a aoAlternar").Click != null, "Filtrar pelo nome de um evento");
        inspectorFilter.Clear();
        SelectEmitter();
        var otherId = Find("Botão Turquesa").S("id");
        var buttonId = Find("Botão Âmbar").S("id");
        PickManyFromViewport([otherId, buttonId], false);
        JsonArray OtherCalls() => Find("Botão Turquesa").A("components")[0]!["events"]!["aoAlternar"]!.AsArray();
        string LocalReferences() => string.Join(";", Calls().Concat(OtherCalls()).Select(c => c.S("target") + "/" + c.S("component")));
        string links = LocalReferences();
        Press("Argumento 3");
        Check(activeField?.Text == "—", "A seleção múltipla sinaliza argumentos divergentes");
        activeField!.Text = "Texto comum";
        details.Focus();
        if (activeField != null) view.Focus();
        Check(Calls()[2].S("argument") == "Texto comum" && OtherCalls()[2].S("argument") == "Texto comum" &&
            LocalReferences() == links, "Editar o argumento comum preserva os destinos individuais");
        History(false);
        Check(Calls()[2].S("argument") != OtherCalls()[2].S("argument") && LocalReferences() == links,
            "Desfazer da edição múltipla em um passo");
        SelectEmitter();
        Press("Adicionar vínculo a aoAlternar");
        Check(Calls().Count == 4 && Calls()[3].S("state") == "RuntimeOnly", "Novo vínculo com estado padrão");
        DragObject("Luz Âmbar", "Objeto de destino 4");
        Check(Calls()[3].S("target") == Find("Luz Âmbar").S("id") && ActiveEntity == Find("Botão Âmbar"),
            "Soltar um objeto da Hierarquia mantém o emissor selecionado");
        Choose("LuzPorSinal", "DefinirLuz", "dynamic");
        Check(Calls()[3].S("component") == Find("Luz Âmbar").A("components")[0].S("id"), "Seleção dinâmica de script por instância");
        Choose("Light", "set_intensity", "float");
        Press("Argumento 4");
        activeField!.Text = "0,0000003"; details.Focus();
        if (activeField != null) view.Focus();
        Check(Calls()[3].N("argument") is > 0 and < 0.000001, "Valor fixo pequeno preserva a precisão de um float");
        Choose("Light", "set_enabled", "bool");
        Press("Argumento 4");
        Check(Calls()[3].B("argument") && Calls()[3].S("component") == "$Light", "Argumento fixo no componente de luz");
        string old = Calls().ToJsonString();
        int edits = undo.Count;
        var start = ControlAt("Arraste para reordenar o vínculo 4");
        var end = ControlAt("Arraste para reordenar o vínculo 2");
        details.Exercise(Center(start.Area), Center(end.Area));
        Check(Calls()[1].S("component") == "$Light" && undo.Count == edits + 1, "Reordenação gera um único Desfazer");
        History(false);
        Check(Calls().ToJsonString() == old, "Desfazer restaura a ordem");
        History(true);
        Check(Calls()[1].S("component") == "$Light", "Refazer restaura o arraste");
        SelectEmitter();
        Press("Subir vínculo");
        Check(Calls()[0].S("component") == "$Light", "Subir pela barra de ferramentas");
        Press("Remover vínculo de aoAlternar");
        Check(Calls().Count == 3 && Calls()[0].S("method") == "DefinirLuz", "Remoção preserva as outras funções");
        Press("Adicionar vínculo a aoAlternar");
        DragObject("Título", "Objeto de destino 4");
        Choose("UIElement", "set_text", "string");
        Press("Argumento 4");
        activeField!.Text = "Sinal recebido";
        details.Focus();
        if (activeField != null) view.Focus();
        Check(Calls()[3].S("argument") == "Sinal recebido", "Campo de texto editado no Inspetor");
        var via = UsageLinks(Find("Botão Âmbar"), new("entities", Find("Título").S("id"), "", ""), []).ToList();
        Check(via.Contains("Evento C# · aoAlternar"), "Referências na cena localizam o evento");
        string persisted = Calls().ToJsonString();
        void MenuAction(string name)
        {
            verifyCallsMenu = actions => actions.Single(a => a.Item1 == name).Item2();
            try { Press("Opções de aoAlternar"); }
            finally { verifyCallsMenu = null; }
        }
        MenuAction("Copiar chamadas");
        MenuAction("Colar no fim");
        Check(Calls().Count == 8 && Enumerable.Range(0,4).All(i => JsonNode.DeepEquals(Calls()[i], Calls()[i+4])),
            "Colar acrescenta as chamadas em ordem com alvos e argumentos");
        History(false); SelectEmitter();
        Check(Calls().ToJsonString() == persisted, "Uma operação desfaz toda a colagem");
        MenuAction("Desligar todas");
        Check(Calls().All(r => r.S("state") == "Off"), "Desligar todas preserva a lista");
        MenuAction("Ativar desligadas na partida");
        Check(Calls().All(r => r.S("state") == "RuntimeOnly"), "Reativação em lote");
        History(false); History(false); SelectEmitter();
        Check(Calls().ToJsonString() == persisted, "Desfazer recupera os estados das chamadas");
        string destination = Path.Combine(test!, "Gravado.somnium");
        SaveTo(destination);
        var restored = await session.ValidateAsync(Read(destination));
        LoadProject(restored);
        Check(JsonNode.DeepEquals(Calls(), JsonNode.Parse(persisted)), "Salvar, validar e reabrir mantém todos os vínculos");
        string folder = Path.Combine(test!, "Projeto em pasta-" + Id());
        SaveTree(new ProjectTree(folder));
        var tree = new ProjectTree(folder);
        Check(JsonNode.DeepEquals(project, tree.ReadProject()), "Salvar em pasta e reabrir preserva todos os vínculos");
        if (Array.IndexOf(args, "--event-export") is int export && export >= 0)
        {
            await PublishGame(args[export + 1]);
            var exported = Read(Path.Combine(args[export + 1], "Jogo.json"));
            Check(exported["scripts"]?["nativeMethods"] == null && !exported["project"].Objects("scripts").Any(c => c.S("code") != "") &&
                exported["project"].Objects("scenes").SelectMany(o => o.Objects("entities")).Any(o => o.S("id") == buttonId &&
                JsonNode.DeepEquals(o.A("components")[0]!["events"]!["aoAlternar"], Calls())),
                "Exportar preserva vínculos e remove metadados de autoria e código-fonte");
        }
        LoadProject(Read(destination));
        SelectEmitter();
        // Faz uma cópia descartável com o receptor dentro do ramo do emissor.
        var child = Find("Luz Âmbar");
        string receiverId = child.S("id");
        child["parent"] = ActiveEntity.S("id");
        RebuildTree(); Duplicate();
        var clone = ActiveEntity!;
        var newChild = scene.Objects("entities").Single(o => o.S("parent") == clone.S("id") && o.S("name") == "Luz Âmbar");
        var cloneCall = clone.A("components")[0]!["events"]!["aoAlternar"]![0]!;
        Check(newChild.S("id") != receiverId && cloneCall.S("target") == newChild.S("id") &&
            cloneCall.S("component") == newChild.A("components")[0].S("id"), "Duplicar remapeia o destino e o componente C#");
        LoadProject(Read(destination));
        var button = Find("Botão Âmbar");
        var origin = Script();
        var sibling = Find("Luz Âmbar").A("components")[0]!.DeepClone().AsObject();
        sibling["id"] = Id();
        button.A("components").Add(sibling);
        origin["events"]!["aoAlternar"] = new JsonArray(
            new JsonObject { ["target"] = buttonId, ["component"] = sibling.S("id"), ["method"] = "DefinirLuz",
                ["mode"] = "dynamic", ["state"] = "RuntimeOnly" },
            new JsonObject { ["target"] = buttonId, ["component"] = origin.S("id"), ["method"] = "Receber",
                ["mode"] = "GameObject", ["argument"] = buttonId, ["state"] = "Off" },
            new JsonObject { ["target"] = buttonId, ["component"] = "$UIElement", ["method"] = "set_text",
                ["mode"] = "string", ["argument"] = buttonId, ["state"] = "Off" });
        CopyComponent(button, "components", origin);
        var clipboard = componentData!;
        string prior = project.ToJsonString();
        bool blocked = false;
        try { await PasteComponents(clipboard with { Scene = Id() }, [otherId]); }
        catch (InvalidDataException ex) when (ex.Message.Contains("outra cena")) { blocked = true; }
        Check(blocked && prior == project.ToJsonString(), "Colar entre cenas rejeita o receptor externo sem alterar o projeto");
        await PasteComponents(clipboard, [otherId, receiverId]);
        foreach (var name in new[] { "Botão Turquesa", "Luz Âmbar" })
        {
            var recipient = Find(name);
            var pasted = recipient.Objects("components").Last();
            var rows = pasted["events"]!["aoAlternar"]!;
            Check(rows[0].S("target") == buttonId && rows[0].S("component") == sibling.S("id") &&
                rows[1].S("target") == recipient.S("id") && rows[1].S("component") == pasted.S("id") &&
                rows[1].S("argument") == recipient.S("id") && rows[2].S("argument") == buttonId &&
                rows[2].S("target") == (recipient["ui"] != null ? otherId : buttonId),
                "Colar o emissor conserva receptores externos, texto e referências locais em " + name);
        }
        componentData = null;
        LoadProject(Read(destination));
        SelectEmitter();
        var original = project.ToJsonString();
        immersive = true; LayoutEditor();
        await StartGame();
        var playback = game!;
        playback.Muted = true;
        var errors = new List<string>();
        playback.Log += (line, error) => { if (error) errors.Add(line); };
        Expect(playback.State.S("kernel") == "C++ x64", "Núcleo x64");
        await playback.TickAsync(2, input);
        JsonObject Live(string name) => playback.Scene.Objects("entities").Single(e => e.S("name") == name);
        Check(Live("Título")["ui"].S("text") == "Sinal recebido", "A partida executa o vínculo salvo");
        foreach (string color in new[] { "Âmbar", "Turquesa", "Violeta" })
        {
            var key = "Luz " + color;
            input.Clicks.Add(Live("Botão " + color).S("id"));
            await playback.TickAsync(2, input);
            Check(Live(key)["light"].N("power") == 0 && Live("Botão " + color)["ui"].S("text").Contains("apagada"),
                "Botão controla a luz e o brilho " + color);
            input.Clicks.Add(Live("Prisma " + color).S("id"));
            await playback.TickAsync(2, input);
            Check(Live(key)["light"].N("power") == 6, "Prisma reacende " + color);
        }
        input.Clicks.Add(Live("Emitir pulso").S("id"));
        await playback.TickAsync(36, input);
        DrawFrame(); CheckShot("pulso");
        Check(Live("Título")["ui"].S("text") == "Pulso de luz" &&
            playback.Scene.Objects("entities").Count(e => e.S("name") == "Modelo de faísca(Clone)" && e.B("active")) == 12,
            "Evento sem argumentos e texto fixo no pulso");
        Expect(errors.Count == 0, string.Join(Environment.NewLine, errors));
        Stop();
        Check(project.ToJsonString() == original, "Parar a partida preserva o projeto");
        LoadProject(Read(path));
        foreach (var name in new[] { "Botão Âmbar", "Botão Turquesa" }) Find(name).Remove("components");
        var taken = new ScriptSource(Id(), ClickClass + ".cs",
            "using Somnium; public class EventoDeClique : SomniumBehaviour { public int reservado; }");
        project.A("scripts").Add(taken.ToJson());
        int scripts = project.A("scripts").Count;
        PickManyFromViewport([otherId, buttonId], false);
        SetSections(false, "ui");
        Press("Adicionar evento de clique (C#)");
        Check(project.A("scripts").Count == scripts + 1 && project.Objects("scripts").Last().S("name") == ClickClass + "2.cs"
            && Find("Botão Turquesa").A("components")[0].S("script") == Script().S("script") &&
            project.Item("scripts", taken.Id).S("code") == taken.Code, "Botões compartilham um emissor e preservam um script homônimo");
        History(false);
        Check(project.A("scripts").Count == scripts && Find("Botão Âmbar").A("components").Count == 0 &&
            Find("Botão Turquesa").A("components").Count == 0, "Desfazer remove o emissor e os dois componentes");
        History(true);
        ResetAnalyzer();
        var clicks = await ScriptAnalysis.Analyze(session, ScriptSnapshot());
        Expect(clicks.Success, string.Join(Environment.NewLine, clicks.Issues));
        AcceptAnalysis(clicks, false);
        SelectEmitter();
        Press("Adicionar vínculo a aoClicar");
        DragObject("Luz Âmbar", "Objeto de destino 1");
        Choose("Light", "set_enabled", "bool", 1);
        Paint(details, Path.Combine(test!, "clique.png"));
        Check(Script()["events"]!["aoClicar"]![0].S("method") == "set_enabled" &&
            Find("Botão Turquesa").A("components")[0]!["events"] == null, "A lista de cliques pertence a cada instância");
        await StartGame();
        input.Clicks.Add(buttonId);
        await game!.TickAsync(2, input);
        Check(!game.Scene.Item("entities", Find("Luz Âmbar").S("id"))!["light"].B("enabled", true),
            "O botão executa uma função de luz sem digitar código");
        Stop();
        File.WriteAllLines(Path.Combine(test!, "resultado.txt"), results);
    }

    async Task VerifyExportedEvents()
    {
        await OpenGame();
        var live = game!;
        live.Muted = true;
        await live.TickAsync(2, input);
        JsonObject Find(string name) => live.Scene.Objects("entities").Single(o => o.S("name") == name);
        Expect(Find("Título")["ui"].S("text") == "Sinal recebido", "Texto fixo exportado");
        input.Clicks.Add(Find("Botão Âmbar").S("id"));
        await live.TickAsync(2, input);
        Expect(Find("Luz Âmbar")["light"].N("power") == 0, "Sinal dinâmico exportado");
        input.Clicks.Add(Find("Emitir pulso").S("id"));
        await live.TickAsync(36, input);
        bool exchanged = args.Contains("--web-roundtrip");
        Expect(Find("Título")["ui"].S("text") == (exchanged ? "Pulso confirmado" : "Pulso de luz"), "Evento sem argumentos exportado");
        DrawFrame(); CheckShot("jogo-exportado");
        if (exchanged) File.WriteAllText(Path.Combine(test!, "intercambio.txt"), "Eventos de Windows e web executados juntos no Player x64.");
        else File.WriteAllText(Path.Combine(test!, "jogo.txt"), "Texto fixo, evento dinâmico e evento sem parâmetros no Player x64.");
    }
}
