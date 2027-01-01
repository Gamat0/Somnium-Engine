// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    readonly TextBox inspectorFilter = SearchBox("Filtrar componentes");
    readonly List<(string Key, int Top)> inspectorMatches = [];
    (string Project, string Scene, string Object) inspectorScope = ("", "", "");
    string inspectorQuery = "", inspectorCount = "", inspectorCursor = "";
    int inspectorSavedOffset;

    void BuildInspectorFilter()
    {
        inspectorFilter.Visible = false;
        inspectorFilter.MaxLength = 256;
        right.Controls.Add(inspectorFilter);
        details.PreviewKeyDown += MarkDebugNavigationKey;
        Tips.SetToolTip(inspectorFilter, "Busque por componente, nome da API ou script. ↑ e ↓ navegam, Enter abre e Esc limpa.");
        inspectorFilter.PreviewKeyDown += (_, e) =>
        {
            if (e.KeyCode is Keys.Up or Keys.Down or Keys.Enter or Keys.Escape) e.IsInputKey = true;
        };
        inspectorFilter.GotFocus += (_, _) => { right.Invalidate(); details.Invalidate(); };
        inspectorFilter.LostFocus += (_, _) => { right.Invalidate(); details.Invalidate(); };
        inspectorFilter.TextChanged += (_, _) =>
        {
            if (inspectorDebug) { DebugQueryChanged(); return; }
            bool filtering = inspectorQuery != "";
            inspectorQuery = inspectorFilter.Text.Replace("UnityEngine.", "", StringComparison.OrdinalIgnoreCase).Trim();
            if (!filtering && inspectorQuery != "") inspectorSavedOffset = details.Offset;
            if (inspectorQuery != "") details.Offset = 0;
            else if (filtering) details.Offset = inspectorSavedOffset;
            ResetInspectorMatches();
            PositionInspectorFilter();
            right.Invalidate(); details.Invalidate();
        };
    }

    void ResetInspectorMatches()
    {
        inspectorMatches.Clear();
        inspectorCursor = inspectorCount = "";
        inspectorFilter.AccessibleDescription = "";
    }

    // O campo fica no cabeçalho fixo, fora do conteúdo rolável e da prévia de materiais.
    int ArrangeInspectorFilter()
    {
        if (inspectorDebug) return ArrangeDebugFilter();
        var target = CurrentMaterial == null ? InspectedObject : null;
        var scope = (Project: project.S("id"), Scene: scene.S("id"), Object: target.S("id"));
        if (scope != inspectorScope)
        {
            inspectorSavedOffset = 0;
            ResetInspectorMatches();
            if (target == null || scope.Project != inspectorScope.Project || scope.Scene != inspectorScope.Scene)
                inspectorFilter.Clear();
            else if (inspectorQuery != "") details.Offset = 0;
            inspectorScope = scope;
        }
        inspectorFilter.Visible = target != null;
        if (target == null) return 24;
        PositionInspectorFilter();
        return 52;
    }

    void PositionInspectorFilter()
    {
        int inset = inspectorFilter.TextLength == 0 ? 10 : inspectorQuery == "" ? 30 : 88;
        inspectorFilter.SetBounds(28, 30, Math.Max(16, right.Width - 28 - inset), 16);
    }

    void FocusInspectorFilter()
    {
        inspectorFilter.Focus();
        inspectorFilter.SelectAll();
    }

    void PaintInspectorFilter(Sheet s)
    {
        if (!inspectorFilter.Visible) return;
        bool active = inspectorQuery != "";
        var box = new Rectangle(5, 27, s.W - 10, 22);
        s.Fill(new(0, 24, s.W, 27), Chrome.Head);
        s.Rule(0, 51, s.W);
        s.Fill(box, inspectorFilter.Focused ? Chrome.Active : active ? Chrome.Highlight : s.Hot(box) ? Chrome.Focus : Chrome.Border, 4);
        s.Fill(Rectangle.Inflate(box, -1, -1), Chrome.Field, 3);
        s.IconButton("search", new(6, 28, 20, 20), "Filtrar componentes   Ctrl + F", FocusInspectorFilter,
            color: active || inspectorFilter.Focused ? Chrome.Active : Chrome.Quiet);
        if (active)
        {
            var count = new Rectangle(s.W - 84, 28, 54, 20);
            s.Label(inspectorCount, count, inspectorMatches.Count == 0 ? Chrome.Error : Chrome.Active, 12, true, 2);
            s.Area(count, "Seções encontradas / total do objeto", FocusInspectorFilter);
        }
        if (inspectorFilter.TextLength > 0)
            s.IconButton("close", new(s.W - 26, 28, 20, 20), "Limpar filtro de componentes", () =>
            {
                inspectorFilter.Clear();
                inspectorFilter.Focus();
            });
    }

    bool MatchesInspectorSection(JsonObject obj, string key, string label)
    {
        if (key.StartsWith("component-", StringComparison.Ordinal))
        {
            if (obj.Item("components", key["component-".Length..]) is { } component &&
                scriptTypes.TryGetValue(component.S("script"), out var info))
            {
                foreach (var field in ScriptEvents.Fields(component, info))
                {
                    if (SearchMatch($"{label} evento UnityEvent {field.Name} {field.Title} {field.Header}", inspectorQuery)) return true;
                    foreach (var call in ScriptEvents.List(component, field).OfType<JsonObject>())
                        if (SearchMatch($"{label} {field.Name} {call.S("method")} {scene.Item("entities", call.S("target")).S("name")}", inspectorQuery)) return true;
                }
            }
            key = "components";
        }
        bool flat = (game?.Scene ?? scene).S("mode") == "2D";
        string group = key == "transform" ? "" : ComponentGroup(key, flat);
        string variant = key switch
        {
            "transform" => "posição rotação escala position rotation scale",
            "collider" when obj[key]?["triangleMesh"] != null => "malha estática MeshCollider triângulos",
            "collider" => obj[key].S("shape") switch
            {
                "capsule" => "cápsula",
                "sphere" => flat ? "círculo" : "esfera",
                _ => "caixa"
            },
            "rigidbody" => obj["collider"].S("type") + " " + OptionName(obj["collider"].S("type")),
            "mesh" => TitleOf(obj[key].S("shape")),
            "light" => obj[key].S("type") switch
            {
                "sun" => "direcional directional sun",
                "spot" => "refletor spot",
                "ambient" => "ambiente ambient",
                _ => "pontual point"
            },
            "ui" => obj[key].S("type") + " " + TitleOf(obj[key].S("type")),
            _ => ""
        };
        return SearchMatch($"{label} {key} {group} {ComponentKeywords(key)} {variant}", inspectorQuery);
    }

    void FinishInspectorFilter(Sheet s, Rows ui)
    {
        string count = $"{inspectorMatches.Count} / {ui.TotalSections}";
        if (inspectorCount != count)
        {
            inspectorCount = count;
            inspectorFilter.AccessibleDescription = $"{inspectorMatches.Count} de {ui.TotalSections} seções";
            right.Invalidate();
        }
        if (inspectorMatches.Count == 0)
        {
            ui.Y += 5;
            ui.Notice("Nenhum componente encontrado", false);
            s.Button("Limpar filtro", new(ui.Indent, ui.Y + 1, ui.End - ui.Indent, 21),
                "Limpar filtro", inspectorFilter.Clear, symbol: "close");
            ui.Y += 27;
        }
    }

    bool InspectorFilterKey(Keys key)
    {
        if (!right.ContainsFocus || !inspectorFilter.Visible) return false;
        if (inspectorDebug) return InspectorDebugKey(key);
        if (key == (Keys.Control | Keys.F)) { FocusInspectorFilter(); return true; }
        if (key == Keys.Escape && activeField?.Focused != true)
        {
            if (inspectorFilter.TextLength != 0) inspectorFilter.Clear();
            else if (inspectorFilter.Focused) details.Focus();
            else return false;
            return true;
        }
        if (!inspectorFilter.Focused || key is not (Keys.Up or Keys.Down or Keys.Enter)) return false;
        details.Update();
        int count = inspectorMatches.Count;
        if (count == 0)
        {
            if (key == Keys.Enter && inspectorQuery == "") details.Focus();
            return true;
        }
        int index = inspectorMatches.FindIndex(m => m.Key == inspectorCursor);
        index = key switch
        {
            Keys.Up => index <= 0 ? count - 1 : index - 1,
            Keys.Down => (index + 1) % count,
            _ => Math.Max(0, index)
        };
        var item = inspectorMatches[index];
        inspectorCursor = item.Key;
        if (key == Keys.Enter) { expanded.Add(item.Key); details.Focus(); }
        if (item.Top < details.Offset || item.Top + (key == Keys.Enter ? 90 : 23) > details.Offset + details.Height)
            details.Offset = item.Top;
        details.Invalidate();
        return true;
    }
}
