// SPDX-License-Identifier: MIT
using static Somnium.Windows.PanelChecks;

namespace Somnium.Windows;

internal static class SettingsChecks
{
    static void CheckScenePhysics(JsonObject source, NativeSession session)
    {
        var scene = source.Objects("scenes").First();
        bool flat = scene.S("mode") == "2D";
        scene["gravityX"] = -4;
        if (!flat) scene["gravityZ"] = 2.25;
        else scene[PhysicsScene.Speed] = (double)float.MaxValue;
        var original = source.ToJsonString();
        using var panel = new SettingsDialog(source, scene.S("id"));
        Prepare(panel);
        panel.SelectCategory("physics");
        panel.ClientSize = new Size(918, 556);
        Draw(panel, flat ? "settings-physics-2d" : "settings-physics-3d");
        Check(!panel.Model.Changed && Child<NumericUpDown>(panel, "gravityX").Value == -4 &&
            Child<NumericUpDown>(panel, "gravity").Value == -9.81m, "O painel lê a gravidade sem modificar a cena.");
        Check((panel.Controls.Find("gravityZ", true).Length == 0) == flat, "Eixo Z somente na cena 3D.");
        var draft = panel.Model.Scene;
        if (flat)
        {
            var limit = Child<CheckBox>(panel, "limitTranslation");
            var speed = Child<TextBox>(panel, PhysicsScene.Speed);
            Check(limit.Checked && draft.N(PhysicsScene.Speed) == (double)float.MaxValue,
                "Limite importado maior que o intervalo decimal.");
            speed.Text = "0";
            Check(draft.N(PhysicsScene.Speed) == (double)float.MaxValue, "Zero não representa ausência do limite.");
            speed.Text = "1,25e1";
            limit.Checked = false;
            Check(!draft.ContainsKey(PhysicsScene.Speed) && !speed.Enabled, "Remover o limite da cena 2D.");
            panel.SelectCategory("general");
            panel.SelectCategory("physics");
            Child<CheckBox>(panel, "limitTranslation").Checked = true;
            Check(draft.N(PhysicsScene.Speed) == 12.5 && Tips.GetToolTip(Child<TextBox>(panel, PhysicsScene.Speed))!
                .Contains("750 m/s"), "Limite por passo e equivalência a 60 Hz após trocar de painel.");
        }
        else Check(panel.Controls.Find("limitTranslation", true).Length == 0, "Sem limite de translação 2D na cena 3D.");
        void Preset(string caption) => panel.Controls.OfType<Panel>().SelectMany(p => p.Controls.OfType<Button>())
            .Single(b => b.Text == caption).PerformClick();
        Preset("Sem gravidade");
        Check(draft.N("gravityX") == 0 && draft.N("gravity") == 0 && draft.N("gravityZ") == 0,
            "Desativar a gravidade zera todos os eixos.");
        Preset("Terra (−9,81)");
        Child<NumericUpDown>(panel, "gravityX").Value = -3.25m;
        if (!flat) Child<NumericUpDown>(panel, "gravityZ").Value = 1.5m;
        var approved = panel.Model.Validate(session).GetAwaiter().GetResult().Objects("scenes").First();
        Check(approved.N("gravityX") == -3.25 && approved.N("gravity") == -9.81 &&
            (flat ? approved.N(PhysicsScene.Speed) == 12.5 && !approved.ContainsKey("gravityZ") : approved.N("gravityZ") == 1.5),
            "Os parâmetros da cena sobrevivem à validação.");
        Check(source.ToJsonString() == original, "A janela de configurações só modifica a cópia.");
        Console.WriteLine($"OK configurações de física {scene.S("mode")}, atalhos e persistência");
    }

    [STAThread]
    public static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        WindowsFormsSynchronizationContext.AutoInstall = false;
        using var session = new NativeSession { Muted = true };
        JsonObject ReadProject(string key) => Read(Path.Combine(args[0], "build/d3d12/Library", key + ".somnium"));
        CheckScenePhysics(ReadProject("flat"), session);
        CheckScenePhysics(ReadProject("space"), session);
        var old = ReadProject("space");
        var axes = new SettingsModel(old, old.S("start"));
        Check(!axes.Changed && axes.Axes.Count == 0 && !axes.Draft.ContainsKey("inputAxes"), "Eixos antigos sem migração.");
        int firstAxis = axes.AddAxis();
        var keys = axes.Axes[firstAxis]!.AsObject();
        Check(keys.N("gravity") == 3 && keys.N("dead") == .001 && keys.N("sensitivity") == 3 && keys.B("snap"),
            "Resposta inicial de botões.");
        keys["name"] = "Horizontal";
        keys["positiveButton"] = "d";
        keys["negativeButton"] = "KeyA";
        keys["altNegativeButton"] = "left shift";
        keys["altPositiveButton"] = "joystick 1 button 0";
        int copy = axes.AddAxis(duplicate: firstAxis);
        axes.SetAxisType(copy, "joystick");
        var stick = axes.Axes[copy]!.AsObject();
        Check(keys.S("type") == "buttons" && stick.N("dead") == .19 && stick.N("sensitivity") == 1 &&
            !stick.B("snap") && stick.S("name") == "Horizontal" && axes.AxisError() == null, "Eixos homônimos independentes.");
        stick["axis"] = 27;
        stick["joyNum"] = 8;
        Check(axes.AxisError() == null, "Limites de controle e canal.");
        foreach (var (field, invalidValue) in new (string, JsonNode)[]
            { ("axis", 28), ("axis", 1.5), ("joyNum", 9), ("dead", 1.1), ("gravity", -1), ("sensitivity", 10001),
              ("snap", "false"), ("name", " X"), ("name", ""), ("positiveButton", "KeyD\n"),
              ("descriptiveName", new string('a', 129)) })
        {
            var previous = stick[field];
            stick[field] = invalidValue;
            Check(axes.AxisError()?.Row == copy, "Campo inválido aceito em " + field);
            stick[field] = previous;
        }
        axes.SetAxisType(copy, "mouse");
        Check(stick.N("dead") == 0 && stick.N("sensitivity") == .1 && stick.N("axis") == 0, "Troca para mouse.");
        stick["axis"] = 4;
        Check(axes.AxisError()?.Row == copy, "Um quinto canal de mouse deveria ser rejeitado.");
        axes.RemoveAxis(copy);
        axes.RemoveAxis(firstAxis);
        Check(!axes.Changed, "Remover o último eixo devolve a estrutura original.");
        for (int i = 0; i < SettingsModel.AxisLimit; i++) axes.AddAxis("mouse");
        Check(axes.AxisError() == null, "256 eixos válidos.");
        Reject(() => axes.AddAxis());
        var input = new SettingsModel(old, old.S("start"));
        Check(!input.Changed && input.NamedActions.Count == 0 && !input.Draft.ContainsKey("inputActions"), "Projeto antigo.");
        int named = input.AddInputAction();
        var action = input.NamedActions[named]!.AsObject();
        action["name"] = "Esquiva";
        action["bindings"] = "KeyQ,Mouse3,pad:y,pad:rt";
        var accepted = input.Validate(session).GetAwaiter().GetResult();
        Check(accepted.A("inputActions")[0].S("name") == "Esquiva" &&
            accepted.A("inputActions")[0].S("bindings") == "KeyQ,Mouse3,pad:y,pad:rt", "Serialização da ação adicional.");
        int duplicate = input.AddInputAction();
        input.NamedActions[duplicate]!["name"] = "esquiva";
        Check(input.InputError()?.Row == duplicate, "Colisão de nomes de ação.");
        input.RemoveInputAction(duplicate);
        foreach (string reserved in new[] { "", "Jump", "fire1", "Use", "left", "Interact", "KeyQ", "Mouse0", "A,B" })
        {
            action["name"] = reserved;
            Check(input.InputError() != null, "Nome indevido aceito " + reserved);
            Reject(() => input.Validate(session).GetAwaiter().GetResult());
            Reject(() => session.ValidateAsync(input.Draft).GetAwaiter().GetResult());
        }
        action["name"] = "Ação rápida";
        foreach (string invalid in new[] { "Mouse5", "KeyQ,KeyQ", "KeyQ,,KeyB", "pad:unknown", "KeyQQ" })
        {
            action["bindings"] = invalid;
            Check(input.InputError() != null, "Código indevido aceito " + invalid);
            Reject(() => session.ValidateAsync(input.Draft).GetAwaiter().GetResult());
        }
        action["bindings"] = "KeyQ,Mouse4,pad:rb";
        Check(input.InputError() == null, "Ação com acento.");
        input.RemoveInputAction(named);
        Check(!input.Changed && !old.ContainsKey("inputActions"), "Remoção da última ação.");
        var game = new GameInput();
        game.ApplyButtons(0xFFFF, 128, 255);
        Check(game.Held.Count == 16 && game.Taps.SetEquals(game.Held), "Mapeamento dos 16 botões de controle.");
        game.Consume();
        game.ApplyButtons(0xFFFF, 127, 127);
        Check(game.Held.Count == 14 && !game.Held.Contains("pad:rt") && game.Taps.Count == 0, "Limiares dos gatilhos.");
        game.ApplyButtons(0, 0, 0);
        Check(game.Held.Count == 0, "Controle desconectado.");
        foreach (var (mask, code) in new[] { (0x1000,"pad:jump"), (0x2000,"pad:use"), (0x4000,"pad:fire"),
            (0x8000,"pad:y"), (0x0100,"pad:lb"), (0x0200,"pad:rb"), (0x40,"pad:ls"), (0x80,"pad:rs"),
            (0x10,"pad:start"), (0x20,"pad:back"), (1,"pad:up"), (2,"pad:down"), (4,"pad:left"), (8,"pad:right") })
        {
            game.ApplyButtons((ushort)mask, 0, 0);
            Check(game.Held.Single() == code, "Máscara de controle " + code);
        }
        MouseButtons[] buttons = [MouseButtons.Left, MouseButtons.Middle, MouseButtons.Right, MouseButtons.XButton1, MouseButtons.XButton2];
        for (int i = 0; i < buttons.Length; ++i)
            Check(GameInput.MouseCode(buttons[i]) == "Mouse" + i, "Botão de mouse " + i);
        Check(GameInput.MouseCode(MouseButtons.None) == null, "Mouse sem botão.");
        Check(SettingsModel.ToggleDevice("KeyW", "Mouse3") == "KeyW,Mouse3" &&
            SettingsModel.ToggleDevice("KeyW,Mouse3", "Mouse3") == "KeyW", "Ativar ou remover dispositivo.");
        foreach (var key in new[] { "prism", "doors", "stars", "archipelago", "boreal", "orbit" })
        {
            var source = ReadProject(key);
            var model = new SettingsModel(source, source.S("start"));
            Check(!model.Changed, "Projeto marcado ao abrir " + key);
            model.Draft["author"] = "Teste";
            model.Draft["width"] = 1080;
            model.Draft["height"] = 1920;
            model.Draft["volume"] = .67;
            model.Scene["gravity"] = -9.81;
            model.Scene["fog"] = .36;
            model.Inputs["jump"] = SettingsModel.AddBinding(model.Inputs.S("jump"), "KeyU");
            var valid = model.Validate(session).GetAwaiter().GetResult();
            Check(valid.N("width") == 1080 && valid.N("volume") == .67 &&
                valid.Item("scenes", source.S("start")).N("gravity") == -9.81 &&
                valid["input"].S("jump").Contains("KeyU"), "Configurações de " + key);
            Check(source.S("author") != "Teste" && model.Changed, "Isolamento de " + key);
            Console.WriteLine(key + "   configurações validadas");
        }

        var project = ReadProject("flat");
        var main = project.S("start");
        var second = ReadProject("space").A("scenes")[0]!.DeepClone().AsObject();
        project.A("scenes").Add(second);
        var settings = new SettingsModel(project, main);
        settings.SelectScene(second.S("id"));
        settings.Scene["gravity"] = 0;
        Check(settings.Draft.Item("scenes", main).N("gravity") != 0, "Física por cena");
        Reject(() => settings.RemoveLanguage(0));
        settings.AddKey();
        settings.SetCell(0, 0, "@boas_vindas");
        settings.SetCell(0, 1, "Olá!");
        int language = settings.AddLanguage("en-US");
        settings.SetCell(0, language + 1, "Hello!");
        settings.SetFallback(language);
        Check(settings.Cell(0, 1) == "Hello!" && settings.Cell(0, 2) == "Olá!" &&
            settings.Cell(0, 0) == "boas_vindas", "Reordenação de traduções");
        Reject(() => settings.AddLanguage("en-us"));
        Reject(() => settings.AddLanguage("../pt"));
        settings.AddKey();
        settings.SetCell(1, 0, "boas_vindas");
        Reject(() => settings.Validate(session).GetAwaiter().GetResult());
        settings.SetCell(1, 0, "saida");
        settings.SetCell(1, 1, "Bye,\n\"Alice\".");
        settings.SetCell(1, 2, "Até mais,\r\nAna!");
        var csv = SettingsCsv.Encode(settings.Table);
        var roundtrip = SettingsCsv.Merge(settings.Table, "\uFEFF" + csv);
        Check(JsonNode.DeepEquals(settings.Table, roundtrip.Table) && roundtrip.Replaced == 0, "CSV com vírgula, aspas, BOM e quebra de linha");
        var merged = SettingsCsv.Merge(settings.Table, "key,pt-BR,es,en-US\nsaida,,Adiós,Bye\nnovo,Mais,Más,More\n");
        Check(merged.Languages == 1 && merged.Keys == 1 && merged.Replaced == 1 && merged.Filled == 4 &&
            merged.Table.A("rows")[1].A("values")[1]!.ToString() == "Até mais,\r\nAna!" &&
            settings.Languages.Count == 2, "Mescla independente, ordem de idiomas e células vazias");
        Reject(() => SettingsCsv.Merge(settings.Table, "key,es\nrepetida,x\nrepetida,y"));
        Reject(() => SettingsCsv.Merge(settings.Table, "key,fr,fr"));
        Reject(() => SettingsCsv.Merge(settings.Table, "key,es\ninvalida,\"sem fechar"));
        Reject(() => SettingsCsv.Merge(settings.Table, "key,es\ninvalida,x,y"));
        settings.RemoveLanguage(1);
        var translated = settings.Validate(session).GetAwaiter().GetResult();
        Check(translated["translations"].A("locales").Count == 1 && settings.Cell(0, 1) == "Hello!",
            "Remoção de coluna sem deslocar valores");
        Check(SettingsModel.AddBinding("KeyA, KeyA", "KeyA") == "KeyA", "Teclas repetidas");
        settings.Inputs["jump"] = "KeyA";
        Check(settings.InputWarning().Contains("KeyA"), "Mesma tecla em duas ações");
        Check(SettingsDialog.Ratio(1920, 1080) == "16:9", "Proporção");

        using var panel = new SettingsDialog(project, main);
        Prepare(panel);
        var pages = new[] { "general", "resolution", "graphics", "audio", "physics", "input", "axes", "localization" };
        foreach (var key in pages)
        {
            panel.SelectCategory(key);
            Draw(panel, "settings-" + key);
        }
        Check(!panel.Model.Changed, "Consultar páginas não deve alterar o projeto");
        panel.SelectCategory("general");
        Child<TextBox>(panel, "name").Text = "Teste do editor";
        Child<ComboBox>(panel, "start").SelectedIndex = 1;
        Check(panel.Model.Draft.S("start") == second.S("id"), "Troca de cena inicial");
        panel.SelectCategory("resolution");
        Child<NumericUpDown>(panel, "width").Value = 1600;
        panel.SelectCategory("audio");
        Child<NumericUpDown>(panel, "volume").Value = 45;
        panel.SelectCategory("graphics");
        Child<NumericUpDown>(panel, "fog").Value = 31;
        panel.SelectCategory("input");
        Button Button(string text) => panel.Controls.OfType<Panel>().SelectMany(p => p.Controls.OfType<Button>())
            .First(b => b.Text == text);
        Button("Capturar").PerformClick();
        panel.CaptureBinding(Keys.J);
        Check(panel.Model.Inputs.S("left").Contains("KeyJ"), "Captura de tecla");
        Child<Button>(panel, "addAction").PerformClick();
        Child<TextBox>(panel, "action0").Text = "Atacar";
        Child<Button>(panel, "capture-binding0").PerformClick();
        panel.CaptureBinding(Keys.Q);
        Check(Child<TextBox>(panel, "binding0").Text == "KeyQ", "Captura na nova ação.");
        Child<TextBox>(panel, "binding0").Text = "KeyQ,Mouse4,pad:rt";
        Child<Button>(panel, "addAction").PerformClick();
        Child<TextBox>(panel, "action1").Text = "Atacar";
        Check(panel.Model.InputError()?.Row == 1, "Nome repetido não sinalizado.");
        Child<Button>(panel, "reset-binding1").PerformClick();
        Check(panel.Model.NamedActions.Count == 1 && panel.Model.InputError() == null, "Exclusão de ação.");
        Draw(panel, "settings-actions");
        panel.ClientSize = new Size(918, 556);
        Draw(panel, "settings-actions-small");
        Child<Button>(panel, "openAxes").PerformClick();
        Child<Button>(panel, "addAxis").PerformClick();
        Child<TextBox>(panel, "name").Text = "Inclinar";
        Child<TextBox>(panel, "positiveButton").Text = "KeyE";
        Child<TextBox>(panel, "negativeButton").Text = "KeyQ";
        Child<NumericUpDown>(panel, "gravity").Value = 7;
        Child<Button>(panel, "duplicateAxis").PerformClick();
        Child<ComboBox>(panel, "type").SelectedIndex = 2;
        Child<ComboBox>(panel, "axis").SelectedIndex = 3;
        Child<ComboBox>(panel, "joyNum").SelectedIndex = 2;
        Child<Button>(panel, "resetAxis").PerformClick();
        Check(panel.Model.Axes[1].N("axis") == 3 && panel.Model.Axes[1].N("joyNum") == 2 &&
            panel.Model.Axes[1].N("gravity") == 0 && panel.Model.Axes[0].N("gravity") == 7, "Restaurar apenas a resposta.");
        Draw(panel, "settings-axes-stick");
        Child<Button>(panel, "duplicateAxis").PerformClick();
        Child<ComboBox>(panel, "type").SelectedIndex = 1;
        Child<ComboBox>(panel, "axis").SelectedIndex = 2;
        Check(panel.Model.Axes[2].N("axis") == 2 && panel.Model.Axes[2].N("sensitivity") == .1, "Roda do mouse.");
        Draw(panel, "settings-axes-mouse");
        Child<Button>(panel, "deleteAxis").PerformClick();
        Child<ComboBox>(panel, "axisList").SelectedIndex = 0;
        Draw(panel, "settings-axes-small");
        panel.SelectCategory("localization");
        var grid = Child<DataGridView>(panel, "translations");
        Button("+ Chave").PerformClick();
        grid.EndEdit();
        grid[0, 0].Value = "teste";
        grid[1, 0].Value = "Exemplo";
        Child<TextBox>(panel, "newLanguage").Text = "fr-FR";
        Button("Adicionar idioma").PerformClick();
        Check(grid.ColumnCount == 3, "Adicionar coluna de idioma");
        grid[2, 0].Value = "Exemple";
        Button("Tornar padrão").PerformClick();
        Check(panel.Model.Cell(0, 1) == "Exemple" && panel.Model.Cell(0, 2) == "Exemplo", "Colunas da janela");
        panel.ClientSize = new Size(918, 556);
        Draw(panel, "settings-small");
        var validPanel = panel.Model.Validate(session).GetAwaiter().GetResult();
        Check(validPanel.A("inputAxes").Count == 2 && validPanel.A("inputAxes")[0].S("positiveButton") == "KeyE" &&
            validPanel.A("inputAxes")[1].N("joyNum") == 2 && project["inputAxes"] == null, "Eixos preservados na validação.");
        Check(validPanel.A("inputActions")[0].S("bindings") == "KeyQ,Mouse4,pad:rt", "Perda da ação ao trocar de categoria.");
        Check(validPanel.S("name") == "Teste do editor" && validPanel.N("width") == 1600 &&
            validPanel.N("volume") == .45 && validPanel.Item("scenes", main).N("fog") == .31, "Edições nas categorias");
        Check(project.S("name") != "Teste do editor" && project["translations"].A("rows").Count == 0,
            "Nenhuma alteração antes de aplicar");
        Console.WriteLine("Configurações • oito categorias, cenas, idiomas, ações e eixos verificados.");
    }
}
