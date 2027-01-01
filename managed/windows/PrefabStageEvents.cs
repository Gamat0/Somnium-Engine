// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class PrefabStageEditor
{
    readonly IReadOnlyDictionary<string, JsonObject> eventTypes;
    readonly JsonObject? nativeEvents;
    string? openEvent;
    int eventPage;
    const int CallsPerPage = 5;

    // A digitação não recria o painel em cada tecla. Após o primeiro caractere,
    // um campo renomeado já pode estar salvo pelo nome novo.
    static void EditCalls(JsonObject owner, string component, ScriptEvents.Field field, Action<JsonArray> edit)
    {
        var script = owner.Item("components", component) ?? throw new InvalidDataException("Script ausente no prefab.");
        if (field.Name != field.Key && script["events"]?[field.Name] != null) field = field with { Key = field.Name };
        var calls = ScriptEvents.List(script, field).DeepClone().AsArray();
        edit(calls);
        if (calls.Count > ScriptEvents.Limit) throw new InvalidDataException("Limite de vínculos atingido.");
        ScriptEvents.Store(script, field, calls);
    }

    bool EventControls(JsonObject script)
    {
        string component = script.S("id");
        eventTypes.TryGetValue(script.S("script"), out var metadata);
        var fields = ScriptEvents.Fields(script, metadata).ToArray();
        foreach (var field in fields)
        {
            var list = ScriptEvents.List(script, field);
            string key = $"event.{component}.{field.Name}";
            if (list.Count > 0 && openEvent == null) openEvent = key;
            bool expanded = openEvent == key;
            if (field.Header != "")
            {
                right.Add(Caption(field.Header, 302, 22, PaleBlue, 12.5f, true), 10, row);
                row += 25;
            }
            void Display(string id, int nextPage)
            {
                openEvent = id;
                eventPage = nextPage;
                Stage.EndEdit();
                RefreshEditor(true, false, true);
            }
            var title = ButtonAt(right, (expanded ? "▾  " : "▸  ") + field.Title.Replace("&", "&&"),
                10, row, 229, () => Display(expanded ? "" : key, 0));
            title.Name = key;
            title.TextAlign = ContentAlignment.MiddleLeft;
            title.AutoEllipsis = true;
            title.BackColor = Bar;
            title.ForeColor = field.Missing ? Alert : Letters;
            Tips.SetToolTip(title, field.Title + (field.Tip == "" ? "" : Environment.NewLine + field.Tip));
            var count = right.Add(Caption(list.Count.ToString(), 39, 23, Quiet, 12), 240, row);
            count.TextAlign = ContentAlignment.MiddleCenter;
            var add = ButtonAt(right, "+", 281, row, 32, () => Run(() =>
            {
                Stage.Edit(owner => EditCalls(owner, component, field, calls => calls.Add(ScriptEvents.Empty())));
                openEvent = key;
                eventPage = list.Count / CallsPerPage;
            }, true, false, true));
            add.Name = key + ".add";
            add.Enabled = !field.Missing && list.Count < ScriptEvents.Limit;
            add.AccessibleName = "Adicionar ouvinte a " + field.Label;
            Tips.SetToolTip(add, add.AccessibleName);
            row += 28;
            if (!expanded) continue;
            if (field.Missing) Note(field.Tip);
            if (list.Count == 0) { Note("Lista vazia. Use + para adicionar um ouvinte.", 24); continue; }
            eventPage = Math.Clamp(eventPage, 0, (list.Count - 1) / CallsPerPage);
            int start = eventPage * CallsPerPage, end = Math.Min(start + CallsPerPage, list.Count);
            if (list.Count > CallsPerPage)
            {
                ButtonAt(right, "‹", 10, row, 32, () => Display(key, eventPage - 1)).Enabled = start != 0;
                var range = right.Add(Caption($"{start + 1}–{end} de {list.Count}", 233, 24, Quiet, 12), 45, row);
                range.TextAlign = ContentAlignment.MiddleCenter;
                ButtonAt(right, "›", 281, row, 32, () => Display(key, eventPage + 1)).Enabled = end < list.Count;
                row += 28;
            }
            for (int i = start; i < end; i++)
                EventCall(component, field, key + "." + i, list[i]!.AsObject(), i, list.Count);
        }
        return fields.Length > 0;
    }

    void EventCall(string component, ScriptEvents.Field field, string key, JsonObject call, int index, int count)
    {
        void Write(JsonObject owner, Action<JsonObject> change) =>
            EditCalls(owner, component, field, calls => change(calls[index]!.AsObject()));
        void Set(string name, string value) => Stage.Edit(owner => Write(owner, c => c[name] = value));
        void ChangeOrder(int step) => Run(() =>
        {
            Stage.Edit(owner => EditCalls(owner, component, field, calls =>
            {
                var entry = calls[index];
                calls.RemoveAt(index);
                if (step != 0) calls.Insert(index + step, entry);
            }));
            eventPage = (index + step) / CallsPerPage;
        }, true, false, true);
        void ControlAt(int x, string suffix, string symbol, string hint, int step, bool enabled)
        {
            var b = ButtonAt(right, symbol, x, row, 31, () => ChangeOrder(step));
            b.Name = key + suffix;
            b.Enabled = enabled;
            b.AccessibleName = hint;
            Tips.SetToolTip(b, hint);
        }
        right.Add(Caption($"Ouvinte {index + 1}", 185, 23, PaleBlue, 12.5f, true), 10, row);
        ControlAt(214, ".up", "↑", "Mover para cima", -1, index > 0);
        ControlAt(248, ".down", "↓", "Mover para baixo", 1, index + 1 < count);
        ControlAt(282, ".remove", "−", "Remover ouvinte", 0, true);
        row += 28;
        if (field.Missing)
        {
            Note((Stage.Scene.Item("entities", call.S("target")).S("name", "Destino ausente") + "  ·  " +
                call.S("method", "Sem função")), 24);
            return;
        }
        Pick(key + ".state", "Estado", [new("Off", "Desligado"), new("EditorAndRuntime", "Editor e execução"),
            new("RuntimeOnly", "Em execução")], call.S("state", "RuntimeOnly"), value => Set("state", value));
        Pick(key + ".target", "Objeto", Entities(), call.S("target"), id =>
            Stage.Edit(owner => Write(owner, entry =>
            {
                entry["target"] = id;
                ScriptEvents.Assign(entry, null);
            })));
        var target = Stage.Scene.Item("entities", call.S("target"));
        var methods = target == null ? [] : ScriptEvents.Methods(target, field, Stage.Scene, eventTypes, nativeEvents)
            .OrderByDescending(m => m.Dynamic).ThenBy(m => m.Group, StringComparer.OrdinalIgnoreCase)
            .ThenBy(m => m.Label, StringComparer.OrdinalIgnoreCase).ToArray();
        int chosen = Array.FindIndex(methods, m => m.Matches(call));
        bool missing = chosen < 0 && call.S("method") != "";
        var options = methods.Select((m, i) => new Option(i.ToString(),
            m.Group + "." + m.Label + (m.Dynamic ? "   ·   Dinâmico" : ""))).Prepend(new Option("", "Sem função"));
        if (missing) options = options.Append(new Option("?", "Ausente   ·   " + call.S("method")));
        Pick(key + ".method", "Função", options, missing ? "?" : chosen < 0 ? "" : chosen.ToString(), id =>
            Stage.Edit(owner => Write(owner, c => ScriptEvents.Assign(c, id == "" ? null : methods[int.Parse(id)]))));
        if (right.Controls[key + ".method"] is AuthoringChoice picker)
        {
            picker.Enabled = methods.Length > 0 || missing;
            picker.DropDownWidth = 385;
            picker.ForeColor = missing ? Alert : Letters;
            Tips.SetToolTip(picker, picker.SelectedItem?.ToString());
        }
        if (chosen < 0) return;
        string argument = key + ".argument";
        switch (methods[chosen].Mode)
        {
            case "bool":
                Toggle(argument, "Valor", 120, 192, call.B("argument"), (owner, b) => Write(owner, c => c["argument"] = b));
                row += 28;
                break;
            case "GameObject":
                Pick(argument, "Argumento", Entities(), call.S("argument"), id => Set("argument", id));
                break;
            case "string":
                TextField(argument, "Argumento", call.S("argument"),
                    (owner, value) => Write(owner, c => c["argument"] = value), limit: 2048);
                break;
            case "int":
                FieldName("Argumento");
                NumberAt(argument, "Argumento", 120, row, 193, call.N("argument"), int.MinValue, int.MaxValue,
                    (owner, value) => Write(owner, c => c["argument"] = (int)value), 1, 0);
                row += 28;
                break;
            case "float":
                FieldName("Argumento");
                string validText = call.N("argument").ToString("G9", CultureInfo.InvariantCulture);
                var number = right.Add(Input(validText, 193), 120, row);
                number.BackColor = Field;
                number.Name = argument;
                number.AccessibleName = "Argumento";
                number.Font = Face(12.5f);
                number.TextChanged += (_, _) =>
                {
                    if (syncing) return;
                    bool valid = float.TryParse(number.Text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture,
                        out float value) && float.IsFinite(value);
                    number.BackColor = valid ? Field : Hex("#683f38");
                    if (!valid || validText == number.Text) return;
                    validText = number.Text;
                    Run(() => Stage.Edit(owner => Write(owner, c => c["argument"] = value), argument), false, false);
                };
                number.Leave += (_, _) =>
                {
                    Stage.EndEdit();
                    if (!syncing && number.Text != validText) number.Text = validText;
                };
                number.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { view.Focus(); e.SuppressKeyPress = true; } };
                row += 28;
                break;
        }
        row += 5;
    }
}
