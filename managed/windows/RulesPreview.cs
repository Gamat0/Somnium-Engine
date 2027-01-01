// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

// Testa uma regra por vez em outra sessão da engine. O projeto aberto, o
// andamento do jogo e os dados salvos do jogador nunca entram nessa sessão.
internal static class RulesPreview
{
    public readonly record struct Result(string Mode, string Effect, double Score, double Health, bool Fired);

    public static async Task<Result> Run(JsonObject project, JsonObject scene, JsonObject entity, RuleEntry rule,
        CancellationToken cancel, string? runtimeDir = null)
    {
        if (rule.Error(project, scene) is string error) throw new InvalidDataException(error);
        var copy = project.DeepClone().AsObject();
        copy["scripts"] = new JsonArray();
        foreach (var container in copy.Objects("scenes").Concat(copy.Objects("prefabs")))
            foreach (var obj in container.Objects("entities"))
            {
                obj.Remove("behavior");
                obj.Remove("script");
                obj.Remove("components");
                obj.Remove("rules");
                obj.Remove("logic");
                if (obj["sound"] is JsonObject audio) audio["autoplay"] = false;
            }

        var world = copy.Item("scenes", scene.S("id"))!;
        var source = world.Item("entities", entity.S("id"))!;
        for (var item = source; item != null; item = world.Item("entities", item.S("parent")))
        {
            if (!item.B("active")) throw new InvalidDataException($"Ative “{item.S("name")}” antes de testar a regra.");
            if (item.S("parent") == "") break;
        }
        var target = rule.Recipient(world, source);
        if (rule.TargetKind == "object" && target == null) throw new InvalidDataException("Não há um jogador ativo nesta cena.");
        var input = new GameInput();
        var probe = rule with { Once = true };
        string mode = RuleCatalog.EventSummary(rule);
        int steps = 1;
        JsonArray entries = [];
        switch (rule.When)
        {
            case "click":
                input.Clicks.Add(source.S("id"));
                break;
            case "key":
                input.Press(rule.Test);
                break;
            case "score":
                entries.Add(new RuleEntry("start", "", "add", "", rule.Test, true).Write());
                mode = "Pontuação inicial do teste " + rule.Test;
                break;
            case "timer" when RuleEntry.Number(rule.Test, out var seconds) && seconds <= 9.9:
                steps = (int)Math.Ceiling(seconds * 60) + 2;
                break;
            case "timer":
            case "enter":
            case "exit":
            case "interact":
                // Não inventar um contato ou jogador que a cena não possui.
                // Informe a substituição do gatilho apenas nesta cópia.
                probe = probe.WithEvent("start");
                mode = "Ação isolada ao iniciar, sem reproduzir o evento";
                break;
        }
        // Este marcador pertence à mesma fase e ao mesmo filtro da regra.
        string marker = Id();
        entries.Add(new RuleEntry(probe.When, probe.Test, "message", "", marker, true).Write());
        entries.Add(probe.Write());
        if (probe.Action == "set" && !probe.Value.StartsWith('@'))
        {
            string key = probe.Value.Split('=')[0].Trim();
            entries.Add(new RuleEntry(probe.When, probe.Test, "message", "", key + " = {" + key + "}", true).Write());
        }
        source["rules"] = entries;

        cancel.ThrowIfCancellationRequested();
        using var session = new NativeSession(runtimeDir) { Muted = true };
        using var stop = cancel.Register(session.Dispose);
        await session.StartAsync(copy, world.S("id"));
        cancel.ThrowIfCancellationRequested();
        await session.TickAsync(steps, input);
        if (probe.Action is "animate" or "velocity") await session.TickAsync(12, new GameInput());
        cancel.ThrowIfCancellationRequested();
        var state = session.State;
        var recipient = session.Scene.Item("entities", target.S("id"));
        string message = state.S("message");
        bool fired = message == marker || probe.Action switch
        {
            "message" or "set" => message.Length > 0 || probe.Value.Length == 0,
            "scene" => session.Scene.S("id") == rule.Target,
            "restart" => state.N("frame") <= 1,
            _ => false
        };
        string Position(JsonObject? obj) => obj == null ? "ausente" : string.Join("   ", obj.A("position").Select(
            v => SceneData.Number(v).ToString("0.###", CultureInfo.CurrentCulture)));
        string effect = !fired ? "O evento não ocorreu no intervalo de teste." : rule.Action switch
        {
            "message" or "set" => message == marker ? "Evento recebido." : message,
            "add" => $"Pontuação final   {state.N("score"):0.###}",
            "win" or "lose" => state.S("result"),
            "damage" => $"Vida restante   {state.N("health"):0.###}",
            "spawn" => $"Objetos na cena   {world.A("entities").Count} → {session.Scene.A("entities").Count}",
            "scene" or "restart" => $"Cena atual   {session.Scene.S("name")}",
            "sound" => "Evento recebido. O áudio está silenciado nesta prévia.",
            "destroy" => recipient == null ? "Objeto removido." : "O objeto permaneceu na cena.",
            "enable" or "disable" or "toggle" => recipient.B("active") ? "Objeto ativo." : "Objeto inativo.",
            "color" => "Cor final   " + recipient?["mesh"].S("color"),
            "animate" => $"Animação após 12 quadros   •   Posição   {Position(recipient)}",
            _ => $"Posição   {Position(target)}   →   {Position(recipient)}"
        };
        return new(mode, effect, state.N("score"), state.N("health"), fired);
    }
}
