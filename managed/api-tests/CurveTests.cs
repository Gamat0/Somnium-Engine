// SPDX-License-Identifier: MIT
namespace Somnium.ApiTests;

internal static partial class Program
{
    private static void MatrixOperations()
    {
        var q = Quaternion.Euler(10, 20, 30);
        var p = new Vector3(1, 2, -3);
        var s = new Vector3(4, 2, 3);
        var v = new Vector3(1, 2, 3);
        var matrix = Matrix4x4.TRS(p, q, s);
        var composite = Matrix4x4.Translate(p) * Matrix4x4.Rotate(q) * Matrix4x4.Scale(s);
        Near(matrix.GetPosition(), p);
        Near(matrix.lossyScale, s);
        SameTurn(matrix.rotation, q);
        Near(matrix.MultiplyPoint(v), p + q * Vector3.Scale(v, s));
        Near(matrix.MultiplyPoint(v), composite.MultiplyPoint3x4(v));
        Near(matrix.MultiplyVector(v), q * Vector3.Scale(v, s));
        Near(matrix.inverse.MultiplyPoint(matrix.MultiplyPoint(v)), v);
        Near(matrix.determinant, 24);
        Equal(Matrix4x4.zero.TryInverse(out var inverse), false);
        Equal(inverse, Matrix4x4.zero);
        Equal(Matrix4x4.identity.isIdentity, true);
        Equal(matrix.GetColumn(3), new Vector4(1, 2, -3, 1));
        Equal(matrix.transpose.GetRow(3), matrix.GetColumn(3));
        Equal(matrix.transpose.transpose, matrix);
        var editable = Matrix4x4.zero;
        editable.SetRow(2, new(1, 2, 3, 4));
        editable.SetColumn(1, new(5, 6, 7, 8));
        Equal(editable[2, 1], 7f);
        Equal(editable[6], 7f);
        Equal(editable.GetRow(2), new Vector4(1, 7, 3, 4));
        var view = Matrix4x4.LookAt(p, p + 3 * Vector3.left, Vector3.up);
        Near(view.MultiplyPoint(p), Vector3.zero);
        Near(view.MultiplyPoint(p + 3 * Vector3.left), 3 * Vector3.forward);
        var projection = Matrix4x4.Perspective(90, 2, 1, 100);
        Near(projection.MultiplyPoint(new(2, 1, -1)), new(1, 1, 0));
        Near(projection.MultiplyPoint(new(0, 0, -100)), Vector3.back);
        var orthographic = Matrix4x4.Ortho(-2, 2, -1, 1, 1, 10);
        Near(orthographic.MultiplyPoint(new(-2, 1, -10)), new(-1, 1, 1));
    }

    private static void CurveOperations()
    {
        var linear = AnimationCurve.Linear(2, -1, 4, 7);
        Equal(linear.preWrapMode, WrapMode.ClampForever);
        Equal(linear.postWrapMode, WrapMode.ClampForever);
        Equal(linear[0].inWeight, 0f);
        Equal(linear[0].outWeight, 0f);
        Equal(linear[0].weightedMode, WeightedMode.None);
        Near(linear.Evaluate(1), -1);
        Near(linear.Evaluate(2), -1);
        Near(linear.Evaluate(2.5f), 1);
        Near(linear.Evaluate(4), 7);
        Near(linear.Evaluate(10), 7);
        linear.preWrapMode = WrapMode.Loop;
        linear.postWrapMode = WrapMode.PingPong;
        Near(linear.Evaluate(1), 3);
        Near(linear.Evaluate(1.5f), 5);
        Near(linear.Evaluate(4.5f), 5);
        Near(linear.Evaluate(7.5f), 5);
        Near(linear.Evaluate(4), 7);
        linear.postWrapMode = WrapMode.Loop;
        Near(linear.Evaluate(4), -1);
        Near(linear.Evaluate(6), -1);
        Near(AnimationCurve.Constant(0, 10, 3).Evaluate(9), 3);
        var ease = AnimationCurve.EaseInOut(0, 1, 1, 5);
        for (int i = 0; i <= 20; i++)
            Near(ease.Evaluate(i / 20f), Mathf.SmoothStep(1, 5, i / 20f));
        var stepped = new AnimationCurve(new Keyframe(0, 0, 0, float.PositiveInfinity), new Keyframe(1, 2));
        Near(stepped.Evaluate(.999f), 0);
        Near(stepped.Evaluate(1), 2);
        foreach (bool incoming in new[] { true, false })
        {
            var instant = new AnimationCurve(
                new Keyframe(0, 3, 0, incoming ? 0 : float.NegativeInfinity),
                new Keyframe(1, 9, incoming ? float.NegativeInfinity : 0, 0));
            Near(instant.Evaluate(-.1f), 3);
            Near(instant.Evaluate(0), 9);
            Near(instant.Evaluate(.5f), 9);
            Near(instant.Evaluate(1), 9);
        }
        var mixed = new AnimationCurve(new Keyframe(0, 3, 0, float.NegativeInfinity),
            new Keyframe(1, 9, float.PositiveInfinity, 0));
        Near(mixed.Evaluate(.25f), 3);
        var weighted = new AnimationCurve(new Keyframe(2, 4, 2, 2, .1f, .5f), new Keyframe(0, 0, 2, 2, .2f, .8f));
        Equal(weighted[0].weightedMode, WeightedMode.Both);
        for (int i = 0; i <= 20; i++) Near(weighted.Evaluate(i / 10f), i / 5f);
        var asymmetric = new AnimationCurve(new Keyframe(0, 0, 0, 0, 0, .8f), new Keyframe(1, 1, 0, 0, .2f, 0));
        Near(asymmetric.Evaluate(.725f), .5f);
        int key = linear.AddKey(3, 3);
        Equal(key, 1);
        Equal(linear.length, 3);
        Near(linear[key].outTangent, 4);
        Equal(linear.AddKey(3, 8), -1);
        Equal(linear.MoveKey(1, new(4, 42)), -1);
        Equal(linear.length, 3);
        Near(linear[1].value, 3);
        Equal(linear.MoveKey(1, new(5, 11)), 2);
        Near(linear[2].value, 11);
        Equal(linear.MoveKey(2, new(0, -9)), 0);
        Near(linear[0].value, -9);
        linear.RemoveKey(0);
        Equal(linear.length, 2);
        var copy = linear.keys;
        copy[0].value = 55;
        Near(linear[0].value, -1);
        bool invalid = false;
        try { linear.keys = [new(0, 1), new(float.NaN, 2)]; } catch (ArgumentException) { invalid = true; }
        Equal(invalid && linear.length == 2, true);
        Near(linear[0].value, -1);
        CurveTangentsAndJumps();

        var gradient = new Gradient();
        Equal(gradient.Evaluate(.5f), Color.white);
        gradient.SetKeys([new(Color.blue, 1), new(Color.red, 0)], [new(1, .5f), new(0, 0), new(0, 1)]);
        Equal(gradient.Evaluate(-1), new Color(1, 0, 0, 0));
        Equal(gradient.Evaluate(.25f), new Color(.75f, 0, .25f, .5f));
        Equal(gradient.Evaluate(.5f), new Color(.5f, 0, .5f, 1));
        Equal(gradient.Evaluate(2), new Color(0, 0, 1, 0));
        gradient.mode = GradientMode.Fixed;
        Equal(gradient.Evaluate(.5f), Color.red);
        var keys = gradient.colorKeys;
        keys[0].color = Color.green;
        Equal(gradient.Evaluate(.5f), Color.red);
        invalid = false;
        try { gradient.SetKeys(keys, [new(0, float.NaN)]); } catch (ArgumentException) { invalid = true; }
        Equal(invalid, true);
        Equal(gradient.Evaluate(.5f), Color.red);
    }

    private static void CurveTangentsAndJumps()
    {
        var smooth = new AnimationCurve(new Keyframe(-1, 6), new Keyframe(2, -3), new Keyframe(3, 5));
        foreach (var (weight, slope) in new[] { (.5f, -.25f), (2f, -8.5f), (-2f, 13.5f) })
        {
            smooth.SmoothTangents(1, weight);
            Near(smooth[1].inTangent, slope);
            Near(smooth[1].outTangent, slope);
        }
        var extreme = new AnimationCurve(new Keyframe(-1e25f, 0), new Keyframe(0, 1), new Keyframe(1, 3));
        extreme.postWrapMode = WrapMode.PingPong;
        Equal(extreme.Evaluate(1), 3f);
        extreme.SmoothTangents(1, 1);
        Equal(extreme[1].outTangent, 1f / 1e25f);
        var jump = new AnimationCurve(new Keyframe(1, 6), new Keyframe(0, 2), new Keyframe(1, 8),
            new Keyframe(2, 12), new Keyframe(0, 4), new Keyframe(2, 14));
        Near(jump.Evaluate(0), 2);
        Near(jump.Evaluate(.5f), 5);
        Near(jump.Evaluate(1), 8);
        Near(jump.Evaluate(1.5f), 10);
        Near(jump.Evaluate(2), 14);
        Near(jump.Evaluate(0), 2);
        Equal(jump.AddKey(1, 9), -1);
        Equal(jump.MoveKey(3, new(1, 9)), 3);
        Near(jump.Evaluate(1), 9);
        jump.SmoothTangents(2, 0);
        jump.SmoothTangents(3, 0);
        Near(jump[2].inTangent, 2);
        Near(jump[3].outTangent, 3);
        jump.keys = [new(1, 5), new(1, 6), new(1, 7)];
        jump.preWrapMode = WrapMode.PingPong;
        jump.postWrapMode = WrapMode.Loop;
        jump.SmoothTangents(1, 0);
        Equal(jump[1].inTangent, 0f);
        Near(jump.Evaluate(-1), 5);
        Near(jump.Evaluate(1), 5);
        Near(jump.Evaluate(3), 7);
    }
}
