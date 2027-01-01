// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;
using System.Runtime.CompilerServices;
using static Somnium.Windows.SceneData;

namespace Somnium.Windows;

// Rede acíclica de cor linear. Somente literais numéricos e operações conhecidas chegam ao compilador.
internal static class MaterialProgram
{
    internal const int Limit = 64;
    internal static readonly (string key, string label, int inputs)[] Ops = [
        ("base","Cor base",0),("uv","UV",0),("normal","Normal",0),("position","Posição",0),("time","Tempo",0),
        ("color","Cor",0),("number","Número",0),("add","Somar",2),("subtract","Subtrair",2),("multiply","Multiplicar",2),
        ("divide","Dividir",2),("mix","Misturar",2),("dot","Produto escalar",2),("power","Potência",1),
        ("min","Mínimo",2),("max","Máximo",2),("abs","Valor absoluto",1),
        ("step","Degrau",2),("smooth","Transição suave",1),
        ("invert","Inverter",1),("clamp","Saturar",1),("fraction","Fração",1),("sine","Seno",1),
        ("checker","Xadrez",1),("bands","Faixas",1),("threshold","Limiar",1),("x","Canal R / X",1),
        ("y","Canal G / Y",1),("z","Canal B / Z",1),("gray","Tons de cinza",1),("length","Comprimento",1)
    ];
    internal static (string key, string label, int inputs) Info(string op)
    {
        foreach (var entry in Ops) if (entry.key == op) return entry;
        throw new InvalidDataException("Operação desconhecida no grafo de material.");
    }
    static string Float(float value)
    {
        if (!float.IsFinite(value)) throw new InvalidDataException("Parâmetro inválido.");
        return Math.Clamp(value, -10000, 10000).ToString("0.0######", CultureInfo.InvariantCulture);
    }
    internal static string Generate(JsonObject graph)
    {
        if (graph["nodes"] is not JsonArray { Count: > 0 and <= Limit } list)
            throw new InvalidDataException("O grafo deve ter entre 1 e 64 nós.");
        var nodes = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        foreach (var node in list)
        {
            if (node is not JsonObject entry || Text(entry["id"]) is not { Length: > 0 and <= 80 } id || !nodes.TryAdd(id, entry))
                throw new InvalidDataException("Identificador de nó ausente ou repetido.");
        }
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        var visiting = new HashSet<string>();
        var code = new StringBuilder();
        string ReadNode(string id)
        {
            if (names.TryGetValue(id, out string? known)) return known;
            if (!nodes.TryGetValue(id, out var node)) throw new InvalidDataException("Conecte as entradas e a saída do grafo.");
            if (!visiting.Add(id)) throw new InvalidDataException("Há um ciclo entre os nós de material.");
            var op = Text(node["op"]);
            var info = Info(op);
            string a = info.inputs > 0 ? ReadNode(Text(node["a"])) : "", b = info.inputs > 1 ? ReadNode(Text(node["b"])) : "";
            var value = Float(Number(node["value"], 1));
            var c = Rgb(node["color"], Vector3.One);
            string Rep(string expr) => "(" + expr + ").xxx";
            string expression = op switch
            {
                "base" => "albedo",
                "uv" => "float3(uv,0.0)",
                "position" => "position",
                "normal" => "normal * 0.5 + 0.5",
                "time" => Rep("time * " + value),
                "color" => $"float3({Float(c.X)}, {Float(c.Y)}, {Float(c.Z)})",
                "number" => $"float3({value}, {value}, {value})",
                "add" => $"{a} + {b}",
                "subtract" => $"{a} - {b}",
                "multiply" => $"{a} * {b}",
                "divide" => $"{a} / max(abs({b}),0.0001) * sign({b})",
                "min" => $"min({a},{b})",
                "max" => $"max({a},{b})",
                "abs" => $"abs({a})",
                "step" => $"step({a},{b})",
                "smooth" => $"smoothstep(0.0,1.0,{a})",
                "mix" => $"lerp({a},{b},saturate({value}))",
                "dot" => Rep($"dot({a},{b})"),
                "power" => $"pow(max(abs({a}),0.0001),clamp({value},-16.0,16.0))",
                "invert" => $"1.0 - {a}",
                "clamp" => $"saturate({a})",
                "fraction" => $"frac({a})",
                "sine" => $"sin({a} * {value}) * 0.5 + 0.5",
                "checker" => Rep($"frac((floor({a}.x * {value}) + floor({a}.y * {value})) * 0.5) * 2.0"),
                "bands" => Rep($"step(0.5,frac({a}.x * {value}))"),
                "threshold" => $"step({value},{a})",
                "x" => a + ".xxx",
                "y" => a + ".yyy",
                "z" => a + ".zzz",
                "gray" => Rep($"dot({a},float3(0.2126,0.7152,0.0722))"),
                "length" => Rep($"length({a})"),
                _ => throw new InvalidDataException("Nó incompatível.")
            };
            var name = "sg" + names.Count.ToString(CultureInfo.InvariantCulture);
            code.Append("    float3 ").Append(name).Append(" = ").Append(expression).AppendLine(";");
            visiting.Remove(id); names.Add(id, name); return name;
        }
        var result = ReadNode(Text(graph["output"]));
        foreach (var key in nodes.Keys) ReadNode(key);
        code.Append("    albedo = clamp(").Append(result).Append(",0.0,65504.0);");
        return code.ToString();
    }
}
public sealed partial class SceneRenderer
{
    string shaderHome = "";
    string? standardShader;
    const string Insertion = "/*SOMNIUM_SURFACE*/";
    sealed record SurfaceId(uint Id);
    readonly ConditionalWeakTable<JsonObject, SurfaceId> surfaceCache = new();
    readonly Dictionary<string, uint> programIds = new(StringComparer.Ordinal);
    public int ProgramCount => programIds.Count;
    void ResetPrograms()
    {
        programIds.Clear(); surfaceCache.Clear(); standardShader = null;
        ResetScreens();
    }
    public void ReloadShaders()
    {
        gpu.Reload(shaderHome);
        ResetPrograms();
    }
    public string CompileMaterial(JsonObject graph)
    {
        string code = MaterialProgram.Generate(graph);
        if (!programIds.ContainsKey(code))
        {
            standardShader ??= File.ReadAllText(Path.Combine(shaderHome, "Scene.hlsl"));
            if (!standardShader.Contains(Insertion)) throw new InvalidDataException("Scene.hlsl sem ponto de composição de materiais.");
            int id = programIds.Count + 1;
            gpu.Surface(id, standardShader.Replace(Insertion, code));
            programIds.Add(code, (uint)id);
        }
        return code;
    }
    SurfaceId ResolveProgram(JsonObject graph)
    {
        try { return new SurfaceId(programIds[CompileMaterial(graph)]); }
        catch (Exception ex) when (ex is InvalidDataException or GraphicsException or IOException)
        {
            Warning?.Invoke("Material com falha de compilação. " + ex.Message); return new SurfaceId(0);
        }
    }
}
