// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class ScriptMonitorDialog
{
    static string Inline(string text) => text.Replace("\r", "").Replace("\n", " ↵ ");
    static Color Tone(bool selected) => selected ? Chrome.Light : Chrome.Text;
    static Color Background(bool selected, bool hot, int index) =>
        selected ? Chrome.Blue : hot ? Chrome.Selected : index % 2 == 0 ? Chrome.Row : Chrome.Body;

    void Filter()
    {
        string query = filter.Text.Trim();
        visible = query.Length == 0 ? monitor.Instances : monitor.Instances.Where(i =>
            new[] { i.Name, i.Type, i.Owner, i.Component }.Any(s =>
                s.Contains(query, StringComparison.OrdinalIgnoreCase))).ToArray();
        instanceTitle.Text = query.Length == 0 ? $"Instâncias ({visible.Length})" :
            $"Instâncias ({visible.Length} de {monitor.Instances.Length})";
        instances.Invalidate();
    }

    static void Reveal(DockSurface panel, int index, int height)
    {
        if (index < 0) return;
        int start = index * height;
        if (start < panel.Offset) panel.Offset = start;
        else if (start + height > panel.Offset + panel.Height)
            panel.Offset = Math.Max(0, start + height - panel.Height);
        panel.Invalidate();
    }

    void PaintInstances(Sheet s)
    {
        int total = visible.Length * InstanceH;
        instances.Clamp(total, s.H);
        if (visible.Length == 0)
        {
            s.Icon("script", s.W / 2 - 13, s.H / 2 - 44, 26, Chrome.Quiet);
            s.Label(!ready ? "Aguardando a sessão" : "Nenhuma instância",
                new(12, s.H / 2 - 11, s.W - 24, 23), Chrome.Light, 13, true, 1);
            s.Label(filter.Text.Length == 0 ? "Scripts C# da cena em execução" : "Revise o texto do filtro.",
                new(12, s.H / 2 + 15, s.W - 24, 20), Chrome.Text, 12, false, 1);
            return;
        }
        for (int i = instances.Offset / InstanceH; i < visible.Length; ++i)
        {
            int y = i * InstanceH - instances.Offset;
            if (y >= s.H) break;
            var item = visible[i];
            bool selected = item.Same(monitor.Selected), watched = item.Same(monitor.Condition?.Script);
            Rectangle r = new(0, y, s.W, InstanceH - 1);
            s.Fill(r, Background(selected, s.Hot(r), i));
            if (watched) s.Fill(new(0, y, 3, r.Height), Warn);
            s.Icon("script", 10, y + 13, 18);
            s.Label(item.Name, new(35, y + 2, s.W - 50, 21), item.Active || selected ? Chrome.Light : Chrome.Quiet, 12.5f, true);
            string suffix = item.Component[..Math.Min(6, item.Component.Length)];
            s.Label(item.Type + "  ·  " + suffix, new(35, y + 22, s.W - 138, 20), Tone(selected), 12);
            s.Label(item.Status, new(s.W - 98, y + 22, 81, 20), item.Active ? Success : Tone(selected), 11.5f, false, 2);
            string tooltip = $"{item.Name}  /  {item.Type}\nObjeto {item.Owner}\nComponente {item.Component}\nDuplo clique para abrir o código.";
            s.Area(r, tooltip, () => Choose(item), () => OpenSource(item));
        }
        s.Scrollbar(new(s.W - 10, 0, 10, s.H), total, instances.Offset, value =>
        { instances.Offset = value; instances.Invalidate(); });
    }

    static (int type, int value) Positions(int width)
    {
        int type = Math.Max(130, (int)(width * .38));
        return (type, type + Math.Clamp(width / 5, 85, 125));
    }

    void PaintColumns(Graphics g)
    {
        var (type, value) = Positions(columns.Width);
        PaintText(g, "Campo", new(36, 0, type - 40, 26), 12, Chrome.Text);
        PaintText(g, "Tipo", new(type + 5, 0, value - type - 10, 26), 12, Chrome.Text);
        PaintText(g, "Valor em execução", new(value + 5, 0, columns.Width - value - 12, 26), 12, Chrome.Text);
    }

    void PaintFields(Sheet s)
    {
        int total = monitor.Fields.Length * FieldH;
        fields.Clamp(total, s.H);
        if (monitor.Fields.Length == 0)
        {
            s.Label(monitor.Selected == null ? "Selecione uma instância C#." : "Não há campos compatíveis neste componente.",
                new(10, s.H / 2 - 12, s.W - 20, 24), Chrome.Text, 13, false, 1);
            return;
        }
        var (type, value) = Positions(s.W);
        bool canCopy = CanCopy;
        for (int i = fields.Offset / FieldH; i < monitor.Fields.Length; ++i)
        {
            int y = i * FieldH - fields.Offset;
            if (y >= s.H) break;
            LiveValue member = monitor.Fields[i];
            bool selected = member.Key == focusKey, enabled = member.Writable && member.Complete;
            bool watch = monitor.Condition?.Script.Same(monitor.Selected) == true && monitor.Condition.Field.Key == member.Key;
            Rectangle r = new(0, y, s.W, FieldH - 1);
            s.Fill(r, Background(selected, s.Hot(r), i));
            if (watch) s.Fill(new(0, y, 3, r.Height), Warn);
            s.Label(member.Name, new(36, y, type - 40, FieldH), Chrome.Light, 12.5f, selected);
            s.Label(member.Kind, new(type + 5, y, value - type - 10, FieldH), Tone(selected), 12);
            s.Col(type - 1, y, r.Height, Chrome.Field);
            s.Col(value - 1, y, r.Height, Chrome.Field);
            string text = Inline(member.Display(monitor.Scene));
            if (member.Kind == "string" && !member.IsNull) text = "\"" + text + "\"";
            int x = value + 5;
            if (member.Kind is "Color" or "Color32" && member.Value is JsonArray { Count: 4 } color)
            {
                int Channel(int k)
                {
                    double n = double.Parse(color[k]!.ToString(), CultureInfo.InvariantCulture);
                    return (int)Math.Round(Math.Clamp(n * (member.Kind == "Color32" ? 1 : 255), 0, 255));
                }
                Rectangle swatch = new(x, y + 7, 17, 15);
                s.Fill(swatch, Color.FromArgb(Channel(3), Channel(0), Channel(1), Channel(2)));
                s.Box(swatch, Chrome.Line);
                x += 23;
            }
            s.Label(text, new(x, y, s.W - x - 14, FieldH), !member.Complete ? Warn : Chrome.Light);
            string tooltip = member.Key + "\n" + (enabled ? "Editável" : "Somente leitura") +
                (member.Tooltip.Length == 0 ? "" : "\n" + member.Tooltip) + "\n" + text[..Math.Min(360, text.Length)];
            s.Area(r, tooltip, () => Choose(member), () => OpenSource(monitor.Selected, member));
            if (member.Copyable && canCopy)
            {
                bool on = marked.Contains(member.Key);
                Rectangle check = new(11, y + 7, 15, 15);
                s.Fill(check, on ? Chrome.Active : Chrome.Field);
                s.Box(check, s.Hot(check) ? Chrome.Light : Chrome.Black);
                if (on) s.Icon("check", check.Left, check.Top, check.Width, Color.White);
                s.Area(new(4, y, 28, FieldH), on ? "Remover da cópia" : "Marcar para copiar à cena",
                    () => Mark(member), cursor: Cursors.Hand);
            }
            else s.Icon("lock", 11, y + 7, 15, selected ? Chrome.Light : Chrome.Quiet);
        }
        s.Scrollbar(new(s.W - 10, 0, 10, s.H), total, fields.Offset, value =>
        { fields.Offset = value; fields.Invalidate(); });
    }

    void MoveSelection(KeyEventArgs e, bool scripts)
    {
        if (e.KeyCode is not (Keys.Up or Keys.Down or Keys.Enter or Keys.Space) || !Editable) return;
        e.SuppressKeyPress = true;
        int delta = e.KeyCode == Keys.Up ? -1 : 1;
        if (scripts && visible.Length != 0)
        {
            int i = Array.FindIndex(visible, s => s.Same(monitor.Selected));
            if (e.KeyCode == Keys.Enter) OpenSource(monitor.Selected);
            else if (e.KeyCode != Keys.Space) Choose(visible[Math.Clamp(i + delta, 0, visible.Length - 1)]);
        }
        else if (!scripts && monitor.Fields.Length != 0)
        {
            int i = Array.FindIndex(monitor.Fields, f => f.Key == focusKey);
            if (e.KeyCode == Keys.Enter) OpenSource(monitor.Selected, Current);
            else if (e.KeyCode == Keys.Space && Current != null) Mark(Current);
            else Choose(monitor.Fields[Math.Clamp(i + delta, 0, monitor.Fields.Length - 1)]);
        }
    }
}
