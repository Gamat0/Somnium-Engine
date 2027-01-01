// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text;

namespace Somnium.Windows;

internal enum ModelingTarget { Create, Assign, Library, Update }

internal sealed record ModelingSource(ModelingMesh Mesh, string Name, string Resource, int References, string Note)
{
    public static ModelingSource Read(JsonObject project, JsonObject? entity, string fileId)
    {
        var mesh = entity?["mesh"] as JsonObject;
        var asset = project.Item("assets", fileId);
        if (asset.S("kind") != "model" && mesh.S("shape") == "model") asset = project.Item("assets", mesh.S("asset"));
        string note = "";
        if (asset != null && asset.S("kind") == "model")
        {
            try
            {
                var opened = ModelingFiles.ReadGlb(AssetPayload.From(asset).Bytes(), true, out bool editable)!;
                if (!editable) return new(opened, Path.GetFileNameWithoutExtension(asset.S("name")), "", 0,
                    "Cópia estática do GLB. Cores por face, sem texturas. O arquivo de origem fica intacto.");
                return new(opened, Path.GetFileNameWithoutExtension(asset.S("name")), asset.S("id"),
                    AssetsLibrary.References(project, asset.S("id")).Count, "Topologia editável recuperada.");
            }
            catch (Exception ex) when (ex is InvalidDataException or InvalidOperationException or JsonException
                or ArgumentException or FormatException or OverflowException)
            {
                note = ex.Message + " Uma nova malha foi aberta.";
            }
        }
        string shape = mesh.S("shape");
        bool original = note == "" && ModelingShapes.Shapes.Any(s => s.Key == shape);
        int tint = original && int.TryParse(mesh.S("color").TrimStart('#'), NumberStyles.HexNumber,
            CultureInfo.InvariantCulture, out var rgb) ? rgb : 0xc7cdd3;
        var model = ModelingShapes.Make(original ? shape : "box", Vector3.One, shape switch
        {
            "cone" => 9,
            "sphere" => 32,
            "capsule" => 18,
            _ => 24
        }, tint);
        return new(model, original ? entity.S("name") : "Malha", "", 0, note);
    }
}

internal sealed record ModelingSave(ModelingMesh Mesh, string Name, ModelingTarget Target, string SceneId,
    string ObjectId, string Original)
{
    public static string FileName(string name)
    {
        string stem = name.Trim();
        if (stem.EndsWith(".glb", StringComparison.OrdinalIgnoreCase)) stem = stem[..^4].Trim();
        if (stem.Length is 0 or > 248 || stem.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || stem is "." or "..")
            throw new InvalidDataException("Use um nome de arquivo válido com até 248 caracteres.");
        return stem + ".glb";
    }

    public AssetChange Build(JsonObject project, JsonObject catalog)
    {
        string name = FileName(Name);
        var bytes = ModelingFiles.Encode(Mesh);
        ModelInfo.Inspect(bytes);
        var payload = new AssetPayload("model", name, "data:model/gltf-binary;base64," + Convert.ToBase64String(bytes));
        if (Target == ModelingTarget.Update)
        {
            var source = project.Item("assets", Original);
            if (source == null || source.S("kind") != "model" || ModelingFiles.Decode(AssetPayload.From(source).Bytes()) == null)
                throw new InvalidDataException("Só a malha de origem criada pela Modelagem pode ser atualizada.");
            return AssetsLibrary.Revise(project, Original, name, payload, false);
        }
        var draft = project.DeepClone().AsObject();
        draft["assets"] ??= new JsonArray();
        if (draft.A("assets").Count >= 2000) throw new InvalidDataException("O projeto admite até 2.000 recursos.");
        string assetId = Id();
        var names = draft.Objects("assets").Select(a => a.S("name")).ToHashSet(StringComparer.OrdinalIgnoreCase);
        string stem = Path.GetFileNameWithoutExtension(name);
        for (int suffix = 2; names.Contains(name); suffix++) name = $"{stem} ({suffix}).glb";
        draft.A("assets").Add(payload.Object(assetId, name));
        if (Target != ModelingTarget.Library)
        {
            var scene = draft.Item("scenes", SceneId) ?? throw new InvalidDataException("Cena não encontrada.");
            JsonObject entity;
            if (Target == ModelingTarget.Create)
            {
                if (scene.A("entities").Count >= 8192) throw new InvalidDataException("A cena admite até 8.192 objetos.");
                entity = catalog["entity"]!.DeepClone().AsObject();
                entity["name"] = Path.GetFileNameWithoutExtension(name);
                entity["id"] = ObjectId;
                scene.A("entities").Add(entity);
            }
            else
            {
                entity = scene.Item("entities", ObjectId) ?? throw new InvalidDataException("Objeto não encontrado.");
                if (entity.B("locked")) throw new InvalidDataException("Desbloqueie o objeto para trocar sua malha.");
            }
            entity["mesh"] ??= catalog["defaults"]!["mesh"]!.DeepClone();
            var mesh = entity["mesh"]!.AsObject();
            mesh.Remove("material");
            mesh.Remove("sheet");
            mesh["shape"] = "model"; mesh["asset"] = assetId; mesh["clip"] = "";
            mesh["color"] = "#ffffff";
        }
        if (Encoding.UTF8.GetByteCount(draft.ToJsonString()) > 96L * 1024 * 1024)
            throw new InvalidDataException("O projeto excede 96 MiB com a nova malha.");
        return new(draft, "models", assetId, "Modelagem   ·   " + name);
    }
}
