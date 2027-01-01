// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    // Somente formas cuja geometria estática é a mesma da Cena. Um modelo
    // importado ou deformado não pode ser aproximado pela sua caixa de limites.
    static readonly Dictionary<string, Vector3[]> snapShapes = new[] { "box", "plane", "crystal" }
        .ToDictionary(shape => shape, shape => Geometry.Shape(shape).Vertices.Select(v => v.Position).Distinct().ToArray());
    readonly record struct SnapPoint(Vector3 World, Vector2 Screen, float Depth);
    readonly List<SnapPoint> vertexCandidates = [];
    bool vertexMode;
    Keys vertexHeld;
    Vector3? vertexFrom, vertexTo;
    Point? vertexCursor;
    bool UsingVertices => currentTool == SceneTool.Move && (vertexMode || vertexHeld != Keys.None);

    void ToggleVertices()
    {
        if (!EditingView || viewportDrag != DragKind.None) return;
        vertexMode = !vertexMode;
        if (vertexMode) currentTool = SceneTool.Move;
        vertexCursor = null;
        needsFrame = true;
    }

    IEnumerable<SnapPoint> Vertices(JsonObject entity, Matrix4x4 matrix)
    {
        if (!snapShapes.TryGetValue(entity["mesh"].S("shape"), out var vertices)) yield break;
        var eye = EyePose().Translation;
        foreach (var local in vertices)
        {
            var world = Vector3.Transform(local, matrix);
            if (gpu!.ScreenPoint(world) is not { } screen || !view.ClientRectangle.Contains(Point.Round(screen))) continue;
            yield return new(world, V2(screen), Vector3.DistanceSquared(eye, world));
        }
    }

    static Vector3? ClosestVertex(IEnumerable<SnapPoint> candidates, Point point)
    {
        float best = 16 * 16, depth = float.MaxValue;
        Vector3? result = null;
        foreach (var candidate in candidates)
        {
            float d = Vector2.DistanceSquared(candidate.Screen, V2(point));
            if (d > best || d == best && candidate.Depth >= depth) continue;
            result = candidate.World; best = d; depth = candidate.Depth;
        }
        return result;
    }

    Vector3? SourceVertex(TransformTarget[] roots, Point point) =>
        ClosestVertex(roots.SelectMany(root => Vertices(root.Entity, root.World)), point);

    void BeginVertexDrag(Point point, bool pivot)
    {
        var roots = ViewportRoots().ToArray();
        if (roots.Length == 0) return;
        var source = pivot ? TransformOrigin(roots) : SourceVertex(roots, point);
        if (source == null) { Log("Aproxime o ponteiro de um vértice da seleção ou use Shift para mover pelo pivô."); return; }
        BeginTransform(DragKind.Move, -1, Vector2.Zero);
        if (targets.Count == 0) return;
        vertexFrom = source;
        vertexTo = null;
        var moving = roots.Select(x => x.Entity.S("id")).ToHashSet();
        var map = scene.Objects("entities").ToDictionary(e => e.S("id"));
        foreach (var entity in map.Values)
        {
            if (!snapShapes.ContainsKey(entity["mesh"].S("shape"))) continue;
            var node = entity;
            bool skip = false;
            for (int depth = 0; node != null && depth <= 64; depth++, node = map.GetValueOrDefault(node.S("parent")))
            {
                string id = node.S("id");
                if (moving.Contains(id) || gpu!.Hidden.Contains(id) || !node.B("active", true))
                {
                    skip = true; break;
                }
            }
            if (!skip) vertexCandidates.AddRange(Vertices(entity, SceneData.Transform(entity) * ParentWorld(entity, map)));
        }
        transformReadout = "Vértice   ·   Aproxime o ponteiro do destino";
    }

    void DrawVertexAnchor(Graphics g, TransformTarget[] roots)
    {
        var anchor = vertexTo ?? vertexFrom;
        if (anchor == null && UsingVertices && vertexCursor is Point cursor && roots.Length > 0)
            anchor = SourceVertex(roots, cursor);
        if (anchor == null || gpu!.ScreenPoint(anchor.Value) is not { } at) return;
        using var edge = new Pen(Color.Black, 4);
        using var ink = new Pen(vertexTo != null ? Color.LimeGreen : Color.Gold, 2);
        foreach (var pen in new[] { edge, ink }) g.DrawRectangle(pen, at.X - 5, at.Y - 5, 10, 10);
    }

    void ReleaseVertexKey()
    {
        if (vertexHeld == Keys.None) return;
        vertexHeld = Keys.None;
        if (!vertexMode && vertexFrom != null) EndEditDrag();
        vertexCursor = null; needsFrame = true;
    }
}
