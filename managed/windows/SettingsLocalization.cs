// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class SettingsDialog
{
    void FinishCell()
    {
        if (translations is { IsDisposed: false, IsCurrentCellInEditMode: true }) translations.EndEdit();
    }

    void RevealKey(int index)
    {
        if (translations == null || index < 0 || index >= translations.RowCount) return;
        translations.CurrentCell = translations[0, index];
        translations.Focus();
    }

    void Localization()
    {
        Section("Idiomas do jogo", 14, 230);
        var language = page.Add(Choice(125), 18, 50);
        language.Name = "language";
        var hint = Describe("", 80);
        var table = translations = page.Add(new DataGridView
        {
            Name = "translations",
            VirtualMode = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToOrderColumns = false,
            AllowUserToResizeRows = false,
            RowHeadersVisible = false,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None,
            BorderStyle = BorderStyle.None,
            GridColor = Chrome.Split,
            BackgroundColor = Chrome.Field,
            Width = PageWidth - 18,
            Height = Math.Max(165, page.ClientSize.Height - 207),
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            EnableHeadersVisualStyles = false,
            ColumnHeadersHeight = 26,
            Font = Face(12.5f),
            Anchor = Wide | AnchorStyles.Bottom,
            RowTemplate = { Height = 24 },
            DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Chrome.Row,
                ForeColor = Chrome.Light,
                SelectionBackColor = Chrome.Blue,
                SelectionForeColor = Color.White,
                Padding = new Padding(3, 0, 3, 0),
                WrapMode = DataGridViewTriState.False
            },
            ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Chrome.Head,
                ForeColor = Chrome.Light,
                SelectionBackColor = Chrome.Head,
                SelectionForeColor = Chrome.Light,
                Font = Face(12.5f, true),
                Padding = new Padding(4, 0, 0, 0)
            }
        }, 18, 157);
        table.AlternatingRowsDefaultCellStyle.BackColor = Chrome.Body;
        var explain = Describe("Use @chave em um texto do jogo. Use @@ para mostrar um @ literal. F7 troca o idioma na partida.",
            table.Bottom + 8);
        explain.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        var fallback = page.Add(Command("Tornar padrão", 115, MakeDefault), 149, 49);
        var remove = page.Add(Command("Remover", 86, DeleteLanguage), 270, 49);
        var code = page.Add(Box("", 116, 64), 378, 51);
        code.PlaceholderText = "Ex. en-US";
        code.Name = "newLanguage";
        page.Add(Command("Adicionar idioma", 144, NewLanguage), 500, 49);
        code.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            NewLanguage();
            e.SuppressKeyPress = true;
        };
        var find = page.Add(Box("", 184), 18, 121);
        find.PlaceholderText = "Chave ou tradução";
        find.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            Find(false);
            e.SuppressKeyPress = true;
        };
        page.Add(Command("Buscar", 70, () => Find(false)), 208, 119);
        page.Add(Command("Vazios", 69, () => Find(true)), 284, 119);
        page.Add(Command("+ Chave", 83, NewKey), 380, 119);
        page.Add(Command("− Chave", 83, DeleteKey), 469, 119);
        page.Add(Command("Editar…", 86, EditText), 558, 119);
        bool Valid(int r, int c) => r >= 0 && c >= 0 && r < data.Rows.Count && c <= data.Languages.Count;
        table.CellValueNeeded += (_, e) =>
        {
            if (Valid(e.RowIndex, e.ColumnIndex)) e.Value = data.Cell(e.RowIndex, e.ColumnIndex);
        };
        table.CellValuePushed += (_, e) =>
        {
            if (Valid(e.RowIndex, e.ColumnIndex)) data.SetCell(e.RowIndex, e.ColumnIndex, e.Value?.ToString() ?? "");
        };
        table.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0 && e.ColumnIndex > 0) EditText(); };
        language.SelectedIndexChanged += (_, _) =>
        {
            fallback.Enabled = language.SelectedIndex > 0;
            remove.Enabled = language.SelectedIndex >= 0 && data.Languages.Count > 1;
        };

        void Redraw(int selected)
        {
            table.SuspendLayout();
            try
            {
                language.Items.Clear();
                foreach (var node in data.Languages) language.Items.Add(node!.ToString());
                language.SelectedIndex = Math.Clamp(selected, 0, language.Items.Count - 1);
                int row = table.CurrentCell?.RowIndex ?? 0;
                table.RowCount = 0;
                table.Columns.Clear();
                table.Columns.Add(new DataGridViewTextBoxColumn
                {
                    HeaderText = "Chave",
                    Frozen = true,
                    Width = 164,
                    MinimumWidth = 90,
                    MaxInputLength = 81,
                    SortMode = DataGridViewColumnSortMode.NotSortable,
                    DefaultCellStyle = new DataGridViewCellStyle { ForeColor = Hex("#B4D9FF") }
                });
                foreach (var node in data.Languages)
                {
                    table.Columns.Add(new DataGridViewTextBoxColumn
                    {
                        HeaderText = node!.ToString(),
                        MaxInputLength = 2048,
                        Width = 240,
                        MinimumWidth = 98,
                        SortMode = DataGridViewColumnSortMode.NotSortable
                    });
                }
                table.RowCount = data.Rows.Count;
                if (table.RowCount > 0)
                    table.CurrentCell = table[language.SelectedIndex + 1, Math.Min(row, data.Rows.Count - 1)];
                UpdateHint();
            }
            finally { table.ResumeLayout(true); }
        }
        void UpdateHint() => hint.Text = "Padrão    " + data.Languages[0] +
            "     ·     Usado também quando falta uma tradução.     " + data.Rows.Count + (data.Rows.Count == 1 ? " chave" : " chaves");
        void MakeDefault()
        {
            FinishCell();
            data.SetFallback(language.SelectedIndex);
            Redraw(0);
            Note("Idioma padrão alterado. As traduções acompanharam cada coluna.");
        }
        void DeleteLanguage()
        {
            FinishCell();
            int index = language.SelectedIndex;
            if (index < 0 || data.Languages.Count < 2) return;
            if (MessageBox.Show(this, "Remover o idioma " + data.Languages[index] + " e todas as suas traduções?",
                "Localização", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            data.RemoveLanguage(index);
            Redraw(index);
            Note();
        }
        void NewLanguage()
        {
            FinishCell();
            try
            {
                int index = data.AddLanguage(code.Text);
                Redraw(index);
                code.Clear();
                Note("Idioma adicionado. Preencha a nova coluna com os textos traduzidos.");
            }
            catch (InvalidDataException ex) { Note(ex.Message, true); }
        }
        void NewKey()
        {
            FinishCell();
            try
            {
                data.AddKey();
                table.RowCount = data.Rows.Count;
                RevealKey(data.Rows.Count - 1);
                table.BeginEdit(true);
                UpdateHint();
                Note();
            }
            catch (InvalidDataException ex) { Note(ex.Message, true); }
        }
        void DeleteKey()
        {
            FinishCell();
            if (table.CurrentCell == null) return;
            int row = table.CurrentCell.RowIndex;
            if (MessageBox.Show(this, "Remover @" + data.Cell(row, 0) + " em todos os idiomas?",
                "Localização", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            data.Rows.RemoveAt(row);
            table.RowCount = data.Rows.Count;
            table.Invalidate();
            UpdateHint();
        }
        void Find(bool empty)
        {
            FinishCell();
            if (table.RowCount == 0 || !empty && find.TextLength == 0) { find.Focus(); return; }
            int width = table.ColumnCount, cells = table.RowCount * width;
            int start = table.CurrentCell is { } cell ? cell.RowIndex * width + cell.ColumnIndex + 1 : 0;
            for (int offset = 0; offset < cells; offset++)
            {
                int at = (start + offset) % cells;
                int r = at / width, c = at % width;
                var text = data.Cell(r, c);
                if (empty ? c == 0 || text.Length > 0 : !text.Contains(find.Text, StringComparison.CurrentCultureIgnoreCase)) continue;
                table.CurrentCell = table[c, r];
                table.Focus();
                Note("Linha " + (r + 1) + "     ·     " + table.Columns[c].HeaderText);
                return;
            }
            Note(empty ? "Todas as traduções estão preenchidas." : "Texto não encontrado.");
        }
        void EditText()
        {
            FinishCell();
            if (table.CurrentCell == null) return;
            int row = table.CurrentCell.RowIndex, col = table.CurrentCell.ColumnIndex;
            if (col == 0) { table.Focus(); table.BeginEdit(true); return; }
            string current = data.Cell(row, col);
            using var dialog = new Form
            {
                Text = "@" + data.Cell(row, 0) + "   /   " + table.Columns[col].HeaderText,
                StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(590, 310),
                MinimumSize = new Size(400, 245),
                BackColor = Chrome.Body,
                ShowInTaskbar = false
            };
            var box = dialog.Add(Box("", 566, 4096), 12, 12);
            box.Multiline = true;
            box.ScrollBars = ScrollBars.Vertical;
            box.Height = 244; box.Anchor = Wide | AnchorStyles.Bottom;
            box.Text = current.ReplaceLineEndings();
            box.AcceptsReturn = true;
            string updated = current;
            var save = dialog.Add(Command("Confirmar", 110, () =>
            {
                updated = box.Text.ReplaceLineEndings("\n");
                if (updated.Length > 2048) { MessageBox.Show(dialog, "Use até 2.048 caracteres."); return; }
                dialog.DialogResult = DialogResult.OK;
            }, true), 468, 270);
            var cancel = dialog.Add(Command("Cancelar", 98, () => dialog.DialogResult = DialogResult.Cancel), 364, 270);
            save.Anchor = cancel.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
            dialog.CancelButton = cancel;
            if (dialog.ShowDialog(this) != DialogResult.OK || updated == current.ReplaceLineEndings("\n")) return;
            data.SetCell(row, col, updated);
            table.InvalidateCell(col, row);
        }

        var import = page.Add(Command("Importar CSV", 106, () => ImportTable(() => Redraw(0))), PageWidth - 220, 14);
        var export = page.Add(Command("Exportar CSV", 106, ExportTable), PageWidth - 110, 14);
        import.Anchor = export.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        Redraw(0);
    }
}
