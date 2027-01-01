// SPDX-License-Identifier: MIT
using System.Drawing;
using System.Numerics;

namespace Somnium.Windows;

public sealed partial class SceneRenderer
{
    public PointF? ScreenPoint(Vector3 world)
    {
        Vector4 p = Vector4.Transform(new Vector4(world, 1), viewProjection);
        if (p.W <= 0 || p.Z < 0 || p.Z > p.W) return null;
        return new PointF((1 + p.X / p.W) * Width / 2, (1 - p.Y / p.W) * Height / 2);
    }

    Vector3 Unproject(int x, int y, float depth)
    {
        var point = new Vector4(x * 2f / Width - 1, 1 - y * 2f / Height, depth, 1);
        var h = Vector4.Transform(point, inverseViewProjection);
        return new(h.X / h.W, h.Y / h.W, h.Z / h.W);
    }

    public Vector3 WorldPoint(int x, int y, Vector3 atDepth)
    {
        Vector4 p = Vector4.Transform(new Vector4(atDepth, 1), viewProjection);
        if (p.W <= 0) return atDepth;
        return Unproject(x, y, p.Z / p.W);
    }

    // O raio usa o mesmo viewport e a mesma matriz do último quadro.
    // Transformamos o raio, não a malha. O parâmetro de distância permanece
    // comparável entre objetos mesmo com escalas diferentes.
    public string? Pick(int x, int y, bool editor = false)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height) return null;
        var origin = Unproject(x, y, 0);
        var ray = Vector3.Normalize(Unproject(x, y, .5f) - origin);
        float nearest = float.PositiveInfinity;
        string? selected = null;
        foreach (var (id, draw) in pickable)
        {
            if (editor && SceneData.Flag(byId[id].Entity["locked"])) continue;
            if (!Matrix4x4.Invert(draw.World, out var inverse)) continue;
            var local = Vector3.Transform(origin, inverse);
            var direction = Vector3.TransformNormal(ray, inverse);
            var mesh = geometries[draw.Mesh];
            var points = mesh.Vertices;
            var indices = mesh.Indices;
            // det positivo indica a frente local, inclusive em instâncias espelhadas.
            bool cullBack = (draw.Flags & DrawFlags.CullBack) != 0;
            bool cullFront = (draw.Flags & DrawFlags.CullFront) != 0;
            for (int i = 0; i + 2 < indices.Length; i += 3)
            {
                Vector3 a = points[indices[i]].Position;
                Vector3 e1 = points[indices[i + 1]].Position - a;
                Vector3 e2 = points[indices[i + 2]].Position - a;
                Vector3 p = Vector3.Cross(direction, e2);
                float det = Vector3.Dot(e1, p);
                if (MathF.Abs(det) < 1e-10f || (cullBack && det < 0) || (cullFront && det > 0)) continue;
                Vector3 t = local - a;
                float u = Vector3.Dot(t, p) / det;
                if (u < 0 || u > 1) continue;
                Vector3 q = Vector3.Cross(t, e1);
                float v = Vector3.Dot(direction, q) / det;
                if (v < 0 || v + u > 1) continue;
                float d = Vector3.Dot(e2, q) / det;
                if (!(d >= 0 && d < nearest) || ScreenPoint(origin + d * ray) == null) continue;
                nearest = d;
                selected = id;
            }
        }
        return selected;
    }
}
