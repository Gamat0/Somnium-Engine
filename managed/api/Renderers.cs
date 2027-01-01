// SPDX-License-Identifier: MIT
namespace Somnium;

// Os IDs são locais à execução. Vários nomes de pipelines diferentes
// apontam para o mesmo campo da superfície da Somnium.
public static class Shader
{
    internal static readonly string[] Names =
    [
        "_Color", "_BaseColor", "_UnlitColor", "_EmissionColor", "_EmissiveColor",
        "_Metallic", "_Glossiness", "_Smoothness", "_OcclusionStrength", "_BumpScale", "_NormalScale",
        "_Cutoff", "_AlphaCutoff", "_AlphaClipThreshold",
        "_MainTex", "_BaseMap", "_BaseColorMap", "_UnlitColorMap",
        "_MainTex_ST", "_BaseMap_ST", "_BaseColorMap_ST", "_UnlitColorMap_ST"
    ];

    public static int PropertyToID(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        int index = Array.IndexOf(Names, name);
        return index >= 0 ? index + 1 : StringComparer.Ordinal.GetHashCode(name) | int.MinValue;
    }

    internal static string Name(int id) => id > 0 && id <= Names.Length ? Names[id - 1] :
        throw new ArgumentException("Propriedade ausente na superfície da Somnium.", nameof(id));
}

// As alterações pertencem à instância. O arquivo e outros objetos que
// usavam o mesmo material da biblioteca continuam intactos.
public sealed class Material
{
    private readonly Renderer owner;
    internal Material(Renderer owner) => this.owner = owner;
    public Color color { get => owner.color; set => owner.color = value; }

    public bool HasProperty(string name) => Array.IndexOf(Shader.Names, name) >= 0;
    public bool HasProperty(int nameID) => nameID > 0 && nameID <= Shader.Names.Length;
    internal static bool IsColor(string name) => name is "_Color" or "_BaseColor" or "_UnlitColor" or "_EmissionColor" or "_EmissiveColor";
    internal static bool IsTransform(string name) => name is "_MainTex_ST" or "_BaseMap_ST" or "_BaseColorMap_ST" or "_UnlitColorMap_ST";
    public bool HasColor(string name) => IsColor(name);
    public bool HasColor(int nameID) => HasProperty(nameID) && HasColor(Shader.Name(nameID));
    public bool HasVector(string name) => IsColor(name) || IsTransform(name);
    public bool HasVector(int nameID) => HasProperty(nameID) && HasVector(Shader.Name(nameID));
    public bool HasTexture(string name) => name is "_MainTex" or "_BaseMap" or "_BaseColorMap" or "_UnlitColorMap";
    public bool HasTexture(int nameID) => HasProperty(nameID) && HasTexture(Shader.Name(nameID));
    public bool HasFloat(string name) => Field(name) != null;
    public bool HasFloat(int nameID) => HasProperty(nameID) && HasFloat(Shader.Name(nameID));

    private float Number(string field) => (float)Host.Number(owner.gameObject.Send("surface", field));
    internal static string? Field(string name) => name switch
    {
        "_Metallic" => "metalness",
        "_Glossiness" or "_Smoothness" => "roughness",
        "_OcclusionStrength" => "occlusionStrength",
        "_BumpScale" or "_NormalScale" => "normalScale",
        "_Cutoff" or "_AlphaCutoff" or "_AlphaClipThreshold" => "alphaCut",
        _ => null
    };
    private static string NumberField(string name) => Field(name) ??
        throw new ArgumentException("Propriedade numérica não suportada. " + name, nameof(name));
    public float GetFloat(string name)
    {
        var field = NumberField(name);
        float value = Number(field);
        return field == "roughness" ? 1 - value : value;
    }
    public float GetFloat(int nameID) => GetFloat(Shader.Name(nameID));
    public void SetFloat(int nameID, float value) => SetFloat(Shader.Name(nameID), value);
    public void SetFloat(string name, float value)
    {
        if (!float.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
        var field = NumberField(name);
        owner.gameObject.Send("setSurface", field, field == "roughness" ? 1 - value : value);
    }

    public Color GetColor(int nameID) => GetColor(Shader.Name(nameID));
    public Color GetColor(string name)
    {
        if (!HasColor(name)) throw new ArgumentException("Cor não suportada. " + name, nameof(name));
        if (name is not ("_EmissionColor" or "_EmissiveColor")) return color;
        Color hdr = Color.FromHex(owner.gameObject.Send("surface", "emission")).linear * Number("emissionIntensity");
        hdr.a = 1;
        return hdr;
    }
    public void SetColor(int nameID, Color value) => SetColor(Shader.Name(nameID), value);
    public void SetColor(string name, Color value)
    {
        if (!HasColor(name)) throw new ArgumentException("Cor não suportada. " + name, nameof(name));
        for (int k = 0; k < 4; ++k)
            if (!float.IsFinite(value[k])) throw new ArgumentOutOfRangeException(nameof(value));
        if (name is "_EmissionColor" or "_EmissiveColor")
        {
            float gain = MathF.Max(1, value.maxColorComponent);
            owner.gameObject.Send("setEmission", (value / gain).gamma.ToHex(), MathF.Min(65504, gain));
        }
        else color = value;
    }
    public Vector2 mainTextureScale
    {
        get => GetTextureScale("_MainTex");
        set => SetTextureScale("_MainTex", value);
    }
    public Vector2 mainTextureOffset
    {
        get => GetTextureOffset("_MainTex");
        set => SetTextureOffset("_MainTex", value);
    }
    private void CheckTexture(string name)
    {
        if (!HasTexture(name)) throw new ArgumentException("Textura não suportada. " + name, nameof(name));
    }
    private Vector2 ReadUV(string name, string field)
    {
        CheckTexture(name);
        var v = Host.Vector(owner.gameObject.Send("surfaceUV", field));
        return new(v.x, v.y);
    }
    private void WriteUV(string name, string field, Vector2 value)
    {
        CheckTexture(name);
        owner.gameObject.Send("setSurfaceUV", field, value.x, value.y);
    }
    public Vector2 GetTextureScale(string name) => ReadUV(name, "scale");
    public Vector2 GetTextureScale(int nameID) => GetTextureScale(Shader.Name(nameID));
    public Vector2 GetTextureOffset(string name) => ReadUV(name, "offset");
    public Vector2 GetTextureOffset(int nameID) => GetTextureOffset(Shader.Name(nameID));
    public void SetTextureScale(string name, Vector2 value) => WriteUV(name, "scale", value);
    public void SetTextureScale(int nameID, Vector2 value) => SetTextureScale(Shader.Name(nameID), value);
    public void SetTextureOffset(string name, Vector2 value) => WriteUV(name, "offset", value);
    public void SetTextureOffset(int nameID, Vector2 value) => SetTextureOffset(Shader.Name(nameID), value);
    public Vector4 GetVector(string name)
    {
        if (!IsTransform(name)) return GetColor(name);
        var s = mainTextureScale;
        var o = mainTextureOffset;
        return new(s.x, s.y, o.x, o.y);
    }
    public Vector4 GetVector(int nameID) => GetVector(Shader.Name(nameID));
    public void SetVector(string name, Vector4 value)
    {
        if (!IsTransform(name)) { SetColor(name, value); return; }
        MaterialPropertyBlock.Check(value);
        mainTextureScale = new(value.x, value.y);
        mainTextureOffset = new(value.z, value.w);
    }
    public void SetVector(int nameID, Vector4 value) => SetVector(Shader.Name(nameID), value);
}

public enum ShadowCastingMode { Off, On, TwoSided, ShadowsOnly }

public partial class Renderer
{
    private Material? instance;
    public Material material => instance ??= new Material(this);

    private bool ReadFlag(string key) => Host.Flag(gameObject.Send("renderer", key));
    private void WriteFlag(string key, bool value) => gameObject.Send("setRenderer", key, value ? 1 : 0);

    public bool enabled { get => ReadFlag("enabled"); set => WriteFlag("enabled", value); }
    public bool forceRenderingOff { get => ReadFlag("forceRenderingOff"); set => WriteFlag("forceRenderingOff", value); }
    public bool receiveShadows { get => ReadFlag("receive"); set => WriteFlag("receive", value); }
    public ShadowCastingMode shadowCastingMode
    {
        get => (ShadowCastingMode)(int)Host.Number(gameObject.Send("renderer", "shadowMode"));
        set
        {
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            gameObject.Send("setRenderer", "shadowMode", (int)value);
        }
    }
}

public sealed class MeshRenderer : Renderer
{
    internal MeshRenderer(GameObject owner) : base(owner) { }
}

public sealed class SpriteRenderer : Renderer
{
    internal SpriteRenderer(GameObject owner) : base(owner) { }
    public bool flipX
    {
        get => Host.Flag(gameObject.Send("flip", "x"));
        set => gameObject.Send("setFlip", "x", value ? 1 : 0);
    }
    public bool flipY
    {
        get => Host.Flag(gameObject.Send("flip", "y"));
        set => gameObject.Send("setFlip", "y", value ? 1 : 0);
    }
}
