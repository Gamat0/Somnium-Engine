// SPDX-License-Identifier: MIT
using static Somnium.Windows.SceneData;

namespace Somnium.Windows;

public enum SceneShading { Shaded, Wire, ShadedWire, Albedo, Normals, UV, Depth, Roughness, Metallic }
public readonly record struct DrawEvent(int Number, string SubjectId, string Name, string Stage, int Triangles,
    int Mesh, int Texture, uint Shader, bool CastsShadow, float Opacity);

public sealed partial class SceneRenderer
{
    public SceneShading Shading { get; set; }
    public bool InspectCommands { get; set; }
    public int CommandLimit { get; set; } = -1;
    readonly List<string> drawIds = [];
    readonly List<DrawEvent> operations = [];
    public IReadOnlyList<DrawEvent> DrawEvents => operations;
    void PrepareDebugRendering()
    {
        if (Shading == SceneShading.Shaded) return;
        var flags = Shading switch
        {
            SceneShading.Wire or SceneShading.ShadedWire => DrawFlags.Wireframe,
            SceneShading.Albedo => DrawFlags.Albedo,
            SceneShading.Normals => DrawFlags.Normals,
            SceneShading.UV => DrawFlags.UV,
            SceneShading.Depth => DrawFlags.Depth,
            SceneShading.Roughness => DrawFlags.Roughness,
            SceneShading.Metallic => DrawFlags.Metallic,
            _ => (DrawFlags)0
        };
        int total = draws.Count;
        for (int i = 0; i < total; i++)
        {
            var draw = draws[i]; if ((draw.Flags & DrawFlags.Overlay) != 0) continue;
            draw.Flags |= flags;
            if (Shading == SceneShading.ShadedWire)
            {
                draw.Flags &= ~DrawFlags.CastShadow; draws.Add(draw); drawIds.Add(drawIds[i]);
                TriangleCount += geometries[draw.Mesh].Indices.Length / 3;
            }
            else draws[i] = draw;
        }
    }
    int RecordDrawList(string camera, int previousTriangles)
    {
        int count = InspectCommands && CommandLimit >= 0 ? Math.Clamp(CommandLimit - DrawCount, 0, draws.Count) : draws.Count;
        DrawCount += count;
        if (!InspectCommands) return count;
        TriangleCount = previousTriangles;
        for (int i = 0; i < draws.Count; i++)
        {
            var d = draws[i]; int triangles = geometries[d.Mesh].Indices.Length / 3;
            if (i < count) TriangleCount += triangles;
            string id = drawIds[i];
            var title = byId.TryGetValue(id, out var n) ? Text(n.Entity["name"], id) :
                (d.Flags & DrawFlags.Backdrop) != 0 ? "Céu e grade" : "Interface";
            string stage = (d.Flags & DrawFlags.Overlay) != 0 ? "Sobreposição" : (d.Flags & DrawFlags.Wireframe) != 0 ? "Arestas" :
                (d.Flags & DrawFlags.Additive) != 0 ? "Aditivo" : (d.Flags & DrawFlags.AlphaWrite) != 0 ? "Alfa + Z" :
                (d.Flags & DrawFlags.Alpha) != 0 ? "Transparente" : "Opaco";
            if (camera.Length > 0) stage = camera + " · " + stage;
            operations.Add(new(operations.Count + 1, id, title, stage, triangles, d.Mesh, d.Texture, d.Program, (d.Flags & DrawFlags.CastShadow) != 0, d.Color.W));
        }
        return count;
    }
}
