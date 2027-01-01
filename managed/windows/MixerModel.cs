// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed class MixerModel : IDisposable
{
    internal sealed record ClipOption(string Key, string Label, bool Imported)
    {
        public override string ToString() => Label;
    }

    internal sealed class Source(JsonObject entity, JsonArray location, bool active)
    {
        public JsonObject Entity => entity;
        public string Id => entity.S("id");
        public string Name => entity.S("name");
        public JsonObject Sound => entity["sound"]!.AsObject();
        public double Volume => Sound.N("volume");
        public bool Playable => Sound.S("asset") != "" || Sound.S("tone") != "none";
        public JsonArray Location => location;
        public bool Active => active;
        public bool Solo, Muted;
    }

    readonly NativeAudio audio = new();
    readonly JsonObject original;
    readonly Dictionary<string, JsonObject> objects;
    readonly JsonArray listener;
    readonly Dictionary<string, ClipOption> assets = [], effects = [];
    public JsonObject Draft { get; }
    public JsonObject Scene { get; }
    public string ListenerName { get; }
    public List<ClipOption> Clips { get; } = [];
    public List<Source> Sources { get; } = [];
    public bool Changed => !JsonNode.DeepEquals(original, Draft);
    public bool Paused { get; private set; }
    public string? Failure => audio.PreviewFailure;
    public int SoloCount { get; private set; }
    public double Master
    {
        get => Draft.N("volume");
        set { Draft["volume"] = audio.Volume = Math.Clamp(value, 0, 1); }
    }

    static JsonArray Position(JsonObject? entity)
    {
        var p = entity.A("position");
        double Axis(int i) => p.Count > i && double.TryParse(p[i]?.ToString(), NumberStyles.Float,
            CultureInfo.InvariantCulture, out var n) && double.IsFinite(n) ? n : 0;
        return new JsonArray(Axis(0), Axis(1), Axis(2));
    }

    bool Active(JsonObject entity)
    {
        JsonObject? item = entity;
        for (int i = 0; i < objects.Count; i++)
        {
            if (item == null || !item.B("active")) return false;
            if (item.S("parent") == "") return true;
            if (!objects.TryGetValue(item.S("parent"), out item)) return false;
        }
        return false;
    }

    public MixerModel(JsonObject project, string sceneId, bool silent)
    {
        original = project;
        Draft = project.DeepClone().AsObject();
        Scene = Draft.Item("scenes", sceneId) ?? throw new InvalidDataException("Cena ausente.");
        objects = Scene.Objects("entities").ToDictionary(o => o.S("id"));
        foreach (var (key, title) in new[]
        {
            ("none", "Sem clipe"), ("chime", "Efeito    ·    Sino"), ("tap", "Efeito    ·    Toque"),
            ("error", "Efeito    ·    Erro"), ("jump", "Efeito    ·    Salto")
        })
        {
            var option = new ClipOption(key, title, false);
            effects.Add(key, option);
            Clips.Add(option);
        }
        foreach (var media in Draft.Objects("assets").Where(a => a.S("kind") == "audio").OrderBy(a => a.S("name")))
        {
            var option = new ClipOption(media.S("id"), media.S("name"), true);
            assets.Add(option.Key, option);
            Clips.Add(option);
        }
        foreach (var entity in objects.Values.Where(e => e["sound"] is JsonObject))
            Sources.Add(new Source(entity, Position(entity), Active(entity)));

        var receiver = objects.Values.FirstOrDefault(o => o["controller"] != null && Active(o)) ??
            Scene.Item("entities", Scene.S("camera")) ?? objects.Values.FirstOrDefault(o => o["camera"] != null);
        listener = Position(receiver);
        ListenerName = receiver.S("name", "Origem da cena");
        audio.Muted = silent;
        audio.Open(Draft);
    }

    public IEnumerable<JsonObject> Candidates => objects.Values.Where(e => e["sound"] == null);
    public Source Add(string entity)
    {
        if (!objects.TryGetValue(entity, out var objectData) || objectData["sound"] != null)
            throw new InvalidDataException("Escolha um objeto sem fonte de áudio.");
        objectData["sound"] = new JsonObject
        {
            ["asset"] = "",
            ["volume"] = .5,
            ["tone"] = "chime",
            ["spatial"] = false,
            ["loop"] = false,
            ["autoplay"] = false
        };
        var source = new Source(objectData, Position(objectData), Active(objectData));
        Sources.Add(source);
        return source;
    }

    public ClipOption? Clip(Source source) => source.Sound.S("asset") == "" ?
        effects.GetValueOrDefault(source.Sound.S("tone")) : assets.GetValueOrDefault(source.Sound.S("asset"));

    public void Assign(Source source, ClipOption clip)
    {
        if (!Clips.Contains(clip)) throw new InvalidDataException("Escolha um clipe do projeto.");
        if (ReferenceEquals(Clip(source), clip)) return;
        Stop(source);
        source.Sound["asset"] = clip.Imported ? clip.Key : "";
        if (!clip.Imported)
        {
            source.Sound["tone"] = clip.Key;
            source.Sound["loop"] = false;
        }
    }

    public void SetOption(Source source, string key, bool enabled)
    {
        if (key is not ("loop" or "autoplay" or "spatial")) throw new InvalidDataException("Opção de áudio desconhecida.");
        if (key == "loop")
        {
            if (enabled && Clip(source)?.Imported != true) throw new InvalidDataException("A repetição requer um clipe WAV.");
            Stop(source);
        }
        source.Sound[key] = enabled;
        if (key == "spatial") Adjust(source);
    }

    public NativeAudio.Waveform? Waveform(Source source) => audio.PreviewWaveform(source.Sound);
    public Dictionary<string, NativeAudio.Meter> Meters() => audio.PreviewMeters();
    public bool Audible(Source source) => !source.Muted && (SoloCount == 0 || source.Solo);

    public void SetVolume(Source source, double volume)
    {
        source.Sound["volume"] = Math.Clamp(volume, 0, 1);
        Adjust(source);
    }

    void Adjust(Source s) => audio.PreviewGain(s.Id, s.Sound.B("spatial"), s.Location, listener,
        Audible(s) ? s.Volume : 0);

    public void ToggleMute(Source source)
    {
        source.Muted = !source.Muted;
        Adjust(source);
    }

    public void ToggleSolo(Source source)
    {
        source.Solo = !source.Solo;
        SoloCount += source.Solo ? 1 : -1;
        RefreshPlaying();
    }

    void RefreshPlaying()
    {
        var playing = Meters();
        foreach (var s in Sources)
            if (playing.ContainsKey(s.Id)) Adjust(s);
    }

    public void ClearListening()
    {
        foreach (var s in Sources) s.Muted = s.Solo = false;
        SoloCount = 0;
        RefreshPlaying();
    }

    public void Play(Source source)
    {
        if (!audio.PreviewPlay(source.Id, source.Sound, source.Location, listener, Audible(source) ? source.Volume : 0))
            throw new InvalidDataException("Escolha um clipe ou efeito para a fonte.");
        if (Paused) Pause(false);
    }

    public int PlayAll()
    {
        var group = Sources.Where(s => s.Active && s.Playable).ToList();
        var audible = group.Where(Audible).ToList();
        if (audible.Count > 64)
            throw new InvalidDataException("A pré-escuta aceita 64 fontes. Use Solo para isolar um grupo.");
        if (audible.Count == 0) throw new InvalidDataException("Nenhuma fonte ativa e audível para reproduzir.");
        // Sempre que houver vagas, as faixas silenciadas também avançam no tempo.
        // Assim retirar o solo no meio da pré-escuta mantém a sincronização.
        var selected = group.Count <= 64 ? group : audible;
        // Decodifique antes de parar a pré-escuta anterior. Se um arquivo for
        // incompatível, nenhuma voz do novo grupo terá sido iniciada.
        foreach (var s in selected) Waveform(s);
        Stop();
        audio.Pause(true);
        try { foreach (var s in selected) Play(s); }
        catch { Stop(); throw; }
        finally { audio.Pause(false); }
        return audible.Count;
    }

    public void Seek(Source source, double progress) => audio.PreviewSeek(source.Id, progress);
    public void Pause(bool pause) { audio.Pause(pause); Paused = pause; }
    public void Stop(Source? s = null)
    {
        audio.Stop(s?.Id, false);
        if (Paused && (s == null || Meters().Count == 0)) Pause(false);
    }

    public bool SilentStep(Span<short> buffer) => audio.MixSilently(buffer);

    public static void Apply(JsonObject accepted, JsonObject project, JsonObject scene)
    {
        var edited = accepted.Item("scenes", scene.S("id")) ?? throw new InvalidDataException("Cena ausente.");
        var entities = scene.Objects("entities").ToDictionary(e => e.S("id"));
        project["volume"] = accepted["volume"]!.DeepClone();
        foreach (var e in edited.Objects("entities"))
        {
            if (e["sound"] == null || !entities.TryGetValue(e.S("id"), out var target)) continue;
            if (!JsonNode.DeepEquals(e["sound"], target["sound"])) target["sound"] = e["sound"]!.DeepClone();
        }
    }

    public void Dispose() => audio.Dispose();
}
