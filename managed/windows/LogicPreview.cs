// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

// A prévia escolhe uma única entrada e a aciona manualmente como clique.
// O corpo do fluxo continua no runtime da partida. A cópia não contém
// scripts, extensões, regras do projeto nem grafos em outros objetos.
internal sealed class LogicPreview : IDisposable
{
    public readonly record struct Visit(string Id, bool? Branch);
    readonly NativeSession runtime;
    readonly string actor, scene;
    readonly List<Visit> visits = [];
    readonly Dictionary<string, double> variables = new(StringComparer.Ordinal);
    bool disposed;
    readonly bool once;
    public string EventId { get; }
    public IReadOnlyList<Visit> Visits => visits;
    public IReadOnlyDictionary<string, double> Variables => variables;
    public string? Warning { get; private set; }
    public JsonObject Scene => runtime.Scene;
    public JsonObject State => runtime.State;
    public bool Ready { get; private set; }
    public bool Active => Ready && State.S("status") == "playing";
    public bool CanFire => Active && (!once || Fired == 0) && Scene.S("id") == scene && Scene.Item("entities", actor).B("active");
    public int Fired { get; private set; }
    public LogicPreview(LogicModel model, string eventId, string? runtimeDir = null)
    {
        EventId = eventId;
        once = model.Graph.Find(eventId)?.Rule is { Once: true } or { When: "start" };
        actor = model.Actor.S("id");
        scene = model.Scene.S("id");
        runtime = new NativeSession(runtimeDir) { Muted = true };
        runtime.Log += (message, error) => { if (error) Warning = message; };
    }
    public static JsonObject Payload(LogicModel model, string entryId, IReadOnlyDictionary<string, double> values, double score)
    {
        if (!model.Valid) throw new InvalidDataException("Corrija os erros do grafo antes de testar.");
        if (model.Graph.Find(entryId) is not { Kind: "event" } entry)
            throw new InvalidDataException("Selecione o evento que deseja acionar.");
        var copy = model.Project.DeepClone().AsObject();
        copy["scripts"] = new JsonArray();
        copy.Remove("editorTools");
        copy.Remove("unityImports");
        foreach (var group in copy.Objects("scenes").Concat(copy.Objects("prefabs")))
        {
            group.Remove("director");
            foreach (var obj in group.Objects("entities"))
            {
                foreach (string key in new[] { "components", "script", "behavior", "rules", "logic" }) obj.Remove(key);
                if (obj["sound"] is JsonObject sound) sound["autoplay"] = false;
            }
        }
        var scene = copy.Item("scenes", model.Scene.S("id"))!;
        var source = scene.Item("entities", model.Actor.S("id"))!;
        var parent = source;
        for (int depth = 0; depth <= 64 && parent != null; ++depth)
        {
            if (!parent.B("active")) throw new InvalidDataException("Ative “" + parent.S("name") + "” na cena antes de testar.");
            parent = parent.S("parent") == "" ? null : scene.Item("entities", parent.S("parent"));
        }
        var click = entry with { Rule = entry.Rule with { When = "click", Test = "", Once = entry.Rule.Once || entry.Rule.When == "start" } };
        var body = model.Graph.Nodes.Where(n => n.Kind != "event");
        source["logic"] = new LogicGraph(true, [click, .. body]).Write();
        JsonArray seed = [];
        if (values.Count > 128 || !double.IsFinite(score) || Math.Abs(score) > 1e6) throw new InvalidDataException("Parâmetros de teste fora do limite.");
        if (score != 0) seed.Add(new RuleEntry("start", "", "add", "", score.ToString("R", CultureInfo.InvariantCulture), true).Write());
        foreach (var (name, value) in values)
        {
            if (!LogicOperand.ValidName(name) || !double.IsFinite(value) || Math.Abs(value) > 1e6)
                throw new InvalidDataException("Confira o nome e o valor da variável de teste.");
            seed.Add(new RuleEntry("start", "", "set", "", name + "=" + value.ToString("R", CultureInfo.InvariantCulture), true).Write());
        }
        if (seed.Count != 0) source["rules"] = seed;
        return copy;
    }
    public async Task Begin(LogicModel model, IReadOnlyDictionary<string, double> values, double score)
    {
        if (Ready) throw new InvalidOperationException("A sessão já foi iniciada.");
        var project = Payload(model, EventId, values, score);
        await runtime.StartAsync(project, scene, logicProbe: actor);
        Record();
        Ready = true;
    }
    void Record()
    {
        if (State["logic"] is not JsonObject result)
            throw new InvalidDataException("O runtime da instalação não fornece rastreamento de programação visual. Atualize o pacote do Windows.");
        variables.Clear();
        foreach (var item in result.Objects("variables")) variables[item.S("name")] = item.N("value");
        foreach (var step in result.Objects("trace"))
        {
            visits.Add(new Visit(step.S("id"), step["branch"] == null ? null : step.B("branch")));
            if (step.S("id") == EventId) Fired++;
        }
        if (visits.Count > 512) visits.RemoveRange(0, visits.Count - 512);
    }
    public async Task Fire()
    {
        if (!CanFire) throw new InvalidOperationException("Reinicie o teste para voltar ao objeto de origem.");
        var input = new GameInput();
        input.Clicks.Add(actor);
        int before = Fired;
        visits.Clear();
        await runtime.TickAsync(1, input);
        Record();
        if (Fired == before && Warning == null) Warning = "O evento não disparou. Verifique a opção Uma vez e se a origem continua ativa.";
    }
    public async Task Advance(int frames)
    {
        if (!Active || frames is < 1 or > 600) throw new InvalidOperationException("Reinicie o teste para avançar.");
        await runtime.TickAsync(frames, new GameInput());
        Record();
    }
    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        Ready = false;
        runtime.Dispose();
    }
}
