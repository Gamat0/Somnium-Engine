// SPDX-License-Identifier: MIT
using static Somnium.Windows.PlayTestUi;

namespace Somnium.Windows;

internal sealed partial class PlayTestDialog
{
    DateTime savedTime;
    bool closeAfterStop;
    bool HasLine => selectedLine >= 0 && selectedLine < Current.Steps.Count;
    int Available => PlayTestFile.MaxTotal - book.Cases.Where(c => c != Current).Sum(c => c.Duration);

    static void ScrollIntoView(DockSurface panel, int index, int row)
    {
        if (index < 0) return;
        int top = row * index;
        if (top < panel.Offset) panel.Offset = top;
        if (top + row > panel.Offset + panel.Height) panel.Offset = Math.Max(0, top + row - panel.Height);
    }
    void SelectCase(int index)
    {
        if (running || index < 0 || index >= book.Cases.Count) return;
        selectedCase = index;
        selectedLine = Current.Steps.Count > 0 ? 0 : -1;
        loading = true;
        try
        {
            nameField.Text = Current.Name;
            sceneChoice.SelectedIndex = Array.FindIndex(source.Scenes, s => s.Id == Current.Scene);
            language.SelectedIndex = Array.IndexOf(source.Languages, Current.Language);
        }
        finally { loading = false; }
        timeline.Offset = 0;
        ScrollIntoView(cases, index, CaseRow);
        RefreshData();
        Hint(source.Blocker(Current) ?? "Tempo em minutos, segundos e passos. Clique duas vezes para editar uma entrada.");
    }

    void SelectLine(int index)
    {
        if (running) return;
        selectedLine = Current.Steps.Count == 0 ? -1 : Math.Clamp(index, 0, Current.Steps.Count - 1);
        ScrollIntoView(timeline, selectedLine, LineRow);
        UpdateControls();
        timeline.Invalidate();
        if (HasLine)
        {
            var action = Current.Steps[selectedLine];
            Hint($"Passos {offsets[selectedLine] + 1} a {offsets[selectedLine + 1]}   ·   " + action.Describe());
        }
    }
    void RefreshData()
    {
        var item = Current;
        Text = "Somnium   /   Testes de jogo   /   " + (file == null ? source.Source.S("name") : Path.GetFileName(file))
            + (dirty ? "   *" : "");
        caseTitle.Text = "Cenários   " + book.Cases.Count;
        offsets = new int[item.Steps.Count + 1];
        for (int i = 0; i < item.Steps.Count; ++i) offsets[i + 1] = offsets[i] + item.Steps[i].Duration;
        lineTitle.Text = $"Roteiro   ·   {item.Steps.Count} linhas";
        length.Text = $"{offsets[^1]} passos   ·   {offsets[^1] / 60d:0.00} s";
        version.Text = (item.Revision == source.Revision ? "Atual   " : "Alterada   ") + item.Revision[..10];
        version.ForeColor = source.Blocker(item) == null ? Chrome.Text : Chrome.Error;
        expected.Text = item.Expected?.Describe(source) ??
            "Defina os critérios manualmente ou use a primeira gravação como referência.";
        var outcome = item.Report;
        actualTitle.Text = outcome == null ? "Último resultado" : outcome.Status + $"    ·    {outcome.Steps} passos";
        actualTitle.ForeColor = outcome?.Status switch
        {
            "Aprovado" => Success,
            "Erro" or "Divergiu" => Chrome.Error,
            _ => Chrome.Light
        };
        if (outcome == null)
            actual.Text = "Reproduza este cenário com a janela de jogo ou verifique todos sem abrir a prévia.";
        else
        {
            List<string> details = [];
            if (outcome.Actual != null) details.Add(outcome.Actual.Describe(source));
            details.AddRange(outcome.Differences);
            details.AddRange(outcome.Errors);
            if (outcome.Kernel != "") details.Add($"{outcome.Kernel}   ·   {outcome.ElapsedMs:N0} ms");
            actual.Text = string.Join("\r\n\r\n", details);
        }
        int passed = book.Cases.Count(c => c.Report?.Status == "Aprovado");
        int failed = book.Cases.Count(c => c.Report?.Status is "Erro" or "Divergiu");
        stats.Text = $"{passed} {(passed == 1 ? "aprovado" : "aprovados")}    ·    {failed} {(failed == 1 ? "falha" : "falhas")}";
        ShowScrollbars();
        UpdateControls();
        cases.Invalidate();
        timeline.Invalidate();
    }

    void UpdateControls()
    {
        bool valid = source.Blocker(Current) == null;
        add.Enabled = !running && book.Cases.Count < PlayTestFile.MaxCases;
        copy.Enabled = add.Enabled;
        delete.Enabled = import.Enabled = export.Enabled = !running;
        report.Enabled = !running && book.Cases.Any(c => c.Report != null);
        runAll.Text = running ? "Interromper" : "Verificar todos";
        runAll.Enabled = !cancelling;
        runAll.BackColor = running ? Color.FromArgb(120, 57, 46) : Chrome.Blue;
        nameField.Enabled = sceneChoice.Enabled = language.Enabled = criteria.Enabled = !running;
        record.Enabled = !running && valid && Available > 0;
        play.Enabled = !running && valid && Current.Steps.Count > 0;
        newLine.Enabled = !running;
        editLine.Enabled = removeLine.Enabled = copyLine.Enabled = !running && HasLine;
        up.Enabled = !running && HasLine && selectedLine > 0;
        down.Enabled = !running && HasLine && selectedLine < Current.Steps.Count - 1;
        rebind.Visible = !valid;
        rebind.Enabled = !running && !valid;
        useActual.Enabled = !running && valid && Current.Report is { Actual: not null, Errors.Length: 0 };
    }
    void CommitName()
    {
        if (loading || running) return;
        string value = nameField.Text.Trim();
        if (value.Length == 0 || value.Any(char.IsControl)) value = Current.Name;
        nameField.Text = value;
        if (value == Current.Name) return;
        Current.Name = value;
        Changed();
    }
    void Changed()
    {
        dirty = true;
        Current.Report = null;
        RefreshData();
        Hint(source.Blocker(Current) ?? "Alterações locais. Use Ctrl+S para salvar o arquivo de testes.");
    }
    bool Replace(PlayTestCase item, int line)
    {
        try
        {
            var candidate = new PlayTestBook { ProjectId = source.Id, Cases = [.. book.Cases] };
            candidate.Cases[selectedCase] = item;
            PlayTestFile.Export(candidate, source);
            book = candidate;
            dirty = true;
            RefreshData();
            SelectLine(line);
            return true;
        }
        catch (Exception ex) { ShowError(ex); return false; }
    }
    void AddCase(bool duplicate)
    {
        if (running) return;
        CommitName();
        string name = Current.Name.Length > 83 ? Current.Name[..83] : Current.Name;
        var item = duplicate ? Current.Duplicate(name + " (cópia)") :
            source.Create("Cenário " + (book.Cases.Count + 1), initial);
        var candidate = new PlayTestBook { ProjectId = source.Id, Cases = [.. book.Cases, item] };
        try
        {
            PlayTestFile.Export(candidate, source);
            book = candidate;
            dirty = true;
            SelectCase(book.Cases.Count - 1);
            nameField.Focus(); nameField.SelectAll();
        }
        catch (Exception ex) { ShowError(ex); }
    }
    void RemoveCase()
    {
        if (running || !Confirm(this, $"Excluir o cenário “{Current.Name}” da lista de testes?")) return;
        book.Cases.RemoveAt(selectedCase);
        if (book.Cases.Count == 0) book.Cases.Add(source.Create("Cenário 1", initial));
        dirty = true;
        SelectCase(Math.Min(selectedCase, book.Cases.Count - 1));
    }
    void EditStep(bool insert)
    {
        if (running || !insert && !HasLine) return;
        using var editor = new PlayTestStepEditor(source, insert ? new() : Current.Steps[selectedLine]);
        if (editor.ShowDialog(this) != DialogResult.OK || editor.Value == null) return;
        var next = Current.Duplicate(Current.Name);
        int index = insert ? selectedLine + 1 : selectedLine;
        if (insert) next.Steps.Insert(index, editor.Value);
        else next.Steps[index] = editor.Value;
        Replace(next, index);
    }
    void CopyStep()
    {
        if (running || !HasLine) return;
        var next = Current.Duplicate(Current.Name);
        next.Steps.Insert(selectedLine + 1, next.Steps[selectedLine]);
        Replace(next, selectedLine + 1);
    }
    void DeleteStep()
    {
        if (running || !HasLine) return;
        var next = Current.Duplicate(Current.Name);
        next.Steps.RemoveAt(selectedLine);
        Replace(next, selectedLine);
    }
    void MoveStep(int direction)
    {
        int to = selectedLine + direction;
        if (running || !HasLine || to < 0 || to >= Current.Steps.Count) return;
        var next = Current.Duplicate(Current.Name);
        (next.Steps[to], next.Steps[selectedLine]) = (next.Steps[selectedLine], next.Steps[to]);
        Replace(next, to);
    }
    void EditCriteria()
    {
        if (running) return;
        using var editor = new PlayTestCriteriaEditor(source, Current.Expected);
        if (editor.ShowDialog(this) != DialogResult.OK) return;
        var next = Current.Duplicate(Current.Name);
        next.Expected = editor.Value;
        Replace(next, selectedLine);
    }
    void Adopt()
    {
        if (running || Current.Report is not { Actual: { } outcome, Errors.Length: 0 }) return;
        if (Current.Expected != null && !Confirm(this, "Substituir a referência atual pelo último resultado?")) return;
        var next = Current.Duplicate(Current.Name);
        next.Expected = outcome;
        if (Replace(next, selectedLine)) Hint("Referência atualizada. Execute novamente para comparar.");
    }
    void Rebind()
    {
        if (running) return;
        if (source.Blocker(Current, false) is string issue) { Hint(issue, true); return; }
        if (!Confirm(this, "Vincular este cenário à versão atual do projeto? O roteiro e os critérios anteriores serão mantidos para comparação."))
            return;
        var next = Current.Duplicate(Current.Name);
        next.Revision = source.Revision;
        if (Replace(next, selectedLine)) Hint("Revisão vinculada. Verifique novamente o cenário.");
    }

    void Launch(bool recording)
    {
        if (running) return;
        CommitName();
        if (source.Blocker(Current) is string message) { Hint(message, true); return; }
        if (recording && Current.Steps.Count != 0 && !Confirm(this,
            "Ao concluir, a nova gravação substituirá as entradas e a referência deste cenário. Deseja gravar?")) return;
        try
        {
            using var player = new PlayTestPlayer(source, Current, recording, Available);
            var result = player.ShowDialog(this);
            if (player.Failure != null) throw new InvalidDataException(player.Failure);
            if (result != DialogResult.OK || player.Report == null)
            {
                Hint(recording ? "Gravação descartada. O roteiro anterior foi preservado." : "Reprodução interrompida.");
                return;
            }
            if (recording)
            {
                if (player.Recording == null || !Replace(player.Recording, 0)) return;
            }
            else Current.Report = player.Report;
            RefreshData();
            LastSummary = $"{Current.Name}   ·   {player.Report.Status}   ·   {player.Report.Steps} passos";
            Hint(player.Notice ?? LastSummary, player.Report.Status is "Divergiu" or "Erro");
        }
        catch (Exception ex)
        {
            Current.Report = PlayTestReport.Failure(Current, ex.Message);
            RefreshData(); ShowError(ex);
        }
    }

    void StopBatch()
    {
        cancelling = true;
        Hint("Interrompendo a verificação…");
        UpdateControls();
        batch?.Dispose();
    }
    async void VerifyAll()
    {
        if (running) { StopBatch(); return; }
        CommitName();
        running = true;
        cancelling = false;
        foreach (var item in book.Cases) item.Report = null;
        RefreshData();
        int completed = 0;
        try
        {
            foreach (var item in book.Cases)
            {
                if (cancelling || IsDisposed) break;
                string prefix = $"Verificando {completed + 1} de {book.Cases.Count}   ·   {item.Name}";
                Hint(prefix);
                try
                {
                    batch = new PlayTestRun(source, item, false);
                    await batch.StartAsync();
                    long last = 0;
                    while (!cancelling && !batch.Finished)
                    {
                        await batch.ReplayNextAsync();
                        if (Environment.TickCount64 - last >= 180 && !IsDisposed)
                        {
                            Hint(prefix + $"   ·   {batch.Elapsed} de {item.Duration} passos");
                            last = Environment.TickCount64;
                        }
                    }
                    if (!cancelling) item.Report = batch.Complete();
                }
                catch (Exception ex)
                {
                    if (!cancelling) item.Report = PlayTestReport.Failure(item, ex.Message);
                }
                finally { batch?.Dispose(); batch = null; }
                if (cancelling || IsDisposed) break;
                completed++;
                RefreshData();
            }
        }
        finally
        {
            if (!IsDisposed)
            {
                string title = cancelling ? "Verificação interrompida" : "Verificação concluída";
                running = cancelling = false;
                RefreshData();
                LastSummary = $"{title}   ·   {completed} de {book.Cases.Count} cenários   ·   {stats.Text}";
                Hint(LastSummary);
                if (closeAfterStop) { closeAfterStop = false; BeginInvoke(Close); }
            }
        }
    }

    void Open()
    {
        if (running) return;
        using var dialog = new OpenFileDialog { Filter = "Testes Somnium|*.somniumtest", Title = "Abrir testes de jogo" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            if (!CanDiscard()) return;
            var read = PlayTestFile.Read(dialog.FileName, source);
            book = read;
            file = dialog.FileName;
            savedTime = File.GetLastWriteTimeUtc(file);
            dirty = false;
            SelectCase(0);
            int stale = book.Cases.Count(c => source.Blocker(c) != null);
            Hint($"Arquivo aberto    ·    {book.Cases.Count} cenários    ·    {stale} para revisar", stale != 0);
        }
        catch (Exception ex) { ShowError(ex); }
    }
    bool Save(bool choose)
    {
        if (running) return false;
        CommitName();
        try
        {
            string? path = file;
            if (choose || path == null || File.GetLastWriteTimeUtc(path) != savedTime)
            {
                using var dialog = new SaveFileDialog
                {
                    Filter = "Testes Somnium|*.somniumtest",
                    Title = "Salvar testes de jogo",
                    DefaultExt = "somniumtest",
                    FileName = path == null ? "Testes.somniumtest" : Path.GetFileName(path),
                    OverwritePrompt = true
                };
                if (dialog.ShowDialog(this) != DialogResult.OK) return false;
                path = dialog.FileName;
            }
            PlayTestFile.Write(path, PlayTestFile.Export(book, source));
            file = path;
            savedTime = File.GetLastWriteTimeUtc(path);
            dirty = false;
            RefreshData();
            Hint("Testes salvos em " + path);
            return true;
        }
        catch (Exception ex) { ShowError(ex); return false; }
    }
    void ExportReport()
    {
        if (running) return;
        try
        {
            using var dialog = new SaveFileDialog
            {
                Filter = "Relatório JSON|*.json",
                Title = "Exportar resultados locais",
                DefaultExt = "json",
                FileName = "Resultados-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".json",
                OverwritePrompt = true
            };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            PlayTestFile.Write(dialog.FileName, PlayTestReport.Export(book, source));
            Hint("Relatório salvo em " + dialog.FileName);
        }
        catch (Exception ex) { ShowError(ex); }
    }
    bool CanDiscard()
    {
        CommitName();
        if (!dirty) return true;
        var answer = MessageBox.Show(this, "Salvar as alterações no arquivo de testes antes de continuar?",
            "Somnium  /  Testes de jogo", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        return answer == DialogResult.No || answer == DialogResult.Yes && Save(false);
    }
    void ClosingDialog(object? sender, FormClosingEventArgs e)
    {
        if (running)
        {
            closeAfterStop = true;
            StopBatch();
            e.Cancel = true;
        }
        else if (!CanDiscard()) e.Cancel = true;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape)
        {
            if (running) StopBatch();
            else Close();
            return true;
        }
        if (running) return base.ProcessCmdKey(ref msg, keyData);
        switch (keyData)
        {
            case Keys.Control | Keys.S: Save(false); return true;
            case Keys.Control | Keys.O: Open(); return true;
            case Keys.Control | Keys.N: AddCase(false); return true;
            case Keys.F5 when play.Enabled: Launch(false); return true;
            case Keys.F6: VerifyAll(); return true;
        }
        if (timeline.Focused)
        {
            switch (keyData)
            {
                case Keys.Insert: EditStep(true); return true;
                case Keys.Enter: EditStep(false); return true;
                case Keys.Delete: DeleteStep(); return true;
                case Keys.Control | Keys.D: CopyStep(); return true;
                case Keys.Up: SelectLine(selectedLine - 1); return true;
                case Keys.Down: SelectLine(selectedLine + 1); return true;
                case Keys.Home: SelectLine(0); return true;
                case Keys.End: SelectLine(Current.Steps.Count - 1); return true;
            }
        }
        if (cases.Focused && keyData is Keys.Up or Keys.Down)
        {
            SelectCase(selectedCase + (keyData == Keys.Up ? -1 : 1));
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
