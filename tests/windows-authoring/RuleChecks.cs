// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal static partial class AuthoringChecks
{
    static async Task CheckRuleRuntime(string baseDir, JsonObject p)
    {
        string runtime = Path.Combine(baseDir, "Runtime");
        int count = 0;
        foreach (string mode in new[] { "archipelago", "boreal", "doors", "prism", "stars" })
        {
            var sample = Read(Path.Combine(baseDir, "Library", mode + ".somnium"));
            foreach (var scene in sample.Objects("scenes"))
                foreach (var entity in scene.Objects("entities").Where(e => e["rules"] != null))
                {
                    var document = new RuleBook(entity);
                    Verify(JsonNode.DeepEquals(document.Document, entity.A("rules")), $"Importação de regras de {mode}");
                    foreach (var entry in document.Entries)
                    {
                        Verify(entry.Error(sample, scene) == null, $"Validação de regra em {mode}");
                        count++;
                    }
                }
        }
        Console.WriteLine($"OK leitura e validação de {count} regras nos projetos de exemplo");
        var sc = First(p);
        var obj = Entity(sc, "Controlador de eventos");
        string id = obj.S("id");
        var file = p.Objects("prefabs").First();
        var baseRule = new RuleEntry("start", "", "add", "", "1", true);
        var book = new RuleBook(obj);
        Verify(book.Current == null && !book.Modified, "Lista de regras inicial");
        book.Add(baseRule);
        book.Edit(baseRule with { Value = "12" }, "value");
        book.Edit(baseRule with { Value = "123" }, "value");
        book.History(false);
        Verify(book.Current == baseRule, "Agrupamento de digitação");
        book.History(true);
        Verify(book.Current!.Value == "123", "Histórico de regra");
        book.Add(baseRule.WithAction("color"));
        book.Move(-1);
        Verify(book.Selected == 0 && book.Current.Action == "color", "Reordenar regra");
        book.Remove();
        book.Remove();
        Verify(!book.Modified && book.Selected == -1, "Remover todas as regras");
        for (int k = 0; k < 205; ++k) book.Add(baseRule);
        Verify(book.Entries.Count == 200, "Limite de regras");
        foreach (string when in RuleCatalog.Events.Keys)
            foreach (string action in RuleCatalog.Actions.Keys)
            {
                var sample = baseRule.WithEvent(when).WithAction(action);
                if (action == "spawn") sample = sample with { Target = file.S("id") };
                if (action == "scene") sample = sample with { Target = sc.S("id") };
                Verify(sample.Error(p, sc) == null && RuleEntry.Read(sample.Write()) == sample, $"Combinação {when} / {action}");
            }
        foreach (var invalid in new[] {
            baseRule.WithAction("spawn"), baseRule.WithAction("scene"),
            baseRule.WithEvent("key") with { Test = "" },
            baseRule.WithEvent("timer") with { Test = "-1" },
            baseRule.WithAction("color") with { Value = "#no" },
            baseRule.WithAction("set") with { Value = "score=1" },
            baseRule.WithAction("velocity") with { Value = "0 9 2 5" },
            baseRule.WithAction("toggle") with { Target = file.S("id") }
        }) Verify(invalid.Error(p, sc) != null, $"Validação de {invalid}");
        Console.WriteLine("OK 8 eventos × 18 ações, entradas inválidas, limites, ordem e histórico local");

        var click = new RuleEntry("click", "", "add", "", "2", true);
        var key = new RuleEntry("key", "jump", "add", "", "3", true);
        var timer = new RuleEntry("timer", "0.05", "add", "", "1", false);
        var score = new RuleEntry("score", "5", "color", "", "#AABBCC", true);
        var flag = new RuleEntry("click", "", "set", "", "moedas=17", true);
        var message = new RuleEntry("click", "", "message", "", "Total {moedas}", true);
        obj["rules"] = new JsonArray(click.Write(), key.Write(), timer.Write(), score.Write(), flag.Write(), message.Write());
        File.WriteAllText("Rules.somnium", p.ToJsonString());
        var restored = Read("Rules.somnium");
        using (var player = new NativeSession(runtime) { Muted = true })
        {
            await player.StartAsync(restored);
            var input = new GameInput();
            input.Clicks.Add(id);
            await player.TickAsync(1, input);
            Near(player.State.N("score"), 2, "Evento de clique");
            Verify(player.State.S("message") == "Total 17", "Ordem das ações no jogo");
            input.Clicks.Add(id);
            input.Press(Keys.Space);
            await player.TickAsync(1, input);
            Near(player.State.N("score"), 5, "Mapeamento do projeto e disparo único");
            Verify(Get(player.Scene, id)["mesh"].S("color") == "#AABBCC", "Condição de pontuação no jogo");
            input.Release(Keys.Space);
            await player.TickAsync(5, input);
            Near(player.State.N("score"), 7, "Dois intervalos no jogo");
        }
        Console.WriteLine("OK eventos reais por clique, ação de entrada, pontos e intervalo após reabrir o projeto");

        obj["script"] = new JsonObject { ["code"] = "error('A prévia não deve executar scripts')" };
        obj["components"] = new JsonArray(new JsonObject { ["script"] = "missing" });
        var original = p.ToJsonString();
        Task<RulesPreview.Result> Run(RuleEntry entry) => RulesPreview.Run(p, sc, obj, entry, CancellationToken.None, runtime);
        Near((await Run(click)).Score, 2, "Preview de clique");
        Near((await Run(key)).Score, 3, "Preview de tecla");
        Near((await Run(timer)).Score, 1, "Preview de temporizador");
        var tint = await Run(score);
        Verify(tint.Fired && tint.Effect.Contains("#AABBCC"), "Preview de cor");
        Verify((await Run(flag)).Effect == "moedas = 17", "Preview de variável");
        var isolated = await Run(baseRule.WithEvent("exit"));
        Verify(isolated.Mode.StartsWith("Ação isolada") && isolated.Score == 1, "Ação isolada de contato");
        var spawn = await Run(baseRule.WithAction("spawn") with { Target = file.S("id") });
        Verify(spawn.Fired && spawn.Effect.EndsWith((sc.A("entities").Count + 2).ToString()), spawn.Effect);
        Verify((await Run(baseRule.WithAction("destroy"))).Effect == "Objeto removido.", "Ação destrutiva isolada");
        Verify(original == p.ToJsonString(), "O teste de regra alterou o projeto.");
        Console.WriteLine("OK simulações de regras em sessões isoladas sem executar scripts ou editar o documento");
    }

    static void CheckRuleWindow(JsonObject project, JsonObject scene, JsonObject obj)
    {
        string original = project.ToJsonString();
        using var win = new RulesEditor(project, scene, obj, null)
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
        Verify(original == project.ToJsonString(), "O editor alterou o documento antes de aplicar.");
        Console.WriteLine("OK janela de regras, copiar, colar, validar destinos e editar números em pt-BR");
    }
}

internal sealed partial class RulesEditor
{
    public void CheckWindow()
    {
        AuthoringChecks.Verify(!Modified && empty.Visible && !remove.Enabled, "Estado inicial");
        add.PerformClick();
        AuthoringChecks.Verify(Modified && !empty.Visible && detail.Visible && value.Visible, "Inserir regra");
        value.Text = "Bem-vindo à oficina";
        copy.PerformClick();
        paste.PerformClick();
        AuthoringChecks.Verify(book.Entries.Count == 2 && book.Current?.Value == "Bem-vindo à oficina", "Copiar e colar");
        Choose(when, "timer");
        test.Text = "0,35";
        AuthoringChecks.Verify(book.Current?.Test == "0.35", "Intervalo com vírgula");
        Choose(action, "spawn");
        AuthoringChecks.Verify(destination.Visible && !simulate.Enabled, "Destino obrigatório");
        Choose(destination, project.Objects("prefabs").First().S("id"));
        AuthoringChecks.Verify(simulate.Enabled && !value.Visible, "Prefab selecionado");
        up.PerformClick();
        AuthoringChecks.Verify(book.Selected == 0 && book.Current?.Action == "spawn", "Subir");
        undo.PerformClick();
        AuthoringChecks.Verify(book.Selected == 1 && book.Current?.Action == "spawn", "Desfazer");
        template.SelectedIndex = 3;
        add.PerformClick();
        template.SelectedIndex = 6;
        add.PerformClick();
        Choose(action, "move");
        value.Text = "2 1.5 0";
        AuthoringChecks.Verify(book.Current?.Action == "move" && test.Visible && grab.Visible, "Evento de tecla");
        grab.PerformClick();
        CaptureKey(Keys.F);
        AuthoringChecks.Verify(book.Current?.Test == "KeyF", "Captura de tecla");
        using var screenshot = new Bitmap(Width, Height);
        DrawToBitmap(screenshot, new Rectangle(Point.Empty, Size));
        screenshot.Save("Rules.png", ImageFormat.Png);
        Console.WriteLine(Path.GetFullPath("Rules.png"));
    }
}
