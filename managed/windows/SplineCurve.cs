// SPDX-License-Identifier: MIT
using System.Numerics;
using static System.Numerics.Vector3;

namespace Somnium.Windows;

internal enum SplineShape { Road, Tube, Ribbon }
internal enum SplineMode { Auto, Linear, Mirrored, Aligned, Free }
internal enum SplinePart { Point, Incoming, Outgoing }
internal sealed record SplineTexture(string Name, byte[] Png);
internal readonly record struct SplineKnot(Vector3 Point, Vector3 In, Vector3 Out,
    SplineMode Mode = SplineMode.Auto, float Scale = 1, float Roll = 0)
{
    public Vector3 Position(SplinePart part) => Point + (part switch
    {
        SplinePart.Incoming => In,
        SplinePart.Outgoing => Out,
        _ => Zero
    });

    public SplineKnot Move(SplinePart part, Vector3 value)
    {
        if (part == SplinePart.Point) return this with { Point = value };
        var mode = Mode switch
        {
            SplineMode.Auto => SplineMode.Aligned,
            SplineMode.Linear => SplineMode.Free,
            _ => Mode
        };
        var arm = value - Point;
        bool incoming = part == SplinePart.Incoming;
        var opposite = incoming ? Out : In;
        if (mode == SplineMode.Mirrored) opposite = -arm;
        else if (mode == SplineMode.Aligned && arm.LengthSquared() > 1e-14f) opposite = -Normalize(arm) * opposite.Length();
        return this with { In = incoming ? arm : opposite, Out = incoming ? opposite : arm, Mode = mode };
    }

    public SplineKnot ChangeMode(SplineMode mode, SplinePart part)
    {
        if (mode is SplineMode.Auto or SplineMode.Linear or SplineMode.Free) return this with { Mode = mode };
        var selected = part == SplinePart.Incoming ? SplinePart.Incoming : SplinePart.Outgoing;
        var next = this with { Mode = mode };
        return next.Move(selected, Position(selected));
    }
}

// As alças permanecem relativas ao ponto. Mover um nó mantém seus vetores.
internal sealed record SplineCurve(SplineKnot[] Knots)
{
    public const int Limit = 160;
    public bool Closed { get; init; }
    public SplineShape Shape { get; init; }
    public int Resolution { get; init; } = 20;
    public int Sides { get; init; } = 12;
    public float Width { get; init; } = 1.5f;
    public float Height { get; init; } = .14f;
    public float Repeat { get; init; } = 2;
    public int Color { get; init; } = 0x566371;
    public int Border { get; init; } = 0xe8c372;
    public bool Stripe { get; init; } = true;
    public bool Caps { get; init; } = true;
    public bool Level { get; init; } = true;
    public SplineTexture? Texture { get; init; }
    public int Segments => Closed ? Knots.Length : Knots.Length - 1;

    public static SplineCurve Preset(int index)
    {
        static SplineKnot Auto(float x, float y, float z) => new(new(x, y, z), Zero, Zero);
        static SplineKnot Arc(Vector3 center, Vector3 direction) => new(center, -direction, direction, SplineMode.Mirrored);
        const float r = 4, k = 2.209139f;
        return index switch
        {
            1 => new([Auto(-5, 0, 0), Auto(5, 0, 0)]),
            2 => new([Arc(UnitX * r, UnitZ * k), Arc(UnitZ * r, -UnitX * k),
                Arc(-UnitX * r, -UnitZ * k), Arc(-UnitZ * r, UnitX * k)])
            { Closed = true, Width = 1.2f },
            3 => new([Auto(-4, 0, -2), Auto(-1.8f, .3f, -3), Auto(2, 1.4f, -2), Auto(4, 1.5f, 1.8f),
                Auto(.75f, .4f, 3), Auto(-3.6f, 0, 2.4f)])
            { Closed = true, Width = 1.1f },
            4 => new(Enumerable.Range(0, 13).Select(i =>
                Auto(2.4f * MathF.Cos(i * MathF.PI / 3), i * .4f, 2.4f * MathF.Sin(i * MathF.PI / 3))).ToArray())
            { Shape = SplineShape.Tube, Width = .5f, Level = false, Color = 0x64abb4 },
            5 => new([Auto(-4, 0, -1), Auto(-2, 2.1f, 1) with { Roll = 45 }, Auto(1, .6f, 1) with { Roll = -20 },
                Auto(4, 2, 0) with { Roll = 70 }])
            { Shape = SplineShape.Ribbon, Width = 1.15f, Color = 0xc27557, Level = false },
            _ => new([Auto(-5.4f, 0, -2.6f), Auto(-2.5f, .08f, .9f), Auto(.35f, .42f, -.75f),
                Auto(3, .18f, -1), Auto(5, 0, 2.4f)])
        };
    }

    public void Validate()
    {
        if (Knots.Length > Limit || Knots.Length < (Closed ? 3 : 2))
            throw new InvalidDataException("Use de 2 a 160 pontos. Uma curva fechada exige pelo menos 3.");
        if (!Enum.IsDefined(Shape) || Resolution is < 2 or > 64 || Sides is < 3 or > 48 ||
            !float.IsFinite(Width + Height + Repeat) || Width is < .01f or > 10000 ||
            Height is < .001f or > 1000 || Repeat is < .01f or > 10000 ||
            Color is < 0 or > 0xffffff || Border is < 0 or > 0xffffff)
            throw new InvalidDataException("Dimensões ou resolução da curva fora da faixa.");
        if (Texture?.Png.Length > SplineFile.TextureLimit) throw new InvalidDataException("A textura ultrapassa 8 MiB.");
        static bool Valid(Vector3 p) => float.IsFinite(p.LengthSquared()) && p.LengthSquared() < 4e10f;
        for (int i = 0; i < Knots.Length; i++)
        {
            var knot = Knots[i];
            if (!Valid(knot.Point) || !Valid(knot.In) || !Valid(knot.Out) || !Enum.IsDefined(knot.Mode) ||
                !float.IsFinite(knot.Scale + knot.Roll) || knot.Scale is < .01f or > 100 || knot.Roll is < -3600 or > 3600)
                throw new InvalidDataException($"O ponto {i + 1} tem uma posição, tangente ou inclinação inválida.");
            if (i < Segments && DistanceSquared(knot.Point, Knots[(i + 1) % Knots.Length].Point) < 1e-8f)
                throw new InvalidDataException("Mantenha pontos vizinhos em posições diferentes.");
        }
    }

    public SplineKnot Resolve(int i)
    {
        var knot = Knots[i];
        if (knot.Mode is not (SplineMode.Auto or SplineMode.Linear)) return knot;
        var incoming = (i == 0 && !Closed ? Zero : Knots[(i + Knots.Length - 1) % Knots.Length].Point - knot.Point);
        var outgoing = (i == Knots.Length - 1 && !Closed ? Zero : Knots[(i + 1) % Knots.Length].Point - knot.Point);
        if (incoming == Zero) incoming = -outgoing;
        if (outgoing == Zero) outgoing = -incoming;
        if (knot.Mode == SplineMode.Linear) return knot with { In = incoming / 3, Out = outgoing / 3 };
        var axis = Normalize(outgoing) - Normalize(incoming);
        axis = axis.LengthSquared() < 1e-10f ? Normalize(outgoing) : Normalize(axis);
        return knot with { In = -axis * incoming.Length() / 3, Out = axis * outgoing.Length() / 3 };
    }

    public SplineCurve With(int i, SplineKnot knot)
    {
        if (knot == Knots[i]) return this;
        var knots = (SplineKnot[])Knots.Clone();
        knots[i] = knot;
        return this with { Knots = knots };
    }

    public SplineCurve Reversed() => this with
    {
        Knots = Knots.Reverse().Select(k => k with { In = k.Out, Out = k.In, Roll = -k.Roll }).ToArray()
    };

    public SplineCurve Remove(int i) => this with { Knots = Knots.Where((_, k) => k != i).ToArray() };

    public SplineCurve Append(Vector3? position = null)
    {
        var end = Resolve(Knots.Length - 1);
        var tangent = end.Out.LengthSquared() > 1e-9f ? Normalize(end.Out) : Normalize(end.Point - Knots[^2].Point);
        float length = Distance(end.Point, Knots[^2].Point);
        var add = new SplineKnot(position ?? end.Point + tangent * length, Zero, Zero, SplineMode.Auto, end.Scale, end.Roll);
        return this with { Knots = [.. Knots, add] };
    }

    // A subdivisão de De Casteljau preserva o traçado exato da curva cúbica,
    // inclusive no segmento entre o último e o primeiro ponto.
    public SplineCurve Split(int segment, float t)
    {
        if ((uint)segment >= Segments || !(t > 0 && t < 1)) throw new InvalidDataException("Escolha um ponto no interior de um segmento.");
        int right = (segment + 1) % Knots.Length;
        var a = Resolve(segment); var b = Resolve(right);
        var p = a.Point + a.Out; var q = b.Point + b.In;
        var x = Lerp(a.Point, p, t); var y = Lerp(p, q, t); var z = Lerp(q, b.Point, t);
        var l = Lerp(x, y, t); var r = Lerp(y, z, t);
        var center = Lerp(l, r, t);
        var knots = Knots.ToList();
        knots[segment] = a with { Out = x - a.Point, Mode = SplineMode.Free };
        knots[right] = b with { In = z - b.Point, Mode = SplineMode.Free };
        knots.Insert(segment + 1, new(center, l - center, r - center, SplineMode.Aligned,
            float.Lerp(a.Scale, b.Scale, t), float.Lerp(a.Roll, b.Roll, t)));
        return this with { Knots = knots.ToArray() };
    }
}

internal readonly record struct SplineCubic(SplineKnot A, SplineKnot B)
{
    public Vector3 Point(float t)
    {
        float u = 1 - t;
        return A.Point * (u * u * u) + (A.Point + A.Out) * (3 * u * u * t)
            + (B.Point + B.In) * (3 * u * t * t) + B.Point * (t * t * t);
    }

    public Vector3 Velocity(float t)
    {
        float u = 1 - t;
        var derivative = A.Out * (u * u) + (B.Point + B.In - A.Point - A.Out) * (2 * u * t) - B.In * (t * t);
        if (derivative.LengthSquared() < 1e-14f)
            derivative = Point(Math.Min(1, t + .001f)) - Point(Math.Max(0, t - .001f));
        return derivative.LengthSquared() > 1e-16f ? Normalize(derivative) : Normalize(B.Point - A.Point);
    }
}
