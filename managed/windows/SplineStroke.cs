// SPDX-License-Identifier: MIT
using System.Numerics;
using static System.Numerics.Vector3;

namespace Somnium.Windows;

// Simplificação de Douglas–Peucker em coordenadas locais. O desenho é um
// único gesto de histórico, independentemente do número de eventos do mouse.
internal static class SplineStroke
{
    public static SplineState Build(SplineState source, IReadOnlyList<Vector3> input, bool close, bool append, float tolerance)
    {
        if (append && source.Path.Closed) throw new InvalidDataException("Abra a curva antes de estender o traçado.");
        if (input.Count < 2) return source;
        var raw = input.ToArray();
        if (close && !append) raw[^1] = raw[0];
        var existing = append ? source.Path.Knots : [];
        int limit = SplineCurve.Limit - existing.Length;
        if (limit <= 0) throw new InvalidDataException("A curva já possui 160 pontos.");
        tolerance = Math.Max(.0001f, tolerance);
        var simplified = new List<Vector3>();
        for (int pass = 0; pass < 24; pass++)
        {
            simplified.Clear();
            bool[] kept = new bool[raw.Length];
            kept[0] = kept[^1] = true;
            var pending = new Stack<(int, int)>();
            pending.Push((0, raw.Length - 1));
            while (pending.TryPop(out var span))
            {
                var (first, last) = span;
                var line = raw[last] - raw[first];
                float denominator = Math.Max(1e-12f, line.LengthSquared());
                int at = -1;
                float maximum = tolerance * tolerance;
                for (int i = first + 1; i < last; i++)
                {
                    float t = Math.Clamp(Dot(raw[i] - raw[first], line) / denominator, 0, 1);
                    float distance = DistanceSquared(raw[first] + t * line, raw[i]);
                    if (distance > maximum) { at = i; maximum = distance; }
                }
                if (at < 0) continue;
                kept[at] = true;
                pending.Push((first, at)); pending.Push((at, last));
            }
            for (int k = 0; k < raw.Length; k++)
            {
                if (!kept[k] || k == raw.Length - 1 && close && !append) continue;
                if (simplified.Count > 0 && DistanceSquared(simplified[^1], raw[k]) < 1e-8f) continue;
                if (simplified.Count == 0 && append && DistanceSquared(existing[^1].Point, raw[k]) < 1e-8f) continue;
                simplified.Add(raw[k]);
            }
            if (simplified.Count <= limit) break;
            tolerance *= 1.5f;
        }
        var knots = existing.Concat(simplified.Select(p => new SplineKnot(p, Zero, Zero))).ToArray();
        if (knots.Length == existing.Length) return source;
        if (knots.Length < (close && !append ? 3 : 2)) throw new InvalidDataException("Desenhe um trecho mais longo.");
        return new(source.Path with { Knots = knots, Closed = close && !append }, knots.Length - 1);
    }
}
