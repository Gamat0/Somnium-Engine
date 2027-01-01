// SPDX-License-Identifier: MIT
using System.Runtime.InteropServices;
using Timer = System.Windows.Forms.Timer;

namespace Somnium.Windows;

internal static class CSharpColors
{
    public static readonly Color Body = Hex("#D4D4D4"), Keywords = Hex("#81B8F1"), Types = Hex("#6CDBC6"),
        Numbers = Hex("#B6D8A8"), Strings = Hex("#E6A985"), Comments = Hex("#88AD73"), Methods = Hex("#E3CE92"),
        Flow = Hex("#D5A2DC"), Directives = Hex("#B5B5B5");
    static readonly HashSet<string> Language = new(("abstract as async bool byte char checked class const decimal default " +
        "delegate double dynamic enum event explicit extern false fixed float implicit in int interface internal is lock " +
        "long namespace new nint not null object operator out override params partial private protected public readonly " +
        "record ref required sbyte sealed short sizeof stackalloc static string struct this base true typeof uint ulong " +
        "unchecked unsafe ushort using var virtual void volatile nameof init get set value where with").Split(' '));
    static readonly HashSet<string> Control = new(("await break case catch continue do else finally for foreach goto " +
        "if return switch throw try while yield").Split(' '));

    // A varredura chega à faixa visível com o estado dos comentários e strings
    // multilinha preservado. Roslyn continua sendo a autoridade para a compilação.
    public static void Colorize(string text, int first, int last, Action<int, int, Color> token)
    {
        void Emit(int start, int end, Color color)
        {
            if (end > first && start < last) token(start, end - start, color);
        }
        int n = text.Length;
        for (int i = 0; i < n && i < last;)
        {
            int start = i;
            char c = text[i++], next = i < n ? text[i] : '\0';
            if (c == '/' && next == '/' || c == '#')
            {
                int end = text.IndexOf('\n', i);
                i = end < 0 ? n : end;
                Emit(start, i, c == '#' ? Directives : Comments);
            }
            else if (c == '/' && next == '*')
            {
                int end = text.IndexOf("*/", i + 1, StringComparison.Ordinal);
                i = end < 0 ? n : end + 2;
                Emit(start, i, Comments);
            }
            else if (c == '"' || c == '\'')
            {
                int count = 1;
                while (c == '"' && start + count < n && text[start + count] == '"') count++;
                if (count >= 3)
                {
                    int end = text.IndexOf(new string('"', count), start + count, StringComparison.Ordinal);
                    i = end < 0 ? n : end + count;
                }
                else
                {
                    bool verbatim = c == '"' && start > 0 && (text[start - 1] == '@' ||
                        (start > 1 && text[start - 2] == '@' && text[start - 1] == '$'));
                    while (i < n)
                    {
                        char t = text[i++];
                        if (t == '\\' && !verbatim && i < n) { i++; continue; }
                        if (t == '\n' && !verbatim) break;
                        if (t != c) continue;
                        if (verbatim && i < n && text[i] == '"') { i++; continue; }
                        break;
                    }
                }
                Emit(start, i, Strings);
            }
            else if (char.IsDigit(c))
            {
                while (i < n && (char.IsLetterOrDigit(text[i]) || text[i] is '.' or '_')) i++;
                Emit(start, i, Numbers);
            }
            else if (c == '_' || char.IsLetter(c))
            {
                while (i < n && (char.IsLetterOrDigit(text[i]) || text[i] == '_')) i++;
                if (i <= first) continue;
                string name = text[start..i];
                int j = i;
                while (j < n && char.IsWhiteSpace(text[j])) j++;
                if (Language.Contains(name)) Emit(start, i, Keywords);
                else if (Control.Contains(name)) Emit(start, i, Flow);
                else if (j < n && text[j] == '(') Emit(start, i, Methods);
                else if (char.IsUpper(c)) Emit(start, i, Types);
            }
        }
    }
}

internal sealed class ScriptCodeBox : RichTextBox
{
    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    static extern nint Send(nint handle, int message, nint wparam, nint lparam);
    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    static extern nint SendPoint(nint handle, int message, nint wparam, ref Point value);
    const int SetRedraw = 0xB, GetScrollPos = 0x4DD, SetScrollPos = 0x4DE, SetUndoLimit = 0x452;
    readonly Timer repaint = new() { Interval = 120 };
    readonly List<Revision> past = [], future = [];
    sealed record Revision(string Code, int Start, int Length);
    Revision previous = new("", 0, 0);
    bool reformatting, replaying, moved;
    long lastEdit;
    public event Action? PositionChanged;
    public event Action? ContentEdited;
    internal event Func<Keys, bool>? Assist;
    internal event Action<string>? Rejected;

    public ScriptCodeBox()
    {
        Font = Face(15, false, "Consolas"); BackColor = Hex("#202020"); ForeColor = CSharpColors.Body;
        DetectUrls = false; AcceptsTab = true; WordWrap = false; AutoWordSelection = false;
        BorderStyle = BorderStyle.None; ScrollBars = RichTextBoxScrollBars.Both;
        HideSelection = false; TabStop = true; MaxLength = 1_000_000;
        repaint.Tick += (_, _) => Colorize();
        Resize += (_, _) => Schedule();
        VisibleChanged += (_, _) => Schedule();
        VScroll += (_, _) => { if (!reformatting) { Schedule(); PositionChanged?.Invoke(); } };
        SelectionChanged += (_, _) =>
        {
            if (reformatting || replaying) return;
            if (previous.Code == Text)
            {
                if (previous.Start != SelectionStart || previous.Length != SelectionLength) moved = true;
                previous = previous with { Start = SelectionStart, Length = SelectionLength };
            }
            PositionChanged?.Invoke();
        };
        TextChanged += (_, _) =>
        {
            if (reformatting || replaying) return;
            string current = Text;
            if (current == previous.Code) return;
            long now = Environment.TickCount64;
            if (moved || now - lastEdit > 650 || previous.Length > 0 || past.Count == 0 ||
                Math.Abs(previous.Code.Length - current.Length) != 1)
                Push(past, previous);
            lastEdit = now;
            moved = false;
            previous = new(current, SelectionStart, SelectionLength);
            future.Clear();
            Schedule();
            ContentEdited?.Invoke(); PositionChanged?.Invoke();
        };
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        // A coloração do RichEdit também cria unidades de edição. Guardamos
        // apenas revisões do texto para que uma ação de desfazer sempre o altere.
        Send(Handle, SetUndoLimit, 0, 0);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) repaint.Dispose();
        base.Dispose(disposing);
    }

    static void Push(List<Revision> stack, Revision value)
    {
        stack.Add(value);
        if (stack.Count > 100 || stack.Count > 1 && stack.Sum(r => (long)r.Code.Length) > 4_000_000)
            stack.RemoveAt(0);
    }

    void ShowRevision(Revision revision)
    {
        replaying = true;
        try
        {
            Text = revision.Code;
            Select(Math.Min(revision.Start, TextLength), Math.Min(revision.Length, Math.Max(0, TextLength - revision.Start)));
            previous = new(Text, SelectionStart, SelectionLength);
            moved = true;
            ScrollToCaret();
        }
        finally { replaying = false; }
        Schedule(); PositionChanged?.Invoke();
    }

    public void LoadSource(string code)
    {
        past.Clear(); future.Clear();
        ShowRevision(new(code.ReplaceLineEndings("\n"), 0, 0));
    }

    public void Replay(bool forward)
    {
        var from = forward ? future : past;
        if (from.Count == 0) return;
        Push(forward ? past : future, previous);
        var next = from[^1];
        from.RemoveAt(from.Count - 1);
        ShowRevision(next);
        ContentEdited?.Invoke();
    }

    void Schedule()
    {
        if (reformatting || Disposing || IsDisposed) return;
        repaint.Stop();
        if (Visible && IsHandleCreated) repaint.Start();
    }

    internal void Colorize()
    {
        repaint.Stop();
        if (!IsHandleCreated || !Visible || IsDisposed || reformatting || TextLength == 0) return;
        int start = SelectionStart, length = SelectionLength;
        string source = Text;
        int first = Math.Max(0, GetCharIndexFromPosition(new(1, 1)) - 120);
        int last = Math.Min(source.Length, GetCharIndexFromPosition(new(Width - 1, Height - 1)) + 512);
        if (last <= first) return;
        Point scroll = default;
        reformatting = true;
        SendPoint(Handle, GetScrollPos, 0, ref scroll);
        Send(Handle, SetRedraw, 0, 0);
        try
        {
            Select(first, last - first);
            SelectionColor = CSharpColors.Body;
            CSharpColors.Colorize(source, first, last, (at, count, tone) =>
            {
                int begin = Math.Max(first, at);
                Select(begin, Math.Min(last, at + count) - begin);
                SelectionColor = tone;
            });
        }
        finally
        {
            Select(start, length);
            SendPoint(Handle, SetScrollPos, 0, ref scroll);
            Send(Handle, SetRedraw, 1, 0);
            reformatting = false;
            Invalidate();
        }
    }

    public void Locate(int line, int column, int length = 0)
    {
        int at = GetFirstCharIndexFromLine(Math.Max(0, line - 1));
        if (at < 0) at = TextLength;
        int end = Text.IndexOf('\n', Math.Min(at, TextLength));
        if (end < 0) end = TextLength;
        int position = Math.Clamp(at + Math.Max(0, column - 1), at, end);
        Select(position, Math.Min(Math.Max(0, length), TextLength - position));
        Focus(); ScrollToCaret(); Schedule();
    }

    public void DrawNumbers(Graphics g, Rectangle area, IEnumerable<ScriptIssue> diagnostics)
    {
        if (!IsHandleCreated || Width < 5 || Height < 5) return;
        int first = GetLineFromCharIndex(GetCharIndexFromPosition(new(0, 0)));
        int current = GetLineFromCharIndex(SelectionStart);
        var lines = diagnostics.ToLookup(i => i.Line - 1);
        for (int i = Math.Max(first, 0); i <= first + Math.Max(8, Height / 8 + 2); i++)
        {
            int index = GetFirstCharIndexFromLine(i);
            if (index < 0) break;
            int y = GetPositionFromCharIndex(index).Y;
            if (y > area.Bottom) break;
            var label = new Rectangle(0, y, area.Width - 12, Font.Height);
            TextRenderer.DrawText(g, (i + 1).ToString(), Face(13, false, "Consolas"), label,
                i == current ? Color.White : Hex("#939393"), TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            if (lines.Contains(i))
            {
                using var ink = new SolidBrush(lines[i].Any(d => d.Error) ? Hex("#FA8072") : Hex("#FFD282"));
                g.FillEllipse(ink, 5, y + 6, 7, 7);
            }
        }
    }

    public bool FindText(string value, bool reverse)
    {
        if (string.IsNullOrEmpty(value)) return false;
        string text = Text;
        if (text.Length == 0) return false;
        const StringComparison match = StringComparison.OrdinalIgnoreCase;
        int at;
        if (reverse)
        {
            at = SelectionStart == 0 ? -1 : text.LastIndexOf(value, SelectionStart - 1, match);
            if (at < 0) at = text.LastIndexOf(value, match);
        }
        else
        {
            at = text.IndexOf(value, SelectionStart + SelectionLength, match);
            if (at < 0) at = text.IndexOf(value, match);
        }
        if (at < 0) return false;
        Select(at, value.Length); ScrollToCaret(); Schedule();
        return true;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData) =>
        Command(keyData) || base.ProcessCmdKey(ref msg, keyData);

    internal bool Command(Keys keyData)
    {
        if (Assist?.Invoke(keyData) == true) return true;
        switch (keyData)
        {
            case Keys.Control | Keys.Z: Replay(false); return true;
            case Keys.Control | Keys.Y:
            case Keys.Control | Keys.Shift | Keys.Z: Replay(true); return true;
            case Keys.Control | Keys.V:
            case Keys.Shift | Keys.Insert:
                try
                {
                    if (!Clipboard.ContainsText()) return true;
                    string paste = Clipboard.GetText().ReplaceLineEndings("\n");
                    if (TextLength - SelectionLength + paste.Length <= 250_000) SelectedText = paste;
                    else Rejected?.Invoke("Colar ultrapassaria 250 mil caracteres. O texto foi preservado.");
                }
                catch (ExternalException) { Rejected?.Invoke("Não foi possível ler a área de transferência."); }
                return true;
            case Keys.Control | Keys.OemQuestion:
            case Keys.Control | Keys.Divide:
                Comment();
                return true;
            case Keys.Tab:
            case Keys.Shift | Keys.Tab:
                Indent(keyData.HasFlag(Keys.Shift));
                return true;
            case Keys.Enter:
                string text = Text;
                int start = Math.Max(0, GetFirstCharIndexFromLine(GetLineFromCharIndex(SelectionStart)));
                string lead = text[start..Math.Max(start, SelectionStart)];
                int spaces = lead.TakeWhile(c => c == ' ' || c == '\t').Count();
                string prefix = lead[..spaces];
                bool brace = lead.TrimEnd().EndsWith('{');
                var inserted = "\n" + prefix + (brace ? "    " : "");
                if (brace && SelectionLength == 0 && SelectionStart < text.Length && text[SelectionStart] == '}')
                {
                    int middle = SelectionStart + inserted.Length;
                    SelectedText = inserted + "\n" + prefix;
                    Select(middle, 0);
                }
                else SelectedText = inserted;
                return true;
        }
        return false;
    }

    (int First, int Last) SelectedLines()
    {
        var text = Text;
        int a = Math.Max(0, GetFirstCharIndexFromLine(GetLineFromCharIndex(SelectionStart)));
        int b = SelectionStart + SelectionLength;
        if (b > a && text[b - 1] == '\n') b--;
        else { b = text.IndexOf('\n', b); if (b < 0) b = text.Length; }
        return (a, b);
    }

    void Comment()
    {
        var (a, b) = SelectedLines();
        var lines = Text[a..b].Split('\n');
        bool remove = lines.All(s => string.IsNullOrWhiteSpace(s) || s.TrimStart().StartsWith("//"));
        string Modify(string line)
        {
            string trimmed = line.TrimStart();
            if (trimmed.Length == 0) return line;
            int at = line.Length - trimmed.Length;
            return remove ? line.Remove(at, trimmed.StartsWith("// ") ? 3 : 2) : line.Insert(at, "// ");
        }
        string updated = string.Join('\n', lines.Select(Modify));
        Select(a, b - a); SelectedText = updated; Select(a, updated.Length);
    }

    void Indent(bool reverse)
    {
        if (SelectionLength == 0 && !reverse)
        {
            int column = SelectionStart - Math.Max(GetFirstCharIndexOfCurrentLine(), 0);
            SelectedText = new string(' ', 4 - column % 4);
            return;
        }
        var (a, b) = SelectedLines();
        string Unindent(string s) => s.StartsWith('\t') ? s[1..] : s[s.Take(4).TakeWhile(c => c == ' ').Count()..];
        string updated = string.Join('\n', Text[a..b].Split('\n').Select(s => reverse ? Unindent(s) : "    " + s));
        Select(a, b - a); SelectedText = updated; Select(a, updated.Length);
    }
}
