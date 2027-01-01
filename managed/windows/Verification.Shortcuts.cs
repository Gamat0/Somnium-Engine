// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    static void VerifyShortcutProfiles(string path, Action<bool, string> check)
    {
        const Keys ctrl = Keys.Control, shift = Keys.Shift, alt = Keys.Alt;
        File.WriteAllText(path, JsonSerializer.Serialize(new { play = (int)(ctrl | Keys.F12), save = 0 }));
        var original = ShortcutMap.Load(path);
        var map = original.Clone();
        check(!map.Unity && map["play"] == (ctrl | Keys.F12) && map["save"] == Keys.None,
            "Ler perfil anterior com tecla personalizada e comando removido");
        map.Unity = true;
        for (int slot = 0; slot < 10; slot++)
        {
            Keys digit = Keys.D0 + slot;
            var load = map.Find(ctrl | shift | digit);
            var store = map.Find(ctrl | alt | digit);
            check(load?.SelectionSlot == slot && !load.StoresSelection && store?.SelectionSlot == slot && store.StoresSelection &&
                original.Find(ctrl | shift | digit)?.StoresSelection == true && original.Find(ctrl | digit)?.StoresSelection == false,
                $"Separar recuperação e gravação no conjunto {slot} dos dois perfis");
        }
        string[] panels = ["focusScene", "focusGame", "focusInspector", "focusHierarchy", "focusProject"];
        check(panels.Select((id, i) => map.Find(ctrl | (Keys.D1 + i))?.Id == id).All(ok => ok) &&
            map.Find(ctrl | shift | Keys.C)?.Id == "focusConsole" && map.Find(ctrl | Keys.B)?.Id == "bookmarks",
            "Focar os painéis e preservar os favoritos de câmera");
        Keys play = ctrl | Keys.P;
        check(map.Find(play)?.Id == "play" && map.Find(play | shift)?.Id == "pause" &&
            map.Find(play | alt)?.Id == "step" && map.Find(play | shift | alt) == null &&
            map.Menu("F5") == "Ctrl+P", "Reprodução exige combinação exata e atualiza o menu");
        bool blocked = false;
        try { map.Assign("logic", ctrl | shift | Keys.D1); }
        catch (InvalidDataException) { blocked = true; }
        check(blocked && map.Find(ctrl | shift | Keys.D1)?.Id == "recallSet1", "Recusar colisão sem troca explícita");
        map.Assign("play", ctrl | Keys.F10);
        map.Save(path);
        map = ShortcutMap.Load(path).Clone();
        check(map.Unity && map["play"] == (ctrl | Keys.F10) && map.Find(play) == null, "Reabrir perfil Unity editado");
        map.ResetCurrent();
        map.Unity = false;
        map.Save(path);
        map = ShortcutMap.Load(path);
        check(!map.Unity && ShortcutMap.All.All(x => map[x.Id] == original[x.Id]), "Retornar ao perfil local sem perder alterações");
        map.Unity = true;
        check(map["play"] == play, "Restaurar só o perfil escolhido");
    }

    void VerifySelectionCommands(Action<bool, string> check)
    {
        if (test == null) throw new InvalidOperationException("Use um perfil isolado.");
        var prior = shortcuts;
        var data = Read(Library("space.somnium"));
        data["id"] = Id();
        var level = data.Item("scenes", data.S("start")) ?? data.Objects("scenes").First();
        string Add(string name, string parent = "")
        {
            var item = Catalog["entity"]!.DeepClone().AsObject();
            item["id"] = Id(); item["name"] = name; item["parent"] = parent;
            level.A("entities").Add(item);
            return item.S("id");
        }
        string root = Add("Arco"), child = Add("Porta", root), leaf = Add("Trinco", child), other = Add("Muro");
        LoadProject(data); ViewTab(false);
        treeById[root]["prefab"] = Id();
        var original = project.ToJsonString();
        const Keys ctrl = Keys.Control, shift = Keys.Shift;
        bool Key(Keys key) => EditorKeys(new KeyEventArgs(key));
        try
        {
            shortcuts = new ShortcutMap { Unity = true };
            using (var dialog = new ShortcutDialog(shortcuts))
            {
                dialog.StartPosition = FormStartPosition.Manual;
                dialog.Location = new Point(-16000, -16000);
                dialog.Show(this);
                var profiles = dialog.Controls.OfType<ComboBox>().Single();
                profiles.SelectedIndex = 0;
                dialog.Edited.Assign("play", ctrl | Keys.F12);
                profiles.SelectedIndex = 1;
                check(dialog.Edited.Unity && dialog.Edited["play"] == (ctrl | Keys.P) &&
                    dialog.Controls.OfType<Label>().Any(label => label.Text.Contains("Recuperar Ctrl+Shift+0")),
                    "Janela mostra recuperação e gravação do perfil escolhido");
                using var image = new Bitmap(dialog.Width, dialog.Height);
                dialog.DrawToBitmap(image, new Rectangle(Point.Empty, dialog.Size));
                image.Save(Path.Combine(test!, "atalhos-unity.png"), ImageFormat.Png);
                profiles.SelectedIndex = 0;
                check(dialog.Edited["play"] == (ctrl | Keys.F12) && shortcuts.Unity, "Prévia dos perfis preserva as edições sem ativá-las");
                dialog.Close();
            }
            ViewTab(false);
            PickEntity(root);
            folded.Add(root); RebuildTree();
            int start = undo.Count;
            check(Key(shift | Keys.C) && selection.SequenceEqual([root, child, leaf]) && selected == root &&
                undo.Count == start + 1, "Selecionar filhos inclui descendentes recolhidos em uma etapa");
            check(Key(ctrl | Keys.Z) && selection.SequenceEqual([root]) && Key(ctrl | Keys.Y) &&
                selection.SequenceEqual([root, child, leaf]), "Desfazer e refazer o ramo inteiro");
            PickManyFromViewport([leaf, child], false);
            check(Key(ctrl | shift | Keys.R) && selection.SequenceEqual([root]) &&
                Key(ctrl | Keys.Z) && selection.SequenceEqual([leaf, child]), "Uma raiz por instância e volta à ordem dos cliques");
            PickEntity(other);
            check(Key(ctrl | shift | Keys.OemOpenBrackets) && selection.SequenceEqual([leaf, child]) &&
                Key(ctrl | shift | Keys.OemCloseBrackets) && selected == other, "Anterior e próxima percorrem seleções de objetos");
            search.Focus();
            check(search.Focused && !Key(shift | Keys.D) && !Key(ctrl | Keys.I) && selected == other,
                "Digitar na busca não altera a seleção");
            view.Focus();
            var inverse = hierarchy.Select(row => row.obj.S("id")).Where(key => key != other).ToArray();
            check(Key(ctrl | Keys.I) && selection.SequenceEqual(inverse) && Key(ctrl | Keys.Z) &&
                selection.SequenceEqual([other]), "Inverter as linhas da hierarquia em um passo");
            check(Key(shift | Keys.D) && selection.Count == 0 && Key(ctrl | Keys.Z) && selected == other,
                "Limpar seleção e restaurar o ativo");
            check(Key(ctrl | Keys.Alt | Keys.D1), "Guardar seleção no perfil Unity");
            PickEntity(child);
            byte[] saved = File.ReadAllBytes(HierarchySetsPath());
            check(Key(ctrl | shift | Keys.D1) && selected == other && saved.SequenceEqual(File.ReadAllBytes(HierarchySetsPath())),
                "Ctrl+Shift+1 recupera sem substituir o conjunto em disco");
            check(Key(ctrl | Keys.D2) && previewGame && Key(ctrl | Keys.D1) && !previewGame &&
                Key(ctrl | Keys.D3) && right.ContainsFocus && Key(ctrl | Keys.D4) && left.ContainsFocus &&
                Key(ctrl | Keys.D5) && tab == 1 && bottom.ContainsFocus && Key(ctrl | shift | Keys.C) && tab == 2,
                "Focar as cinco abas e o Console pelo perfil Unity");
            ViewTab(false); PickEntity(root);
            check(Key(Keys.H) && invisibleTree.IsSupersetOf([root, child, leaf]) && !invisibleTree.Contains(other),
                "H oculta o ramo sem ocultar o vizinho");
            check(Key(shift | Keys.H) && !invisibleTree.Contains(root) && invisibleTree.Contains(other) &&
                Key(shift | Keys.H) && invisibleTree.Contains(root) && !invisibleTree.Contains(other) &&
                Key(Keys.H) && !invisibleTree.Contains(leaf), "Isolar e retornar à visibilidade original");
            check(project.ToJsonString() == original, "Comandos de seleção e visibilidade preservam o documento");
            check(Key(Keys.L) && new[] { root, child, leaf }.All(id => treeById[id].B("locked")) &&
                !treeById[other].B("locked") && Key(ctrl | Keys.Z) && project.ToJsonString() == original,
                "Bloquear o ramo sem alterar o vizinho e desfazer em uma etapa");
            PickEntity(other);
            void Click(string id, string key)
            {
                var (title, run) = EditEntries().Concat(ObjectEntries()).Single(x => x.Item1.EndsWith("\t@" + id, StringComparison.Ordinal));
                using var item = CommandItem(title, run);
                Expect(item.ShortcutKeyDisplayString == key, "Atalho de menu " + id);
                item.PerformClick();
            }
            Click("clearSelection", "Shift+D");
            check(selection.Count == 0 && Key(ctrl | Keys.Z) && selected == other, "Limpar pelo menu Editar e desfazer");
            Click("createChild", "Alt+Shift+N");
            check(ActiveEntity.S("parent") == other && Key(ctrl | Keys.Z) && selected == other, "Criar filho pelo menu e desfazer");
            var repeat = Message.Create(Handle, 0x100, (IntPtr)Keys.N, (IntPtr)(1 << 30));
            check(ProcessCmdKey(ref repeat, ctrl | shift | Keys.N) && ProcessCmdKey(ref repeat, Keys.L) &&
                project.ToJsonString() == original, "Segurar a tecla não repete criação nem bloqueio");
            check(Key(ctrl | shift | Keys.N) && selected != other && ActiveEntity.S("parent") == "" &&
                Key(ctrl | Keys.Z) && selected == other && project.ToJsonString() == original, "Criar vazio e desfazer no perfil Unity");
            check(Key(Keys.Alt | shift | Keys.N) && ActiveEntity.S("parent") == other && Key(ctrl | Keys.Z) &&
                selected == other && project.ToJsonString() == original, "Criar filho vazio e desfazer no perfil Unity");
            search.Focus();
            check(search.Focused && !Key(Keys.H) && !Key(Keys.L) && !Key(ctrl | shift | Keys.N) &&
                hiddenObjects.Count == 0 && project.ToJsonString() == original, "Texto não despacha comandos do ramo");
            view.Focus();
            shortcuts.Unity = false;
            check(!Key(ctrl | shift | Keys.N) && !Key(Keys.H) && !Key(shift | Keys.H) && !Key(Keys.L),
                "Fora da Hierarquia, preservar o teclado padrão da Somnium");
            left.Focus();
            check(Key(ctrl | shift | Keys.N) && ActiveEntity.S("parent") == other && Key(ctrl | Keys.Z) &&
                project.ToJsonString() == original, "Ctrl+Shift+N ainda cria um filho na Hierarquia da Somnium");
            shortcuts.Assign("visibility", Keys.Control | Keys.H);
            check(!HierarchyKey(Keys.H) && Key(ctrl | Keys.H) && invisibleTree.Contains(other) && Key(ctrl | Keys.H) &&
                shortcuts.Menu("@visibility") == "Ctrl+H", "Remapear visibilidade libera H e atualiza o menu");
            shortcuts.Unity = true;
            using var searchWindow = new SearchWindow(this);
            searchWindow.Show(this);
            searchWindow.query.Text = ">invert selection";
            check(searchWindow.results.Any(x => x.Id == "cmd/invertSelection" && x.Shortcut == "Ctrl+I"),
                "Busca rápida encontra o comando por nome da Unity e exibe a tecla resolvida");
            searchWindow.Close();
        }
        finally { shortcuts = prior; view.Focus(); }
    }
}
