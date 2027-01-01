// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

// Buffer de identificação independente da cadeia de apresentação. Evita ler a
// GPU ao passar o mouse. Só é recalculado quando a malha ou a câmera muda.
internal sealed class ModelingDepth
{
    int width, height;
    int[] owner = [];
    float[] depth = [];
    Vector4[] clip = [];
    internal Vector3[] Projected = [];
    internal ModelingMesh? Mesh;
    Matrix4x4 projection;
    public void Update(ModelingCamera camera, ModelingMesh model)
    {
        if (ReferenceEquals(Mesh, model) && projection == camera.ViewProjection &&
            width == camera.Width && height == camera.Height) return;
        width = camera.Width;
        height = camera.Height;
        projection = camera.ViewProjection;
        Mesh = model;
        if (depth.Length != width * height)
        {
            depth = new float[width * height];
            owner = new int[depth.Length];
        }
        Array.Fill(depth, 1f);
        Array.Fill(owner, -1);
        if (clip.Length != model.Points.Length)
        {
            clip = new Vector4[model.Points.Length];
            Projected = new Vector3[clip.Length];
        }
        for (int i = 0; i < clip.Length; i++)
        {
            clip[i] = Vector4.Transform(new Vector4(model.Points[i], 1), projection);
            Projected[i] = clip[i].Z < 0 ? new(0, 0, -1) : camera.Screen(clip[i]);
        }
        foreach (var (a, b, c, f) in model.Triangles)
        {
            if (clip[a].Z >= 0 && clip[b].Z >= 0 && clip[c].Z >= 0)
                Triangle(Projected[a], Projected[b], Projected[c], f);
            else if (clip[a].Z >= 0 || clip[b].Z >= 0 || clip[c].Z >= 0)
                Near(camera, clip[a], clip[b], clip[c], f);
        }
    }

    void Near(ModelingCamera camera, Vector4 a, Vector4 b, Vector4 c, int id)
    {
        ReadOnlySpan<Vector4> polygon = [a, b, c, a];
        Span<Vector3> result = stackalloc Vector3[4];
        int count = 0;
        for (int i = 0; i < 3; i++)
        {
            var p = polygon[i]; var q = polygon[i + 1];
            if (p.Z >= 0) result[count++] = camera.Screen(p);
            if ((p.Z < 0) != (q.Z < 0))
                result[count++] = camera.Screen(Vector4.Lerp(p, q, p.Z / (p.Z - q.Z)));
        }
        for (int i = 2; i < count; i++) Triangle(result[0], result[i - 1], result[i], id);
    }

    void Triangle(Vector3 a, Vector3 b, Vector3 c, int id)
    {
        var lo = Vector3.Min(a, Vector3.Min(b, c));
        var hi = Vector3.Max(a, Vector3.Max(b, c));
        if (hi.X < 0 || hi.Y < 0 || lo.X >= width || lo.Y >= height || lo.Z > 1) return;
        int left = (int)Math.Max(lo.X, 0), top = (int)Math.Max(lo.Y, 0);
        int right = (int)Math.Min(hi.X, width - 1), bottom = (int)Math.Min(hi.Y, height - 1);
        var u = b - a; var v = c - a;
        float det = u.X * v.Y - u.Y * v.X;
        if (MathF.Abs(det) < .000001f) return;
        float dx = v.Y / det, dy = -v.X / det, ex = -u.Y / det, ey = u.X / det;
        for (int y = top; y <= bottom; y++)
        {
            float s = (left + .5f - a.X) * dx + (y + .5f - a.Y) * dy;
            float t = (left + .5f - a.X) * ex + (y + .5f - a.Y) * ey;
            int i = y * width + left;
            for (int x = left; x <= right; x++, i++, s += dx, t += ex)
            {
                if (s < -1e-5f || t < -1e-5f || s + t > 1.00001f) continue;
                float z = a.Z + s * u.Z + t * v.Z;
                if (z < 0 || z > depth[i]) continue;
                depth[i] = z; owner[i] = id;
            }
        }
    }

    internal static Vector2 XY(Vector3 p) => new(p.X, p.Y);
    internal static float Segment(Vector2 p, Vector2 a, Vector2 b, out float t)
    {
        var v = b - a;
        t = Math.Clamp(Vector2.Dot(p - a, v) / Math.Max(.0001f, v.LengthSquared()), 0, 1);
        return Vector2.Distance(p, a + t * v);
    }

    public bool Visible(Vector3 p, bool through)
    {
        if (p.Z < 0 || p.Z > 1 || p.X < 0 || p.Y < 0 || p.X >= width || p.Y >= height) return false;
        if (through) return true;
        int x = (int)p.X, y = (int)p.Y;
        int i = x + y * width;
        float z = p.Z - 1.5e-5f;
        return z <= depth[i] || x > 0 && z <= depth[i - 1] || x + 1 < width && z <= depth[i + 1] ||
            y > 0 && z <= depth[i - width] || y + 1 < height && z <= depth[i + width];
    }

    public int FaceAt(Point mouse) => (uint)mouse.X < width && (uint)mouse.Y < height ? owner[mouse.Y * width + mouse.X] : -1;

    public int Pick(ModelingMode mode, Point mouse, bool through)
    {
        if (Mesh == null) return -1;
        if (mode == ModelingMode.Object) return FaceAt(mouse) < 0 ? -1 : 0;
        if (mode == ModelingMode.Face) return FaceAt(mouse);
        Vector2 point = new(mouse.X, mouse.Y);
        float best = mode == ModelingMode.Vertex ? 9 : 7;
        float front = 1;
        int found = -1;
        void Test(int id, Vector3 p, float distance)
        {
            if (distance > best || MathF.Abs(best - distance) < .1f && front < p.Z || !Visible(p, through)) return;
            found = id; best = distance; front = p.Z;
        }
        if (mode == ModelingMode.Vertex)
        {
            for (int i = 0; i < Projected.Length; i++) Test(i, Projected[i], Vector2.Distance(point, XY(Projected[i])));
        }
        else
            for (int i = 0; i < Mesh.Edges.Length; i++)
            {
                var edge = Mesh.Edges[i];
                var a = Projected[edge.A]; var b = Projected[edge.B];
                if (a.Z < 0 || b.Z < 0) continue;
                float distance = Segment(point, XY(a), XY(b), out float t);
                Test(i, Vector3.Lerp(a, b, t), distance);
            }
        return found;
    }

    public HashSet<int> Box(ModelingMode mode, Rectangle region, bool through)
    {
        var selected = new HashSet<int>();
        if (Mesh == null) return selected;
        var rect = Rectangle.Intersect(new(0, 0, width, height), region);
        if (mode is ModelingMode.Face or ModelingMode.Object)
        {
            for (int y = rect.Top; y < rect.Bottom; y++)
                for (int x = rect.Left; x < rect.Right; x++)
                    if (owner[y * width + x] >= 0) selected.Add(mode == ModelingMode.Object ? 0 : owner[y * width + x]);
            if (mode == ModelingMode.Face && through)
                for (int f = 0; f < Mesh.Faces.Length; f++)
                    if (Mesh.Faces[f].Loop.All(i => Inside(Projected[i]))) selected.Add(f);
        }
        else if (mode == ModelingMode.Vertex)
        {
            for (int i = 0; i < Projected.Length; i++) if (Inside(Projected[i])) selected.Add(i);
        }
        else
            for (int i = 0; i < Mesh.Edges.Length; i++)
            {
                var edge = Mesh.Edges[i];
                if (Inside((Projected[edge.A] + Projected[edge.B]) * .5f)) selected.Add(i);
            }
        return selected;
        bool Inside(Vector3 p) => rect.Contains((int)p.X, (int)p.Y) && Visible(p, through);
    }

    public unsafe void Highlight(Bitmap overlay, ModelingState state, int hover)
    {
        if (Mesh == null || state.Mode is ModelingMode.Edge or ModelingMode.Vertex) return;
        if (state.Selected.Count == 0 && hover < 0) return;
        int[] colors = new int[Mesh.Faces.Length + 1];
        for (int id = 0; id < Mesh.Faces.Length; id++)
        {
            int key = state.Mode == ModelingMode.Object ? 0 : id;
            colors[id + 1] = state.Selected.Contains(key)
                ? state.Mode == ModelingMode.Object ? 0x10ffb451 : 0x4cfb9a33
                : hover == key ? 0x33ffebbd : 0;
        }
        var bits = overlay.LockBits(new(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        try
        {
            for (int y = 0; y < height; y++)
            {
                int* row = (int*)((byte*)bits.Scan0 + y * bits.Stride);
                int at = y * width;
                for (int x = 0; x < width; x++) row[x] = colors[owner[at + x] + 1];
            }
        }
        finally { overlay.UnlockBits(bits); }
    }
}
