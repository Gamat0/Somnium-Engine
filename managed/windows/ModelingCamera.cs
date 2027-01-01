// SPDX-License-Identifier: MIT
using System.Numerics;
using static System.Numerics.Vector3;

namespace Somnium.Windows;

// A mesma projeção alimenta o dispositivo, os manipuladores e o teste de
// profundidade da seleção. O eixo vertical da tela é invertido apenas aqui.
internal sealed class ModelingCamera
{
    const float Fov = MathF.PI * 42 / 180;
    internal Vector3 Target;
    internal float Yaw = .68f, Pitch = .54f, Distance = 3;
    internal bool Ortho;
    internal Matrix4x4 ViewProjection, Basis;
    internal Vector2 Extent;
    internal Vector3 Eye, Right, Up, Facing;
    internal int Width, Height;

    public void Prepare(Size size, ModelingMesh model)
        => Prepare(size, model.Center, model.Radius);

    public void Prepare(Size size, Vector3 center, float boundsRadius)
    {
        Width = Math.Max(1, size.Width);
        Height = Math.Max(1, size.Height);
        float aspect = Width / (float)Height;
        Facing = new(MathF.Sin(Yaw) * MathF.Cos(Pitch), MathF.Sin(Pitch), MathF.Cos(Yaw) * MathF.Cos(Pitch));
        Right = new(MathF.Cos(Yaw), 0, -MathF.Sin(Yaw));
        Up = Cross(Facing, Right);
        float radius = boundsRadius + Vector3.Distance(center, Target);
        float eyeDistance = Ortho ? Math.Max(Distance, radius + Distance) : Distance;
        Eye = Target + Facing * eyeDistance;
        Basis = new Matrix4x4(Right.X, Right.Y, Right.Z, 0, Up.X, Up.Y, Up.Z, 0,
            Facing.X, Facing.Y, Facing.Z, 0, Eye.X, Eye.Y, Eye.Z, 1);
        var view = Matrix4x4.Transpose(Basis);
        view.M14 = view.M24 = view.M34 = 0;
        view.Translation = new(-Dot(Eye, Right), -Dot(Eye, Up), -Dot(Eye, Facing));
        float near = Math.Max(.00001f, Distance * .008f), far = eyeDistance + radius * 3 + near;
        float h = MathF.Tan(Fov * .5f) * 2 * Distance;
        var projection = Ortho ? Matrix4x4.CreateOrthographic(h * aspect, h, near, far)
            : Matrix4x4.CreatePerspectiveFieldOfView(Fov, aspect, near, far);
        ViewProjection = view * projection;
        Extent = new(1 / projection.M11, 1 / projection.M22);
    }

    public float UnitsPerPixel(Vector3 at) => 2 * MathF.Tan(Fov * .5f) *
        (Ortho ? Distance : Math.Max(Distance * .008f, Dot(Eye - at, Facing))) / Math.Max(1, Height);
    public Vector3 Screen(Vector4 p) => new((1 + p.X / p.W) * Width * .5f, (1 - p.Y / p.W) * Height * .5f, p.Z / p.W);
    public Vector3 Screen(Vector3 p) => Screen(Vector4.Transform(new Vector4(p, 1), ViewProjection));
    public Vector2 Pixels(Vector3 axis) => new(Dot(axis, Right), -Dot(axis, Up));
    public Vector3 Pan(Vector2 pixels) => (Up * pixels.Y - Right * pixels.X) * UnitsPerPixel(Target);

    public void Frame(ModelingState state, Size size, bool all = false)
    {
        var (center, radius) = all ? (state.Mesh.Center, state.Mesh.Radius) : state.Bounds();
        Frame(center, radius, size, state.Mesh.Center, state.Mesh.Radius);
    }

    public void Frame(Vector3 center, float radius, Size size, Vector3 boundsCenter, float boundsRadius)
    {
        Target = center;
        float aspect = size.Width / (float)Math.Max(1, size.Height);
        float framing = 3.28f + Math.Clamp((570 - size.Height) * .004f, 0, 1.8f);
        Distance = Math.Clamp(framing * Math.Max(radius, .13f * boundsRadius) / Math.Clamp(aspect, .1f, 1), .001f, 1e7f);
        Prepare(size, boundsCenter, boundsRadius);
    }

    public void Zoom(Point cursor, int wheel)
    {
        var anchor = Pan(new(cursor.X - .5f * Width, cursor.Y - .5f * Height));
        float initial = Distance;
        Distance = Math.Clamp(Distance * MathF.Pow(.855f, wheel / 120f), .001f, 1e7f);
        Target += (Distance / initial - 1) * anchor;
    }
    public void Align(int axis, bool reverse)
    {
        Ortho = true;
        Yaw = axis switch { 0 => reverse ? -MathF.PI / 2 : MathF.PI / 2, 2 when reverse => MathF.PI, _ => 0 };
        Pitch = axis == 1 ? (reverse ? -MathF.PI / 2 : MathF.PI / 2) : 0;
    }
}
