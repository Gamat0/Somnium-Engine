// SPDX-License-Identifier: MIT
using System.Text;
using System.Text.RegularExpressions;
namespace Somnium.Windows;

internal sealed partial class Studio
{
    // Leitor local. O índice contém somente os capítulos distribuídos com o editor.
    internal sealed class GuideWindow : Form
    {
        sealed record Page(string Group, string Title, string Section, string Body, string File)
        {
            public string Name => Section == "" ? Title : Section;
            public override string ToString() => Name;
        }
        readonly List<Page> chapters = [], sections = [], visible = [];
        readonly TextBox query = Input("", 282);
        readonly ListBox index = new()
        {
            BackColor = Chrome.Body,
            ForeColor = Chrome.Light,
            BorderStyle = BorderStyle.None,
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = 47,
            IntegralHeight = false,
            Font = Face(13),
            AccessibleName = "Capítulos"
        };
        readonly RichTextBox article = new()
        {
            BorderStyle = BorderStyle.None,
            BackColor = Hex("#303030"),
            ForeColor = Chrome.Light,
            ReadOnly = true,
            DetectUrls = false,
            HideSelection = false,
            ScrollBars = RichTextBoxScrollBars.Vertical,
            Font = Face(15),
            AccessibleName = "Conteúdo do manual",
            ShortcutsEnabled = true
        };
        readonly DockSurface bar = new(), footer = new();
        readonly Surface background = new() { BackColor = Hex("#303030") };
        int side = 326, scale = 15;
        string note = "";
        Page? Current => index.SelectedIndex >= 0 && index.SelectedIndex < visible.Count ? visible[index.SelectedIndex] : null;
        public int Count => chapters.Count;
        public string ReadText => article.Text;
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        internal string Filter { get => query.Text; set => query.Text = value; }
        public GuideWindow()
        {
            Text = "Guia da Somnium   /   Windows";
            ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent;
            Font = Face(13); KeyPreview = true; BackColor = Chrome.Line; ForeColor = Chrome.Light;
            AutoScaleMode = AutoScaleMode.None; MinimumSize = new Size(770, 493); ClientSize = new Size(1080, 720);
            query.AccessibleName = "Pesquisar no guia"; query.PlaceholderText = "Pesquisar no guia   Ctrl + K";
            query.BackColor = Chrome.Field; query.ForeColor = Chrome.Light;
            Controls.AddRange([background, bar, index, footer]); bar.Controls.Add(query); query.BringToFront();
            background.Controls.Add(article);
            var directory = Path.Combine(Root, "Manual");
            foreach (var item in Read(Path.Combine(directory, "indice.json")).Objects("books"))
            {
                string name = item.S("file");
                if (name == "" || name != Path.GetFileName(name)) throw new InvalidDataException("Capítulo inválido.");
                var body = File.ReadAllText(Path.Combine(directory, name)).ReplaceLineEndings("\n");
                var page = new Page(item.S("category"), item.S("title"), "", body, name);
                chapters.Add(page);
                var segments = Regex.Split(body, @"(?m)^## +");
                foreach (var part in segments)
                {
                    string heading = part.Split('\n', 2)[0].TrimStart('#', ' ').Trim();
                    if (heading == "") continue;
                    sections.Add(page with { Section = heading, Body = part.StartsWith("# ") ? part : "# " + part });
                }
            }
            index.DrawItem += (_, e) =>
            {
                if (e.Index < 0 || e.Index >= visible.Count) return;
                var page = visible[e.Index];
                bool active = e.State.HasFlag(DrawItemState.Selected);
                using var brush = new SolidBrush(active ? Chrome.Blue : Chrome.Body);
                e.Graphics.FillRectangle(brush, e.Bounds);
                int y = e.Bounds.Y;
                Symbols.Draw(e.Graphics, page.Group switch
                {
                    "Comece aqui" => "book",
                    "Programação" => "script",
                    "Construção" => "mesh",
                    "Imagem e áudio" => "material",
                    "Exemplos" => "game",
                    _ => "project"
                }, 11, y + 14, 17);
                PaintText(e.Graphics, page.Name, new(36, y + 3, e.Bounds.Width - 40, 21), 13, active ? Color.White : Chrome.Light, true);
                PaintText(e.Graphics, page.Section == "" ? page.Group : page.Title, new(36, y + 24, e.Bounds.Width - 40, 17), 12, active ? Chrome.Light : Hex("#b0b0b0"));
            };
            index.SelectedIndexChanged += (_, _) => Display();
            query.TextChanged += (_, _) => Rebuild();
            bar.Render = s =>
            {
                s.Fill(s.Bounds, Chrome.Head); s.Fill(new(side, 0, 2, s.H), Chrome.Line);
                s.Icon("book", 12, 13, 17);
                s.IconButton("close", new(side - 32, 9, 23, 23), "Limpar filtro", () => { query.Clear(); query.Focus(); });
                var p = Current;
                s.Label(p == null ? "Guia" : p.Section == "" ? p.Group : p.Title, new(side + 17, 0, s.W - side - 215, s.H), Chrome.Light, 13, true);
                s.Button("A−", new(s.W - 191, 9, 36, 24), "Diminuir texto", () => ZoomText(-1));
                s.Button("A+", new(s.W - 153, 9, 36, 24), "Aumentar texto", () => ZoomText(1));
                s.Button("Capítulo", new(s.W - 111, 9, 101, 24), "Ler o capítulo inteiro", p != null && p.Section != "" ? OpenChapter : null, false, "book");
            };
            footer.Render = s =>
            {
                s.Fill(s.Bounds, Chrome.Field);
                s.Label($"{visible.Count} " + (Filter.Trim() == "" ? "capítulos" : "resultados"), new(13, 0, side - 18, 27), Chrome.Light);
                s.Label(note == "" ? "Ctrl + K   Pesquisar       ↑ ↓   Navegar       Enter   Ler       Esc   Voltar" : note,
                    new(side + 17, 0, s.W - side - 27, 27), Chrome.Text, 12);
            };
            Resize += (_, _) => LayoutWindow();
            LayoutWindow(); Rebuild();
            Shown += (_, _) => query.Focus();
            KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Escape)
                {
                    if (Filter != "") { query.Clear(); query.Focus(); } else Close();
                }
                else if (e.Control && e.KeyCode is Keys.K or Keys.F) { query.Focus(); query.SelectAll(); }
                else if (e.Control && e.KeyCode is Keys.Oemplus or Keys.Add) ZoomText(1);
                else if (e.Control && e.KeyCode is Keys.OemMinus or Keys.Subtract) ZoomText(-1);
                else if (query.Focused && visible.Count > 0 && e.KeyCode is Keys.Down or Keys.Up)
                    index.SelectedIndex = Math.Clamp(index.SelectedIndex + (e.KeyCode == Keys.Up ? -1 : 1), 0, visible.Count - 1);
                else if (!article.Focused && e.KeyCode == Keys.Enter) article.Focus();
                else return;
                e.SuppressKeyPress = true;
            };
        }
        void LayoutWindow()
        {
            int w = ClientSize.Width, h = ClientSize.Height; side = Math.Clamp(w / 3, 244, 348);
            bar.SetBounds(0, 0, w, 42); query.SetBounds(35, 9, side - 70, 23); footer.SetBounds(0, h - 27, w, 27);
            index.SetBounds(0, 44, side, h - 73); background.SetBounds(side + 2, 44, w - side - 2, h - 73);
            article.SetBounds(18, 14, Math.Max(90, background.Width - 24), Math.Max(90, background.Height - 26));
            bar.Invalidate(); footer.Invalidate();
        }
        void OpenChapter()
        {
            if (Current is Page page) OpenFile(page.File);
        }
        internal void OpenFile(string name)
        {
            Filter = "";
            int i = visible.FindIndex(p => p.File == name);
            if (i >= 0) index.SelectedIndex = i; article.Focus();
        }
        void Rebuild()
        {
            string filter = Filter.Trim();
            index.BeginUpdate(); index.Items.Clear(); visible.Clear();
            if (filter == "") visible.AddRange(chapters);
            else visible.AddRange(sections.Where(p => SearchMatch(p.Body + " " + p.Title, filter))
                .OrderBy(p => SearchMatch(p.Name, filter) ? 0 : SearchMatch(p.Title, filter) ? 1 : 2));
            index.Items.AddRange(visible.ToArray()); index.EndUpdate();
            if (visible.Count > 0) index.SelectedIndex = 0; else Display();
        }
        void ZoomText(int change) { scale = Math.Clamp(scale + change, 12, 24); Display(); }
        static string Quote(string text)
        {
            var result = new StringBuilder();
            foreach (char c in text)
            {
                if (c is '{' or '}' or '\\') result.Append('\\').Append(c);
                else if (c == '\t') result.Append(@"\tab ");
                else if (c > 127) result.Append(@"\u").Append(unchecked((short)c)).Append('?');
                else if (c >= ' ') result.Append(c);
            }
            return result.ToString();
        }
        static string Inline(string text)
        {
            text = Regex.Replace(text, @"!?\[([^\]]+)\]\([^)]+\)", "$1");
            var pieces = Regex.Split(text, "(" + "\u0060[^\u0060]+\u0060" + @"|\*\*[^*]+\*\*)");
            var body = new StringBuilder();
            foreach (var part in pieces)
                if (part.Length >= 2 && part[0] == '\u0060' && part[^1] == '\u0060') body.Append(@"{\f1\cf3 ").Append(Quote(part[1..^1])).Append('}');
                else if (part.Length >= 4 && part.StartsWith("**") && part.EndsWith("**")) body.Append(@"{\b\cf2 ").Append(Quote(part[2..^2])).Append('}');
                else body.Append(Quote(part));
            return body.ToString();
        }
        void Display()
        {
            var page = Current; bar.Invalidate(); footer.Invalidate(); note = "";
            string text = page?.Body ?? "# Nenhum resultado\nTente um termo mais curto ou remova uma palavra do filtro.";
            var rtf = new StringBuilder(@"{\rtf1\ansi\deff0\uc1{\fonttbl{\f0 Segoe UI;}{\f1 Consolas;}}{\colortbl ;\red216\green216\blue216;\red249\green249\blue249;\red147\green209\blue255;\red178\green225\blue202;}");
            bool code = false, wasEmpty = false;
            foreach (string line in text.Split('\n'))
            {
                if (line.StartsWith("\u0060\u0060\u0060")) { code = !code; wasEmpty = true; continue; }
                if (line.Trim().Length == 0 && !code) { wasEmpty = true; continue; }
                int depth = code ? 0 : line.StartsWith("# ") ? 1 : line.StartsWith("## ") ? 2 : line.StartsWith("### ") ? 3 : 0;
                bool bullet = !code && line.StartsWith("- ");
                int size = depth switch { 1 => scale + 10, 2 => scale + 4, 3 => scale + 2, _ => code ? scale - 1 : scale };
                rtf.Append(@"\pard\ri280\sa").Append(depth > 0 ? 120 : code ? 4 : 60).Append(@"\sb").Append(wasEmpty ? 120 : 0);
                if (bullet) rtf.Append(@"\li260\fi-240");
                if (code) rtf.Append(@"\li180");
                rtf.Append(code ? @"\f1\b0\cf4" : depth != 0 ? @"\f0\b\cf2" : @"\f0\b0\cf1").Append(@"\fs").Append((int)Math.Round(size * 1.5)).Append(' ');
                rtf.Append(code ? Quote(line) : Inline(depth > 0 ? line[(depth + 1)..] : bullet ? "•  " + line[2..] : line));
                rtf.Append(@"\par "); wasEmpty = false;
            }
            article.Rtf = rtf.Append('}').ToString();
            var filter = Filter.Trim(); int start = 0;
            if (page != null && filter != "")
            {
                string body = article.Text;
                int first = int.MaxValue;
                foreach (var term in filter.Split(' ', StringSplitOptions.RemoveEmptyEntries).Distinct().Take(8))
                {
                    int i = 0, count = 0;
                    while (i < body.Length && count < 48)
                    {
                        int pos = matcher.IndexOf(body, term, i, CompareOptions.IgnoreNonSpace | CompareOptions.IgnoreCase);
                        if (pos < 0) break;
                        first = Math.Min(first, pos);
                        article.Select(pos, Math.Min(term.Length, body.Length - pos)); article.SelectionBackColor = Chrome.Blue;
                        i = pos + term.Length; count++;
                    }
                }
                if (first != int.MaxValue) start = first;
            }
            article.Select(start, 0); article.ScrollToCaret();
        }
    }
}
