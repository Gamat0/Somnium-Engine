// SPDX-License-Identifier: MIT
using ScenePose = Somnium.Pose;

namespace Somnium.ApiTests;

internal static partial class Program
{
    private static void TransformBatchTests()
    {
        var local = new ScenePose(new(1.5f, -2, 3), Quaternion.Euler(22, -15, 64));
        var parent = new ScenePose(new(1, 4, -3), Quaternion.Euler(-45, 12, 60));
        var composed = local.GetTransformedBy(parent);
        Equal(local.GetTransformedBy(ScenePose.identity), local);
        Equal(ScenePose.identity == new ScenePose(Vector3.zero, Quaternion.identity), true);
        Equal(local != parent, true);
        Equal(new HashSet<ScenePose> { local }.Contains(new(local.position, local.rotation)), true);
        Equal(ScenePose.identity.ToString("F1"), "((0.0, 0.0, 0.0), (0.0, 0.0, 0.0, 1.0))");
        Equal(ScenePose.identity.ToString(), "((0.00, 0.00, 0.00), (0.00000, 0.00000, 0.00000, 1.00000))");
        Near(composed.position, parent.position + parent.rotation * local.position);
        Near(composed.forward, parent.rotation * local.forward);
        Near(composed.right, parent.rotation * local.right);
        Near(composed.up, parent.rotation * local.up);

        Runtime.Reset();
        var previous = Runtime.Call;
        int reads = 0;
        bool singular = false;
        Runtime.Call = (op, id, text, x, y, z) =>
        {
            ++reads;
            bool root = id == "root";
            return op switch
            {
                "find" => text,
                "parent" => root ? "" : "root",
                "position" => root ? "9,-1,2" : "1,3,4",
                "rotation" => root ? "45,-38,19" : "13,60,-6",
                "scale" => !root ? "1,-2,1.5" : singular ? "2,0,3" : "2,0.5,3",
                _ => throw new InvalidOperationException(op)
            };
        };
        try
        {
            var tip = GameObject.Find("tip")!.transform;
            var attached = local.GetTransformedBy(tip);
            Near(attached.position, tip.TransformPoint(local.position));
            SameTurn(attached.rotation, tip.worldRotation * local.rotation);
            Near(attached.forward, tip.TransformWorldDirection(local.forward));

            Vector3[] values = [Vector3.zero, local.position, Vector3.up, new(-3, 2, 1)];
            void CheckBatch(Func<Vector3, Vector3> scalar, Action<Span<Vector3>> inplace,
                Action<Span<Vector3>> undo, Action<ReadOnlySpan<Vector3>, Span<Vector3>> transform,
                Action<ReadOnlySpan<Vector3>, Span<Vector3>> inverse)
            {
                var copy = values.ToArray();
                Span<Vector3> result = stackalloc Vector3[values.Length];
                Span<Vector3> restored = stackalloc Vector3[values.Length];
                reads = 0;
                transform(values, result);
                var batchReads = reads;
                reads = 0;
                transform(values.AsSpan(0, 1), restored[..1]);
                Equal(reads, batchReads);
                inverse(result, restored);
                for (int i = 0; i < values.Length; i++)
                {
                    Equal(values[i], copy[i]);
                    Near(result[i], scalar(values[i]));
                    Near(restored[i], values[i]);
                }
                inplace(copy);
                for (int i = 0; i < values.Length; i++) Near(copy[i], result[i]);
                undo(copy);
                for (int i = 0; i < values.Length; i++) Near(copy[i], values[i]);

                Vector3[] overlap = [.. values, Vector3.zero];
                transform(overlap.AsSpan(0, values.Length), overlap.AsSpan(1));
                for (int i = 0; i < values.Length; i++) Near(overlap[i + 1], result[i]);
                inverse(overlap.AsSpan(1), overlap.AsSpan(0, values.Length));
                for (int i = 0; i < values.Length; i++) Near(overlap[i], values[i]);
                bool failed = false;
                reads = 0;
                try { transform(values, result[..^1]); } catch (ArgumentException) { failed = true; }
                Equal(failed, true);
                inplace(Span<Vector3>.Empty);
                inverse(ReadOnlySpan<Vector3>.Empty, Span<Vector3>.Empty);
                Equal(reads, 0);
            }

            CheckBatch(tip.TransformPoint, tip.TransformPoints, tip.InverseTransformPoints,
                tip.TransformPoints, tip.InverseTransformPoints);
            CheckBatch(tip.TransformVector, tip.TransformVectors, tip.InverseTransformVectors,
                tip.TransformVectors, tip.InverseTransformVectors);
            singular = true;
            CheckBatch(tip.TransformWorldDirection, tip.TransformDirections, tip.InverseTransformDirections,
                tip.TransformDirections, tip.InverseTransformDirections);
            foreach (Action<Span<Vector3>> inverse in new Action<Span<Vector3>>[]
                     { tip.InverseTransformPoints, tip.InverseTransformVectors })
            {
                var copy = values.ToArray();
                bool failed = false;
                try { inverse(copy); } catch (InvalidOperationException) { failed = true; }
                Equal(failed, true);
                Equal(copy.SequenceEqual(values), true);
            }
        }
        finally
        {
            Runtime.Reset();
            Runtime.Call = previous;
        }
    }
}
