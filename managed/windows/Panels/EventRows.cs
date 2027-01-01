// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    readonly HashSet<string> foldedEvents = [];
    readonly List<(Rectangle Rect, Action<string> Apply)> eventDrops = [];
    readonly Dictionary<string, int> selectedListeners = [];
    sealed record EventCopy(string ProjectId, string SceneId, string[] Signature, JsonArray Rows);
    EventCopy? copiedCalls;
    Rectangle? hotEventDrop;
    (string Field, int Index)? movingListener;

    bool DropOnEvent(string id, Point fromTree, bool end)
    {
        if (!CanEdit || !details.Visible || eventDrops.Count == 0) return false;
        Point at = details.PointToClient(left.PointToScreen(fromTree));
        var drop = eventDrops.FindLast(item => item.Rect.Contains(at) && details.ClientRectangle.Contains(at));
        Rectangle? hover = end || drop.Apply == null ? null : drop.Rect;
        if (hotEventDrop != hover) { hotEventDrop = hover; details.Invalidate(); }
        if (drop.Apply == null) return false;
        if (end && scene.Item("entities", id) != null) drop.Apply(id);
        return true;
    }

    void EventRows(Rows ui, JsonObject script)
    {
        if (!ScriptMetadataReady || !scriptTypes.TryGetValue(script.S("script"), out var metadata)) return;
        var fields = ScriptEvents.Fields(script, metadata).ToArray();
        if (fields.Length == 0 || InspectedObject is not { } owner) return;
        // A segunda cópia de um mesmo script só corresponde à segunda cópia
        // nos demais objetos. Não invente componentes ausentes ao editar.
        string source = script.S("script");
        int slot = owner.Objects("components").Where(c => c.S("script") == source).TakeWhile(c => c != script).Count();
        var peers = InspectedGroup(owner).Where(o => o != owner)
            .Select(o => o.Objects("components").Where(c => c.S("script") == source).ElementAtOrDefault(slot)).ToArray();
        if (peers.Any(c => c == null))
        {
            ui.Heading("Evento ausente em parte da seleção");
            return;
        }
        foreach (var field in fields)
        {
            var targets = new List<EventSelection> { new(script, field, ScriptEvents.List(script, field)) };
            foreach (var peer in peers)
            {
                var other = ScriptEvents.Fields(peer!, metadata).FirstOrDefault(f => f.Name == field.Name);
                if (other != null) targets.Add(new(peer!, other, ScriptEvents.List(peer!, other)));
            }
            if (targets.Count == peers.Length + 1) DrawEvent(ui, targets);
        }
    }

    sealed record EventSelection(JsonObject Script, ScriptEvents.Field Field, JsonArray Rows);
    void DrawEvent(Rows ui, List<EventSelection> targets)
    {
        var s = ui.Surface;
        var (script, field, rows) = targets[0];
        string id = InspectedObject.S("id") + "/" + script.S("id") + "/" + field.Name;
        int count = targets.Min(t => t.Rows.Count);
        bool mixedSize = targets.Any(t => t.Rows.Count != count);
        int selectedIndex = Math.Clamp(selectedListeners.GetValueOrDefault(id, count - 1), -1, count - 1);
        bool open = !foldedEvents.Contains(id);
        bool add = ui.Enabled && !field.Missing && !mixedSize && count < ScriptEvents.Limit;
        int x = ui.Indent - 7, width = ui.End - x;
        void Select(int index) { selectedListeners[id] = index; details.Invalidate(); }
        void Edit(Action<JsonArray> action, int index)
        {
            if (!CanEdit || targets.Any(t => t.Script.Root != project ||
                !JsonNode.DeepEquals(ScriptEvents.List(t.Script, t.Field), t.Rows))) return;
            var edits = new List<(EventSelection Target, JsonArray Next)>();
            foreach (var target in targets)
            {
                var next = target.Rows.DeepClone().AsArray();
                action(next);
                if (!JsonNode.DeepEquals(target.Rows, next)) edits.Add((target, next));
            }
            if (edits.Count == 0) return;
            Select(Math.Min(index, edits[0].Next.Count - 1));
            Change(() =>
            {
                foreach (var (target, next) in edits) ScriptEvents.Store(target.Script, target.Field, next);
            });
        }
        void Append(string target = "")
        {
            if (!add) return;
            foldedEvents.Remove(id);
            Edit(list => { var row = ScriptEvents.Empty(); row["target"] = target; list.Add(row); }, count);
        }
        void Remove(int index) => Edit(list => list.RemoveAt(index), index);
        void Move(int from, int to)
        {
            if (from == to || from < 0 || to < 0 || from >= count || to >= count) return;
            Edit(list => { var row = list[from]; list.RemoveAt(from); list.Insert(to, row); }, to);
        }
        void Drop(Rectangle rect, Action<string> set)
        {
            if (!ui.Enabled || !s.Bounds.IntersectsWith(rect)) return;
            eventDrops.Add((rect, set));
            if (hotEventDrop == rect) s.Box(rect, Chrome.Active);
        }
        bool Accepts(EventCopy copy)
        {
            if (!add || copy.ProjectId != project.S("id") || copy.SceneId != scene.S("id") ||
                copy.Rows.Count + count > ScriptEvents.Limit) return false;
            foreach (var row in copy.Rows.OfType<JsonObject>())
            {
                if (row.S("mode") == "dynamic" && !field.Parameters.SequenceEqual(copy.Signature)) return false;
                if (row.S("mode") == "GameObject" && row.S("argument") is { Length: > 0 } argument
                    && scene.Item("entities", argument) == null) return false;
                var target = scene.Item("entities", row.S("target"));
                if (row.S("target") != "" && target == null) return false;
                if (row.S("method") != "" && (target == null ||
                    !ScriptEvents.Methods(target, field, scene, scriptTypes, cachedAnalysis?.NativeMethods).Any(m => m.Matches(row))))
                    return false;
            }
            return true;
        }
        void Paste(EventCopy copy)
        {
            if (!Accepts(copy)) return;
            foldedEvents.Remove(id);
            Edit(list => { foreach (var row in copy.Rows) list.Add(row!.DeepClone()); }, count);
        }
        void Menu(int index)
        {
            var options = new List<(string, Action)>();
            if (index >= 0)
            {
                var selected = rows[index]!.AsObject();
                if (targets.Count == 1 && !field.Missing)
                    options.Add(("Copiar vínculo", () => copiedCalls = new(project.S("id"), scene.S("id"),
                        field.Parameters, new JsonArray(selected.DeepClone()))));
                if (targets.Count == 1 && scene.Item("entities", selected.S("target")) is { } dest)
                    options.Add(("Localizar destino", () => { PickEntity(dest.S("id")); RevealInHierarchy(); }));
                if (index > 0) options.Add(("Mover para cima", () => Move(index, index - 1)));
                if (index + 1 < count) options.Add(("Mover para baixo", () => Move(index, index + 1)));
                if (add) options.Add(("Duplicar vínculo", () => Edit(list => list.Insert(index + 1, list[index]!.DeepClone()), index + 1)));
                options.Add(("Remover vínculo", () => Remove(index)));
            }
            if (add) options.Add(("Adicionar vínculo", () => Append()));
            if (count > 0 && targets.Count == 1 && !field.Missing)
                options.Add(("Copiar chamadas", () => copiedCalls = new(project.S("id"), scene.S("id"),
                    field.Parameters, rows.DeepClone().AsArray())));
            if (copiedCalls is { } copy && Accepts(copy)) options.Add(("Colar no fim", () => Paste(copy)));
            if (count > 0 && !mixedSize)
            {
                if (targets.Any(t => t.Rows.Any(r => r.S("state") != "Off")))
                    options.Add(("Desligar todas", () => Edit(list =>
                    {
                        foreach (var row in list.OfType<JsonObject>()) row["state"] = "Off";
                    }, selectedIndex)));
                if (!field.Missing && targets.Any(t => t.Rows.Any(r => r.S("state") == "Off")))
                    options.Add(("Ativar desligadas na partida", () => Edit(list =>
                    {
                        foreach (var row in list.OfType<JsonObject>().Where(r => r.S("state") == "Off")) row["state"] = "RuntimeOnly";
                    }, selectedIndex)));
                options.Add(("Limpar evento", () => Edit(list => list.Clear(), -1)));
            }
            if (test != null && verifyCallsMenu != null) verifyCallsMenu(options);
            else MenuAt(options);
        }
        if (field.Header.Length != 0) ui.Heading(field.Header);
        ui.Y += 5;
        var head = new Rectangle(x, ui.Y, width, 23);
        s.Fill(head, s.Hot(head) ? Chrome.Button : Chrome.Head, 2);
        s.Box(head, Chrome.Line);
        s.Icon(open ? "drop" : "right", x + 2, ui.Y + 4, 15);
        string title = field.Missing ? "Ausente · " + field.Name : field.Title;
        s.Label(title, new(x + 18, ui.Y, width - 68, 22), field.Missing ? Chrome.Error : Chrome.Light, 12.5f, true);
        s.Label(mixedSize ? "—" : count.ToString(), new(ui.End - 55, ui.Y, 30, 22), Chrome.Quiet, 12, align: 2);
        s.Area(head, field.Tip.Length == 0 ? title : title + "  ·  " + field.Tip, () =>
        {
            if (!foldedEvents.Remove(id)) foldedEvents.Add(id);
            details.Invalidate();
        }, context: ui.Enabled ? () => Menu(-1) : null);
        s.IconButton("more", new(ui.End - 22, ui.Y + 1, 20, 21), "Opções de " + field.Name, ui.Enabled ? () => Menu(-1) : null);
        if (add) Drop(head, Append);
        ui.Y += 23;
        if (!open) return;

        if (mixedSize)
        {
            var notice = new Rectangle(x, ui.Y, width, 27);
            s.Fill(notice, Chrome.Row);
            s.Label("Listas com tamanhos diferentes", notice, Chrome.Quiet, 12, align: 1);
            s.Area(notice, "Selecione um objeto para ajustar o número de vínculos.", null);
            ui.Y += notice.Height;
        }
        else if (count == 0)
        {
            var empty = new Rectangle(x, ui.Y, width, 31);
            s.Fill(empty, Chrome.Row);
            s.Box(empty, Chrome.Line);
            s.Label("Arraste um objeto ou use +", empty, Chrome.Quiet, 12, align: 1);
            s.Area(empty, "Solte aqui um objeto da Hierarquia", add ? () => Append() : null);
            if (add) Drop(empty, Append);
            ui.Y += empty.Height;
        }

        bool narrow = width < 268;
        int firstY = ui.Y, height = narrow ? 78 : 54;
        for (int n = 0; n < count; n++)
        {
            int index = n, top = ui.Y;
            ui.Y += height;
            if (ui.Y <= 0 || top >= s.H) continue;
            var call = rows[index]!.AsObject();
            bool Mixed(string key) => targets.Skip(1).Any(t => !JsonNode.DeepEquals(call[key], t.Rows[index]![key]));
            bool mixedState = Mixed("state"), mixedTarget = Mixed("target");
            bool mixedFunction = mixedTarget || Mixed("method") || Mixed("component") || Mixed("mode");
            string state = call.S("state"), targetId = call.S("target"), method = call.S("method");
            var target = mixedTarget ? null : scene.Item("entities", targetId);
            ScriptEvents.Method[] methods = target == null || field.Missing ? [] :
                ScriptEvents.Methods(target, field, scene, scriptTypes, cachedAnalysis?.NativeMethods).ToArray();
            var current = methods.FirstOrDefault(m => m.Matches(call));
            bool missing = !mixedFunction && ((targetId != "" && target == null) || (method != "" && current == null));
            var panel = new Rectangle(x, top, width, height);
            s.Fill(panel, selectedIndex == index ? Chrome.Selected : Chrome.Row);
            s.Box(panel, Chrome.Line);
            if (selectedIndex == index || missing)
                s.Fill(new(x + 1, top + 1, 2, height - 2), missing ? Chrome.Error : Chrome.Highlight);
            if (movingListener == (id, index)) s.Fill(new(x + 1, top, width - 2, 2), Chrome.Active);
            void Update(Action<JsonObject> action) => Edit(list => action(list[index]!.AsObject()), index);
            void FocusRow() => Select(index);
            void Options() { FocusRow(); Menu(index); }
            s.Area(panel, "Vínculo " + (index + 1), FocusRow, context: ui.Enabled ? Options : null);
            var grip = new Rectangle(x + 2, top + 1, 14, height - 2);
            for (int k = -1; k <= 1; k++) s.Rule(x + 5, top + height / 2 + k * 3, 7, Chrome.Dim);
            s.Area(grip, "Arraste para reordenar o vínculo " + (index + 1), FocusRow, context: ui.Enabled ? Options : null,
                slide: ui.Enabled ? (_, endAt, end) =>
                {
                    int to = Math.Clamp((endAt.Y - firstY) / height, 0, count - 1);
                    movingListener = end ? null : (id, to);
                    if (end) Move(index, to);
                    details.Invalidate();
                } : null, cursor: Cursors.SizeNS);
            int leftX = x + 16, leftW = Math.Min(149, (int)((width - 24) * .46)), rightX = leftX + leftW + 5;
            int rightW = ui.End - rightX - 5;
            var stateCell = new Rectangle(leftX, top + 5, leftW, 20);
            var targetCell = new Rectangle(leftX, top + 29, leftW, 20);
            var functionCell = new Rectangle(rightX, top + 5, rightW, 20);
            var valueCell = new Rectangle(rightX, top + 29, rightW, 20);
            if (narrow)
            {
                targetCell = new(rightX, top + 5, rightW, 20);
                functionCell = new(leftX, top + 29, ui.End - leftX - 5, 20);
                valueCell = new(leftX, top + 53, ui.End - leftX - 5, 20);
            }
            ui.Cell(stateCell, mixedState ? "—" : EventStateName(call), "Estado do vínculo " + (index + 1), () =>
            {
                FocusRow();
                MenuAt(EventStates.Select(pair => ((!mixedState && pair.State == state ? "✓   " : "      ") + pair.Label,
                    (Action)(() => Update(row => row["state"] = pair.State)))));
            }, true, Options, 11.5f);
            void Pick(string next)
            {
                if (next == targetId && !mixedTarget) return;
                Update(row =>
                {
                    if (next == row.S("target")) return;
                    var prior = scene.Item("entities", row.S("target"));
                    var selectedMethod = prior == null ? null : ScriptEvents.Methods(prior, field, scene, scriptTypes,
                        cachedAnalysis?.NativeMethods).FirstOrDefault(m => m.Matches(row));
                    row["target"] = next;
                    // Mantém o método ao trocar por um alvo compatível; duas
                    // instâncias iguais exigem uma escolha explícita.
                    var replacement = scene.Item("entities", next);
                    var matches = replacement == null || selectedMethod == null ? [] :
                        ScriptEvents.Methods(replacement, field, scene, scriptTypes, cachedAnalysis?.NativeMethods)
                        .Where(m => m.Name == selectedMethod.Name && m.Mode == selectedMethod.Mode && m.Group == selectedMethod.Group).ToArray();
                    if (matches.Length == 1) row["component"] = matches[0].Component;
                    else ScriptEvents.Assign(row, null);
                });
            }
            string objectLabel = mixedTarget ? "Vários" : target.S("name", targetId == "" ? "Nenhum" : "Ausente");
            ui.Reference(targetCell, objectLabel, target == null ? "cube" : ObjectSymbol(target),
                "Objeto de destino " + (index + 1) + "  ·  " + objectLabel,
                () => { FocusRow(); ObjectReference(mixedTarget ? "mixed" : targetId, Pick); }, Options, compact: true);
            Drop(targetCell, Pick);
            if (!mixedTarget && target == null && targetId != "") s.Box(targetCell, Chrome.Error);
            string label = mixedFunction ? "—" : current == null ? method == "" ? "Sem função" : "Ausente · " + method :
                current.Group + "." + current.Label;
            ui.Cell(functionCell, label, "Função " + (index + 1) + "  ·  " + label,
                target == null || field.Missing ? null : () =>
                {
                    FocusRow();
                    ShowEventMenu(functionCell, field, call, methods, option => Update(row => ScriptEvents.Assign(row, option)));
                }, true, Options, 12);
            if (!mixedFunction && current == null && method != "") s.Box(functionCell, Chrome.Error);
            if (mixedFunction || current == null || current.Mode is "dynamic" or "void")
            {
                string hint = mixedFunction ? "Valores diferentes" : missing ? "Verifique o vínculo" : target == null ? "Escolha um objeto" :
                    current == null ? "Escolha a função" : current.Dynamic ? "Dinâmico · " + string.Join(", ", field.Parameters) : "Sem parâmetros";
                s.Label(hint, valueCell, missing ? Chrome.Error : Chrome.Quiet, 11.5f);
                s.Area(valueCell, hint, FocusRow, context: ui.Enabled ? Options : null);
            }
            else EventArgument(ui, valueCell, call, index, value => Update(row => row["argument"] = value.DeepClone()), Drop, Options, Mixed("argument"));
            if (!mixedState && state == "Off") s.Rule(stateCell.X + 4, stateCell.Top + 10, Math.Min(52, stateCell.Width - 21), Chrome.Dim);
        }
        int y = ui.Y;
        s.Fill(new(x, y, width, 24), Chrome.Head);
        s.Box(new(x, y, width, 24), Chrome.Line);
        string text = count == 0 ? "Lista vazia" : selectedIndex < 0 ? $"{count} vínculos" : $"Vínculo {selectedIndex + 1} de {count}";
        s.Label(text, new(x + 7, y, width - 112, 23), Chrome.Quiet, 11.5f);
        bool selected = ui.Enabled && selectedIndex >= 0;
        s.Button("↑", new(ui.End - 97, y + 2, 22, 20), "Subir vínculo", selected && selectedIndex > 0 ? () => Move(selectedIndex, selectedIndex - 1) : null);
        s.Button("↓", new(ui.End - 74, y + 2, 22, 20), "Descer vínculo", selected && selectedIndex < count - 1 ? () => Move(selectedIndex, selectedIndex + 1) : null);
        s.Button("+", new(ui.End - 48, y + 2, 22, 20), "Adicionar vínculo a " + field.Name, add ? () => Append() : null);
        s.Button("−", new(ui.End - 25, y + 2, 22, 20), "Remover vínculo de " + field.Name, selected ? () => Remove(selectedIndex) : null);
        ui.Y += 26;
    }

    void EventArgument(Rows ui, Rectangle cell, JsonObject call, int index, Action<JsonNode> write,
        Action<Rectangle, Action<string>> drop, Action menu, bool mixed)
    {
        string name = "Argumento " + (index + 1) + "  ·  " + call.S("mode");
        var value = call["argument"];
        switch (call.S("mode"))
        {
            case "int":
            case "float":
                // Preserve valores menores que 10^-6 e todos os dígitos de um Int32.
                string number = mixed ? "—" : value?.ToJsonString() ?? "0";
                ui.Cell(cell, number, name, () => EditInline(cell, name, number, text =>
                {
                    if (call.S("mode") == "int")
                    {
                        if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i)) write(i);
                        else Log("Informe um inteiro de 32 bits.", true);
                    }
                    else if (TryValue(text, out double n) && float.IsFinite((float)n)) write((float)n);
                    else Log("Informe um número finito de precisão simples.", true);
                }, true));
                break;
            case "string":
                ui.TextAt(cell, name, mixed ? "—" : value?.ToString() ?? "", text =>
                {
                    if (text.Length <= 2048) write(text);
                    else Log("O argumento aceita até 2.048 caracteres.", true);
                });
                break;
            case "bool":
                bool flag = call.B("argument");
                ui.ToggleAt(cell, flag, name, () => write(mixed || !flag), mixed);
                ui.Surface.Label(mixed ? "—" : flag ? "Verdadeiro" : "Falso", new(cell.X + 20, cell.Y, cell.Width - 20, cell.Height), Chrome.Quiet, 11.5f);
                break;
            case "GameObject":
                string key = call.S("argument");
                var obj = scene.Item("entities", key);
                ui.Reference(cell, mixed ? "Vários" : obj.S("name", key == "" ? "Nenhum" : "Ausente"), obj == null ? "cube" : ObjectSymbol(obj),
                    name, () => ObjectReference(mixed ? "mixed" : key, id => write(id)), menu, compact: true);
                drop(cell, id => write(id));
                if (!mixed && obj == null && key != "") ui.Surface.Box(cell, Chrome.Error);
                break;
        }
    }
}
