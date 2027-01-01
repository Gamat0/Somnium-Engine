// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

public sealed partial class SceneRenderer
{
    // Sem câmera, materiais ou GPU. A transformação do dono será aplicada
    // pelo corpo da Somnium. Inclua uma única vez a hierarquia interna do GLB.
    internal static IEnumerable<(Geometry Mesh, Matrix4x4 Pose)> CollisionGeometry(byte[] bytes, string clip) =>
        GlbAsset.Load(null, bytes).CollisionGeometry(clip);

    sealed partial class GlbAsset
    {
        public IEnumerable<(Geometry, Matrix4x4)> CollisionGeometry(string clip)
        {
            PoseAt(null, clip, 0);
            foreach (var part in parts)
                foreach (var primitive in part.Primitives)
                {
                    var matrix = world[part.Index];
                    var source = part.DynamicSlot < 0 ? primitive.Geometry :
                        new DeformedMesh().Evaluate(primitive, part.Skin, morphWeights[part.Index], matrix);
                    yield return (source, part.Skin == null ? matrix : Matrix4x4.Identity);
                }
        }
    }
}
