// SPDX-License-Identifier: MIT
using System.Numerics;
using static System.Numerics.Vector3;

namespace Somnium.Windows;

internal static class ModelingShapes
{
    internal static readonly (string Key, string Label)[] Shapes =
    [
        ("box", "Cubo"), ("plane", "Plano"), ("floor", "Piso"), ("ramp", "Rampa"),
        ("stairs", "Escada"), ("arch", "Arco"), ("column", "Coluna"),
        ("cylinder", "Cilindro"), ("cone", "Cone"), ("pyramid", "Pirâmide"), ("crystal", "Cristal"),
        ("sphere", "Esfera"), ("capsule", "Cápsula"), ("torus", "Toro"), ("gear", "Engrenagem"),
        ("circle", "Disco")
    ];

    public static ModelingMesh Make(string shape, Vector3 size, int steps, int rgb)
    {
        if (Math.Min(size.X, Math.Min(size.Y, size.Z)) < .001f)
            throw new InvalidDataException("Use dimensões positivas.");
        var points = new List<Vector3>();
        var faces = new List<ModelingFace>();
        steps = Math.Clamp(steps, 3, 64);
        int Point(Vector3 p) { points.Add(p * size); return points.Count - 1; }
        void Face(params int[] ids) => faces.Add(new(ids, rgb & 0xffffff));
        static Vector2 Circle(float t) => new(MathF.Cos(t), MathF.Sin(t));

        void Profile(List<Vector2> path, bool solid = true)
        {
            var front = path.Select(p => Point(new(p, solid ? .5f : 0))).ToArray();
            Face(front);
            if (!solid) return;
            var back = path.Select(p => Point(new(p, -.5f))).ToArray();
            Face(back.Reverse().ToArray());
            for (int i = 0; i < path.Count; i++)
            {
                int j = (i + 1) % path.Count;
                Face(back[i], back[j], front[j], front[i]);
            }
        }

        void Lathe(List<(float Radius, float Height)> path)
        {
            int[]? last = null;
            foreach (var (r, h) in path)
            {
                int[] ring;
                if (r == 0) ring = Enumerable.Repeat(Point(UnitY * h), steps).ToArray();
                else
                {
                    ring = new int[steps];
                    for (int i = 0; i < steps; i++)
                    {
                        var v = Circle(i * MathF.Tau / steps) * r;
                        ring[i] = Point(new(v.X, h, -v.Y));
                    }
                }
                if (last == null)
                {
                    if (r > 0) Face(ring.Reverse().ToArray());
                }
                else
                    for (int i = 0; i < steps; i++)
                    {
                        int j = (i + 1) % steps;
                        if (last[i] == last[j]) Face(last[i], ring[j], ring[i]);
                        else if (ring[i] == ring[j]) Face(last[i], last[j], ring[i]);
                        else Face(last[i], last[j], ring[j], ring[i]);
                    }
                last = ring;
            }
            if (last != null && path[^1].Radius > 0) Face(last);
        }

        switch (shape)
        {
            case "box":
            case "plane":
                Profile([new(-.5f, -.5f), new(.5f, -.5f), new(.5f, .5f), new(-.5f, .5f)], shape == "box");
                break;
            case "floor":
                Face(Point(new(-.5f, 0, .5f)), Point(new(.5f, 0, .5f)),
                     Point(new(.5f, 0, -.5f)), Point(new(-.5f, 0, -.5f)));
                break;
            case "ramp":
                Profile([new(-.5f, -.5f), new(.5f, -.5f), new(.5f, .5f)]);
                break;
            case "stairs":
                {
                    var path = new List<Vector2> { new(-.5f, -.5f), new(.5f, -.5f) };
                    for (int i = 0; i < steps; i++)
                    {
                        float x = .5f - (float)i / steps;
                        path.Add(new(x, x)); path.Add(new(x - 1f / steps, x));
                    }
                    Profile(path);
                    break;
                }
            case "arch":
                {
                    var path = new List<Vector2>();
                    for (int i = 0; i <= steps; i++) path.Add(Circle(MathF.PI * i / steps) * new Vector2(.5f, 1) - new Vector2(0, .5f));
                    for (int i = steps; i >= 0; i--) path.Add(Circle(MathF.PI * i / steps) * new Vector2(.345f, .69f) - new Vector2(0, .5f));
                    Profile(path);
                    break;
                }
            case "gear":
                {
                    var path = new List<Vector2>();
                    for (int i = 0; i < steps; i++)
                        foreach (var (angle, radius) in new[] { (0f, .4f), (.12f, .5f), (.49f, .5f), (.61f, .4f) })
                            path.Add(Circle(MathF.Tau * (i + angle) / steps) * radius);
                    Profile(path);
                    break;
                }
            case "circle":
                Profile(Enumerable.Range(0, steps).Select(i => Circle(MathF.Tau * i / steps) * .5f).ToList(), false);
                break;
            case "cylinder": Lathe([(.5f, -.5f), (.5f, .5f)]); break;
            case "column":
                Lathe([(.5f, -.5f), (.5f, -.425f), (.39f, -.39f), (.33f, -.34f),
                       (.3f, .34f), (.39f, .39f), (.5f, .425f), (.5f, .5f)]);
                break;
            case "cone": Lathe([(.5f, -.5f), (0, .5f)]); break;
            case "pyramid":
                ProfilePyramid();
                break;
            case "crystal":
                steps = 4;
                Lathe([(0, -.5f), (.5f, 0), (0, .5f)]);
                break;
            case "sphere":
            case "capsule":
                {
                    bool capsule = shape == "capsule";
                    var rings = new List<(float, float)> { (0, -.5f) };
                    int half = Math.Max(2, steps / 4);
                    for (int k = 1 - half; k < half; k++)
                    {
                        var v = Circle(k * MathF.PI / (2 * half));
                        if (capsule)
                        {
                            if (k <= 0) rings.Add((v.X * .5f, (v.Y * .5f - .365f) / 1.73f));
                            if (k >= 0) rings.Add((v.X * .5f, (v.Y * .5f + .365f) / 1.73f));
                        }
                        else rings.Add((v.X * .5f, v.Y * .5f));
                    }
                    rings.Add((0, .5f));
                    Lathe(rings);
                    break;
                }
            case "torus":
                {
                    int sections = Math.Max(5, steps / 2);
                    var rings = new int[steps, sections];
                    for (int i = 0; i < steps; i++)
                    {
                        Vector3 axis = new(Circle(MathF.Tau * i / steps), 0);
                        for (int j = 0; j < sections; j++)
                        {
                            var cross = Circle(MathF.Tau * j / sections);
                            rings[i, j] = Point(axis * (.36f + cross.X * .14f) + UnitZ * (.14f * cross.Y));
                        }
                    }
                    for (int i = 0; i < steps; i++)
                        for (int j = 0; j < sections; j++)
                        {
                            int ni = (i + 1) % steps, nj = (j + 1) % sections;
                            Face(rings[i, j], rings[ni, j], rings[ni, nj], rings[i, nj]);
                        }
                    break;
                }
            default: throw new InvalidDataException("Forma desconhecida.");
        }
        return new(points.ToArray(), faces.ToArray(), shape is "sphere" or "capsule" or "torus");

        void ProfilePyramid()
        {
            int a = Point(new(-.5f, -.5f, .5f)), b = Point(new(.5f, -.5f, .5f));
            int c = Point(new(.5f, -.5f, -.5f)), d = Point(new(-.5f, -.5f, -.5f)), tip = Point(UnitY * .5f);
            Face(d, c, b, a);
            Face(a, b, tip); Face(b, c, tip); Face(c, d, tip); Face(d, a, tip);
        }
    }
}
