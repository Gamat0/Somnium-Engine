// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    [Flags]
    enum GridAxes { X = 1, Y = 2, Z = 4, All = X | Y | Z }

    bool absoluteSnap, alignAsGroup;
    float rotationStep = 15, scaleStep = .1f;
    GridAxes gridAxes = GridAxes.All;

    static float SnapTo(float value, float unit) =>
        (float)(Math.Round((double)value / unit, MidpointRounding.AwayFromZero) * unit);

    // O arraste usa um único pivô para o grupo. A grade absoluta é mundial.
    // Em Local, quantize a distância na alça antes de projetá-la no mundo.
    Vector3 MoveOffset(Vector3 offset, float distance, bool snap, bool absolute)
    {
        if (dragAxis >= 0)
        {
            if (snap && absolute && !localAxes)
            {
                if (Math.Abs(distance) < 1e-6f) return Vector3.Zero;
                distance = SnapTo(dragPivot[dragAxis] + distance, gridStep) - dragPivot[dragAxis];
            }
            else if (snap) distance = SnapTo(distance, snapUnit);
            return dragAxisWorld * distance;
        }
        if (!snap) return offset;
        for (int axis = 0; axis < 3; axis++)
        {
            if (absolute && !localAxes)
                offset[axis] = Math.Abs(offset[axis]) < 1e-6f ? 0 :
                    SnapTo(dragPivot[axis] + offset[axis], gridStep) - dragPivot[axis];
            else offset[axis] = SnapTo(offset[axis], snapUnit);
        }
        return offset;
    }

    static bool ValidPlacement(Vector3 value) =>
        Math.Abs(value.X) <= 1e6f && Math.Abs(value.Y) <= 1e6f && Math.Abs(value.Z) <= 1e6f;

    Vector3 GridCorrection(Vector3 position, GridAxes axes)
    {
        var delta = Vector3.Zero;
        for (int axis = 0; axis < 3; axis++)
        {
            if (((int)axes & (1 << axis)) == 0) continue;
            float n = position[axis], target = SnapTo(n, gridStep);
            // Evita uma nova operação por resíduos da inversão do pai.
            if (Math.Abs(target - n) > Math.Max(1e-6f, 2 * Math.Abs(MathF.BitIncrement(n) - n)))
                delta[axis] = target - n;
        }
        return delta;
    }

    void AlignToGrid(GridAxes axes, bool asGroup = false)
    {
        if (!EditingView || viewportDrag != DragKind.None || axes == 0) return;
        if (needsFrame) DrawFrame();
        var roots = ViewportRoots().ToArray();
        if (roots.Length == 0) { Log("Selecione objetos visíveis, ativos e desbloqueados na Cena."); return; }
        var common = asGroup ? GridCorrection(TransformOrigin(roots), axes) : Vector3.Zero;
        var edits = new List<(JsonObject Entity, JsonArray Position)>();
        foreach (var root in roots)
        {
            var delta = asGroup ? common : GridCorrection(root.World.Translation, axes);
            if (delta == Vector3.Zero) continue;
            var local = root.Position + Vector3.TransformNormal(delta, root.Inverse);
            if (!ValidPlacement(local))
            {
                Log("Alinhamento cancelado. A posição local de " + root.Entity.S("name") + " excederia o limite da cena.");
                return;
            }
            if (local == root.Position) continue;
            var position = root.Initial.Position.DeepClone().AsArray();
            for (int i = 0; i < 3; i++)
                if (local[i] != root.Position[i]) position[i] = local[i];
            edits.Add((root.Entity, position));
        }
        if (edits.Count == 0) { Log("A seleção já está alinhada nos eixos escolhidos."); return; }
        Change(() =>
        {
            foreach (var (entity, position) in edits) entity["position"] = position;
        });
        needsFrame = true;
        Log($"Grade de {gridStep} u   ·   {edits.Count} objeto(s) alinhado(s)   ·   {axes}");
    }

    void ToggleSnap()
    {
        if (!EditingView || viewportDrag != DragKind.None) return;
        snapEnabled = !snapEnabled;
        needsFrame = true;
    }

    void GridOptions()
    {
        if (!EditingView || viewportDrag != DragKind.None) return;
        viewportMenu = ViewMenu.None;
        using var window = new GridDialog(this);
        if (window.ShowDialog(this) == DialogResult.OK) window.Apply(this);
        view.Focus(); needsFrame = true;
    }
}
