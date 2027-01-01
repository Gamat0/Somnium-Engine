// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    void SetCameraType(JsonObject obj, bool overlay)
    {
        if (!CanEdit || obj.Root != project || obj["camera"] is not JsonObject camera || CameraStackEdit.Overlay(obj) == overlay) return;
        if (overlay && obj.S("id") == scene.S("camera")) { Log("Escolha outra câmera principal primeiro.", true); return; }
        if (overlay && camera.A("cameraStack").Count > 0) { Log("Retire as câmeras da pilha antes de mudar o tipo.", true); return; }
        Change(() =>
        {
            CameraStackEdit.ChangeType(scene.Objects("entities"), obj, overlay, scene.S("camera"));
            if (!overlay && scene.S("camera") == "") scene["camera"] = obj.S("id");
        });
    }

    void SetCameraStack(JsonObject obj, string[] ids)
    {
        if (!CanEdit || obj.Root != project || !CameraStackEdit.Base(obj)) return;
        if (ids.Length > CameraStackEdit.Limit || ids.Distinct().Count() != ids.Length ||
            ids.Any(id => !CameraStackEdit.Overlay(scene.Item("entities", id))))
        {
            Log("Escolha até oito câmeras de sobreposição distintas desta cena.", true);
            return;
        }
        var camera = obj["camera"]!.AsObject();
        if (!ids.SequenceEqual(CameraStackEdit.Ids(camera))) Change(() => CameraStackEdit.Assign(camera, ids));
    }

    void CreateOverlayCamera(JsonObject obj)
    {
        if (!CanEdit || obj.Root != project || !CameraStackEdit.Base(obj)) return;
        var camera = obj["camera"]!.AsObject();
        var ids = CameraStackEdit.Ids(camera);
        if (ids.Length >= CameraStackEdit.Limit || scene.A("entities").Count >= 8192)
        {
            Log("A pilha aceita até 8 câmeras e a cena até 8.192 objetos.", true); return;
        }
        int depth = 0;
        for (var parent = obj.S("parent"); parent != ""; parent = scene.Item("entities", parent).S("parent"))
            if (++depth >= 64) { Log("A câmera filha ultrapassaria os 64 níveis da hierarquia.", true); return; }

        var names = scene.Objects("entities").Select(o => o.S("name")).ToHashSet();
        int index = 1;
        while (names.Contains("Sobreposição " + index)) index++;
        var child = Catalog["entity"]!.DeepClone().AsObject();
        var settings = Catalog["defaults"]!["camera"]!.DeepClone().AsObject();
        foreach (var key in new[] { "projection", "size", "fov", "nearClip", "farClip", "renderShadows" })
            if (camera[key] != null) settings[key] = camera[key]!.DeepClone();
        settings["renderType"] = "overlay"; settings["clearDepth"] = true; settings["cullingMask"] = 0;
        child["id"] = Id(); child["parent"] = obj.S("id"); child["name"] = "Sobreposição " + index;
        child["camera"] = settings;
        Change(() =>
        {
            scene.A("entities").Add(child);
            CameraStackEdit.Assign(camera, [.. ids, child.S("id")]);
            folded.Remove(obj.S("id")); search.Clear(); SetSelectionOnly(child.S("id"));
        });
        Log("Sobreposição criada. Escolha as camadas visíveis da câmera filha no Inspetor.");
    }

    void CameraTypeRow(Rows ui, JsonObject obj, JsonObject camera)
    {
        var ids = CameraStackEdit.Ids(camera);
        bool overlay = CameraStackEdit.Overlay(obj);
        ui.Choice("Tipo de câmera", overlay ? "Sobreposição" : "Base", () =>
        {
            var choices = new List<(string, Action)> { ((overlay ? "" : "✓  ") + "Base", () => SetCameraType(obj, false)) };
            if (obj.S("id") != scene.S("camera") && ids.Length == 0)
                choices.Add(((overlay ? "✓  " : "") + "Sobreposição", () => SetCameraType(obj, true)));
            MenuAt(choices);
        }, obj.S("id") == scene.S("camera") ? "A principal deve ser Base. Escolha outra principal para mudar o tipo." :
            ids.Length > 0 ? "Esvazie a pilha antes de usar esta câmera como sobreposição." :
            overlay ? "Passar para Base retira a câmera de todas as pilhas." : "Uma Base desenha o fundo e as sobreposições da pilha.");
    }

    void CameraOwners(Rows ui, JsonObject obj)
    {
        var id = obj.S("id");
        var available = new List<(string, Action)>();
        bool attached = false;
        foreach (var owner in scene.Objects("entities").Where(CameraStackEdit.Base))
        {
            var ids = CameraStackEdit.Ids(owner["camera"]);
            if (ids.Contains(id))
            {
                attached = true;
                ui.Button("Base   /   " + owner.S("name"), () => PickEntity(owner.S("id")), "camera");
            }
            else if (ids.Length < CameraStackEdit.Limit)
                available.Add((owner.S("name"), () => SetCameraStack(owner, [.. ids, id])));
        }
        if (!attached) ui.Notice("Sem vínculo com uma câmera Base.", false);
        if (available.Count > 0) ui.Button("Adicionar à pilha de uma Base…", () => MenuAt(available), "plus");
    }

    void CameraStackRows(Rows ui, JsonObject obj, JsonObject camera)
    {
        var ids = CameraStackEdit.Ids(camera);
        for (int i = 0; i < ids.Length; i++)
        {
            int index = i;
            var id = ids[i];
            var node = scene.Item("entities", id);
            void Move(int direction)
            {
                var order = ids.ToArray();
                (order[index], order[index + direction]) = (order[index + direction], order[index]);
                SetCameraStack(obj, order);
            }
            ui.CameraItem(i + 1, node == null ? "Ausente" : CameraStackEdit.Label(node), () => PickEntity(id),
                i == 0 ? null : () => Move(-1), i == ids.Length - 1 ? null : () => Move(1),
                () => SetCameraStack(obj, ids.Where(key => key != id).ToArray()));
        }
        if (ids.Length == CameraStackEdit.Limit) return;
        var available = scene.Objects("entities").Where(o => CameraStackEdit.Overlay(o) && !ids.Contains(o.S("id"))).ToList();
        if (available.Count > 0)
            ui.Button("Adicionar à pilha…", () => MenuAt(available.Select(layer => (CameraStackEdit.Label(layer),
                (Action)(() => SetCameraStack(obj, [.. ids, layer.S("id")]))))), "plus");
        ui.Button("Nova sobreposição", () => CreateOverlayCamera(obj), "camera");
        ui.Y += 3;
    }
}
