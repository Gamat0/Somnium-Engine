// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    sealed record Folder(string Id, string Name, string Icon, string Tip);
    static readonly Folder[] folders = [
        new("audio","Áudio","sound","Fontes e clipes de áudio"),
        new("materials","Materiais","material","Materiais compartilhados"),
        new("models","Modelos","cube","Malhas e modelos GLB"),
        new("prefabs","Prefabs","prefab","Objetos reutilizáveis"),
        new("scenes","Cenas","project","Cenas do projeto"),
        new("scripts","Scripts","script","Scripts C#"),
        new("textures","Texturas","image","Imagens e sprites"),
        new("animation","Animações","animation","Objetos com animação"),
        new("interface","Interface","ui","Elementos do HUD"),
        new("lessons","Tutoriais","book","Aprenda a usar as ferramentas")
    ];
    sealed record ProjectEntry(string Id, string Label, string Kind, string Symbol, JsonObject Data);
    string folder = "root", selectedAsset = "", materialId = "", dragFile = "";
    int logFocus = -1, folderOffset, folderWidth, assetSpacing = 16;
    bool favoritesOpen = true, rootOpen = true, descending, errorsOnly, filterAll, assetTree = true;
    float folderFraction = .187f;
    readonly Dictionary<string, Bitmap> thumbs = [];
    JsonObject? CurrentMaterial => project.Item("materials", materialId);
    void BindAssetDrop()
    {
        BindProjectKeys();
        assetFilter.GotFocus += (_, _) => bottom.Invalidate();
        assetFilter.LostFocus += (_, _) => bottom.Invalidate();
        AllowDrop = true;
        DragEnter += (_, e) =>
        {
            e.Effect = !busy && game == null && e.Data?.GetDataPresent(DataFormats.FileDrop) == true ? DragDropEffects.Copy : DragDropEffects.None;
        };
        DragDrop += (_, e) =>
        {
            if (busy || game != null || e.Data?.GetData(DataFormats.FileDrop) is not string[] files || files.Length == 0) return;
            if (files.Length == 1 && IsProjectPath(files[0]))
            {
                OpenFile(files[0]); return;
            }
            if (space.Visible && files.Length == 1 && Path.GetExtension(files[0]).Equals(".somniumpack", StringComparison.OrdinalIgnoreCase))
            {
                OpenPackagesFrom(files[0]); return;
            }
            if (space.Visible) ImportFiles(files);
            else MessageBox.Show(this, "Abra ou crie um projeto antes de importar recursos.", "Somnium");
        };
    }

    void DisposeBrowser()
    {
        DisposeModelThumbs();
        foreach (var b in thumbs.Values) b.Dispose();
        thumbs.Clear();
    }
    void ResetBrowser()
    {
        DisposeBrowser(); tab = 1; assetFilter.Clear(); folderOffset = bottom.Offset = 0;
        autoFreeze = false; drawLimit = -1; commandsVisible = false; shading = SceneShading.Shaded;
        folder = project.A("materials").Count > 0 ? "materials" : project.A("scripts").Count > 0 ? "scripts" : "root";
        materialId = project.S("template") == "prism" ? project.Objects("materials").FirstOrDefault(m => m.S("name") == "Material_Lua").S("id") : "";
        selectedAsset = materialId; dragFile = "";
        rootOpen = favoritesOpen = true; filterAll = errorsOnly = false; consoleFilter = null;
        projectQuery = projectFocusId = projectFocusKind = ""; previousProjectOffset = 0;
        browserPast.Clear(); browserFuture.Clear(); ReadBrowserPins();
    }
    void ShowTab(int index)
    {
        if (player || covers) return;
        if (index == 1) projectTabOpen = true;
        if (index == 2) consoleTabOpen = true;
        RestoreDock(bottom);
        if (index == 0) { ShowFolder("scripts"); return; }
        if (tab == 1) { projectQuery = assetFilter.Text; previousProjectOffset = bottom.Offset; }
        if (tab == 4 && index != 4) LeaveDebugger();
        tab = index; if (index == 2) { logFocus = logs.LastOrDefault()?.Id ?? -1; bottom.Offset = int.MaxValue / 2; } else bottom.Offset = 0;
        assetFilter.Enabled = game == null || index == 2 || DiagnosticSearch;
        if (!showProject) { showProject = true; LayoutEditor(); }
        if (index == 1) { assetFilter.Text = projectQuery; bottom.Offset = previousProjectOffset; }
        else assetFilter.Clear();
        ArrangeBrowser(); bottom.Invalidate();
    }
    void ShowFolder(string id) => NavigateProject(new(id, "", false));
    int BrowserToolsWidth => bottom.Width < 400 ? 104 : 150;
    void ArrangeBrowser()
    {
        // Mantenha o modo escolhido ao redimensionar. A árvore reaparece quando cabe.
        int width = bottom.Width;
        folderWidth = assetTree && width >= 387 ? Math.Clamp((int)(width * folderFraction), 152, width - 235) : 0;
        if (DiagnosticSearch)
        {
            var field = DiagnosticSearchBounds(width);
            assetFilter.SetBounds(field.X + 18, field.Y + 2, field.Width - 36, 16);
            assetFilter.Visible = !player && !covers;
            assetFilter.PlaceholderText = "Buscar por nome";
            return;
        }
        int searchRight, searchX;
        if (tab == 1)
        {
            // Preserve os dois escopos sempre que couberem. O filtro e a ordenação
            // à direita têm larguras fixas e nunca invadem o campo de pesquisa.
            int minLeft = width >= 760 ? 329 : width >= 540 ? 274 : width >= 342 ? 135 : 31;
            searchRight = width - BrowserToolsWidth - 4;
            searchX = Math.Max(minLeft, searchRight - Math.Clamp(width * 2 / 5, 95, 390));
        }
        else
        {
            // Os três contadores migram juntos para o menu quando a busca ficaria ilegível.
            searchRight = width - (width >= 382 ? 178 : 4);
            searchX = Math.Max(32, Math.Min(searchRight - 112, Math.Max(width / 2, width - 464)));
        }
        assetFilter.SetBounds(searchX + 18, 27, Math.Max(26, searchRight - searchX - 36), 16);
        assetFilter.Visible = !player && !covers && tab < 3;
        assetFilter.PlaceholderText = tab == 2 ? assetFilter.Width >= 112 ? "Filtrar mensagens" : "Filtrar"
            : assetFilter.Width > 220 ? "Buscar por nome ou t:Material" : "Buscar";
    }
    void ScrollBrowser(int delta, Point at)
    {
        if (tab == 1 && at.X >= folderWidth && ModifierKeys.HasFlag(Keys.Control))
        {
            ChooseAssetSpacing(assetSpacing - Math.Sign(delta) * 8); return;
        }
        if (tab == 1 && at.X < folderWidth) folderOffset = Math.Max(0, folderOffset + delta);
        else bottom.Offset = Math.Max(0, bottom.Offset + delta);
        bottom.Invalidate();
    }
    IEnumerable<ProjectEntry> Entries(string id)
    {
        if (id == "root") return folders.Select(f => new ProjectEntry(f.Id, f.Name, "folder", "folder", new()));
        if (id == "lessons") return LessonNames.Select((l, i) => new ProjectEntry(i.ToString(), l, "lessons", "book", new()));
        string icon = folders.First(f => f.Id == id).Icon;
        var objects = id switch
        {
            "textures" => project.Objects("assets").Where(a => a.S("kind") == "image"),
            "audio" => project.Objects("assets").Where(a => a.S("kind") == "audio"),
            "models" => project.Objects("assets").Where(a => a.S("kind") == "model"),
            "interface" => scene.Objects("entities").Where(e => e["ui"] != null),
            "animation" => scene.Objects("entities").Where(e => e["animator"] != null || e["stateMachine"] != null),
            _ => project.Objects(id)
        };
        return objects.Select(obj => new ProjectEntry(obj.S("id"), obj.S("name"), id, icon, obj));
    }
    void PaintBrowser(Sheet s)
    {
        s.Fill(s.Bounds, Chrome.Body); s.Fill(new(0, 0, s.W, 24), Chrome.Black);
        PaintWorkspaceTabs(s);
        s.IconButton("more", new(s.W - 22, 1, 21, 22), "Mais opções", ProjectPanelOptions);
        if (tab == 3) { PaintProfiler(s); return; }
        if (tab == 4) { PaintDrawList(s); return; }
        if (tab == 1) s.IconButton("layout", new(s.W - 44, 1, 20, 22), "Uma ou duas colunas", ToggleAssetTree, !assetTree);
        s.Fill(new(0, 24, s.W, 21), tab == 1 ? Chrome.Head : Chrome.Row); s.Rule(0, 45, s.W);
        int x = assetFilter.Left - 18;
        bool clear = assetFilter.Text != "" || tab == 1 && filterAll;
        var sr = new Rectangle(x, 25, assetFilter.Width + 36, 19);
        s.Fill(sr, assetFilter.Focused ? Chrome.Focus : clear ? Chrome.Active : s.Hot(sr) ? Chrome.Thumb : Chrome.Line, 4);
        s.Fill(Rectangle.Inflate(sr, -1, -1), Chrome.Field, 3);
        s.IconButton("search", new(sr.X + 1, 26, 16, 17), "Buscar", () => { assetFilter.Focus(); if (tab == 1) assetFilter.SelectAll(); },
            color: clear || assetFilter.Focused ? Chrome.Active : Chrome.Quiet);
        s.IconButton(clear ? "close" : "external", new(sr.Right - 17, 26, 16, 17), clear ? "Limpar busca" : "Busca rápida", () =>
        {
            if (!clear) QuickFind();
            else if (tab == 1) ShowFolder(folder);
            else assetFilter.Clear();
        });
        if (tab == 2) { PaintConsole(s); return; }
        var pin = BrowserPinAt(BrowserAddress);
        DrawBrowserTools(s, pin);
        if (assetTree) DrawFolders(s, pin);
        var layout = ProjectLayout();
        var items = VisibleProjectItems();
        DrawBrowserAddress(s, layout, items.Count, pin);
        if (layout.Height < 1) return;
        int extent = layout.ContentHeight(items.Count);
        bottom.Clamp(extent, layout.Height);
        var bounds = new Rectangle(layout.Left, layout.Top, layout.Width, layout.Height);
        var state = s.G.Save(); s.G.SetClip(bounds);
        s.Fill(bounds, Chrome.Toolbar);
        s.Area(bounds, "", () => { selectedAsset = ""; bottom.Invalidate(); }, context: CanEdit ? AssetsMenu : null);
        int row = bottom.Offset / layout.CellHeight;
        int selectedIndex = CurrentEntryIndex(items);
        visibleModelCells = 0;
        for (int i = layout.Columns * row; i < items.Count && i / layout.Columns <= row + layout.RowsPerPage + 1; i++)
        {
            int y = layout.Top + (i / layout.Columns) * layout.CellHeight - bottom.Offset;
            if (y >= bounds.Bottom) break;
            int x1 = layout.Left + (i % layout.Columns) * layout.CellWidth;
            DrawProjectItem(s, items[i], layout, new(x1, y, layout.CellWidth, layout.CellHeight), i == selectedIndex);
        }
        if (items.Count == 0)
        {
            bool searching = assetFilter.Text.Trim() != "" || filterAll;
            string label = searching ? "Sem resultados   ·   Limpar busca" : folder switch
            {
                "scripts" => "+   Criar script C#",
                "materials" => "+   Criar material",
                "prefabs" => "+   Criar prefab da seleção",
                "animation" => "+   Animar seleção",
                "scenes" => "+   Criar cena",
                _ => "+   Importar recurso…"
            };
            int width = Math.Min(layout.Width - 24, 212);
            var r = new Rectangle(layout.Left + (layout.Width - width) / 2, layout.Top + (layout.Height - 24) / 2, width, 24);
            if (layout.Height >= 100)
            {
                r.Y += 16;
                s.Icon(searching ? "search" : "open", r.X + width / 2 - 14, r.Y - 34, 28, Chrome.Quiet);
            }
            if (s.Hot(r)) s.Fill(r, Chrome.Selected, 3);
            s.Label(label, r, s.Hot(r) ? Chrome.Light : Chrome.Text, 12.5f, false, 1);
            s.Area(r, label, searching ? () => ShowFolder(folder) : CanEdit ? CreateInFolder : null);
        }
        s.G.Restore(state);
        s.Scrollbar(new(s.W - 12, layout.Top, 12, layout.Height), extent, bottom.Offset, v => { bottom.Offset = v; bottom.Invalidate(); });
        DrawProjectFooter(s, layout, selectedIndex >= 0 ? items[selectedIndex] : null);
    }
    Bitmap? Thumb(JsonObject data)
    {
        string id = data.S("id");
        if (thumbs.TryGetValue(id, out var bitmap)) return bitmap;
        try
        {
            using var b = TextureDecoder.Decode(SceneData.Decode(data.S("data")));
            float k = 128f / Math.Max(b.Width, b.Height);
            return thumbs[id] = new Bitmap(b, new Size(Math.Max(1, (int)(b.Width * k)), Math.Max(1, (int)(b.Height * k))));
        }
        catch (InvalidDataException) { return null; }
    }
    void CreateInFolder()
    {
        switch (folder)
        {
            case "materials": NewMaterial(); break;
            case "scripts": NewScript(); break;
            case "prefabs": CreatePrefab(); break;
            case "animation": OpenAnimation(); break;
            case "scenes": NewSceneMenu(); break;
            default: ImportFile(); break;
        }
    }
    void SelectFile(ProjectEntry item)
    {
        selectedAsset = item.Id; bottom.Invalidate();
        if (!CanEdit) return;
        if (item.Kind == "materials" && !inspectLocked) ChooseMaterial(item.Id);
        if (item.Kind is "interface" or "animation") PickEntity(item.Id);
        selectedAsset = projectFocusId = item.Id; projectFocusKind = item.Kind;
    }
    void OpenEntry(ProjectEntry item)
    {
        if (item.Kind == "folder") { ShowFolder(item.Id); return; }
        if (!CanEdit) return;
        switch (item.Kind)
        {
            case "materials": if (ActiveEntity?["mesh"] != null) ApplyMaterial(item.Id); else ChooseMaterial(item.Id); break;
            case "scripts": EditScript(item.Data); break;
            case "prefabs": InstantiatePrefab(item.Id); break;
            case "scenes": SelectScene(item.Id); break;
            case "animation": PickEntity(item.Id); if (item.Data["stateMachine"] != null) OpenStateMachine(); else OpenAnimation(); break;
            case "interface": PickEntity(item.Id); OpenCanvas(); break;
            case "lessons": OpenLesson(int.Parse(item.Id)); break;
            default: UseAsset(item.Data); break;
        }
    }
    void AssetMenu(ProjectEntry item)
    {
        if (!CanEdit) return;
        SelectFile(item);
        switch (item.Kind)
        {
            case "folder":
                var location = new BrowserLocation(item.Id, "", false);
                string pin = BrowserPinAt(location) != null ? "Remover dos favoritos" : "Salvar nos favoritos";
                MenuAt([("Abrir pasta", () => ShowFolder(item.Id)), (pin, () => ToggleBrowserPin(location)),
                    ("Copiar caminho lógico", () => Clipboard.SetText(DisplayPath(item)))]);
                break;
            case "materials": MaterialMenu(item.Id); break;
            case "prefabs": PrefabAssetMenu(item.Id); break;
            case "scripts":
                MenuAt([("Editar script",()=>EditScript(item.Data)),("Abrir no VS Code",()=>OpenInVSCode(item.Data)),
                ("Abrir no editor interno",()=>ShowInternalEditor(item.Data,false,1,1)),("Anexar à seleção",()=>AttachScript(item.Data)),
                ("Compilar",CompileScripts),(UsageMenuLabel,()=>ShowSceneUses(item.Kind,item.Id)),("Gerenciar arquivo…",()=>ManageAsset(item.Id)),("Exportar para IDE…",ExportScriptWorkspace)]); break;
            case "scenes": SceneActions(item.Data); break;
            case "animation": MenuAt([("Linha do tempo…", OpenAnimation), ("Controlador de animação…", OpenStateMachine)]); break;
            case "textures":
                MenuAt([("Editor de sprites…",()=>OpenSprite(item.Id)),("Criar objeto",()=>UseAsset(item.Data)),
                    (UsageMenuLabel,()=>ShowSceneUses(item.Kind,item.Id)),("Gerenciar textura…",()=>ManageAsset(item.Id)),("Importar…",ImportFile)]); break;
            case "models":
                MenuAt([("Criar objeto",()=>UseAsset(item.Data)),("Modelagem 3D…",OpenModeling),
                (UsageMenuLabel,()=>ShowSceneUses(item.Kind,item.Id)),("Prévia e referências…",()=>ManageAsset(item.Id)),("Importar…",ImportFile)]); break;
            case "audio":
                MenuAt([("Criar objeto", () => UseAsset(item.Data)), (UsageMenuLabel, () => ShowSceneUses(item.Kind, item.Id)), ("Prévia e referências…", () => ManageAsset(item.Id)), ("Importar…", ImportFile)]); break;
            default: MenuAt([("Abrir", () => OpenEntry(item))]); break;
        }
    }
    void AttachScript(JsonObject file) => AttachToObjects(file, SelectedObjects.ToArray());
    void AttachToObjects(JsonObject file, JsonObject[] targets)
    {
        if (!CanEdit || file.Root != project) return;
        if (targets.Length == 0) { Log("Selecione um objeto para anexar o script.", true); return; }
        try
        {
            var plans = targets.Select(e => PlanAttachment(e, file.S("id"))).ToArray();
            Change(() =>
            {
                foreach (var plan in plans) plan.Apply(scene);
                expanded.Add("components"); materialId = "";
            });
        }
        catch (InvalidDataException ex) { Log(ex.Message, true); }
    }
    void DropAsset(ProjectEntry item, Point end, bool complete)
    {
        dragFile = complete ? "" : item.Id;
        if (item.Kind == "scripts" && DropScriptOnInspector(item, end, complete)) return;
        if (!complete) { bottom.Cursor = Cursors.SizeAll; return; }
        bottom.Cursor = Cursors.Default; var screen = bottom.PointToScreen(end);
        var p = view.PointToClient(screen);
        bool inside = view.ClientRectangle.Contains(p);
        string? hit = null;
        if (inside && gpu != null) hit = gpu.Pick(p.X, p.Y);
        if (left.Visible && HierarchyObjectAt(left.PointToClient(screen)) is string treeHit) hit = treeHit;
        if (!inside && hit == null && !(right.Visible && right.ClientRectangle.Contains(right.PointToClient(screen)))) return;
        if (!string.IsNullOrEmpty(hit) && !selection.Contains(hit)) PickEntity(hit);
        if (item.Kind == "scripts") { AttachScript(item.Data); return; }
        if (item.Kind == "materials") { ApplyMaterial(item.Id); return; }
        if (item.Kind == "textures" && ActiveEntity?["mesh"] is JsonObject mesh && hit != null)
        {
            Change(() => { mesh.Remove("material"); mesh["asset"] = item.Id; }); return;
        }
        OpenEntry(item);
    }


}
