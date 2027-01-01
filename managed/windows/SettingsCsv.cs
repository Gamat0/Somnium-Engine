// SPDX-License-Identifier: MIT
using System.Text;
using System.Text.RegularExpressions;

namespace Somnium.Windows;

// CSV de textos do projeto. Campos vazios na planilha preservam traduções
// já preenchidas. Uma importação inválida não entrega uma tabela parcial.
internal static class SettingsCsv
{
    internal sealed record Plan(JsonObject Table, int Languages, int Keys, int Replaced, int Filled);
    const int MaxBytes = 64 * 1024 * 1024;
    static readonly UTF8Encoding Utf8 = new(false, true);

    static IEnumerable<string[]> Records(string text)
    {
        int at = text.StartsWith('\uFEFF') ? 1 : 0;
        while (at < text.Length)
        {
            if (text[at] is '\r' or '\n') { at++; continue; }
            var row = new List<string>();
            while (true)
            {
                if (row.Count >= 33) throw new InvalidDataException("O CSV excede 32 idiomas.");
                bool quoted = at < text.Length && text[at] == '"';
                if (quoted) at++;
                var cell = new StringBuilder();
                bool closed = !quoted;
                while (at < text.Length)
                {
                    char c = text[at];
                    if (!quoted && c is ',' or '\n' or '\r') break;
                    at++;
                    if (c == '"')
                    {
                        if (!quoted) throw new InvalidDataException("Aspas inesperadas no CSV.");
                        if (at == text.Length || text[at] != '"') { closed = true; break; }
                        at++;
                    }
                    if (c == '\0' || cell.Length >= 2048)
                        throw new InvalidDataException("Célula inválida ou maior que 2.048 caracteres.");
                    cell.Append(c);
                }
                if (!closed) throw new InvalidDataException("Faltam aspas no fim de uma célula do CSV.");
                row.Add(cell.ToString());
                if (at >= text.Length || text[at] is '\r' or '\n') break;
                if (text[at++] != ',') throw new InvalidDataException("Separe as colunas do CSV com vírgulas.");
            }
            yield return row.ToArray();
        }
    }

    public static Plan Merge(JsonObject table, string text)
    {
        using var reader = Records(text).GetEnumerator();
        if (!reader.MoveNext() || reader.Current.Length < 2 ||
            !reader.Current[0].Trim().Equals("key", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("O CSV deve começar com key e os códigos dos idiomas, separados por vírgula.");
        var target = table.DeepClone().AsObject();
        var languages = target.A("locales");
        var rows = target.A("rows");
        int nlang = languages.Count, nkeys = rows.Count;
        var columns = new List<int>();
        foreach (var label in reader.Current.Skip(1))
        {
            string code = SettingsModel.LanguageCode(label);
            int index = languages.Select(n => n!.ToString()).ToList()
                .FindIndex(c => code.Equals(c, StringComparison.OrdinalIgnoreCase));
            if (index < 0)
            {
                if (languages.Count >= 32) throw new InvalidDataException("A tabela aceita até 32 idiomas.");
                index = languages.Count;
                languages.Add(code);
                foreach (var row in rows) row.A("values").Add("");
            }
            if (columns.Contains(index)) throw new InvalidDataException("Idioma repetido no CSV. " + code);
            columns.Add(index);
        }
        var byKey = rows.ToDictionary(r => r.S("key"), r => r.A("values"));
        HashSet<string> seen = [];
        int replaced = 0, filled = 0;
        while (reader.MoveNext())
        {
            string[] values = reader.Current;
            string key = values[0].Trim().TrimStart('@');
            if (values.Length != columns.Count + 1)
                throw new InvalidDataException("Quantidade incorreta de colunas em " + key + ".");
            if (!Regex.IsMatch(key, @"\A[0-9A-Za-z_-]{1,80}\z") || !seen.Add(key))
                throw new InvalidDataException("Chave inválida ou repetida no CSV. " + key);
            if (!byKey.TryGetValue(key, out var cells))
            {
                if (rows.Count >= 4096) throw new InvalidDataException("A tabela aceita até 4096 chaves.");
                cells = new JsonArray();
                for (int i = 0; i < languages.Count; i++) cells.Add("");
                rows.Add(new JsonObject { ["key"] = key, ["values"] = cells });
            }
            for (int i = 0; i < columns.Count; i++)
            {
                string value = values[i + 1];
                int col = columns[i];
                string before = cells[col]!.ToString();
                if (value == "" || before == value) continue;
                if (before.Length > 0) replaced++;
                else filled++;
                cells[col] = value;
            }
        }
        return new(target, languages.Count - nlang, rows.Count - nkeys, replaced, filled);
    }

    public static string Encode(JsonObject table)
    {
        var output = new StringBuilder();
        static string Quote(string raw) => "\"" + raw.Replace("\"", "\"\"") + "\"";
        void Line(string key, JsonArray cells)
        {
            output.Append(Quote(key));
            foreach (var node in cells) output.Append(',').Append(Quote(node!.ToString()));
            output.Append("\r\n");
            if (output.Length > MaxBytes) throw new InvalidDataException("O CSV excede 64 MiB.");
        }
        Line("key", table.A("locales"));
        foreach (var row in table.Objects("rows")) Line(row.S("key"), row.A("values"));
        var result = output.ToString();
        if (Utf8.GetByteCount(result) + 3 > MaxBytes) throw new InvalidDataException("O CSV excede 64 MiB.");
        return result;
    }

    public static string ReadFile(string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length > MaxBytes) throw new InvalidDataException("O CSV excede 64 MiB.");
        byte[] bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        return Utf8.GetString(bytes);
    }
}

internal sealed partial class SettingsDialog
{
    bool TableReady()
    {
        FinishCell();
        if (data.TranslationError() is not { } problem) return true;
        RevealKey(problem.Row);
        Note(problem.Error, true);
        return false;
    }

    void ImportTable(Action refresh)
    {
        if (!TableReady()) return;
        using var picker = new OpenFileDialog { Title = "Importar traduções", Filter = "Traduções UTF-8|*.csv" };
        if (picker.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var plan = SettingsCsv.Merge(data.Table, SettingsCsv.ReadFile(picker.FileName));
            if (plan.Replaced + plan.Filled + plan.Keys + plan.Languages == 0)
            { Note("O arquivo não acrescenta alterações."); return; }
            string text = $"Novos idiomas    {plan.Languages}\nNovas chaves    {plan.Keys}\n" +
                $"Textos preenchidos    {plan.Filled}\nTextos substituídos    {plan.Replaced}\n\n" +
                "As células vazias preservam traduções existentes. Importar para a tabela em edição?";
            if (MessageBox.Show(this, text, "Conferir traduções", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            Project["translations"] = plan.Table;
            refresh();
            Note("Tabela combinada. Use Aplicar para atualizar o projeto.");
        }
        catch (Exception ex) { Note(ex.Message, true); }
    }

    void ExportTable()
    {
        if (!TableReady()) return;
        using var picker = new SaveFileDialog
        {
            Filter = "Traduções UTF-8|*.csv",
            FileName = $"Traducoes-{DateTime.Now:yyyyMMdd-HHmmss}.csv",
            OverwritePrompt = false,
            Title = "Criar uma cópia das traduções"
        };
        if (picker.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            if (File.Exists(picker.FileName)) throw new IOException("Escolha um nome novo para preservar o CSV existente.");
            string text = SettingsCsv.Encode(data.Table);
            using (var stream = new FileStream(picker.FileName, FileMode.CreateNew, FileAccess.Write))
            using (var writer = new StreamWriter(stream, new UTF8Encoding(true))) writer.Write(text);
            Note("Traduções exportadas para " + picker.FileName);
        }
        catch (Exception ex) { Note(ex.Message, true); }
    }
}
