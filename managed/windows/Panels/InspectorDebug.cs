// SPDX-License-Identifier: MIT
using System.Runtime.InteropServices;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    const int DebugRowHeight = 23, DebugTitleHeight = 29;
    bool inspectorDebug, settingDebugFilter;
    bool CanToggleInspectorDebug => !player && !covers && !busy && viewportDrag == DragKind.None;
    InspectorDebugTree debugTree = new();
    (string Project, string Scene, string Kind, string Id) debugSubject, normalSubject;
    int debugIndex = -1, normalOffset;
    string debugTitle = "", debugIcon = "", normalFilterText = "";
    string NormalInspectorFilter
    {
        get => inspectorDebug ? normalFilterText : inspectorFilter.Text;
        set { if (inspectorDebug) normalFilterText = value; else inspectorFilter.Text = value; }
    }

    void ToggleInspectorDebug()
    {
        if (!CanToggleInspectorDebug) return;
        if (activeField?.Focused == true) details.Focus();
        RestoreDock(right);
        if (immersive || !showInspector || !right.Visible)
        {
            immersive = false; showInspector = true;
            if (space.Width < 1270 && lesson >= 0) showLessons = false;
            LayoutEditor();
        }
        if (inspectorDebug) ClearDebugQuery();
        inspectorDebug = !inspectorDebug;
        string hint = inspectorDebug ? "Filtrar nome ou caminho" : "Filtrar componentes";
        inspectorFilter.AccessibleName = inspectorFilter.PlaceholderText = hint;
        inspectorFilter.AccessibleDescription = "";
        inspectorFilter.MaxLength = inspectorDebug ? 1024 : 256;
        Tips.SetToolTip(inspectorFilter, inspectorDebug
            ? "Pesquise por chave ou caminho. Enter revela o campo na árvore e Esc limpa a busca."
            : "Busque por componente, nome da API ou script. ↑ e ↓ navegam, Enter abre e Esc limpa.");
        if (inspectorDebug)
        {
            normalFilterText = inspectorFilter.Text;
            normalOffset = details.Offset;
            ClearDebugQuery();
            details.Offset = 0;
            Inspect();
            normalSubject = debugSubject;
        }
        else
        {
            // A busca pode ter sido apagada ao trocar de cena enquanto a mesma caixa
            // mostrava outra consulta. Nesse caso, TextChanged não é disparado.
            ResetInspectorMatches();
            if (normalFilterText == "") inspectorQuery = "";
            inspectorFilter.Text = normalFilterText;
            details.Offset = normalSubject == debugSubject ? normalOffset : 0;
            debugSubject = default; debugTree = new(); debugIndex = -1;
            Inspect();
        }
        details.Focus();
    }

    void ClearDebugQuery()
    {
        settingDebugFilter = true;
        try { inspectorFilter.Clear(); }
        finally { settingDebugFilter = false; }
    }

    void RefreshInspectorDebug()
    {
        var world = game?.Scene ?? scene;
        var material = CurrentMaterial;
        var obj = material == null ? InspectedObject : null;
        var target = material ?? obj ?? world;
        string kind = material != null ? "material" : obj != null ? "object" : "scene";
        var scope = (Project: project.S("id"), Scene: world.S("id"), Kind: kind, Id: target.S("id"));
        if (debugSubject != scope)
        {
            if (debugSubject != default && (debugSubject.Project != scope.Project || debugSubject.Scene != scope.Scene))
            {
                ClearDebugQuery();
                normalFilterText = "";
            }
            debugSubject = scope;
            debugTree = new(); debugIndex = -1; details.Offset = 0;
            if (obj != null)
            {
                debugTree.Toggle("$.position");
                debugTree.Toggle("$.mesh");
            }
        }
        string type = material != null ? "Material" : obj == null ? "Cena" :
            !inspectLocked && selection.Count > 1 ? "Objeto principal" : "Objeto";
        debugTitle = type + "   ·   " + target.S("name", target.S("id"));
        debugIcon = obj != null ? ObjectSymbol(obj) : kind;
        debugTree.Build(target, inspectorFilter.Text);
        if (debugIndex >= debugTree.Rows.Count) debugIndex = -1;
        inspectorFilter.AccessibleDescription = debugTree.Partial ? "Resultados parciais" : $"{debugTree.Rows.Count} linhas";
    }

    int ArrangeDebugFilter()
    {
        inspectorFilter.Visible = true;
        int inset = inspectorFilter.TextLength == 0 ? 38 : 104;
        inspectorFilter.SetBounds(28, 58, Math.Max(16, right.Width - inset), 16);
        return 80;
    }

    void DebugQueryChanged()
    {
        if (settingDebugFilter) return;
        debugIndex = -1; details.Offset = 0;
        RefreshInspectorDebug(); ArrangeDebugFilter();
        right.Invalidate(); details.Invalidate();
    }

    void SetDebugSections(bool open)
    {
        debugTree.SetAll(open);
        ClearDebugQuery(); DebugQueryChanged();
    }

    void SelectDebugRow(int index)
    {
        if (debugTree.Rows.Count == 0) return;
        debugIndex = Math.Clamp(index, 0, debugTree.Rows.Count - 1);
        int top = DebugContentTop + debugIndex * DebugRowHeight;
        if (top < details.Offset) details.Offset = top;
        else if (top + DebugRowHeight > details.Offset + DebugViewportHeight)
            details.Offset = Math.Max(0, top + DebugRowHeight - DebugViewportHeight);
        details.Invalidate();
    }

    void DebugPage(InspectorDebugTree.Field field, int direction)
    {
        int next = field.PageStart + direction * InspectorDebugTree.Page;
        if (next < 0 || next >= field.Count) return;
        debugTree.SetPage(field.Path, next);
        debugIndex = debugTree.Rows.IndexOf(field);
        RefreshInspectorDebug(); details.Invalidate();
    }

    void OpenDebugRow(InspectorDebugTree.Field field)
    {
        if (field.Pager) { DebugPage(field, 1); return; }
        if (debugTree.Query != "")
        {
            debugTree.Reveal(field);
            inspectorFilter.Clear();
            int row = debugTree.Rows.FindIndex(f => !f.Pager && f.Path == field.Path);
            if (row >= 0) SelectDebugRow(row);
            else Log("Recolha outros campos para revelar o caminho completo.");
            details.Focus();
            return;
        }
        SelectDebugRow(debugTree.Rows.IndexOf(field));
        if (field.Container && field.Count > 0)
        {
            debugTree.Toggle(field.Path);
            RefreshInspectorDebug(); details.Invalidate();
        }
    }

    void CopyDebugField(InspectorDebugTree.Field field, bool path)
    {
        string? text = InspectorDebugTree.CopyText(field, path);
        if (text == null) { Log("Valor grande demais para copiar. Escolha um campo interno ou copie o caminho.", true); return; }
        try
        {
            Clipboard.SetText(text);
            Log((path ? "Caminho copiado   ·   " : "Valor JSON copiado   ·   ") + field.Path);
        }
        catch (ExternalException) { Log("A área de transferência está ocupada. Tente novamente.", true); }
    }

    void DebugFieldMenu(InspectorDebugTree.Field field) => MenuAt([
        ("Copiar caminho", () => CopyDebugField(field, true)),
        ("Copiar valor JSON", () => CopyDebugField(field, false))]);

    void MarkDebugNavigationKey(object? sender, PreviewKeyDownEventArgs e)
    {
        if (inspectorDebug && e.KeyCode is Keys.Up or Keys.Down or Keys.Left or Keys.Right or Keys.Enter
            or Keys.PageUp or Keys.PageDown or Keys.Home or Keys.End) e.IsInputKey = true;
    }

    bool InspectorDebugKey(Keys key)
    {
        if (key == (Keys.Control | Keys.F)) { FocusInspectorFilter(); return true; }
        if (key == Keys.Escape)
        {
            if (inspectorFilter.TextLength > 0) inspectorFilter.Clear();
            else if (inspectorFilter.Focused) details.Focus();
            else return false;
            return true;
        }
        if (inspectorFilter.Focused && key is not (Keys.Up or Keys.Down or Keys.Enter or Keys.PageUp or Keys.PageDown))
            return false;
        int page = Math.Max(1, details.Height / DebugRowHeight - 1);
        int last = debugTree.Rows.Count - 1;
        var row = debugIndex < 0 ? null : debugTree.Rows.ElementAtOrDefault(debugIndex);
        switch (key)
        {
            case Keys.Up: SelectDebugRow(debugIndex < 0 ? last : debugIndex - 1); break;
            case Keys.Down: SelectDebugRow(debugIndex + 1); break;
            case Keys.PageUp: SelectDebugRow(debugIndex - page); break;
            case Keys.PageDown: SelectDebugRow(debugIndex + page); break;
            case Keys.Home: SelectDebugRow(0); break;
            case Keys.End: SelectDebugRow(last); break;
            case Keys.Enter:
                if ((row ?? debugTree.Rows.FirstOrDefault()) is { } chosen) OpenDebugRow(chosen);
                break;
            case Keys.Left or Keys.Right when row != null:
                if (row.Pager) DebugPage(row, key == Keys.Left ? -1 : 1);
                else if (row.Container && (key == Keys.Right) != debugTree.Open(row.Path)) OpenDebugRow(row);
                break;
            case Keys.Control | Keys.C:
            case Keys.Control | Keys.Shift | Keys.C:
                if (row != null && !row.Pager) CopyDebugField(row, key.HasFlag(Keys.Shift));
                break;
            case Keys.Delete or Keys.F2 or (Keys.Control | Keys.D) or (Keys.Control | Keys.V) or
                 (Keys.Control | Keys.Shift | Keys.V): break;
            default: return false;
        }
        return true;
    }
}
