// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    enum SearchGroup { All, Hierarchy, Project, Commands, Components, Recent }
    sealed record SearchEntry(SearchGroup Group, string Id, string Name, string Icon, string Type, string Path,
        string Keywords, string Verb, Action Open, Action? Reveal = null, string Shortcut = "",
        ProjectEntry? File = null, JsonObject? Entity = null);

    // Só IDs são lembrados. Os resultados e as ações são recriados a partir do projeto
    // atual para que desfazer, trocar de cena e renomear não deixem referências antigas.
    readonly List<string> recentSearch = [];
    void QuickFind()
    {
        if (!CanEdit) return;
        using var dialog = new SearchWindow(this);
        if (dialog.ShowDialog(this) == DialogResult.OK && dialog.Choice is { } entry && CanEdit)
            RunSearchEntry(entry, dialog.Reveal);
    }
    void RunSearchEntry(SearchEntry entry, bool reveal)
    {
        if (reveal && entry.Reveal == null) return;
        recentSearch.Remove(entry.Id);
        recentSearch.Insert(0, entry.Id);
        if (recentSearch.Count > 24) recentSearch.RemoveAt(24);
        if (reveal) entry.Reveal!(); else entry.Open();
    }

    void LocateObject(string id, bool frame)
    {
        RestoreDock(left);
        if (!showHierarchy || immersive)
        {
            immersive = false; showHierarchy = true; LayoutEditor();
        }
        PickEntity(id); RevealInHierarchy();
        if (frame) { ViewTab(false); FocusSelection(); view.Focus(); }
    }
    void LocateAsset(ProjectEntry item)
    {
        RestoreDock(bottom);
        if (immersive) { immersive = false; LayoutEditor(); }
        BrowseToEntry(item); bottom.Focus(); bottom.Invalidate();
    }
    void InspectAsset(ProjectEntry item)
    {
        // Localizar nunca aplica um material nem instancia um prefab na seleção.
        switch (item.Kind)
        {
            case "materials": LocateAsset(item); break;
            case "models": case "textures": case "audio": ManageAsset(item.Id); break;
            case "prefabs": PrefabAssetMenu(item.Id); break;
            default: OpenEntry(item); break;
        }
    }

    List<SearchEntry> SearchIndex()
    {
        var all = new List<SearchEntry>();
        void Command(string id, string title, string icon, string group, string keywords, Action action, string hint = "")
        {
            all.Add(new(SearchGroup.Commands, "cmd/" + id, title, icon, "Comando", group + "  /  " + title,
                keywords, "Executar", action, Shortcut: hint));
        }
        foreach (var cmd in ShortcutMap.All)
        {
            if (cmd.Id is "quick" or "playAlt" or "pause" or "step" or "redoAlt" or "delete" or "paste") continue;
            if (cmd.SelectionSlot != null || cmd.Id is "focusConsole" or "vertexHold") continue;
            if (cmd.Id == "createChild" && (selection.Count != 1 || inspectHierarchy)) continue;
            if (cmd.Id == "lockBranch" && (selection.Count == 0 || inspectHierarchy)) continue;
            if (cmd.Id is "pasteChild" or "pasteChildLocal" && (hierarchyClipboard == null || selection.Count != 1 || inspectHierarchy)) continue;
            if (cmd.Id is "emptyParent" or "toRoot" && (selection.Count == 0 || inspectHierarchy)) continue;
            if (cmd.Id == "defaultParent" && (selection.Count != 1 || selected == DefaultParent || inspectHierarchy)) continue;
            if (cmd.Id == "clearParent" && DefaultParent == "") continue;
            if (cmd.Id == "undo" && undo.Count == 0 || cmd.Id == "redo" && redo.Count == 0) continue;
            if (cmd.Id is "duplicate" or "copy" or "rename" or "frame" or "component" && ActiveEntity == null) continue;
            if (cmd.Id is "gridAlign" or "gridOptions" or "gridToggle" or "vertexMode" && !EditingView) continue;
            if (cmd.Id == "bookmarks" ? !CanUseSceneBookmarks : cmd.Group == "Cena" && cmd.Default != Keys.None && !EditingView) continue;
            var (icon, aliases) = cmd.Id switch
            {
                "new" => ("scene", "new scene nova cena"),
                "save" or "saveAs" => ("save", "save project"),
                "open" => ("open", "open project"),
                "settings" => ("settings", "project settings preferencias"),
                "play" => ("play", "play jogar"),
                "export" => ("export", "build profiles player"),
                "shader" => ("material", "materiais shader graph grafos"),
                "compile" => ("script", "build scripts compilar"),
                "vertexMode" => ("grid", "vertex snap encaixar vértices"),
                "gridAlign" => ("grid", "push to grid alinhar seleção ajustar grade"),
                "gridOptions" => ("grid", "grid and snap align to grid incremento eixos"),
                "gridToggle" => ("grid", "toggle snapping ímã"),
                "frame" => ("target", "frame selected foco"),
                "camera" => ("camera", "align with view"),
                "bookmarks" => ("star", "camera bookmarks enquadramentos salvos"),
                "createEmpty" => ("plus", "create empty"),
                "createChild" => ("hierarchy", "create empty child"),
                "visibility" => ("eye", "hide show visibility visibilidade"),
                "isolate" => ("isolate", "isolar isolation sair"),
                "lockBranch" => ("lock", "lock unlock picking desbloquear"),
                "invertSelection" => ("hierarchy", "invert selection"),
                "clearSelection" => ("hierarchy", "deselect all desmarcar tudo"),
                "selectChildren" => ("hierarchy", "select children descendentes"),
                "selectPrefabRoot" => ("prefab", "select prefab root"),
                "previousSelection" => ("hierarchy", "previous selection voltar"),
                "nextSelection" => ("hierarchy", "next selection avançar"),
                "selectionSets" => ("star", "selection sets seleções salvas guardar recuperar"),
                "emptyParent" => ("hierarchy", "create empty parent agrupar"),
                "defaultParent" or "clearParent" => ("pin", "default parent fixar"),
                "toRoot" => ("hierarchy", "unparent remover pai raiz"),
                "pasteChild" or "pasteChildLocal" => ("hierarchy", "paste as child"),
                "rename" => ("hierarchy", "rename renomear em lote numeração"),
                "component" => ("plus", "add component"),
                "guide" => ("book", "guia manual somnium"),
                "animation" or "states" => ("animation", "animator animation"),
                "director" => ("animation", "timeline"),
                "physics" => ("collider", "physics navigation"),
                "volumes" => ("image", "post processing volume"),
                "audio" => ("sound", "audio mixer"),
                "monitor" or "workshop" or "componentTemplates" => ("script", "scripts C#"),
                "layers" => ("layers", "layers"),
                "ui" => ("ui", "canvas"),
                "model" => ("mesh", "modeling"),
                "undo" or "redo" or "grid" or "move" or "rotate" or "scale" => (cmd.Id, cmd.Id),
                _ => (cmd.Group == "Cena" ? "scene" : "settings", cmd.Id)
            };
            var label = cmd.Id == "rename" && selection.Count > 1 ? "Renomear em lote…" : cmd.Name;
            Command(cmd.Id, label, icon, cmd.Group, aliases, () => ExecuteShortcut(cmd), ShortcutMap.KeyName(shortcuts[cmd.Id]));
        }
        if (CanUseSceneBookmarks) Command("saveView", "Salvar enquadramento", "camera", "Cena", "bookmark camera", SaveSceneBookmark);
        Command("saveTree", "Salvar em pasta", "folder", "Arquivo", "arquivos", ExportTree);
        Command("saveTemplate", "Salvar como modelo", "save", "Arquivo", "template", SaveAsTemplate);
        Command("folder", "Mostrar no Explorador", "open", "Arquivo", "show in explorer", OpenCurrentDirectory);
        Command("recovery", "Recuperar versão", "history", "Arquivo", "recovery", ShowRecovery);
        Command("keys", "Atalhos de teclado", "settings", "Editar", "shortcuts", EditShortcuts);
        Command("create", "Criar objeto", "plus", "GameObject", "create object", CreateMenu);
        Command("duplicateScene", "Duplicar cena", "scene", "Cena", "duplicate scene", () => DuplicateScene(scene));
        Command("skybox", "Skybox e sol direcional", "sun", "Cena", "iluminação lighting directional light sky", SolarMenu);
        Command("prefabs", "Prefabs", "prefab", "Recursos", "prefabs", PrefabMenu);
        Command("import", "Importar da Unity", "package", "Recursos", ".unitypackage .unity .prefab .mat .fbx", ImportTextScene);
        Command("newScript", "Novo script C#", "script", "Recursos", "create script", NewScript);
        Command("openCode", "Abrir projeto no VS Code", "script", "Scripts", "IDE Visual Studio Code vscode C#", OpenCodeFolder);
        Command("syncCode", "Revisar alterações do VS Code", "script", "Scripts", "sincronizar importar vscode C#", ReviewCode);
        Command("codeEditor", "Editor de scripts", "settings", "Scripts", "preferências IDE externo interno Code.exe", ScriptEditorMenu);
        Command("newMaterial", "Novo material", "material", "Recursos", "create material", NewMaterial);
        Command("console", "Console", "console", "Janela", "logs avisos erros", () => OptionalShortcut("focusConsole"), ShortcutMap.KeyName(shortcuts["focusConsole"]));
        Command("split", "Dividir área de trabalho", "layout", "Janela", "layout cena jogo split", SplitMenu);
        if (CanToggleInspectorDebug)
            Command("inspectorDebug", inspectorDebug ? "Inspetor normal" : "Inspetor de depuração", "inspect", "Janela",
                "inspector debug dados valores serializados", ToggleInspectorDebug);
        if (SelectedUsageTarget() is { } usage)
            Command("references", UsageMenuLabel, "hierarchy", "Recursos", "find references in scene usos " + usage.Name,
                () => ShowSceneUses(usage));
        Command("layout", "Layout", "layout", "Janela", "painéis", LayoutMenu);
        if (project.A("editorTools").ToJsonString() == toolFingerprint)
            foreach (var path in extensionPaths)
                Command("extension/" + path, path, "script", "Extensões", "C# extensão", () => OpenWorkshop(path));

        if (ActiveEntity is JsonObject subject)
            foreach (var option in AvailableComponents(subject).Where(o => o.Block == null))
                all.Add(new(SearchGroup.Components, "add/" + option.Id, option.Title, option.Icon,
                    option.Alias == "" ? option.Group : option.Alias, "Adicionar  /  " + option.Group + "  /  " + option.Title,
                    option.Keywords + " " + option.Alias + " " + option.Group + " adicionar", "Adicionar", option.Run));

        all.AddRange(folders.SelectMany(f => Entries(f.Id)).Select(AssetSearchItem));
        all.AddRange(SceneSearchItems());
        return all;
    }
    SearchEntry AssetSearchItem(ProjectEntry file)
    {
        var type = browserTypes.First(t => t.Id == file.Kind);
        string verb = file.Kind switch
        {
            "materials" => "Selecionar", "prefabs" => "Opções do prefab",
            "models" or "textures" or "audio" => "Gerenciar", _ => "Abrir"
        };
        return new(SearchGroup.Project, $"asset/{file.Kind}/{file.Id}", file.Label, file.Symbol, type.Title,
            DisplayPath(file), type.Token + " " + string.Join(" ", type.Aliases), verb, () => InspectAsset(file),
            () => LocateAsset(file), File: file);
    }
    IEnumerable<SearchEntry> SceneSearchItems()
    {
        var entities = scene.Objects("entities").ToDictionary(e => e.S("id"));
        var scripts = project.Objects("scripts").ToDictionary(e => e.S("id"), e => e.S("name"));
        foreach (var (id, entity) in entities)
        {
            var parts = new List<string> { entity.S("name") };
            var node = entity;
            while (parts.Count < 64 && entities.TryGetValue(node.S("parent"), out node)) parts.Add(node.S("name"));
            parts.Add(scene.S("name")); parts.Reverse();
            var aliases = entity.Where(t => t.Value is JsonObject).Select(t => InspectorTitle(t.Key, t.Value!))
                .Concat(entity.Objects("components").Select(c => scripts.GetValueOrDefault(c.S("script"), "")));
            string keywords = entity.S("tag") + " " + LayerName(LayerIndex(entity)) + " " + string.Join(' ', aliases);
            yield return new(SearchGroup.Hierarchy, $"obj/{scene.S("id")}/{id}", entity.S("name"), ObjectSymbol(entity), "Objeto",
                string.Join(" / ", parts), keywords, "Enquadrar", () => LocateObject(id, true),
                () => LocateObject(id, false), Entity: entity);
        }
    }
}
