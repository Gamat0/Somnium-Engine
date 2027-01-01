// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed class ScriptMonitor(NativeSession session)
{
    public JsonObject Scene => session.Scene;
    public JsonObject State => session.State;
    public bool Playing => State.S("status") == "playing";
    public int Frame => (int)State.N("frame");
    public LiveScript[] Instances { get; private set; } = [];
    public LiveScript? Selected { get; private set; }
    public LiveValue[] Fields { get; private set; } = [];
    MonitorCondition? condition;
    public MonitorCondition? Condition
    {
        get => condition;
        set
        {
            condition = value;
            if (value != null) { Hit = null; Interrupted = null; }
        }
    }
    public MonitorCondition? Hit { get; private set; }
    public string? Interrupted { get; private set; }

    async Task<JsonObject[]> Pages(Func<int, Task<JsonObject>> fetch)
    {
        List<JsonObject> result = [];
        while (true)
        {
            var page = await fetch(result.Count);
            if (page.S("scene") != Scene.S("id") || page.N("frame") != Frame)
                throw new InvalidDataException("A cena avançou durante a leitura. Atualize o monitor.");
            int before = result.Count;
            result.AddRange(page.Objects("rows"));
            if (result.Count >= page.N("total")) return result.ToArray();
            if (before == result.Count) throw new InvalidDataException("Página incompleta do monitor de scripts.");
        }
    }

    public async Task RefreshAsync(string? owner = null)
    {
        var page = await Pages(session.MonitorListAsync);
        var entities = Scene.Objects("entities").ToDictionary(e => e.S("id"));
        var instances = new List<LiveScript>();
        foreach (var row in page)
        {
            string id = row.S("owner"), component = row.S("component");
            if (!entities.TryGetValue(id, out var entity)) continue;
            var part = entity.Item("components", component);
            if (part == null) continue;
            instances.Add(new(Scene.S("id"), id, component, part.S("script"), entity.S("name"),
                row.S("type"), row.B("active"), row.B("present"), row.B("enabled")));
        }
        Instances = instances.ToArray();
        var pick = Instances.FirstOrDefault(i => i.Same(Hit?.Script)) ??
            Instances.FirstOrDefault(i => i.Same(Selected)) ??
            Instances.FirstOrDefault(i => i.Owner == owner) ?? Instances.FirstOrDefault();
        await SelectAsync(pick);
    }

    public async Task SelectAsync(LiveScript? instance)
    {
        if (instance == null) { Selected = null; Fields = []; return; }
        if (instance.FindComponent(Scene) == null) throw new InvalidDataException("A instância saiu da cena.");
        var page = await Pages(offset => session.MonitorReadAsync(instance.Owner, instance.Component, offset));
        Fields = page.Select(LiveValue.Read).ToArray();
        Selected = instance;
    }

    public async Task<LiveValue> WriteAsync(string key, string raw)
    {
        var script = Selected;
        var value = Fields.FirstOrDefault(f => f.Key == key);
        if (script == null || script.FindComponent(Scene) == null || value == null)
            throw new InvalidDataException("A instância saiu da cena.");
        if (!value.Writable || !value.Complete) throw new InvalidDataException("O campo é somente para leitura.");
        JsonNode next = value.Parse(raw);
        var reply = await session.MonitorWriteAsync(script.Owner, script.Component, key, next);
        var current = LiveValue.Read(reply["field"]!.AsObject());
        Fields[Array.IndexOf(Fields, value)] = current;
        Hit = null;
        return current;
    }

    public async Task<MonitorCopy> PrepareAsync(JsonObject project, IEnumerable<string> keys)
    {
        if (Selected == null) throw new InvalidDataException("Selecione uma instância.");
        var names = keys.ToHashSet(StringComparer.Ordinal);
        var fields = Fields.Where(f => names.Contains(f.Key)).ToArray();
        if (names.Count == 0 || fields.Length != names.Count) throw new InvalidDataException("Marque os campos para copiar.");
        var copy = new MonitorCopy(project, Selected, fields);
        var draft = project.DeepClone().AsObject();
        copy.Apply(draft);
        await session.ValidateAsync(draft);
        return copy;
    }

    public async Task<int> AdvanceAsync(int steps, Func<bool>? cancel = null)
    {
        if (steps is < 1 or > 60) throw new ArgumentOutOfRangeException(nameof(steps));
        Hit = null;
        Interrupted = null;
        int advanced = 0;
        while (advanced < steps && Playing && cancel?.Invoke() != true)
        {
            var before = Scene;
            var condition = Condition;
            // Apenas o controle vazio desta sessão. Não consultar teclado, mouse
            // nem controle físico enquanto a janela de inspeção estiver aberta.
            int count = condition == null ? steps - advanced : 1;
            await session.TickAsync(count, new GameInput());
            advanced += count;
            if (condition == null) continue;
            if (!ReferenceEquals(before, Scene) || condition.Script.FindComponent(Scene) == null)
            {
                Interrupted = "A instância observada saiu da cena. A condição foi removida.";
                Condition = null;
                break;
            }
            try
            {
                var query = await session.MonitorProbeAsync(condition.Script.Owner, condition.Script.Component, condition.Field.Key);
                var actual = LiveValue.Read(query["field"]!.AsObject());
                bool nullTarget = condition.Operator == "Mudou" && condition.Field.IsNull;
                if (!actual.Match(condition.Operator, condition.Target, nullTarget)) continue;
                Hit = condition;
                Condition = null;
                break;
            }
            catch (InvalidDataException ex)
            {
                Interrupted = "Observação interrompida. " + ex.Message;
                Condition = null;
                break;
            }
        }
        return advanced;
    }

    public async Task RestartAsync(string? owner)
    {
        Hit = Condition = null;
        Interrupted = null;
        await session.RestartAsync();
        await RefreshAsync(owner);
    }
}
