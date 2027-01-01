// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    async Task VerifyLevels(Action<bool, string> check)
    {
        var study = Read(Library("space.somnium"));
        study["name"] = "Pinheiro · Níveis de detalhe"; study["id"] = Id(); study["shadows"] = true;
        var original = study.Objects("scenes").First();
        original["name"] = "Seleção por câmera"; original["sky"] = "lagoon";
        var camera = original.Objects("entities").First(e => e["camera"] != null);
        camera["position"] = new JsonArray(0, 2, 6);
        camera["rotation"] = new JsonArray(0, 0, 0);
        camera["camera"]!["fov"] = 50;
        camera["camera"]!["projection"] = "perspective";
        var sun = Catalog["entity"]!.DeepClone().AsObject();
        sun["id"] = Id(); sun["name"] = "Luz"; sun["position"] = new JsonArray(3, 5, 4);
        sun["light"] = new JsonObject { ["type"] = "sun", ["color"] = "#fff1da", ["power"] = 2.3, ["range"] = 25, ["shadows"] = true };
        original.A("entities").Clear(); original.A("entities").Add(camera); original.A("entities").Add(sun);
        LoadProject(study);
        string initial = scene.A("entities").ToJsonString();
        var example = ExampleTree();
        using var dialog = new LevelWindow(project, scene, LevelDraft.Parents(scene), "", example, warp);
        dialog.StartPosition = FormStartPosition.Manual; dialog.Location = new Point(-16000, -16000);
        dialog.FormBorderStyle = FormBorderStyle.None; dialog.Show(this); await Task.Yield();
        dialog.RenderPreview(.68f);
        check(dialog.ActiveLevel == 0 && dialog.HiddenObjects > 0, "LOD 0 na prévia do grupo com ocultação de ramos inteiros");
        int high = dialog.Triangles;
        using var shot = new Bitmap(dialog.Width, dialog.Height);
        dialog.DrawToBitmap(shot, dialog.ClientRectangle);
        shot.Save(Path.Combine(test!, "editor-lod.png"), ImageFormat.Png);
        dialog.RenderPreview(.22f); int mid = dialog.Triangles;
        check(dialog.ActiveLevel == 1 && mid < high, "LOD 1 reduz os triângulos efetivamente enviados");
        dialog.RenderPreview(.07f);
        check(dialog.ActiveLevel == 2 && dialog.Triangles < mid, "LOD 2 substitui a copa por uma silhueta");
        dialog.RenderPreview(.01f); int background = dialog.Triangles;
        check(dialog.ActiveLevel == -1 && background <= 2, "Ocultar a árvore abaixo da altura mínima");
        dialog.AssignSelected(-1); dialog.RenderPreview(.01f);
        check(dialog.Triangles == high, "Filho sem LOD permanece visível a qualquer distância");
        dialog.AssignSelected(0); dialog.Hide();
        var draft = dialog.Draft;
        ApplyLevels(draft, false);
        check(selected == draft.Id && ActiveEntity!["lodGroup"] != null, "Criar grupo de níveis de detalhe com uma operação");
        History(false);
        check(scene.A("entities").ToJsonString() == initial, "Desfazer o exemplo restaura a cena completa");
        History(true);
        var originalGroup = scene.Item("entities", draft.Id)!;
        var edit = new LevelDraft(scene, originalGroup, false);
        edit.SetCount(6); edit.SetLimit(1, .7f);
        check(edit.Threshold(1) < edit.Threshold(0) && edit.Heights.Count == 6 && originalGroup["lodGroup"].A("heights").Count == 3,
            "Editar limites ordenados em cópia isolada");
        edit.SetCount(2);
        check(edit.Children.All(e => e.N("lodIndex") < 2), "Reduzir os níveis conserva os filhos na última faixa");
        ApplyLevels(edit, true);
        check(!scene.Objects("entities").Any(e => e["lodGroup"] != null || e["lodIndex"] != null), "Remover grupo conserva peças e limpa os índices");
        History(false);
        using var session = new NativeSession();
        var valid = await session.ValidateAsync(project);
        string path = Path.Combine(test!, "Pinheiro-LOD.somnium");
        File.WriteAllText(path, valid.ToJsonString());
        var restored = Read(path);
        var tree = restored.Objects("scenes").First();
        check(tree.Item("entities", draft.Id)!["lodGroup"].A("heights").Count == 3, "Salvar e reabrir limites e associação dos objetos");
        var cam = tree.Objects("entities").First(e => e["camera"] != null);
        using var surface = new DirectView { Visible = false, Size = new Size(640, 360) };
        using var renderer = new SceneRenderer(surface.Handle, 640, 360, Path.Combine(Root, "Shaders"), warp);
        renderer.InspectCommands = true; renderer.ShowSky = false;
        foreach (var (distance, value) in new[] { (6, 0), (20, 1), (66, 2), (255, -1) })
        {
            cam["position"] = new JsonArray(0, 2, distance);
            renderer.Render(restored, tree, 0);
            var level = renderer.Levels[draft.Id];
            var visible = renderer.Pick(320, 180);
            check(level.Index == value &&
                (value == -1 ? renderer.DrawCount == 0 && visible == null && renderer.ShadowBatches == 0 :
                renderer.ShadowBatches > 0 && visible != null && tree.Item("entities", visible)!.S("parent") == draft.Children[value].S("id")),
                $"LOD {value} por distância, seleção e sombra a {distance} unidades");
        }
        cam["camera"]!["projection"] = "orthographic"; cam["camera"]!["size"] = 25;
        renderer.Render(restored, tree, 0);
        check(renderer.Levels[draft.Id].Index == 1, "Câmera ortográfica ignora a distância para escolher o LOD");
        tree.Item("entities", draft.Id)!["scale"] = new JsonArray(1, 3, 1);
        renderer.Render(restored, tree, 0);
        check(renderer.Levels[draft.Id].Index == 0, "Maior eixo da escala mundial influencia a altura do grupo");
        if (!warp && !args.Contains("--graph")) await PublishFile(1, Path.Combine(test!, "Web-LOD.html"), valid);
    }
}
