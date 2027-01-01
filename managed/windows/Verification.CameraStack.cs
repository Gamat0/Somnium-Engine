// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    void VerifyCameraStack(Action<bool, string> check)
    {
        VerifyCameraInspector(check, Press);
        LoadProject(Read(Library("space.somnium")));
        string owner = scene.S("camera");
        JsonObject Item(string id) => scene.Item("entities", id) ?? throw new InvalidDataException("Câmera ausente na hierarquia.");
        string[] Stack() => CameraStackEdit.Ids(Item(owner)["camera"]);
        void Press(string tip)
        {
            using var bitmap = new Bitmap(details.Width, details.Height);
            details.Offset = 0;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                details.DrawToBitmap(bitmap, details.ClientRectangle);
                var hit = details.Targets.LastOrDefault(t => t.Tip == tip && t.Click != null && t.Area.Height >= 10);
                if (hit != null)
                {
                    var r = hit.Area;
                    details.Exercise(new Point(r.Left + r.Width / 2, r.Top + r.Height / 2));
                    return;
                }
                details.Offset += Math.Max(32, details.Height / 2);
            }
            throw new InvalidOperationException("Controle ausente no Inspetor de câmera · " + tip);
        }
        SetCameraType(Item(owner), true);
        check(CameraStackEdit.Base(Item(owner)), "Manter a câmera principal como Base");
        PickEntity(owner); expanded.Add("camera");
        Press("Nova sobreposição");
        string front = selected;
        Press("Limpar profundidade");
        check(!Item(front)["camera"].B("clearDepth", true), "Editar a profundidade da sobreposição pelo Inspetor");
        Press("Limpar profundidade");
        CreateOverlayCamera(Item(owner));
        string back = selected;
        check(Stack().SequenceEqual([front, back]) && Item(front).S("parent") == owner &&
            CameraStackEdit.Overlay(Item(front)) && Item(front)["camera"].B("clearDepth") &&
            Item(front)["camera"].N("cullingMask", -1) == 0, "Criar sobreposições filhas sem redesenhar a cena");
        PickEntity(owner);
        Press("Subir " + CameraStackEdit.Label(Item(back)));
        SetCameraStack(Item(owner), [back, back]);
        SetCameraStack(Item(owner), [owner]);
        check(Stack().SequenceEqual([back, front]), "Reordenar câmeras e recusar repetição e ciclos");
        SetCameraType(Item(front), false);
        check(Stack().SequenceEqual([back]) && CameraStackEdit.Base(Item(front)), "Desvincular uma sobreposição promovida a Base");
        History(false);
        check(Stack().SequenceEqual([back, front]) && CameraStackEdit.Overlay(Item(front)), "Desfazer tipo e vínculos em uma operação");
        SetSelectionOnly(front);
        DeleteObject();
        check(scene.Item("entities", front) == null && Stack().SequenceEqual([back]), "Excluir a câmera sem deixar um vínculo inválido");
        History(false);
        SetSelectionOnly(owner);
        Duplicate();
        var duplicate = selected;
        var order = CameraStackEdit.Ids(Item(duplicate)["camera"]);
        check(duplicate != owner && order.Length == 2 && order.All(id => Item(id).S("parent") == duplicate) &&
            order.Select(id => Item(id).S("name")).SequenceEqual(new[] { Item(back).S("name"), Item(front).S("name") }),
            "Preservar a ordem e remapear as câmeras ao duplicar o ramo");
        CameraStackEdit.Validate(scene.Objects("entities").ToDictionary(o => o.S("id")), owner);
        var before = project.ToJsonString();
        AddScreenPass(Item(front));
        check(project.ToJsonString() == before, "Não criar passes nem materiais nas sobreposições");
        JsonObject Camera() => Item(owner)["camera"]!.AsObject();
        JsonArray Passes() => Camera().A("screenPasses");
        PickEntity(owner);
        Press("Criar passe em tons de cinza");
        string first = Passes()[0].S("material");
        check(Camera().B("postProcessing") && Passes()[0].N("intensity") == 1 && Passes()[0].B("enabled") &&
            project.Item("materials", first)?["graph"]?["nodes"]?[1].S("op") == "gray", "Criar material e passe em tons de cinza");
        History(false);
        check(project.ToJsonString() == before, "Desfazer passe e material em uma etapa");
        History(true);
        Press("Passe ativo");
        check(!Passes()[0].B("enabled", true), "Desativar apenas um passe de tela pelo Inspetor");
        AddScreenPass(Item(owner));
        var second = Passes()[1].S("material");
        AddScreenPass(Item(owner), first);
        AddScreenPass(Item(owner), second);
        AddScreenPass(Item(owner));
        check(Passes().Count == 4 && first != second && project.A("materials").Count == 2, "Limitar passes a quatro sem gerar materiais extras");
        CameraStackEdit.MoveOrRemovePass(Camera(), 0, 1);
        CameraStackEdit.MoveOrRemovePass(Camera(), 2, 0);
        check(Passes().Count == 3 && Passes()[0].S("material") == second && Passes()[1].S("material") == first, "Reordenar e remover passes");
        var payload = project.DeepClone().AsObject();
        var obj = payload.Item("scenes", scene.S("id"))!.Item("entities", owner)!;
        var prefab = obj.DeepClone().AsObject();
        obj["camera"]!["screenPasses"] = new JsonArray(Passes()[0]!.DeepClone());
        prefab["camera"]!["screenPasses"] = new JsonArray(Passes()[1]!.DeepClone());
        prefab["camera"]!.AsObject().Remove("cameraStack");
        payload.A("prefabs").Add(new JsonObject { ["id"] = Id(), ["name"] = "Câmera", ["entities"] = new JsonArray(prefab) });
        var unused = payload.Item("materials", first)!.DeepClone().AsObject();
        unused["id"] = Id(); unused["name"] = "Sem passe";
        payload.A("materials").Add(unused);
        TrimBuild(payload);
        check(payload.A("materials").Count == 2 && payload.Item("materials", first) != null &&
            payload.Item("materials", second) != null, "Exportar só os materiais dos passes de cena e de prefab");
    }
}
