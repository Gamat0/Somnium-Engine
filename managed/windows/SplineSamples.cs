// SPDX-License-Identifier: MIT
using System.Numerics;
using static System.Numerics.Vector3;

namespace Somnium.Windows;

internal readonly record struct SplineFrame(Vector3 Point, Vector3 Forward, Vector3 Right, Vector3 Up,
    float Scale, double Distance, int Segment, float T)
{
    // O eixo frontal do objeto é +Z. Câmeras usam a orientação inversa.
    public Vector3 Euler(bool reverse = false)
    {
        var forward = reverse ? -Forward : Forward;
        var right = reverse ? -Right : Right;
        float yaw = MathF.Atan2(forward.X, forward.Z);
        float pitch = -MathF.Asin(Math.Clamp(forward.Y, -1, 1));
        var start = Quaternion.CreateFromYawPitchRoll(yaw, pitch, 0);
        float roll = MathF.Atan2(Dot(right, Transform(UnitY, start)), Dot(right, Transform(UnitX, start)));
        return new Vector3(pitch, yaw, roll) * (180 / MathF.PI);
    }

    public Matrix4x4 Matrix => new(Right.X, Right.Y, Right.Z, 0, Up.X, Up.Y, Up.Z, 0,
        Forward.X, Forward.Y, Forward.Z, 0, Point.X, Point.Y, Point.Z, 1);
}

// A tabela de distâncias separa o parâmetro cúbico da distância percorrida.
// O tubo, a distribuição das cópias e as trilhas usam as mesmas amostras.
internal sealed class SplineSamples
{
    readonly SplineCurve curve;
    readonly double[][] lengths;
    readonly double[] offsets;
    public SplineCubic[] Cubics { get; }
    public SplineFrame[] Frames { get; }
    public double Length => offsets[^1];
    public Vector3 Center { get; }
    public float Radius { get; }

    static Vector3 Unit(Vector3 v, Vector3 fallback) => v.LengthSquared() < 1e-12f ? fallback : Normalize(v);
    static Vector3 Initial(Vector3 forward)
    {
        var cross = Cross(UnitY, forward);
        return Normalize(cross.LengthSquared() > 1e-8f ? cross : Cross(UnitZ, forward));
    }

    static Vector3 Parallel(Vector3 right, Vector3 from, Vector3 to)
    {
        var cross = Cross(from, to);
        float dot = Math.Clamp(Dot(from, to), -1, 1);
        if (dot > -.99999f)
        {
            var q = Quaternion.Normalize(new Quaternion(cross, 1 + dot));
            right = Transform(right, q);
        }
        return Unit(right - to * Dot(to, right), Initial(to));
    }

    public SplineSamples(SplineCurve path)
    {
        path.Validate();
        curve = path;
        int spans = path.Segments;
        lengths = new double[spans][];
        offsets = new double[spans + 1];
        Cubics = new SplineCubic[spans];
        int divisions = Math.Max(64, path.Resolution * 4);
        for (int i = 0; i < spans; i++)
        {
            var cubic = Cubics[i] = new(path.Resolve(i), path.Resolve((i + 1) % path.Knots.Length));
            var table = lengths[i] = new double[divisions + 1];
            var previous = cubic.A.Point;
            for (int k = 1; k <= divisions; k++)
            {
                var p = cubic.Point(k / (float)divisions);
                table[k] = table[k - 1] + Distance(previous, p);
                previous = p;
            }
            if (!double.IsFinite(table[^1]) || table[^1] < .00001)
                throw new InvalidDataException("Um segmento ficou sem comprimento.");
            offsets[i + 1] = offsets[i] + table[^1];
        }

        int count = path.Resolution * spans + 1;
        Frames = new SplineFrame[count];
        var rolls = new float[count];
        Vector3 lo = new(float.PositiveInfinity), hi = -lo;
        for (int k = 0; k < count; ++k)
        {
            int i = Math.Min(spans - 1, k / path.Resolution);
            int local = k - i * path.Resolution;
            var cubic = Cubics[i];
            double d = lengths[i][^1] * local / path.Resolution;
            float t = Parameter(i, d);
            var point = cubic.Point(t);
            var forward = cubic.Velocity(t);
            if (local == 0 && (i > 0 || path.Closed))
            {
                var before = Cubics[(i + spans - 1) % spans].Velocity(1);
                forward = Unit(before + forward, forward);
            }
            if (k == count - 1 && path.Closed) forward = Frames[0].Forward;
            Vector3 right = k == 0 ? Initial(forward) : Parallel(Frames[k - 1].Right, Frames[k - 1].Forward, forward);
            if (path.Level)
            {
                var ground = Cross(UnitY, forward);
                if (ground.LengthSquared() > 1e-6f) right = Normalize(ground);
            }
            Frames[k] = new(point, forward, right, Cross(forward, right), float.Lerp(cubic.A.Scale, cubic.B.Scale, t),
                offsets[i] + d, i, t);
            rolls[k] = float.Lerp(cubic.A.Roll, cubic.B.Roll, t) * (MathF.PI / 180);
            lo = Min(lo, point); hi = Max(hi, point);
        }

        // Em percursos fechados o transporte paralelo pode retornar com uma
        // torção residual. Repartimos essa diferença ao longo de todo o arco.
        float closure = path.Closed ? MathF.Atan2(
            Dot(Cross(Frames[^1].Right, Frames[0].Right), Frames[0].Forward),
            Dot(Frames[^1].Right, Frames[0].Right)) : 0;
        for (int k = 0; k < count; k++)
        {
            var row = Frames[k];
            float bank = rolls[k] + closure * (float)(row.Distance / Length);
            var right = row.Right * MathF.Cos(bank) + row.Up * MathF.Sin(bank);
            Frames[k] = row with { Right = right, Up = Cross(row.Forward, right) };
        }
        if (path.Closed) Frames[^1] = Frames[0] with { Distance = Length, Segment = spans - 1, T = 1 };
        Center = (lo + hi) * .5f;
        Radius = Math.Max(.1f, (hi - lo).Length() * .5f + .5f * path.Width * path.Knots.Max(k => k.Scale));
    }

    float Parameter(int segment, double distance)
    {
        var table = lengths[segment];
        if (distance <= 0) return 0;
        if (distance >= table[^1]) return 1;
        int k = Array.BinarySearch(table, distance);
        if (k >= 0) return k / (float)(table.Length - 1);
        int j = ~k;
        return (float)((j - 1 + (distance - table[j - 1]) / (table[j] - table[j - 1])) / (table.Length - 1));
    }

    public SplineFrame At(double distance)
    {
        if (distance <= 0) return Frames[0];
        if (distance >= Length) return Frames[^1];
        int hit = Array.BinarySearch(offsets, distance);
        if (hit >= 0) return Frames[hit * curve.Resolution];
        int i = ~hit - 1;
        double local = distance - offsets[i];
        float t = Parameter(i, local);
        double step = local * curve.Resolution / lengths[i][^1];
        int index = Math.Min(curve.Resolution - 1, (int)step);
        var a = Frames[i * curve.Resolution + index];
        var b = Frames[i * curve.Resolution + index + 1];
        float blend = (float)(step - index);
        var forward = Unit(Lerp(a.Forward, b.Forward, blend), Cubics[i].Velocity(t));
        var right = Lerp(a.Right, b.Right, blend);
        right = Unit(right - forward * Dot(right, forward), Initial(forward));
        return new(Cubics[i].Point(t), forward, right, Cross(forward, right), float.Lerp(a.Scale, b.Scale, blend),
            distance, i, t);
    }

    public SplineFrame Fraction(double fraction) => At(Math.Clamp(fraction, 0, 1) * Length);
    public SplineFrame Knot(int index) => Frames[index * curve.Resolution];
    public IEnumerable<SplineFrame> Distribute(int count, bool ends)
    {
        if (count is < 1 or > 512) throw new InvalidDataException("Escolha de 1 a 512 cópias.");
        for (int i = 0; i < count; i++)
        {
            double fraction = curve.Closed ? i / (double)count :
                ends && count > 1 ? i / (double)(count - 1) : (i + .5) / count;
            yield return Fraction(fraction);
        }
    }
}
