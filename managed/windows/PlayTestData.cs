// SPDX-License-Identifier: MIT
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

namespace Somnium.Windows;

// Os arquivos de teste contêm somente dados de GameInput e expectativas. Nenhum comando
// do sistema, caminho de projeto ou texto de script faz parte do formato.
internal sealed class PlayTestProject
{
    public JsonObject Source { get; }
    public string Id => Source.S("id");
    public string Revision { get; }
    public (string Id, string Name)[] Scenes { get; }
    public string[] Languages { get; }
    public HashSet<string> OriginalIds { get; }

    public PlayTestProject(JsonObject project)
    {
        Source = project;
        Scenes = project.Objects("scenes").Select(scene => (scene.S("id"), scene.S("name"))).ToArray();
        if (Scenes.Length == 0) throw new InvalidDataException("O projeto não contém cenas.");
        Languages = project["translations"].A("locales").Select(v => v!.ToString()).ToArray();
        if (Languages.Length == 0) Languages = ["pt-BR"];
        OriginalIds = project.Objects("scenes").SelectMany(s => s.Objects("entities"))
            .Select(entity => entity.S("id")).ToHashSet(StringComparer.Ordinal);
        Revision = PlayTestFile.Digest(writer => WriteCanonical(writer, project, true));
    }

    private static void WriteCanonical(Utf8JsonWriter writer, JsonNode? value, bool root = false)
    {
        switch (value)
        {
            case JsonObject obj:
                writer.WriteStartObject();
                foreach (var (name, item) in obj.OrderBy(pair => pair.Key, StringComparer.Ordinal))
                {
                    if (root && name == "updated") continue;
                    writer.WritePropertyName(name);
                    WriteCanonical(writer, item);
                }
                writer.WriteEndObject();
                break;
            case JsonArray array:
                writer.WriteStartArray();
                foreach (var item in array) WriteCanonical(writer, item);
                writer.WriteEndArray();
                break;
            case null: writer.WriteNullValue(); break;
            default: value.WriteTo(writer); break;
        }
    }
    public PlayTestCase Create(string name, string scene) => new()
    {
        Name = name,
        Revision = Revision,
        Scene = Scenes.Any(s => s.Id == scene) ? scene : Scenes[0].Id,
        Language = Languages.Contains("pt-BR") ? "pt-BR" : Languages[0]
    };

    public string? Blocker(PlayTestCase item, bool checkRevision = true)
    {
        if (!Scenes.Any(s => s.Id == item.Scene)) return "A cena inicial não existe mais. Selecione outra cena.";
        if (!Languages.Contains(item.Language)) return "O idioma não existe mais. Selecione outro idioma.";
        if (checkRevision && Revision != item.Revision) return "O projeto mudou. Revise o roteiro e confirme a nova versão.";
        return null;
    }
}

internal sealed class PlayTestBook
{
    [JsonRequired] public string Format { get; init; } = "somnium-playtests";
    [JsonRequired] public int Version { get; init; } = 1;
    [JsonRequired] public string ProjectId { get; init; } = "";
    [JsonRequired] public List<PlayTestCase> Cases { get; init; } = [];

    public void Validate(PlayTestProject project)
    {
        if (Format != "somnium-playtests" || Version != 1)
            throw new InvalidDataException("Formato ou versão de testes incompatível.");
        if (ProjectId != project.Id) throw new InvalidDataException("Este arquivo pertence a outro projeto.");
        if (Cases == null || Cases.Count is < 1 or > PlayTestFile.MaxCases)
            throw new InvalidDataException("Use entre 1 e 64 cenários por arquivo.");
        int total = 0;
        foreach (var item in Cases)
        {
            if (item == null) throw new InvalidDataException("Cenário vazio no arquivo.");
            item.Validate();
            total += item.Duration;
        }
        if (total > PlayTestFile.MaxTotal) throw new InvalidDataException("A lista de cenários excede 30 minutos.");
    }
}

internal sealed class PlayTestCase
{
    [JsonRequired] public string Name { get; set; } = "";
    [JsonRequired] public string Revision { get; set; } = "";
    [JsonRequired] public string Scene { get; set; } = "";
    [JsonRequired] public string Language { get; set; } = "";
    [JsonRequired] public List<PlayTestStep> Steps { get; set; } = [];
    public PlayTestExpected? Expected { get; set; }
    [JsonIgnore] public int Duration => Steps.Sum(action => action.Duration);
    [JsonIgnore] public PlayTestReport? Report { get; set; }

    public PlayTestCase Duplicate(string name) => new()
    {
        Name = name,
        Revision = Revision,
        Scene = Scene,
        Language = Language,
        Steps = [.. Steps],
        Expected = Expected
    };
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Name) || Name.Length > 96 || Name.Any(char.IsControl) ||
            !PlayTestFile.Identifier(Scene) || !PlayTestFile.Hash(Revision) ||
            string.IsNullOrWhiteSpace(Language) || Language.Length > 48 || Language.Any(char.IsControl))
            throw new InvalidDataException("Nome, cena, revisão ou idioma inválido no cenário.");
        if (Steps == null || Steps.Count > PlayTestFile.MaxSteps)
            throw new InvalidDataException("Quantidade inválida de entradas.");
        int total = 0;
        foreach (var action in Steps)
        {
            if (action == null) throw new InvalidDataException("Entrada ausente.");
            action.Validate();
            total += action.Duration;
            if (total > PlayTestFile.MaxSteps) throw new InvalidDataException("Um cenário aceita até dez minutos.");
        }
        Expected?.Validate();
    }
}

// Uma linha guarda o pacote exato enviado ao simulador. Repetir uma linha repete
// também os toques, os cliques e os deltas de visão daquela linha.
internal sealed record PlayTestStep
{
    [JsonRequired] public int Steps { get; init; } = 1;
    public int Repeat { get; init; } = 1;
    public string[] Held { get; init; } = [];
    public string[] Taps { get; init; } = [];
    public string[] Clicks { get; init; } = [];
    public double[] Look { get; init; } = [0, 0];
    public double[] Pointer { get; init; } = [0, 0];
    public double[] Pad { get; init; } = [0, 0];
    public double[] RightStick { get; init; } = [0, 0];
    public double[] MouseDelta { get; init; } = [0, 0];
    public double[] Scroll { get; init; } = [0, 0];
    public string InputString { get; init; } = "";
    public bool ResetAxes { get; init; }
    public GameInput.Gamepad?[] Gamepads { get; init; } = [];
    public bool TouchSupported { get; init; }
    public GameInput.Contact[] Contacts { get; init; } = [];

    [JsonIgnore] public int Duration => Steps * Repeat;

    internal static bool Pair(double[]? pair, double limit) => pair is { Length: 2 } &&
        pair.All(n => double.IsFinite(n) && Math.Abs(n) <= limit);
    private static bool Buttons(string[]? values) => values != null && values.Length <= 48 &&
        values.All(s => !string.IsNullOrEmpty(s) && s.Length <= 48 &&
            s.All(c => char.IsAsciiLetterOrDigit(c) || c is ':' or '_' or '-')) &&
        values.Distinct(StringComparer.Ordinal).Count() == values.Length;
    public void Validate()
    {
        if (Steps is < 1 or > 8 || Repeat is < 1 or > PlayTestFile.MaxSteps || Duration > PlayTestFile.MaxSteps)
            throw new InvalidDataException("Use de 1 a 8 passos por envio e no máximo 36.000 passos no total.");
        if (!Buttons(Held) || !Buttons(Taps)) throw new InvalidDataException("Tecla inválida ou duplicada na entrada.");
        if (Clicks == null || Clicks.Length > 32 || !Clicks.All(ValidClick))
            throw new InvalidDataException("Alvo inválido. Use o ID de um objeto, $aim ou um alvo gravado.");
        if (!Pair(Pad, 1) || !Pair(RightStick, 1) || !Pair(Pointer, 1) || !Pair(Look, 65536))
            throw new InvalidDataException("Ponteiro e analógicos precisam de dois valores entre −1 e 1. Use deltas de visão finitos.");
        if (!Pair(MouseDelta, 65536) || !Pair(Scroll, 65536) || InputString is not { Length: <= GameInput.TextLimit })
            throw new InvalidDataException("Movimento do mouse, roda ou texto inválido.");
        if (Contacts is not { Length: <= 32 } || Contacts.Any(t => t is not { Valid: true }) ||
            Contacts.Select(t => t.Id).Distinct().Count() != Contacts.Length)
            throw new InvalidDataException("Toque inválido ou repetido na entrada.");
        if (Gamepads is not { Length: <= 8 } || Gamepads.Any(p => p != null &&
            (p.name is not { Length: > 0 and <= 128 } || p.axes is not { Length: <= 32 } || p.buttons is not { Length: <= 64 } ||
            p.axes.Any(n => !double.IsFinite(n) || Math.Abs(n) > 1) || p.buttons.Any(n => !double.IsFinite(n) || n is < 0 or > 1))))
            throw new InvalidDataException("Amostra de controle inválida.");
    }
    private static bool ValidClick(string? id)
    {
        if (id == "$aim" || PlayTestFile.Identifier(id)) return true;
        if (id == null || id.Length > 38 || !id.StartsWith("$slot:", StringComparison.Ordinal)) return false;
        var parts = id.Split(':');
        return parts.Length == 3 && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int n) &&
            n is >= 0 and < 8192 && parts[2].Length == 16 && parts[2].All(char.IsAsciiHexDigit);
    }
    private static string Slot(int index, JsonNode? entity)
    {
        var label = Encoding.UTF8.GetBytes(entity.S("name") + "\0" + entity.S("tag"));
        return "$slot:" + index.ToString(CultureInfo.InvariantCulture) + ":" + Convert.ToHexString(SHA256.HashData(label))[..16];
    }

    internal static PlayTestStep Capture(PlayTestProject source, JsonObject scene, GameInput input, int steps)
    {
        string Target(string id)
        {
            if (id == "$aim" || source.OriginalIds.Contains(id)) return id;
            // Prefabs instanciados recebem novos UUIDs. Usamos a ordem de criação e
            // confirmamos nome e etiqueta antes de tocar no objeto da nova execução.
            var objects = scene.A("entities");
            for (int i = 0; i < objects.Count; ++i)
                if (objects[i].S("id") == id) return Slot(i, objects[i]);
            throw new InvalidDataException("O alvo clicado já saiu da cena.");
        }
        var action = new PlayTestStep
        {
            Steps = steps,
            Held = input.Held.Order(StringComparer.Ordinal).ToArray(),
            Taps = input.Taps.Order(StringComparer.Ordinal).ToArray(),
            Clicks = input.Clicks.Select(Target).ToArray(),
            Pointer = [.. input.Pointer],
            Look = [.. input.Look],
            MouseDelta = [.. input.MouseDelta],
            Scroll = [.. input.Scroll],
            InputString = input.InputString,
            ResetAxes = input.ResetAxes,
            TouchSupported = input.TouchSupported, Contacts = [.. input.Contacts],
            Gamepads = input.Gamepads.Any(p => p != null) ? [.. input.Gamepads] : [],
            Pad = [.. input.Pad],
            RightStick = [.. input.RightStick]
        };
        action.Validate();
        return action;
    }
    internal GameInput ToInput(JsonObject scene)
    {
        var result = new GameInput
        {
            Pointer = [.. Pointer],
            Look = [.. Look],
            MouseDelta = [.. MouseDelta],
            Scroll = [.. Scroll],
            InputString = InputString,
            ResetAxes = ResetAxes,
            TouchSupported = TouchSupported, Contacts = [.. Contacts],
            Gamepads = [.. Gamepads],
            Pad = [.. Pad],
            RightStick = [.. RightStick]
        };
        result.Held.UnionWith(Held);
        result.Taps.UnionWith(Taps);
        foreach (var click in Clicks)
        {
            if (click.StartsWith("$slot:", StringComparison.Ordinal))
            {
                int index = int.Parse(click.Split(':')[1], CultureInfo.InvariantCulture);
                var objects = scene.A("entities");
                if (index < 0 || index >= objects.Count || Slot(index, objects[index]) != click)
                    throw new InvalidDataException("O objeto gerado para um clique não corresponde mais ao original.");
                result.Clicks.Add(objects[index].S("id"));
            }
            else
            {
                if (click != "$aim" && scene.Item("entities", click) == null)
                    throw new InvalidDataException($"Alvo de clique ausente na cena atual — {click}");
                result.Clicks.Add(click);
            }
        }
        return result;
    }
    internal bool SameInput(PlayTestStep other) =>
        Steps == other.Steps && Held.SequenceEqual(other.Held) && Taps.SequenceEqual(other.Taps) &&
        Clicks.SequenceEqual(other.Clicks) && Look.SequenceEqual(other.Look) && Pointer.SequenceEqual(other.Pointer) &&
        InputString == other.InputString && ResetAxes == other.ResetAxes &&
        TouchSupported == other.TouchSupported && Contacts.SequenceEqual(other.Contacts) &&
        MouseDelta.SequenceEqual(other.MouseDelta) && Scroll.SequenceEqual(other.Scroll) &&
        Gamepads.Length == other.Gamepads.Length && Gamepads.Zip(other.Gamepads).All(pair =>
            pair.First == pair.Second || pair.First is { } a && pair.Second is { } b &&
            a.name == b.name && a.axes.SequenceEqual(b.axes) && a.buttons.SequenceEqual(b.buttons)) &&
        Pad.SequenceEqual(other.Pad) && RightStick.SequenceEqual(other.RightStick);

    internal string Describe()
    {
        List<string> parts = [];
        if (Held.Length != 0) parts.Add(string.Join(" + ", Held));
        if (Taps.Length != 0) parts.Add("toque " + string.Join(" + ", Taps));
        if (Clicks.Length != 0) parts.Add("clique " + string.Join(", ", Clicks));
        void PairText(string name, double[] pair)
        {
            if (pair[0] != 0 || pair[1] != 0) parts.Add(FormattableString.Invariant($"{name} ({pair[0]:0.##}, {pair[1]:0.##})"));
        }
        PairText("visão", Look); PairText("ponteiro", Pointer); PairText("analógico E", Pad); PairText("analógico D", RightStick);
        PairText("mouse", MouseDelta); PairText("roda", Scroll);
        if (InputString.Length > 0) parts.Add("texto digitado");
        if (ResetAxes) parts.Add("reiniciar eixos");
        foreach (var pad in Gamepads) if (pad != null) parts.Add(pad.name);
        return parts.Count == 0 ? "Aguardar" : string.Join("   ·   ", parts);
    }
}

internal static class PlayTestFile
{
    internal const int MaxCases = 64, MaxSteps = 36000, MaxTotal = 108000, MaxBytes = 32 * 1024 * 1024;
    internal static bool Identifier(string? text) => text is { Length: > 0 and <= 80 } &&
        text.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
    internal static bool Hash(string? text) => text is { Length: 64 } && text.All(char.IsAsciiHexDigit);

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.General)
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        MaxDepth = 16,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };
    internal static string Digest(Action<Utf8JsonWriter> write)
    {
        using var sha = SHA256.Create();
        using var stream = new CryptoStream(Stream.Null, sha, CryptoStreamMode.Write);
        using (var writer = new Utf8JsonWriter(stream)) write(writer);
        stream.FlushFinalBlock();
        return Convert.ToHexString(sha.Hash!);
    }
    internal static byte[] Export(PlayTestBook book, PlayTestProject project)
    {
        book.Validate(project);
        return Encode(book);
    }
    internal static byte[] Encode<T>(T value)
    {
        var data = JsonSerializer.SerializeToUtf8Bytes(value, Options);
        if (data.Length > MaxBytes) throw new InvalidDataException("O arquivo excede 32 MiB.");
        return data;
    }
    internal static PlayTestBook Import(byte[] data, PlayTestProject project)
    {
        if (data.Length == 0 || data.Length > MaxBytes) throw new InvalidDataException("Arquivo vazio ou maior que 32 MiB.");
        try
        {
            var book = JsonSerializer.Deserialize<PlayTestBook>(data, Options)
                ?? throw new InvalidDataException("Arquivo sem cenários.");
            book.Validate(project);
            return book;
        }
        catch (JsonException ex) { throw new InvalidDataException("Arquivo de testes inválido. " + ex.Message, ex); }
    }
    internal static PlayTestBook Read(string path, PlayTestProject project)
    {
        using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (input.Length is <= 0 or > MaxBytes) throw new InvalidDataException("Arquivo vazio ou maior que 32 MiB.");
        byte[] data = new byte[(int)input.Length];
        input.ReadExactly(data);
        return Import(data, project);
    }
    internal static void Write(string path, byte[] bytes)
    {
        string temp = Path.GetFullPath(path) + "." + Id() + ".tmp";
        try
        {
            using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                output.Write(bytes);
                output.Flush(true);
            }
            File.Move(temp, path, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
