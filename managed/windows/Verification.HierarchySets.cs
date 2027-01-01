// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    sealed partial class HierarchySetPalette
    {
        internal void VerifyPalette(Action<bool, string> check, string folder)
        {
            void Key(Keys key)
            {
                Message msg = default;
                Expect(ProcessCmdKey(ref msg, key), "Tecla da paleta de conjuntos " + key);
            }
            void Paint(bool save = false)
            {
                using var image = new Bitmap(panel.Width, panel.Height);
                panel.DrawToBitmap(image, panel.ClientRectangle);
                if (save) image.Save(Path.Combine(folder, "editor-conjuntos-selecao.png"), ImageFormat.Png);
            }
            void Click(string tip)
            {
                Paint();
                var rect = panel.Targets.Last(t => t.Tip == tip && t.Click != null).Area;
                panel.Exercise(new(rect.Left + rect.Width / 2, rect.Top + rect.Height / 2));
            }

            Click("Guardar na posição 1");
            nameBox.Text = "   "; Key(Keys.Enter);
            check(!Browsing && notice != "" && Current == null, "Recusar nome vazio sem guardar a seleção");
            nameBox.Text = "  Luzes  "; Key(Keys.Enter);
            check(Browsing && Current?.Name == "Luzes" && counts[1] == 2, "Guardar dois objetos em uma posição com nome");
            Key(Keys.F2); nameBox.Text = "Luzes do palco"; Key(Keys.Enter);
            var savedSet = Current;
            Key(Keys.Control | Keys.S); Key(Keys.Escape);
            Key(Keys.Delete); Key(Keys.Escape);
            check(Current == savedSet && Current?.Name == "Luzes do palco", "Esc cancela substituir e limpar o conjunto renomeado");
            Key(Keys.End); Key(Keys.Control | Keys.S); nameBox.Text = "Reserva"; Key(Keys.Enter);
            check(slot == 0 && counts[0] == 2, "A décima posição corresponde à tecla zero");
            Click("Limpar posição   Del"); Key(Keys.Enter);
            check(Current == null && counts[0] == 0 && counts[1] == 2, "Limpar só a posição confirmada");
            Key(Keys.Home); Paint(true); Key(Keys.D1);
        }
    }

    void VerifyHierarchySets(Action<bool, string> check)
    {
        if (test == null) throw new InvalidOperationException("Use o perfil isolado de verificação.");
        var data = Read(Library("space.somnium"));
        string projectId = Id(), otherScene = Id();
        data["id"] = projectId;
        var level = data.Item("scenes", data.S("start")) ?? data.Objects("scenes").First();
        string Add(string name, string parent = "")
        {
            var entity = Catalog["entity"]!.DeepClone().AsObject();
            entity["id"] = Id(); entity["name"] = name; entity["parent"] = parent;
            level.A("entities").Add(entity);
            return entity.S("id");
        }
        string leftRig = Add("Suporte esquerdo"), rightRig = Add("Suporte direito");
        string main = Add("Luz principal", leftRig), rim = Add("Luz de recorte", rightRig);
        var other = level.DeepClone().AsObject();
        other["id"] = otherScene;
        data.A("scenes").Add(other);
        LoadProject(data);
        string sceneId = scene.S("id"), path = HierarchySetsPath(), original = project.ToJsonString();
        LocalSets ReadSets() => OpenHierarchySets() ?? throw new InvalidOperationException("Conjuntos indisponíveis no teste.");
        try
        {
            var bindings = shortcuts.Clone();
            bindings.Assign("saveSet3", Keys.Control | Keys.Alt | Keys.F8, true);
            bindings.Assign("recallSet3", Keys.Control | Keys.Alt | Keys.F9, true);
            bool Dispatch(Keys key) => bindings.Find(key) is { } command && ExecuteShortcut(command);
            PickEntity(rightRig);
            check(Dispatch(Keys.Control | Keys.Alt | Keys.F8), "Guardar um conjunto pelo comando remapeado");
            PickEntity(main); SaveHierarchySet(2);
            check(Dispatch(Keys.Control | Keys.Alt | Keys.F9) && selected == rightRig,
                "O atalho personalizado recupera a posição original");
            PickManyFromViewport([main, rim], false); selectionAnchor = main;
            int beforeSet = undo.Count;
            using (var palette = new HierarchySetPalette(this, ReadSets()))
            {
                palette.Show(this); palette.VerifyPalette(check, test);
            }
            var first = ReadSets();
            check(first.Data.Slots[1]?.Name == "Luzes do palco" && first.Data.Slots[0] == null,
                "Nomes e posições dos conjuntos persistem no perfil de testes");
            PickEntity(leftRig); folded.UnionWith([leftRig, rightRig]);
            ToggleTreeVisibility(main); showHidden = false; search.Text = "Suporte";
            RecallHierarchySet(1);
            check(selected == rim && selectionAnchor == main && SelectedIds.SequenceEqual([main, rim]) &&
                search.Text == "" && hierarchy.Count(row => selection.Contains(row.obj.S("id"))) == 2 && hiddenObjects.Contains(main),
                "Recuperar o ativo e a âncora abre ambos os ramos sem tornar o objeto visível na Cena");
            RevealObjects();
            PickEntity(""); SaveHierarchySet(1);
            check(ReadSets().Data.Slots[1]?.Members.Length == 2 && project.ToJsonString() == original && undo.Count == beforeSet && redo.Count == 0,
                "A seleção vazia não sobrescreve conjuntos e o projeto fica sem alterações");
            SelectScene(otherScene); PickEntity(rightRig); RecallHierarchySet(1);
            check(selected == rightRig && ReadSets().Data.Slots.All(set => set == null) &&
                WriteHierarchySet(first, 1, SetAction.Clear) != "", "Isolar cenas com IDs de objetos iguais e recusar paleta antiga");
            SelectScene(sceneId); project["id"] = Id();
            check(ReadSets().Data.Slots.All(set => set == null), "Outro projeto com a mesma cena começa sem conjuntos");
            project["id"] = projectId;
            PickEntity(rim); DeleteObject(); RecallHierarchySet(1);
            check(selection.SetEquals([main]) && selected == main && message.Contains("1 ausente"),
                "Quando o ativo foi excluído, selecionar o membro restante e informar a ausência");
            PickEntity(main); DeleteObject(); PickEntity(leftRig); RecallHierarchySet(1);
            check(selected == leftRig && selection.SetEquals([leftRig]), "Conjunto sem membros disponíveis preserva a seleção atual");
            History(false); History(false); RecallHierarchySet(1);
            check(selected == rim && selection.SetEquals([main, rim]) && redo.Count == 2,
                "Desfazer as exclusões recupera o conjunto completo sem perder o refazer");
            PickEntity(main); SaveHierarchySet(1);
            var updated = ReadSets().Data.Slots[1];
            check(updated?.Name == "Luzes do palco" && updated.Members.SequenceEqual([main]),
                "O atalho atualiza os membros sem trocar o nome escolhido");
            check(WriteHierarchySet(first, 1, SetAction.Clear) != "" && ReadSets().Data.Slots[1] != null,
                "Uma paleta desatualizada não sobrescreve a edição feita em outra janela");
            File.WriteAllText(path, "{");
            SaveHierarchySet(1); RecallHierarchySet(1);
            check(File.ReadAllText(path) == "{" && selected == main, "Preservar o arquivo local ilegível e a seleção atual");
            var invalid = first.Data with { Slots = new HierarchySet?[SetSlotCount] };
            invalid.Slots[1] = new("Corrompido", main, main, [main, main]);
            File.WriteAllBytes(path, JsonSerializer.SerializeToUtf8Bytes(invalid));
            check(OpenHierarchySets() == null, "Recusar membros duplicados em arquivo de conjuntos");
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }
}
