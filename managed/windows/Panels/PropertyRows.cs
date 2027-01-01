// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    TextBox? activeField;
    string slidingField = "";
    double slidingValue;
    int? inspectorLabelWidth;
    void EditInline(Rectangle r, string label, string value, Action<string> commit, bool number = false)
    {
        if (!CanEdit) return;
        activeField?.Dispose();
        var field = SearchBox(label);
        field.Text = value;
        field.Bounds = new Rectangle(r.Left + 2, r.Top + 1, Math.Max(12, r.Width - 4), Math.Max(15, r.Height - 2));
        field.ForeColor = Color.White; field.BackColor = Chrome.Blue;
        field.AccessibleName = label;
        details.Controls.Add(field); activeField = field;
        void End(bool accept)
        {
            if (field != activeField) return;
            string result = field.Text;
            activeField = null;
            field.Dispose();
            if (accept && result != value) details.Guard(() => commit(result));
            details.Invalidate();
        }
        field.LostFocus += (_, _) => End(true);
        field.KeyDown += (_, e) =>
        {
            if (e.KeyCode is Keys.Enter or Keys.Escape)
            {
                e.SuppressKeyPress = true; End(e.KeyCode == Keys.Enter); details.Focus(); return;
            }
            if (number && e.KeyCode is Keys.Up or Keys.Down)
            {
                if (TryValue(field.Text, out double n))
                {
                    n += (e.KeyCode == Keys.Up ? 1 : -1) * (e.Shift ? 10 : e.Control ? .01 : .1);
                    field.Text = Print(n); field.SelectAll();
                }
                e.SuppressKeyPress = true;
            }
        };
        field.BringToFront(); field.Focus(); field.SelectAll(); details.Invalidate();
    }
    static bool TryValue(string s, out double value) => double.TryParse(s.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value);
    static string Print(double d) => d.ToString("0.######", CultureInfo.InvariantCulture);
    void PickColor(string color, Action<string> apply)
    {
        using var dlg = new ColorDialog { Color = Hex(color[..7]), FullOpen = true, AnyColor = true };
        if (dlg.ShowDialog(this) == DialogResult.OK) apply($"#{dlg.Color.R:X2}{dlg.Color.G:X2}{dlg.Color.B:X2}");
    }
    sealed class Rows(Studio owner, Sheet s)
    {
        public Sheet Surface => s;
        public int Y = -owner.details.Offset;
        public int End => s.W - 12;
        public int Split => owner.inspectorLabelWidth is int width
            ? Math.Clamp(width, 84, Math.Max(84, Math.Min(End - 122, s.W * 3 / 5)))
            : Math.Clamp((int)(s.W * .43), 102, 177);
        public int RowHeight = 21;
        public bool Enabled => owner.CanEdit;
        public JsonObject? FilterTarget;
        public int TotalSections;
        public int Indent = 19;
        public Rectangle CaptionRow(string label, string tip = "", Action? reset = null, bool transform = false, Action? context = null)
        {
            int y = Y; Y += RowHeight;
            // Com a coluna estreita, reserve espaço para ler os três eixos de uma vez.
            int split = transform ? Math.Min(Split, Math.Max(81, End - (owner.inspectorLabelWidth == null ? 192 : 150))) : Split;
            var title = new Rectangle(Indent, y, split - Indent - 6, RowHeight);
            var grip = new Rectangle(split - 6, y, 6, RowHeight);
            if (s.Hot(grip)) s.Col(split - 3, y, RowHeight, Chrome.Highlight);
            s.Area(grip, "Arraste para ajustar os rótulos · Duplo clique para restaurar", null,
                twice: () => { owner.inspectorLabelWidth = null; owner.details.Invalidate(); },
                slide: (from, to, _) =>
                {
                    owner.inspectorLabelWidth = Math.Clamp(split + to.X - from.X, 84,
                        Math.Max(84, Math.Min(End - (transform ? 150 : 122), s.W * 3 / 5)));
                    owner.details.Invalidate();
                }, cursor: Cursors.VSplit);
            bool hot = Enabled && s.Hot(new(Indent, y, End - Indent, RowHeight));
            float size = CaptionSize(label, title.Width, reset != null);
            s.Label(label, title, reset != null ? Chrome.Active : hot ? Chrome.Light : Chrome.Label, size, reset != null);
            s.Area(title, tip == "" ? label : tip, null, context: context ?? (reset == null ? null : () => owner.MenuAt([("Restaurar valor inicial", reset)])));
            if (reset != null)
            {
                s.Fill(new(0, y + 2, 2, RowHeight - 3), Chrome.Highlight);
                s.IconButton("undo", new(1, y + 3, 16, 16), "Restaurar valor inicial", Enabled ? reset : null);
            }
            return new(split, y + 1, End - split, RowHeight - 3);
        }
        public void Heading(string title, string icon = "", Action? action = null, int h = 22)
        {
            var r = new Rectangle(0, Y, s.W, h);
            s.Fill(r, action != null && Enabled && s.Hot(r) ? Chrome.TitleHover : Chrome.Title);
            s.Rule(0, Y + h - 1, s.W, Chrome.Border);
            if (icon != "") s.Icon(icon, 5, Y + (h - 16) / 2);
            int x = icon == "" ? 12 : 27;
            s.Label(title, new(x, Y, End - x, h), Chrome.Light, 13, true);
            if (action != null) s.Area(r, title, Enabled ? action : null);
            Y += h;
        }
        static string? Chapter(string key) => key switch
        {
            "transform" => "Componentes-Windows.md",
            "light" or "particles" or "sceneSky" or "sceneAmbient" => "Efeitos-Windows.md",
            "mesh" or "surface" or "inputs" or "detail" or "advanced" => "Renderizacao-Windows.md",
            "rigidbody" or "collider" or "agent" or "controller" => "Fisica-e-Navegacao-Windows.md",
            "camera" => "Camera-Windows.md",
            "sound" => "Mixer-Windows.md",
            "animator" or "stateMachine" => "Animacao-e-Prefabs-Windows.md",
            "terrain" or "tiles" => "Terreno-e-Mapas.md",
            "rules" or "logic" => "Regras-Windows.md",
            _ when key.StartsWith("component-", StringComparison.Ordinal) => "Scripts-Windows.md",
            _ => null
        };
        static int WidthOf(string text, float size, bool bold = false) =>
            TextRenderer.MeasureText(text, Face(size, bold), Size.Empty,
                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
        // Só compacte um rótulo se a redução eliminar as reticências.
        static float CaptionSize(string text, int width, bool bold)
        {
            if (text.Length * 10 < width || WidthOf(text, 12.5f, bold) <= width) return 12.5f;
            return WidthOf(text, 11.5f, bold) <= width ? 11.5f : 12.5f;
        }
        public bool Section(string key, string label, string symbol = "", Action? menu = null, bool bold = true,
            bool? active = null, Action? toggle = null, string? toggleTip = null)
        {
            bool highlighted = false;
            if (FilterTarget != null)
            {
                // Conta também as seções fora da tela, antes de avançar a posição de desenho.
                TotalSections++;
                if (!owner.MatchesInspectorSection(FilterTarget, key, label)) return false;
                owner.inspectorMatches.Add((key, Y + owner.details.Offset));
                highlighted = owner.inspectorFilter.Focused && owner.inspectorCursor == key;
            }
            bool open = owner.expanded.Contains(key);
            int y = Y; Y += 23;
            var r = new Rectangle(0, y, s.W, 22);
            if (Y < 0 || y > s.H) return open;
            bool hot = s.Hot(r);
            s.Fill(r, highlighted ? Chrome.Blue : hot ? Chrome.TitleHover : Chrome.Title);
            s.Rule(0, y, s.W, Chrome.Border);
            s.Rule(0, y + 22, s.W, Chrome.Border);
            if (open || highlighted || hot)
                s.Fill(new(0, y + 1, 2, 21), active == false ? Chrome.Dim : highlighted || hot ? Chrome.Active : Chrome.Highlight);
            s.Icon(open ? "drop" : "right", 2, y + 4, 15, open && active != false ? Chrome.Active : Chrome.Text);
            if (symbol != "") DrawComponentSymbol(s, symbol, 17, y + 3, 16, active == false ? Chrome.Quiet : null);
            int x = symbol == "" ? 18 : 37;
            int textX = x + (active.HasValue ? 20 : 0);
            string? chapter = Chapter(key);
            int end = End - (menu != null ? 20 : 0) - (chapter != null ? 20 : 0);
            // Mantenha o nome local legível e o nome da API como referência secundária.
            // A dica e o alvo de acessibilidade preservam o nome completo da seção.
            int dot = label.IndexOf("   ·   ", StringComparison.Ordinal);
            string title = dot < 0 ? label : label[..dot];
            var titleRect = new Rectangle(textX, y + 1, end - textX, 21);
            float titleSize = CaptionSize(title, titleRect.Width, bold);
            s.Label(title, titleRect, active == false ? Chrome.Quiet : Chrome.Light, titleSize, bold);
            if (dot >= 0)
            {
                string alias = label[(dot + 7)..];
                int left = textX + WidthOf(title, titleSize, bold) + 8;
                int aliasWidth = WidthOf(alias, 11.5f);
                if (left + aliasWidth + 10 <= end)
                {
                    s.Fill(new(left, y + 3, aliasWidth + 8, 17), Chrome.Toolbar, 3);
                    s.Label(alias, new(left + 4, y + 1, aliasWidth, 21), active == false ? Chrome.Quiet : Chrome.Active, 11.5f);
                }
                else if (left + aliasWidth <= end)
                    s.Label(alias, new(left, y + 1, end - left, 21), Chrome.Quiet, 11.5f);
            }
            s.Area(r, label, () =>
            {
                if (ModifierKeys.HasFlag(Keys.Alt)) { owner.SetSections(false, key); return; }
                if (!owner.expanded.Remove(key)) owner.expanded.Add(key);
                owner.details.Invalidate();
            }, context: Enabled ? menu : null);
            if (active.HasValue && toggle != null)
                ToggleAt(new(x, y + 1, 18, 21), active.Value, toggleTip ?? ((active.Value ? "Desativar " : "Ativar ") + label), toggle);
            if (chapter != null) s.IconButton("help", new(end, y + 1, 20, 21), "Ajuda de " + title,
                () => owner.GuideChapter(chapter), color: Chrome.Quiet);
            if (menu != null) s.IconButton("more", new(End - 20, y + 1, 20, 21), "Opções de " + label, Enabled ? menu : null);
            return open;
        }
        public void Button(string label, Action? run, string icon = "")
        {
            var r = new Rectangle(Indent, Y + 1, End - Indent, 21);
            s.Button(label, r, label, Enabled ? run : null, false, icon);
            Y += 24;
        }
        public void Notice(string text, bool warning = true)
        {
            var area = new Rectangle(Indent, Y, End - Indent, 21);
            s.Icon(warning ? "error" : "info", area.Left, Y + 4, 14, Chrome.Quiet);
            s.Label(text, new(area.Left + 19, Y, area.Width - 19, 21), warning ? Chrome.Error : Chrome.Quiet, 12);
            s.Area(area, text, null); Y += 21;
        }
        public void CameraItem(int order, string name, Action select, Action? up, Action? down, Action remove, bool material = false)
        {
            int y = Y + 1;
            Cell(new(Indent, y, Math.Max(20, End - Indent - 69), 20), order + "   " + name,
                material ? "Material do passe " + order + "   ·   " + name : "Selecionar " + name, select, material);
            s.Button("↑", new(End - 66, y, 20, 20), "Subir " + name, Enabled ? up : null);
            s.Button("↓", new(End - 44, y, 20, 20), "Descer " + name, Enabled ? down : null);
            s.IconButton("close", new(End - 22, y, 20, 20), material ? "Retirar passe " + order : "Retirar " + name + " da pilha", Enabled ? remove : null);
            Y += 23;
        }
        public void Cell(Rectangle r, string text, string tip, Action? action, bool drop = false, Action? context = null,
            float fontSize = 12.5f, string placeholder = "", bool prominent = false)
        {
            bool hot = Enabled && action != null && s.Hot(r);
            bool focused = owner.activeField is { Focused: true } field && field.Left == r.Left + 2 && field.Top == r.Top + 1;
            s.Fill(r, drop ? (hot ? Chrome.Button : Chrome.Dropdown) : Chrome.Field, 2);
            s.Box(r, focused ? Chrome.Highlight : hot ? Chrome.InputHover : drop ? Chrome.DropdownBorder : Chrome.InputBorder);
            int width = r.Width - (drop ? 19 : 6);
            bool bold = prominent && WidthOf(text, fontSize, true) <= width;
            if (!focused) s.Label(text == "" ? placeholder : text, new(r.X + 4, r.Y, width, r.Height),
                Enabled && text != "" ? (drop ? Chrome.DropdownText : Chrome.Light) : Chrome.Quiet, fontSize, bold);
            if (drop) s.Icon("drop", r.Right - 15, r.Y + (r.Height - 14) / 2, 14);
            s.Area(r, tip, Enabled ? action : null, context: context);
        }
        public void Reference(Rectangle r, string text, string icon, string tip, Action pick, Action? menu = null, bool compact = false)
        {
            bool hot = Enabled && s.Hot(r);
            s.Fill(r, Bg, 2);
            s.Box(r, hot ? Chrome.InputHover : Chrome.InputBorder);
            int mid = r.Top + r.Height / 2;
            s.Icon(icon, r.Left + 3, mid - 7, 14);
            float font = compact && WidthOf(text, 12.5f) > r.Width - 42 ? 11.5f : 12.5f;
            s.Label(text, new(r.X + 21, r.Top, r.Width - 42, r.Height), Enabled ? Chrome.Light : Chrome.Quiet, font);
            var selector = new Rectangle(r.Right - 19, r.Top + 1, 18, r.Height - 2);
            s.Col(selector.Left, selector.Top, selector.Height);
            if (Enabled && s.Hot(selector)) s.Fill(selector, Chrome.Head);
            using var pen = new Pen(Enabled ? Chrome.Text : Chrome.Dim);
            int x = r.Right - 10;
            var state = s.G.Save();
            s.G.SmoothingMode = SmoothingMode.AntiAlias;
            s.G.DrawEllipse(pen, x - 5, mid - 5, 10, 10);
            using var dot = new SolidBrush(pen.Color);
            s.G.FillEllipse(dot, x - 2, mid - 2, 4, 4);
            s.G.Restore(state);
            s.Area(r, tip, Enabled ? pick : null, context: Enabled ? menu : null);
        }
        public void Choice(string title, string name, Action? picker, string tip = "")
        {
            var r = CaptionRow(title, tip);
            Cell(r, name, tip == "" ? title : tip, picker, true);
        }
        public void ToggleAt(Rectangle r, bool value, string label, Action action, bool mixed = false)
        {
            var check = new Rectangle(r.Left, r.Top + (r.Height - 15) / 2, 15, 15);
            var hit = new Rectangle(check.X - 1, r.Y, 20, r.Height);
            bool hot = Enabled && s.Hot(hit);
            bool marked = mixed || value;
            s.Fill(check, marked && Enabled ? hot ? Chrome.ToggleHover : Chrome.Blue : Chrome.Field, 2);
            s.Box(check, hot ? Chrome.Active : marked && Enabled ? Chrome.Highlight : Chrome.Thumb);
            if (marked) s.Icon(mixed ? "remove" : "check", check.Left, check.Top, 15, Enabled ? Chrome.Light : Chrome.Dim);
            s.Area(hit, label, Enabled ? action : null);
        }
        public void Toggle(string title, bool value, Action action, string tip = "")
        {
            var r = CaptionRow(title, tip); ToggleAt(r, value, title, action);
        }
        public void TextAt(Rectangle r, string label, string value, Action<string> setter, bool prominent = false)
        {
            Cell(r, value, label, () => owner.EditInline(r, label, value, setter), prominent: prominent);
        }
        public void NumberAt(Rectangle r, string label, double value, Action<double> set, double min = -1e6, double max = 1e6, bool integer = false, int handle = 0,
            bool mixed = false, Action? context = null, Action<double?>? preview = null)
        {
            double Step(double n) => Math.Clamp(integer ? Math.Round(n) : Math.Round(n, 6), min, max);
            void Write(string text)
            {
                if (!TryValue(text, out double n)) { owner.Log("Número inválido em " + label + ".", true); return; }
                if (n < min || n > max) { owner.Log($"{label} deve ficar entre {Print(min)} e {Print(max)}.", true); return; }
                if (integer && n != Math.Round(n)) { owner.Log("Informe um número inteiro em " + label + ".", true); return; }
                set(Step(n));
            }
            string key = label + "|" + r.X + "|" + r.Y;
            double number = owner.slidingField == key ? owner.slidingValue : value;
            string text = Print(number);
            float size = 12.5f;
            if (text.Length * 8 > r.Width - 6 && WidthOf(text, size) > r.Width - 6)
            {
                size = 11.5f;
                // Somente o desenho é abreviado. Ao editar, o valor mantém a precisão original.
                for (int precision = 5; precision >= 0 && WidthOf(text, size) > r.Width - 6; precision--)
                    text = Print(Math.Round(number, precision));
                if (text == "0" && number != 0 || WidthOf(text, size) > r.Width - 6)
                    text = number.ToString("0.#e0", CultureInfo.InvariantCulture);
            }
            void Edit() => owner.EditInline(r, label, mixed ? "" : Print(value), Write, true);
            bool dash = mixed && owner.slidingField != key;
            Cell(r, dash ? "" : text, label, Edit, fontSize: size, placeholder: "—");
            if (owner.slidingField == key) s.Box(r, Chrome.Highlight);
            string tip = label + (mixed ? "  ·  Valores diferentes" : "") + "  ·  Clique para editar ou arraste";
            int? lastX = null;
            if (Enabled) s.Area(new(r.X - handle, r.Y, r.Width + handle, r.Height), tip, Edit, context: context,
                cancel: preview == null ? null : () => { owner.slidingField = ""; preview(null); },
                slide: (a, b, end) =>
                {
                    if (!Enabled) { owner.slidingField = ""; preview?.Invoke(null); return; }
                    double next = value + (b.X - a.X) * (integer ? 1 : ModifierKeys.HasFlag(Keys.Shift) ? .1 : .01);
                    // Transform importado pode ter mais casas que o texto visível.
                    // Soltar Shift e o mouse no mesmo ponto conserva a última prévia.
                    double n = preview == null ? Step(next) : b.X == a.X ? value :
                        end && lastX == b.X ? owner.slidingValue :
                        value == Math.Round(value, 6) ? Step(next) : Math.Clamp(next, min, max);
                    lastX = b.X;
                    owner.slidingField = end ? "" : key; owner.slidingValue = n; owner.details.Invalidate();
                    preview?.Invoke(end || n == value ? null : n);
                    if (end && n != value) set(n);
                }, cursor: Cursors.SizeWE);
        }
        static Color AxisColor(int i) => i switch
        {
            0 => Color.FromArgb(255, 148, 139), 1 => Color.FromArgb(162, 214, 114),
            2 => Color.FromArgb(122, 190, 255), _ => Chrome.Text
        };
        public void AxisLocks(int bits, int count, Action<int> toggle, bool rotation = false, int mixed = 0)
        {
            string title = rotation ? "Travar rotação" : "Travar posição";
            var r = CaptionRow(title, rotation ? count == 1 ? "Freeze Rotation · Bloquear o giro em Z."
                : "Freeze Rotation · Bloquear o giro nos eixos principais de inércia escolhidos."
                : "Freeze Position · Bloquear o movimento nos eixos do mundo escolhidos.");
            for (int i = 0; i < count; i++)
            {
                int axis = rotation && count == 1 ? 2 : i;
                int x = r.Left + i * r.Width / count, bit = 1 << axis;
                string name = "XYZ"[axis].ToString();
                s.Label(name, new(x + 2, r.Top, 12, r.Height), AxisColor(axis), 12, true);
                ToggleAt(new(x + 14, r.Top, 18, r.Height), (bits & bit) != 0, title + " " + name, () => toggle(bit), (mixed & bit) != 0);
            }
        }
        public void VectorAt(Rectangle r, string label, double[] values, Action<int, double> edit, double min = -1e6, double max = 1e6,
            int mixed = 0, Action<int>? context = null, Action<int, double?>? preview = null)
        {
            int count = values.Length;
            for (int i = 0; i < count; i++)
            {
                int a = i, x = r.Left + i * r.Width / count, w = r.Left + (i + 1) * r.Width / count - x;
                string axis = "XYZW"[i].ToString();
                int handle = w < 70 ? 12 : 15;
                var grip = new Rectangle(x, r.Top, handle, r.Height);
                var field = new Rectangle(x, r.Top, w - 1, r.Height);
                if (Enabled && s.Hot(field))
                {
                    s.Fill(grip, Chrome.Head, 2);
                    s.Rule(x + 2, r.Bottom - 1, handle - 4, AxisColor(i));
                }
                s.Label(axis, grip, AxisColor(i), 11.5f, true, 1);
                NumberAt(new(x + handle, r.Top, w - handle - 1, r.Height), label + " " + axis, values[a], n => edit(a, n), min, max,
                    handle: handle, mixed: (mixed & (1 << a)) != 0, context: context == null ? null : () => context(a),
                    preview: preview == null ? null : n => preview(a, n));
            }
        }
        public void ScaleAt(Rectangle r, string label, double value, double min, double max, Action<double> edit, bool integer = false)
        {
            int width = Math.Max(24, r.Width - 58), y = r.Top + r.Height / 2;
            var rail = new Rectangle(r.X, r.Y, width, r.Height);
            string key = label + "|" + r.Y;
            var n = owner.slidingField == key ? owner.slidingValue : value;
            int pos = (int)(Math.Clamp((n - min) / (max - min), 0, 1) * (width - 10));
            bool hot = Enabled && (s.Hot(rail) || owner.slidingField == key);
            s.Fill(new(rail.X + 4, y - 1, width - 8, 3), Chrome.SliderRail, 1);
            s.Fill(new(rail.X + 4, y - 1, pos, 3), hot ? Chrome.Active : Chrome.Dim, 1);
            s.Fill(new(rail.X + pos, y - 5, 10, 10), hot ? Chrome.SliderHot : Chrome.Dim, 5);
            double Map(int x)
            {
                double v = min + Math.Clamp((x - rail.X - 5.0) / (width - 10), 0, 1) * (max - min);
                return Math.Round(v, integer ? 0 : 3);
            }
            if (Enabled) s.Area(rail, label + "  ·  Ajustar", () => edit(Map(owner.details.MouseAt.X)), slide: (a, b, last) =>
            {
                var next = Map(b.X);
                owner.slidingField = last ? "" : key; owner.slidingValue = next; owner.details.Invalidate();
                if (last && Enabled && next != value) edit(next);
            }, cursor: Cursors.SizeWE);
            NumberAt(new(rail.Right + 4, r.Top, r.Right - rail.Right - 4, r.Height), label, n, edit, min, max, integer);
        }
        public void Swatch(Rectangle r, string label, string hex, Action<string> change, Action? custom = null)
        {
            var area = new Rectangle(r.X, r.Y, r.Width - 22, r.Height);
            s.Fill(area, Hex(hex[..7]), 2);
            s.Box(area, Chrome.Line); s.Rule(area.X + 1, area.Bottom - 3, area.Width - 2, Color.White);
            s.Area(area, label + "    " + hex, Enabled ? () => owner.PickColor(hex, change) : null);
            void EditHex()
            {
                owner.EditInline(area, label, hex, text =>
                {
                    if (!System.Text.RegularExpressions.Regex.IsMatch(text, @"^#[0-9a-fA-F]{6}$"))
                    {
                        owner.Log("Use uma cor hexadecimal, por exemplo #FFAA33.", true); return;
                    }
                    change(text);
                });
            }
            s.IconButton("pipette", new(r.Right - 21, r.Y, 21, r.Height), "Editar código hexadecimal", Enabled ? custom ?? EditHex : null, false, true);
        }
    }
}
