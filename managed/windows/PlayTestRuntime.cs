// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed record PlayTestSample(int Step, string Scene, string Status, int Frame, double Score,
    double Health, double X, double Y, double Z)
{
    public static PlayTestSample Read(int step, NativeSession game)
    {
        var state = game.State;
        var pos = state.A("listener");
        double Axis(int i) => i < pos.Count && pos[i] is JsonValue value ? value.GetValue<double>() : 0;
        return new(step, game.Scene.S("id"), state.S("status"), (int)state.N("frame"), state.N("score"),
            state.N("health"), Axis(0), Axis(1), Axis(2));
    }
    internal static bool Close(double a, double b) => Math.Abs(a - b) <= .0001;
    public bool Matches(PlayTestSample sample) =>
        Step == sample.Step && Scene == sample.Scene && Frame == sample.Frame && Status == sample.Status &&
        Close(Score, sample.Score) && Close(Health, sample.Health) &&
        Close(X, sample.X) && Close(Y, sample.Y) && Close(Z, sample.Z);
}

// Campos nulos são critérios opcionais. A gravação preenche o conjunto completo.
internal sealed class PlayTestExpected
{
    public string? Scene { get; init; }
    public string? Status { get; init; }
    public string? Result { get; init; }
    public double? Score { get; init; }
    public double? Health { get; init; }
    public int? Frame { get; init; }
    public int? Objects { get; init; }
    public string? PoseHash { get; init; }
    public PlayTestSample[]? Trace { get; init; }

    public void Validate()
    {
        if (Scene == null && Status == null && Result == null && Score == null && Health == null && Frame == null &&
            Objects == null && PoseHash == null && Trace == null)
            throw new InvalidDataException("Defina ao menos um critério de comparação.");
        if (Scene != null && !PlayTestFile.Identifier(Scene) ||
            Status is not (null or "playing" or "won" or "lost") ||
            Result?.Length > 8192 || Score != null && !double.IsFinite(Score.Value) ||
            Health != null && !double.IsFinite(Health.Value) || Frame is < 0 or > PlayTestFile.MaxSteps ||
            Objects is < 0 or > 8192 || PoseHash != null && !PlayTestFile.Hash(PoseHash))
            throw new InvalidDataException("Dados de referência inválidos.");
        if (Trace == null) return;
        if (Trace.Length is < 1 or > (PlayTestFile.MaxSteps / 60 + 1))
            throw new InvalidDataException("Quantidade inválida de amostras de referência.");
        int last = 0;
        foreach (var sample in Trace)
        {
            if (sample == null || !PlayTestFile.Identifier(sample.Scene) ||
                sample.Status is not ("playing" or "won" or "lost") ||
                sample.Step <= last || sample.Step > PlayTestFile.MaxSteps || sample.Frame is < 0 or > PlayTestFile.MaxSteps ||
                !double.IsFinite(sample.Score) || !double.IsFinite(sample.Health) ||
                !double.IsFinite(sample.X) || !double.IsFinite(sample.Y) || !double.IsFinite(sample.Z))
                throw new InvalidDataException("Amostra de referência inválida.");
            last = sample.Step;
        }
    }

    internal static PlayTestExpected Capture(NativeSession game, List<PlayTestSample> samples)
    {
        var state = game.State;
        return new()
        {
            Scene = game.Scene.S("id"),
            Status = state.S("status"),
            Result = state.S("result"),
            Score = state.N("score"),
            Health = state.N("health"),
            Frame = (int)state.N("frame"),
            Objects = game.Scene.A("entities").Count,
            PoseHash = PoseDigest(game),
            Trace = samples.Count == 0 ? null : [.. samples]
        };
    }
    private static string PoseDigest(NativeSession game) => PlayTestFile.Digest(writer =>
    {
        // IDs gerados variam entre execuções. A ordem da cena dá identidade estável aos
        // objetos instanciados. A precisão de quatro casas evita ruído de representação.
        void Number(double n)
        {
            double v = Math.Round(n, 4);
            writer.WriteNumberValue(v == 0 ? 0 : v);
        }
        writer.WriteStartArray();
        foreach (var obj in game.Scene.Objects("entities"))
        {
            writer.WriteStartArray();
            writer.WriteStringValue(obj.S("name")); writer.WriteStringValue(obj.S("tag"));
            writer.WriteBooleanValue(obj.B("active"));
            foreach (string property in new[] { "position", "rotation", "scale" })
                foreach (var component in obj.A(property))
                    if (component is JsonValue value) Number(value.GetValue<double>());
            writer.WriteStringValue(obj["mesh"].S("color"));
            Number(obj["mesh"].N("opacity")); Number(obj["light"].N("power"));
            writer.WriteStringValue(obj["ui"].S("text"));
            writer.WriteEndArray();
        }
        foreach (var obj in game.Hud.OfType<JsonObject>()) writer.WriteStringValue(obj.S("text"));
        writer.WriteEndArray();
    });

    public string[] Compare(PlayTestExpected actual)
    {
        List<string> changes = [];
        void Check(string label, object? expected, object? value)
        {
            if (expected == null || Equals(expected, value)) return;
            if (expected is double d && value is double v && PlayTestSample.Close(d, v)) return;
            changes.Add($"{label}  ·  esperado {expected}  ·  obtido {value}");
        }
        Check("Cena", Scene, actual.Scene);
        Check("Estado", Status, actual.Status);
        Check("Resultado", Result, actual.Result);
        Check("Pontos", Score, actual.Score);
        Check("Vida", Health, actual.Health);
        Check("Quadro final da cena", Frame, actual.Frame);
        Check("Objetos", Objects, actual.Objects);
        if (PoseHash != null && PoseHash != actual.PoseHash)
            changes.Add("As poses, a aparência ou os textos finais da cena mudaram.");
        if (Trace != null)
        {
            var got = actual.Trace ?? [];
            int i = 0;
            while (i < Trace.Length && i < got.Length && Trace[i].Matches(got[i])) i++;
            if (i < Trace.Length || i < got.Length)
            {
                int step = i < Trace.Length ? Trace[i].Step : got[i].Step;
                changes.Add($"Primeira amostra divergente no passo {step} ({step / 60d:0.00} s).");
            }
        }
        return [.. changes];
    }

    public string Describe(PlayTestProject source)
    {
        List<string> lines = [];
        if (Status != null) lines.Add(Status switch { "won" => "Vitória", "lost" => "Derrota", _ => "Em jogo" });
        if (Score != null) lines.Add($"{Score:0.##} pontos");
        if (Health != null) lines.Add($"Vida {Health:0.##}");
        if (Frame != null) lines.Add($"Quadro {Frame}");
        if (Scene != null) lines.Add(source.Scenes.FirstOrDefault(s => s.Id == Scene).Name ?? Scene);
        if (Objects != null) lines.Add($"{Objects} objetos");
        if (!string.IsNullOrEmpty(Result)) lines.Add(Result);
        if (Trace != null) lines.Add(Trace.Length == 1 ? "1 amostra" : $"{Trace.Length} amostras");
        return string.Join("   ·   ", lines);
    }
}

internal sealed class PlayTestReport
{
    public string Name { get; init; } = "";
    public string Scene { get; init; } = "";
    public string Language { get; init; } = "";
    public string Revision { get; init; } = "";
    public DateTimeOffset Started { get; init; }
    public long ElapsedMs { get; init; }
    public string Kernel { get; init; } = "";
    public int Steps { get; init; }
    public string Status { get; init; } = "";
    public PlayTestExpected? Expected { get; init; }
    public PlayTestExpected? Actual { get; init; }
    public string[] Differences { get; init; } = [];
    public string[] Errors { get; init; } = [];

    internal static PlayTestReport Failure(PlayTestCase item, string message) => new()
    {
        Name = item.Name,
        Scene = item.Scene,
        Language = item.Language,
        Revision = item.Revision,
        Started = DateTimeOffset.UtcNow,
        Status = "Erro",
        Expected = item.Expected,
        Errors = [message]
    };
    internal static byte[] Export(PlayTestBook book, PlayTestProject source)
    {
        var runs = book.Cases.Select(c => c.Report).OfType<PlayTestReport>().ToArray();
        if (runs.Length == 0) throw new InvalidDataException("Execute ou grave um teste antes de exportar o relatório.");
        return PlayTestFile.Encode(new
        {
            format = "somnium-playtest-report",
            version = 1,
            created = DateTimeOffset.UtcNow,
            projectId = source.Id,
            projectName = source.Source.S("name"),
            revision = source.Revision,
            total = book.Cases.Count,
            evaluated = runs.Length,
            passed = runs.Count(r => r.Status == "Aprovado"),
            failed = runs.Count(r => r.Status is "Divergiu" or "Erro"),
            runs
        });
    }
}

// Um processo de simulação novo por cenário. Os testes nunca leem ou escrevem
// progresso do jogador. Uma sessão pode ser interrompida mesmo durante a compilação.
internal sealed class PlayTestRun : IDisposable
{
    readonly PlayTestProject source;
    readonly PlayTestCase item;
    readonly bool recording;
    readonly int limit;
    readonly List<PlayTestStep> packets = [];
    readonly List<PlayTestSample> samples = [];
    readonly List<string> errors = [];
    readonly Stopwatch clock = new();
    DateTimeOffset started;
    int packet, repeat, nextSample = 60, bytes;
    public NativeSession Game { get; }
    public int Elapsed { get; private set; }
    public int NextSize => !recording && packet < item.Steps.Count ? item.Steps[packet].Steps : 0;
    public bool Finished => Game.State.S("status") != "playing" || (recording ? Elapsed >= limit : NextSize == 0);
    public string? LimitNotice => recording && Elapsed >= limit ? "A gravação atingiu o limite de duração." : null;
    public string? LastError => errors.LastOrDefault();

    public PlayTestRun(PlayTestProject project, PlayTestCase test, bool capture, int remaining = PlayTestFile.MaxSteps,
        string? runtime = null)
    {
        source = project;
        item = test;
        recording = capture;
        limit = Math.Min(remaining, PlayTestFile.MaxSteps);
        item.Validate();
        if (source.Blocker(test) is string issue) throw new InvalidDataException(issue);
        if (capture && limit <= 0) throw new InvalidDataException("A lista atingiu o limite de duração.");
        if (!capture && item.Steps.Count == 0) throw new InvalidDataException("O roteiro ainda não tem entradas.");
        Game = new NativeSession(runtime) { Muted = true, SaveDirectory = null };
        Game.Log += (message, error) =>
        {
            if (error && errors.Count < 24) errors.Add(message.Length <= 1024 ? message : message[..1024]);
        };
    }
    public async Task StartAsync()
    {
        started = DateTimeOffset.UtcNow;
        clock.Start();
        await Game.StartAsync(source.Source, item.Scene, item.Language);
    }
    public async Task RecordAsync(GameInput input, int steps)
    {
        if (!recording || Finished) throw new InvalidOperationException("A gravação não está ativa.");
        int count = Math.Min(limit - Elapsed, steps);
        var action = PlayTestStep.Capture(source, Game.Scene, input, count);
        bool merge = packets.Count > 0 && packets[^1].SameInput(action);
        if (!merge)
        {
            bytes += PlayTestFile.Encode(action).Length + 8;
            if (bytes >= PlayTestFile.MaxBytes - 256 * 1024)
                throw new InvalidDataException("A gravação atingiu o limite de dados do arquivo.");
        }
        await Game.TickAsync(count, input);
        if (merge) packets[^1] = packets[^1] with { Repeat = packets[^1].Repeat + 1 };
        else packets.Add(action);
        Advance(count);
    }
    public async Task ReplayNextAsync()
    {
        if (recording || Finished) throw new InvalidOperationException("A reprodução não está ativa.");
        var action = item.Steps[packet];
        await Game.TickAsync(action.Steps, action.ToInput(Game.Scene));
        if (++repeat >= action.Repeat) { packet++; repeat = 0; }
        Advance(action.Steps);
    }
    private void Advance(int steps)
    {
        Elapsed += steps;
        if (Elapsed < nextSample) return;
        samples.Add(PlayTestSample.Read(Elapsed, Game));
        nextSample += 60;
    }

    public PlayTestReport Complete()
    {
        clock.Stop();
        if (Elapsed == 0) throw new InvalidDataException("A execução ainda não recebeu entradas.");
        if (samples.Count == 0 || samples[^1].Step != Elapsed) samples.Add(PlayTestSample.Read(Elapsed, Game));
        var actual = PlayTestExpected.Capture(Game, samples);
        actual.Validate();
        var expected = recording ? null : item.Expected;
        var differences = expected?.Compare(actual) ?? [];
        if (!recording && Elapsed < item.Duration)
            differences = [.. differences, $"Encerramento antecipado no passo {Elapsed} de {item.Duration}."];
        return new PlayTestReport
        {
            Name = item.Name,
            Revision = source.Revision,
            Scene = item.Scene,
            Language = item.Language,
            Kernel = Game.State.S("kernel"),
            Started = started,
            ElapsedMs = clock.ElapsedMilliseconds,
            Steps = Elapsed,
            Expected = expected,
            Actual = actual,
            Errors = [.. errors],
            Differences = differences,
            Status = errors.Count > 0 ? "Erro" : recording ? "Gravado" : differences.Length != 0 ? "Divergiu" :
                expected == null ? "Sem referência" : "Aprovado"
        };
    }
    public PlayTestCase Recorded(PlayTestReport report)
    {
        if (!recording || report.Actual == null) throw new InvalidOperationException();
        var result = item.Duplicate(item.Name);
        result.Steps = [.. packets];
        result.Expected = report.Errors.Length == 0 ? report.Actual : null;
        result.Report = report;
        result.Validate();
        return result;
    }
    public void Dispose() => Game.Dispose();
}
