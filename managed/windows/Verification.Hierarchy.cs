// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    void VerifyHierarchy(Action<bool, string> check)
    {
        LoadProject(Read(Library("space.somnium")));
        JsonObject Item(string id) => scene.Item("entities", id) ?? throw new InvalidDataException("Objeto ausente na hierarquia");
        string Make(string name, string type, string parent, Vector3 position)
        {
            CreateEntity(type);
            var obj = Item(selected);
            obj["name"] = name; obj["position"] = Coordinates(position); obj["parent"] = parent;
            return selected;
        }
        Matrix4x4 World(string id) => SceneData.Transform(Item(id)) * ParentWorld(Item(id));
        static bool Near(Matrix4x4 a, Matrix4x4 b)
        {
            for (int i = 0; i < 4; ++i)
                for (int j = 0; j < 4; ++j)
                    if (MathF.Abs(a[i, j] - b[i, j]) > .0002f) return false;
            return true;
        }
        string[] Children(string id) => scene.Objects("entities").Where(e => e.S("parent") == id).Select(e => e.S("id")).ToArray();
        Point Row(string id, int offset = TreeRow / 2)
        {
            int index = hierarchy.FindIndex(e => e.obj.S("id") == id);
            if (index < 0) throw new InvalidDataException("Linha ausente na hierarquia");
            return new(TreeWidth - 20, TreeBody + (index + 1) * TreeRow + offset - left.Offset);
        }
        void Paint()
        {
            using var b = new Bitmap(left.Width, left.Height);
            left.DrawToBitmap(b, left.ClientRectangle);
        }
        void Drag(string id, Point destination)
        {
            Paint();
            left.Exercise(Row(id), destination);
        }

        string stand = Make("Expositor", "empty", "", new(.25f, 0, 0));
        Item(stand)["rotation"] = Coordinates(new(0, 22, 0));
        string baseId = Make("Base", "box", stand, new(0, -.48f, 0));
        Item(baseId)["scale"] = Coordinates(new(4, .2f, 2));
        string pair = Make("Conjunto", "empty", stand, Vector3.Zero);
        string first = Make("Esfera do centro", "sphere", pair, new(0, .12f, 0));
        string second = Make("Esfera lateral", "sphere", pair, new(-1.15f, .12f, 0));
        string extra = Make("Detalhe", "box", "", new(1.35f, .13f, -.43f));
        Item(extra)["rotation"] = Coordinates(new(-10, 22, 4));
        Item(extra)["scale"] = Coordinates(new(.8f, .9f, .6f));
        Item(first)["mesh"]!["color"] = "#2FA7CC"; Item(second)["mesh"]!["color"] = "#DF704E";
        Item(extra)["mesh"]!["color"] = "#EAB552"; Item(baseId)["mesh"]!["color"] = "#404E69";
        RefreshEditor();
        PickEntity(extra);
        Paint();
        var source = Row(extra);
        check(HierarchyObjectAt(source) == extra && HierarchyObjectAt(new(8, source.Y)) == null &&
            HierarchyObjectAt(new(source.X, TreeBody + 4)) == null && HierarchyObjectAt(new(source.X, left.Height - 3)) == null,
            "Hierarquia e recursos compartilham os alvos sem atingir botões, cabeçalho ou rodapé");
        var pose = World(extra);
        int previous = undo.Count;
        DragToParent(extra, Row(pair), false);
        check(HierarchyKey(Keys.Escape) && currentDrop == null && Item(extra).S("parent") == "" && undo.Count == previous,
            "Esc cancela o arraste antes da gravação");
        Drag(extra, Row(pair));
        check(Children(pair).SequenceEqual([first, second, extra]) && Near(World(extra), pose) && undo.Count == previous + 1,
            "Arrastar no centro muda o pai com rotação e mantém a pose no mundo");
        string original = project.ToJsonString();
        Drag(extra, Row(first, 1));
        check(Children(pair).SequenceEqual([extra, first, second]) && Near(World(extra), pose), "Arrastar na borda superior muda a ordem dos irmãos");
        History(false);
        check(project.ToJsonString() == original && selected == extra, "Desfazer restaura a ordem e a seleção principal");
        History(true);
        check(Children(pair).SequenceEqual([extra, first, second]), "Refazer recupera a ordem na hierarquia");
        Drag(extra, Row(second, TreeRow - 2));
        check(project.ToJsonString() == original, "Arrastar na borda inferior restaura a ordem sem erro numérico");
        previous = undo.Count;
        Drag(extra, Row(second, TreeRow - 2));
        Drag(stand, Row(first));
        check(undo.Count == previous && project.ToJsonString() == original, "Recusar ciclos e movimentos sem efeito sem ocupar o histórico");
        PickEntity(first);
        HierarchyKey(Keys.Shift | Keys.Down);
        check(selection.SetEquals([first, second]) && selected == second && selectionAnchor == first,
            "Estender a seleção com Shift e seta mantém a âncora");
        HierarchyKey(Keys.Alt | Keys.Down);
        check(Children(pair).SequenceEqual([extra, first, second]) && selection.SetEquals([first, second]),
            "Mover vários irmãos em conjunto preserva a seleção e a ordem relativa");
        HierarchyKey(Keys.Alt | Keys.Up);
        check(Children(pair).SequenceEqual([first, second, extra]), "Subir os objetos selecionados com Alt e seta");
        PickEntity(pair); HierarchyKey(Keys.Left);
        check(folded.Contains(pair) && !hierarchy.Any(h => h.obj.S("id") == first), "Recolher um ramo com a seta esquerda");
        search.Text = "nome:Esfera";
        HierarchyKey(Keys.Down, true);
        check(hierarchy.Count == 2 && selected == first && !AllowTreeMove && selectionTrail.Contains("Conjunto"), "Localizar filhos recolhidos e navegar nos resultados sem mover objetos por engano");
        HierarchyKey(Keys.Right);
        check(search.Text == "" && !folded.Contains(pair) && hierarchy.Any(h => h.depth == 2 && h.obj.S("id") == first),
            "Voltar da busca para o objeto no ramo expandido");
        HierarchyKey(Keys.Left);
        check(selected == pair, "Navegar do filho para o pai");
        ToggleTreeBranch(stand, true);
        check(folded.Contains(stand) && folded.Contains(pair), "Recolher todos os descendentes do ramo");
        ToggleTreeBranch(stand, true);
        HierarchyKey(Keys.Right);
        check(selected == first && !folded.Contains(pair), "Entrar no primeiro filho de um grupo");
        PickEntity(pair); HierarchyKey(Keys.H);
        check(invisibleTree.IsSupersetOf([first, second, extra]) && !invisibleTree.Contains(stand), "Propagar visibilidade do pai aos filhos");
        PickEntity(first); HierarchyKey(Keys.Shift | Keys.H);
        DrawFrame();
        check(gpu!.Hidden.SetEquals(hiddenObjects) && invisibleTree.Contains(second) && invisibleTree.Contains(baseId) && !invisibleTree.Overlaps([stand, pair, first]),
            "Isolar a seleção preserva a cadeia de pais");
        HierarchyKey(Keys.Escape);
        check(isolationSnapshot == null && hiddenObjects.SetEquals([pair]) && invisibleTree.Contains(first) && project.ToJsonString() == original,
            "Sair do isolamento restaura a visibilidade sem alterar o projeto");
        HierarchyKey(Keys.H);
        check(hiddenObjects.Count == 0, "Revelar o filho também revela o pai oculto");

        PickEntity(pair);
        EditPrefab("Conjunto de formas", plan => { plan.Capture(pair, "Conjunto de formas"); return pair; });
        string reference = Item(first)["prefabLink"].S("root");
        Drag(second, Row(first, 1));
        check(reference == pair && Item(second)["prefabLink"].S("root") == pair && Item(first)["prefabLink"].S("root") == pair &&
            Children(pair).SequenceEqual([second, first, extra]), "Reordenar filhos de uma instância mantém os vínculos do prefab");
        DrawFrame(); PickEntity(pair); FocusSelection(); PickEntity(first);
        DrawFrame(); WindowShot("editor-hierarquia");
        PickEntity(pair);
        pose = World(first);
        Drag(pair, new(TreeWidth - 20, TreeBody + 8));
        check(Item(pair).S("parent") == "" && Near(World(first), pose) && Item(first)["prefabLink"].S("root") == pair,
            "Mover a instância para a raiz mantém os filhos e a pose");
        original = project.ToJsonString();
        HierarchyKey(Keys.Control | Keys.Shift | Keys.N);
        check(Item(selected).S("parent") == pair && Near(World(selected), World(pair)), "Criar um filho vazio na origem local do pai");
        History(false);
        check(project.ToJsonString() == original && selected == pair, "Desfazer a criação do filho em um passo preserva o prefab");
        SelectHierarchyBranch();
        check(selection.SetEquals([pair, first, second, extra]) && selected == pair, "Selecionar um ramo completo mantendo a raiz como principal");
        PickEntity(pair);
        Item(pair)["locked"] = true;
        previous = undo.Count;
        Drag(pair, Row(stand));
        check(Item(pair).S("parent") == "" && undo.Count == previous, "Recusar arraste de um objeto bloqueado");
        Item(pair)["locked"] = false;
        foreach (float pitch in new[] { 90f, -89.99f })
        {
            var nearPole = Make("Quarto de volta", "empty", "", Vector3.Zero);
            Item(nearPole)["rotation"] = Coordinates(new(pitch, 26, 31));
            var before = World(nearPole);
            ParentTo(stand);
            check(Near(World(nearPole), before), $"Preservar a orientação de {pitch} graus ao mudar de pai");
        }
        var rigid = Make("Corpo", "box", "", Vector3.Zero);
        Item(rigid)["collider"] = Catalog["defaults"]!["collider"]!.DeepClone();
        RefreshEditor();
        previous = undo.Count;
        Drag(rigid, Row(stand));
        check(Item(rigid).S("parent") == "" && undo.Count == previous, "Manter o corpo físico na raiz");
        PickEntity(pair);
        Item(baseId)["rotation"] = Coordinates(new(23, -7, 15));
        bool rejected = false;
        try { ParentTo(baseId); } catch (InvalidDataException) { rejected = true; }
        check(rejected && Item(pair).S("parent") == "" && undo.Count == previous, "Recusar mudança de pai que deformaria a malha");
        for (int i = 0; i < TreeHeight / TreeRow + 2; i++)
        {
            var obj = Catalog["entity"]!.DeepClone().AsObject();
            obj["id"] = Id(); scene.A("entities").Add(obj);
        }
        string last = scene.Objects("entities").Last().S("id");
        RebuildTree(); HierarchyKey(Keys.Control | Keys.Home);
        check(selected == hierarchy.First().obj.S("id"), "Atalho para o primeiro objeto da árvore");
        HierarchyKey(Keys.Control | Keys.End); Paint();
        check(left.Offset > 0 && HierarchyObjectAt(Row(last)) == last && HierarchyObjectAt(new(TreeWidth, Row(last).Y)) == null,
            "Rolagem acompanha o último objeto sem sobrepor a barra");
        search.Text = "nome:Objeto inexistente";
        Paint();
        check(left.Targets.Any(t => t.Tip == "Limpar busca" && t.Click != null), "A busca vazia oferece um caminho de volta");
        search.Clear(); RevealObjects();
        // A área de transferência guarda uma cópia do perfil no instante de Ctrl+C.
        string region = Make("Área do efeito", "empty", "", Vector3.Zero);
        string childVolume = Make("Perfil do corredor", "empty", region, Vector3.Zero);
        var ownProfile = ColorVolume.Neutral("Corredor");
        ownProfile["owner"] = childVolume; ownProfile["bloom"] = .25;
        scene["volumes"] = new JsonArray(ownProfile, ColorVolume.Neutral("Independente"));
        SetSelectionOnly(region);
        CopySelection();
        ownProfile["bloom"] = .75;
        PasteSelection();
        var regionCopy = selected;
        var childCopy = scene.Objects("entities").Single(e => e.S("parent") == regionCopy).S("id");
        var duplicate = scene.Objects("volumes").Single(p => p.S("owner") == childCopy);
        check(regionCopy != region && childCopy != childVolume && scene.A("volumes").Count == 3 &&
            duplicate.N("bloom") == .25 && ownProfile.N("bloom") == .75, "Copiar o volume do filho e preservar o perfil independente");
        DeleteObject();
        check(scene.A("volumes").Count == 2 && !scene.Objects("volumes").Any(p => p.S("owner") == childCopy),
            "Excluir apenas os volumes vinculados ao ramo removido");
        History(false);
        check(scene.Item("entities", childCopy) != null && scene.Objects("volumes").Single(p => p.S("owner") == childCopy).N("bloom") == .25,
            "Restaurar o ramo e seus volumes em um único desfazer");
        SetSelectionOnly(region);
        Duplicate();
        check(scene.A("volumes").Count == 4 && scene.Objects("volumes").Count(p => p.N("bloom") == .75) == 2,
            "Duplicar um ramo com o valor atual do volume");
        var extras = new JsonArray();
        for (int i = 0; i < 12; ++i) extras.Add(ColorVolume.Neutral("Céu " + i));
        var parentScene = new JsonObject
        {
            ["id"] = Id(), ["name"] = "Cena principal", ["mode"] = scene.S("mode"), ["entities"] = new JsonArray(),
            ["volumes"] = extras, ["additive"] = new JsonArray(new JsonObject { ["scene"] = scene.S("id") })
        };
        project.A("scenes").Add(parentScene);
        int countBefore = scene.A("entities").Count;
        SetSelectionOnly(region);
        Duplicate();
        check(MaxSceneVolumes() == 4 && scene.A("entities").Count == countBefore && scene.A("volumes").Count == 4,
            "Recusar o ramo inteiro se uma composição já usa os 16 volumes");
        project.A("scenes").Remove(parentScene);
        VerifyHierarchyParents(check);
        VerifyHierarchyPaste(check);
        VerifyHierarchySets(check);
        VerifyHierarchyRename(check);
        VerifyHierarchyUndo(check);
        VerifySelectionCommands(check);
        VerifyGrid(check);
        VerifySpriteGuide(check);
        VerifyCameraStack(check);
    }
}
