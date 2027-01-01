// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    // A maximização é transitória. Não altera proporções, separadores nem o
    // arquivo de layout. F11 continua reservado à vista sem a interface.
    DockSurface? maximizedDock;
    void BindDockFocus()
    {
        foreach (var dock in new[] { left, right, bottom, tutorials, tools })
            dock.TabDoubleClick = () => ToggleDock(dock);
    }
    void ToggleCurrentDock()
    {
        if (immersive) { immersive = false; LayoutEditor(); return; }
        if (maximizedDock != null) { ToggleDock(maximizedDock); return; }
        var docks = new[] { left, right, bottom, tutorials, tools };
        var point = space.PointToClient(Cursor.Position);
        var dock = !Automated ? docks.FirstOrDefault(d => d.Visible && d.Bounds.Contains(point)) : null;
        if (dock == null && !Automated && host.Bounds.Contains(point)) dock = tools;
        if (dock == null && !Automated && secondHost.Visible && (secondHost.Bounds.Contains(point) || secondTabs.Bounds.Contains(point)))
        {
            ViewTab(!previewGame); dock = tools;
        }
        ToggleDock(dock ?? docks.FirstOrDefault(d => d.ContainsFocus) ?? tools);
    }
    void ToggleDock(DockSurface panel)
    {
        if (!CanEdit || viewportDrag != DragKind.None) return;
        if (activeField?.Focused == true) view.Focus();
        CancelFlight();
        maximizedDock = maximizedDock == panel ? null : panel;
        LayoutEditor();
        if (panel == tools) view.Focus();
        else if (panel == right) details.Focus();
        else panel.Focus();
        space.Invalidate(true);
    }
    void RestoreDock(DockSurface? keep = null)
    {
        if (keep == right && !right.Visible && showInspector && space.Width < 1270)
        {
            RevealInspector();
            return;
        }
        if (maximizedDock == null || maximizedDock == keep) return;
        maximizedDock = null;
        LayoutEditor();
        space.Invalidate(true);
    }
    void LayoutFocusedDock(DockSurface focused, Rectangle region, int footer)
    {
        bool viewport = focused == tools;
        foreach (Control c in space.Controls)
        {
            if (c == cameraWindow) continue;
            c.Visible = c == focused || c == top || c == status || viewport && c == host;
        }
        top.SetBounds(0, 0, region.Width, region.Top);
        status.SetBounds(0, region.Bottom, region.Width, footer);
        if (viewport) { LayoutViews(region); Fit(); }
        else
        {
            focused.Bounds = region;
            if (focused == bottom) ArrangeBrowser();
            if (focused == right) ArrangeInspector();
            if (focused == left) search.SetBounds(46, 29, Math.Max(34, region.Width - 78), 16);
        }
        top.Invalidate(); focused.Invalidate(); needsFrame = true;
    }
}
