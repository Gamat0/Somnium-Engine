// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    enum ConsoleLevel { Message, Warning, Error }
    ConsoleLevel? consoleFilter;
    sealed record ConsoleEntry(int Id, string Time, string Text, ConsoleLevel Level, string? Source, string? Stack)
    {
        public bool Error => Level == ConsoleLevel.Error;
        public string Title => Level switch { ConsoleLevel.Error => "Erro", ConsoleLevel.Warning => "Aviso", _ => "Mensagem" };
        public string Details => Text + (string.IsNullOrWhiteSpace(Source) ? "" : "\nOrigem: " + Source)
            + (string.IsNullOrWhiteSpace(Stack) ? "" : "\nPilha:\n" + Stack);
        public string Summary => Text.Split('\n', 2)[0];
        public (string, ConsoleLevel, string?, string?) Key => (Text, Level, Source, Stack);
        public override string ToString() => Time + "   " + Title + "   " + Details;
    }
    readonly List<ConsoleEntry> logs = [];
    bool collapseLogs, clearOnPlay, pauseOnError;
    int logNumber;
    void Log(string text, bool error = false) => LogRuntime(text, error, false);
    void LogWarning(string text, string? source = null) => LogRuntime(text, false, true, source);
    void LogDiagnostic(ScriptIssue issue, string? category = null)
    {
        string? source = issue.File.Length == 0 ? category : $"{issue.File}({issue.Line},{issue.Column})";
        LogRuntime((category == null ? "" : category + "   ·   ") + issue, issue.Error, !issue.Error, source);
    }
    bool VisibleLog(ConsoleEntry entry) => errorsOnly ? entry.Error : consoleFilter == null || consoleFilter == entry.Level;
    void LogRuntime(string text, bool error, bool warning, string? source = null, string? stack = null)
    {
        if (player || covers || IsDisposed) return;
        var level = error ? ConsoleLevel.Error : warning ? ConsoleLevel.Warning : ConsoleLevel.Message;
        var entry = new ConsoleEntry(++logNumber, DateTime.Now.ToString("HH:mm:ss"), text.ReplaceLineEndings("\n"),
            level, source, stack?.ReplaceLineEndings("\n"));
        logs.Add(entry);
        if (logs.Count > 1000) logs.RemoveRange(0, logs.Count - 1000);
        message = entry.Summary; errorMessage = error; status.Invalidate();
        if (error && tab != 2) ShowTab(2);
        if (error && pauseOnError && game != null) Pause(true);
        if (tab == 2)
        {
            if (assetFilter.Text == "" && VisibleLog(entry)) { logFocus = logNumber; bottom.Offset = int.MaxValue / 2; }
            bottom.Invalidate();
        }
    }
    void ClearLogs()
    {
        logs.Clear(); logFocus = -1; message = ""; errorMessage = false;
        status.Invalidate(); bottom.Invalidate();
    }
    List<(ConsoleEntry entry, int repeat)> ConsoleLines()
    {
        var query = assetFilter.Text;
        var lines = logs.Where(l => VisibleLog(l) && (query == "" || SearchMatch(l.Details, query)));
        if (!collapseLogs) return lines.Select(l => (l, 1)).ToList();
        return lines.GroupBy(l => l.Key).Select(group => (group.Last(), group.Count()))
            .OrderBy(x => x.Item1.Id).ToList();
    }
    string LogText() => string.Join(Environment.NewLine, ConsoleLines().Select(pair =>
        pair.entry.ToString() + (pair.repeat > 1 ? "   (×" + pair.repeat + ")" : "")));
    void ExportLogs()
    {
        using var dlg = new SaveFileDialog { Filter = "Texto UTF-8|*.txt", FileName = SafeName(project.S("name")) + "-Console.txt" };
        if (dlg.ShowDialog(this) == DialogResult.OK) File.WriteAllText(dlg.FileName, LogText());
    }
    void InspectLog(ConsoleEntry line)
    {
        if (!CanEdit || !OpenScriptDiagnostic(line.Details)) MessageBox.Show(this, line.Details, "Somnium   /   " + line.Title);
    }
    void AuditProject()
    {
        if (!CanEdit) return;
        ShowTab(2); errorsOnly = false; consoleFilter = null;
        Run("Verificando objetos, referências, cenas e scripts…", async () =>
        {
            using var session = new NativeSession();
            var audit = await session.AuditAsync(project);
            int errors = 0;
            foreach (var issue in audit.A("errors")) { Log(issue!.ToString(), true); errors++; }
            var analysis = await ScriptAnalysis.Analyze(session, ScriptSnapshot());
            foreach (var d in analysis.Issues.Concat(analysis.Bindings(project)))
            {
                if (d.Error) errors++; LogDiagnostic(d);
            }
            if (project.A("editorTools").Count > 0)
            {
                var result = await session.InspectToolsAsync(project.A("editorTools"));
                foreach (var d in result.Objects("diagnostics").Select(ScriptIssue.From))
                {
                    if (d.Error) errors++; LogDiagnostic(d, "Extensões");
                }
                if (result.B("ok")) IndexTools(result);
            }
            int count = project.Objects("scenes").Sum(s => s.A("entities").Count);
            Log($"Verificação concluída   ·   {project.A("scenes").Count} cenas   ·   {count} objetos   ·   {errors} erros", errors > 0);
        });
    }
    void PaintConsoleTools(Sheet s)
    {
        void Filter(ConsoleLevel? level)
        {
            consoleFilter = level == consoleFilter ? null : level;
            errorsOnly = consoleFilter == ConsoleLevel.Error;
            bottom.Offset = 0; bottom.Invalidate();
        }
        void Group()
        {
            collapseLogs = !collapseLogs;
            if (collapseLogs && logs.FirstOrDefault(l => l.Id == logFocus) is { } line)
                logFocus = logs.Last(l => l.Key == line.Key).Id;
            bottom.Offset = 0; bottom.Invalidate();
        }
        void PauseErrors() { pauseOnError = !pauseOnError; bottom.Invalidate(); }
        void ClearAtStart() { clearOnPlay = !clearOnPlay; bottom.Invalidate(); }

        // O campo é compartilhado com Projeto. Reserve também a lupa e o botão à direita.
        int left = 3, limit = assetFilter.Left - 22;
        var more = new List<(string, Action)>();
        void Command(string label, string tip, int width, Action? action, bool on = false, string icon = "")
        {
            if (left + width + 27 > limit)
            {
                if (action != null) more.Add(((on ? "✓   " : "") + tip, action));
                return;
            }
            var r = new Rectangle(left, 25, width, 19);
            if (label == "") s.IconButton(icon, r, tip, action);
            else s.Button(label, r, tip, action, on, icon);
            left += width + 2;
        }
        Command("Limpar", "Limpar o console", 59, ClearLogs);
        Command("Agrupar", "Agrupar mensagens iguais", 67, Group, collapseLogs);
        Command("Pausar no erro", "Pausar a partida ao registrar erro", 103, PauseErrors, pauseOnError);
        Command("Limpar ao jogar", "Limpar console ao iniciar uma partida", 112, ClearAtStart, clearOnPlay);
        Command("", "Exportar mensagens filtradas", 25, ExportLogs, icon: "export");
        Command("Verificar", "Verificar projeto", 94, CanEdit ? AuditProject : null, icon: "check");

        int counterWidth = Math.Min(60, (s.W - assetFilter.Right - 27) / 3);
        void Counter(int index, ConsoleLevel level, string tip)
        {
            int value = logs.Count(line => line.Level == level);
            bool active = consoleFilter == level;
            if (counterWidth < 40)
            {
                more.Add(((active ? "✓   " : "") + $"{tip}   ({value})", () => Filter(level)));
                return;
            }
            int x = s.W - (3 - index) * (counterWidth + 2) - 1;
            var r = new Rectangle(x, 25, counterWidth, 19);
            s.Fill(r, active || s.Hot(r) ? s.ControlFill(r, active, true) : Chrome.Toolbar, 2);
            if (active) s.Rule(x + 4, r.Bottom - 1, r.Width - 8, Chrome.SelectionMark);
            LogIcon(s, level, x + 2, 27);
            s.Label(value.ToString(), new(x + 18, 25, counterWidth - 18, 19), active ? Color.White : Chrome.Light, 12, false, 1);
            s.Area(r, active ? "Todas as mensagens" : tip, () => Filter(level));
        }
        Counter(0, ConsoleLevel.Message, "Mostrar somente mensagens");
        Counter(1, ConsoleLevel.Warning, "Mostrar somente avisos");
        Counter(2, ConsoleLevel.Error, "Mostrar somente erros");
        if (counterWidth < 40) more.Add(("Todas as mensagens", () => Filter(null)));
        if (more.Count > 0)
            s.IconButton("more", new(left, 25, 24, 19), "Mais opções do Console", () => MenuAt(more));
    }

    void LogIcon(Sheet s, ConsoleLevel level, int x, int y)
    {
        if (level == ConsoleLevel.Warning)
        {
            // O glifo de aviso excede a célula em algumas fontes do Windows.
            using var ink = new SolidBrush(Warn);
            var smoothing = s.G.SmoothingMode;
            s.G.SmoothingMode = SmoothingMode.AntiAlias;
            s.G.FillPolygon(ink, new Point[] { new(x + 7, y + 1), new(x + 14, y + 13), new(x, y + 13) });
            s.G.SmoothingMode = smoothing;
            s.Fill(new(x + 6, y + 5, 2, 4), Chrome.Field);
            s.Fill(new(x + 6, y + 10, 2, 2), Chrome.Field);
        }
        else s.Icon(level == ConsoleLevel.Error ? "error" : "info", x, y, 15);
    }

    void PaintLogDetail(Sheet s, int top, ConsoleEntry line, int repeat)
    {
        s.Fill(new(0, top, s.W, s.H - top), Chrome.Toolbar);
        s.Rule(0, top, s.W, Chrome.Border);
        LogIcon(s, line.Level, 8, top + 6);
        string title = line.Title;
        if (s.W >= 315) title += "    " + line.Time;
        if (repeat > 1 && s.W >= 365) title += $"    ×{repeat}";
        s.Label(title, new(30, top + 4, s.W - 164, 21), line.Error ? Chrome.Error : line.Level == ConsoleLevel.Warning ? Warn : Chrome.Light, 12.5f, true);
        s.Button("Copiar", new(s.W - 129, top + 5, 62, 19), "Copiar mensagem", () => Clipboard.SetText(line.ToString()));
        s.Button("Abrir", new(s.W - 64, top + 5, 57, 19), "Abrir mensagem", () => InspectLog(line));
        var content = new Rectangle(9, top + 29, s.W - 18, s.H - top - 33);
        TextRenderer.DrawText(s.G, line.Details, Face(12.5f), content, Chrome.Text,
            TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding |
            TextFormatFlags.EndEllipsis | TextFormatFlags.PreserveGraphicsClipping);
        s.Area(content, line.Details, null, () => InspectLog(line));
    }

    void PaintConsole(Sheet s)
    {
        PaintConsoleTools(s);
        var items = ConsoleLines();
        var focus = items.FirstOrDefault(item => item.entry.Id == logFocus);
        int detail = s.H >= 180 ? Math.Clamp(s.H / 3, 68, 148) : 0;
        int listBottom = s.H - detail;
        int h = Math.Max(0, (focus.entry == null ? s.H : listBottom) - 46), extent = 22 * items.Count;
        bottom.Clamp(extent, h);
        var state = s.G.Save(); s.G.SetClip(new Rectangle(0, 46, s.W, h));
        if (items.Count == 0)
        {
            bool filtered = errorsOnly || consoleFilter != null || assetFilter.Text.Length > 0;
            int width = Math.Min(228, s.W - 16);
            var empty = new Rectangle((s.W - width) / 2, 46 + (h - 24) / 2, width, 24);
            string hint = filtered ? "Sem resultados   ·   Limpar filtros" : "Nenhuma mensagem";
            if (filtered) s.Fill(empty, s.ControlFill(empty, false, true), 3);
            s.Label(hint, empty, filtered ? Chrome.Light : Chrome.Quiet, 12.5f, false, 1);
            if (filtered) s.Area(empty, hint, () => { assetFilter.Clear(); errorsOnly = false; consoleFilter = null; bottom.Invalidate(); });
        }
        for (int k = bottom.Offset / 22; k < items.Count && k <= bottom.Offset / 22 + h / 22 + 1; k++)
        {
            int y = 46 + 22 * k - bottom.Offset; var r = new Rectangle(0, y, s.W - 12, 22);
            var (line, repeat) = items[k];
            bool selected = logFocus == line.Id;
            s.Fill(r, selected || s.Hot(r) ? BrowserRowColor(s, r, selected) : k % 2 == 0 ? Chrome.Row : Chrome.Body);
            if (selected) s.Fill(new(0, y, 3, r.Height), Chrome.SelectionMark);
            LogIcon(s, line.Level, 6, y + 3);
            int start = s.W >= 340 ? 90 : 28;
            if (start == 90) s.Label(line.Time, new(28, y, 60, 22), selected ? Chrome.Light : Chrome.Quiet, 12);
            s.Label(line.Summary, new(start, y, s.W - start - (repeat > 1 ? 78 : 21), 22), selected ? Color.White : line.Error ? Chrome.Error : line.Level == ConsoleLevel.Warning ? Warn : Chrome.Text, 12.5f);
            if (repeat > 1)
            {
                s.Fill(new(s.W - 73, y + 3, 51, 16), Chrome.Field, 7);
                s.Label("×" + repeat, new(s.W - 73, y + 1, 51, 20), Chrome.Light, 12f, true, 1);
            }
            void SelectLog()
            {
                logFocus = line.Id;
                // O primeiro clique pode abrir o detalhe e reduzir a lista visível.
                if (r.Bottom > listBottom) bottom.Offset += r.Bottom - listBottom;
                else if (r.Y < 46) bottom.Offset = Math.Max(0, bottom.Offset + r.Y - 46);
                bottom.Invalidate();
            }
            s.Area(r, line.ToString(), SelectLog, () => InspectLog(line), () => MenuAt([
                ("Abrir",()=>InspectLog(line)),("Copiar mensagem",()=>Clipboard.SetText(line.ToString())),
                ("Exportar mensagens filtradas…",ExportLogs),("Limpar",ClearLogs)]));
        }
        s.G.Restore(state);
        s.Scrollbar(new(s.W - 11, 46, 11, h), extent, bottom.Offset, v => { bottom.Offset = v; bottom.Invalidate(); });
        if (detail > 0 && focus.entry != null) PaintLogDetail(s, listBottom, focus.entry, focus.repeat);
    }
}
