// SPDX-License-Identifier: MIT
namespace Somnium;

public enum FogMode { Linear = 1, Exponential = 2, ExponentialSquared = 3 }

public static class RenderSettings
{
    private static float Read(string name) => (float)Host.Number(Host.Send("unity:environment", name));
    private static Color ReadColor(string name) => Color.FromHex(Host.Send("unity:environment", name));
    private static void Write(string name, float n) => Host.Send("unity:setEnvironment", name, x: n);
    private static void Write(string name, Color c) => Host.Send("unity:setEnvironment", name, c.ToHex());
    public static Light? sun
    {
        get => Runtime.Reference(Host.Send("unity:environment", "sun"))?.GetComponent<Light>();
        set
        {
            if (value != null && value.type != LightType.Directional)
                throw new ArgumentException("O sol deve ser uma luz direcional.", nameof(value));
            Host.Send("unity:setEnvironment", "sun", value?.gameObject.id ?? "");
        }
    }
    public static bool fog { get => Read("fog") != 0; set => Write("fog", value ? 1 : 0); }
    public static FogMode fogMode { get => (FogMode)Read("mode"); set => Write("mode", (float)value); }
    public static float fogDensity { get => Read("density"); set => Write("density", value); }
    public static float fogStartDistance { get => Read("start"); set => Write("start", value); }
    public static float fogEndDistance { get => Read("end"); set => Write("end", value); }
    public static Color fogColor { get => ReadColor("fogColor"); set => Write("fogColor", value); }
    public static Color ambientLight { get => ReadColor("ambient"); set => Write("ambient", value); }
    public static Color ambientSkyColor { get => ReadColor("sky"); set => Write("sky", value); }
    public static Color ambientGroundColor { get => ReadColor("ground"); set => Write("ground", value); }
    public static float ambientIntensity { get => Read("power"); set => Write("power", value); }
}

public struct LayerMask
{
    public int value { readonly get; set; }
    public static implicit operator int(LayerMask mask) => mask.value;
    public static implicit operator LayerMask(int intVal) => new() { value = intVal };
    public static string LayerToName(int layer) => Host.Send("unity:layerName", x: layer);
    public static int NameToLayer(string layerName) =>
        (int)Host.Number(Host.Send("unity:layerIndex", text: layerName));
    public static int GetMask(params string[] layerNames)
    {
        ArgumentNullException.ThrowIfNull(layerNames);
        int mask = 0;
        foreach (var name in layerNames)
        {
            int layer = NameToLayer(name);
            if (layer >= 0) mask |= 1 << layer;
        }
        return mask;
    }
}

public sealed partial class GameObject
{
    public int layer
    {
        get => (int)Host.Number(Send("unity:layer"));
        set
        {
            if ((uint)value > 15) throw new ArgumentOutOfRangeException(nameof(value), "Escolha uma camada de 0 a 15.");
            Send("unity:setLayer", x: value);
        }
    }
}

public enum LightType { Spot, Directional, Point, Ambient, Global2D, Spot2D }
public enum LightShadows { None, Hard, Soft }
public partial class Light
{
    internal float Read(string name) => (float)Host.Number(gameObject.Send("unity:light", name));
    internal void Write(string name, float n)
    {
        if (float.IsFinite(n)) gameObject.Send("unity:setLight", name, n);
    }

    public bool enabled { get => Read("enabled") != 0; set => Write("enabled", value ? 1 : 0); }
    public LightType type
    {
        get => (LightType)Read("type");
        set
        {
            if ((uint)value > (uint)LightType.Spot2D) return;
            Write("type", (float)value);
            if ((this is Light2D) != (value is LightType.Global2D or LightType.Spot2D)) gameObject.RefreshLight();
        }
    }
    public float range { get => Read("range"); set => Write("range", value); }
    public float spotAngle { get => Read("spotAngle"); set => Write("spotAngle", value); }
    public float shadowStrength { get => Read("shadowStrength"); set => Write("shadowStrength", value); }
    public float innerSpotAngle { get => Read("innerSpotAngle"); set => Write("innerSpotAngle", value); }
    public LightShadows shadows
    {
        get => (LightShadows)(int)Read("shadows");
        set
        {
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            Write("shadows", (int)value);
        }
    }
    public Color color
    {
        get => Color.FromHex(gameObject.Send("unity:light", "color"));
        set => gameObject.Send("unity:setLight", value.ToHex());
    }
}
