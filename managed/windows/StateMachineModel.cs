// SPDX-License-Identifier: MIT
using System.Text.Json.Serialization;

namespace Somnium.Windows;

// Os registros têm a mesma forma que engine/state-machine-schema.ts. Um nó
// sempre possui seu próprio clipe, inclusive quando veio de outra entidade.
internal sealed record MachineState(string Id, string Name, double X, double Y, JsonObject Clip)
{
    [JsonIgnore] public double Cycle => Clip.N("duration", 1) * (Clip.B("pingpong") ? 2 : 1);
    [JsonIgnore] public PointF Point => new((float)X, (float)Y);
}
internal sealed record MachineCondition(string Source, string Variable, string Op, double Value)
{
    public static readonly string[] Sources = ["speed", "vx", "vy", "vz", "grounded", "time", "cycles", "score", "health", "variable"];
    public static readonly string[] Names = ["Velocidade", "Velocidade X", "Velocidade Y", "Velocidade Z", "No chão", "Tempo no estado", "Ciclos", "Pontos", "Vida", "Variável"];
    public static readonly string[] Operators = ["gt", "gte", "lt", "lte", "eq", "neq"];
    public static readonly string[] Symbols = [">", "≥", "<", "≤", "=", "≠"];
    public static string Label(string source) => Names[Array.IndexOf(Sources, source)];
    public string Description() => $"{(Source == "variable" ? Variable : Label(Source))} {Symbols[Array.IndexOf(Operators, Op)]} {Value:0.###}";
}
internal sealed record MachineTransition(string Id, string From, string To, double Exit, double Blend,
    MachineCondition[] Conditions);
internal sealed record MachineGraph(int Version, bool Enabled, string Initial, MachineState[] States, MachineTransition[] Transitions,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? SuspendedByDirector = null)
{
    static readonly JsonSerializerOptions Settings = new(JsonSerializerDefaults.Web);
    public static MachineGraph Read(JsonObject actor) =>
        actor["stateMachine"]?.Deserialize<MachineGraph>(Settings) ?? new(1, true, "", [], []);
    public JsonObject Write() => JsonSerializer.SerializeToNode(this, Settings)!.AsObject();
    public MachineState? State(string id) => States.FirstOrDefault(s => s.Id == id);
    public MachineTransition? Transition(string id) => Transitions.FirstOrDefault(t => t.Id == id);
    public string Title(string id) => id == "*" ? "Qualquer estado" : State(id)?.Name ?? "";
    public string Route(MachineTransition edge) => Title(edge.From) + "   →   " + Title(edge.To);
    public IEnumerable<string> Variables() => Transitions.SelectMany(t => t.Conditions)
        .Where(c => c.Source == "variable").Select(c => c.Variable).Distinct(StringComparer.Ordinal);
    public void Validate()
    {
        static bool Scalar(double value) => double.IsFinite(value) && Math.Abs(value) <= 1e6;
        if (Version != 1) throw new InvalidDataException("Versão de controlador não reconhecida.");
        if (States.Length > 64 || Transitions.Length > 256)
            throw new InvalidDataException("Um controlador admite até 64 estados e 256 transições.");
        if (States.Length == 0)
        {
            if (Initial != "" || Transitions.Length != 0)
                throw new InvalidDataException("Um controlador vazio não pode ter transições.");
            return;
        }
        var ids = States.Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
        if (!ids.Contains(Initial) || ids.Count != States.Length || ids.Contains("*") || ids.Contains(""))
            throw new InvalidDataException("Estado inicial ausente ou identificador repetido.");
        foreach (var state in States)
        {
            if (state.Name.Trim().Length is 0 or > 256 || !Scalar(state.X) || !Scalar(state.Y))
                throw new InvalidDataException("Confira o nome e as coordenadas do estado.");
            if (state.Clip.N("duration") is < .01 or > 3600 || state.Clip.A("keys").Count > 10000)
                throw new InvalidDataException("O clipe de um estado excede a duração ou a quantidade de chaves permitida.");
        }
        HashSet<string> edges = [];
        foreach (var edge in Transitions)
        {
            if (!edges.Add(edge.Id)) throw new InvalidDataException("Identificador de transição repetido.");
            if (edge.From != "*" && !ids.Contains(edge.From) || !ids.Contains(edge.To) || edge.From == edge.To)
                throw new InvalidDataException("Escolha um destino diferente da origem.");
            if (!Scalar(edge.Exit) || !Scalar(edge.Blend) || edge.Exit is < 0 or > 3600 || edge.Blend is < 0 or > 60)
                throw new InvalidDataException("Use de 0 a 3.600 s de espera e de 0 a 60 s de mistura.");
            if (edge.Conditions.Length > 8) throw new InvalidDataException("Uma transição admite até oito condições.");
            foreach (var signal in edge.Conditions)
            {
                if (!MachineCondition.Sources.Contains(signal.Source) || !MachineCondition.Operators.Contains(signal.Op) ||
                    !Scalar(signal.Value)) throw new InvalidDataException("Condição não reconhecida.");
                if (signal.Variable.Length > 256 || signal.Source == "variable" && signal.Variable.Trim().Length == 0)
                    throw new InvalidDataException("Informe o nome da variável da partida.");
            }
        }
    }
}

internal sealed class StateMachineModel
{
    public const string Any = "*", Entry = "$entry";
    readonly record struct Snapshot(MachineGraph Graph, string Node, string Route);
    readonly List<Snapshot> undo = [], redo = [];
    readonly MachineGraph initial;
    readonly bool hadGraph;
    string editToken = "";
    public JsonObject Scene { get; }
    public JsonObject Actor { get; }
    public bool Directed { get; }
    public MachineGraph Graph { get; private set; }
    public string Node { get; private set; } = "";
    public string Route { get; private set; } = "";
    public MachineState? State => Graph.State(Node);
    public MachineTransition? Edge => Graph.Transition(Route);
    public bool Modified => !ReferenceEquals(initial, Graph) && (hadGraph || Graph.States.Length != 0);
    public bool CanUndo => undo.Count != 0;
    public bool CanRedo => redo.Count != 0;
    public StateMachineModel(JsonObject scene, JsonObject actor)
    {
        Scene = scene;
        Actor = actor;
        hadGraph = actor["stateMachine"] != null;
        var graph = MachineGraph.Read(actor);
        graph.Validate();
        var id = actor.S("id");
        var director = DirectorSequence.Read(scene);
        Directed = director.Tracks.Any(t => t.Enabled && t.Target == id && t.Blocks.Any(b => b.Clip.A("keys").Count != 0)) ||
            director.Camera is { Enabled: true } output && output.Target == id && output.Shots.Length > 0;
        if (graph.SuspendedByDirector == true)
            graph = graph with { Enabled = Directed, SuspendedByDirector = null };
        initial = Graph = graph;
        Node = graph.Initial;
    }
    public JsonObject? Document()
    {
        if (Graph.States.Length == 0) return null;
        var graph = Graph;
        if (graph.Enabled && Directed) graph = graph with { Enabled = false, SuspendedByDirector = true };
        return graph.Write();
    }
    public void Select(string node, string edge = "")
    {
        if (edge != "" && Graph.Transition(edge) == null) return;
        if (node != "" && node != Any && Graph.State(node) == null) return;
        Node = node;
        Route = edge;
        EndEdit();
    }
    public void EndEdit() => editToken = "";
    Snapshot Take() => new(Graph, Node, Route);
    void Commit(MachineGraph graph, string node, string edge = "", string token = "")
    {
        graph.Validate();
        if (token == "" || token != editToken)
        {
            undo.Add(Take());
            if (undo.Count > 80) undo.RemoveAt(0);
        }
        redo.Clear();
        Graph = graph;
        Select(node, edge);
        editToken = token;
    }
    public void History(bool forward)
    {
        var from = forward ? redo : undo;
        if (from.Count == 0) return;
        (forward ? undo : redo).Add(Take());
        var old = from[^1];
        from.RemoveAt(from.Count - 1);
        Graph = old.Graph;
        Select(old.Node, old.Route);
    }
    public void Enable(bool value)
    {
        if (Graph.Enabled != value) Commit(Graph with { Enabled = value }, Node, Route);
    }
    public IEnumerable<(string Name, JsonObject Clip)> Sources()
    {
        if (Actor["animator"] is JsonObject own) yield return ("Objeto   /   " + Actor.S("name"), own);
        foreach (var state in Graph.States.Where(s => s.Id != Node)) yield return ("Estado   /   " + state.Name, state.Clip);
        foreach (var obj in Scene.Objects("entities"))
            if (obj != Actor && obj["animator"] is JsonObject clip) yield return ("Cena   /   " + obj.S("name"), clip);
        foreach (var track in Scene["director"].Objects("tracks"))
            foreach (var block in track.Objects("blocks"))
                if (block["clip"] is JsonObject clip)
                    yield return ("Direção   /   " + track.S("label") + "   /   " + block.S("name"), clip);
    }
    string UniqueName(string name)
    {
        var title = name.Trim();
        if (title.Length == 0) title = "Estado";
        if (title.Length > 249) title = title[..249];
        string label = title;
        int suffix = 1;
        while (Graph.States.Any(s => string.Equals(s.Name, label, StringComparison.OrdinalIgnoreCase))) label = $"{title} {++suffix}";
        return label;
    }
    public PointF NextPosition()
    {
        for (int i = 0; i <= 64; ++i)
        {
            var p = new PointF(i % 3 * 238, i / 3 * 116);
            if (!Graph.States.Any(n => Math.Abs(n.X - p.X) < 190 && Math.Abs(n.Y - p.Y) < 75)) return p;
        }
        return new PointF(0, Graph.States.Length * 110);
    }
    public void Add(string name, JsonObject? clip = null, PointF? at = null)
    {
        var point = at ?? NextPosition();
        var state = new MachineState(Id(), UniqueName(name), point.X, point.Y, clip?.DeepClone().AsObject() ??
            new AnimationClip(Actor, null).Document());
        Commit(Graph with
        {
            States = [.. Graph.States, state],
            Initial = Graph.Initial == "" ? state.Id : Graph.Initial
        }, state.Id);
    }
    public void Duplicate()
    {
        if (Edge is { } edge)
        {
            var clone = edge with { Id = Id(), Conditions = [.. edge.Conditions] };
            Commit(Graph with { Transitions = [.. Graph.Transitions, clone] }, clone.From, clone.Id);
        }
        else if (State is { } state) Add(state.Name, state.Clip);
    }
    public void Starter()
    {
        if (Graph.States.Length != 0) throw new InvalidDataException("O exemplo exige um controlador vazio.");
        var still = new AnimationClip(Actor, null);
        var moving = new AnimationClip(Actor, null);
        still.Resize(1, false);
        moving.Resize(.6, false);
        double y = AnimationClip.Read(Actor, 7);
        still.Put(new(7, 0, y, 0));
        moving.Put(new(7, 0, y, 1));
        moving.Put(new(7, .3, y * 1.18, 1));
        moving.Put(new(7, .6, y, 1));
        var first = new MachineState(Id(), "Parado", 0, 0, still.Document());
        var second = new MachineState(Id(), "Movimento", 242, 0, moving.Document());
        var start = new MachineTransition(Id(), first.Id, second.Id, 0, .15, [new("speed", "", "gt", .1)]);
        var stop = new MachineTransition(Id(), second.Id, first.Id, 0, .15, [new("speed", "", "lt", .05)]);
        Commit(new MachineGraph(1, true, first.Id, [first, second], [start, stop]), first.Id, start.Id);
    }
    public void SetInitial(string id)
    {
        if (Graph.State(id) != null && Graph.Initial != id) Commit(Graph with { Initial = id }, id);
    }
    public void Update(MachineState state, string token = "")
    {
        if (Graph.State(state.Id) == null) return;
        state = state with { Name = state.Name.Trim() };
        if (Graph.States.Any(s => s.Id != state.Id && string.Equals(s.Name, state.Name, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Escolha um nome diferente para cada estado.");
        Commit(Graph with { States = Graph.States.Select(s => s.Id == state.Id ? state : s).ToArray() }, state.Id, token: token);
    }
    public void ReplaceClip(JsonObject clip)
    {
        if (State != null) Update(State with { Clip = clip.DeepClone().AsObject() });
    }
    public void SetClipFlag(string key, bool value)
    {
        if (State == null || key is not ("loop" or "pingpong")) return;
        var clip = State.Clip.DeepClone().AsObject();
        clip[key] = value;
        Update(State with { Clip = clip });
    }
    public void Link(string from, string to, bool afterCycle = false)
    {
        if (from == Entry) { SetInitial(to); return; }
        double exit = afterCycle ? Graph.State(from)?.Cycle ?? 0 : 0;
        var edge = new MachineTransition(Id(), from, to, exit, .15, []);
        Commit(Graph with { Transitions = [.. Graph.Transitions, edge] }, from, edge.Id);
    }
    public void Update(MachineTransition edge, string token = "")
    {
        if (Graph.Transition(edge.Id) == null) return;
        var edges = Graph.Transitions.Select(t => t.Id == edge.Id ? edge : t).ToArray();
        Commit(Graph with { Transitions = edges }, edge.From, edge.Id, token);
    }
    public void Priority(int step)
    {
        if (Edge is not { } edge) return;
        var edges = Graph.Transitions.ToArray();
        int index = Array.IndexOf(edges, edge);
        if (index + step < 0 || index + step >= edges.Length) return;
        (edges[index], edges[index + step]) = (edges[index + step], edges[index]);
        Commit(Graph with { Transitions = edges }, edge.From, edge.Id);
    }
    public void AddCondition()
    {
        if (Edge is { } edge) Update(edge with { Conditions = [.. edge.Conditions, new MachineCondition("speed", "", "gt", .1)] });
    }
    public void Condition(int index, MachineCondition condition, string token = "")
    {
        if (Edge is not { } edge || index < 0 || index >= edge.Conditions.Length) return;
        var list = edge.Conditions.ToArray();
        list[index] = condition with { Variable = condition.Variable.Trim() };
        Update(edge with { Conditions = list }, token);
    }
    public void RemoveCondition(int index)
    {
        if (Edge is { } edge) Update(edge with { Conditions = edge.Conditions.Where((_, i) => i != index).ToArray() });
    }
    public void Remove()
    {
        if (Edge is { } edge)
            Commit(Graph with { Transitions = Graph.Transitions.Where(e => e.Id != edge.Id).ToArray() }, edge.From);
        else if (State is { } state)
        {
            var rest = Graph.States.Where(s => s.Id != state.Id).ToArray();
            string entry = Graph.Initial != state.Id ? Graph.Initial : rest.FirstOrDefault()?.Id ?? "";
            Commit(Graph with
            {
                States = rest,
                Initial = entry,
                Transitions = Graph.Transitions.Where(e => e.From != state.Id && e.To != state.Id).ToArray()
            }, entry);
        }
    }
    public void Clear()
    {
        if (Graph.States.Length != 0) Commit(new MachineGraph(1, true, "", [], []), "");
    }
    public void Arrange()
    {
        if (Graph.States.Length == 0) return;
        var columns = new Dictionary<string, int> { [Graph.Initial] = 0 };
        Queue<string> pending = new();
        pending.Enqueue(Graph.Initial);
        while (pending.TryDequeue(out var current))
            foreach (var edge in Graph.Transitions.Where(t => t.From == current))
                if (columns.TryAdd(edge.To, columns[current] + 1)) pending.Enqueue(edge.To);
        var counts = new Dictionary<int, int>();
        var states = Graph.States.Select(s =>
        {
            int column = columns.GetValueOrDefault(s.Id);
            int row = counts.GetValueOrDefault(column);
            counts[column] = row + 1;
            return s with { X = column * 242, Y = row * 118 };
        }).ToArray();
        Commit(Graph with { States = states }, Node, Route);
    }
}
