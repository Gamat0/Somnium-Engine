// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal static class TerrainNeighbors
{
    static Vector3 Scale(JsonObject e) => SceneData.Vec(e["scale"], Vector3.One);
    static Vector3 Position(JsonObject e) => SceneData.Vec(e["position"]);
    static bool AxisAligned(JsonObject e)
    {
        var s = Scale(e);
        var r = SceneData.Vec(e["rotation"]);
        return e.S("parent") == "" && r.X % 360 == 0 && r.Y % 360 == 0 && r.Z % 360 == 0 &&
            s.X >= .001f && s.Y > 0 && s.Z >= .001f && e["terrain"] != null && e["mesh"].S("shape") == "terrain";
    }
    static IEnumerable<JsonObject> Others(JsonObject scene, JsonObject source) =>
        scene["entities"]!.AsArray().OfType<JsonObject>().Where(e => e != source && e["terrain"] != null);
    static Vector3 Step(JsonObject e, int x, int z) => Position(e) + new Vector3(x, 0, z) * Scale(e);

    public static JsonObject Create(JsonObject scene, JsonObject source, int dx, int dz, string id)
    {
        if (!AxisAligned(source) || source.B("locked") || Math.Abs(dx) + Math.Abs(dz) != 1)
            throw new InvalidOperationException("Use um terreno desbloqueado na raiz, sem rotação e com escala positiva.");
        var position = Step(source, dx, dz);
        if (scene["entities"]!.AsArray().Count >= 8192 || Math.Abs(position.X) > 1e6f || Math.Abs(position.Z) > 1e6f)
            throw new InvalidOperationException("O novo terreno excederia os limites da cena.");
        if (Others(scene, source).Any(other => Vector3.DistanceSquared(Position(other), position) < 1e-8f))
            throw new InvalidOperationException("Já existe um terreno nessa posição.");
        var data = new LandscapeData(source, true);
        var recipe = data.Recipe ?? new TerrainRecipe();
        recipe = recipe with { OffsetX = recipe.OffsetX + dx, OffsetZ = recipe.OffsetZ + dz };
        if (recipe != recipe.Validated()) throw new InvalidOperationException("O limite de deslocamento do gerador foi atingido.");
        var next = source["terrain"]!.DeepClone().AsObject();
        string group = next.S("group");
        if (group == "") group = id;
        next["group"] = group;
        next["generator"] = recipe.ToJson();
        next.Remove("paint");
        next.Remove("holes");
        var values = TerrainGenerator.Generate(data.Detail, (int)data.Seed, recipe);
        var clone = new JsonObject();
        foreach (string key in new[] { "active", "rotation", "scale", "renderLayer", "mesh" })
            if (source[key] != null) clone[key] = source[key]!.DeepClone();
        clone["id"] = id;
        clone["name"] = $"Terreno ({position.X:0.###}, {position.Z:0.###})";
        clone["parent"] = ""; clone["tag"] = ""; clone["prefab"] = ""; clone["locked"] = false;
        clone["active"] = true;
        clone["position"] = new JsonArray(position.X, position.Y, position.Z);
        clone["terrain"] = next;
        foreach (var other in Others(scene, source).Where(o => o["terrain"].S("group") == group).Append(source))
            if (Adjacent(clone, other, out int x, out int z))
                CopyEdge(new LandscapeData(other, true), data, values, -x, -z, true);
        next["heights"] = JsonSerializer.SerializeToNode(values);
        return clone;
    }

    static bool Adjacent(JsonObject a, JsonObject b, out int x, out int z)
    {
        var d = (Position(b) - Position(a)) / Scale(a);
        x = (int)MathF.Round(d.X);
        z = (int)MathF.Round(d.Z);
        return AxisAligned(b) && Scale(a) == Scale(b) && Math.Abs(d.Y) < .00001f &&
            MathF.Abs(d.X - x) < .0001f && MathF.Abs(d.Z - z) < .0001f &&
            x is >= -1 and <= 1 && z is >= -1 and <= 1 && (x != 0 || z != 0);
    }

    // x e z são o deslocamento do destino em relação à origem.
    static bool CopyEdge(LandscapeData source, LandscapeData target, float[] values, int x, int z, bool blend)
    {
        if (target.Height == 0 && source.Height != 0) return false;
        bool changed = false;
        int band = blend ? Math.Max(1, target.Detail / 10) : 1;
        // O quarto terreno de uma junção 2 × 2 compartilha somente a quina.
        int last = x != 0 && z != 0 ? 0 : target.Detail;
        for (int i = 0; i <= last; i++)
        {
            float u = (float)i / target.Detail - .5f;
            float h = source.Detail == target.Detail ?
                source.At(x == 0 ? i : x > 0 ? source.Detail : 0, z == 0 ? i : z > 0 ? source.Detail : 0)
                : Geometry.TerrainSample(x == 0 ? u : .5f * x, z == 0 ? u : .5f * z, source.Seed, source.Elevation);
            if (source.Height != target.Height) h = Math.Clamp(h * source.Height / target.Height, -1e6f, 1e6f);
            int start = (x == 0 ? i : x > 0 ? 0 : target.Detail) + (z == 0 ? i : z > 0 ? 0 : target.Detail) * target.Side;
            float difference = h - values[start];
            if (difference == 0) continue;
            changed = true;
            values[start] = h;
            // As quinas pertencem também ao vizinho perpendicular.
            for (int j = 1; j < band && i > 0 && i < target.Detail; j++)
            {
                int dest = start + j * (x + z * target.Side);
                float strength = 1 - (float)j / band;
                values[dest] = Math.Clamp(values[dest] + difference * strength * strength, -1e6f, 1e6f);
            }
        }
        return changed;
    }

    public static void Align(JsonObject scene, JsonObject source)
    {
        string group = source["terrain"].S("group");
        if (group == "" || !AxisAligned(source)) return;
        var origin = new LandscapeData(source, true);
        foreach (var neighbor in Others(scene, source))
        {
            if (neighbor.B("locked") || neighbor["terrain"].S("group") != group ||
                !Adjacent(source, neighbor, out int x, out int z)) continue;
            var target = new LandscapeData(neighbor, true);
            if (CopyEdge(origin, target, target.Elevation, x, z, false))
                neighbor["terrain"]!["heights"] = JsonSerializer.SerializeToNode(target.Elevation);
        }
    }
}
