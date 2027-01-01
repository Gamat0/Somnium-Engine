// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    void VerifyHierarchyUndo(Action<bool, string> check)
    {
        var data = Read(Library("space.somnium"));
        data["id"] = Id();
        var level = data.Item("scenes", data.S("start")) ?? data.Objects("scenes").First();
        string Add(string name, string parent = "")
        {
            var obj = Catalog["entity"]!.DeepClone().AsObject();
            obj["id"] = Id(); obj["name"] = name; obj["parent"] = parent;
            level.A("entities").Add(obj);
            return obj.S("id");
        }
        string root = Add("Passarela"), a = Add("Norte", root), b = Add("Sul", root);
        string c = Add("Leste", root), d = Add("Oeste", root);
        string first = level.S("id"), second = Id();
        var other = level.DeepClone().AsObject();
        other["id"] = second; other["name"] = "Outra passarela";
        data.A("scenes").Add(other);
        LoadProject(data); ViewTab(false);

        // Compare o estado visível antes e depois dos comandos. Não leia os dados internos de cada etapa.
        (string Scene, string[] Members, string Active, string Anchor) Capture() =>
            (scene.S("id"), SelectedIds.ToArray(), selected, selectionAnchor);
        bool Restored((string Scene, string[] Members, string Active, string Anchor) before) =>
            scene.S("id") == before.Scene && SelectedIds.SequenceEqual(before.Members) &&
            selected == before.Active && selectionAnchor == before.Anchor && InspectedObject.S("id") == before.Active &&
            before.Members.All(id => scene.Item("entities", id) != null);
        void Command(string id) => Expect(ExecuteShortcut(ShortcutMap.All.Single(entry => entry.Id == id)), "Comando " + id);
        bool Rename(string name)
        {
            var batch = HierarchyRenameTargets();
            var preview = batch.Preview(new HierarchyRenamePattern(name, null, "", "", "", true, 1, 2, "_"));
            return ApplyHierarchyRename(batch, preview);
        }

        // Um intervalo de baixo para cima tem a âncora no último item e o ativo no primeiro.
        SelectRow(c, Keys.None); SelectRow(a, Keys.Shift);
        int beforeRename = undo.Count;
        var range = Capture();
        string original = project.ToJsonString();
        check(range.Members.SequenceEqual([a, b, c]) && range.Active == a && range.Anchor == c &&
            Rename("Poste") && Restored(range) && scene.Item("entities", b).S("name") == "Poste_02",
            "Renomear o intervalo inverso mantém o ativo e a âncora em extremidades distintas");
        string renamed = project.ToJsonString();
        Dolly(2, Point.Empty);
        string camera = lens!.ToJsonString();
        float depth = focusDepth;
        Command("undo");
        check(project.ToJsonString() == original && Restored(range) && undo.Count == beforeRename && redo.Count == 1,
            "Ctrl+Z recupera os três objetos na mesma ordem e desfaz o lote inteiro em uma etapa");
        check(lens?.ToJsonString() == camera && focusDepth == depth, "Desfazer na mesma cena conserva a câmera ajustada depois da edição");
        PickEntity(root);
        if (NearbyInspection(-1) is { } previous) VisitInspection(previous);
        check(Restored(range) && undo.Count == beforeRename && redo.Count == 1 && project.ToJsonString() == original,
            "Voltar no Inspetor recupera o grupo restaurado e mantém a edição disponível para refazer");
        Command("redoAlt");
        check(project.ToJsonString() == renamed && Restored(range) && lens?.ToJsonString() == camera && focusDepth == depth,
            "Ctrl+Shift+Z recupera nomes, intervalo e objeto ativo sem deslocar a vista Cena");
        Command("undo");
        SelectRow(d, Keys.Shift);
        check(SelectedIds.SequenceEqual([c, d]) && selected == d && selectionAnchor == c && redo.Count == 1,
            "Depois de desfazer, Shift e clique continuam a partir da âncora original sem consumir o refazer");

        // A ordem dos cliques difere tanto da ordem da cena quanto da ordem gerada para as cópias.
        SelectRow(d, Keys.None); SelectRow(b, Keys.Control); SelectRow(a, Keys.Control);
        var clicks = Capture();
        Command("duplicate");
        var copies = Capture();
        string duplicated = project.ToJsonString();
        check(clicks.Members.SequenceEqual([d, b, a]) && clicks.Active == a && copies.Members.Length == 3 &&
            !copies.Members.Intersect(clicks.Members).Any() && redo.Count == 0,
            "Ctrl+D cria cópias da seleção descontínua e inicia um novo percurso de edição");
        Command("undo");
        check(project.ToJsonString() == original && Restored(clicks) && copies.Members.All(id => !treeById.ContainsKey(id)),
            "Desfazer a duplicação volta à ordem dos cliques com Ctrl e remove apenas as cópias");
        Command("redo");
        check(project.ToJsonString() == duplicated && Restored(copies),
            "Ctrl+Y seleciona novamente as mesmas cópias com os IDs, a ordem e o objeto ativo anteriores");

        SelectRow(a, Keys.None); SelectRow(c, Keys.Shift);
        var removed = Capture();
        Command("delete");
        var cleared = Capture();
        string deleted = project.ToJsonString();
        check(removed.Members.SequenceEqual([a, b, c]) && removed.Active == c && removed.Anchor == a &&
            cleared.Members.Length == 0 && cleared.Active == "" && cleared.Anchor == "" && removed.Members.All(id => !treeById.ContainsKey(id)),
            "Excluir o intervalo crescente limpa a seleção, o ativo e a âncora");
        Command("undo");
        check(project.ToJsonString() == duplicated && Restored(removed),
            "Desfazer a exclusão recupera todos os membros, inclusive os que precedem o objeto ativo");
        Command("redo");
        check(project.ToJsonString() == deleted && Restored(cleared),
            "Refazer a exclusão não seleciona um vizinho, uma cópia ou o último objeto excluído");

        CreateEntity("empty");
        var created = Capture();
        Command("undo");
        check(Restored(cleared) && project.ToJsonString() == deleted, "A criação iniciada sem seleção volta à seleção vazia ao desfazer");
        Command("redo");
        check(created.Members.Length == 1 && Restored(created), "Refazer a criação recupera somente o objeto criado");
        Command("undo"); Command("undo"); Command("undo");
        check(SelectedIds.SequenceEqual([a]) && project.ToJsonString() == duplicated,
            "Desfazer o intervalo após recuperar a exclusão volta ao primeiro clique sem alterar as cópias");
        Command("undo");
        check(Restored(copies) && project.ToJsonString() == duplicated, "Desfazer o clique anterior volta à seleção das cópias");
        Command("undo");
        check(Restored(clicks) && project.ToJsonString() == original, "Percorrer várias edições conserva a multisseleção de cada etapa");

        // Os dois cenários têm os mesmos IDs, mas o ativo, a âncora e os membros são diferentes.
        SelectRow(a, Keys.None); SelectRow(b, Keys.Shift);
        var firstChoice = Capture();
        check(Rename("Ponte"), "Editar o primeiro cenário antes de trocar de cena");
        SelectScene(second);
        var opened = Capture();
        SelectRow(d, Keys.None); SelectRow(b, Keys.Shift);
        var secondChoice = Capture();
        check(Rename("Cais"), "Editar um intervalo diferente na segunda cena");
        string both = project.ToJsonString();
        Command("undo");
        check(Restored(secondChoice) && scene.Item("entities", b).S("name") == "Sul" &&
            project.Item("scenes", first)!.Item("entities", b).S("name") == "Ponte_02",
            "Desfazer na segunda cena recupera só a seleção desse cenário, mesmo com IDs repetidos");
        Command("undo"); Command("undo");
        check(Restored(opened),
            "Desfazer os dois gestos de seleção da segunda cena não modifica a primeira");
        Command("undo");
        check(Restored(firstChoice) && scene.S("id") == first && project.ToJsonString() == original,
            "Cruzar o limite entre cenas restaura o grupo do primeiro cenário sem mesclar seleções");
        Command("redo"); Command("redo"); Command("redo"); Command("redo");
        check(Restored(secondChoice) && scene.S("id") == second && project.ToJsonString() == both,
            "Refazer em sequência retorna ao segundo cenário com o intervalo e os dois lotes corretos");

        // Cada gesto separado ocupa uma etapa, mesmo quando não há edição de conteúdo.
        LoadProject(JsonNode.Parse(original)!.AsObject()); ViewTab(false);
        var pristine = project;
        var version = revision;
        SelectRow(a, Keys.None); SelectRow(b, Keys.None);
        var one = Capture();
        SelectRow(b, Keys.None); PickFromViewport(c, false);
        Command("undo");
        check(Restored(one) && ReferenceEquals(pristine, project) && version == revision,
            "A seleção da Cena e a da Hierarquia compartilham o histórico sem recarregar o projeto");
        Command("undo");
        check(SelectedIds.SequenceEqual([a]), "Repetir o clique no mesmo objeto não cria uma etapa vazia");
        Command("redo"); Command("redo");
        check(SelectedIds.SequenceEqual([c]) && project.ToJsonString() == original, "Refazer percorre B e C sem modificar o documento");
        Command("undo"); Command("undo");
        SelectRow(d, Keys.None); Command("redo");
        check(Restored(one), "Uma escolha manual depois de desfazer preserva o destino de refazer");

        // Mesmo ensaio de valores mistos e seleção do Editor 6000.7.
        scene.Item("entities", a)!["position"]![0] = 1;
        scene.Item("entities", b)!["position"]![0] = 5;
        SelectRow(c, Keys.None); SelectRow(a, Keys.Shift);
        var group = Capture();
        string mixed = project.ToJsonString();
        EditTransform(ActiveEntity!, "position", 0, 11);
        string changed = project.ToJsonString();
        var edited = project;
        var editedVersion = revision;
        SelectRow(b, Keys.None);
        Command("undo");
        check(Restored(group) && editedVersion == revision && ReferenceEquals(edited, project) &&
            SelectedObjects.All(item => SceneData.Number(item["position"]![0]) == 11),
            "O primeiro Ctrl+Z devolve o grupo com a coordenada X editada em 11");
        Command("undo");
        check(Restored(group) && project.ToJsonString() == mixed, "O segundo Ctrl+Z recupera os valores individuais de X em uma única etapa");
        Command("redo");
        check(Restored(group) && project.ToJsonString() == changed, "O primeiro Ctrl+Y reaplica a edição ao grupo inteiro");
        Command("redoAlt");
        check(Restored(one) && project.ToJsonString() == changed, "O segundo refazer seleciona apenas B sem tocar nos valores");

        PickManyFromViewport([root, a, b], false);
        SelectRow(a, Keys.Control); SelectRow(c, Keys.Control);
        var nested = Capture();
        check(nested.Members.SequenceEqual([root, b, c]) && nested.Active == c,
            "O Ctrl+clique após uma remoção mantém a ordem e permite um filho ativo com o pai selecionado");
        Command("delete"); Command("undo");
        check(Restored(nested) && SelectionRoots().Single().S("id") == root && project.ToJsonString() == changed,
            "Desfazer restaura o filho ativo sem duplicar a transformação da raiz");
        PickManyFromViewport([d, a, b], false);
        var rectangle = Capture();
        Command("undo");
        check(Restored(nested), "Uma seleção retangular inteira é desfeita em um único gesto");
        Command("redo");
        check(Restored(rectangle), "O retângulo recupera a ordem exata e o último objeto ativo");

        PickFromViewport("", false);
        Command("undo");
        check(Restored(rectangle), "Desfazer um clique no vazio recupera todos os objetos");
        Command("redo");
        check(selected == "" && SelectedIds.Count == 0 && selectionAnchor == "",
            "Refazer o clique no vazio limpa a seleção e a âncora");

        LoadProject(JsonNode.Parse(mixed)!.AsObject()); ViewTab(false);
        PickManyFromViewport([a, b, c], false);
        var initialGroup = Capture();
        EditTransform(ActiveEntity!, "position", 0, 11);
        var sameDocument = project;
        var sameRevision = revision;
        for (int i = 0; i < SelectionUndoLimit + 8; i++) SelectRow(i % 2 == 0 ? a : b, Keys.None);
        for (int i = 0; i < SelectionUndoLimit; i++) Command("undo");
        check(ReferenceEquals(sameDocument, project) && sameRevision == revision && project.ToJsonString() == changed,
            "Muitas escolhas sucessivas não consomem a edição nem trocam a cena ao desfazer");
        Command("undo");
        check(Restored(initialGroup) && project.ToJsonString() == mixed && undo.Count == 0,
            "A edição do grupo continua acessível após esgotar o limite dos gestos de seleção");
    }
}
