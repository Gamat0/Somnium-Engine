// SPDX-License-Identifier: MIT
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace Somnium;

// Somente os perfis e efeitos com representação no renderizador são criados aqui.
public abstract class ScriptableObject : Object
{
    private protected ScriptableObject() { }
    public override string name { get; set; } = "";
    public static T CreateInstance<T>() where T : ScriptableObject => (T)CreateInstance(typeof(T));
    public static ScriptableObject CreateInstance(Type type) =>
        type == typeof(VolumeProfile) ? new VolumeProfile() : VolumeProfile.Create(type);
}

public abstract class VolumeParameter
{
    private bool enabled;
    internal string Key = "";
    internal Action? Changed;
    private protected VolumeParameter(bool state) => enabled = state;
    public bool overrideState
    {
        get => enabled;
        set { if (value != enabled) { enabled = value; Changed?.Invoke(); } }
    }
    internal abstract void Read(JsonElement row);
    internal abstract void Copy(VolumeParameter source);
    internal abstract void Write(Dictionary<string, object> fields);
    internal virtual bool IsOverridden(JsonElement row, HashSet<string>? channels)
    {
        // Sem máscara, perfis antigos não devem adquirir os novos canais ao serem publicados.
        bool Selected(string key) => channels?.Contains(key) ?? (key is not
            ("lensX" or "lensY" or "lensAxisX" or "lensAxisY" or "lensScale" or "bloomTint" or "grainResponse")
            || row.TryGetProperty(key, out _));
        return Selected(Key) || (this is Vector2Parameter center && Selected(center.YKey));
    }
}

public class VolumeParameter<T> : VolumeParameter
{
    private T current;
    protected VolumeParameter(T value, bool overrideState = false) : base(overrideState) => current = value;
    protected virtual T Normalize(T input) => input;
    public T value
    {
        get => current;
        set => Store(Normalize(value));
    }
    private void Store(T next)
    {
        if (EqualityComparer<T>.Default.Equals(next, current)) return;
        current = next;
        if (overrideState) Changed?.Invoke();
    }
    public void Override(T x)
    {
        // A Unity conserva o valor bruto de Override. Rejeite entradas não finitas
        // e aplique os limites ao publicar a imagem, sem alterar o valor lido no script.
        _ = Normalize(x);
        Store(x);
        overrideState = true;
    }
    public static implicit operator T(VolumeParameter<T> parameter) => parameter.value;
    internal override void Copy(VolumeParameter source)
    {
        current = ((VolumeParameter<T>)source).value;
        overrideState = source.overrideState;
    }
    internal override void Read(JsonElement row)
    {
        if (!row.TryGetProperty(Key, out var field)) return;
        object input = current switch
        {
            float => FloatParameter.Decode(Key, field.GetSingle()),
            Color => Color.FromHex(field.GetString()!),
            TonemappingMode => field.GetSingle() switch { <= 0 => TonemappingMode.None, < .75f => TonemappingMode.Neutral, _ => TonemappingMode.ACES },
            _ => throw new NotSupportedException(Key)
        };
        value = (T)input;
    }
    internal override void Write(Dictionary<string, object> fields)
    {
        switch (Normalize(current))
        {
            case float number: fields[Key] = FloatParameter.Encode(Key, number); break;
            case Color color: fields[Key] = color.ToHex(); break;
            case TonemappingMode mode: fields[Key] = mode switch { TonemappingMode.Neutral => .5f, TonemappingMode.ACES => 1, _ => 0 }; break;
        }
    }
}

public class FloatParameter : VolumeParameter<float>
{
    public FloatParameter(float value, bool overrideState = false) : base(Finite(value), overrideState) { }
    protected static float Finite(float n) => float.IsFinite(n) ? n : throw new ArgumentOutOfRangeException(nameof(n));
    protected override float Normalize(float input) => Finite(input);
    // Mesmas unidades usadas pelo importador de perfis de URP e HDRP.
    private static float Scale(string key) => key switch
    {
        "hue" => 180,
        "contrast" or "saturation" or "temperature" or "whiteTint" or "splitBalance" => 100,
        _ when key.StartsWith("mix", StringComparison.Ordinal) => 100,
        _ => 1
    };
    internal static float Decode(string key, float n) => key switch
    {
        "spread" => (n - .25f) / 3.75f,
        "threshold" => Mathf.LinearToGammaSpace(n),
        _ => n * Scale(key)
    };
    internal static float Encode(string key, float n) => key switch
    {
        "spread" => .25f + 3.75f * n,
        "threshold" => MathF.Min(8, Mathf.GammaToLinearSpace(MathF.Min(3, n))),
        _ => n / Scale(key)
    };
}

public sealed class MinFloatParameter : FloatParameter
{
    public readonly float min;
    public MinFloatParameter(float value, float min, bool overrideState = false)
        : base(Math.Max(value, Finite(min)), overrideState) => this.min = min;
    protected override float Normalize(float input) => Math.Max(min, Finite(input));
}

public sealed class ClampedFloatParameter : FloatParameter
{
    public readonly float min, max;
    public ClampedFloatParameter(float value, float min, float max, bool overrideState = false)
        : base(Math.Clamp(value, Finite(min), Finite(max)), overrideState) { this.min = min; this.max = max; }
    protected override float Normalize(float input) => Math.Clamp(Finite(input), min, max);
}

public sealed class ColorParameter(Color value, bool overrideState = false) : VolumeParameter<Color>(value, overrideState)
{
    protected override Color Normalize(Color input)
    {
        for (int i = 0; i < 4; i++)
            if (!float.IsFinite(input[i])) throw new ArgumentOutOfRangeException(nameof(input));
        return input;
    }
}

public sealed class Vector2Parameter(Vector2 value, bool overrideState = false) : VolumeParameter<Vector2>(value, overrideState)
{
    internal string YKey { get; init; } = "";
    protected override Vector2 Normalize(Vector2 input) =>
        float.IsFinite(input.x) && float.IsFinite(input.y) ? input : throw new ArgumentOutOfRangeException(nameof(input));
    internal override void Read(JsonElement row) => this.value = new(
        row.TryGetProperty(Key, out var x) ? x.GetSingle() : this.value.x,
        row.TryGetProperty(YKey, out var y) ? 1 - y.GetSingle() : this.value.y);
    internal override void Write(Dictionary<string, object> fields)
    {
        fields[Key] = Mathf.Clamp01(this.value.x);
        fields[YKey] = 1 - Mathf.Clamp01(this.value.y);
    }
}

public sealed class Vector4Parameter : VolumeParameter<Vector4>
{
    private const string Channels = "RGBW";
    public Vector4Parameter(Vector4 value, bool overrideState = false) : base(Checked(value), overrideState) { }
    private static Vector4 Checked(Vector4 input)
    {
        for (int i = 0; i < 4; ++i)
            if (!float.IsFinite(input[i])) throw new ArgumentOutOfRangeException(nameof(input));
        return input;
    }
    protected override Vector4 Normalize(Vector4 input) => Checked(input);

    internal override bool IsOverridden(JsonElement row, HashSet<string>? channels)
    {
        // Uma única marca representa o vetor todo. Sem máscara, só contam canais presentes.
        foreach (char suffix in Channels)
        {
            string key = Key + suffix;
            if (channels?.Contains(key) ?? row.TryGetProperty(key, out _)) return true;
        }
        return false;
    }
    internal override void Read(JsonElement row)
    {
        var vector = value;
        for (int i = 0; i < Channels.Length; ++i)
            if (row.TryGetProperty(Key + Channels[i], out var field)) vector[i] = field.GetSingle();
        value = vector;
    }
    internal override void Write(Dictionary<string, object> fields)
    {
        for (int i = 0; i < Channels.Length; ++i)
            fields[Key + Channels[i]] = i == 3 ? Math.Clamp(value.w, -1f, 1f) : Math.Clamp(value[i], 0f, 2f);
    }
}

public enum TonemappingMode { None, Neutral, ACES }
public sealed class TonemappingModeParameter(TonemappingMode value, bool overrideState = false)
    : VolumeParameter<TonemappingMode>(value, overrideState);

public interface IPostProcessComponent { bool IsActive(); }

public abstract class VolumeComponent : ScriptableObject, IPostProcessComponent
{
    private readonly List<VolumeParameter> list = [];
    private bool on = true, batching;
    internal Action? Changed;
    public string displayName => GetType().Name;
    public ReadOnlyCollection<VolumeParameter> parameters { get; }
    private protected VolumeComponent() { name = displayName; parameters = list.AsReadOnly(); }
    public bool active
    {
        get => on;
        set { if (value != on) { on = value; Changed?.Invoke(); } }
    }
    public virtual bool IsActive() => active && AnyPropertiesIsOverridden();
    public bool AnyPropertiesIsOverridden() => list.Any(p => p.overrideState);
    public void SetAllOverridesTo(bool state)
    {
        batching = true;
        foreach (var p in list) p.overrideState = state;
        batching = false;
        Changed?.Invoke();
    }
    private protected T Bind<T>(string key, T field) where T : VolumeParameter
    {
        field.Key = key;
        field.Changed = () => { if (!batching) Changed?.Invoke(); };
        list.Add(field);
        return field;
    }
    private protected ClampedFloatParameter Range(string key, float min = 0, float max = 1, float initial = 0) =>
        Bind(key, new ClampedFloatParameter(initial, min, max));
}

public sealed class Bloom : VolumeComponent
{
    public readonly MinFloatParameter intensity, threshold;
    public readonly ClampedFloatParameter scatter;
    public readonly ColorParameter tint;
    public Bloom()
    {
        intensity = Bind("bloom", new MinFloatParameter(0, 0));
        threshold = Bind("threshold", new MinFloatParameter(.9f, 0));
        scatter = Range("spread", initial: .7f);
        tint = Bind("bloomTint", new ColorParameter(Color.white));
    }
    public override bool IsActive() => active && intensity.value > 0;
}

public sealed class Vignette : VolumeComponent
{
    public readonly ClampedFloatParameter intensity, smoothness;
    public readonly ColorParameter color;
    public readonly Vector2Parameter center;
    public Vignette()
    {
        intensity = Range("vignette");
        smoothness = Range("vignetteSmoothness", .01f, 1, .2f);
        center = Bind("vignetteX", new Vector2Parameter(new(.5f, .5f)) { YKey = "vignetteY" });
        color = Bind("vignetteColor", new ColorParameter(Color.black));
    }
    public override bool IsActive() => active && intensity.value > 0;
}

public sealed class ColorAdjustments : VolumeComponent
{
    public readonly FloatParameter postExposure;
    public readonly ClampedFloatParameter contrast, hueShift, saturation;
    public readonly ColorParameter colorFilter;
    public ColorAdjustments()
    {
        postExposure = Bind("exposure", new FloatParameter(0));
        contrast = Range("contrast", -100, 100);
        hueShift = Range("hue", -180, 180);
        saturation = Range("saturation", -100, 100);
        colorFilter = Bind("tint", new ColorParameter(Color.white));
    }
    public override bool IsActive() => active && (postExposure.value != 0 || contrast.value != 0 ||
        hueShift.value != 0 || saturation.value != 0 || colorFilter.value != Color.white);
}

public sealed class WhiteBalance : VolumeComponent
{
    public readonly ClampedFloatParameter temperature, tint;
    public WhiteBalance()
    {
        temperature = Range("temperature", -100, 100);
        tint = Range("whiteTint", -100, 100);
    }
    public override bool IsActive() => active && (temperature.value != 0 || tint.value != 0);
}

public sealed class ChannelMixer : VolumeComponent
{
    public readonly ClampedFloatParameter redOutRedIn, redOutGreenIn, redOutBlueIn;
    public readonly ClampedFloatParameter greenOutRedIn, greenOutGreenIn, greenOutBlueIn;
    public readonly ClampedFloatParameter blueOutRedIn, blueOutGreenIn, blueOutBlueIn;
    public ChannelMixer()
    {
        redOutRedIn = Range("mixRR", -200, 200, 100);
        redOutGreenIn = Range("mixRG", -200, 200);
        redOutBlueIn = Range("mixRB", -200, 200);
        greenOutRedIn = Range("mixGR", -200, 200);
        greenOutGreenIn = Range("mixGG", -200, 200, 100);
        greenOutBlueIn = Range("mixGB", -200, 200);
        blueOutRedIn = Range("mixBR", -200, 200);
        blueOutGreenIn = Range("mixBG", -200, 200);
        blueOutBlueIn = Range("mixBB", -200, 200, 100);
    }
    public override bool IsActive() => active && parameters.Cast<ClampedFloatParameter>()
        .Any(p => p.value != (p.Key[3] == p.Key[4] ? 100 : 0));
}

public sealed class LiftGammaGain : VolumeComponent
{
    private static readonly Vector4 Neutral = new(1, 1, 1, 0);
    public readonly Vector4Parameter lift, gamma, gain;
    public LiftGammaGain()
    {
        lift = Bind("lift", new Vector4Parameter(Neutral));
        gamma = Bind("gamma", new Vector4Parameter(Neutral));
        gain = Bind("gain", new Vector4Parameter(Neutral));
    }
    public override bool IsActive() => active && (lift.value != Neutral || gamma.value != Neutral || gain.value != Neutral);
}

public sealed class SplitToning : VolumeComponent
{
    public readonly ColorParameter shadows, highlights;
    public readonly ClampedFloatParameter balance;
    public SplitToning()
    {
        shadows = Bind("splitShadows", new ColorParameter(Color.gray));
        highlights = Bind("splitHighlights", new ColorParameter(Color.gray));
        balance = Range("splitBalance", -100, 100);
    }
    public override bool IsActive() => active && (shadows.value.ToHex() != "#808080" || highlights.value.ToHex() != "#808080");
}

public sealed class ChromaticAberration : VolumeComponent
{
    public readonly ClampedFloatParameter intensity;
    public ChromaticAberration() => intensity = Range("fringe");
    public override bool IsActive() => active && intensity.value > 0;
}
public sealed class FilmGrain : VolumeComponent
{
    public readonly ClampedFloatParameter intensity, response;
    public FilmGrain()
    {
        intensity = Range("grain");
        response = Range("grainResponse", initial: .8f);
    }
    public override bool IsActive() => active && intensity.value > 0;
}
public sealed class LensDistortion : VolumeComponent
{
    public readonly ClampedFloatParameter intensity, xMultiplier, yMultiplier, scale;
    public readonly Vector2Parameter center;
    public LensDistortion()
    {
        intensity = Range("distortion", -1);
        xMultiplier = Range("lensAxisX", initial: 1);
        yMultiplier = Range("lensAxisY", initial: 1);
        center = Bind("lensX", new Vector2Parameter(new(.5f, .5f)) { YKey = "lensY" });
        scale = Range("lensScale", .01f, 5, 1);
    }
    public override bool IsActive() => active && intensity.value != 0 && (xMultiplier.value > 0 || yMultiplier.value > 0);
}
public sealed class Tonemapping : VolumeComponent
{
    public readonly TonemappingModeParameter mode;
    public Tonemapping() => mode = Bind("filmic", new TonemappingModeParameter(TonemappingMode.None));
    public override bool IsActive() => active && mode.value != TonemappingMode.None;
}

public sealed class VolumeProfile : ScriptableObject
{
    private static readonly Dictionary<Type, Func<VolumeComponent>> Factories = new()
    {
        [typeof(Bloom)] = () => new Bloom(),
        [typeof(Vignette)] = () => new Vignette(),
        [typeof(ColorAdjustments)] = () => new ColorAdjustments(),
        [typeof(WhiteBalance)] = () => new WhiteBalance(),
        [typeof(ChannelMixer)] = () => new ChannelMixer(),
        [typeof(LiftGammaGain)] = () => new LiftGammaGain(),
        [typeof(SplitToning)] = () => new SplitToning(),
        [typeof(ChromaticAberration)] = () => new ChromaticAberration(),
        [typeof(FilmGrain)] = () => new FilmGrain(),
        [typeof(LensDistortion)] = () => new LensDistortion(),
        [typeof(Tonemapping)] = () => new Tonemapping()
    };
    private readonly List<VolumeComponent> items = [];
    internal event Action? Changed;
    public ReadOnlyCollection<VolumeComponent> components { get; }

    public VolumeProfile() => components = items.AsReadOnly();
    internal static VolumeComponent Create(Type type) =>
        Factories.TryGetValue(type, out var factory) ? factory() : throw new NotSupportedException(type.Name);
    private void Notify() => Changed?.Invoke();
    private void Include(VolumeComponent effect)
    {
        effect.Changed = Notify;
        items.Add(effect);
    }
    public bool Has<T>() where T : VolumeComponent => Has(typeof(T));
    public bool Has(Type type) => items.Any(value => value.GetType() == type);
    public bool TryGet<T>([NotNullWhen(true)] out T? component) where T : VolumeComponent =>
        TryGet(typeof(T), out component);
    public bool TryGet<T>(Type type, [NotNullWhen(true)] out T? component) where T : VolumeComponent =>
        (component = items.Find(item => item.GetType() == type) as T) != null;
    public VolumeComponent Add(Type type, bool overrides = false)
    {
        if (Has(type)) throw new InvalidOperationException("Efeito já presente no perfil. " + type.Name);
        var effect = Create(type);
        effect.SetAllOverridesTo(overrides);
        Include(effect);
        Notify();
        return effect;
    }
    public T Add<T>(bool overrides = false) where T : VolumeComponent => (T)Add(typeof(T), overrides);
    public void Remove<T>() where T : VolumeComponent => Remove(typeof(T));
    public void Remove(Type type)
    {
        int index = items.FindIndex(item => item.GetType() == type);
        if (index < 0) return;
        items[index].Changed = null;
        items.RemoveAt(index);
        Notify();
    }
    internal VolumeProfile Duplicate()
    {
        var copy = new VolumeProfile { name = name };
        foreach (var original in items)
        {
            var effect = Create(original.GetType());
            effect.active = original.active;
            for (int i = 0; i < effect.parameters.Count; ++i) effect.parameters[i].Copy(original.parameters[i]);
            copy.Include(effect);
        }
        return copy;
    }
    internal static VolumeProfile Read(string json)
    {
        var profile = new VolumeProfile();
        using var data = JsonDocument.Parse(json);
        var row = data.RootElement;
        if (row.TryGetProperty("name", out var label)) profile.name = label.GetString() ?? "";
        HashSet<string>? Names(string key) => row.TryGetProperty(key, out var list)
            ? list.EnumerateArray().Select(item => item.GetString()!).ToHashSet(StringComparer.Ordinal) : null;
        var effects = Names("effects");
        var channels = Names("overrides");
        foreach (var (type, create) in Factories)
        {
            var effect = create();
            foreach (var param in effect.parameters)
            {
                param.Read(row);
                param.overrideState = param.IsOverridden(row, channels);
            }
            // Perfis antigos sem lista de efeitos usam seus canais ativos.
            bool present = effects?.Contains(type.Name) == true ||
                ((effects == null || channels != null) && effect.AnyPropertiesIsOverridden());
            if (present) profile.Include(effect);
        }
        return profile;
    }
    internal string Encode()
    {
        var fields = new Dictionary<string, object>();
        foreach (var effect in items)
            if (effect.active)
                foreach (var param in effect.parameters)
                    if (param.overrideState) param.Write(fields);
        return JsonSerializer.Serialize(new { effects = items.Select(item => item.GetType().Name).ToArray(), fields });
    }
}

public sealed class Volume : Component
{
    internal Volume(GameObject owner) : base(owner) { }
    private float Read(string key) => (float)Host.Number(gameObject.Send("unity:volume", key));
    private void Write(string key, float number) => gameObject.Send("unity:setVolume", key, number);
    public bool enabled { get => Read("enabled") != 0; set => Write("enabled", value ? 1 : 0); }
    public bool isActiveAndEnabled => enabled && gameObject.activeInHierarchy;
    public bool isGlobal { get => Read("global") != 0; set => Write("global", value ? 1 : 0); }
    public float weight { get => Read("weight"); set => Write("weight", value); }
    public float blendDistance { get => Read("falloff"); set => Write("falloff", value); }
    public float priority { get => Read("priority"); set => Write("priority", value); }
    public bool HasInstantiatedProfile() => instance != null;
    private VolumeProfile? shared, instance, bound;
    private string? lastSent;
    private void Bind(VolumeProfile source, bool publish)
    {
        if (ReferenceEquals(bound, source)) return;
        if (bound != null) bound.Changed -= Publish;
        bound = source;
        bound.Changed += Publish;
        if (publish) Publish();
    }
    private void Publish()
    {
        if (gameObject.Removed)
        {
            if (bound != null) bound.Changed -= Publish;
            return;
        }
        string json = bound!.Encode();
        if (json == lastSent) return;
        gameObject.Send("unity:setVolume", "profile:" + json);
        lastSent = json;
    }
    [AllowNull]
    public VolumeProfile sharedProfile
    {
        get
        {
            if (shared == null)
            {
                shared = VolumeProfile.Read(gameObject.Send("unity:volume", "profile"));
                if (instance == null) Bind(shared, false);
            }
            return shared;
        }
        set
        {
            shared = value ?? new VolumeProfile();
            if (instance == null) Bind(shared, true);
        }
    }
    [AllowNull]
    public VolumeProfile profile
    {
        get
        {
            if (instance == null)
            {
                instance = sharedProfile.Duplicate();
                Bind(instance, false);
            }
            return instance;
        }
        set
        {
            // Guarde o perfil de origem antes da primeira troca em execução.
            _ = sharedProfile;
            instance = value;
            Bind(instance ?? sharedProfile, true);
        }
    }
}
