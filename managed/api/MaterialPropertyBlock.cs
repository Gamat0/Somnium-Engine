// SPDX-License-Identifier: MIT
using System.Text.Json;

namespace Somnium;

// O bloco guarda os valores originais. A conversão em canais da Somnium
// acontece só no envio ao renderizador, preservando precisão na releitura.
public sealed class MaterialPropertyBlock
{
    private enum Kind { Float, Integer, Vector, Matrix }
    private readonly record struct Entry(Kind Type, Vector4 Value, int Integer, long Order, Array? Elements = null);
    private readonly Dictionary<int, Entry> entries = [];
    private long order;

    public bool isEmpty => entries.Count == 0;
    public void Clear() { entries.Clear(); order = 0; }
    public bool HasProperty(string name) => HasProperty(Shader.PropertyToID(name));
    public bool HasProperty(int nameID) => entries.ContainsKey(nameID);
    private bool Has(int id, Kind kind) => entries.TryGetValue(id, out var item) && item.Type == kind;
    public bool HasFloat(string name) => HasFloat(Shader.PropertyToID(name));
    public bool HasFloat(int nameID) => Has(nameID, Kind.Float);
    public bool HasInt(string name) => HasFloat(name);
    public bool HasInt(int nameID) => HasFloat(nameID);
    public bool HasInteger(string name) => HasInteger(Shader.PropertyToID(name));
    public bool HasInteger(int nameID) => Has(nameID, Kind.Integer);
    public bool HasVector(string name) => HasVector(Shader.PropertyToID(name));
    public bool HasVector(int nameID) => Has(nameID, Kind.Vector);
    public bool HasColor(string name) => HasVector(name);
    public bool HasColor(int nameID) => HasVector(nameID);
    public bool HasMatrix(string name) => HasMatrix(Shader.PropertyToID(name));
    public bool HasMatrix(int nameID) => Has(nameID, Kind.Matrix);

    public void SetFloat(string name, float value) => SetFloat(Shader.PropertyToID(name), value);
    public void SetFloat(int nameID, float value)
    {
        if (!float.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
        if (entries.TryGetValue(nameID, out var old) && old.Elements is float[] values) values[0] = value;
        entries[nameID] = new(Kind.Float, new(value, 0), 0, ++order, old.Elements as float[]);
    }
    public float GetFloat(string name) => GetFloat(Shader.PropertyToID(name));
    public float GetFloat(int nameID) =>
        entries.TryGetValue(nameID, out var v) && v.Type == Kind.Float ? v.Value.x : 0;
    public void SetInt(string name, int value) => SetFloat(name, value);
    public void SetInt(int nameID, int value) => SetFloat(nameID, value);
    public int GetInt(string name) => (int)GetFloat(name);
    public int GetInt(int nameID) => (int)GetFloat(nameID);
    public void SetInteger(string name, int value) => SetInteger(Shader.PropertyToID(name), value);
    public void SetInteger(int nameID, int value) => entries[nameID] = new(Kind.Integer, default, value, ++order);
    public int GetInteger(string name) => GetInteger(Shader.PropertyToID(name));
    public int GetInteger(int nameID) =>
        entries.TryGetValue(nameID, out var v) && v.Type == Kind.Integer ? v.Integer : 0;

    internal static void Check(Vector4 value)
    {
        for (int i = 0; i < 4; ++i)
            if (!float.IsFinite(value[i])) throw new ArgumentOutOfRangeException(nameof(value));
    }
    public void SetVector(string name, Vector4 value) => SetVector(Shader.PropertyToID(name), value);
    public void SetVector(int nameID, Vector4 value)
    {
        Check(value);
        if (entries.TryGetValue(nameID, out var old) && old.Elements is Vector4[] values) values[0] = value;
        entries[nameID] = new(Kind.Vector, value, 0, ++order, old.Elements as Vector4[]);
    }
    public Vector4 GetVector(string name) => GetVector(Shader.PropertyToID(name));
    public Vector4 GetVector(int nameID) =>
        entries.TryGetValue(nameID, out var v) && v.Type == Kind.Vector ? v.Value : default;
    public void SetColor(string name, Color value) => SetVector(name, value);
    public void SetColor(int nameID, Color value) => SetVector(nameID, value);
    public Color GetColor(string name) => GetVector(name);
    public Color GetColor(int nameID) => GetVector(nameID);

    public void SetMatrix(string name, Matrix4x4 value) => SetMatrix(Shader.PropertyToID(name), value);
    public void SetMatrix(int nameID, Matrix4x4 value) => SetMatrixArray(nameID, new[] { value });
    public Matrix4x4 GetMatrix(string name) => GetMatrix(Shader.PropertyToID(name));
    public Matrix4x4 GetMatrix(int nameID) =>
        entries.TryGetValue(nameID, out var item) && item.Elements is Matrix4x4[] values
            ? values[0] : Matrix4x4.identity;

    public void SetFloatArray(string name, List<float> values) => SetFloatArray(Shader.PropertyToID(name), values);
    public void SetFloatArray(int nameID, List<float> values) => SetArray<float>(nameID, Kind.Float, values);
    public void SetFloatArray(string name, float[] values) => SetFloatArray(Shader.PropertyToID(name), values);
    public void SetFloatArray(int nameID, float[] values) => SetArray<float>(nameID, Kind.Float, values);
    public float[]? GetFloatArray(string name) => GetFloatArray(Shader.PropertyToID(name));
    public float[]? GetFloatArray(int nameID) => ReadArray<float>(nameID);
    public void GetFloatArray(string name, List<float> values) => GetFloatArray(Shader.PropertyToID(name), values);
    public void GetFloatArray(int nameID, List<float> values) => ReadArray(nameID, values);

    public void SetVectorArray(string name, List<Vector4> values) => SetVectorArray(Shader.PropertyToID(name), values);
    public void SetVectorArray(int nameID, List<Vector4> values) => SetArray<Vector4>(nameID, Kind.Vector, values);
    public void SetVectorArray(string name, Vector4[] values) => SetVectorArray(Shader.PropertyToID(name), values);
    public void SetVectorArray(int nameID, Vector4[] values) => SetArray<Vector4>(nameID, Kind.Vector, values);
    public Vector4[]? GetVectorArray(string name) => GetVectorArray(Shader.PropertyToID(name));
    public Vector4[]? GetVectorArray(int nameID) => ReadArray<Vector4>(nameID);
    public void GetVectorArray(string name, List<Vector4> values) => GetVectorArray(Shader.PropertyToID(name), values);
    public void GetVectorArray(int nameID, List<Vector4> values) => ReadArray(nameID, values);

    public void SetMatrixArray(string name, List<Matrix4x4> values) => SetMatrixArray(Shader.PropertyToID(name), values);
    public void SetMatrixArray(int nameID, List<Matrix4x4> values) => SetArray<Matrix4x4>(nameID, Kind.Matrix, values);
    public void SetMatrixArray(string name, Matrix4x4[] values) => SetMatrixArray(Shader.PropertyToID(name), values);
    public void SetMatrixArray(int nameID, Matrix4x4[] values) => SetArray<Matrix4x4>(nameID, Kind.Matrix, values);
    public Matrix4x4[]? GetMatrixArray(string name) => GetMatrixArray(Shader.PropertyToID(name));
    public Matrix4x4[]? GetMatrixArray(int nameID) => ReadArray<Matrix4x4>(nameID);
    public void GetMatrixArray(string name, List<Matrix4x4> values) => GetMatrixArray(Shader.PropertyToID(name), values);
    public void GetMatrixArray(int nameID, List<Matrix4x4> values) => ReadArray(nameID, values);

    private void SetArray<T>(int id, Kind kind, IList<T> values) where T : struct
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Count == 0) throw new ArgumentException("A coleção está vazia.", nameof(values));
        // A primeira escrita define o tamanho. Uma atualização curta preserva a cauda.
        bool exists = entries.TryGetValue(id, out var old) && old.Type == kind;
        var data = old.Elements as T[] ?? new T[exists ? 1 : values.Count];
        int count = Math.Min(data.Length, values.Count);
        for (int i = 0; i < count; i++)
        {
            switch (values[i])
            {
                case float f when !float.IsFinite(f): throw new ArgumentOutOfRangeException(nameof(values));
                case Vector4 v: Check(v); break;
                case Matrix4x4 m:
                    for (int j = 0; j < 16; j++)
                        if (!float.IsFinite(m[j])) throw new ArgumentOutOfRangeException(nameof(values));
                    break;
            }
        }
        for (int i = 0; i < count; i++) data[i] = values[i];
        Vector4 first = data[0] switch { float f => new(f, 0), Vector4 v => v, _ => default };
        entries[id] = new(kind, first, 0, ++order, data);
    }

    private T[]? Elements<T>(int id) where T : struct
    {
        if (!entries.TryGetValue(id, out var item)) return null;
        if (item.Elements is T[] data) return data;
        if (item.Type == Kind.Float && item.Value.x is T f) return [f];
        if (item.Type == Kind.Vector && item.Value is T v) return [v];
        return null;
    }

    private T[]? ReadArray<T>(int id) where T : struct => (T[]?)Elements<T>(id)?.Clone();

    private void ReadArray<T>(int id, List<T> values) where T : struct
    {
        ArgumentNullException.ThrowIfNull(values);
        values.Clear();
        if (Elements<T>(id) is { } data) values.AddRange(data);
    }

    internal void CopyFrom(MaterialPropertyBlock? other)
    {
        Clear();
        if (other == null) return;
        foreach (var (id, item) in other.entries)
            entries.Add(id, item with { Elements = (Array?)item.Elements?.Clone() });
        order = other.order;
    }

    internal string Surface()
    {
        // Preserva a última escrita se dois pipelines nomeiam o mesmo canal.
        var fields = new Dictionary<string, object>();
        foreach (var (id, item) in entries.OrderBy(pair => pair.Value.Order))
        {
            if (id < 1 || id > Shader.Names.Length) continue;
            string name = Shader.Name(id);
            var value = item.Value;
            if (item.Type == Kind.Float && Material.Field(name) is string field)
                fields[field] = field == "roughness" ? 1 - value.x : value.x;
            if (item.Type != Kind.Vector) continue;
            if (Material.IsTransform(name))
                fields["uv"] = new[] { value.x, value.y, value.z, value.w };
            else if (Material.IsColor(name))
            {
                Color c = value;
                if (name is "_EmissionColor" or "_EmissiveColor")
                {
                    float gain = MathF.Max(1, c.maxColorComponent);
                    fields["emission"] = (c / gain).gamma.ToHex();
                    fields["emissionIntensity"] = MathF.Min(65504, gain);
                }
                else
                {
                    fields["color"] = c.ToHex();
                    fields["opacity"] = c.a;
                }
            }
        }
        return fields.Count == 0 ? "" : JsonSerializer.Serialize(fields);
    }
}

public partial class Renderer
{
    private MaterialPropertyBlock? rendererBlock, materialBlock;
    private static void CheckIndex(int materialIndex)
    {
        if (materialIndex != 0)
            throw new ArgumentOutOfRangeException(nameof(materialIndex), "A superfície aceita o índice de material 0.");
    }

    public bool HasPropertyBlock() => rendererBlock != null || materialBlock != null;
    public void GetPropertyBlock(MaterialPropertyBlock properties)
    {
        ArgumentNullException.ThrowIfNull(properties);
        properties.CopyFrom(rendererBlock);
    }
    public void GetPropertyBlock(MaterialPropertyBlock properties, int materialIndex)
    {
        CheckIndex(materialIndex);
        ArgumentNullException.ThrowIfNull(properties);
        properties.CopyFrom(materialBlock);
    }
    public void SetPropertyBlock(MaterialPropertyBlock? properties) => ApplyBlock(ref rendererBlock, properties);
    public void SetPropertyBlock(MaterialPropertyBlock? properties, int materialIndex)
    {
        CheckIndex(materialIndex);
        ApplyBlock(ref materialBlock, properties);
    }
    private void ApplyBlock(ref MaterialPropertyBlock? target, MaterialPropertyBlock? properties)
    {
        if (properties == null || properties.isEmpty) target = null;
        else (target ??= new()).CopyFrom(properties);
        gameObject.Send("propertyBlock", (materialBlock ?? rendererBlock)?.Surface() ?? "");
    }
}
