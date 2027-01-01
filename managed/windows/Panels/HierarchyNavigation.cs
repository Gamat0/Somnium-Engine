// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    // Compartilhado pelo desenho da árvore, teclado, arraste de objetos e de recursos.
    const int TreeBody = 51, TreeRow = 18, TreeFooter = 22, TreeObjectsTop = TreeBody + TreeRow;
    int TreeHeight => Math.Max(0, left.Height - TreeBody - TreeFooter);
    int TreeWidth => left.Width - (TreeExtent > TreeHeight ? 12 : 0);
    int TreeLinkedScenes => game == null && scene["additive"] is JsonArray linked ? linked.Count : 0;
    int TreeExtent => (hierarchy.Count + 1 + TreeLinkedScenes) * TreeRow;
    const int TreeIndent = 14, TreeGutter = 41;
    // Um ramo profundo conserva as guias alinhadas à grade do pai.
    int TreeIconX(int depth) => 60 + TreeIndent * Math.Min(depth, Math.Max(0, (TreeWidth - 137) / TreeIndent));
    // A primeira linha pertence à cena, mesmo no meio da rolagem.
    int TreeIndex(Point point) => point.Y < TreeObjectsTop ? -1 : (point.Y - TreeObjectsTop + left.Offset) / TreeRow;

    string? HierarchyObjectAt(Point local)
    {
        if (local.X < TreeGutter || local.X >= TreeWidth || local.Y < TreeBody || local.Y >= TreeBody + TreeHeight) return null;
        int index = TreeIndex(local);
        if (index < 0 || index >= hierarchy.Count) return null;
        var (obj, depth, _, _) = hierarchy[index];
        if (local.X < TreeIconX(depth) || (local.X >= TreeWidth - 18 && HasPrefabButton(obj))) return null;
        return obj.S("id");
    }

    void BindHierarchyControls()
    {
        void MarkInput(object? _, PreviewKeyDownEventArgs e)
        {
            if (e.KeyCode is Keys.Up or Keys.Down or Keys.PageDown or Keys.PageUp or Keys.Enter
                || (left.Focused && e.KeyCode is Keys.Left or Keys.Right or Keys.Escape or Keys.Apps or Keys.Home or Keys.End))
                e.IsInputKey = true;
        }
        void Navigate(object? source, KeyEventArgs e)
        {
            if (!CanEdit || e.Handled || shortcuts.Find(e.KeyData) != null) return;
            left.Guard(() =>
            {
                if (HierarchyKey(e.KeyData, ReferenceEquals(source, search))) e.SuppressKeyPress = true;
            });
        }
        left.PreviewKeyDown += MarkInput;
        search.PreviewKeyDown += MarkInput;
        left.KeyDown += Navigate;
        search.KeyDown += Navigate;
        search.GotFocus += (_, _) => left.Invalidate();
        search.LostFocus += (_, _) => left.Invalidate();
        left.GotFocus += (_, _) => left.Invalidate();
        left.LostFocus += (_, _) => left.Invalidate();
        search.PlaceholderText = "Buscar";
        Tips.SetToolTip(search, "Buscar na hierarquia   ·   Ctrl + F\nUse nome:, t:, tag: ou camada:. Use ↓ e Enter para navegar.");
    }

    bool HierarchyKey(Keys keys, bool typing = false)
    {
        if (!CanEdit) return false;
        var key = keys & Keys.KeyCode;
        var modifiers = keys & Keys.Modifiers;
        if (typing && (modifiers != Keys.None || key is not (Keys.Up or Keys.Down or Keys.Enter))) return false;
        int index = hierarchy.FindIndex(item => item.obj.S("id") == selected);
        if (typing)
        {
            if (hierarchy.Count == 0) return true;
            if (index < 0 || key != Keys.Enter) index = key == Keys.Up ? hierarchy.Count - 1 : 0;
            left.Focus();
            SelectRow(hierarchy[index].obj.S("id"), Keys.None);
            return true;
        }
        if (shortcuts.Find(keys) is { Id: "createChild" or "createEmpty" or "visibility" or "isolate" or "lockBranch" } mapped)
            return ExecuteShortcut(mapped);
        if (modifiers == Keys.Control && key is Keys.Home or Keys.End)
        {
            if (hierarchy.Count != 0) SelectRow(hierarchy[key == Keys.Home ? 0 : hierarchy.Count - 1].obj.S("id"), Keys.None);
            return true;
        }
        if (modifiers == Keys.Alt && key is Keys.Up or Keys.Down)
        {
            if (!inspectHierarchy) MoveSiblings(key == Keys.Up ? -1 : 1);
            return true;
        }
        if (modifiers is Keys.Shift or Keys.None && key is Keys.Up or Keys.Down or Keys.PageUp or Keys.PageDown)
        {
            if (hierarchy.Count == 0) return true;
            int rows = key is Keys.PageUp or Keys.PageDown ? Math.Max(1, TreeHeight / TreeRow - 1) : 1;
            int delta = key is Keys.Up or Keys.PageUp ? -rows : rows;
            int next = index < 0 ? delta > 0 ? 0 : hierarchy.Count - 1 : Math.Clamp(index + delta, 0, hierarchy.Count - 1);
            SelectRow(hierarchy[next].obj.S("id"), modifiers);
            ScrollToSelected();
            return true;
        }
        if (modifiers != Keys.None) return false;
        if (key == Keys.Escape)
        {
            if (currentDrop != null)
            {
                cancellingTreeDrag = true;
                try { currentDrop = null; left.Capture = false; left.Invalidate(); }
                finally { cancellingTreeDrag = false; }
            }
            else if (search.Text != "") RevealInHierarchy();
            else if (isolationSnapshot != null) ExitIsolation();
            else return false;
            return true;
        }
        if (index < 0)
        {
            if (key is not (Keys.Left or Keys.Right)) return false;
            treeExpanded = key == Keys.Right; RebuildTree(); return true;
        }
        var (entity, _, branch, _) = hierarchy[index];
        switch (key)
        {
            case Keys.Apps: TreeMenu(); return true;
            case Keys.Enter: ViewTab(false); FocusSelection(); return true;
            case Keys.Right:
                if (search.Text != "") { RevealInHierarchy(); return true; }
                if (!branch) return true;
                if (folded.Remove(selected)) RebuildTree();
                else if (index + 1 < hierarchy.Count && hierarchy[index + 1].obj.S("parent") == selected)
                    SelectRow(hierarchy[index + 1].obj.S("id"), Keys.None);
                return true;
            case Keys.Left:
                if (search.Text != "") { RevealInHierarchy(); return true; }
                if (branch && folded.Add(selected)) RebuildTree();
                else if (entity.S("parent") != "") SelectRow(entity.S("parent"), Keys.None);
                return true;
            default: return false;
        }
    }

    void ScrollToSelected()
    {
        int index = hierarchy.FindIndex(row => row.obj.S("id") == selected);
        if (index < 0 || TreeHeight <= 0) return;
        int y = (index + 1) * TreeRow;
        if (y < left.Offset + TreeRow) left.Offset = y - TreeRow;
        if (y + TreeRow > left.Offset + TreeHeight) left.Offset = Math.Max(0, y + TreeRow - TreeHeight);
        left.Invalidate();
    }

    void RevealHierarchyMembers(IEnumerable<string> found)
    {
        // Exiba os ramos de todos os membros sem tocar na visibilidade da vista Cena.
        var expanded = new HashSet<string>();
        foreach (var id in found)
        {
            if (invisibleTree.Contains(id)) showHidden = true;
            if (inactiveTree.Contains(id)) showDisabled = true;
            for (string parent = treeById.GetValueOrDefault(id).S("parent"); parent != "" && expanded.Add(parent); parent = treeById.GetValueOrDefault(parent).S("parent"))
                folded.Remove(parent);
        }
        search.Clear(); FinishSelecting();
    }

    void RevealInHierarchy()
    {
        search.Clear();
        treeExpanded = true;
        if (selected != "" && (invisibleTree.Contains(selected) || inactiveTree.Contains(selected))) showDisabled = showHidden = true;
        left.Focus(); FinishSelecting();
    }

    void ToggleTreeBranch(string id, bool descend)
    {
        bool wasFolded = folded.Contains(id);
        if (!descend)
        {
            if (!folded.Remove(id)) folded.Add(id);
        }
        else
        {
            var children = scene.Objects("entities").ToLookup(e => e.S("parent"));
            void Visit(string key)
            {
                if (!children.Contains(key)) return;
                if (wasFolded) folded.Remove(key); else folded.Add(key);
                foreach (var e in children[key]) Visit(e.S("id"));
            }
            Visit(id);
        }
        RebuildTree();
    }

    readonly Dictionary<string, JsonObject> treeById = new();
    readonly HashSet<string> invisibleTree = [], inactiveTree = [];
    HashSet<string>? isolationSnapshot;
    string isolationScene = "";
    string selectionTrail = "";
    readonly List<JsonObject> treePath = [];

    void ResolveTreeState(JsonObject[] objects, ILookup<string, JsonObject> children)
    {
        if (scene.S("id") != isolationScene) isolationSnapshot = null;
        invisibleTree.Clear(); inactiveTree.Clear(); selectionTrail = "";
        treeById.Clear();
        foreach (var e in objects) treeById[e.S("id")] = e;
        if (game == null && DefaultParent != "" && (!treeById.TryGetValue(DefaultParent, out var pinned) ||
            pinned.B("locked") || HierarchyLevel(pinned) >= 64))
            defaultParents.Remove(scene.S("id"));
        if (game == null && hiddenObjects.RemoveWhere(id => !treeById.ContainsKey(id)) != 0) hiddenDirty = true;
        void Visit(string parent, int depth)
        {
            if (depth > 64) return;
            foreach (var e in children[parent])
            {
                var key = e.S("id");
                if (hiddenObjects.Contains(key) || invisibleTree.Contains(parent)) invisibleTree.Add(key);
                if (!e.B("active", true) || inactiveTree.Contains(parent)) inactiveTree.Add(key);
                Visit(key, depth + 1);
            }
        }
        Visit("", 0);
        treePath.Clear();
        for (var obj = treeById.GetValueOrDefault(selected); obj != null && treePath.Count <= 64; obj = treeById.GetValueOrDefault(obj.S("parent")))
            treePath.Add(obj);
        selectionTrail = string.Join("  ›  ", treePath.AsEnumerable().Reverse().Select(o => o.S("name")));
    }

    void ToggleTreeVisibility(params string[] ids)
    {
        if (game != null || ids.Length == 0) return;
        if (ids.All(invisibleTree.Contains))
        {
            foreach (var key in ids)
                for (var obj = treeById.GetValueOrDefault(key); obj != null; obj = treeById.GetValueOrDefault(obj.S("parent")))
                    hiddenObjects.Remove(obj.S("id"));
        }
        else hiddenObjects.UnionWith(ids);
        hiddenDirty = true; needsFrame = true; RebuildTree();
    }

    void IsolateHierarchy()
    {
        if (game != null || isolationSnapshot != null) { if (game == null) ExitIsolation(); return; }
        var roots = SelectionRoots();
        if (roots.Count == 0) return;
        var visible = SelectedBranches().Select(o => o.S("id")).ToHashSet();
        foreach (var root in roots)
            for (var obj = treeById.GetValueOrDefault(root.S("parent")); obj != null; obj = treeById.GetValueOrDefault(obj.S("parent")))
                visible.Add(obj.S("id"));
        isolationSnapshot = [.. hiddenObjects]; isolationScene = scene.S("id");
        hiddenObjects.Clear(); hiddenObjects.UnionWith(treeById.Keys.Where(id => !visible.Contains(id)));
        hiddenDirty = true; needsFrame = true; RebuildTree();
    }

    void ExitIsolation()
    {
        if (isolationSnapshot == null) return;
        hiddenObjects.Clear();
        if (isolationScene == scene.S("id")) hiddenObjects.UnionWith(isolationSnapshot);
        isolationSnapshot = null;
        hiddenDirty = true; needsFrame = true; RebuildTree();
    }
}
