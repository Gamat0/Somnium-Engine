// SPDX-License-Identifier: MIT
using System.Text.RegularExpressions;

namespace Somnium.Windows;

internal sealed record LogicOperand(string Source, double Value = 0, string Variable = "")
{
    public static readonly Dictionary<string, string> Sources = new()
    {
        ["constant"] = "Número",
        ["variable"] = "Variável",
        ["score"] = "Pontos",
        ["health"] = "Vida",
        ["time"] = "Tempo da cena",
        ["x"] = "Posição X",
        ["y"] = "Posição Y",
        ["z"] = "Posição Z",
        ["speed"] = "Velocidade",
        ["vx"] = "Velocidade X",
        ["vy"] = "Velocidade Y",
        ["vz"] = "Velocidade Z",
        ["grounded"] = "No chão"
    };
    public static LogicOperand Read(JsonNode? n) => new(n.S("source", "constant"), n.N("value"), n.S("variable"));
    public JsonObject Write() => new() { ["source"] = Source, ["value"] = Value, ["variable"] = Variable };
    public string Label => Source switch
    {
        "constant" => Value.ToString("0.###"),
        "variable" => Variable,
        _ => Sources.GetValueOrDefault(Source, Source)
    };
    public static bool ValidName(string key) => key is not ("time" or "score" or "health") &&
        Regex.IsMatch(key, @"^[A-Za-z0-9_.-]{1,80}$");
    public bool Valid => Sources.ContainsKey(Source) && double.IsFinite(Value) && Math.Abs(Value) <= 1e6 &&
        Variable.Length <= 80 && (Source != "variable" || ValidName(Variable));
}

internal sealed record LogicBlock(string Id, string Kind, double X, double Y, string Next = "")
{
    public static readonly Dictionary<string, string> Types = new()
    {
        ["event"] = "Evento",
        ["action"] = "Ação",
        ["branch"] = "Se",
        ["variable"] = "Variável",
        ["wait"] = "Espera"
    };
    public static readonly Dictionary<string, string> Comparisons = new()
    {
        ["gt"] = ">",
        ["gte"] = "≥",
        ["lt"] = "<",
        ["lte"] = "≤",
        ["eq"] = "=",
        ["neq"] = "≠"
    };
    public static readonly Dictionary<string, string> Operations = new()
    {
        ["set"] = "Definir",
        ["add"] = "Somar",
        ["subtract"] = "Subtrair",
        ["multiply"] = "Multiplicar",
        ["divide"] = "Dividir",
        ["min"] = "Menor valor",
        ["max"] = "Maior valor"
    };
    public RuleEntry Rule { get; init; } = new("click", "", "message", "", "Olá, mundo!", false);
    public bool Detached { get; init; }
    public string Otherwise { get; init; } = "";
    public LogicOperand Left { get; init; } = new("score");
    public LogicOperand Right { get; init; } = new("constant", 1);
    public string Op { get; init; } = "gte";
    public string Name { get; init; } = "chaves";
    public string Operation { get; init; } = "add";
    public double Seconds { get; init; } = .5;
    public PointF Point => new((float)X, (float)Y);
    public bool Decision => Kind == "branch";
    public bool Terminal => Kind == "action" && (Rule.Action is "win" or "lose" or "scene" or "restart" ||
        Rule.Action is "disable" or "destroy" && Rule.Target == "" && !Detached);
    public string Title => Kind switch
    {
        "event" => RuleCatalog.Events.GetValueOrDefault(Rule.When, Rule.When),
        "action" => RuleCatalog.Actions.GetValueOrDefault(Rule.Action, Rule.Action),
        "branch" => "Se",
        "variable" => Operations.GetValueOrDefault(Operation, Operation),
        "wait" => "Aguardar",
        _ => Kind
    };
    public string Summary(JsonObject project, JsonObject scene)
    {
        if (Kind == "event")
        {
            string summary = Rule.When switch
            {
                "timer" => Rule.Test + " s",
                "key" or "score" or "enter" or "exit" when Rule.Test != "" => Rule.Test,
                _ => ""
            };
            string repeat = Rule.Once || Rule.When == "start" ? "Uma vez" : "Sempre";
            return summary == "" ? repeat : summary + "   ·   " + repeat;
        }
        if (Kind == "branch") return $"{Left.Label} {Comparisons.GetValueOrDefault(Op, Op)} {Right.Label}";
        if (Kind == "wait") return $"{Seconds:0.###} s";
        if (Kind == "variable")
        {
            var op = Operation switch { "set" => "=", "add" => "+=", "subtract" => "−=", "multiply" => "×=", "divide" => "÷=", "min" => "min", _ => "max" };
            return $"{Name} {op} {Right.Label}";
        }
        if (Detached) return "Destino ausente";
        string target = Rule.TargetKind switch
        {
            "scene" => project.Item("scenes", Rule.Target).S("name", "Escolha a cena"),
            "prefab" => project.Item("prefabs", Rule.Target).S("name", "Escolha o prefab"),
            "object" when Rule.Target == "" => "Este objeto",
            "object" when Rule.Target == "$player" => "Jogador",
            "object" => scene.Item("entities", Rule.Target).S("name", "Destino ausente"),
            _ => ""
        };
        return target == "" ? Rule.Value : Rule.Value == "" ? target : target + "   ·   " + Rule.Value;
    }
    public IEnumerable<string> Links()
    {
        if (Next != "") yield return Next;
        if (Decision && Otherwise != "" && Otherwise != Next) yield return Otherwise;
    }
    public static LogicBlock Read(JsonObject n)
    {
        var b = new LogicBlock(n.S("id"), n.S("kind"), n.N("x"), n.N("y"), n.S("next"));
        return b.Kind switch
        {
            "event" => b with { Rule = new(n.S("when"), n.S("test"), "message", "", "", n.B("once")) },
            "action" => b with { Rule = new("start", "", n.S("action"), n.S("target"), n.S("value"), false), Detached = n.B("detached") },
            "branch" => b with { Left = LogicOperand.Read(n["left"]), Right = LogicOperand.Read(n["right"]), Op = n.S("op"), Otherwise = n.S("otherwise") },
            "variable" => b with { Name = n.S("name"), Operation = n.S("operation"), Right = LogicOperand.Read(n["right"]) },
            "wait" => b with { Seconds = n.N("seconds") },
            _ => throw new InvalidDataException("Tipo de bloco desconhecido.")
        };
    }
    public JsonObject Write()
    {
        JsonObject n = new() { ["id"] = Id, ["x"] = X, ["y"] = Y, ["kind"] = Kind, ["next"] = Next };
        switch (Kind)
        {
            case "event":
                n["when"] = Rule.When; n["test"] = Rule.Test; n["once"] = Rule.Once; break;
            case "action":
                n["action"] = Rule.Action; n["target"] = Rule.Target; n["value"] = Rule.Value;
                if (Detached) n["detached"] = true;
                break;
            case "branch":
                n["left"] = Left.Write(); n["op"] = Op; n["right"] = Right.Write(); n["otherwise"] = Otherwise; break;
            case "variable":
                n["name"] = Name; n["operation"] = Operation; n["right"] = Right.Write(); break;
            case "wait":
                n["seconds"] = Seconds; break;
        }
        return n;
    }
    public string? Problem(JsonObject project, JsonObject scene)
    {
        if (Kind is "event" or "action")
        {
            if (Rule.Error(project, scene) is { } issue) return issue;
            if (Kind == "action" && Rule.Action == "set" && !Rule.Value.StartsWith('@') &&
                !LogicOperand.ValidName(Rule.Value.Split('=')[0].Trim())) return "Use um nome válido de até 80 caracteres para a variável.";
            if (Detached && (Rule.Target != "" || Rule.TargetKind != "object")) return "Verifique o destino do bloco.";
        }
        if (Kind == "wait" && (Seconds is < .01 or > 3600 || !double.IsFinite(Seconds))) return "Espere de 0,01 a 3.600 segundos.";
        if (Kind == "branch" && (!Left.Valid || !Right.Valid || !Comparisons.ContainsKey(Op)))
            return "Confira os dois valores e o operador da comparação.";
        if (Kind == "variable")
        {
            if (!LogicOperand.ValidName(Name)) return "Use de 1 a 80 letras sem acentos, números, pontos, traços ou sublinhados. Evite score, health e time.";
            if (!Right.Valid || !Operations.ContainsKey(Operation)) return "Escolha uma operação e um valor de origem válidos.";
            if (Operation == "divide" && Right.Source == "constant" && Right.Value == 0) return "Não é possível dividir por zero.";
        }
        return null;
    }
}

internal sealed record LogicGraph(bool Enabled, LogicBlock[] Nodes)
{
    public LogicBlock? Find(string id) => Nodes.FirstOrDefault(n => n.Id == id);
    public JsonObject Write() => new()
    {
        ["version"] = 1,
        ["enabled"] = Enabled,
        ["nodes"] = new JsonArray(Nodes.Select(n => (JsonNode)n.Write()).ToArray())
    };
    public static LogicGraph Read(JsonObject actor)
    {
        if (actor["logic"] is not JsonObject graph) return new(true, []);
        if (graph.N("version") != 1) throw new InvalidDataException("Versão de programação visual não reconhecida.");
        return new(graph.B("enabled"), graph.Objects("nodes").Select(LogicBlock.Read).ToArray());
    }
    public Dictionary<string, int> Levels()
    {
        if (Nodes.Length > 128 || Nodes.Count(n => n.Kind == "event") > 24)
            throw new InvalidDataException("Cada objeto admite até 128 blocos e 24 eventos.");
        Dictionary<string, int> depth = [], degree = [];
        Dictionary<string, LogicBlock> lookup = [];
        foreach (var n in Nodes)
        {
            if (!lookup.TryAdd(n.Id, n) || !Regex.IsMatch(n.Id, @"^[0-9a-zA-Z_-]{1,80}$"))
                throw new InvalidDataException("Bloco sem identificador único.");
            if (!LogicBlock.Types.ContainsKey(n.Kind) || !double.IsFinite(n.X) || !double.IsFinite(n.Y) || Math.Abs(n.X) > 1e6 || Math.Abs(n.Y) > 1e6)
                throw new InvalidDataException("Tipo ou posição de bloco inválidos.");
            degree[n.Id] = depth[n.Id] = 0;
        }
        foreach (var n in Nodes)
            foreach (var id in n.Links())
            {
                if (!lookup.TryGetValue(id, out var child) || child.Kind == "event")
                    throw new InvalidDataException("Uma saída deve apontar para outro bloco de execução.");
                degree[id]++;
            }
        Queue<LogicBlock> ready = new(Nodes.Where(n => degree[n.Id] == 0).OrderBy(n => n.Kind != "event"));
        int processed = 0;
        while (ready.TryDequeue(out var node))
        {
            processed++;
            foreach (var id in node.Links())
            {
                depth[id] = Math.Max(depth[id], depth[node.Id] + 1);
                if (--degree[id] == 0) ready.Enqueue(lookup[id]);
            }
        }
        if (processed != Nodes.Length) throw new InvalidDataException("A conexão criaria um ciclo. Use um evento de intervalo para repetir o fluxo.");
        return depth;
    }
}

internal sealed record LogicIssue(string Id, string Message, bool Error);

internal sealed class LogicModel
{
    readonly record struct Snapshot(LogicGraph Graph, string Selected);
    readonly List<Snapshot> undo = [], redo = [];
    readonly LogicGraph original;
    string editToken = "";
    public JsonObject Project { get; }
    public JsonObject Scene { get; }
    public JsonObject Actor { get; }
    public LogicGraph Graph { get; private set; }
    public string Selected { get; private set; } = "";
    public LogicBlock? Current => Graph.Find(Selected);
    public bool Modified => !ReferenceEquals(original, Graph) && (original.Nodes.Length > 0 || Graph.Nodes.Length > 0);
    public bool CanUndo => undo.Count != 0;
    public bool CanRedo => redo.Count != 0;
    public IReadOnlyList<LogicIssue> Issues { get; private set; } = [];
    public bool Valid => !Issues.Any(i => i.Error);
    public LogicModel(JsonObject project, JsonObject scene, JsonObject actor)
    {
        Project = project; Scene = scene; Actor = actor;
        original = Graph = LogicGraph.Read(actor);
        Graph.Levels();
        Selected = Graph.Nodes.FirstOrDefault()?.Id ?? "";
        Inspect();
    }
    public string Describe(LogicBlock node) => node.Title + "   ·   " + node.Summary(Project, Scene);
    public JsonObject? Document()
    {
        if (Issues.FirstOrDefault(i => i.Error) is { } issue) throw new InvalidDataException(issue.Message);
        return Graph.Nodes.Length == 0 ? null : Graph.Write();
    }
    void Inspect()
    {
        List<LogicIssue> notes = [];
        if (Graph.Nodes.Length == 0) { Issues = notes; return; }
        var events = Graph.Nodes.Where(n => n.Kind == "event").ToArray();
        if (Graph.Enabled && events.Length == 0) notes.Add(new("", "Adicione um evento para iniciar o fluxo ou desative o grafo.", true));
        HashSet<string> visited = [];
        var blocks = Graph.Nodes.ToDictionary(n => n.Id);
        Queue<LogicBlock> pending = new(events);
        while (pending.TryDequeue(out var node))
        {
            if (!visited.Add(node.Id)) continue;
            if (!node.Terminal) foreach (string id in node.Links()) pending.Enqueue(blocks[id]);
        }
        foreach (var n in Graph.Nodes)
        {
            if (n.Problem(Project, Scene) is { } error) notes.Add(new(n.Id, error, true));
            else if (n.Detached) notes.Add(new(n.Id, "Ação sem vínculo. Escolha um destino. O jogo ignora este bloco enquanto estiver desligado.", false));
            else if (!visited.Contains(n.Id)) notes.Add(new(n.Id, "Este bloco não recebe fluxo de nenhum evento.", false));
            else if (n.Terminal && n.Next != "") notes.Add(new(n.Id, "A execução termina nesta ação. A saída seguinte não será percorrida.", false));
            else if ((n.Kind is "event" or "wait") && n.Next == "") notes.Add(new(n.Id, "Falta conectar a saída a outro bloco.", false));
            else if (n.Decision && n.Next == "" && n.Otherwise == "") notes.Add(new(n.Id, "A comparação ainda não tem saídas conectadas.", false));
            else if (n.Kind is "event" or "action" && n.Rule.Advice(Scene, Actor) is { } tip)
                notes.Add(new(n.Id, tip, false));
        }
        Issues = notes.OrderByDescending(n => n.Error).ToArray();
    }
    public IEnumerable<string> VariableNames()
    {
        foreach (var n in Graph.Nodes)
        {
            if (n.Kind == "variable") yield return n.Name;
            if (n.Left.Source == "variable") yield return n.Left.Variable;
            if (n.Right.Source == "variable") yield return n.Right.Variable;
            if (n.Kind == "action" && n.Rule.Action == "set") yield return n.Rule.Value.Split('=')[0].Trim();
            if (n.Kind == "action")
                foreach (Match match in Regex.Matches(n.Rule.Value, @"\{([A-Za-z0-9_.-]{1,80})\}"))
                    if (LogicOperand.ValidName(match.Groups[1].Value)) yield return match.Groups[1].Value;
        }
        foreach (var obj in Scene.Objects("entities"))
        {
            // O documento original ainda guarda a versão do grafo anterior à edição.
            var actions = obj.Objects("rules");
            if (obj.S("id") != Actor.S("id")) actions = actions.Concat(obj["logic"].Objects("nodes"));
            foreach (var action in actions)
            {
                if (action.S("action") == "set") yield return action.S("value").Split('=')[0].Trim();
                if (action.S("kind") == "variable") yield return action.S("name");
            }
        }
    }
    public void Select(string id)
    {
        Selected = Graph.Find(id)?.Id ?? "";
        EndEdit();
    }
    public void EndEdit() => editToken = "";
    Snapshot Take() => new(Graph, Selected);
    void Commit(LogicGraph graph, string selected, string token = "")
    {
        graph.Levels();
        if (token == "" || editToken != token)
        {
            undo.Add(Take());
            if (undo.Count > 80) undo.RemoveAt(0);
        }
        redo.Clear(); Graph = graph; Select(selected); editToken = token;
        Inspect();
    }
    public void History(bool forward)
    {
        var from = forward ? redo : undo;
        if (from.Count == 0) return;
        (forward ? undo : redo).Add(Take());
        var old = from[^1]; from.RemoveAt(from.Count - 1);
        Graph = old.Graph;
        Select(old.Selected);
        Inspect();
    }
    public void Enable(bool enabled)
    {
        if (enabled != Graph.Enabled) Commit(Graph with { Enabled = enabled }, Selected);
    }
    public void Update(LogicBlock block, string token = "")
    {
        if (Graph.Find(block.Id) == null) return;
        Commit(Graph with { Nodes = Graph.Nodes.Select(n => n.Id == block.Id ? block : n).ToArray() }, block.Id, token);
    }
    public void Link(string from, bool negative, string target)
    {
        if (Graph.Find(from) is not { } n || negative && !n.Decision) throw new InvalidDataException("Escolha uma porta de saída válida.");
        Update(negative ? n with { Otherwise = target } : n with { Next = target });
    }
    PointF Free(PointF point)
    {
        while (Graph.Nodes.Any(n => Math.Abs(n.X - point.X) < 192 && Math.Abs(n.Y - point.Y) < 94))
            point.Y += 118;
        return point;
    }
    public void Add(string kind, PointF? position = null)
    {
        if (!LogicBlock.Types.ContainsKey(kind)) throw new InvalidDataException("Tipo de bloco desconhecido.");
        var parent = position == null && kind != "event" && Current is { Terminal: false } ? Current : null;
        bool alternate = parent is { Decision: true, Next: not "", Otherwise: "" };
        var candidate = position ?? (parent != null ? new PointF((float)parent.X + 242, (float)parent.Y + (alternate ? 119 : 0)) : PointF.Empty);
        var p = Free(candidate);
        var block = new LogicBlock(Id(), kind, p.X, p.Y, alternate ? parent!.Otherwise : parent?.Next ?? "");
        var nodes = Graph.Nodes.ToArray();
        if (parent != null)
            nodes[Array.IndexOf(nodes, parent)] = alternate ? parent with { Otherwise = block.Id } : parent with { Next = block.Id };
        Commit(Graph with { Nodes = [.. nodes, block] }, block.Id);
    }
    public void Duplicate()
    {
        if (Current is not { } node) return;
        var p = Free(new PointF((float)node.X, (float)node.Y + 118));
        var copy = node with { Id = Id(), X = p.X, Y = p.Y, Next = "", Otherwise = "" };
        Commit(Graph with { Nodes = [.. Graph.Nodes, copy] }, copy.Id);
    }
    public void MoveEvent(int direction)
    {
        if (Current?.Kind != "event") return;
        var nodes = Graph.Nodes.ToArray();
        var indexes = Enumerable.Range(0, nodes.Length).Where(i => nodes[i].Kind == "event").ToArray();
        int from = Array.FindIndex(indexes, i => nodes[i].Id == Selected);
        int to = from + direction;
        if (from < 0 || to < 0 || to >= indexes.Length) return;
        (nodes[indexes[from]], nodes[indexes[to]]) = (nodes[indexes[to]], nodes[indexes[from]]);
        Commit(Graph with { Nodes = nodes }, Selected);
    }
    public void AddFrom(string source, bool negative, string kind, PointF position)
    {
        if (Graph.Find(source) is not { } parent || negative && !parent.Decision || kind == "event" || !LogicBlock.Types.ContainsKey(kind))
            throw new InvalidDataException("Selecione uma saída de execução para conectar este bloco.");
        var point = Free(position);
        var child = new LogicBlock(Id(), kind, point.X, point.Y, negative ? parent.Otherwise : parent.Next);
        var nodes = Graph.Nodes.ToArray();
        nodes[Array.IndexOf(nodes, parent)] = negative ? parent with { Otherwise = child.Id } : parent with { Next = child.Id };
        Commit(Graph with { Nodes = [.. nodes, child] }, child.Id);
    }
    public void Remove()
    {
        if (Current == null) return;
        var nodes = Graph.Nodes.Where(n => n.Id != Selected).Select(n => n with
        {
            Next = n.Next == Selected ? "" : n.Next,
            Otherwise = n.Otherwise == Selected ? "" : n.Otherwise
        }).ToArray();
        Commit(Graph with { Nodes = nodes }, nodes.FirstOrDefault()?.Id ?? "");
    }
    public void Clear()
    {
        if (Graph.Nodes.Length > 0) Commit(new(true, []), "");
    }
    public void Arrange()
    {
        if (Graph.Nodes.Length == 0) return;
        var levels = Graph.Levels();
        var counts = levels.Values.GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count());
        Dictionary<int, int> current = [];
        var nodes = Graph.Nodes.Select(n =>
        {
            int level = levels[n.Id];
            int y = current.GetValueOrDefault(level);
            current[level] = y + 1;
            return n with { X = level * 242, Y = (y - (counts[level] - 1) * .5) * 125 };
        }).ToArray();
        Commit(Graph with { Nodes = nodes }, Selected);
    }
    public void Example()
    {
        if (Graph.Nodes.Length != 0) throw new InvalidDataException("Use o exemplo em um grafo vazio.");
        var done = new LogicBlock(Id(), "action", 726, -67)
        {
            Rule = Actor["mesh"] != null ?
            new("start", "", "color", "", "#69D997", false) : new("start", "", "message", "", "Você conseguiu!", false)
        };
        var progress = new LogicBlock(Id(), "action", 726, 67) { Rule = new("start", "", "message", "", "Cliques   {cliques} de 3", false) };
        var test = new LogicBlock(Id(), "branch", 484, 0, done.Id)
        { Left = new("variable", 0, "cliques"), Right = new("constant", 3), Otherwise = progress.Id };
        var count = new LogicBlock(Id(), "variable", 242, 0, test.Id) { Name = "cliques" };
        var click = new LogicBlock(Id(), "event", 0, 0, count.Id);
        Commit(new(true, [click, count, test, done, progress]), test.Id);
    }
}
