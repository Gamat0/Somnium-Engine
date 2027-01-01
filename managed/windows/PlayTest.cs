// SPDX-License-Identifier: MIT
using static Somnium.Windows.PlayTestUi;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    void OpenPlayTests()
    {
        if (!CanEdit) return;
        try
        {
            using var dialog = new PlayTestDialog(project, scene.S("id"));
            dialog.ShowDialog(this);
            if (dialog.LastSummary.Length != 0) Log("Testes de jogo    ·    " + dialog.LastSummary);
        }
        catch (Exception ex) { Log(ex.Message, true); }
    }
}

internal sealed partial class PlayTestDialog : Form
{
    const int CaseRow = 52, LineRow = 34;
    readonly PlayTestProject source;
    readonly string initial;
    PlayTestBook book;
    PlayTestCase Current => book.Cases[selectedCase];
    bool loading, dirty, running, cancelling;
    int selectedCase, selectedLine = -1;
    int[] offsets = [];
    string? file;
    PlayTestRun? batch;
    readonly Surface header = new() { BackColor = Chrome.Field },
        sidebar = new() { BackColor = Chrome.Body }, edit = new() { BackColor = Chrome.Body },
        details = new() { BackColor = Chrome.Body }, footer = new() { BackColor = Chrome.Field };
    readonly DockSurface cases = new() { Name = "cases", TabStop = true },
        timeline = new() { Name = "timeline", TabStop = true };
    readonly TextBox nameField = Field("", 296, 96), expected = ReadOnlyText("expected"), actual = ReadOnlyText("actual");
    readonly EditorChoice sceneChoice = new(268) { Name = "scene" }, language = new(111) { Name = "language" };
    readonly Label stats = Caption("", 200, 30, Chrome.Text, 12.5f),
        caseTitle = Caption("Cenários", 176, 31, Chrome.Light, 12.5f, true),
        lineTitle = Caption("Roteiro", 210, 29, Chrome.Light, 12.5f, true),
        length = Caption("", 215, 29, Chrome.Text, 12),
        languageLabel = Caption("Idioma", 112, 23, Chrome.Text, 12.5f),
        version = Caption("", 196, 29, Chrome.Text, 12.5f),
        actualTitle = Caption("", 272, 31, Chrome.Light, 12.5f, true),
        status = Caption("", 770, 30, Chrome.Text, 12.5f);
    readonly Button add, import, export, report, runAll, copy, delete, record, play, newLine, editLine, removeLine,
        copyLine, up, down, criteria, useActual, rebind;
    public string LastSummary { get; private set; } = "";

    static TextBox ReadOnlyText(string name) => new()
    {
        Name = name,
        ReadOnly = true,
        Multiline = true,
        WordWrap = true,
        BorderStyle = BorderStyle.None,
        Font = Face(12.5f),
        BackColor = Chrome.Field,
        ForeColor = Chrome.Light,
        ScrollBars = ScrollBars.None
    };

    public PlayTestDialog(JsonObject project, string scene, PlayTestBook? scenarios = null)
    {
        source = new PlayTestProject(project);
        initial = scene;
        book = scenarios ?? new PlayTestBook { ProjectId = source.Id, Cases = [source.Create("Cenário 1", initial)] };
        book.Validate(source);
        InitWindow(this, new Size(1168, 686), new Size(1024, 565));
        Controls.AddRange([header, sidebar, edit, details, footer]);
        header.Paint += (_, e) => Symbols.Draw(e.Graphics, "play", 14, 13, 18, Chrome.Light);
        header.Add(Caption("Testes de jogo", 150, 42, Chrome.Light, 14, true), 42, 1);
        add = header.Add(Command("Novo cenário", 112, () => AddCase(false)), 185, 9);
        import = header.Add(Command("Abrir…", 84, Open), 303, 9);
        export = header.Add(Command("Salvar como…", 116, () => Save(true)), 393, 9);
        report = header.Add(Command("Relatório…", 99, ExportReport), 515, 9);
        header.Add(stats, 632, 7);
        stats.TextAlign = ContentAlignment.MiddleRight;
        runAll = header.Add(Command("Verificar todos", 137, VerifyAll, true), 969, 9);
        runAll.Name = "verify";
        sidebar.Add(caseTitle, 12, 3);
        sidebar.Controls.Add(cases);
        copy = sidebar.Add(Command("Duplicar", 96, () => AddCase(true)), 10, 10);
        delete = sidebar.Add(Command("Excluir", 94, RemoveCase), 112, 10);
        cases.Render = DrawCases;
        cases.Wheel = (delta, _) => cases.ScrollBy(Math.Sign(delta) * CaseRow * 2, book.Cases.Count * CaseRow, cases.Height);
        cases.Report = ShowError;

        edit.Add(Caption("Nome", 100, 23, Chrome.Text, 12.5f), 13, 7);
        nameField.Name = "name";
        edit.Add(nameField, 13, 32);
        record = edit.Add(Command("Gravar", 94, () => Launch(true)), 0, 30);
        record.Name = "record";
        play = edit.Add(Command("Reproduzir", 105, () => Launch(false), true), 0, 30);
        play.Name = "play";
        edit.Add(Caption("Cena inicial", 152, 23, Chrome.Text, 12.5f), 13, 63);
        edit.Add(languageLabel, 0, 63);
        sceneChoice.Items.AddRange(source.Scenes.Select(s => s.Name).ToArray());
        language.Items.AddRange(source.Languages);
        edit.Add(sceneChoice, 13, 88);
        edit.Add(language, 0, 88);
        edit.Add(lineTitle, 13, 123);
        edit.Add(length, 0, 123);
        length.TextAlign = ContentAlignment.MiddleRight;
        edit.Controls.Add(timeline);
        timeline.Render = DrawTimeline;
        timeline.Wheel = (delta, _) => timeline.ScrollBy(Math.Sign(delta) * LineRow * 3, Current.Steps.Count * LineRow, timeline.Height);
        timeline.Report = ShowError;
        newLine = edit.Add(Command("+ Entrada", 89, () => EditStep(true)), 10, 0);
        editLine = edit.Add(Command("Editar", 67, () => EditStep(false)), 105, 0);
        copyLine = edit.Add(Command("Duplicar", 78, CopyStep), 178, 0);
        removeLine = edit.Add(Command("Excluir", 70, DeleteStep), 262, 0);
        up = edit.Add(Command("↑", 36, () => MoveStep(-1)), 0, 0);
        down = edit.Add(Command("↓", 36, () => MoveStep(1)), 0, 0);
        Tips.SetToolTip(up, "Mover a linha para cima");
        Tips.SetToolTip(down, "Mover a linha para baixo");

        details.Add(Caption("Versão do projeto", 200, 27, Chrome.Light, 12.5f, true), 13, 5);
        details.Add(version, 13, 31);
        rebind = details.Add(Command("Revalidar", 89, Rebind), 204, 31);
        rebind.Name = "rebind";
        details.Add(Caption("Referência", 152, 28, Chrome.Light, 12.5f, true), 13, 76);
        criteria = details.Add(Command("Critérios…", 89, EditCriteria), 204, 77);
        details.Add(expected, 13, 113);
        details.Add(actualTitle, 13, 220);
        details.Add(actual, 13, 252);
        useActual = details.Add(Command("Usar resultado como referência", 280, Adopt), 13, 0);
        footer.Add(status, 13, 1);

        nameField.Leave += (_, _) => CommitName();
        sceneChoice.SelectedIndexChanged += (_, _) =>
        {
            if (loading || running || sceneChoice.SelectedIndex < 0) return;
            Current.Scene = source.Scenes[sceneChoice.SelectedIndex].Id;
            Changed();
        };
        language.SelectedIndexChanged += (_, _) =>
        {
            if (loading || running || language.SelectedIndex < 0) return;
            Current.Language = source.Languages[language.SelectedIndex];
            Changed();
        };
        Resize += (_, _) => Arrange();
        FormClosing += ClosingDialog;
        Arrange();
        SelectCase(0);
        Hint("Grave uma partida ou adicione entradas. Os testes começam sem progresso salvo e com o áudio desligado.");
    }

    void Arrange()
    {
        int w = ClientSize.Width, h = ClientSize.Height;
        if (w < 970 || h < 480) return;
        int body = h - 79;
        header.SetBounds(0, 0, w, 44);
        runAll.Left = w - 150;
        stats.Width = Math.Max(12, runAll.Left - stats.Left - 16);
        sidebar.SetBounds(0, 46, 216, body);
        edit.SetBounds(218, 46, w - 526, body);
        details.SetBounds(w - 306, 46, 306, body);
        footer.SetBounds(0, h - 31, w, 31);
        status.Width = w - 25;
        cases.SetBounds(0, 36, sidebar.Width, body - 82);
        copy.Top = delete.Top = body - 36;
        play.Left = edit.Width - 118;
        record.Left = play.Left - 100;
        nameField.Width = record.Left - 23;
        language.Left = languageLabel.Left = edit.Width - 124;
        sceneChoice.Width = language.Left - 25;
        length.Left = edit.Width - length.Width - 13;
        timeline.SetBounds(0, 154, edit.Width, body - 200);
        foreach (var button in new[] { newLine, editLine, copyLine, removeLine, up, down }) button.Top = body - 36;
        down.Left = edit.Width - 47;
        up.Left = down.Left - 42;
        expected.Size = new Size(280, 99);
        actual.Size = new Size(280, Math.Max(90, body - 300));
        useActual.Top = body - 36;
        ShowScrollbars();
        cases.Invalidate();
        timeline.Invalidate();
    }

    void ShowScrollbars()
    {
        foreach (var box in new[] { expected, actual })
        {
            var area = new Size(Math.Max(1, box.Width - 9), int.MaxValue);
            int h = TextRenderer.MeasureText(box.Text, box.Font, area,
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix).Height;
            box.ScrollBars = h > box.Height - 4 ? ScrollBars.Vertical : ScrollBars.None;
        }
    }

    void DrawCases(Sheet s)
    {
        cases.Clamp(book.Cases.Count * CaseRow, s.H);
        int start = cases.Offset / CaseRow;
        for (int i = start; i < book.Cases.Count; ++i)
        {
            int index = i, y = i * CaseRow - cases.Offset;
            if (y >= s.H) break;
            var item = book.Cases[i];
            var area = new Rectangle(0, y, s.W, CaseRow - 1);
            s.Fill(area, selectedCase == i ? Chrome.Blue : s.Hot(area) ? Chrome.Selected : Chrome.Field);
            string marker = source.Blocker(item) != null ? "Revisar" : item.Report?.Status ?? "Pronto";
            Color tone = marker switch
            {
                "Divergiu" or "Erro" or "Revisar" => Chrome.Error,
                "Aprovado" => Success,
                _ => selectedCase == i ? Color.White : Chrome.Text
            };
            s.Fill(new(8, y + 11, 7, 7), tone, 3);
            s.Label(item.Name, new(23, y + 3, s.W - 32, 22), Chrome.Light, 12.5f, true);
            s.Label(marker, new(23, y + 25, 108, 20), tone, 12);
            s.Label(Duration(item.Duration), new(131, y + 25, s.W - 140, 20),
                selectedCase == i ? Chrome.Light : Chrome.Quiet, 12, false, 2);
            s.Area(area, item.Name, running ? null : () => SelectCase(index));
        }
    }

    void DrawTimeline(Sheet s)
    {
        var rows = Current.Steps;
        s.Fill(s.Bounds, Chrome.Field);
        timeline.Clamp(rows.Count * LineRow, s.H);
        if (rows.Count == 0)
        {
            s.Icon("play", s.W / 2 - 13, s.H / 2 - 47, 26, Chrome.Quiet);
            s.Label("Nenhuma entrada", new(10, s.H / 2 - 10, s.W - 20, 24), Chrome.Light, 13, true, 1);
            s.Label("Use Gravar ou + Entrada para começar.", new(10, s.H / 2 + 14, s.W - 20, 24), Chrome.Text, 12, false, 1);
            return;
        }
        for (int i = timeline.Offset / LineRow; i < rows.Count; ++i)
        {
            int index = i, y = i * LineRow - timeline.Offset;
            if (y >= s.H) break;
            var action = rows[i];
            string desc = action.Describe();
            var area = new Rectangle(0, y, s.W, LineRow - 1);
            s.Fill(area, i == selectedLine ? Chrome.Blue : s.Hot(area) ? Chrome.Selected : i % 2 == 0 ? Chrome.Row : Chrome.Body);
            var muted = i == selectedLine ? Chrome.Light : Chrome.Text;
            s.Label(Duration(offsets[i]), new(12, y, 71, LineRow), muted, 12);
            s.Label($"{action.Steps} × {action.Repeat}", new(86, y, 80, LineRow), muted, 12);
            s.Label(desc, new(169, y, s.W - 180, LineRow), Chrome.Light);
            s.Area(area, desc, running ? null : () => SelectLine(index), running ? null : () =>
            {
                SelectLine(index);
                EditStep(false);
            });
        }
    }

    void Hint(string message, bool error = false)
    {
        status.Text = message;
        status.ForeColor = error ? Chrome.Error : Chrome.Text;
        Tips.SetToolTip(status, message);
    }
    void ShowError(Exception error) => Hint(error.Message, true);
}
