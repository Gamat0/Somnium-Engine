// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

// Consulta metadados já produzidos pelo editor. Não cria uma instância
// do componente nem executa inicializadores do projeto dentro do prefab.
internal sealed partial class PrefabStageEditor
{
    string scriptPanel = "";
    void ScriptControls(string component, ScriptField[] fields)
    {
        var open = scriptPanel == component;
        var toggle = ButtonAt(right, open ? "Recolher" : $"Campos ({fields.Length})", 205, row - 26, 108, () =>
        {
            scriptPanel = open ? "" : component;
            RefreshEditor(true, false, true);
        }, open);
        toggle.Name = "component." + component;
        if (!open) return;
        string group = "";
        foreach (var field in fields)
        {
            if (group != field.Header && field.Header != "")
            {
                group = field.Header;
                right.Add(Caption(group, 300, 24, PaleBlue, 12.5f, true), 10, row); row += 26;
            }
            ScriptControl(component, field);
        }
        var resetFields = Wide("Restaurar valores do script", () => Run(() =>
            Stage.Edit(owner =>
            {
                foreach (var field in fields) Stage.WriteField(owner, component, field, null);
            }), true, false, true));
        resetFields.Name = "reset." + component;
    }
    // NumericUpDown usa decimal e pode arredondar ou estourar antes de a pessoa editar.
    void ScalarControl(string key, ScriptField field, string value, Action<JsonObject, JsonNode?> write)
    {
        if (field.Warning != "") Note(field.Warning);
        FieldName(field.Label);
        bool text = field.Kind == "string", multi = text && field.MinLines > 0;
        var box = right.Add(Input("", 193), 120, row);
        box.BackColor = Field; box.ForeColor = Letters; box.Font = Face(12.5f);
        box.Name = key; box.AccessibleName = field.Label; box.MaxLength = 0;
        if (text)
        {
            box.Multiline = true; box.WordWrap = field.TextArea; box.AcceptsReturn = multi;
            box.Height = multi ? field.MinLines * box.Font.Height + 6 : 22;
            box.ScrollBars = multi ? ScrollBars.Vertical : ScrollBars.None;
        }
        else box.TextAlign = HorizontalAlignment.Right;
        box.ReadOnly = text && value.Contains('\0');
        box.Text = text ? ScriptField.WindowsText(value) : field.Warning == "" ? field.Format(field.NumericValue) : value;
        string previous = box.Text;
        box.Leave += (_, _) =>
        {
            if (syncing || box.Text == previous) return;
            Run(() =>
            {
                JsonNode? next = text ? JsonValue.Create(ScriptField.ProjectText(box.Text)) : field.ParseNumber(box.Text);
                Stage.Edit(o => write(o, next));
                previous = box.Text;
            }, field.Warning != "", false, true);
        };
        box.PreviewKeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) e.IsInputKey = true; };
        box.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Escape && (multi || e.KeyCode != Keys.Enter)) return;
            if (e.KeyCode == Keys.Escape) box.Text = previous;
            e.SuppressKeyPress = true;
            view.Focus();
        };
        row += Math.Max(28, box.Height + 6);
    }

    void ScriptControl(string component, ScriptField field)
    {
        string key = component + "." + field.Name;
        string label = field.Label;
        void Write(JsonObject obj, JsonNode? value) => Stage.WriteField(obj, component, field, value);
        string value = field.Value?.ToString() ?? "";
        switch (field.Kind)
        {
            case "bool":
                Toggle(key, label, 10, 300, bool.TryParse(value, out bool flag) && flag, (o, v) => Write(o, v));
                row += 26;
                break;
            case "int":
            case "float":
            case "double":
            case "string":
                ScalarControl(key, field, value, Write);
                break;
            case "GameObject":
                Pick(key, label, Entities(), value, id => Stage.Edit(o => Write(o, id)));
                break;
            case "Color":
                FieldName(label);
                string rgb = value.Length >= 7 ? value[..7] : "#000000";
                var color = Hex(rgb);
                var button = ButtonAt(right, value, 120, row, 193, () =>
                {
                    using var picker = new ColorDialog { FullOpen = true, Color = color };
                    if (picker.ShowDialog(this) != DialogResult.OK) return;
                    string selected = $"#{picker.Color.R:X2}{picker.Color.G:X2}{picker.Color.B:X2}";
                    Run(() => Stage.Edit(o => Write(o, selected)), true, false, true);
                });
                button.Name = key;
                button.BackColor = button.FlatAppearance.MouseOverBackColor = color;
                button.ForeColor = color.GetBrightness() > .6f ? Color.Black : Color.White;
                row += 29;
                break;
            case "Vector2":
            case "Vector3":
                int count = field.Kind == "Vector2" ? 2 : 3;
                var caption = right.Add(Caption(label, 65, 23, Letters, 12), 8, row);
                Tips.SetToolTip(caption, label);
                for (int k = 0; k < count; k++)
                {
                    int axis = k;
                    var input = NumberAt(key + "." + k, label + " " + "XYZ"[k], 74 + k * 80, row, 77,
                        SceneData.Number(field.Value?[k]), -1e6, 1e6, (o, v) =>
                        {
                            var previous = o.Item("components", component)?["values"]?[field.Name] as JsonArray;
                            var array = (previous?.Count == count ? previous : field.Value as JsonArray)?.DeepClone().AsArray();
                            if (array == null || array.Count != count) throw new InvalidDataException("Vetor inválido em " + label + ".");
                            array[axis] = v;
                            Write(o, array);
                        });
                    input.ForeColor = AxisColor[axis];
                }
                row += 28;
                break;
            default: Note("O campo " + label + " será conservado."); break;
        }
        if (right.Controls[key] is Control c)
        {
            string details = field.Name + "   ·   " + field.Kind;
            if (field.Tooltip != "") details += Environment.NewLine + field.Tooltip;
            Tips.SetToolTip(c, details);
        }
    }
}
