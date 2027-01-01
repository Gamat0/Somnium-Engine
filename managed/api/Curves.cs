// SPDX-License-Identifier: MIT
namespace Somnium;

public enum WrapMode { Default = 0, Once = 1, Clamp = Once, Loop = 2, PingPong = 4, ClampForever = 8 }
[Flags]
public enum WeightedMode { None = 0, In = 1, Out = 2, Both = In | Out }

public struct Keyframe
{
    public float time, value, inTangent, outTangent, inWeight, outWeight;
    public WeightedMode weightedMode;

    public Keyframe(float time, float value) : this(time, value, 0, 0) { }
    public Keyframe(float time, float value, float inTangent, float outTangent)
    {
        (this.time, this.value) = (time, value);
        (this.inTangent, this.outTangent) = (inTangent, outTangent);
        inWeight = outWeight = 0;
        weightedMode = WeightedMode.None;
    }
    public Keyframe(float time, float value, float inTangent, float outTangent, float inWeight, float outWeight)
        : this(time, value, inTangent, outTangent)
    {
        (this.inWeight, this.outWeight) = (inWeight, outWeight);
        weightedMode = WeightedMode.Both;
    }
}

/// <summary>Curva escalar de chaves ordenadas. As tangentes são derivadas por unidade de tempo.</summary>
public sealed class AnimationCurve
{
    private Keyframe[] points = [];
    public WrapMode preWrapMode { get; set; } = WrapMode.ClampForever;
    public WrapMode postWrapMode { get; set; } = WrapMode.ClampForever;
    public int length => points.Length;
    public Keyframe this[int index] => points[index];
    public Keyframe[] keys
    {
        get => (Keyframe[])points.Clone();
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            // A ordem de chaves coincidentes define os dois lados de um salto.
            var next = value.OrderBy(static key => key.time).ToArray();
            foreach (var key in next) Check(key);
            points = next;
        }
    }
    public AnimationCurve(params Keyframe[] keys) => this.keys = keys;
    public static AnimationCurve Linear(float timeStart, float valueStart, float timeEnd, float valueEnd)
    {
        if (timeStart == timeEnd) return new AnimationCurve(new Keyframe(timeStart, valueStart));
        float slope = (valueEnd - valueStart) / (timeEnd - timeStart);
        return new AnimationCurve(new Keyframe(timeStart, valueStart, slope, slope),
            new Keyframe(timeEnd, valueEnd, slope, slope));
    }
    public static AnimationCurve EaseInOut(float timeStart, float valueStart, float timeEnd, float valueEnd) =>
        timeStart == timeEnd ? new AnimationCurve(new Keyframe(timeStart, valueStart)) :
            new AnimationCurve(new Keyframe(timeStart, valueStart), new Keyframe(timeEnd, valueEnd));
    public static AnimationCurve Constant(float timeStart, float timeEnd, float value) =>
        EaseInOut(timeStart, value, timeEnd, value);

    private static void Check(Keyframe key)
    {
        // Tangentes infinitas representam degraus.
        if (!float.IsFinite(key.time) || !float.IsFinite(key.value) ||
            float.IsNaN(key.inTangent) || float.IsNaN(key.outTangent) ||
            !float.IsFinite(key.inWeight) || !float.IsFinite(key.outWeight) ||
            key.inWeight is < 0 or > 1 || key.outWeight is < 0 or > 1)
            throw new ArgumentException("A chave exige tempo e valor finitos, tangentes válidas e pesos entre zero e um.");
    }
    private int Boundary(float time, bool afterEqual = false)
    {
        int low = 0, high = length;
        while (low < high)
        {
            int mid = low + (high - low) / 2;
            if (points[mid].time < time || (afterEqual && points[mid].time == time)) low = mid + 1;
            else high = mid;
        }
        return low;
    }
    public int AddKey(float time, float value)
    {
        int index = AddKey(new Keyframe(time, value));
        if (index >= 0) SmoothTangents(index, 0);
        return index;
    }
    public int AddKey(Keyframe key)
    {
        Check(key);
        int index = Boundary(key.time);
        if (index < length && points[index].time == key.time) return -1;
        Array.Resize(ref points, length + 1);
        Array.Copy(points, index, points, index + 1, length - index - 1);
        points[index] = key;
        return index;
    }
    public int MoveKey(int index, Keyframe key)
    {
        float previousTime = points[index].time;
        Check(key);
        if (key.time == previousTime)
        {
            points[index] = key;
            return index;
        }
        int to = Boundary(key.time);
        if (to < length && points[to].time == key.time) return -1;
        if (to > index)
        {
            to--;
            Array.Copy(points, index + 1, points, index, to - index);
        }
        else if (to < index) Array.Copy(points, to, points, to + 1, index - to);
        points[to] = key;
        return to;
    }
    public void RemoveKey(int index)
    {
        _ = points[index];
        Array.Copy(points, index + 1, points, index, length - index - 1);
        Array.Resize(ref points, length - 1);
    }
    public void SmoothTangents(int index, float weight)
    {
        if (!float.IsFinite(weight)) throw new ArgumentOutOfRangeException(nameof(weight));
        var key = points[index];
        static double Slope(Keyframe a, Keyframe b) => ((double)b.value - a.value) / ((double)b.time - a.time);
        bool hasLeft = index > 0 && points[index - 1].time < key.time;
        bool hasRight = index + 1 < length && key.time < points[index + 1].time;
        double left = hasLeft ? Slope(points[index - 1], key) : 0;
        double right = hasRight ? Slope(key, points[index + 1]) : 0;
        // Um peso positivo favorece a entrada. Pesos fora de [-1, 1] extrapolam.
        double slope = !hasLeft ? right : !hasRight ? left :
            ((1d + weight) * left + (1d - weight) * right) * .5;
        points[index].inTangent = points[index].outTangent = (float)slope;
    }
    public float Evaluate(float time)
    {
        if (!float.IsFinite(time)) throw new ArgumentOutOfRangeException(nameof(time));
        if (length == 0) return 0;
        if (length == 1) return points[0].value;
        float start = points[0].time, end = points[^1].time;
        if (start == end) return time <= start ? points[0].value : points[^1].value;
        if (time == end)
        {
            if (postWrapMode != WrapMode.Loop) return points[^1].value;
            time = start;
        }
        else if (time < start || time > end)
        {
            var mode = time < start ? preWrapMode : postWrapMode;
            if (mode is not (WrapMode.Loop or WrapMode.PingPong))
                return time < start ? points[0].value : points[^1].value;
            double span = (double)end - start;
            double period = mode == WrapMode.Loop ? span : 2 * span;
            double offset = ((double)time - start) % period;
            if (offset < 0) offset += period;
            if (offset > span) offset = period - offset;
            time = (float)(offset <= span * .5 ? start + offset : end - (span - offset));
        }
        // No início repetido, a primeira chave prevalece. Nos outros instantes,
        // a última chave coincidente abre o segmento, em qualquer ordem de leitura.
        if (time == start && points[1].time == start) return points[0].value;
        int next = Boundary(time, afterEqual: true);
        if (next >= length) return points[^1].value;
        var b = points[next];
        var a = points[next - 1];
        if (float.IsPositiveInfinity(a.outTangent) || float.IsPositiveInfinity(b.inTangent)) return a.value;
        if (float.IsNegativeInfinity(a.outTangent) || float.IsNegativeInfinity(b.inTangent)) return b.value;
        if (a.time == time) return a.value;

        double duration = (double)b.time - a.time;
        double t = (time - (double)a.time) / duration;
        bool wa = (a.weightedMode & WeightedMode.Out) != 0;
        bool wb = (b.weightedMode & WeightedMode.In) != 0;
        double left = wa ? a.outWeight : 1d / 3;
        double right = wb ? b.inWeight : 1d / 3;
        if (wa || wb)
        {
            // Com pesos, o eixo temporal também é uma curva de Bézier. Invertemos o
            // trecho monotônico por bisseção, inclusive quando a derivada é nula.
            double low = 0, high = 1;
            for (int i = 0; i < 25; i++)
            {
                double mid = (low + high) * .5;
                if (Bezier(0, left, 1 - right, 1, mid) < t) low = mid;
                else high = mid;
            }
            t = (low + high) * .5;
        }
        return (float)Bezier(a.value, a.value + duration * left * a.outTangent,
            b.value - duration * right * b.inTangent, b.value, t);
    }

    private static double Bezier(double a, double b, double c, double d, double t)
    {
        double s = 1 - t;
        return s * s * s * a + 3 * s * s * t * b + 3 * s * t * t * c + t * t * t * d;
    }
}

public enum GradientMode { Blend, Fixed }

public struct GradientColorKey(Color color, float time)
{
    public Color color = color;
    public float time = time;
}
public struct GradientAlphaKey(float alpha, float time)
{
    public float alpha = alpha, time = time;
}

/// <summary>Faixas de cor e opacidade interpoladas de forma independente.</summary>
public sealed class Gradient
{
    private GradientColorKey[] colors = [new(Color.white, 0), new(Color.white, 1)];
    private GradientAlphaKey[] alphas = [new(1, 0), new(1, 1)];
    public GradientMode mode { get; set; }
    public GradientColorKey[] colorKeys
    {
        get => (GradientColorKey[])colors.Clone();
        set => SetKeys(value, alphas);
    }
    public GradientAlphaKey[] alphaKeys
    {
        get => (GradientAlphaKey[])alphas.Clone();
        set => SetKeys(colors, value);
    }

    public void SetKeys(GradientColorKey[] colorKeys, GradientAlphaKey[] alphaKeys)
    {
        ArgumentNullException.ThrowIfNull(colorKeys);
        ArgumentNullException.ThrowIfNull(alphaKeys);
        if (colorKeys.Length == 0 || alphaKeys.Length == 0)
            throw new ArgumentException("Use ao menos uma chave de cor e uma de opacidade.");
        static T[] Ordered<T>(T[] keys, Func<T, float> time)
        {
            var ordered = keys.OrderBy(time).ToArray();
            for (int i = 0; i < ordered.Length; i++)
            {
                float t = time(ordered[i]);
                if (!float.IsFinite(t) || t < 0 || t > 1 || i > 0 && time(ordered[i - 1]) == t)
                    throw new ArgumentException("Use tempos distintos entre zero e um em cada faixa.");
            }
            return ordered;
        }
        foreach (var key in colorKeys)
            if (!float.IsFinite(key.color.r) || !float.IsFinite(key.color.g) || !float.IsFinite(key.color.b))
                throw new ArgumentException("A cor exige canais finitos.");
        foreach (var key in alphaKeys)
            if (!float.IsFinite(key.alpha) || key.alpha < 0 || key.alpha > 1)
                throw new ArgumentException("A opacidade deve estar entre zero e um.");
        (colors, alphas) = (Ordered(colorKeys, k => k.time), Ordered(alphaKeys, k => k.time));
    }
    public Color Evaluate(float time)
    {
        if (!float.IsFinite(time)) throw new ArgumentOutOfRangeException(nameof(time));
        int i = 0, j = 0;
        while (i + 1 < colors.Length && colors[i + 1].time <= time) i++;
        while (j + 1 < alphas.Length && alphas[j + 1].time <= time) j++;
        var color = colors[i].color;
        float alpha = alphas[j].alpha;
        if (mode == GradientMode.Blend)
        {
            if (i + 1 < colors.Length)
                color = Color.Lerp(color, colors[i + 1].color, Mathf.InverseLerp(colors[i].time, colors[i + 1].time, time));
            if (j + 1 < alphas.Length)
                alpha = Mathf.Lerp(alpha, alphas[j + 1].alpha, Mathf.InverseLerp(alphas[j].time, alphas[j + 1].time, time));
        }
        color.a = alpha;
        return color;
    }
}
