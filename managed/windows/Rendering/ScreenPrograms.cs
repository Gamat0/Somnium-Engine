// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Nodes;
using static Somnium.Windows.SceneData;

namespace Somnium.Windows;

public sealed partial class SceneRenderer
{
    // Grafos com as mesmas operações compartilham o shader, mesmo entre câmeras.
    // Intensidades variam no buffer de constantes e não geram novas variantes.
    const int ScreenCapacity = 32;
    const string ScreenMarker = "/*SOMNIUM_FULLSCREEN*/";
    readonly record struct ScreenKey(string? First, string? Second, string? Third, string? Fourth);
    readonly record struct Composition(int Id, ScreenKey Key);
    sealed record ScreenNode(JsonNode Snapshot, string? Code);
    readonly Dictionary<ScreenKey, int> screens = [];
    readonly Queue<Composition> screenSlots = [];
    readonly ConditionalWeakTable<JsonObject, ScreenNode> screenNodes = new();
    public int ScreenProgramCount => screens.Count;
    public int ScreenPassCount { get; private set; }
    int currentScreen;
    Vector4 currentStrengths;

    void ResetScreens()
    {
        screens.Clear();
        screenNodes.Clear();
        screenSlots.Clear();
        currentScreen = ScreenPassCount = 0;
        currentStrengths = default;
    }

    ScreenNode ReadScreen(JsonObject graph)
    {
        var snapshot = graph.DeepClone();
        try { return new(snapshot, MaterialProgram.Generate(graph)); }
        catch (InvalidDataException ex)
        {
            Warning?.Invoke("Passe de tela ignorado. " + ex.Message);
            return new(snapshot, null);
        }
    }

    int CompileScreen(ScreenKey key)
    {
        if (screens.TryGetValue(key, out int cached)) return cached;
        var shader = new StringBuilder();
        string?[] passes = [key.First, key.Second, key.Third, key.Fourth];
        for (int i = 0; i < passes.Length; i++)
        {
            if (passes[i] == null) continue;
            shader.AppendLine("    {");
            shader.AppendLine("    float3 albedo = result.rgb;");
            shader.AppendLine("    float2 uv = i.uv;");
            shader.AppendLine("    float3 position = float3(uv * 2.0 - 1.0, 0.0);");
            shader.AppendLine("    float3 normal = float3(0.0, 0.0, 1.0);");
            shader.AppendLine("    float time = eyeTime.w;");
            shader.AppendLine(passes[i]);
            shader.Append("    result.rgb = lerp(result.rgb, albedo, screenStrength.").Append("xyzw"[i]).AppendLine(");");
            shader.AppendLine("    }");
        }
        int id = screens.Count < ScreenCapacity ? screens.Count + 1 : screenSlots.Peek().Id;
        try
        {
            standardShader ??= File.ReadAllText(Path.Combine(shaderHome, "Scene.hlsl"));
            if (!standardShader.Contains(ScreenMarker)) throw new InvalidDataException("Scene.hlsl sem ponto de composição de tela.");
            gpu.ScreenProgram(id, standardShader.Replace(ScreenMarker, shader.ToString()));
        }
        catch (Exception ex) when (ex is InvalidDataException or GraphicsException or IOException)
        {
            Warning?.Invoke("Falha ao compilar passe de tela. " + ex.Message);
            // O shader antigo pode estar em uso pela GPU. Só se troca a entrada após compilar.
            return 0;
        }
        if (screens.Count == ScreenCapacity) screens.Remove(screenSlots.Dequeue().Key);
        screens.Add(key, id);
        screenSlots.Enqueue(new(id, key));
        return id;
    }

    void ApplyScreens(JsonObject project, JsonNode? lens)
    {
        ScreenPassCount = 0;
        Vector4 strength = default;
        int id = 0;
        if (lens?["screenPasses"] is JsonArray { Count: > 0 and <= 4 } stack &&
            Flag(lens["postProcessing"], true) && project["materials"] is JsonArray library)
        {
            string? Read(int index)
            {
                if (index >= stack.Count || stack[index] is not JsonObject pass || !Flag(pass["enabled"], true)) return null;
                float weight = Math.Clamp(Number(pass["intensity"], 1), 0, 1);
                if (!(weight > 0)) return null;
                string material = Text(pass["material"]);
                if (material.Length == 0) return null;
                foreach (var entry in library)
                {
                    if (entry is not JsonObject m || Text(m["id"]) != material || m["graph"] is not JsonObject graph) continue;
                    // Conexões, saída e parâmetros podem ser editados sem substituir o objeto.
                    if (!screenNodes.TryGetValue(graph, out var cached) || !JsonNode.DeepEquals(graph, cached.Snapshot))
                    {
                        cached = ReadScreen(graph);
                        screenNodes.AddOrUpdate(graph, cached);
                    }
                    var code = cached.Code;
                    if (code == null) return null;
                    strength[index] = weight;
                    ScreenPassCount++;
                    return code;
                }
                return null;
            }
            ScreenKey key = new(Read(0), Read(1), Read(2), Read(3));
            if (ScreenPassCount > 0) id = CompileScreen(key);
            if (id == 0) { strength = default; ScreenPassCount = 0; }
        }
        if (currentScreen == id && currentStrengths == strength) return;
        gpu.ScreenPasses(id, strength);
        currentScreen = id;
        currentStrengths = strength;
    }
}
