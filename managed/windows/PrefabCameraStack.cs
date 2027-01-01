// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

// A mesma regra vale na cena de autoria, em instâncias e no editor isolado de prefabs.
internal static class CameraStackEdit
{
    public const int Limit = 8;
    public const int PassLimit = 4;

    public static string PassWarning(JsonObject? material) => material == null ? "Material ausente. Escolha outro." :
        material["graph"] == null ? "Material sem grafo. Escolha outro." : "";

    public static void AddPass(JsonObject camera, string material)
    {
        camera["screenPasses"] ??= new JsonArray();
        camera.A("screenPasses").Add(new JsonObject { ["material"] = material, ["intensity"] = 1, ["enabled"] = true });
    }

    public static void MoveOrRemovePass(JsonObject camera, int index, int by)
    {
        var passes = camera.A("screenPasses");
        if (index < 0 || index >= passes.Count || index + by < 0 || index + by >= passes.Count) return;
        var entry = passes[index];
        passes.RemoveAt(index);
        if (by != 0) passes.Insert(index + by, entry);
        if (passes.Count == 0) camera.Remove("screenPasses");
    }
    public static bool Overlay(JsonObject? obj) => obj?["camera"].S("renderType") == "overlay";
    public static bool Base(JsonObject? obj) => obj?["camera"] != null && !Overlay(obj);
    public static string[] Ids(JsonNode? camera) =>
        camera.A("cameraStack").Select(id => id?.ToString() ?? "").ToArray();

    public static void Assign(JsonObject camera, IEnumerable<string> ids)
    {
        var next = new JsonArray();
        foreach (string id in ids) next.Add(id);
        if (next.Count > 0) camera["cameraStack"] = next;
        else camera.Remove("cameraStack");
    }

    public static void Detach(IEnumerable<JsonObject> nodes, HashSet<string> removed)
    {
        foreach (var obj in nodes)
        {
            if (obj["camera"] is not JsonObject camera || camera["cameraStack"] == null) continue;
            var ids = Ids(camera);
            if (ids.Any(removed.Contains)) Assign(camera, ids.Where(id => !removed.Contains(id)));
        }
    }

    public static void Validate(Dictionary<string, JsonObject> nodes, string main = "")
    {
        if (nodes.TryGetValue(main, out var primary) && Overlay(primary))
            throw new InvalidDataException("A câmera principal precisa ser do tipo Base.");
        foreach (var obj in nodes.Values)
        {
            if (obj["camera"] is not JsonObject camera || camera["cameraStack"] == null) continue;
            var ids = Ids(camera);
            if (ids.Length == 0) continue;
            if (Overlay(obj) || ids.Length > Limit || ids.Distinct().Count() != ids.Length ||
                ids.Any(id => !nodes.TryGetValue(id, out var layer) || !Overlay(layer)))
                throw new InvalidDataException($"Revise a pilha de “{obj.S("name")}”. Use até oito câmeras de sobreposição distintas na mesma cena.");
        }
    }

    public static void ChangeType(IEnumerable<JsonObject> nodes, JsonObject obj, bool overlay, string main = "")
    {
        if (obj["camera"] is not JsonObject camera || Overlay(obj) == overlay) return;
        if (overlay)
        {
            if (main == obj.S("id")) throw new InvalidDataException("Escolha outra câmera principal primeiro.");
            if (Ids(camera).Length != 0) throw new InvalidDataException("Retire as sobreposições da pilha antes de mudar o tipo.");
            camera.Remove("cameraStack");
        }
        else Detach(nodes, [obj.S("id")]);
        camera["renderType"] = overlay ? "overlay" : "base";
    }

    public static string Label(JsonObject obj)
    {
        var lens = obj["camera"];
        string status = !obj.B("active", true) || !lens.B("enabled", true) ? "  ·  inativa" :
            lens.N("cullingMask", 65535) == 0 ? "  ·  vazia" : "";
        return obj.S("name") + status;
    }
}
