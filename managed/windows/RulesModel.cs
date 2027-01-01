// SPDX-License-Identifier: MIT
using System.Text.RegularExpressions;

namespace Somnium.Windows;

// O documento usa os mesmos seis campos de engine/model.ts. Os nomes em
// português pertencem somente à interface e não entram no arquivo do jogo.
internal sealed record RuleEntry(string When, string Test, string Action, string Target, string Value, bool Once)
{
    public static RuleEntry Read(JsonObject node) => new(node.S("when"), node.S("test"), node.S("action"),
        node.S("target"), node.S("value"), node.B("once"));
    public JsonObject Write() => new()
    {
        ["when"] = When,
        ["test"] = Test,
        ["action"] = Action,
        ["target"] = Target,
        ["value"] = Value,
        ["once"] = Once
    };
    public string TargetKind => Destination(Action);
    public string ValueKind => Payload(Action);
    static string Destination(string action) => action switch
    {
        "scene" => "scene",
        "spawn" => "prefab",
        "destroy" or "enable" or "disable" or "toggle" or "sound" or "move" or "velocity" or "color" or "animate" => "object",
        _ => ""
    };
    static string Payload(string action) => action switch
    {
        "message" or "win" or "lose" => "message",
        "move" or "velocity" => "vector",
        "color" => "color",
        "add" or "damage" => "number",
        "set" => "variable",
        _ => ""
    };
    public RuleEntry WithEvent(string name)
    {
        if (When == name) return this;
        var test = name switch
        {
            "timer" or "score" => "1",
            "key" => "jump",
            "enter" or "exit" when When is "enter" or "exit" => Test,
            _ => ""
        };
        return this with { When = name, Test = test };
    }
    public RuleEntry WithAction(string action)
    {
        if (Action == action) return this;
        var kind = Payload(action);
        string value = kind == ValueKind ? Value : kind switch
        {
            "number" => "1",
            "vector" => "0, 1, 0",
            "color" => "#62B6EE",
            "variable" => "chaves=1",
            "message" when action == "message" => "Olá, mundo!",
            _ => ""
        };
        return this with { Action = action, Value = value, Target = Destination(action) == TargetKind ? Target : "" };
    }

    public static bool Number(string value, out double n) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out n) && double.IsFinite(n);
    static bool Operand(string value) => Number(value, out _) ||
        Regex.IsMatch(value, @"^\{[A-Za-z0-9_.-]+\}$");
    public static string DecimalText(string text) =>
        text.Contains(',') && Number(text.Replace(',', '.'), out _) ? text.Replace(',', '.') : text;

    // Mantém tokens das traduções e variáveis para interpretação pelo jogo.
    public string? Error(JsonObject project, JsonObject scene)
    {
        if (!RuleCatalog.Events.ContainsKey(When) || !RuleCatalog.Actions.ContainsKey(Action)) return "Evento ou ação desconhecida.";
        if (Test.Length > 256 || Target.Length > 256 || Value.Length > 256) return "Limite de 256 caracteres por campo.";
        if (When == "timer" && (!Number(Test, out var seconds) || seconds <= 0)) return "Informe um intervalo positivo em segundos.";
        if (When == "score" && !Number(Test, out _)) return "Informe a pontuação mínima.";
        if (When == "key" && string.IsNullOrWhiteSpace(Test)) return "Escolha uma ação de entrada ou capture uma tecla.";
        if (TargetKind == "scene" && project.Item("scenes", Target) == null) return "Escolha uma cena de destino.";
        if (TargetKind == "prefab" && project.Item("prefabs", Target) == null) return "Escolha o prefab que será criado.";
        if (TargetKind == "object" && Target is not ("" or "$player") && scene.Item("entities", Target) == null)
            return "O objeto escolhido não existe nesta cena.";
        string text = Value.Trim();
        if (text.StartsWith('@') && text.Length > 1) return null;
        switch (ValueKind)
        {
            case "number":
                if (!Operand(text)) return "Use um número ou uma variável, como {pontos}.";
                if (Action == "damage" && Number(text, out var n) && n == 0) return "Dano zero ativa o padrão de um ponto. Use outro número.";
                break;
            case "vector":
                var parts = text.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length is < 1 or > 3 || !parts.All(Operand)) return "Use até três números separados por espaços. Para decimais use ponto.";
                break;
            case "variable":
                var pair = text.Split('=');
                if (pair.Length != 2 || !Regex.IsMatch(pair[0].Trim(), @"^[A-Za-z0-9_.-]+$") || !Operand(pair[1].Trim()))
                    return "Use nome=valor, por exemplo chaves=2.";
                if (pair[0].Trim() is "score" or "time" or "health") return "score, time e health são nomes reservados pelo jogo.";
                break;
            case "color":
                if (!Regex.IsMatch(Value, @"^#[A-Fa-f0-9]{6}$")) return "Escolha uma cor no formato #RRGGBB.";
                break;
        }
        return null;
    }
    public JsonObject? Recipient(JsonObject scene, JsonObject obj) => Target switch
    {
        "" => obj,
        "$player" => scene.Objects("entities").FirstOrDefault(o => o["controller"] != null && o.B("active")),
        _ => scene.Item("entities", Target)
    };
    public string? Advice(JsonObject scene, JsonObject obj)
    {
        if (When is "enter" or "exit" && obj["collider"] == null && !obj["tiles"].B("solid"))
            return "Adicione um colisor ao objeto de origem para detectar contatos.";
        if (When == "interact" && !scene.Objects("entities").Any(e => e["controller"] != null))
            return "Adicione um jogador com controle à cena para usar a interação.";
        if (TargetKind != "object") return null;
        var recipient = Recipient(scene, obj);
        if (recipient == null) return "A cena precisa de um jogador ativo para encontrar o destino.";
        return Action switch
        {
            "velocity" when recipient["collider"] == null => "O destino precisa de um colisor para receber velocidade.",
            "animate" when recipient["animator"] == null && !recipient["stateMachine"].B("enabled")
                => "Crie um clipe ou ative o controlador de animação no destino.",
            "sound" when recipient["sound"] == null => "Adicione um componente de áudio ao destino.",
            "color" when recipient["mesh"] == null => "A mudança de cor exige uma malha no destino.",
            _ => null
        };
    }
}

internal static class RuleCatalog
{
    public static readonly Dictionary<string, string> Events = new()
    {
        ["start"] = "Ao iniciar",
        ["enter"] = "Ao entrar em contato",
        ["exit"] = "Ao sair do contato",
        ["interact"] = "Ao interagir",
        ["click"] = "Ao clicar",
        ["key"] = "Ao pressionar",
        ["timer"] = "A cada intervalo",
        ["score"] = "Ao atingir a pontuação"
    };
    public static readonly Dictionary<string, string> Actions = new()
    {
        ["message"] = "Mostrar mensagem",
        ["add"] = "Somar pontos",
        ["win"] = "Vencer o jogo",
        ["lose"] = "Perder o jogo",
        ["destroy"] = "Destruir objeto",
        ["enable"] = "Ativar objeto",
        ["disable"] = "Desativar objeto",
        ["toggle"] = "Alternar ativação",
        ["sound"] = "Tocar som",
        ["scene"] = "Abrir cena",
        ["move"] = "Deslocar objeto",
        ["velocity"] = "Definir velocidade",
        ["spawn"] = "Instanciar prefab",
        ["restart"] = "Reiniciar jogo",
        ["color"] = "Alterar cor",
        ["animate"] = "Iniciar animação",
        ["set"] = "Definir variável",
        ["damage"] = "Aplicar dano"
    };
    public static readonly Dictionary<string, RuleEntry> Templates = new()
    {
        ["Mensagem inicial"] = new("start", "", "message", "", "Bem-vindo!", false),
        ["Coletar um ponto"] = new("enter", "player", "add", "", "1", true),
        ["Remover ao coletar"] = new("enter", "player", "destroy", "", "", true),
        ["Vencer com 3 pontos"] = new("score", "3", "win", "", "Você venceu!", true),
        ["Interagir e animar"] = new("interact", "", "animate", "", "", false),
        ["Alternar com clique"] = new("click", "", "toggle", "", "", false),
        ["Mover com tecla"] = new("key", "jump", "move", "", "0, 1, 0", false),
        ["Criar a cada 2 s"] = new("timer", "2", "spawn", "", "", false)
    };

    public readonly record struct Choice(string Id, string Name)
    {
        public override string ToString() => Name;
    }
    public static IEnumerable<Choice> Inputs(JsonObject project)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        if (project["input"] is JsonObject input)
            foreach (var pair in input)
                if (names.Add(pair.Key)) yield return new(pair.Key, pair.Key + "   ·   " + pair.Value);
        foreach (var action in project.Objects("inputActions"))
        {
            string name = action.S("name");
            if (name != "" && names.Add(name)) yield return new(name, name + "   ·   " + action.S("bindings"));
        }
    }
    public static IEnumerable<Choice> Targets(RuleEntry rule, JsonObject project, JsonObject scene)
    {
        if (rule.TargetKind == "") yield break;
        if (rule.TargetKind == "object")
        {
            yield return new("", "Este objeto");
            yield return new("$player", "Jogador");
        }
        else yield return new("", rule.TargetKind == "scene" ? "Escolha uma cena" : "Escolha um prefab");
        var group = rule.TargetKind switch
        {
            "scene" => project.Objects("scenes"),
            "prefab" => project.Objects("prefabs"),
            _ => scene.Objects("entities")
        };
        var labels = group.GroupBy(o => o.S("name")).OrderBy(g => g.Key, StringComparer.CurrentCultureIgnoreCase);
        foreach (var label in labels)
        {
            int index = 0;
            foreach (var obj in label)
            {
                ++index;
                string suffix = label.Count() > 1 ? $"   ·   {index}" : "";
                yield return new(obj.S("id"), label.Key + suffix);
            }
        }
    }
    public static string EventSummary(RuleEntry rule)
    {
        var label = Events.GetValueOrDefault(rule.When, rule.When);
        return rule.When switch
        {
            "timer" => $"A cada {rule.Test} s",
            "score" => $"Pontuação ≥ {rule.Test}",
            "enter" or "exit" or "key" when rule.Test != "" => $"{label}   ·   {rule.Test}",
            _ => label
        };
    }
}

internal sealed class RuleBook(JsonObject entity)
{
    public const int Limit = 200;
    readonly RuleEntry[] original = entity.Objects("rules").Select(RuleEntry.Read).ToArray();
    readonly List<RuleEntry> items = entity.Objects("rules").Select(RuleEntry.Read).ToList();
    public IReadOnlyList<RuleEntry> Entries => items;
    public bool Modified => !original.SequenceEqual(items);
    public int Selected { get; private set; } = entity.A("rules").Count > 0 ? 0 : -1;
    public RuleEntry? Current => Selected < 0 ? null : items[Selected];
    public JsonArray Document => new(items.Select(o => (JsonNode)o.Write()).ToArray());

    readonly record struct State(RuleEntry[] Items, int Selected);
    readonly List<State> undo = [], redo = [];
    string? editing;
    public bool CanUndo => undo.Count != 0;
    public bool CanRedo => redo.Count != 0;
    public void Select(int index)
    {
        Selected = Math.Clamp(index, items.Count == 0 ? -1 : 0, items.Count - 1);
        editing = null;
    }
    void Remember(string? field = null)
    {
        if (field != null && field == editing) return;
        undo.Add(new(items.ToArray(), Selected));
        if (undo.Count > 100) undo.RemoveAt(0);
        editing = field;
        redo.Clear();
    }
    public void History(bool forward)
    {
        var from = forward ? redo : undo;
        if (from.Count == 0) return;
        (forward ? undo : redo).Add(new(items.ToArray(), Selected));
        var snapshot = from[^1];
        from.RemoveAt(from.Count - 1);
        items.Clear();
        items.AddRange(snapshot.Items);
        Select(snapshot.Selected);
    }
    public void Add(RuleEntry entry)
    {
        if (items.Count >= Limit) return;
        Remember();
        items.Insert(++Selected, entry);
    }
    public void Edit(RuleEntry rule, string? field = null)
    {
        if (Selected < 0 || rule == Current) return;
        Remember(field);
        items[Selected] = rule;
    }
    public void Move(int step)
    {
        int next = Selected + step;
        if (Selected < 0 || next < 0 || next >= items.Count) return;
        Remember();
        (items[next], items[Selected]) = (items[Selected], items[next]);
        Select(next);
    }
    public void Remove()
    {
        if (Selected < 0) return;
        Remember();
        items.RemoveAt(Selected);
        Select(Selected);
    }
}
