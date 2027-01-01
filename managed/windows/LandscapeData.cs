// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal enum LandscapeTool
{
    Brush, Erase, Fill, Sample, Line, Rectangle,
    Raise, Lower, Smooth, Flatten, Restore, Level, Layer, ClearLayer, Hole, Seal
}

// Mantém uma edição isolada até Aplicar. Cada gesto ocupa uma entrada no
// histórico local, mesmo para traços que atravessam centenas de células.
internal sealed partial class LandscapeData
{
    public const int CellLimit = 32768, CoordinateLimit = 99999;
    public bool Terrain { get; }
    public bool CanCollide { get; }
    public float Seed { get; private set; }
    public int Detail { get; private set; }
    public int Side => Detail + 1;
    public Vector3 Scale { get; private set; }
    public TerrainRecipe? Recipe { get; private set; }
    public TerrainSurface Surface { get; private set; }
    public int Layer { get; set; }
    public bool Solid { get; private set; }
    public float Cell { get; private set; }
    public float Height { get; private set; }
    public string Bottom { get; private set; }
    public string Top { get; private set; }
    public string BrushColor { get; set; } = "#6594d5";
    public int Radius { get; set; }
    public float Strength { get; set; } = .4f;
    public float Level { get; set; }
    public string Notice { get; private set; } = "";
    public Dictionary<Point, string> Tiles { get; private set; } = [];
    public float[] Elevation { get; private set; } = [];
    public bool CanUndo => past.Count > 0;
    public bool CanRedo => future.Count > 0;
    public bool Changed => version != 0;
    public bool InStroke => initial != null;
    public Point Start { get; private set; }
    public LandscapeTool Tool { get; private set; }

    readonly JsonObject source;
    float[] procedural = [];
    readonly float[] original = [];
    int version, serial;
    Point previous;
    bool altered;
    sealed record Snapshot(int Version, Dictionary<Point, string> Tiles, float[] Elevation,
        float Height, float Cell, bool Solid, string Bottom, string Top, float Seed, Vector3 Scale,
        TerrainRecipe? Recipe, float[] Procedural, TerrainSurface Surface);
    Snapshot? initial;
    readonly List<Snapshot> past = [], future = [];

    public LandscapeData(JsonObject entity, bool terrain)
    {
        Terrain = terrain;
        source = entity[terrain ? "terrain" : "tiles"]!.AsObject();
        Scale = Vector3.Abs(SceneData.Vec(entity["scale"], Vector3.One));
        Bottom = entity["mesh"].S("color", "#79b48e");
        Top = source.S("color", "#dbcbb3");
        Seed = SceneData.Number(source["seed"], 4);
        Detail = Math.Clamp((int)SceneData.Number(source["detail"], 48), 2, 128);
        Height = SceneData.Number(source["height"], 1);
        Cell = Math.Clamp(SceneData.Number(source["cell"], 1), .01f, 100);
        var rotation = SceneData.Vec(entity["rotation"]);
        CanCollide = entity.S("parent") == "" && rotation.X % 360 == 0 && rotation.Y % 360 == 0 && rotation.Z % 360 == 0;
        if (Terrain) CanCollide &= Scale.X > 0 && Scale.Z > 0 && Scale.Y > 0;
        Solid = source.B("solid") && CanCollide;
        Surface = TerrainSurface.Read(source, Detail);
        if (Terrain)
        {
            var samples = Geometry.TerrainSamples(source["heights"]);
            if (samples == null && source["heights"] != null)
                throw new InvalidDataException("O mapa de alturas deve formar um quadrado entre 3 × 3 e 129 × 129.");
            Radius = Math.Clamp(Detail / 10, 1, 12);
            Recipe = source["generator"] == null ? null : TerrainRecipe.FromJson(source["generator"]);
            procedural = Baseline();
            Elevation = samples == null ? (float[])procedural.Clone() : Resample(samples, Detail, Seed);
            original = (float[])Elevation.Clone();
        }
        else if (source["data"] is JsonObject cells)
        {
            foreach (var (key, value) in cells)
            {
                var pair = key.Split(',');
                if (pair.Length != 2 || !int.TryParse(pair[0], out var x) || !int.TryParse(pair[1], out var y)
                    || !Valid(new Point(x, y)) || !Tiles.TryAdd(new Point(x, y), SceneData.Text(value)))
                    throw new InvalidDataException("Coordenada inválida ou repetida no mapa de blocos.");
            }
            if (Tiles.Count > CellLimit) throw new InvalidDataException("O mapa excede 32.768 blocos.");
        }
    }

    Snapshot Capture() => new(version, new(Tiles), (float[])Elevation.Clone(), Height, Cell, Solid, Bottom, Top,
        Seed, Scale, Recipe, procedural, Surface.Copy(Detail));

    void Restore(Snapshot state)
    {
        version = state.Version;
        Tiles = state.Tiles;
        Elevation = state.Elevation;
        Height = state.Height;
        Cell = state.Cell;
        Solid = state.Solid;
        Bottom = state.Bottom;
        Top = state.Top;
        Seed = state.Seed;
        Scale = state.Scale;
        Recipe = state.Recipe;
        procedural = state.Procedural;
        Surface = state.Surface;
        Detail = Surface.Detail;
    }

    void Record(Snapshot before)
    {
        past.Add(before);
        if (past.Count > 24) past.RemoveAt(0);
        future.Clear();
        version = ++serial;
    }

    public void History(bool redo)
    {
        if (InStroke) { Cancel(); return; }
        var from = redo ? future : past;
        var to = redo ? past : future;
        if (from.Count == 0) return;
        to.Add(Capture());
        Restore(from[^1]);
        from.RemoveAt(from.Count - 1);
        Notice = "";
    }

    public void Configure(float cell, bool solid, float height, string bottom, string top)
    {
        if (InStroke) return;
        cell = Math.Clamp(cell, .01f, 100);
        solid &= CanCollide;
        if (Cell == cell && Solid == solid && Height == height && Bottom == bottom && Top == top) return;
        Record(Capture());
        Cell = cell;
        Solid = solid;
        Height = height;
        Bottom = bottom;
        Top = top;
    }

    public void Clear(bool flat = false)
    {
        if (InStroke) return;
        if (Terrain)
        {
            var target = flat ? new float[Elevation.Length] : (float[])procedural.Clone();
            if (Elevation.SequenceEqual(target)) return;
            Record(Capture());
            Elevation = target;
        }
        else if (Tiles.Count > 0)
        {
            Record(Capture());
            Tiles.Clear();
        }
    }

    public bool Valid(Point p) => Terrain
        ? p.X >= 0 && p.Y >= 0 && p.X <= Detail && p.Y <= Detail
        : p.X >= -CoordinateLimit && p.X <= CoordinateLimit && p.Y >= -CoordinateLimit && p.Y <= CoordinateLimit;

    public float At(int x, int y) => Elevation[Math.Clamp(x, 0, Detail) + Math.Clamp(y, 0, Detail) * Side];

    public void Begin(LandscapeTool tool, Point p)
    {
        if (InStroke) Cancel();
        Notice = "";
        if (!Valid(p)) return;
        Tool = tool;
        Start = previous = p;
        if (tool == LandscapeTool.Sample)
        {
            if (Tiles.TryGetValue(p, out var color)) BrushColor = color;
            return;
        }
        if (tool == LandscapeTool.Level)
        {
            Level = At(p.X, p.Y);
            return;
        }
        initial = Capture();
        altered = false;
        if (tool == LandscapeTool.Fill) Flood(p);
        else if (tool is not (LandscapeTool.Line or LandscapeTool.Rectangle)) Dab(p);
    }

    public void Continue(Point p)
    {
        if (!InStroke || !Valid(p) || p == previous || Tool is LandscapeTool.Line or LandscapeTool.Rectangle or LandscapeTool.Fill) return;
        foreach (var step in Segment(previous, p).Skip(1))
        {
            Dab(step);
            if (Notice != "") break;
        }
        previous = p;
    }

    public void End(Point p)
    {
        if (initial == null) return;
        if (Tool is LandscapeTool.Line or LandscapeTool.Rectangle)
        {
            if (!Valid(p)) { Cancel(); return; }
            long count = (Math.Abs(Start.X - p.X) + 1L) * (Math.Abs(Start.Y - p.Y) + 1L);
            if (Tool == LandscapeTool.Rectangle && count > CellLimit)
            {
                Notice = "O retângulo excede 32.768 blocos.";
                Cancel();
                return;
            }
            if (Tool == LandscapeTool.Line)
            {
                foreach (var cell in Segment(Start, p))
                {
                    Dab(cell);
                    if (Notice != "") break;
                }
            }
            else
                for (int y = Math.Min(Start.Y, p.Y); y <= Math.Max(Start.Y, p.Y); y++)
                    for (int x = Math.Min(Start.X, p.X); x <= Math.Max(Start.X, p.X); x++) Paint(new(x, y));
        }
        else Continue(p);
        if (Notice != "") { Cancel(); return; }
        if (altered) Record(initial);
        initial = null;
    }

    public void Cancel()
    {
        if (initial != null) Restore(initial);
        initial = null;
    }

    public static IEnumerable<Point> Segment(Point a, Point b)
    {
        int dx = b.X - a.X, dy = b.Y - a.Y;
        int steps = Math.Max(Math.Abs(dx), Math.Abs(dy));
        for (int i = 0; i < steps; i++)
            yield return new Point(a.X + (int)Math.Round(dx * (double)i / steps), a.Y + (int)Math.Round(dy * (double)i / steps));
        yield return b;
    }

    void Paint(Point p)
    {
        if (Notice != "" || !Valid(p)) return;
        if (Tool == LandscapeTool.Erase) { altered |= Tiles.Remove(p); return; }
        if (Tiles.TryGetValue(p, out var existing))
        {
            if (existing == BrushColor) return;
        }
        else if (Tiles.Count >= CellLimit)
        {
            Notice = "O traço excede 32.768 blocos e foi cancelado.";
            return;
        }
        Tiles[p] = BrushColor;
        altered = true;
    }

    void Flood(Point start)
    {
        var sourceColor = Tiles.GetValueOrDefault(start);
        if (sourceColor == BrushColor) return;
        var area = TileBounds();
        var queue = new Queue<Point>();
        var seen = new HashSet<Point>();
        queue.Enqueue(start);
        while (queue.TryDequeue(out var p))
        {
            if (!seen.Add(p) || Tiles.GetValueOrDefault(p) != sourceColor) continue;
            if (sourceColor == null && !area.Contains(p))
            {
                Notice = "Feche o contorno antes de preencher uma área vazia.";
                return;
            }
            Paint(p);
            if (Notice != "") return;
            queue.Enqueue(new(p.X - 1, p.Y));
            queue.Enqueue(new(p.X + 1, p.Y));
            queue.Enqueue(new(p.X, p.Y - 1));
            queue.Enqueue(new(p.X, p.Y + 1));
        }
    }

    public Rectangle TileBounds() => Tiles.Count == 0 ? Rectangle.Empty :
        Rectangle.FromLTRB(Tiles.Keys.Min(p => p.X), Tiles.Keys.Min(p => p.Y),
            Tiles.Keys.Max(p => p.X) + 1, Tiles.Keys.Max(p => p.Y) + 1);

    void Dab(Point p)
    {
        if (Notice != "") return;
        int radius = Radius;
        var prior = Tool == LandscapeTool.Smooth ? (float[])Elevation.Clone() : null;
        for (int y = p.Y - radius; y <= p.Y + radius; y++)
            for (int x = p.X - radius; x <= p.X + radius; x++)
            {
                var q = new Point(x, y);
                if (!Valid(q)) continue;
                int distance = (x - p.X) * (x - p.X) + (y - p.Y) * (y - p.Y);
                if (distance > radius * radius) continue;
                if (!Terrain) { Paint(q); continue; }
                int i = x + y * Side;
                float old = Elevation[i];
                float t = 1 - MathF.Sqrt(distance) / (radius + .5f);
                float w = t * t * (3 - 2 * t) * Strength;
                if (Tool is LandscapeTool.Layer or LandscapeTool.ClearLayer)
                {
                    altered |= Surface.Brush(i, Tool == LandscapeTool.Layer ? Layer : -1, w);
                    continue;
                }
                if (Tool is LandscapeTool.Hole or LandscapeTool.Seal)
                {
                    if (x < Detail && y < Detail)
                    {
                        int cell = x + y * Detail;
                        altered |= Tool == LandscapeTool.Hole ? Surface.Holes.Add(cell) : Surface.Holes.Remove(cell);
                    }
                    continue;
                }
                float value = Tool switch
                {
                    LandscapeTool.Lower => old - .1f * w,
                    LandscapeTool.Raise => old + .1f * w,
                    LandscapeTool.Flatten => float.Lerp(old, Level, w),
                    LandscapeTool.Restore => float.Lerp(old, procedural[i], w),
                    LandscapeTool.Smooth => float.Lerp(old, Average(prior!, x, y), w),
                    _ => old
                };
                value = Math.Clamp(value, -1e6f, 1e6f);
                if (value == old) continue;
                Elevation[i] = value;
                altered = true;
            }
    }

    float Average(float[] values, int x, int y)
    {
        float sum = 0;
        for (int j = y - 1; j <= y + 1; j++)
            for (int i = x - 1; i <= x + 1; i++)
                sum += values[Math.Clamp(i, 0, Detail) + Math.Clamp(j, 0, Detail) * Side];
        return sum / 9;
    }

    public JsonObject Result()
    {
        var next = source.DeepClone().AsObject();
        if (Terrain)
        {
            next["height"] = Height;
            next["color"] = Top;
            next["seed"] = Seed;
            next["detail"] = Detail;
            if (Recipe != null) next["generator"] = Recipe.ToJson();
            else next.Remove("generator");
            if (Solid) next["solid"] = true;
            else if (CanCollide) next.Remove("solid");
            Surface.Write(next);
            // Uma mudança de cor ou altura preserva o mapa original, mesmo
            // quando a malha foi exibida em uma resolução inferior.
            if (Recipe != null || !Elevation.SequenceEqual(original) || Seed != SceneData.Number(source["seed"], 4) || source["generator"] != null)
            {
                if (Recipe == null && Elevation.SequenceEqual(procedural)) next.Remove("heights");
                else next["heights"] = JsonSerializer.SerializeToNode(Elevation);
            }
        }
        else
        {
            var cells = new JsonObject();
            foreach (var (point, color) in Tiles) cells[FormattableString.Invariant($"{point.X},{point.Y}")] = color;
            next["data"] = cells;
            next["cell"] = Cell;
            next["solid"] = Solid;
        }
        return next;
    }
}
