// SPDX-License-Identifier: MIT
using static Somnium.Windows.PlayTestUi;

namespace Somnium.Windows;

internal sealed class PlayTestStepEditor : Form
{
    readonly PlayTestStep original;
    readonly TextBox steps, repeat, held, taps, clicks;
    readonly (TextBox X, TextBox Y) pointer, look, pad, right;
    readonly Label notice;
    public PlayTestStep? Value { get; private set; }

    public PlayTestStepEditor(PlayTestProject project, PlayTestStep step)
    {
        original = step;
        InitWindow(this, new Size(575, 548), Size.Empty);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        Text = "Somnium  /  Editar entrada";
        var body = new Surface { Dock = DockStyle.Fill, BackColor = Chrome.Body };
        Controls.Add(body);
        body.Add(Caption("Entrada da simulação", 280, 35, Chrome.Light, 14, true), 16, 6);
        body.Add(Caption("60 passos por segundo", 151, 35, Chrome.Text, 12.5f), 412, 6);

        void Label(string title, int x, int y, int width = 120) =>
            body.Add(Caption(title, width, 23, Chrome.Text, 12.5f), x, y);
        TextBox AddField(string name, string text, int x, int y, int width, int limit = 32)
        {
            var box = body.Add(Field(text, width, limit), x, y);
            box.Name = name;
            return box;
        }
        (TextBox, TextBox) Pair(string label, string id, double[] value, int y)
        {
            Label(label, 16, y);
            Label("X", 150, y, 20); Label("Y", 358, y, 20);
            return (AddField(id + "X", Decimal(value[0]), 171, y, 168),
                AddField(id + "Y", Decimal(value[1]), 379, y, 176));
        }
        Label("Passos por envio", 16, 48);
        steps = AddField("steps", step.Steps.ToString(), 149, 48, 68, 1);
        Label("Repetições", 315, 48, 108);
        repeat = AddField("repeat", step.Repeat.ToString(), 433, 48, 122, 5);
        body.Add(Caption("Uma linha repete o envio completo, inclusive toques e cliques.", 530, 23, Chrome.Text, 12), 16, 77);
        Label("Mantidas", 16, 112);
        held = AddField("held", string.Join(" ", step.Held), 149, 112, 406, 2400);
        held.PlaceholderText = "KeyW   ShiftLeft   Mouse0   pad:jump";
        Label("Toques", 16, 144);
        taps = AddField("taps", string.Join(" ", step.Taps), 149, 144, 406, 2400);
        taps.PlaceholderText = "Space   KeyE   Enter";
        Label("Cliques", 16, 176);
        clicks = AddField("clicks", string.Join(" ", step.Clicks), 149, 176, 406, 2700);
        clicks.PlaceholderText = "IDs na ordem dos cliques ou $aim";
        Label("Adicionar alvo", 16, 208);
        var choice = body.Add(new EditorChoice(302), 149, 208);
        var targets = new List<string> { "$aim" };
        choice.Items.Add("Mira da câmera");
        foreach (var scene in project.Source.Objects("scenes"))
        {
            foreach (var obj in scene.Objects("entities").OrderByDescending(e => e["ui"].S("type") == "button").Take(512))
            {
                choice.Items.Add(scene.S("name") + "   /   " + obj.S("name"));
                targets.Add(obj.S("id"));
            }
        }
        choice.SelectedIndex = 0;
        body.Add(Command("Adicionar", 96, () =>
            clicks.Text = (clicks.Text.TrimEnd() + " " + targets[choice.SelectedIndex]).TrimStart()), 459, 206);
        body.Add(Caption("Separe códigos com espaços. Teclas mantidas e toques são independentes.",
            538, 26, Chrome.Text, 12), 16, 237);
        pointer = Pair("Ponteiro", "pointer", step.Pointer, 276);
        look = Pair("Visão em pixels", "look", step.Look, 309);
        pad = Pair("Analógico E", "pad", step.Pad, 342);
        right = Pair("Analógico D", "right", step.RightStick, 375);
        body.Add(Caption("Use valores de −1 a 1 para o ponteiro e os analógicos.", 539, 23, Chrome.Text, 12), 16, 405);
        notice = body.Add(Caption("", 535, 49, Chrome.Error, 12), 16, 435);
        AcceptButton = body.Add(Command("Aplicar", 98, Apply, true), 457, 501);
        CancelButton = body.Add(Command("Cancelar", 96, () => DialogResult = DialogResult.Cancel), 353, 501);
        Shown += (_, _) => { held.Focus(); held.SelectAll(); };
    }

    private static string[] Tokens(TextBox field) =>
        field.Text.Split([' ', ',', ';', '\t'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
    private static double[] PairValue((TextBox X, TextBox Y) pair) => [Number(pair.X.Text), Number(pair.Y.Text)];
    internal PlayTestStep ReadValue()
    {
        var action = original with
        {
            Steps = Integer(steps.Text),
            Repeat = Integer(repeat.Text),
            Held = Tokens(held),
            Taps = Tokens(taps),
            Clicks = Tokens(clicks),
            Look = PairValue(look),
            Pointer = PairValue(pointer),
            Pad = PairValue(pad),
            RightStick = PairValue(right)
        };
        action.Validate();
        return action;
    }
    void Apply()
    {
        try { Value = ReadValue(); DialogResult = DialogResult.OK; }
        catch (InvalidDataException ex) { notice.Text = ex.Message; }
    }
}

internal sealed class PlayTestCriteriaEditor : Form
{
    readonly PlayTestProject source;
    readonly EditorChoice status = new(220) { Name = "status" }, scene = new(324) { Name = "scene" };
    readonly TextBox score, health, frame, count, result;
    readonly Label notice;
    public PlayTestExpected? Value { get; private set; }
    static readonly string?[] States = [null, "playing", "won", "lost"];

    public PlayTestCriteriaEditor(PlayTestProject project, PlayTestExpected? expected)
    {
        source = project;
        InitWindow(this, new Size(510, 471), Size.Empty);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        Text = "Somnium  /  Critérios de aprovação";
        var body = new Surface { Dock = DockStyle.Fill, BackColor = Chrome.Body };
        Controls.Add(body);
        body.Add(Caption("Critérios manuais", 457, 36, Chrome.Light, 14, true), 16, 7);
        body.Add(Caption("Campos vazios ficam fora da comparação. Aplicar substitui a referência completa, inclusive as amostras de movimento.",
            470, 43, Chrome.Text, 12.5f), 16, 42);
        void Label(string text, int y) => body.Add(Caption(text, 139, 24, Chrome.Text, 12.5f), 16, y);
        TextBox Box(string label, string name, string? text, int y, int width = 137)
        {
            Label(label, y);
            var box = body.Add(Field(text ?? "", width, name == "result" ? 8192 : 36), 166, y);
            box.Name = name;
            return box;
        }
        Label("Estado", 102);
        status.Items.AddRange(["Qualquer", "Em jogo", "Vitória", "Derrota"]);
        status.SelectedIndex = Math.Max(0, Array.IndexOf(States, expected?.Status));
        body.Add(status, 166, 102);
        Label("Cena final", 136);
        scene.Items.Add("Qualquer");
        scene.Items.AddRange(project.Scenes.Select(s => s.Name).ToArray());
        scene.SelectedIndex = Array.FindIndex(project.Scenes, s => s.Id == expected?.Scene) + 1;
        body.Add(scene, 166, 136);
        score = Box("Pontos", "score", expected?.Score is double v ? Decimal(v) : null, 171);
        health = Box("Vida", "health", expected?.Health is double h ? Decimal(h) : null, 205);
        frame = Box("Quadro da cena", "frame", expected?.Frame?.ToString(), 239);
        count = Box("Objetos", "objects", expected?.Objects?.ToString(), 273);
        result = Box("Texto final", "result", expected?.Result, 307, 324);
        notice = body.Add(Caption("", 470, 52, Chrome.Error, 12.5f), 16, 347);
        body.Add(Command("Sem referência", 134, () => { Value = null; DialogResult = DialogResult.OK; }), 16, 423);
        CancelButton = body.Add(Command("Cancelar", 96, () => DialogResult = DialogResult.Cancel), 290, 423);
        AcceptButton = body.Add(Command("Aplicar", 96, Apply, true), 394, 423);
    }

    internal PlayTestExpected ReadValue()
    {
        var expectation = new PlayTestExpected
        {
            Status = States[status.SelectedIndex],
            Scene = scene.SelectedIndex <= 0 ? null : source.Scenes[scene.SelectedIndex - 1].Id,
            Score = string.IsNullOrWhiteSpace(score.Text) ? null : Number(score.Text),
            Health = string.IsNullOrWhiteSpace(health.Text) ? null : Number(health.Text),
            Frame = string.IsNullOrWhiteSpace(frame.Text) ? null : Integer(frame.Text),
            Objects = string.IsNullOrWhiteSpace(count.Text) ? null : Integer(count.Text),
            Result = result.Text.Length == 0 ? null : result.Text
        };
        expectation.Validate();
        return expectation;
    }
    void Apply()
    {
        try { Value = ReadValue(); DialogResult = DialogResult.OK; }
        catch (InvalidDataException ex) { notice.Text = ex.Message; }
    }
}
