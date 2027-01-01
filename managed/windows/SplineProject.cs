// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text;

namespace Somnium.Windows;

internal enum SplineOutput { Scene, Library, Update, Scatter, Animate }
internal enum SplineFacing { Keep, Forward, Back }
internal sealed record SplinePlacement(string EntityId, int Copies = 12, bool IncludeEnds = true,
    SplineFacing Facing = SplineFacing.Forward, bool Anchor = false, double Duration = 5, bool Loop = true, bool PingPong = false,
    float Lateral = 0, float Lift = 0)
{
    public Vector3 Position(SplineFrame sample) => sample.Point + Lateral * sample.Right + Lift * sample.Up;

    public void Validate()
    {
        if (Copies is < 1 or > 512 || !double.IsFinite(Duration) || Duration is < .01 or > 3600 || !Enum.IsDefined(Facing))
            throw new InvalidDataException("Use de 1 a 512 cópias e uma duração entre 0,01 e 3.600 segundos.");
        if (!float.IsFinite(Lateral + Lift) || Math.Abs(Lateral) > 10000 || Math.Abs(Lift) > 10000)
            throw new InvalidDataException("Use deslocamentos laterais e verticais de até 10 mil unidades.");
    }
}

internal sealed record SplineSource(SplineCurve Curve, string Name, string Resource, int References, string Note)
{
    public static SplineSource Read(JsonObject project, JsonObject? target, string selectedAsset)
    {
        var resource = project.Item("assets", selectedAsset);
        if (resource.S("kind") != "model" && target?["mesh"].S("shape") == "model")
            resource = project.Item("assets", target["mesh"].S("asset"));
        string note = "";
        if (resource != null && resource.S("kind") == "model")
        {
            try
            {
                var path = SplineFile.Decode(AssetPayload.From(resource).Bytes());
                if (path != null)
                {
                    _ = new SplineMesh(path);
                    return new(path, Path.GetFileNameWithoutExtension(resource.S("name")), resource.S("id"),
                        AssetsLibrary.References(project, resource.S("id")).Count, "Curva e alças recuperadas do GLB.");
                }
                note = "Este modelo não contém uma curva editável. Uma nova curva foi aberta.";
            }
            catch (Exception e) when (e is ArgumentException or FormatException or JsonException or InvalidDataException
                or InvalidOperationException or OverflowException)
            {
                note = e.Message + " Uma nova curva foi aberta.";
            }
        }
        return new(SplineCurve.Preset(0), "Curva", "", 0, note);
    }
}

internal sealed record SplineSave(SplineCurve Curve, string Name, SplineOutput Target, string SceneId,
    string ObjectId, string Original, SplinePlacement Placement)
{
    static JsonArray V(Vector3 p) => new(p.X, p.Y, p.Z);

    public AssetChange Build(JsonObject project, JsonObject catalog)
    {
        Placement.Validate();
        string fileName = ModelingSave.FileName(Name);
        var bytes = SplineFile.Encode(Curve);
        ModelInfo.Inspect(bytes);
        var payload = new AssetPayload("model", fileName, "data:model/gltf-binary;base64," + Convert.ToBase64String(bytes));
        var original = project.Item("assets", Original);
        if (Target == SplineOutput.Update)
        {
            if (original == null || original.S("kind") != "model" || SplineFile.Decode(AssetPayload.From(original).Bytes()) == null)
                throw new InvalidDataException("Apenas um GLB de origem com a curva editável pode ser atualizado.");
            return AssetsLibrary.Revise(project, Original, fileName, payload, false);
        }
        var draft = project.DeepClone().AsObject();
        draft["assets"] ??= new JsonArray();
        string id = Id(), title = Path.GetFileNameWithoutExtension(fileName);
        if (Target is SplineOutput.Scatter or SplineOutput.Animate && original.S("data") == payload.Content)
            id = Original;
        else
        {
            if (draft.A("assets").Count >= 2000) throw new InvalidDataException("O projeto já contém 2.000 recursos.");
            var names = draft.Objects("assets").Select(a => a.S("name")).ToHashSet(StringComparer.OrdinalIgnoreCase);
            for (int suffix = 2; names.Contains(fileName); suffix++) fileName = $"{title} ({suffix}).glb";
            draft.A("assets").Add(payload.Object(id, fileName));
        }
        var scene = draft.Item("scenes", SceneId) ?? throw new InvalidDataException("Cena não encontrada.");
        var entities = scene.A("entities");
        JsonObject NewObject(string name, string key)
        {
            if (entities.Count >= 8192) throw new InvalidDataException("A cena admite até 8.192 objetos.");
            var entity = catalog["entity"]!.DeepClone().AsObject();
            entity["id"] = key;
            entity["name"] = name.Length <= 256 ? name : name[..256];
            entities.Add(entity);
            return entity;
        }
        string message = fileName;
        if (Target == SplineOutput.Scene)
        {
            var item = NewObject(Path.GetFileNameWithoutExtension(fileName), ObjectId);
            var mesh = catalog["defaults"]!["mesh"]!.DeepClone().AsObject();
            mesh["shape"] = "model"; mesh["asset"] = id; mesh["color"] = "#ffffff";
            item["mesh"] = mesh;
        }
        else if (Target is SplineOutput.Scatter or SplineOutput.Animate)
        {
            var target = scene.Item("entities", Placement.EntityId) ?? throw new InvalidDataException("Escolha um objeto da cena.");
            var samples = new SplineSamples(Curve);
            var offset = Placement.Anchor ? SceneData.Vec(target["position"]) - Placement.Position(samples.Frames[0]) : Vector3.Zero;
            if (Target == SplineOutput.Scatter)
            {
                if (target["mesh"] is not JsonObject sourceMesh || sourceMesh.S("shape") == "terrain")
                    throw new InvalidDataException("Escolha um objeto com uma malha, sprite ou texto para gerar cópias visuais.");
                var group = NewObject(title + " • Cópias", ObjectId);
                group["parent"] = target.S("parent");
                group["position"] = V(offset);
                int index = 0;
                foreach (var frame in samples.Distribute(Placement.Copies, Placement.IncludeEnds))
                {
                    string suffix = " " + (++index).ToString("D3");
                    string baseName = target.S("name");
                    var item = NewObject(baseName[..Math.Min(256 - suffix.Length, baseName.Length)] + suffix, Id());
                    item["parent"] = ObjectId;
                    item["position"] = V(Placement.Position(frame));
                    item["rotation"] = Placement.Facing == SplineFacing.Keep ? target["rotation"]!.DeepClone()
                        : V(frame.Euler(Placement.Facing == SplineFacing.Back));
                    item["scale"] = target["scale"]!.DeepClone();
                    item["mesh"] = sourceMesh.DeepClone();
                }
                message = $"{Placement.Copies} cópias visuais de " + target.S("name");
            }
            else
            {
                if (target.B("locked")) throw new InvalidDataException("Desbloqueie o objeto antes de animá-lo.");
                if (target["stateMachine"] != null)
                    throw new InvalidDataException("O controlador já dirige a animação deste objeto. Escolha outro objeto.");
                target["animator"] = Clip(target["animator"] as JsonObject, samples, offset);
                message = "Trajetória de " + target.S("name");
            }
        }
        if (Encoding.UTF8.GetByteCount(draft.ToJsonString()) > 96L * 1024 * 1024)
            throw new InvalidDataException("O projeto resultante excederia 96 MiB.");
        return new(draft, "models", id, "Curvas   ·   " + message);
    }

    JsonObject Clip(JsonObject? previous, SplineSamples samples, Vector3 offset)
    {
        bool rotate = Placement.Facing != SplineFacing.Keep;
        var keys = new JsonArray();
        foreach (var key in previous.Objects("keys"))
        {
            string lane = key.S("track");
            if (lane is "x" or "y" or "z" || rotate && lane is "rx" or "ry" or "rz") continue;
            var copy = key.DeepClone().AsObject();
            copy["time"] = Math.Clamp(key.N("time") * Placement.Duration / previous.N("duration", 1), -1e6, 1e6);
            keys.Add(copy);
        }

        // A malha e o clipe são independentes. O runtime interpola trilhas
        // lineares da Somnium, com amostras uniformes por comprimento de arco.
        int count = Math.Clamp(Curve.Resolution * Curve.Segments * 2, 32, 1024);
        var times = new SortedSet<double>();
        for (int i = 0; i <= count; i++) times.Add((double)i / count);
        // Inclua os nós nas amostras para também passar exatamente pelas
        // quinas de segmentos lineares com comprimentos diferentes.
        for (int i = 1; i < Curve.Segments; i++)
        {
            double f = samples.Knot(i).Distance / samples.Length;
            if (Math.Abs(f - Math.Round(f * count) / count) > 1e-8) times.Add(f);
        }
        if (keys.Count + times.Count * (rotate ? 6 : 3) > 10000)
            throw new InvalidDataException("O clipe excederia 10 mil chaves. Reduza a resolução ou remova trilhas antigas.");
        var last = Vector3.Zero;
        foreach (double fraction in times)
        {
            double time = Placement.Duration * fraction;
            var frame = samples.Fraction(fraction);
            var position = Placement.Position(frame) + offset;
            void Add(string lane, double value)
            {
                keys.Add(new JsonObject { ["time"] = time, ["track"] = lane, ["value"] = value, ["ease"] = "linear" });
            }
            Add("x", position.X); Add("y", position.Y); Add("z", position.Z);
            if (rotate)
            {
                var e = frame.Euler(Placement.Facing == SplineFacing.Back);
                if (fraction > 0)
                    for (int j = 0; j < 3; j++) e[j] += MathF.Round((last[j] - e[j]) / 360) * 360;
                Add("rx", e.X); Add("ry", e.Y); Add("rz", e.Z);
                last = e;
            }
        }
        return new()
        {
            ["duration"] = Placement.Duration,
            ["auto"] = true,
            ["loop"] = Placement.Loop,
            ["pingpong"] = Placement.PingPong,
            ["keys"] = keys
        };
    }
}
