// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    sealed class HierarchyRenameDialog : Form
    {
        internal HierarchyRenamePreview Preview { get; private set; } = null!;

        internal HierarchyRenameDialog(HierarchyRenameBatch batch)
        {
            Text = "Renomear em lote";
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedDialog; StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = MaximizeBox = ShowInTaskbar = false;
            BackColor = Chrome.Body; ForeColor = Chrome.Light; Font = Face(13);
            int rows = Math.Clamp(batch.Items.Length, 3, 9);
            int footer = 158 + 26 + rows * 24;
            ClientSize = new(674, footer + 64);

            Label LabelAt(string title, int x, int y, int width) =>
                this.Add(Caption(title, width, 20, Chrome.Text, 12.5f), x, y);
            TextBox Field(string label, int x, int y, int width, int order, string initial = "")
            {
                var field = this.Add(Input(initial, width), x, y);
                field.BackColor = Chrome.Field; field.ForeColor = Chrome.Light;
                field.TabIndex = order; field.AccessibleName = label; field.MaxLength = 257;
                return field;
            }
            RadioButton Mode(string title, int x, int index)
            {
                var option = this.Add(new RadioButton
                {
                    Appearance = Appearance.Button, Text = title, TextAlign = ContentAlignment.MiddleCenter,
                    Size = new(133, 26), FlatStyle = FlatStyle.Flat, BackColor = Chrome.Button,
                    Font = Face(12.5f), TabIndex = index, Cursor = Cursors.Hand
                }, x, 14);
                option.FlatAppearance.BorderSize = 0;
                option.FlatAppearance.CheckedBackColor = Chrome.Blue;
                option.FlatAppearance.MouseOverBackColor = Chrome.Over;
                return option;
            }
            Mode("Nome base", 16, 0).Checked = true;
            var replace = Mode("Substituir texto", 150, 1);
            int locked = batch.Items.Count(i => i.Locked);
            string count = $"{batch.Items.Length} selecionados" + (locked == 0 ? ""
                : locked == 1 ? "   ·   1 bloqueado" : $"   ·   {locked} bloqueados");
            var summary = LabelAt(count, 291, 17, 367);
            summary.TextAlign = ContentAlignment.MiddleRight;
            LabelAt("Prefixo", 16, 48, 140);
            var prefix = Field("Prefixo", 16, 70, 140, 2);
            var baseLabel = LabelAt("Nome base", 168, 48, 338);
            var title = Field("Nome base", 168, 70, 338, 3);
            title.PlaceholderText = "Manter nomes atuais";
            var findLabel = LabelAt("Procurar", 168, 48, 163);
            var find = Field("Procurar", 168, 70, 163, 3);
            find.PlaceholderText = "Texto exato";
            var changeLabel = LabelAt("Substituir por", 343, 48, 163);
            var replacement = Field("Substituir por", 343, 70, 163, 4);
            replacement.PlaceholderText = "Remover texto";
            LabelAt("Sufixo", 518, 48, 140);
            var suffix = Field("Sufixo", 518, 70, 140, 5);

            var numbered = this.Add(new CheckBox
            {
                Text = "Numerar", AutoSize = true, TabIndex = 6, ForeColor = Chrome.Light
            }, 16, 114);
            LabelAt("Início", 120, 112, 42);
            var start = Field("Início", 168, 111, 86, 7, "1");
            LabelAt("Dígitos", 270, 112, 49);
            var digits = Field("Dígitos", 324, 111, 42, 8, "2");
            LabelAt("Separador", 382, 112, 73);
            var separator = Field("Separador", 459, 111, 47, 9, "_");
            var order = LabelAt("Ordem da Hierarquia", 518, 112, 140);
            order.TextAlign = ContentAlignment.MiddleRight; order.ForeColor = Chrome.Quiet;

            // As células são calculadas sob demanda, inclusive em seleções de milhares de linhas.
            var table = this.Add(new DataGridView
            {
                AccessibleName = "Prévia dos nomes", TabIndex = 10, Size = new(642, rows * 24 + 26),
                VirtualMode = true, ReadOnly = true, MultiSelect = false, RowHeadersVisible = false,
                AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                AllowUserToResizeColumns = false, AllowUserToResizeRows = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect, BorderStyle = BorderStyle.None,
                BackgroundColor = Chrome.Field, GridColor = Chrome.Split, EnableHeadersVisualStyles = false,
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single,
                ColumnHeadersHeight = 26, ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                RowTemplate = { Height = 24 }, Font = Face(12.5f),
                DefaultCellStyle = new DataGridViewCellStyle
                {
                    BackColor = Chrome.Row, ForeColor = Chrome.Light, SelectionBackColor = Chrome.Blue,
                    SelectionForeColor = Color.White, Padding = new Padding(5, 0, 3, 0)
                },
                ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
                {
                    BackColor = Chrome.Head, ForeColor = Chrome.Text, SelectionBackColor = Chrome.Head,
                    SelectionForeColor = Chrome.Text, Font = Face(12.5f, true), Padding = new Padding(5, 0, 0, 0)
                }
            }, 16, 148);
            table.AlternatingRowsDefaultCellStyle.BackColor = Chrome.Body;
            foreach (var (header, weight) in new[] { ("Nome atual", 39), ("Novo nome", 43), ("Estado", 18) })
                table.Columns.Add(new DataGridViewTextBoxColumn
                {
                    HeaderText = header, FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable
                });
            table.CellValueNeeded += (_, e) =>
            {
                if (e.RowIndex < 0 || e.RowIndex >= batch.Items.Length) return;
                e.Value = e.ColumnIndex switch
                {
                    0 => batch.Items[e.RowIndex].Name,
                    1 => Preview.Names[e.RowIndex],
                    _ => Preview.States[e.RowIndex]
                };
            };
            table.CellFormatting += (_, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex == 0) return;
                e.CellStyle!.ForeColor = Preview.States[e.RowIndex] switch
                {
                    "Inválido" => Chrome.Error, "Repetido" => Warn,
                    "Alterado" => e.ColumnIndex == 1 ? Chrome.Light : Accent, _ => Chrome.Quiet
                };
            };
            var status = LabelAt("", 16, footer + 8, 410);
            status.Height = 31;
            var cancel = this.Add(Btn("Cancelar", 98, () => DialogResult = DialogResult.Cancel), 439, footer + 8);
            var apply = this.Add(Btn("Renomear", 111, () => DialogResult = DialogResult.OK), 547, footer + 8);
            cancel.TabStop = apply.TabStop = true;
            cancel.TabIndex = 12; apply.TabIndex = 11;
            cancel.BackColor = Chrome.Button;
            apply.BackColor = Chrome.Blue; apply.FlatAppearance.MouseOverBackColor = Chrome.Highlight;
            CancelButton = cancel; AcceptButton = apply;

            static int Number(TextBox field) => int.TryParse(field.Text.Trim(), NumberStyles.None,
                CultureInfo.InvariantCulture, out int n) ? n : -1;
            void UpdatePreview()
            {
                title.Visible = baseLabel.Visible = !replace.Checked;
                find.Visible = findLabel.Visible = replacement.Visible = changeLabel.Visible = replace.Checked;
                start.Enabled = digits.Enabled = separator.Enabled = numbered.Checked;
                Preview = batch.Preview(new(title.Text, replace.Checked ? find.Text : null, replacement.Text,
                    prefix.Text, suffix.Text, numbered.Checked, Number(start), Number(digits), separator.Text));
                apply.Enabled = Preview.Ready;
                string progress = Preview.Changed switch
                {
                    0 => "Nenhuma alteração", 1 => "1 alteração", _ => $"{Preview.Changed} alterações"
                };
                status.Text = Preview.Issue ?? progress + (Preview.Duplicates == 0 ? "" : "   ·   Nomes repetidos entre irmãos");
                status.ForeColor = Preview.Issue != null ? Chrome.Error : Preview.Duplicates != 0 ? Warn : Chrome.Text;
                table.Invalidate();
            }
            foreach (var field in Controls.OfType<TextBox>()) field.TextChanged += (_, _) => UpdatePreview();
            numbered.CheckedChanged += (_, _) => UpdatePreview();
            replace.CheckedChanged += (_, _) => UpdatePreview();
            UpdatePreview();
            table.RowCount = batch.Items.Length;
            Shown += (_, _) => { table.ClearSelection(); title.Focus(); };
        }
    }
}
