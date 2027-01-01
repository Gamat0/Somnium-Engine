// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

// Cada aba mantém seu próprio histórico. A compilação lê uma cópia do texto
// e não executa componentes nem altera o projeto por conta própria.
internal sealed class ScriptWorkbench : Form
{
    static readonly Color TopStrip = Hex("#171717"), TabStrip = Hex("#282828"), Field = Hex("#383838"),
        TextColor = Hex("#DCDCDC"), Quiet = Hex("#ADADAD"), Selected = Hex("#2C5D86"),
        ErrorColor = Hex("#FF8980"), WarningColor = Hex("#E5BC71");
    readonly Func<ScriptSource[], ScriptAnalysis?, bool, bool> apply;
    readonly Action<ScriptAnalysis> diagnostics;
    readonly Func<ScriptAnalysis, IEnumerable<ScriptIssue>>? bindings;
    readonly List<ScriptSource> saved;
    readonly Dictionary<string, ScriptCodeBox> buffers = [];
    readonly Surface toolbar = new() { BackColor = TopStrip }, header = new() { BackColor = TabStrip },
        source = new() { BackColor = Hex("#202020") }, gutter = new() { BackColor = Hex("#252525") },
        nav = new() { BackColor = Hex("#303030") },
        search = new() { BackColor = Field, Visible = false };
    readonly TextBox query = Input("", 190), replacement = Input("", 160);
    readonly ListBox scripts = List(), issues = List();
    readonly ListBox completions = new()
    {
        Font = Face(14, false, "Consolas"),
        BorderStyle = BorderStyle.FixedSingle,
        BackColor = Field,
        ForeColor = TextColor,
        Visible = false,
        IntegralHeight = false,
        TabStop = false
    };
    int completionStart;
    readonly Label position = Caption("", 202, 23, TextColor, 12),
        status = Caption("", 650, 23, TextColor, 12), title = Caption("", 250, 27, TextColor, 13, true);
    readonly Label message = Caption("", 500, 21, Quiet, 12);
    readonly Button build;
    ScriptSource current;
    string? newFile;
    ScriptAnalysis? analysis;
    NativeSession? worker;
    bool compiling, hasErrors, approvedClose;
    ScriptCodeBox Editor => buffers[current.Id];

    static ListBox List() => new()
    {
        BackColor = Hex("#303030"),
        ForeColor = TextColor,
        DrawMode = DrawMode.OwnerDrawFixed,
        BorderStyle = BorderStyle.None,
        ItemHeight = 23,
        Font = Face(13),
        IntegralHeight = false,
        HorizontalScrollbar = true
    };

    public ScriptWorkbench(List<ScriptSource> files, string id, bool create, string scope,
        ScriptAnalysis? prior, Func<ScriptSource[], ScriptAnalysis?, bool, bool> onApply, Action<ScriptAnalysis> onDiagnostics,
        Func<ScriptAnalysis, IEnumerable<ScriptIssue>>? checkBindings = null)
    {
        saved = files;
        current = files.Single(f => f.Id == id);
        newFile = create ? id : null;
        apply = onApply;
        diagnostics = onDiagnostics;
        bindings = checkBindings;
        analysis = prior;
        Text = "Somnium   /   C#";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = TopStrip; ForeColor = TextColor; Font = Face(13);
        AutoScaleMode = AutoScaleMode.None;
        ShowInTaskbar = false; KeyPreview = true;
        MinimumSize = new Size(864, 550);
        ClientSize = new Size(1130, 750);
        Controls.AddRange([toolbar, nav, source, header, search, issues, message, status, position]);
        var caption = toolbar.Add(Caption("C#    /    " + scope, 230, 33, TextColor, 13, true), 13, 1);
        caption.AutoEllipsis = true;
        int right = 8;
        Button Command(string text, int width, string tooltip, Action action, bool primary = false)
        {
            var button = Btn(text, width, action, false, tooltip);
            right += width;
            toolbar.Add(button, ClientSize.Width - right, 5);
            button.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            button.BackColor = primary ? Selected : Field;
            button.ForeColor = TextColor;
            button.Font = Face(12, primary);
            button.Height = 25;
            button.FlatAppearance.MouseOverBackColor = Hex("#535353");
            right += 4;
            return button;
        }
        toolbar.Width = ClientSize.Width;
        Command("Fechar", 61, "Esc", Close);
        Command("Salvar projeto", 103, "Aplicar e salvar o arquivo .somnium   Ctrl + Shift + S", () => Commit(true));
        Command("Aplicar", 76, "Aplicar as fontes ao projeto   Ctrl + S", () => Commit(false), true);
        build = Command("Compilar", 80, "Verificar o código aberto   Ctrl + Enter", Compile);
        Command("Localizar", 75, "Localizar e substituir   Ctrl + F", () => Search(true));
        Command("Refazer", 64, "Ctrl + Y", () => Editor.Replay(true));
        Command("Desfazer", 72, "Ctrl + Z", () => Editor.Replay(false));
        toolbar.Resize += (_, _) => caption.Width = Math.Max(42, toolbar.Width - right - 22);
        nav.Add(Caption("Arquivos C#", 176, 28, TextColor, 13, true), 11, 0);
        nav.Add(scripts, 0, 28);
        scripts.DrawItem += DrawFile;
        scripts.SelectedIndexChanged += (_, _) => { if (scripts.SelectedIndex >= 0) Open(saved[scripts.SelectedIndex]); };
        foreach (var file in files) scripts.Items.Add(file.Name);
        header.Add(title, 12, 0);
        source.Controls.AddRange([gutter, completions]);
        completions.DoubleClick += (_, _) => InsertCompletion();
        completions.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { InsertCompletion(); e.SuppressKeyPress = true; }
            if (e.KeyCode == Keys.Escape) { completions.Hide(); Editor.Focus(); e.SuppressKeyPress = true; }
        };
        completions.LostFocus += (_, _) => completions.Hide();
        gutter.Paint += (_, e) =>
        {
            if (!buffers.TryGetValue(current.Id, out var editor)) return;
            editor.DrawNumbers(e.Graphics, gutter.ClientRectangle,
                issues.Items.Cast<ScriptIssue>().Where(issue => issue.File == current.Name));
        };

        issues.BackColor = Hex("#242424");
        issues.DrawItem += DrawIssue;
        issues.DoubleClick += (_, _) => Jump();
        issues.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { Jump(); e.SuppressKeyPress = true; } };
        message.BackColor = Field;
        message.Padding = new Padding(9, 0, 0, 0);
        position.TextAlign = ContentAlignment.MiddleRight;
        status.Padding = new Padding(10, 0, 0, 0);
        position.Padding = new Padding(0, 0, 10, 0);
        SetupSearch();
        Resize += (_, _) => Arrange();
        FormClosing += ConfirmClose;
        FormClosed += (_, _) => { worker?.Dispose(); worker = null; };
        scripts.SelectedIndex = files.FindIndex(f => f.Id == id);
        Arrange();
        if (prior != null) ShowIssues(WithBindings(prior));
        else SetStatus("Ctrl + Espaço sugere código   ·   Ctrl + Enter compila   ·   F4 vai ao próximo erro");
    }

    void Arrange()
    {
        int w = ClientSize.Width, h = ClientSize.Height;
        int l = Math.Clamp(w / 5, 174, 271);
        int b = Math.Clamp(h / 6, 96, 200);
        int r = w - l - 2;
        toolbar.SetBounds(0, 0, w, 35);
        nav.SetBounds(0, 36, l, h - b - 82);
        scripts.Size = new Size(l, Math.Max(16, nav.Height - 28));
        header.SetBounds(l + 2, 36, r, 27);
        title.Width = r - 24;
        search.SetBounds(l + 2, 63, r, 33);
        int top = search.Visible ? 96 : 64;
        source.SetBounds(l + 2, top, r, h - top - b - 46);
        gutter.SetBounds(0, 0, 59, source.Height);
        foreach (var editor in buffers.Values) editor.SetBounds(65, 0, r - 65, source.Height);
        message.SetBounds(0, h - 45 - b, w, 21);
        issues.SetBounds(0, h - b - 24, w, b);
        status.SetBounds(0, h - 23, w - 222, 23);
        position.SetBounds(w - 222, h - 23, 222, 23);
        status.BackColor = position.BackColor = TabStrip;
    }

    public void ShowAt(Form owner, int line, int column)
    {
        Shown += (_, _) => Editor.Locate(line, column);
        ShowDialog(owner);
    }

    void Open(ScriptSource file)
    {
        completions.Hide();
        if (buffers.TryGetValue(current.Id, out var active)) active.Hide();
        current = file;
        if (!buffers.TryGetValue(file.Id, out var code))
        {
            code = new ScriptCodeBox();
            buffers[file.Id] = code;
            source.Controls.Add(code);
            code.LoadSource(file.Code);
            code.ContentEdited += Edited;
            code.PositionChanged += UpdateCaret;
            code.Rejected += text => SetStatus(text, true);
            code.Assist += Assist;
            code.MouseDown += (_, _) => completions.Hide();
            code.LostFocus += (_, _) =>
            {
                if (!completions.Visible || !IsHandleCreated || Disposing) return;
                BeginInvoke(() => { if (!completions.Focused && !code.Focused) completions.Hide(); });
            };
            code.Size = new Size(Math.Max(10, source.Width - 65), source.Height);
            code.Left = 65;
        }
        code.Show(); code.Focus();
        UpdateTitle(); UpdateCaret();
    }

    string TextOf(ScriptSource file)
    {
        if (!buffers.TryGetValue(file.Id, out var editor)) return file.Code;
        string text = editor.Text;
        if (file.Code.ReplaceLineEndings("\n") == text) return file.Code;
        return text;
    }
    bool Changed(ScriptSource file) => file.Id == newFile || TextOf(file) != file.Code;
    bool Dirty => saved.Any(Changed);
    ScriptSource[] Draft() => saved.Select(f => f with { Code = TextOf(f) }).ToArray();

    void UpdateTitle()
    {
        title.Text = current.Name + (Changed(current) ? "  •  alterações pendentes" : "");
        Text = (Dirty ? "* " : "") + current.Name + "   —   Somnium   /   Editor C#";
        scripts.Invalidate();
    }

    void UpdateCaret()
    {
        if (!buffers.TryGetValue(current.Id, out var code)) return;
        int offset = code.SelectionStart;
        int line = Math.Max(0, code.GetLineFromCharIndex(offset));
        int col = offset - Math.Max(0, code.GetFirstCharIndexFromLine(line));
        position.Text = $"Linha {line + 1}   Coluna {col + 1}    UTF-8";
        gutter.Invalidate();
    }

    void Edited()
    {
        analysis = null;
        issues.Items.Clear();
        message.Text = "Console   /   O código mudou. Compile novamente para obter os diagnósticos.";
        UpdateTitle();
        SetStatus("Ctrl + S aplica   ·   Ctrl + Shift + S salva em disco   ·   Ctrl + Espaço sugere código");
        if (completions.Visible) Suggest(false);
    }

    void Suggest(bool requested)
    {
        try
        {
            var results = ScriptCompletion.Index.Value.Find(Editor.Text, Editor.SelectionStart, out completionStart);
            if (results.Length == 0)
            {
                completions.Hide();
                if (requested) SetStatus("Nenhuma sugestão da API da Somnium para este trecho.");
                return;
            }
            completions.BeginUpdate();
            completions.Items.Clear();
            completions.Items.AddRange(results);
            completions.SelectedIndex = 0;
            completions.EndUpdate();
            var point = Editor.GetPositionFromCharIndex(Editor.SelectionStart);
            int height = Math.Min(10, results.Length) * completions.ItemHeight + 5;
            int y = point.Y + Editor.Font.Height + 2;
            if (y + height > source.Height) y = Math.Max(0, point.Y - height);
            completions.SetBounds(Math.Clamp(point.X + Editor.Left, Editor.Left, source.Width - 302), y, 300, height);
            completions.BringToFront();
            completions.Show();
            SetStatus("Sugestões da API   ·   Use ↑ ↓ para escolher, Tab para inserir e Esc para cancelar.");
        }
        catch (Exception ex) { completions.Hide(); SetStatus(ex.Message, true); }
    }

    void InsertCompletion()
    {
        if (completions.SelectedItem is not ScriptCompletion.Suggestion entry) return;
        completions.Hide();
        int length = Editor.SelectionStart + Editor.SelectionLength - completionStart;
        if (length < 0) return;
        Editor.Select(completionStart, length);
        Editor.SelectedText = entry.Text;
        Editor.Select(completionStart + entry.Text.Length - entry.Backtrack, 0);
        Editor.Focus(); Editor.ScrollToCaret();
    }

    bool Assist(Keys key)
    {
        if (key == (Keys.Control | Keys.Space)) { Suggest(true); return true; }
        if (!completions.Visible) return false;
        int n = completions.Items.Count;
        switch (key)
        {
            case Keys.Up: completions.SelectedIndex = (completions.SelectedIndex + n - 1) % n; return true;
            case Keys.Down: completions.SelectedIndex = (completions.SelectedIndex + 1) % n; return true;
            case Keys.Tab:
            case Keys.Enter: InsertCompletion(); return true;
            case Keys.Escape: completions.Hide(); SetStatus("Sugestões fechadas."); return true;
            case Keys.Back: return false;
        }
        if (key.HasFlag(Keys.Control) || (key & Keys.KeyCode) is not (>= Keys.A and <= Keys.Z or >= Keys.D0 and <= Keys.D9))
            completions.Hide();
        return false;
    }

    static void Symbol(Graphics g, Color color, int x, int y, bool error)
    {
        using var brush = new SolidBrush(color);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (error) g.FillEllipse(brush, x, y, 13, 13);
        else g.FillPolygon(brush, new Point[] { new(x + 7, y), new(x + 14, y + 13), new(x, y + 13) });
        using var pen = new Pen(TopStrip, 1.5f);
        if (error) { g.DrawLine(pen, x + 4, y + 4, x + 9, y + 9); g.DrawLine(pen, x + 4, y + 9, x + 9, y + 4); }
        else { g.DrawLine(pen, x + 7, y + 5, x + 7, y + 9); g.DrawLine(pen, x + 7, y + 10, x + 7, y + 11); }
    }

    void DrawFile(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= saved.Count) return;
        var file = saved[e.Index];
        var g = e.Graphics;
        bool selected = e.State.HasFlag(DrawItemState.Selected);
        using var brush = new SolidBrush(selected ? Selected : scripts.BackColor);
        g.FillRectangle(brush, e.Bounds);
        int x = e.Bounds.Left + 8, y = e.Bounds.Top + 4;
        using var pen = new Pen(Hex("#87D1BE"));
        g.DrawLines(pen, new Point[] { new(x, y), new(x + 9, y), new(x + 13, y + 4), new(x + 13, y + 14), new(x, y + 14), new(x, y) });
        g.DrawLines(pen, new Point[] { new(x + 9, y), new(x + 9, y + 4), new(x + 13, y + 4) });
        for (int i = 0; i < 2; ++i)
        {
            g.DrawLine(pen, x + 3 + i * 3, y + 12, x + 4 + i * 3, y + 5);
            g.DrawLine(pen, x + 1, y + 7 + i * 3, x + 9, y + 7 + i * 3);
        }
        PaintText(g, file.Name + (Changed(file) ? " *" : ""), new Rectangle(x + 19, e.Bounds.Y, e.Bounds.Width - 28, 23),
            13, selected ? Color.White : TextColor);
    }

    void DrawIssue(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= issues.Items.Count || issues.Items[e.Index] is not ScriptIssue issue) return;
        var g = e.Graphics;
        using var brush = new SolidBrush(e.State.HasFlag(DrawItemState.Selected) ? Selected : issues.BackColor);
        g.FillRectangle(brush, e.Bounds);
        Symbol(g, issue.Error ? ErrorColor : WarningColor, e.Bounds.X + 9, e.Bounds.Y + 5, issue.Error);
        TextRenderer.DrawText(g, issue.ToString(), issues.Font,
            new Rectangle(e.Bounds.X + 30, e.Bounds.Y, Math.Max(e.Bounds.Width, issues.HorizontalExtent), 23), TextColor,
            TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }

    void Jump()
    {
        if (issues.SelectedItem is not ScriptIssue issue) return;
        int index = saved.FindIndex(f => f.Name == issue.File);
        if (index < 0) return;
        scripts.SelectedIndex = index;
        Editor.Locate(issue.Line, issue.Column, issue.Length);
    }

    ScriptAnalysis WithBindings(ScriptAnalysis info) => bindings == null || !info.Success
        ? info : info with { Issues = [.. info.Issues, .. bindings(info)] };

    void ShowIssues(ScriptAnalysis info)
    {
        issues.BeginUpdate();
        issues.Items.Clear();
        int max = 0;
        foreach (var issue in info.Issues)
        {
            issues.Items.Add(issue);
            max = Math.Max(max, TextRenderer.MeasureText(issue.ToString(), issues.Font).Width + 36);
        }
        issues.HorizontalExtent = max;
        issues.EndUpdate();
        int errors = info.Issues.Count(i => i.Error), warnings = info.Issues.Count - errors;
        message.Text = $"Console     {errors} erros    {warnings} avisos     ·     Dois cliques abrem a posição no código.";
        SetStatus(info.Success ? "Compilação concluída." : "Corrija os erros indicados no Console.", errors > 0);
        gutter.Invalidate();
    }

    void SetStatus(string text, bool error = false)
    {
        status.Text = text;
        status.ForeColor = error ? ErrorColor : TextColor;
        hasErrors = error;
    }

    internal async Task VerifyCode()
    {
        if (compiling) return;
        compiling = true;
        build.Enabled = false;
        SetStatus("Compilando C#…");
        try
        {
            var sources = Draft();
            ScriptWorkspace.Validate(sources);
            worker ??= new NativeSession();
            var result = await ScriptAnalysis.Analyze(worker, sources);
            if (IsDisposed || Disposing) return;
            if (!sources.SequenceEqual(Draft()))
            {
                SetStatus("O código mudou durante a compilação. Compile novamente.");
                return;
            }
            analysis = result;
            var report = WithBindings(result);
            ShowIssues(report);
            diagnostics(report);
        }
        catch (Exception ex)
        {
            if (!IsDisposed) SetStatus(ex.Message, true);
            worker?.Dispose(); worker = null;
        }
        finally
        {
            compiling = false;
            if (!IsDisposed) build.Enabled = true;
        }
    }
    async void Compile() => await VerifyCode();

    bool Commit(bool disk)
    {
        try
        {
            var sources = Draft();
            ScriptWorkspace.Validate(sources);
            bool written = apply(sources, analysis, disk);
            saved.Clear();
            saved.AddRange(sources);
            current = saved.First(f => f.Id == current.Id);
            newFile = null;
            UpdateTitle();
            if (!written)
            {
                SetStatus("Fontes aplicadas em memória. O arquivo do projeto não foi salvo.", true);
                return false;
            }
            SetStatus(disk ? "Projeto salvo em disco." : "Fontes aplicadas ao projeto. Ctrl + Shift + S salva em disco.");
            return true;
        }
        catch (Exception ex) { SetStatus(ex.Message, true); return false; }
    }

    void ConfirmClose(object? sender, FormClosingEventArgs e)
    {
        if (approvedClose || !Dirty) return;
        var answer = MessageBox.Show(this, "Aplicar as alterações de código ao projeto antes de fechar?",
            "Somnium   /   C#", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (answer == DialogResult.Cancel || answer == DialogResult.Yes && !Commit(false)) e.Cancel = true;
        else approvedClose = true;
    }

    void SetupSearch()
    {
        search.Add(query, 7, 5); search.Add(replacement, 203, 5);
        foreach (var input in new[] { query, replacement })
        {
            input.BackColor = TopStrip; input.Font = Face(13);
            input.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    if (input == replacement) Replace(false); else FindNext(e.Shift);
                    e.SuppressKeyPress = true;
                }
            };
        }
        query.PlaceholderText = "Localizar";
        replacement.PlaceholderText = "Substituir";
        void ButtonAt(string label, int x, int width, Action action)
        {
            var b = search.Add(Btn(label, width, action), x, 4);
            b.Font = Face(12); b.Height = 24; b.BackColor = Hex("#505050");
        }
        ButtonAt("Anterior", 369, 64, () => FindNext(true));
        ButtonAt("Próximo", 437, 64, () => FindNext(false));
        ButtonAt("Substituir", 505, 73, () => Replace(false));
        ButtonAt("Tudo", 582, 48, () => Replace(true));
        ButtonAt("×", 634, 25, () => Search(false));
    }

    void Search(bool visible)
    {
        search.Visible = visible;
        Arrange();
        if (!visible) { Editor.Focus(); return; }
        if (Editor.SelectionLength is > 0 and <= 128 && !Editor.SelectedText.Contains('\n')) query.Text = Editor.SelectedText;
        query.Focus(); query.SelectAll();
    }

    void FindNext(bool reverse)
    {
        if (query.TextLength == 0) { Search(true); return; }
        bool hit = Editor.FindText(query.Text, reverse);
        if (!hit || hasErrors) SetStatus(hit ? "Ocorrência encontrada." : "Texto não encontrado.", !hit);
    }

    void Replace(bool all)
    {
        if (query.TextLength == 0) return;
        if (all)
        {
            string original = Editor.Text, find = query.Text, replace = replacement.Text;
            long occurrences = 0;
            int at = 0;
            while ((at = original.IndexOf(find, at, StringComparison.OrdinalIgnoreCase)) >= 0)
            {
                occurrences++;
                at += find.Length;
            }
            if (original.Length + occurrences * (replace.Length - find.Length) > 250_000)
            { SetStatus("A substituição ultrapassaria 250 mil caracteres.", true); return; }
            var updated = original.Replace(find, replace, StringComparison.OrdinalIgnoreCase);
            if (updated != original)
            {
                Editor.SelectAll(); Editor.SelectedText = updated;
                SetStatus($"Substituição concluída em {occurrences} ocorrências.");
            }
            else if (occurrences == 0) SetStatus("Texto não encontrado.", true);
        }
        else
        {
            if (Editor.SelectedText.Equals(query.Text, StringComparison.OrdinalIgnoreCase))
                Editor.SelectedText = replacement.Text;
            FindNext(false);
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Escape: if (search.Visible) Search(false); else Close(); return true;
            case Keys.Control | Keys.Enter: Compile(); return true;
            case Keys.Control | Keys.S: Commit(false); return true;
            case Keys.Control | Keys.Shift | Keys.S: Commit(true); return true;
            case Keys.Control | Keys.F: Search(true); return true;
            case Keys.Control | Keys.H: Search(true); replacement.Focus(); return true;
            case Keys.F3: FindNext(false); return true;
            case Keys.Shift | Keys.F3: FindNext(true); return true;
            case Keys.F4:
                if (issues.Items.Count > 0) { issues.SelectedIndex = (issues.SelectedIndex + 1) % issues.Items.Count; Jump(); }
                return true;
            case Keys.Control | Keys.Tab:
                scripts.SelectedIndex = (scripts.SelectedIndex + 1) % saved.Count;
                return true;
            case Keys.Control | Keys.G:
                if (int.TryParse(Ask(this, "Ir para a linha", "1"), out int line) && line > 0) Editor.Locate(line, 1);
                return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
