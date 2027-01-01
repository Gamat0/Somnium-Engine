// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed class UnityInputPreview : Form
{
    readonly UnityInputManager source;
    readonly JsonArray current;
    readonly DataGridView rows;
    readonly CheckBox replace;
    readonly Label summary;
    readonly TextBox details;
    readonly Button apply;
    internal JsonArray Result { get; private set; } = [];
    internal bool CanApply => apply.Enabled;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal bool ReplaceAll { get => replace.Checked; set => replace.Checked = value; }

    internal UnityInputPreview(UnityInputManager source, JsonArray current)
    {
        this.source = source;
        this.current = current;
        Text = "Importar eixos da Unity   ·   Somnium";
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false; MinimizeBox = false; MaximizeBox = false;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        ClientSize = new(796, 536);
        BackColor = Pane; ForeColor = Ink; Font = Face(13);
        this.Add(Caption("Eixos de entrada", 258, 30, Ink, 18, true), 16, 9);
        var total = this.Add(Caption($"{source.Axes.Count} entradas   ·   {source.Names.Count} nomes   ·   {current.Count} entradas no projeto",
            490, 25, Accent), 288, 13);
        total.TextAlign = ContentAlignment.MiddleRight;
        this.Add(Caption("Cada nome importado substitui todas as entradas de mesmo nome. As combinações do arquivo ficam juntas.",
            764, 24, Muted), 16, 42);
        rows = this.Add(new DataGridView
        {
            Name = "Axes", AccessibleName = "Entradas e alterações previstas", Size = new(764, 229),
            BackgroundColor = Well, ForeColor = Ink, BorderStyle = BorderStyle.None, GridColor = Stroke,
            ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
            MultiSelect = false, RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            EnableHeadersVisualStyles = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            ColumnHeadersHeight = 28, RowTemplate = { Height = 25 },
            DefaultCellStyle = new DataGridViewCellStyle { BackColor = Well, ForeColor = Ink, SelectionBackColor = Blue,
                SelectionForeColor = Color.White, Padding = new Padding(4, 0, 2, 0) },
            ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle { BackColor = Raised, ForeColor = Ink,
                SelectionBackColor = Raised, SelectionForeColor = Ink, Font = Face(12, true), Padding = new Padding(4, 0, 2, 0) }
        }, 16, 74);
        foreach (var (title, width) in new[] { ("Eixo", 28), ("Tipo", 18), ("Botões ou canal", 34), ("Resultado", 20) })
            rows.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = title, FillWeight = width, SortMode = DataGridViewColumnSortMode.NotSortable
            });
        rows.SelectionChanged += (_, _) => Describe();
        details = this.Add(new TextBox
        {
            Size = new(764, 77), BorderStyle = BorderStyle.None, BackColor = Pane, ForeColor = Ink,
            Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, AccessibleName = "Valores da entrada"
        }, 17, 313);
        replace = this.Add(new CheckBox
        {
            Name = "ReplaceAll", Size = new(756, 25), ForeColor = Ink,
            Text = "Remover também as entradas personalizadas do projeto que não estão no arquivo"
        }, 16, 393);
        replace.CheckedChanged += (_, _) => Populate();
        summary = this.Add(Caption("", 762, 26, Muted), 16, 423);
        string physical = source.PhysicalKeys == null ? "" : " A opção global de teclas físicas da Unity não é importada.";
        this.Add(Caption("Os padrões sem substituição continuam disponíveis." + physical, 762, 23, Muted, 12), 16, 450);
        this.Add(Caption("Ctrl+Z desfaz a importação em uma etapa.", 450, 30, Muted), 16, 487);
        var cancel = this.Add(Btn("Cancelar", 112, () => DialogResult = DialogResult.Cancel), 522, 486);
        apply = this.Add(Btn("Importar", 132, () => DialogResult = DialogResult.OK, true), 648, 486);
        apply.TabStop = cancel.TabStop = true;
        CancelButton = cancel;
        Populate();
    }

    void Populate()
    {
        Result = source.Combine(current, ReplaceAll);
        var existing = current.Select(n => n.S("name")).ToHashSet(StringComparer.Ordinal);
        var selected = rows.CurrentRow?.Index ?? 0;
        rows.Rows.Clear();
        void AddRow(JsonNode entry, string action)
        {
            int channel = (int)entry.N("axis");
            string pad = entry.N("joyNum") == 0 ? "Todos" : "Controle " + entry.S("joyNum");
            string kind = entry.S("type") switch { "mouse" => "Mouse", "joystick" => "Controle", _ => "Botões" };
            string what = entry.S("type") switch
            {
                "mouse" => channel switch { 0 => "X", 1 => "Y", 2 => "Roda vertical", 3 => "Roda horizontal", _ => "Canal " + channel },
                "joystick" => $"{pad}   ·   Canal {channel}",
                _ => string.Join("   /   ", new[] { "negativeButton", "positiveButton", "altNegativeButton", "altPositiveButton" }
                    .Select(key => entry.S(key)).Where(value => value != ""))
            };
            int id = rows.Rows.Add(entry.S("name"), kind, what == "" ? "—" : what, action);
            rows.Rows[id].Tag = entry;
            rows.Rows[id].Cells[3].Style.ForeColor = action switch
            { "Remover" => Warn, "Manter" => Muted, "Substituir" => Accent, _ => Success };
        }
        foreach (var entry in source.Axes)
            AddRow(entry!, existing.Contains(entry.S("name")) ? "Substituir" : "Adicionar");
        int retained = 0;
        foreach (var entry in current)
            if (!source.Names.Contains(entry.S("name")))
            {
                AddRow(entry!, ReplaceAll ? "Remover" : "Manter");
                if (!ReplaceAll) retained++;
            }
        if (rows.RowCount > 0) rows.CurrentCell = rows.Rows[Math.Min(selected, rows.RowCount - 1)].Cells[0];
        Describe();
        bool overflow = Result.Count > UnityInputManager.MaxAxes, same = JsonNode.DeepEquals(Result, current);
        summary.Text = overflow ? $"{Result.Count} entradas excedem o limite de 256. Reduza o arquivo ou remova as demais entradas." :
            same ? "Sem alterações no projeto." : Result.Count == 0 ? "A lista vazia restaura somente os eixos padrão." :
            $"{Result.Count} entradas após a importação. O projeto mantém {retained} e substitui ou remove {current.Count - retained} das anteriores.";
        summary.ForeColor = overflow || ReplaceAll && current.Count > 0 ? Warn : Muted;
        apply.Enabled = !same && !overflow;
        AcceptButton = ReplaceAll || !apply.Enabled ? CancelButton : apply;
    }

    void Describe()
    {
        if (rows.CurrentRow?.Tag is not JsonNode axis)
        {
            if (details != null) details.Text = "Nenhum eixo selecionado.";
            return;
        }
        string Value(string key) => axis.S(key) is "" ? "—" : axis.S(key);
        string Yes(string key) => axis.B(key) ? "sim" : "não";
        bool unmapped = axis.S("type") == "joystick" && axis.N("axis") > 5;
        details.Text = $"{Value("name")}    ·    Gravidade {Value("gravity")}    ·    Zona morta {Value("dead")}    ·    Sensibilidade {Value("sensitivity")}\r\n" +
            $"Negativo {Value("negativeButton")}  /  {Value("altNegativeButton")}    ·    Positivo {Value("positiveButton")}  /  {Value("altPositiveButton")}\r\n" +
            $"Retorno a zero {Yes("snap")}    ·    Inverter {Yes("invert")}    ·    Canal {Value("axis")}    ·    Controle {Value("joyNum")} (0 = todos)\r\n" +
            (unmapped ? "Canal preservado sem mapeamento padrão.   " : "") +
            $"Descrições    −  {Value("descriptiveNegativeName")}     +  {Value("descriptiveName")}";
    }
}
