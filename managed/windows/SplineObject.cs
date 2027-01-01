// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

// Prévia de posicionamento. Os materiais e as imagens originais continuam no
// componente das cópias. A prévia de objeto usa geometria estática e cor.
internal sealed class SplineObject
{
    public Geometry Geometry { get; }
    readonly Vector3 scale, color, rotation;

    public SplineObject(JsonObject project, JsonObject entity)
    {
        if (entity["mesh"] is not JsonObject mesh) throw new InvalidDataException("O objeto não tem malha.");
        string shape = mesh.S("shape");
        scale = SceneData.Vec(entity["scale"], Vector3.One);
        rotation = SceneData.Vec(entity["rotation"]) * (MathF.PI / 180);
        if (shape == "model")
        {
            var asset = project.Item("assets", mesh.S("asset")) ?? throw new InvalidDataException("Modelo não encontrado.");
            var model = ModelingFiles.ReadGlb(AssetPayload.From(asset).Bytes(), true, out _) ??
                throw new InvalidDataException("O GLB precisa conter geometria estática.");
            Geometry = model.MakeGeometry();
            color = Vector3.One;
        }
        else
        {
            if (shape is "terrain" or "text" or "sprite")
                throw new InvalidDataException("A prévia de geometria aceita primitivas e modelos GLB estáticos.");
            Geometry = Geometry.Shape(shape);
            var material = project.Item("materials", mesh.S("material"));
            color = SceneData.Rgb((material ?? mesh)["color"], Vector3.One);
        }
    }

    public DrawData Draw(SplineFrame frame, SplinePlacement placement, bool highlight)
    {
        var basis = placement.Facing switch
        {
            SplineFacing.Back => Matrix4x4.CreateRotationY(MathF.PI) * frame.Matrix,
            SplineFacing.Forward => frame.Matrix,
            _ => Matrix4x4.CreateFromYawPitchRoll(rotation.Y, rotation.X, rotation.Z)
        };
        basis.Translation = placement.Position(frame);
        return new(5, Matrix4x4.CreateScale(scale) * basis)
        {
            Color = new(color, 1),
            EmissionMetal = highlight ? new(.6f, .17f, .02f, 0) : default
        };
    }
}
