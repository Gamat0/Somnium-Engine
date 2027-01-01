// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    void VerifyHierarchyPaste(Action<bool, string> check)
    {
        LoadProject(Read(Library("space.somnium")));
        int originalTab = tab;
        string Add(string name, string parent = "")
        {
            var item = Catalog["entity"]!.DeepClone().AsObject();
            item["id"] = Id(); item["name"] = name; item["parent"] = parent;
            scene.A("entities").Add(item);
            return item.S("id");
        }
        JsonObject Item(string id) => scene.Item("entities", id) ?? throw new InvalidDataException("Objeto ausente após colagem.");
        string[] Children(string parent) => scene.Objects("entities").Where(o => o.S("parent") == parent).Select(o => o.S("id")).ToArray();
        Matrix4x4 World(string id) => SceneData.Transform(Item(id)) * ParentWorld(Item(id));
        static bool Near(Matrix4x4 a, Matrix4x4 b)
        {
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 4; j++)
                    if (MathF.Abs(a[i, j] - b[i, j]) > .0002f) return false;
            return true;
        }
        bool Refused(Action paste)
        {
            string before = project.ToJsonString(), active = selected;
            int count = undo.Count;
            paste();
            return undo.Count == count && active == selected && project.ToJsonString() == before;
        }

        string source = Add("Vitrine"), a = Add("Suporte", source), camera = Add("Lente", a), b = Add("Alvo", source);
        string pivot = Add("Pivô"), destination = Add("Expositor", pivot);
        Item(source)["position"] = Coordinates(new(7, 1, 3));
        Item(a)["position"] = Coordinates(new(1.25f, 0, -2));
        Item(b)["rotation"] = Coordinates(new(0, 45, 0));
        Item(camera)["position"] = Coordinates(new(-.5f, 1, 0));
        Item(camera)["camera"] = Catalog["defaults"]!["camera"]!.DeepClone();
        Item(camera)["camera"]!["follow"] = b;
        var profile = ColorVolume.Neutral("Vitrine");
        profile["owner"] = camera; scene["volumes"] = new JsonArray(profile);
        Item(pivot)["rotation"] = Coordinates(new(0, 21, 0));
        Item(destination)["position"] = Coordinates(new(-3, 2, 4));
        Item(destination)["rotation"] = Coordinates(new(11, 0, 13));
        Item(destination)["scale"] = Coordinates(new(2, 2, 2));
        RefreshEditor();
        var worldA = World(a); var worldB = World(b); var worldCamera = World(camera);
        PickManyFromViewport([a, camera, b], false); CopySelection();
        Item(source)["position"] = Coordinates(new(-5, 1, 3));
        PickEntity(destination); folded.Add(destination); search.Text = "nome:Expositor";
        string original = project.ToJsonString();
        int previous = undo.Count;
        var shortcut = new ShortcutMap().Find(Keys.Control | Keys.Shift | Keys.V);
        check(shortcut != null && ExecuteShortcut(shortcut) && Children(destination).Length == 2,
            "Ctrl + Shift + V cola as raízes da seleção uma vez cada, mesmo com um descendente selecionado");
        var roots = Children(destination);
        var lensCopy = Children(roots[0]).Single();
        check(Near(worldA, World(roots[0])) && Near(worldB, World(roots[1])) && Near(worldCamera, World(lensCopy)),
            "Colar como filho preserva a pose mundial do instante da cópia após mover a origem");
        check(Item(lensCopy)["camera"].S("follow") == roots[1] && Item(camera)["camera"].S("follow") == b &&
            scene.Objects("volumes").Count(v => v.S("owner") == lensCopy) == 1 && scene.A("volumes").Count == 2,
            "Remapear o alvo da câmera entre ramos e o volume do descendente");
        check(selection.SetEquals(roots) && search.Text == "" && !folded.Contains(destination) &&
            hierarchy.Any(row => row.obj.S("id") == selected) && undo.Count == previous + 1,
            "Revelar e selecionar as cópias na árvore em uma única edição");
        string pasted = project.ToJsonString();
        History(false);
        check(project.ToJsonString() == original && selected == destination, "Desfazer a colagem restaura o pai selecionado e os volumes");
        History(true);
        check(project.ToJsonString() == pasted, "Refazer a colagem recupera todos os vínculos e poses");
        History(false);
        PasteAsChildLocal();
        var local = Children(destination);
        check(local.Length == 2 && SceneData.Transform(Item(local[0])) == SceneData.Transform(Item(a)) &&
            SceneData.Transform(Item(local[1])) == SceneData.Transform(Item(b)) && !Near(worldA, World(local[0])),
            "Colar como filho em coordenadas locais conserva valores exatos sem deslocamento");
        History(false);
        PasteSelection();
        check(ActiveEntity.S("parent") == source && SceneData.Vec(ActiveEntity!["position"]).X == .5f,
            "Ctrl + V continua colando no pai original com deslocamento");
        History(false);
        PickEntity(camera); PasteAsChildLocal();
        var nested = Children(camera);
        check(nested.Length == 2 && Children(nested[0]).Single() != camera && Item(camera).S("parent") == a,
            "Colar sob um descendente original cria novos vínculos sem formar um ciclo");
        History(false);
        PickEntity(source); DeleteObject();
        PickEntity(destination); PasteAsChild();
        check(scene.Item("entities", source) == null && Near(worldA, World(Children(destination)[0])) &&
            scene.A("volumes").Count == 1, "Colar a pose e o volume mesmo após excluir o ramo de origem");
        History(false); History(false); PickEntity(destination);

        Item(destination)["locked"] = true;
        check(Refused(PasteAsChild), "Não anexar cópias a um destino bloqueado");
        Item(destination)["locked"] = false;
        inspectHierarchy = true;
        check(Refused(PasteAsChildLocal), "Respeitar a trava da Hierarquia também na colagem local");
        inspectHierarchy = false;
        PickManyFromViewport([source, destination], false);
        check(Refused(PasteAsChild), "Exigir um único destino para colar como filho");
        string scaled = Add("Escala desigual");
        Item(scaled)["scale"] = Coordinates(new(2, 1, 1));
        PickEntity(scaled);
        check(Refused(PasteAsChild), "Recusar todas as cópias se a segunda sofreria cisalhamento");
        Item(scaled)["scale"] = Coordinates(new(0, 1, 1));
        check(Refused(PasteAsChild), "Recusar a conversão mundial sob um pai sem inversa");

        string deep = Add("Raiz");
        for (int i = 1; i <= 62; i++) deep = Add("Nível " + i, deep);
        string deeper = Add("Nível 63", deep);
        PickEntity(deeper);
        check(Refused(PasteAsChildLocal), "Impedir a colagem quando apenas o último descendente excede 64 níveis");
        PickEntity(deep); PasteAsChildLocal();
        check(Children(deep).Length == 3 && hierarchy.Any(row => row.depth == 64), "Permitir uma cópia até o nível 64 inclusive");
        string body = Add("Corpo");
        Item(body)["collider"] = Catalog["defaults"]!["collider"]!.DeepClone();
        PickManyFromViewport([a, body], false); CopySelection(); PickEntity(destination);
        check(Refused(PasteAsChild) && Refused(PasteAsChildLocal), "Manter corpos físicos na raiz sem deixar uma colagem parcial");
        if (tab != originalTab) ShowTab(originalTab);
    }
}
