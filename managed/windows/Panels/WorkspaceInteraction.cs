// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    bool projectTabOpen = true, consoleTabOpen = true;
    string dropHint = "";
    bool dropAllowed;

    void PaintWorkspaceTabs(Sheet s)
    {
        int x = 0;
        if (tab == 1) projectTabOpen = true;
        if (tab == 2) consoleTabOpen = true;
        if (projectTabOpen)
        {
            s.Tab(x, 85, "Projeto", "folder", tab == 1, bottom.ContainsFocus, () => ShowTab(1), "Biblioteca do projeto");
            x += 85;
        }
        if (consoleTabOpen)
        {
            s.Tab(x, 90, "Console", "console", tab == 2, bottom.ContainsFocus, () => ShowTab(2), "Mensagens, avisos e diagnósticos");
            x += 90;
        }
        if (profilerVisible) { s.Tab(x, 92, "Profiler", "history", tab == 3, bottom.ContainsFocus, ShowProfiler); x += 92; }
        if (commandsVisible) { s.Tab(x, 92, "Quadro", "layer", tab == 4, bottom.ContainsFocus, FrameDebugger); x += 92; }
        int at = s.W - (tab == 1 ? 66 : 44);
        if (x <= at) s.IconButton("close", new(at, 1, 20, 22), "Fechar aba ativa", CloseWorkspaceTab);
    }
    void CloseWorkspaceTab()
    {
        if (tab == 1) projectTabOpen = false;
        if (tab == 2) consoleTabOpen = false;
        if (tab == 3) profilerVisible = false;
        if (tab == 4) { LeaveDebugger(); commandsVisible = false; }
        if (projectTabOpen) ShowTab(1);
        else if (consoleTabOpen) ShowTab(2);
        else if (profilerVisible) ShowProfiler();
        else if (commandsVisible) FrameDebugger();
        else
        {
            projectTabOpen = true;
            ShowTab(1);
            TogglePane("project");
        }
        bottom.Invalidate();
    }
    bool DropScriptOnInspector(ProjectEntry item, Point end, bool complete)
    {
        var local = right.PointToClient(bottom.PointToScreen(end));
        bool over = right.Visible && right.ClientRectangle.Contains(local);
        var target = over && CanEdit && !inspectorDebug && CurrentMaterial == null ? InspectedObject : null;
        var targets = target == null ? Array.Empty<JsonObject>() : InspectedGroup(target).ToArray();
        string reason = target == null ? "Selecione um objeto no Inspetor" : "";
        if (target != null)
        {
            try
            {
                foreach (var obj in targets) PlanAttachment(obj, item.Id);
            }
            catch (InvalidDataException ex) { reason = ex.Message; }
        }
        dropAllowed = reason == "";
        string label = targets.Length == 1 ? targets[0].S("name") : targets.Length + " objetos";
        string next = !over || complete ? "" : dropAllowed ? "Anexar " + item.Label + " a " + label : reason;
        if (dropHint != next) { dropHint = next; details.Invalidate(); }
        if (!over) return false;
        bottom.Cursor = complete ? Cursors.Default : dropAllowed ? Cursors.Hand : Cursors.No;
        if (complete)
        {
            if (!dropAllowed) LogWarning(reason, "Inspetor");
            else AttachToObjects(item.Data, targets);
        }
        return true;
    }
    void PaintScriptDrop(Sheet s)
    {
        if (dropHint == "") return;
        var color = dropAllowed ? Chrome.Active : Chrome.Quiet;
        s.Box(Rectangle.Inflate(s.Bounds, -2, -2), color);
        s.Fill(new(3, 3, s.W - 6, 28), Chrome.Head);
        s.Label(dropHint, new(9, 4, s.W - 18, 26), Chrome.Light, 12, true);
    }
}
