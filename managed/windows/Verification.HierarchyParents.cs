// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    void VerifyHierarchyParents(Action<bool, string> check)
    {
        LoadProject(Read(Library("space.somnium")));
        JsonObject Item(string id) => scene.Item("entities", id) ?? throw new InvalidDataException("Objeto ausente na árvore.");
        string Add(string name, string parent, Vector3 position)
        {
            var item = Catalog["entity"]!.DeepClone().AsObject();
            item["id"] = Id(); item["name"] = name; item["parent"] = parent; item["position"] = Coordinates(position);
            scene.A("entities").Add(item);
            return item.S("id");
        }
        Matrix4x4 World(string id) => SceneData.Transform(Item(id)) * ParentWorld(Item(id));
        string[] Children(string parent) => scene.Objects("entities").Where(e => e.S("parent") == parent).Select(e => e.S("id")).ToArray();
        bool Unchanged(Action action)
        {
            string before = project.ToJsonString(), active = selected;
            int count = undo.Count;
            action();
            return selected == active && undo.Count == count && project.ToJsonString() == before;
        }

        var rig = Add("Convés", "", new(4, 1, 2));
        Item(rig)["rotation"] = Coordinates(new(30, 22, 10));
        Item(rig)["scale"] = Coordinates(new(2, 3, 1));
        var bow = Add("Proa", rig, Vector3.UnitY);
        var leftSide = Add("Bombordo", rig, new(-2, .5f, 0));
        Item(leftSide)["rotation"] = Coordinates(new(12, 8, 26));
        var lamp = Add("Lanterna", leftSide, Vector3.UnitX);
        var deck = Add("Passarela", rig, Vector3.Zero);
        var rightSide = Add("Estibordo", rig, new(4, 1.5f, 0));
        RefreshEditor();
        var original = project.ToJsonString();
        var world = new[] { leftSide, lamp, rightSide }.ToDictionary(id => id, World);
        PickManyFromViewport([rightSide, lamp, leftSide], false);
        int beforeParent = undo.Count;
        left.Focus();
        check(EditorKeys(new KeyEventArgs(Keys.Control | Keys.Shift | Keys.G)), "Atalho global para criar um pai vazio");
        string group = selected;
        check(Children(rig).SequenceEqual([bow, group, deck]) && Children(group).SequenceEqual([leftSide, rightSide]) &&
            Item(lamp).S("parent") == leftSide && SceneData.Vec(Item(group)["position"]) == new Vector3(1, 1, 0),
            "Inserir o pai no lugar do primeiro irmão e manter a ordem da árvore e o centro local");
        bool Near(string id)
        {
            var a = World(id); var b = world[id];
            for (int i = 0; i < 4; ++i)
                for (int j = 0; j < 4; ++j)
                    if (Math.Abs(a[i, j] - b[i, j]) > .0002f) return false;
            return true;
        }
        check(world.Keys.All(Near), "Criar pai sob rotação e escala não uniforme preserva também a pose dos netos");
        var grouped = project.ToJsonString();
        History(false);
        check(project.ToJsonString() == original && undo.Count == beforeParent &&
            SelectedIds.SequenceEqual([rightSide, lamp, leftSide]), "Desfazer o novo pai em uma etapa recupera exatamente os irmãos");
        History(true);
        check(project.ToJsonString() == grouped && selected == group, "Refazer o pai vazio com o mesmo ID e seleção");
        PickManyFromViewport([leftSide, bow], false);
        check(Unchanged(CreateEmptyParent), "Recusar pais diferentes sem dissolver ramos");
        PickEntity(group); Item(group)["locked"] = true;
        check(Unchanged(CreateEmptyParent) && Unchanged(SetDefaultParent) && DefaultParent == "",
            "Proteger um objeto travado na criação e na escolha de pai padrão");
        Item(group)["locked"] = false;
        check(Unchanged(SetDefaultParent) && DefaultParent == group, "Fixar pai só para a edição, sem mudar a cena ou o histórico");
        folded.Add(group); PickEntity(bow);
        CreateEntity("box");
        string child = selected;
        check(Item(child).S("parent") == group && !folded.Contains(group) && hierarchy.Any(h => h.obj.S("id") == child),
            "Criar no pai fixado após mudar a seleção e revelar o filho");
        var body = Catalog["entity"]!.DeepClone().AsObject();
        body["collider"] = Catalog["defaults"]!["collider"]!.DeepClone();
        check(CreationParent(body) == "" && CreationParent(Item(child)) == group, "Manter objetos físicos na raiz sem perder o pai padrão");
        using (var shot = new Bitmap(left.Width, left.Height))
        {
            left.DrawToBitmap(shot, left.ClientRectangle);
            check(left.Targets.Any(t => t.Tip == "Limpar pai padrão") &&
                left.Targets.Any(t => t.Tip.StartsWith("Conjuntos de seleção")), "Mostrar alfinete e acesso aos conjuntos na Hierarquia");
            shot.Save(Path.Combine(test!, "editor-pai-padrao.png"), ImageFormat.Png);
        }
        History(false);
        check(project.ToJsonString() == grouped && DefaultParent == group, "Desfazer a criação sem apagar o pai escolhido");
        string current = scene.S("id"), otherId = Id();
        var other = scene.DeepClone().AsObject();
        other["id"] = otherId; project.A("scenes").Add(other);
        SelectScene(otherId); PickEntity(rig);
        check(DefaultParent == "", "Uma cena com os mesmos IDs tem seu próprio pai padrão");
        SetDefaultParent(); SelectScene(current);
        check(DefaultParent == group, "Voltar à cena original recupera seu pai de criação");
        PickEntity(bow);
        string prefab = "";
        EditPrefab("Modelo de proa", plan => { prefab = plan.Capture(bow, "Proa do veleiro"); return bow; });
        int previous = undo.Count;
        InstantiatePrefab(prefab);
        check(undo.Count == previous + 1 && Item(selected).S("prefab") == prefab && Item(selected).S("parent") == group &&
            Item(selected)["prefabLink"].S("root") == selected, "Instanciar um prefab no pai padrão mantendo seus vínculos");
        History(false); ClearDefaultParent();
        PickEntity(group); SetDefaultParent(); DeleteObject();
        check(DefaultParent == "" && scene.Item("entities", group) == null, "Descartar automaticamente um pai excluído");
        History(false);
        PickEntity(group); SetDefaultParent(); Item(group)["locked"] = true; RebuildTree();
        check(DefaultParent == "", "Bloquear o pai encerra a criação automática no ramo");
        Item(group)["locked"] = false;
        PickEntity(deck); CopySelection(); PickEntity(bow); Duplicate();
        PickEntity(group); PasteAsChildLocal();
        check(ActiveEntity.S("name").StartsWith("Passarela") && ActiveEntity.S("parent") == group,
            "Ctrl + D deixa intacta a cópia anterior de Ctrl + C");
        var placed = World(selected);
        MoveSelectionToRoot();
        check(ActiveEntity.S("parent") == "" && Vector3.Distance(placed.Translation, World(selected).Translation) < .0002f,
            "Mover para a raiz mantém a posição no mundo");
        var linked = Add("Leme", "", Vector3.Zero);
        Item(linked)["prefabLink"] = new JsonObject { ["root"] = bow };
        PickEntity(linked);
        check(Unchanged(CreateEmptyParent), "Proteger a estrutura de filhos vinculados de um prefab");
        var deep = Add("Nível zero", "", Vector3.Zero);
        for (int level = 1; level <= 64; ++level) deep = Add($"Nível {level}", deep, Vector3.Zero);
        PickEntity(deep);
        check(Unchanged(CreateEmptyParent) && Unchanged(SetDefaultParent) && DefaultParent == "",
            "Não inserir um nível 65 nem fixar um pai sem espaço para filhos");
        var oldKeys = Path.Combine(test!, "hierarquia-atalhos-antigos.json");
        File.WriteAllText(oldKeys, JsonSerializer.Serialize(new Dictionary<string, int> {
            ["logic"] = (int)(Keys.Control | Keys.Shift | Keys.G), ["monitor"] = (int)(Keys.Control | Keys.D1)
        }));
        var profile = ShortcutMap.Load(oldKeys);
        check(profile["emptyParent"] == Keys.None && profile["recallSet1"] == Keys.None &&
            profile.Find(Keys.Control | Keys.D1)?.Id == "monitor" && profile.Find(Keys.Control | Keys.Shift | Keys.G)?.Id == "logic",
            "Os atalhos personalizados antigos têm prioridade sobre os novos padrões");
        LoadProject(Read(Library("space.somnium")));
        check(defaultParents.Count == 0 && hierarchyClipboard == null, "Não transportar a área de transferência ou o pai padrão entre projetos");
    }
}
