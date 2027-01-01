// SPDX-License-Identifier: MIT

namespace Somnium.Windows;

internal sealed partial class Studio
{
    // A árvore e o renderizador consultam o conjunto a cada quadro. O histórico
    // precisa também da ordem dos cliques, inclusive depois de remover um membro.
    sealed class OrderedSelection : IReadOnlySet<string>
    {
        readonly HashSet<string> members = [];
        readonly List<string> order = [];
        public int Count => order.Count;
        public string Last => order.Count == 0 ? "" : order[^1];
        public bool Add(string id)
        {
            if (!members.Add(id)) return false;
            order.Add(id);
            return true;
        }
        public void Remove(string id) { if (members.Remove(id)) order.Remove(id); }
        public void Clear() { members.Clear(); order.Clear(); }
        public void UnionWith(IEnumerable<string> ids) { foreach (string id in ids) Add(id); }
        public bool Contains(string id) => members.Contains(id);
        public bool SetEquals(IEnumerable<string> other) => members.SetEquals(other);
        public bool Overlaps(IEnumerable<string> other) => members.Overlaps(other);
        public bool IsSubsetOf(IEnumerable<string> other) => members.IsSubsetOf(other);
        public bool IsSupersetOf(IEnumerable<string> other) => members.IsSupersetOf(other);
        public bool IsProperSubsetOf(IEnumerable<string> other) => members.IsProperSubsetOf(other);
        public bool IsProperSupersetOf(IEnumerable<string> other) => members.IsProperSupersetOf(other);
        public IEnumerator<string> GetEnumerator() => order.GetEnumerator();
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }
    readonly OrderedSelection selection = new();
    readonly HashSet<string> folded = [], hiddenObjects = [];
    readonly List<(JsonObject obj, int depth, bool branch, ulong guides)> hierarchy = [];
    string selectionAnchor = "", lastPrimary = "";
    bool hiddenDirty = true, treeExpanded = true, showDisabled = true, showHidden = true, inspectHierarchy;
    IReadOnlySet<string> SelectedIds => selection;
    IEnumerable<JsonObject> SelectedObjects => scene.Objects("entities").Where(o => selection.Contains(o.S("id")));
    void ResetSelection()
    {
        ResetSelectionHistory();
        selection.Clear(); hiddenObjects.Clear(); folded.Clear(); treeExpanded = true; selectionAnchor = lastPrimary = "";
        isolationSnapshot = null; currentDrop = null; showDisabled = showHidden = true;
        hiddenDirty = true; inspectLocked = false; search.Clear(); left.Offset = 0; details.Offset = 0;
        hierarchyClipboard = null; defaultParents.Clear();
        componentData = null; logFocus = -1; logs.Clear(); message = ""; errorMessage = false;
    }
    void SetSelectionOnly(string id)
    {
        selection.Clear(); selected = id; selectionAnchor = lastPrimary = id;
        if (!string.IsNullOrWhiteSpace(id)) selection.Add(id);
    }
    void RestoreSelection(IEnumerable<string> members, string primary, string anchor)
    {
        selection.Clear();
        selection.UnionWith(members);
        lastPrimary = selected = selection.Contains(primary) ? primary : selection.Last;
        selectionAnchor = selection.Contains(anchor) ? anchor : selected;
    }
    void SyncSelection()
    {
        if (lastPrimary != selected)
        {
            SetSelectionOnly(selected); if (!inspectLocked) materialId = "";
        }
        var valid = scene.Objects("entities").Select(e => e.S("id")).ToHashSet();
        if (selection.Count == 0) lastPrimary = selected = selectionAnchor = "";
        else if (!selection.All(valid.Contains) || !selection.Contains(selected) || !selection.Contains(selectionAnchor))
            RestoreSelection(selection.Where(valid.Contains).ToArray(), selected, selectionAnchor);
        CheckFollowSelection();
    }
    void FinishSelecting(bool scroll = true)
    {
        if (!inspectLocked) showSceneProperties = false;
        lastPrimary = selected;
        CheckFollowSelection();
        // Ao soltar um material fixado, mostre o objeto escolhido enquanto o cadeado estava ativo.
        if (inspectLocked && selectedAsset == materialId) selectedAsset = "";
        if (!inspectLocked) { materialId = ""; details.Offset = 0; selectedAsset = ""; }
        if (scroll && selected != "")
        {
            treeExpanded = true;
            var source = game?.Scene ?? scene;
            for (JsonNode? e = source.Item("entities", selected); e != null && e.S("parent") != ""; e = source.Item("entities", e.S("parent")))
                folded.Remove(e.S("parent"));
        }
        RebuildTree();
        if (scroll) ScrollToSelected();
        Inspect(); bottom.Invalidate(); tutorials.Invalidate(); needsFrame = true;
    }
    void PickEntity(string id)
    {
        SetSelectionOnly(id); FinishSelecting();
        if (id == "" && !inspectLocked) { showSceneProperties = true; Inspect(); }
    }
    void InspectSceneHeader()
    {
        SelectRow("", Keys.None);
        if (!inspectLocked) { showSceneProperties = true; Inspect(); }
    }
    void PickFromViewport(string id, bool toggle)
    {
        if (toggle && (id == "" || scene.Item("entities", id) == null)) return;
        var before = CaptureEdit(selectionOnly: true);
        if (!toggle) SetSelectionOnly(id);
        else if (selection.Add(id)) selectionAnchor = selected = id;
        else
        {
            selection.Remove(id);
            if (selected == id) selected = selection.Last;
            selectionAnchor = selected;
        }
        RememberSelection(before);
        FinishSelecting();
    }
    void PickManyFromViewport(IEnumerable<string> ids, bool add)
    {
        var before = CaptureEdit(selectionOnly: true);
        var chosen = ids.ToArray(); if (!add) SetSelectionOnly("");
        foreach (string id in chosen) { selection.Add(id); selected = id; }
        selectionAnchor = selected;
        RememberSelection(before);
        FinishSelecting();
    }
    void SelectAllObjects() => PickManyFromViewport(hierarchy.Select(row => row.obj.S("id")), false);
    void SelectRow(string id, Keys modifiers)
    {
        if (modifiers.HasFlag(Keys.Shift) && selectionAnchor != "")
        {
            int a = hierarchy.FindIndex(row => row.obj.S("id") == selectionAnchor), b = hierarchy.FindIndex(row => row.obj.S("id") == id);
            if (a >= 0 && b >= 0)
            {
                var before = CaptureEdit(selectionOnly: true);
                selection.Clear();
                for (int i = Math.Min(a, b); i <= Math.Max(a, b); i++) selection.Add(hierarchy[i].obj.S("id"));
                selected = id;
                RememberSelection(before);
                FinishSelecting(false); return;
            }
        }
        PickFromViewport(id, modifiers.HasFlag(Keys.Control));
    }
    void RebuildTree()
    {
        hierarchy.Clear();
        string filter = search.Text.Trim();
        var items = (game?.Scene ?? scene).Objects("entities").ToArray();
        var children = items.ToLookup(e => e.S("parent"));
        ResolveTreeState(items, children);
        bool Show(JsonObject e) => (showDisabled || !inactiveTree.Contains(e.S("id"))) && (showHidden || !invisibleTree.Contains(e.S("id")));
        if (filter.Length > 0)
        {
            var matches = HierarchyFilter(filter);
            foreach (var e in items)
                if (Show(e) && matches(e))
                    hierarchy.Add((e, 0, false, 0));
        }
        else if (treeExpanded)
        {
            // Cada bit marca um ancestral com outro filho depois desta linha.
            // As guias terminam no último irmão sem examinar a árvore ao pintar.
            void Visit(string id, int depth, ulong guides)
            {
                if (depth > 64) return;
                var siblings = children[id].Where(Show).ToArray();
                for (int i = 0; i < siblings.Length; i++)
                {
                    var e = siblings[i];
                    string key = e.S("id");
                    bool branch = children[key].Any(Show);
                    ulong lines = depth > 0 && i + 1 < siblings.Length ? guides | (1UL << (depth - 1)) : guides;
                    hierarchy.Add((e, depth, branch, lines));
                    if (branch && !folded.Contains(key)) Visit(key, depth + 1, lines);
                }
            }
            Visit("", 0, 0);
        }
        left.Invalidate();
    }
    static string ObjectSymbol(JsonObject e)
    {
        if (e.S("prefab") != "" || e["prefabLink"] != null) return "prefab";
        if (e["light"] is JsonObject light)
            return light.S("type") switch { "sun" => "sun", "spot" => "spot", "ambient" => "ambient", _ => "light" };
        if (e["camera"] != null) return "camera";
        if (e["ui"] != null) return "ui";
        if (e["particles"] != null) return "particles";
        if (e["tiles"] != null) return "grid";
        if (e["mesh"] is JsonObject mesh)
            return mesh.S("shape") switch { "sprite" => "image", "model" => "model", "sphere" => "ball", _ => "cube" };
        if (e["sound"] != null) return "sound";
        if (e["collider"] != null) return "collider";
        if (e["script"] != null || e["components"] is JsonArray { Count: > 0 }) return "script";
        return "empty";
    }
    bool HasPrefabButton(JsonObject obj) => CanEdit && !inspectHierarchy && obj.S("prefab") != "";

    void PaintTree(Sheet s)
    {
        bool query = !string.IsNullOrWhiteSpace(search.Text);
        bool editable = CanEdit && !inspectHierarchy;
        s.Fill(s.Bounds, Chrome.Body);
        s.Fill(new(0, 0, s.W, 24), Chrome.Black);
        s.Tab(0, 99, "Hierarquia", "hierarchy", true, left.ContainsFocus, () => { left.Focus(); });
        if (s.W >= 188)
            s.IconButton("isolate", new(s.W - 86, 2, 21, 20),
                shortcuts.Tip("isolate", isolationSnapshot == null ? "Isolar seleção" : "Sair do isolamento"),
                CanEdit && (selection.Count > 0 || isolationSnapshot != null) ? IsolateHierarchy : null, isolationSnapshot != null);
        if (s.W >= 166)
            s.IconButton("star", new(s.W - 63, 2, 19, 20), shortcuts.Tip("selectionSets", "Conjuntos de seleção"),
                CanUseHierarchySets ? HierarchySetsMenu : null);
        s.IconButton(inspectHierarchy ? "lock" : "unlock", new(s.W - 42, 2, 18, 20),
            inspectHierarchy ? "Permitir alterações pela árvore" : "Travar alterações pela árvore",
            () => { inspectHierarchy = !inspectHierarchy; left.Invalidate(); }, inspectHierarchy);
        s.IconButton("more", new(s.W - 22, 1, 21, 22), "Opções da hierarquia", () => MenuAt([("Expandir tudo",()=>{folded.Clear();treeExpanded=true;RebuildTree();}),
            ("Recolher ramos",()=>{folded.UnionWith(scene.Objects("entities").Select(o=>o.S("id")));RebuildTree();}),
            ("Conjuntos de seleção…\tCtrl+Alt+S",HierarchySetsMenu),
            .. DefaultParentOptions(),
            ("Mostrar objetos ocultos",RevealObjects),(isolationSnapshot == null ? "Isolar seleção\t@isolate" : "Sair do isolamento\t@isolate",IsolateHierarchy),
            ("Fechar hierarquia",()=>TogglePane("hierarchy"))]));
        s.Fill(new(0, 24, s.W, 27), Chrome.Head);
        var add = new Rectangle(0, 26, 23, 22);
        if (editable && s.Hot(add)) s.Fill(add, s.Down(add) ? Chrome.Pressed : Chrome.Over, 2);
        var ink = editable ? Chrome.Light : Chrome.Dim;
        s.Icon("plus", 0, 29, 16, ink);
        s.Icon("drop", 13, 32, 10, ink);
        s.Area(add, DefaultParent == "" ? "Adicionar objeto" : "Adicionar em " + treeById.GetValueOrDefault(DefaultParent).S("name"),
            editable ? CreateMenu : null);
        var sr = new Rectangle(24, 26, s.W - 50, 22);
        s.Fill(sr, search.Focused ? Chrome.Focus : query ? Chrome.Active : s.Hot(sr) ? Chrome.Dim : Chrome.Line, 4);
        s.Fill(Rectangle.Inflate(sr, -1, -1), Chrome.Field, 3);
        s.Icon("search", 27, 29, 16, query || search.Focused ? Accent : Chrome.Quiet);
        s.Area(sr, "Buscar na hierarquia   ·   Ctrl + F", () => { search.Focus(); search.SelectAll(); }, cursor: Cursors.IBeam);
        s.IconButton(search.Text == "" ? "filter" : "close", new(s.W - 24, 26, 22, 22),
            search.Text == "" ? "Filtrar objetos" : "Limpar busca", () =>
        {
            if (search.Text != "") { RevealInHierarchy(); return; }
            MenuAt([((showDisabled?"✓  ":"")+"Incluir desativados",()=>{showDisabled=!showDisabled;RebuildTree();}),
                ((showHidden?"✓  ":"")+"Incluir ocultos",()=>{showHidden=!showHidden;RebuildTree();}),
                ("Filtrar por tipo de componente",FilterByType),("Filtrar por camada",FilterLayers),("Filtrar por etiqueta",FilterTags),
                ("Somente filhos", () => search.Text = "estado:filho"),("Instâncias de prefab", () => search.Text = "estado:prefab"),
                ("Bloqueados", () => search.Text = "estado:bloqueado"),("Ocultos na cena", () => {showHidden = true; search.Text = "estado:oculto";}),
                ("Camadas de renderização…",OpenLayers)]);
        }, !query && (!showDisabled || !showHidden));
        s.Rule(0, TreeBody - 1, s.W);
        PaintTreeScene(s, query);
        var linked = game == null ? scene.Objects("additive").ToArray() : [];
        int total = TreeExtent, w = TreeWidth, available = TreeHeight;
        left.Clamp(total, available);
        if (available <= TreeRow) { PaintHierarchyFooter(s); return; }
        var clip = s.G.Save();
        var viewport = new Rectangle(0, TreeObjectsTop, w, available - TreeRow);
        s.G.SetClip(viewport);
        s.Fill(new(0, TreeObjectsTop, TreeGutter - 1, viewport.Height), Color.FromArgb(48, Chrome.Line));
        if (viewport.Contains(left.MouseAt) && left.MouseAt.X < TreeGutter)
            s.Fill(new(left.MouseAt.X < 20 ? 0 : 21, TreeObjectsTop, 20, viewport.Height), Color.FromArgb(72, Chrome.Over));
        s.Col(TreeGutter - 1, TreeObjectsTop, viewport.Height, Chrome.Split);
        s.Area(viewport, "", () => SelectRow("", Keys.None), context: editable ? CreateMenu : null);
        for (int i = 1 + left.Offset / TreeRow; i < total / TreeRow && i * TreeRow < left.Offset + available; ++i)
        {
            int y = TreeBody + i * TreeRow - left.Offset;
            var bounds = new Rectangle(0, y, w, TreeRow);
            if (i > hierarchy.Count)
            {
                string part = linked[i - hierarchy.Count - 1].S("scene");
                string label = project.Item("scenes", part).S("name", "Cena ausente");
                s.Fill(bounds, Chrome.Field);
                s.Icon("link", 44, y + 1, 15, Chrome.Quiet); s.Icon("project", 60, y + 1, 15, Chrome.Quiet);
                s.Label(label + "   ·   Aditiva", new(78, y, w - 81, TreeRow), Chrome.Quiet, 12);
                s.Area(new(43, y, w - 43, TreeRow), "Editar composição   /   " + label, null, CanEdit ? () => SelectScene(part) : null,
                    CanEdit ? () => MenuAt([("Abrir cena", () => SelectScene(part)), ("Compor cenas…", OpenComposition)]) : null);
            }
            else PaintHierarchyRow(s, i - 1, bounds, editable);
        }
        if (query && hierarchy.Count == 0 && total + 68 <= available)
        {
            s.Label("Nenhum resultado", new(4, TreeBody + total + 12, w - 8, 21), Chrome.Quiet, align: 1);
            s.Button("Limpar busca", new((w - 110) / 2, TreeBody + total + 37, 110, 22), "Limpar busca", RevealInHierarchy);
        }
        s.G.Restore(clip);
        s.Scrollbar(new(s.W - 11, TreeObjectsTop, 11, viewport.Height), total - TreeRow, left.Offset, v => { left.Offset = v; left.Invalidate(); });
        PaintHierarchyFooter(s);
    }

    void PaintTreeScene(Sheet s, bool query)
    {
        var bounds = new Rectangle(0, TreeBody, s.W, TreeRow);
        var title = new Rectangle(59, TreeBody, s.W - 79, TreeRow);
        s.Fill(bounds, Chrome.Black);
        if (s.Hot(title)) s.Fill(title, s.Down(title) ? Chrome.Pressed : Chrome.Selected);
        s.IconButton(invisibleTree.Count > 0 ? "hidden" : "eye", new(0, TreeBody, 20, TreeRow),
            "Mostrar todos na cena", RevealObjects, color: invisibleTree.Count > 0 ? Accent : Chrome.Text);
        s.IconButton("pick", new(21, TreeBody, 19, TreeRow), "Selecionar todos   Ctrl + A", SelectAllObjects);
        s.Col(20, TreeBody, TreeRow); s.Col(TreeGutter - 1, TreeBody, TreeRow);
        if (query) s.IconButton("search", new(43, TreeBody, 16, TreeRow), "Voltar à hierarquia", RevealInHierarchy, color: Accent);
        else s.IconButton(treeExpanded ? "drop" : "right", new(43, TreeBody, 16, TreeRow),
            "Alternar cena   ·   Alt inclui descendentes", () =>
            {
                treeExpanded = !treeExpanded;
                if (ModifierKeys.HasFlag(Keys.Alt))
                {
                    if (treeExpanded) folded.Clear();
                    else folded.UnionWith(treeById.Keys);
                }
                RebuildTree();
            });
        string name = (game?.Scene ?? scene).S("name");
        bool filtered = query || !showDisabled || !showHidden;
        string count = filtered ? $"{hierarchy.Count}/{treeById.Count}" : treeById.Count.ToString();
        string badgeText = count;
        int badge = HierarchyTextWidth(s, badgeText, 11.5f) + 10;
        if (filtered && title.Width - badge < 65)
        {
            // Mantenha o nome da cena legível. A dica conserva o total sem filtro.
            badgeText = hierarchy.Count.ToString();
            badge = HierarchyTextWidth(s, badgeText, 11.5f) + 8;
        }
        if (title.Width - badge < 57 || (!filtered && title.Width < HierarchyTextWidth(s, name, 12.5f, true) + badge + 24)) badge = 0;
        s.Icon("project", title.X, TreeBody + 1, 16, Chrome.Light);
        s.Label(name, new(title.X + 19, TreeBody, title.Width - 21 - badge, TreeRow), Chrome.Light, 12.5f, true);
        if (badge > 0) s.Label(badgeText, new(title.Right - badge, TreeBody, badge, TreeRow), filtered ? Chrome.Active : Chrome.Quiet, 11.5f, align: 1);
        s.Area(title, $"Inspecionar cena   ·   {name}   ·   {count}", InspectSceneHeader, ResetViewCamera, CanEdit ? ScenesMenu : null);
        s.IconButton("more", new(s.W - 20, TreeBody, 20, TreeRow), "Opções de cena", CanEdit ? ScenesMenu : null);
        PaintDrop(s, "", 60, bounds);
    }

    void PaintHierarchyRow(Sheet s, int index, Rectangle bounds, bool editable)
    {
        var (entity, depth, hasChildren, guides) = hierarchy[index];
        int y = bounds.Y, w = bounds.Width, start = TreeIconX(depth);
        string id = entity.S("id"), symbol = ObjectSymbol(entity);
        bool byLayer = (editLayers & (1 << LayerIndex(entity))) == 0 && game == null;
        bool hidden = invisibleTree.Contains(id), sel = selection.Contains(id);
        bool hot = s.Hot(bounds) && left.MouseAt.Y >= TreeObjectsTop && left.MouseAt.Y < TreeBody + TreeHeight;
        bool dim = hidden || byLayer || inactiveTree.Contains(id);
        bool primary = sel && id == selected;
        if (sel) s.Fill(bounds, hot ? Chrome.ToggleHover : primary ? Chrome.Blue : Chrome.SecondarySelection);
        else if (hot) s.Fill(bounds, s.Down(bounds) ? Chrome.Pressed : Chrome.Selected);
        else if (index % 2 == 0) s.Fill(new(TreeGutter, y, w - TreeGutter, TreeRow), Color.FromArgb(78, Chrome.Row));
        // A marca continua distinguindo a seleção principal ao passar o ponteiro.
        if (primary) s.Fill(new(TreeGutter, y, 3, TreeRow), Chrome.SelectionMark);
        else if (sel) s.Fill(new(TreeGutter, y + 2, 2, TreeRow - 4), Chrome.Highlight);
        if (depth > 0)
        {
            var guide = sel ? Color.FromArgb(148, Chrome.Light) : hot ? Chrome.Quiet : Chrome.Thumb;
            // Se o recuo chegou ao limite, não desloque as guias dos ancestrais
            // para a esquerda nem ligue o item a um pai de outro nível.
            int origin = TreeIconX(0);
            int columns = (start - origin) / TreeIndent;
            for (int level = 0; level < columns; level++)
            {
                int x = origin - 8 + level * TreeIndent;
                if ((guides & (1UL << level)) != 0) s.Col(x, y, TreeRow, guide);
                else if (level == depth - 1) s.Col(x, y, TreeRow / 2, guide);
            }
            if (columns == depth) s.Rule(start - TreeIndent - 8, y + TreeRow / 2, hasChildren ? 5 : 16, guide);
            else if (!hasChildren)
            {
                s.Col(start - 8, y, TreeRow / 2, guide);
                s.Rule(start - 8, y + TreeRow / 2, 5, guide);
            }
        }
        var current = game?.Scene ?? scene;
        bool mainCamera = current.S("camera") == id && entity["camera"] != null;
        bool chosenSun = current.S("sky") == "skybox" && current.S("sun") == id && entity["light"].S("type") == "sun";
        bool pinned = game == null && id == DefaultParent;
        string name = entity.S("name");
        string tip = mainCamera ? name + "   ·   Câmera principal" : chosenSun ? name + "   ·   Sol do Skybox" : name;
        if (pinned) tip += "   ·   Pai padrão";
        var parent = search.Text.Length > 0 ? treeById.GetValueOrDefault(entity.S("parent")) : null;
        if (parent != null) tip = parent.S("name") + "   ›   " + tip;
        s.Area(new(TreeGutter, y, w - TreeGutter, TreeRow), tip, () => SelectRow(id, ModifierKeys),
            () => { SelectRow(id, Keys.None); ViewTab(false); FocusSelection(); },
            () => { if (!selection.Contains(id)) SelectRow(id, Keys.None); if (CanEdit) TreeMenu(); },
            AllowTreeMove ? (a, b, end) => DragToParent(id, b, end) : null);
        if (hasChildren) s.IconButton(folded.Contains(id) ? "right" : "drop", new(start - 16, y, 16, TreeRow),
            "Expandir ou recolher   ·   Alt inclui descendentes", () => ToggleTreeBranch(id, ModifierKeys.HasFlag(Keys.Alt)));
        bool prefab = HasPrefabButton(entity);
        var color = sel ? dim ? Chrome.Light : Color.White : dim ? Chrome.Quiet : symbol == "prefab" ? Accent : Chrome.Text;
        bool sunLink = chosenSun && !prefab && !dim;
        if (sunLink) s.Icon("link", w - 17, y + 2, 14, sel ? Color.White : Accent);
        // Toda a árvore usa a mesma fonte, mesmo quando a barra aparece.
        bool compact = s.W < 212;
        float fontSize = compact ? 12f : 12.5f;
        int textRight = w - (prefab || sunLink ? 19 : compact ? 1 : 4);
        if (pinned)
        {
            textRight -= 18;
            s.IconButton("pin", new(textRight, y, 18, TreeRow), "Limpar pai padrão", ClearDefaultParent,
                color: sel ? Color.White : Accent);
        }
        // Preserve a origem compartilhada com o arraste e compacte apenas a parte
        // decorativa. Com vários botões à direita, dê prioridade ao nome.
        int textX = start;
        if (textRight - start >= 60)
        {
            int size = compact ? 14 : 16;
            s.Icon(symbol, start, y + (TreeRow - size) / 2, size, dim && !sel ? Chrome.Dim : mainCamera ? Accent : null);
            textX += compact ? 15 : 19;
        }
        // A marca não intercepta seleção, arraste ou duplo clique na linha.
        // A ação fica no rodapé mesmo quando a coluna é estreita.
        if (symbol != "script" && entity["components"] is JsonArray { Count: > 0 } &&
            textRight - textX >= HierarchyTextWidth(s, name, fontSize) + 22)
        {
            textRight -= 18;
            s.Icon("script", textRight + 2, y + 1, 16);
        }
        if (parent != null)
        {
            int afterName = textX + HierarchyTextWidth(s, name, fontSize) + 12;
            if (textRight - afterName >= 34)
            {
                s.Label(parent.S("name"), new(afterName, y, textRight - afterName, TreeRow),
                    sel ? Chrome.Light : Chrome.Quiet, 11.5f, align: 2);
                textRight = afterName - 4;
            }
        }
        s.Label(name, new(textX, y, textRight - textX, TreeRow), color, fontSize);
        if (prefab)
            s.IconButton("right", new(w - 18, y, 18, TreeRow), "Abrir no modo de prefab",
                () => OpenPrefabStage(entity.S("prefab")), color: sel ? Color.White : Accent);

        // Ao entrar em uma coluna de controle, revele os alvos de todas as linhas visíveis.
        void GutterButton(Rectangle area, string icon, string label, Action? action, bool marked, bool inherited = false)
        {
            // O primeiro clique continua válido mesmo antes do redesenho por MouseMove.
            s.Area(area, label, action, cursor: action == null ? Cursors.Default : Cursors.Hand);
            bool overColumn = left.MouseAt.Y >= TreeBody && left.MouseAt.Y < TreeBody + TreeHeight &&
                left.MouseAt.X >= area.Left && left.MouseAt.X < area.Right;
            if (!marked && !hot && !sel && !overColumn) return;
            bool hover = hot && s.Hot(area) && action != null;
            if (hover) s.Fill(Rectangle.Inflate(area, -1, -1), s.Down(area) ? Chrome.Pressed : Chrome.Over, 3);
            Color ink = action == null ? Chrome.Dim : hover || sel ? Color.White :
                inherited ? Chrome.Dim : marked ? Chrome.Active : hot ? Chrome.Text : Chrome.Quiet;
            s.Icon(icon, area.X + 2, y + 1, 16, ink);
        }
        var eye = new Rectangle(0, y, 20, TreeRow);
        if (byLayer) GutterButton(eye, "layers", "Camada oculta na cena", OpenLayers, true);
        else GutterButton(eye, hidden ? "hidden" : "eye", hidden ? "Revelar objeto e pais na cena" : shortcuts.Tip("visibility", "Ocultar na cena"),
            CanEdit ? () => ToggleTreeVisibility(id) : null, hidden, hidden && !hiddenObjects.Contains(id));
        bool locked = entity.B("locked");
        GutterButton(new(21, y, 19, TreeRow), locked ? "lock" : "pick",
            locked ? "Permitir seleção na vista" : "Bloquear seleção na vista",
            editable ? () => Change(() => entity["locked"] = !locked) : null, locked);
        PaintDrop(s, id, start, bounds);
    }

    static int HierarchyTextWidth(Sheet s, string label, float size, bool bold = false) =>
        TextRenderer.MeasureText(s.G, label, Face(size, bold), Size.Empty,
            TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;

    void PaintTreePath(Sheet s, int y, int right)
    {
        // Dê prioridade ao objeto atual e inclua seus pais enquanto couberem.
        int width = Math.Max(1, right - 25);
        int used = Math.Min(width, HierarchyTextWidth(s, treePath[0].S("name"), 11.5f) + 6);
        int first = 0;
        while (first + 1 < treePath.Count)
        {
            int parent = HierarchyTextWidth(s, treePath[first + 1].S("name"), 11.5f) + 17;
            if (used + parent > width) break;
            used += parent;
            first++;
        }
        if (first + 1 < treePath.Count)
        {
            s.Fill(new(2, y + 1, 20, TreeFooter - 2), Chrome.Head);
            s.IconButton("more", new(2, y + 1, 20, TreeFooter - 2), "Selecionar um pai", () =>
                MenuAt(treePath.Skip(first + 1).Select(o => (o.S("name"), (Action)(() =>
                {
                    SetSelectionOnly(o.S("id"));
                    RevealInHierarchy();
                })))));
        }
        int x = 22;
        for (int i = first; i >= 0; i--)
        {
            var item = treePath[i];
            string name = item.S("name");
            var slot = new Rectangle(x, y + 1, Math.Min(right - x, HierarchyTextWidth(s, name, 11.5f) + 6), TreeFooter - 2);
            if (s.Hot(slot)) s.Fill(slot, Chrome.Over, 2);
            s.Label(name, new(x + 3, y, slot.Width - 5, TreeFooter), i == 0 ? Chrome.Light : Chrome.Text, 11.5f);
            s.Area(slot, i == 0 ? selectionTrail : "Selecionar   ·   " + name, () =>
            {
                SetSelectionOnly(item.S("id"));
                RevealInHierarchy();
            });
            if (i == 0) break;
            s.Icon("right", slot.Right, y + 5, 11, Chrome.Quiet);
            x = slot.Right + 11;
        }
    }

    bool HasHierarchyScripts => CanEdit && selection.Count == 1 &&
        treeById.GetValueOrDefault(selected)?["components"] is JsonArray { Count: > 0 };

    void OpenHierarchyScripts()
    {
        if (!HasHierarchyScripts) return;
        var files = treeById[selected].Objects("components").Select(c => c.S("script")).Distinct()
            .Select(id => project.Item("scripts", id)).OfType<JsonObject>().ToArray();
        if (files.Length == 0) { Log("O script vinculado não foi encontrado neste projeto.", true); return; }
        if (files.Length == 1) EditScript(files[0]);
        else MenuAt(files.Select(file => (file.S("name"), (Action)(() => EditScript(file)))));
    }

    void PaintHierarchyFooter(Sheet s)
    {
        int y = s.H - TreeFooter;
        bool isolated = isolationSnapshot != null;
        s.Fill(new(0, y, s.W, TreeFooter), isolated ? Chrome.Blue : Chrome.Head);
        s.Rule(0, y, s.W);
        int reserved = isolated ? 25 : invisibleTree.Count > 0 ? 56 : 4;
        int scriptWidth = HasHierarchyScripts ? 24 : 0;
        if (scriptWidth > 0)
        {
            var script = new Rectangle(s.W - reserved - scriptWidth, y + 1, scriptWidth - 1, TreeFooter - 2);
            s.IconButton("script", script, "Editar script do objeto   ·   " + treeById[selected].S("name"), OpenHierarchyScripts, raised: true);
        }
        if (isolated)
        {
            s.Icon("target", 5, y + 3, 16, Chrome.Light);
            s.Label("Seleção isolada", new(25, y, s.W - 53 - scriptWidth, TreeFooter), Chrome.Light, 12, true);
            s.IconButton("close", new(s.W - 23, y + 1, 21, 20), shortcuts.Tip("isolate", "Sair do isolamento"), ExitIsolation);
            return;
        }
        string label = selection.Count > 1 ? $"{selection.Count} selecionados" : selectionTrail;
        bool chosen = label != "";
        if (!chosen) label = (game?.Scene ?? scene).S("name");
        int reserve = reserved + scriptWidth;
        s.Icon(chosen ? "target" : "project", 5, y + 4, 14, Chrome.Quiet);
        if (chosen) s.Area(new(2, y, s.W - reserve - 2, TreeFooter), "Mostrar na hierarquia   ·   " + selectionTrail, RevealInHierarchy);
        if (selection.Count == 1 && treePath.Count > 0 && CanEdit) PaintTreePath(s, y, s.W - reserve);
        else s.Label(label, new(24, y, s.W - reserve - 25, TreeFooter), Chrome.Text, 11.5f);
        if (invisibleTree.Count == 0) return;
        s.Icon("hidden", s.W - 52, y + 4, 14, Chrome.Quiet);
        s.Label(invisibleTree.Count.ToString(), new(s.W - 35, y, 31, TreeFooter), Chrome.Quiet, 11.5f);
        s.Area(new(s.W - reserved, y, reserved, TreeFooter), "Mostrar todos na cena", RevealObjects);
    }

    void RevealObjects()
    {
        isolationSnapshot = null; hiddenObjects.Clear(); hiddenDirty = true; needsFrame = true; RebuildTree();
    }

    string RenameSelectionLabel => selection.Count > 1 ? "Renomear em lote…\tF2" : "Renomear\tF2";

    IEnumerable<(string, Action)> DefaultParentOptions()
    {
        if (!CanEdit) yield break;
        if (DefaultParent != "") yield return ("Limpar pai padrão", ClearDefaultParent);
        if (selection.Count == 1 && DefaultParent != selected && !inspectHierarchy)
            yield return ("Definir como pai padrão", SetDefaultParent);
    }

    void TreeMenu()
    {
        var actions = new List<(string, Action)>();
        if (search.Text != "") actions.Add(("Mostrar na hierarquia", RevealInHierarchy));
        actions.Add(("Enquadrar\tF", FocusSelection));
        if (HasHierarchyScripts) actions.Add(("Editar script do objeto…", OpenHierarchyScripts));
        actions.Add(("Conjuntos de seleção…\tCtrl+Alt+S", HierarchySetsMenu));
        if (scene.Objects("entities").Any(o => selection.Contains(o.S("parent"))))
            actions.Add(("Selecionar ramo\t@selectChildren", SelectHierarchyBranch));
        actions.Add((selection.All(invisibleTree.Contains) ? "Revelar na cena\t@visibility" : "Ocultar na cena\t@visibility", () => ToggleTreeVisibility(selection.ToArray())));
        actions.Add((isolationSnapshot == null ? "Isolar seleção\t@isolate" : "Sair do isolamento\t@isolate", IsolateHierarchy));
        if (CanEdit && !inspectHierarchy)
        {
            if (selection.Count == 1) actions.Add((UsageMenuLabel, () => ShowSceneUses("entities", selected)));
            actions.Add(("Bloquear ou desbloquear ramo\t@lockBranch", ToggleBranchLock));
            if (selection.Count == 1) actions.Add(("Criar filho vazio\t@createChild", CreateEmptyChild));
            actions.Add(("Criar pai vazio\tCtrl+Shift+G", CreateEmptyParent));
            actions.AddRange(DefaultParentOptions());
            actions.AddRange([("Adicionar…", CreateMenu), (RenameSelectionLabel, RenameObject), ("Copiar\tCtrl+C", CopySelection), ("Colar\tCtrl+V", PasteSelection)]);
            if (selection.Count == 1 && hierarchyClipboard != null)
                actions.AddRange([("Colar como filho\tCtrl+Shift+V", PasteAsChild), ("Colar como filho mantendo posição local", PasteAsChildLocal)]);
            actions.AddRange([("Duplicar\tCtrl+D", Duplicate), ("Excluir\tDel", DeleteObject)]);
            if (AllowTreeMove)
            {
                actions.Add(("Mover acima\tAlt+↑", () => MoveSiblings(-1)));
                actions.Add(("Mover abaixo\tAlt+↓", () => MoveSiblings(1)));
            }
            if (SelectedObjects.Any(o => o.S("parent") != "")) actions.Add(("Mover para a raiz", MoveSelectionToRoot));
            actions.AddRange([("Agrupar seleção", GroupObjects), ("Definir pai…", ParentMenu), ("Alinhar e distribuir…", ArrangeMenu),
                ("Criar ou editar prefab…", PrefabMenu), ("Adicionar componente", ComponentMenu)]);
        }
        MenuAt(actions);
    }
}
