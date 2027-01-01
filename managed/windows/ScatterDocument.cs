// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text;
using static System.Numerics.Vector3;

namespace Somnium.Windows;

internal sealed record ScatterBrush(int Source, string Target, float Radius = 1.65f, float Gap = .74f,
    int Amount = 5, int Seed = 1471, float ScaleFrom = .78f, float ScaleTo = 1.22f, float TurnFrom = 0,
    float TurnTo = 360, float Height = 0, float Slope = 55, bool Align = true, bool Ground = true,
    bool EraseType = false, bool VisibleOnly = true)
{
    public void Validate(int sources)
    {
        if ((uint)Source >= sources || !float.IsFinite(Radius + Gap + ScaleFrom + ScaleTo + TurnFrom + TurnTo + Height + Slope) ||
            Radius is < .05f or > 1000 || Gap is < .01f or > 1000 || Amount is < 1 or > 64 ||
            ScaleFrom < .01f || ScaleTo > 100 || TurnFrom < -360 || TurnTo > 360 ||
            Math.Abs(Height) > 1000 || Slope is < 0 or > 180)
            throw new InvalidDataException("Confira os valores do pincel.");
        if (ScaleFrom > ScaleTo || TurnFrom > TurnTo)
            throw new InvalidDataException("O valor mínimo precisa ser menor ou igual ao máximo.");
    }
}

internal sealed record ScatterMark(ScatterHit Anchor, int Source, ScatterPose Pose, JsonObject Entity);

internal sealed class ScatterDocument
{
    sealed record State(ScatterMark[] Items, int Serial);
    readonly List<State> undo = [], redo = [];
    readonly JsonObject empty;
    readonly int initialCount;
    readonly List<ScatterMark> marks = [];
    readonly Dictionary<int, ScatterTemplate> templates = [];
    readonly Dictionary<(int X, int Y, int Z), List<Vector3>> cells = [];
    float cellSize;
    int serial;
    State? start;
    ScatterBrush active = null!;
    ScatterHit? previous;
    float next;
    bool erasing;
    RandomStream random;
    ScatterWorld? surfaces;

    public readonly ScatterLibrary Library;
    public readonly JsonObject Preview;
    public readonly string SceneId, GroupId = Id();
    public readonly int Capacity;
    internal ScatterEye? Observer;
    public int Count => marks.Count;
    public IReadOnlyList<ScatterMark> Marks => marks;
    public ScatterWorld World => surfaces ?? throw new InvalidOperationException("A prévia da cena ainda não está disponível.");
    public string Notice { get; private set; } = "";
    public bool Busy => start != null;
    public bool Erasing => Busy && erasing;
    public bool CanUndo => !Busy && undo.Count != 0;
    public bool CanRedo => !Busy && redo.Count != 0;
    public ScatterBrush Default => new(Library.DefaultSource, Library.Targets[Library.DefaultTarget].Id);

    public ScatterDocument(JsonObject project, JsonObject scene, JsonObject catalog, string selected,
        IEnumerable<string>? hidden = null, int mask = 65535)
    {
        SceneId = scene.S("id");
        initialCount = scene.A("entities").Count;
        Capacity = 8192 - initialCount - 1;
        if (Capacity <= 0) throw new InvalidDataException("A cena precisa de espaço para um grupo e ao menos uma cópia.");
        empty = catalog["entity"]!.AsObject();
        Library = new(project, scene, catalog, selected, hidden, mask);
        Preview = scene.DeepClone().AsObject();
    }

    public void Attach(ScatterWorld world)
    {
        if (world.Count == 0) throw new InvalidDataException("Nenhuma das superfícies da cena está disponível para o pincel.");
        surfaces = world;
        templates.Clear();
    }

    public ScatterTemplate Template(int index)
    {
        if (!templates.TryGetValue(index, out var value)) templates[index] = value = Library.Sources[index].Prepare(World);
        return value;
    }

    // Sequência fixa por semente e traço. O histórico também guarda o ordinal,
    // para que desfazer e repetir um gesto gere as mesmas transformações.
    struct RandomStream(int seed, int stroke)
    {
        uint state = unchecked((uint)seed * 747796405u + (uint)stroke * 2891336453u + 12345u);
        public float Unit()
        {
            state = unchecked(state * 1664525u + 1013904223u);
            return (state >> 8) * (1 / 16777216f);
        }
        public float In(float low, float high) => low + (high - low) * Unit();
    }

    static JsonArray V(Vector3 v) => new(v.X, v.Y, v.Z);
    JsonObject Item(string id, string name, Vector3 position)
    {
        // Partir de uma entidade limpa preserva só as propriedades visuais
        // explicitamente adicionadas, inclusive quando a origem é um jogador.
        var item = empty.DeepClone().AsObject();
        item["id"] = id;
        item["name"] = name;
        item["position"] = V(position);
        return item;
    }

    (int, int, int) Cell(Vector3 p) => ((int)MathF.Floor(p.X / cellSize),
        (int)MathF.Floor(p.Y / cellSize), (int)MathF.Floor(p.Z / cellSize));
    void Insert(Vector3 p)
    {
        var k = Cell(p);
        if (!cells.TryGetValue(k, out var bucket)) cells[k] = bucket = [];
        bucket.Add(p);
    }
    void Spacing(float gap)
    {
        if (cellSize == gap) return;
        cellSize = gap;
        cells.Clear();
        foreach (var mark in marks) Insert(mark.Anchor.Point);
    }
    bool Occupied(Vector3 p, float gap)
    {
        Spacing(gap);
        var (x, y, z) = Cell(p);
        for (int i = x - 1; i <= x + 1; ++i)
            for (int j = y - 1; j <= y + 1; ++j)
                for (int k = z - 1; k <= z + 1; ++k)
                    if (cells.TryGetValue((i, j, k), out var bucket))
                        foreach (var other in bucket)
                            if (DistanceSquared(other, p) < gap * gap) return true;
        return false;
    }

    static bool Within(Vector3 p) => float.IsFinite(p.LengthSquared()) &&
        Math.Abs(p.X) <= 1e6f && Math.Abs(p.Y) <= 1e6f && Math.Abs(p.Z) <= 1e6f;

    public string Blocked(ScatterBrush brush, ScatterHit hit)
    {
        if (marks.Count >= Capacity) return "Limite de 8.192 objetos na cena.";
        if (hit.Slope > brush.Slope + .0001f) return "Inclinação acima do limite.";
        if (!Within(hit.Point)) return "Contato fora da área do projeto.";
        if (Covered(brush, hit)) return "Superfície encoberta.";
        return Occupied(hit.Point, brush.Gap) ? "Espaçamento mínimo." : "";
    }

    public bool Covered(ScatterBrush brush, ScatterHit hit) =>
        brush.VisibleOnly && Observer is { } eye && !World.Visible(hit, eye);
    public void DismissNotice() => Notice = "";

    public ScatterPose Ghost(ScatterBrush brush, ScatterHit hit)
    {
        var preview = new RandomStream(brush.Seed, serial);
        return Pose(brush, hit, ref preview);
    }
    ScatterPose Pose(ScatterBrush brush, ScatterHit hit, ref RandomStream stream) =>
        Template(brush.Source).Pose(hit, brush, stream.In(brush.ScaleFrom, brush.ScaleTo), stream.In(brush.TurnFrom, brush.TurnTo));

    bool Place(ScatterHit hit)
    {
        string reason = Blocked(active, hit);
        if (reason != "") { Notice = reason; return false; }
        var pose = Pose(active, hit, ref random);
        if (!Within(pose.Position) || !Within(pose.Scale) || !Within(pose.Rotation))
        {
            Notice = "Transformação fora dos limites da cena.";
            return false;
        }
        var source = Library.Sources[active.Source];
        var entity = Item(Id(), source.Name, pose.Position);
        entity["rotation"] = V(pose.Rotation);
        entity["scale"] = V(pose.Scale);
        if (source.Layer != 0) entity["renderLayer"] = source.Layer;
        entity["mesh"] = source.Mesh.DeepClone();
        marks.Add(new(hit, active.Source, pose, entity));
        Insert(hit.Point);
        Preview.A("entities").Add(entity);
        return true;
    }

    public bool InEraser(ScatterBrush brush, ScatterHit contact, ScatterMark mark) =>
        (brush.Target == "" || mark.Anchor.Surface == brush.Target) &&
        (!brush.EraseType || mark.Source == brush.Source) &&
        DistanceSquared(mark.Anchor.Point, contact.Point) <= brush.Radius * brush.Radius &&
        !Covered(brush, mark.Anchor);

    void Stamp(ScatterHit hit)
    {
        if (active.Target != "" && hit.Surface != active.Target) return;
        Notice = "";
        if (Covered(active, hit)) { Notice = "Superfície encoberta."; return; }
        if (erasing)
        {
            marks.RemoveAll(mark => InEraser(active, hit, mark));
            return;
        }
        int before = Count;
        Place(hit);
        hit.Basis(out var u, out var v);
        int tries = active.Amount == 1 ? 0 : active.Amount * 5;
        for (int i = 0; i < tries && Count - before < active.Amount && Count < Capacity; ++i)
        {
            float angle = random.Unit() * MathF.Tau;
            float radius = active.Radius * MathF.Sqrt(random.Unit());
            var offset = radius * (u * MathF.Cos(angle) + v * MathF.Sin(angle));
            var sample = World.Project(hit.Surface, hit.Point + offset, hit.Normal, active.Radius);
            if (sample is { } candidate && DistanceSquared(candidate.Point, hit.Point) <= active.Radius * active.Radius)
                Place(candidate);
        }
        if (Count != before) Notice = "";
    }

    float Step => erasing ? active.Radius * .4f :
        active.Amount == 1 ? active.Gap * 1.001f : Math.Max(active.Gap * .8f, active.Radius * .43f);

    public void Begin(ScatterBrush brush, bool erase, ScatterHit? hit)
    {
        if (Busy) throw new InvalidOperationException("Finalize o traço anterior.");
        brush.Validate(Library.Sources.Length);
        if (!erase) _ = Template(brush.Source);
        active = brush;
        erasing = erase;
        random = new(brush.Seed, serial);
        start = Snapshot();
        previous = null;
        Notice = "";
        Trace(hit);
    }

    public void Trace(ScatterHit? hit)
    {
        if (!Busy) return;
        if (hit is not { } to || !Within(to.Point)) { previous = null; return; }
        int before = Count;
        if (previous is not { } from || from.Surface != to.Surface || Dot(from.Normal, to.Normal) < .15f)
        {
            Stamp(to);
            next = Step;
        }
        else
        {
            // Amostragem em unidades da cena, não em eventos de mouse.
            float length = Distance(from.Point, to.Point);
            // Grandes saltos de cursor devem cobrir o trecho inteiro sem
            // produzir um número ilimitado de amostras em um evento.
            float stride = Math.Max(Step, (length - next) / 255);
            int count = 0;
            while (next <= length && length > 0 && count++ < 256)
            {
                float t = next / length;
                var point = Lerp(from.Point, to.Point, t);
                var axis = Normalize(Lerp(from.Normal, to.Normal, t));
                if (World.Project(to.Surface, point, axis, Math.Max(active.Radius, Step)) is { } h) Stamp(h);
                next += stride;
                if (!erasing && Count == Capacity) { next = length + Step; break; }
            }
            next = next <= length || stride > Step ? Step : next - length;
        }
        if (erasing && before != Count) Rebuild();
        previous = to;
    }

    public void End(bool cancel = false)
    {
        if (start == null) return;
        var before = start;
        start = null;
        previous = null;
        if (cancel) Restore(before);
        else if (before.Items.Length != marks.Count)
        {
            Save(undo, before);
            redo.Clear();
            if (!erasing) ++serial;
        }
    }

    State Snapshot() => new(marks.ToArray(), serial);
    static void Save(List<State> history, State state)
    {
        history.Add(state);
        while (history.Count > 80 || history.Sum(s => s.Items.Length) > 65536) history.RemoveAt(0);
    }

    void Rebuild()
    {
        var list = Preview.A("entities");
        while (list.Count > initialCount) list.RemoveAt(list.Count - 1);
        foreach (var item in marks) list.Add(item.Entity);
        cellSize = 0;
        cells.Clear();
    }
    void Restore(State state)
    {
        marks.Clear();
        marks.AddRange(state.Items);
        serial = state.Serial;
        Notice = "";
        Rebuild();
    }
    public void History(bool forward)
    {
        if (Busy) { End(true); return; }
        var source = forward ? redo : undo;
        if (source.Count == 0) return;
        Save(forward ? undo : redo, Snapshot());
        Restore(source[^1]);
        source.RemoveAt(source.Count - 1);
    }
    public void Clear()
    {
        if (Busy || Count == 0) return;
        Save(undo, Snapshot());
        redo.Clear();
        Restore(new([], 0));
    }

    public AssetChange Build(JsonObject project, string name)
    {
        if (Busy || Count == 0) throw new InvalidDataException("Pinte ao menos uma cópia antes de aplicar.");
        name = name.Trim();
        if (name.Length is 0 or > 256 || name.Any(char.IsControl))
            throw new InvalidDataException("Dê ao grupo um nome entre 1 e 256 caracteres.");
        var draft = project.DeepClone().AsObject();
        var level = draft.Item("scenes", SceneId) ?? throw new InvalidDataException("Cena não encontrada.");
        var entities = level.A("entities");
        if (entities.Count + Count + 1 > 8192) throw new InvalidDataException("A cena admite até 8.192 objetos.");
        var box = ScatterBounds.Empty;
        foreach (var mark in marks) box = box.Include(mark.Pose.Position);
        var center = box.Center;
        if (marks.Any(m => !Within(m.Pose.Position - center))) center = Zero;
        entities.Add(Item(GroupId, name, center));
        int index = 0;
        foreach (var mark in marks)
        {
            var item = mark.Entity.DeepClone().AsObject();
            item["parent"] = GroupId;
            item["position"] = V(mark.Pose.Position - center);
            string original = item.S("name");
            string suffix = " " + (++index).ToString("D3");
            item["name"] = original[..Math.Min(original.Length, 256 - suffix.Length)] + suffix;
            entities.Add(item);
        }
        if (Encoding.UTF8.GetByteCount(draft.ToJsonString()) > 96L * 1024 * 1024)
            throw new InvalidDataException("A pintura excederia os 96 MiB do projeto. Reduza o número de objetos.");
        return new(draft, "models", "", $"Pincel de objetos   ·   {Count} cópia(s) em {name}");
    }
}
