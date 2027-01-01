// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json.Nodes;
using static Somnium.Windows.SceneData;

namespace Somnium.Windows;

// O World já escolheu o arco e tratou voltas completas. O desenho aplica a
// fração do relógio sem reescrever o documento nem enviar ticks ao processo.
internal readonly record struct BodyInterval(Vector3 Start, Vector3 Travel, Quaternion Rotation,
    Vector3 Spin, Vector3 Pivot)
{
    internal static BodyInterval Read(JsonObject row)
    {
        var raw = Vec4(row["rotation"], Vector4.UnitW);
        var q = raw.LengthSquared() is > .5f and < 2f
            ? Quaternion.Normalize(new Quaternion(raw.X, raw.Y, raw.Z, raw.W)) : Quaternion.Identity;
        return new(Vec(row["start"]), Vec(row["travel"]), q, Vec(row["spin"]), Vec(row["pivot"]));
    }

    internal Quaternion Turn(float t)
    {
        float radians = Spin.Length();
        if (!(radians > 0) || !float.IsFinite(radians)) return Rotation;
        return Quaternion.CreateFromAxisAngle(Spin / radians, radians * t) * Rotation;
    }

    internal Matrix4x4 Sample(Vector3 scale, float t)
    {
        var q = Turn(t);
        var position = Start + Travel * t - Vector3.Transform(Pivot, q);
        return Matrix4x4.CreateScale(scale) * Matrix4x4.CreateFromQuaternion(q) *
            Matrix4x4.CreateTranslation(position);
    }
}

public sealed partial class SceneRenderer
{
    readonly Dictionary<string, BodyInterval> bodyIntervals = new(StringComparer.Ordinal);
    JsonArray? lastMotion;
    float bodyFraction;

    internal void SetBodyMotion(JsonArray? data, double fraction)
    {
        bodyFraction = (float)Math.Clamp(fraction, 0, 1);
        if (ReferenceEquals(data, lastMotion)) return;
        lastMotion = data;
        bodyIntervals.Clear();
        if (data == null) return;
        foreach (var item in data)
            if (item is JsonObject row && Text(row["id"]) is { Length: > 0 } id)
                bodyIntervals[id] = BodyInterval.Read(row);
    }
}
