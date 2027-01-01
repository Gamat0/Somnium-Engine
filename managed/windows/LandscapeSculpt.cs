// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class LandscapePreview
{
    Func<LandscapeTool>? brush;
    Action? edited;
    bool painting;
    Point? cursorPoint;
    Matrix4x4 transform;

    public void EnableSculpt(Func<LandscapeTool> selectedTool, Action refresh)
    {
        brush = selectedTool;
        edited = refresh;
        Cursor = Cursors.Cross;
    }

    public void Fit()
    {
        yaw = -.68f; pitch = .55f; distance = 1;
        Invalidate();
    }

    // A prévia usa uma projeção ortográfica. Teste os dois triângulos da
    // célula no sentido do olho para evitar pintar a encosta em segundo plano.
    internal Point? FindCell(Point screen)
    {
        if (!Matrix4x4.Invert(transform, out var inverse) || Width <= 1 || Height <= 1) return null;
        var origin = Vector3.Transform(new Vector3(screen.X * 2f / Width - 1, 1 - screen.Y * 2f / Height, 0), inverse);
        var direction = Vector3.Normalize(Vector3.TransformNormal(Vector3.UnitZ, inverse));
        float nearest = float.PositiveInfinity;
        int n = data.Detail;
        Vector3 VertexAt(int x, int z) => new((float)x / n - .5f, data.At(x, z) * data.Height, (float)z / n - .5f);
        void Test(Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 e1 = b - a, e2 = c - a;
            var p = Vector3.Cross(direction, e2);
            float det = Vector3.Dot(e1, p);
            if (det < 1e-10f) return;
            var delta = origin - a;
            float u = Vector3.Dot(delta, p) / det;
            if (u < -.00001f || u > 1.00001f) return;
            var q = Vector3.Cross(delta, e1);
            float v = Vector3.Dot(direction, q) / det;
            if (v < -.00001f || u + v > 1.00001f) return;
            float t = Vector3.Dot(e2, q) / det;
            if (t > 0 && t < nearest) nearest = t;
        }
        // Os vértices continuam disponíveis sob os furos para poder fechá-los.
        for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                var a = VertexAt(x, z);
                var c = VertexAt(x + 1, z + 1);
                Test(a, VertexAt(x, z + 1), c);
                Test(a, c, VertexAt(x + 1, z));
            }
        if (!float.IsFinite(nearest)) return null;
        var hit = origin + direction * nearest;
        int Cell(float value) => Math.Clamp((int)MathF.Round((value + .5f) * n), 0, n);
        return new Point(Cell(hit.X), Cell(hit.Z));
    }

    Geometry BrushOutline(Point cell)
    {
        const int sides = 80;
        var verts = new Vertex[2 * sides];
        var triangles = new int[6 * sides];
        for (int i = 0; i < sides; i++)
        {
            var (s, c) = MathF.SinCos(MathF.Tau * i / sides);
            for (int j = 0; j < 2; j++)
            {
                float radius = (data.Radius + (j == 0 ? .15f : -.15f));
                float x = Math.Clamp((cell.X + radius * c) / data.Detail, 0, 1) - .5f;
                float z = Math.Clamp((cell.Y + radius * s) / data.Detail, 0, 1) - .5f;
                float y = Geometry.TerrainSample(x, z, data.Seed, data.Elevation) * data.Height;
                verts[2 * i + j] = new Vertex(new(x, y + .012f, z), Vector3.UnitY, Vector2.Zero, new(.05f, .72f, 1, 1));
            }
            int a = i * 2, b = (a + 2) % verts.Length, k = i * 6;
            triangles[k] = a; triangles[k + 1] = b; triangles[k + 2] = a + 1;
            triangles[k + 3] = b; triangles[k + 4] = b + 1; triangles[k + 5] = a + 1;
        }
        return new Geometry(verts, triangles);
    }
}
