// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json.Nodes;
using static Somnium.Windows.SceneData;

namespace Somnium.Windows;

// A seleção é feita por câmera antes da construção de malhas e do envio das luzes.
// Não mexe no estado ativo da simulação. Um filho sem nível é parte permanente do grupo.
public sealed partial class SceneRenderer
{
    bool hasLod;
    internal readonly record struct DetailSelection(int Index, float Fraction);
    readonly Dictionary<string, DetailSelection> levels = new(StringComparer.Ordinal);
    internal IReadOnlyDictionary<string, DetailSelection> Levels => levels;
    public int HiddenByDetail { get; private set; }
    static float MaxAxis(in Matrix4x4 m)
    {
        float x = m.M11 * m.M11 + m.M12 * m.M12 + m.M13 * m.M13;
        float y = m.M21 * m.M21 + m.M22 * m.M22 + m.M23 * m.M23;
        float z = m.M31 * m.M31 + m.M32 * m.M32 + m.M33 * m.M33;
        return MathF.Sqrt(MathF.Max(x, MathF.Max(y, z)));
    }
    void ComputeLevels(Vector3 eye, float projectionY)
    {
        levels.Clear(); HiddenByDetail = 0;
        if (!hasLod) return;
        foreach (var n in nodes)
        {
            // Cada câmera tem distância e projeção próprias no mesmo quadro.
            n.DetailResolved = false;
            n.DetailVisible = true;
            if (n.Entity["lodGroup"] is not JsonObject group || group["heights"] is not JsonArray heights) continue;
            float distance = orthographic ? 1 : MathF.Max(Vector3.Distance(eye, n.World.Translation), 1e-5f);
            float fraction = Number(group["size"], 1) * MaxAxis(n.World) * MathF.Abs(projectionY) * .5f / distance;
            int index = -1;
            for (int i = 0; i < heights.Count; i++) if (fraction >= Number(heights[i])) { index = i; break; }
            levels[n.Id] = new(index, fraction);
        }
        foreach (var n in nodes) if (n.Active && !ShowDetail(n)) HiddenByDetail++;
    }
    bool ShowDetail(Node n)
    {
        if (n.DetailResolved) return n.DetailVisible;
        n.DetailResolved = true;
        if (!byId.TryGetValue(n.ParentId, out var parent)) return true;
        n.DetailVisible = ShowDetail(parent) &&
            (n.Entity["lodIndex"] == null || !levels.TryGetValue(parent.Id, out var selection) ||
            selection.Index == (int)Number(n.Entity["lodIndex"]));
        return n.DetailVisible;
    }
}
