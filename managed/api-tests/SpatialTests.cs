// SPDX-License-Identifier: MIT
using N = System.Numerics;

namespace Somnium.ApiTests;

internal static partial class Program
{
    private static void Near(float actual, float expected, float epsilon = .0002f)
    {
        if (!(MathF.Abs(actual - expected) <= epsilon))
            throw new Exception($"Esperado {expected} ± {epsilon}, recebido {actual}.");
        checks++;
    }
    private static void Near(Vector3 actual, Vector3 expected, float epsilon = .0002f)
    {
        if (!(Vector3.Distance(actual, expected) <= epsilon))
            throw new Exception($"Esperado {expected} ± {epsilon}, recebido {actual}.");
        checks++;
    }
    private static void SameTurn(Quaternion actual, Quaternion expected) =>
        Near(Quaternion.Angle(actual, expected), 0, .0005f);

    private static void SpatialMath()
    {
        Equal(Quaternion.Normalize(default), Quaternion.identity);
        Equal(Quaternion.Inverse(default), Quaternion.identity);
        Near(Quaternion.AngleAxis(90, Vector3.up) * Vector3.forward, Vector3.left);
        Near(Quaternion.AngleAxis(-90, Vector3.back) * Vector3.up, Vector3.right);
        SameTurn(Quaternion.LookRotation(Vector3.forward), Quaternion.identity);
        Near(Quaternion.LookRotation(Vector3.up, Vector3.up) * Vector3.forward, Vector3.up);
        SameTurn(Quaternion.FromToRotation(Vector3.zero, Vector3.left), Quaternion.identity);
        Near(Quaternion.FromToRotation(Vector3.up, Vector3.down) * Vector3.up, Vector3.down);
        Near(Quaternion.FromToRotation(Vector3.left, Vector3.right) * Vector3.left, Vector3.right);
        var yaw = Quaternion.AngleAxis(120, Vector3.up);
        yaw.ToAngleAxis(out var angle, out var axis);
        Near(angle, 120);
        Near(axis, Vector3.up);
        SameTurn(Quaternion.Slerp(Quaternion.identity, yaw, .25f), Quaternion.Euler(0, 30, 0));
        SameTurn(Quaternion.SlerpUnclamped(Quaternion.identity, yaw, 1.5f), Quaternion.Euler(0, 180, 0));
        SameTurn(Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(0, 300, 0), .5f), Quaternion.Euler(0, -30, 0));
        SameTurn(Quaternion.Lerp(Quaternion.identity, yaw, .5f), Quaternion.Euler(0, 60, 0));
        SameTurn(Quaternion.Lerp(yaw, new(-yaw.x, -yaw.y, -yaw.z, -yaw.w), .5f), yaw);
        SameTurn(Quaternion.RotateTowards(Quaternion.identity, yaw, 30), Quaternion.Euler(0, 30, 0));
        SameTurn(Quaternion.RotateTowards(Quaternion.identity, yaw, -90), Quaternion.Euler(0, -60, 0));
        SameTurn(Quaternion.RotateTowards(Quaternion.identity, Quaternion.Euler(0, .1f, 0), -90),
            Quaternion.Euler(0, -90, 0));
        Near(new Quaternion(0, 1e-32f, 0, 1e-32f) * Vector3.forward, Vector3.left);
        var random = new Random(29);
        var v = new Vector3(1, -2, -3);
        for (int i = 0; i < 96; i++)
        {
            float x = i switch { 0 => 90, 1 => -90, 2 => 89.99999f, 3 => 270, _ => random.NextSingle() * 720 - 360 };
            float y = random.NextSingle() * 720 - 360, z = random.NextSingle() * 720 - 360;
            var q = Quaternion.Euler(x, y, z);
            var reference = N.Quaternion.CreateFromYawPitchRoll(y * Mathf.Deg2Rad, x * Mathf.Deg2Rad, z * Mathf.Deg2Rad);
            var point = N.Vector3.Transform(new(v.x, v.y, v.z), reference);
            Near(q * v, new(point.X, point.Y, point.Z));
            SameTurn(Quaternion.Euler(q.eulerAngles), q);
            SameTurn(Quaternion.LookRotation(q * Vector3.forward, q * Vector3.up), q);
            SameTurn(q * Quaternion.Inverse(q), Quaternion.identity);
            Near(Quaternion.FromToRotation(v, q * v) * v, q * v);
        }
        Near(Vector3.Angle(Vector3.zero, Vector3.back), 0);
        Near(Vector3.SignedAngle(Vector3.forward, Vector3.right, Vector3.up), -90);
        Near(Vector2.SignedAngle(Vector2.right, Vector2.down), -90);
        Near(Vector2.Angle(Vector2.right, Vector2.left), 180);
        Equal(Vector2.Perpendicular(Vector2.right), Vector2.up);
        Equal(new Vector2(1, 3) * new Vector2(2, 4), new Vector2(2, 12));
        Near(Vector3.Project(v, 2 * Vector3.up), new(0, -2, 0));
        Near(Vector3.ProjectOnPlane(v, Vector3.up), new(1, 0, -3));
        Near(Vector3.Reflect(v, Vector3.up), new(1, 2, -3));
        Near(Vector2.Reflect(new(1, -2), 2 * Vector2.up), new(1, 2, 0));
        Near(Vector3.ClampMagnitude(v, 2).magnitude, 2);
        Near(Vector3.Slerp(Vector3.up, -3 * Vector3.up, .5f).magnitude, 2);
        Near(Vector3.Slerp(Vector3.right, Vector3.up, .5f), new Vector3(1, 1).normalized);
        Near(Vector3.RotateTowards(Vector3.left, 3 * Vector3.right, Mathf.PI, 1), 2 * Vector3.right);
        Near(Vector3.RotateTowards(Vector3.up, Vector3.right, Mathf.PI / 4, .1f), new Vector3(1, 1).normalized);
        var n = Vector3.zero;
        var t = Vector3.right;
        var b = Vector3.zero;
        Vector3.OrthoNormalize(ref n, ref t, ref b);
        Near(n.magnitude + t.magnitude + b.magnitude, 3);
        Near(Vector3.Dot(n, t), 0);
        Near(Vector3.Dot(n, b), 0);
        Near(Vector3.Dot(t, b), 0);
        t[1] = 42;
        Equal(t[1], 42f);
        Equal(Mathf.NextPowerOfTwo(130), 256);
        Equal(Mathf.ClosestPowerOfTwo(130), 128);
        Near(Mathf.MoveTowardsAngle(350, 10, 5), 355);
        float speed = 0;
        var next = Mathf.SmoothDampAngle(350, 10, ref speed, 1, 100, .1f);
        Equal(next > 350 && next < 360 && speed > 0, true);
        speed = 1000;
        Near(Mathf.SmoothDamp(0, 1, ref speed, .1f, 3, .01f), 1);
        Near(speed, 0);
        Vector3 velocity = default, onceVelocity = default, pos = default;
        for (int i = 0; i < 50; i++) pos = Vector3.SmoothDamp(pos, v, ref velocity, .5f, 100, .01f);
        var once = Vector3.SmoothDamp(Vector3.zero, v, ref onceVelocity, .5f, 100, .5f);
        Near(pos, once);
        Near(velocity, onceVelocity);
        Near(Vector3.SmoothDamp(pos, v, ref velocity, .5f, 10, 0), pos);
        Near(velocity, onceVelocity);
    }

    private sealed class Pose(string parent, Vector3 position, Vector3 rotation, Vector3 scale)
    {
        internal string Parent = parent;
        internal Vector3 Position = position, Rotation = rotation, Scale = scale;
        internal N.Matrix4x4 Matrix() => N.Matrix4x4.CreateScale(Scale.x, Scale.y, Scale.z) *
            N.Matrix4x4.CreateFromYawPitchRoll(Rotation.y * Mathf.Deg2Rad, Rotation.x * Mathf.Deg2Rad, Rotation.z * Mathf.Deg2Rad) *
            N.Matrix4x4.CreateTranslation(Position.x, Position.y, Position.z);
    }

    private static void SpatialHierarchy()
    {
        Runtime.Reset();
        var poses = new Dictionary<string, Pose>
        {
            ["root"] = new("", new(2, 3, 5), new(12, 90, -37), new(2, .9f, .8f)),
            ["mid"] = new("root", new(-2, 1, 4), new(15, 12, 30), new(1, -3, .7f)),
            ["tip"] = new("mid", new(-1, 3, 2), new(-80, 0, -7), new(.5f, .5f, .5f))
        };
        Runtime.Call = (op, id, text, x, y, z) =>
        {
            static string Pack(Vector3 v) => FormattableString.Invariant($"{v.x},{v.y},{v.z}");
            if (op == "find") return text;
            var pose = poses[id];
            var input = new Vector3((float)x, (float)y, (float)z);
            switch (op)
            {
                case "parent": return pose.Parent;
                case "children": return string.Join(',', poses.Where(pair => pair.Value.Parent == id).Select(pair => pair.Key));
                case "position": return Pack(pose.Position);
                case "rotation": return Pack(pose.Rotation);
                case "scale": return Pack(pose.Scale);
                case "setPosition": pose.Position = input; break;
                case "setRotation": pose.Rotation = input; break;
                case "setScale": pose.Scale = input; break;
                default: throw new InvalidOperationException("Comando inesperado " + op);
            }
            return "";
        };
        var root = GameObject.Find("root")!.transform;
        var mid = root.Single();
        var tip = mid.Single();
        Equal(tip.root, root);
        Equal(tip.IsChildOf(mid), true);
        Equal(mid.IsChildOf(tip), false);
        Equal(tip.IsChildOf(tip), true);
        Near(tip.localPosition, poses["tip"].Position);
        Near(tip.localEulerAngles, poses["tip"].Rotation);
        var local = new Vector3(2, -4, 1);
        var world = tip.TransformPoint(local);
        var tr = poses["tip"].Matrix() * poses["mid"].Matrix() * poses["root"].Matrix();
        var reference = N.Vector3.Transform(new(local.x, local.y, local.z), tr);
        Near(world, new(reference.X, reference.Y, reference.Z));
        Near(tip.localToWorldMatrix.MultiplyPoint3x4(local), world);
        Near(tip.worldToLocalMatrix.MultiplyPoint3x4(world), local);
        Near(tip.localToWorldMatrix.lossyScale, tip.lossyScale);
        Near(tip.InverseTransformPoint(world), local);
        Near(world - tip.worldPosition, tip.TransformVector(local));
        Near(tip.InverseTransformVector(tip.TransformVector(local)), local);
        Near(tip.InverseTransformDirection(tip.TransformDirection(local)), local);
        Near(tip.InverseTransformWorldDirection(tip.TransformWorldDirection(local)), local);
        Near(tip.lossyScale.x, tip.TransformVector(Vector3.right).magnitude);
        Near(tip.worldForward.magnitude, 1);
        Near(tip.worldForward, (root.localRotation * mid.localRotation * tip.localRotation) * Vector3.forward);
        var turn = Quaternion.Euler(-20, 35, 50);
        tip.SetPositionAndRotation(local, turn);
        tip.GetPositionAndRotation(out var at, out var orientation);
        Near(at, local);
        SameTurn(orientation, turn);
        tip.Rotate(Vector3.up, 30, Space.World);
        SameTurn(tip.worldRotation, Quaternion.Euler(0, 30, 0) * turn);
        tip.Rotate(Vector3.right, -35);
        SameTurn(tip.worldRotation, Quaternion.Euler(0, 30, 0) * turn * Quaternion.Euler(-35, 0, 0));
        tip.RotateAround(Vector3.zero, Vector3.up, 90);
        Near(tip.worldPosition, Quaternion.Euler(0, 90, 0) * at);
        tip.LookAt(root);
        Near(tip.worldForward, (root.worldPosition - tip.worldPosition).normalized);
        tip.TranslateWorld(local);
        Near(tip.worldPosition, Quaternion.Euler(0, 90, 0) * at + local);
        mid.localScale = Vector3.zero;
        bool singular = false;
        try { tip.worldPosition = Vector3.zero; } catch (InvalidOperationException) { singular = true; }
        Equal(singular, true);
        poses["root"].Parent = "tip";
        bool cycle = false;
        try { _ = tip.worldRotation; } catch (InvalidOperationException) { cycle = true; }
        Equal(cycle, true);
        Runtime.Reset();
        Runtime.Call = Bridge;
    }
}
