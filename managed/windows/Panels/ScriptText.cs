// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    // TextArea aproveita a largura toda abaixo da legenda. Multiline mantém
    // a coluna dos outros valores, com um número fixo de linhas.
    void DrawScriptText(Rows ui, Rectangle caption, ScriptField field, string text, Action<string> commit)
    {
        var s = ui.Surface;
        int left = field.TextArea ? ui.Indent : caption.Left;
        int width = Math.Max(12, ui.End - left);
        var font = Face(12.5f);
        const TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding |
            TextFormatFlags.PreserveGraphicsClipping | TextFormatFlags.TextBoxControl;
        var format = field.TextArea ? flags | TextFormatFlags.WordBreak : flags;
        string preview = ScriptField.Preview(text);
        int lines = field.MinLines;
        if (field.MaxLines > lines)
        {
            // A última linha vazia também ocupa uma linha na caixa de edição.
            var measured = TextRenderer.MeasureText(preview.EndsWith('\n') ? preview + " " : preview, font,
                new Size(Math.Max(1, width - 8), int.MaxValue), format);
            lines = Math.Clamp((int)Math.Ceiling((double)measured.Height / font.Height), lines, field.MaxLines);
        }
        var area = new Rectangle(left, field.TextArea ? ui.Y : caption.Top, width, lines * font.Height + 6);
        ui.Y = area.Bottom + 3;
        if (area.Bottom < 0 || area.Top > s.H) return;
        s.Fill(area, Chrome.Field, 2);
        s.Box(area, activeField?.Bounds == Rectangle.Inflate(area, -3, -3)
            ? Chrome.Focus : ui.Enabled && s.Hot(area) ? Chrome.Over : Chrome.Border);
        TextRenderer.DrawText(s.G, preview, font, Rectangle.Inflate(area, -4, -3), Chrome.Light, format);
        s.Area(area, field.Label + "   ·   Enter insere linha, Esc cancela. Clique fora para aplicar.",
            ui.Enabled ? () => EditScriptText(area, field, text, commit) : null, cursor: ui.Enabled ? Cursors.IBeam : null);
    }

    void EditScriptText(Rectangle area, ScriptField field, string text, Action<string> commit)
    {
        if (!CanEdit) return;
        activeField?.Dispose();
        var input = SearchBox(field.Label);
        input.Font = Face(12.5f);
        bool multi = field.MinLines > 0;
        input.Multiline = true;
        input.AcceptsReturn = multi;
        input.WordWrap = field.TextArea;
        input.ScrollBars = multi ? ScrollBars.Vertical : ScrollBars.None;
        input.Bounds = multi ? Rectangle.Inflate(area, -3, -3) : Rectangle.Inflate(area, -2, -1);
        input.MaxLength = 0;
        input.ReadOnly = text.Contains('\0');
        input.Text = ScriptField.WindowsText(text);
        // O limite do projeto conta LF como um caractere. O controle Win32 usa
        // CRLF, por isso MaxLength sozinho cortaria parte de uma colagem válida.
        string initial = input.Text;
        bool excessive = false;
        input.TextChanged += (_, _) =>
        {
            bool invalid = ScriptField.ProjectText(input.Text).Length > ScriptField.TextLimit;
            if (invalid == excessive) return;
            excessive = invalid;
            input.ForeColor = invalid ? Chrome.Error : Chrome.Light;
            if (invalid) Log(field.Label + " • " + ScriptField.TextLimitMessage + " Reduza o texto para aplicar.", true);
        };
        activeField = input;
        details.Controls.Add(input);
        void End(bool accept)
        {
            if (activeField != input) return;
            string result = input.Text;
            activeField = null;
            input.Dispose();
            if (accept && result != initial) details.Guard(() => commit(ScriptField.ProjectText(result)));
            details.Invalidate();
        }
        input.LostFocus += (_, _) => End(true);
        input.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Escape && (multi || e.KeyCode != Keys.Enter)) return;
            e.SuppressKeyPress = true;
            End(e.KeyCode == Keys.Enter);
            details.Focus();
        };
        input.BringToFront();
        input.Focus();
        if (multi) input.Select(0, 0); else input.SelectAll();
    }
}
