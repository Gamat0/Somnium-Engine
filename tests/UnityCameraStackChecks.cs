// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    // O mesmo conjunto de asserções lê o YAML sintético e a cena de CameraVolumeProbe.Stack.
    static void VerifyCameraStack(JsonObject valid, string name)
    {
        var scene = valid.Objects("scenes").Single(s => s.S("name") == name);
        JsonObject Node(string name) => scene.Objects("entities").Single(o => o.S("name") == name);
        var main = Node("Base");
        var lens = main["camera"]!.AsObject();
        Check(scene.S("camera") == main.S("id") && lens.S("renderType") == "base", "Eleger uma câmera Base mesmo após ler uma Overlay.");
        string[] names = ["HUD", "Arma", "Mapa"];
        var stack = lens.A("cameraStack");
        Check(stack.Count == 3 && lens.N("cullingMask") == 1, "Converter as três referências da pilha URP.");
        for (int i = 0; i < names.Length; ++i)
        {
            var overlay = Node(names[i]);
            var layer = overlay["camera"]!.AsObject();
            Check(stack[i]!.ToString() == overlay.S("id") && layer.S("pipelineData") == "urp" &&
                layer.S("renderType") == "overlay" && layer.N("cullingMask") == (2 << i), "Preservar ordem, camada e tipo de " + names[i]);
            Check(layer.B("clearDepth", true) == (i != 1) && layer.B("enabled", true) == (i != 2) &&
                overlay.B("active", true), "Separar a profundidade e a ativação do componente em " + names[i]);
        }
        Console.WriteLine("Ordem, profundidade, ativação e vínculos da pilha URP confirmados.");
    }

    static void CameraStacks(string root)
    {
        string Camera(long key, string name, int mask, int role, string refs = "[]", bool tagged = false) => $$"""
            --- !u!1 &{{key}}
            GameObject:
              m_Name: {{name}}
              m_TagString: {{(tagged ? "MainCamera" : "Untagged")}}
            --- !u!4 &{{key + 1}}
            Transform:
              m_GameObject: {fileID: {{key}}}
            --- !u!114 &{{key + 3}}
            MonoBehaviour:
              m_GameObject: {fileID: {{key}}}
              m_Script: {fileID: 11500000, guid: a79441f348de89743a2939f4d699eac1, type: 3}
              m_CameraType: {{role}}
              m_Cameras: {{refs}}
              m_ClearDepth: {{(name == "Arma" ? 0 : 1)}}
            --- !u!20 &{{key + 2}}
            Camera:
              m_GameObject: {fileID: {{key}}}
              m_Enabled: {{(name == "Mapa" ? 0 : 1)}}
              m_CullingMask:
                m_Bits: {{mask}}
            """ + "\n";
        string Write(string name, string data)
        {
            var file = Path.Combine("fixtures", name);
            File.WriteAllText(file, data);
            return file;
        }
        // IDs negativos e maiores que 2^53 não podem passar por um número de ponto flutuante.
        const long large = 9007199254741001;
        var main = Write("Pilha-URP.unity", Camera(11, "HUD", 2, 1, tagged: true) +
            Camera(1, "Base", 1, 0, "\n  - {fileID: 13}\n  - {fileID: -21}\n  - {fileID: 9007199254741003}") +
            Camera(large, "Mapa", 8, 1) + Camera(-23, "Arma", 4, 1));
        var malformed = Write("Pilha-Com-Avisos.unity",
            Camera(1, "Base", 1, 0, "[{fileID: 0}, {fileID: 2}, {fileID: 3}, {fileID: 11}, {fileID: 12}, " +
                "{fileID: 23, guid: " + GuidOf(911) + ", type: 3}, {fileID: 13}, {fileID: 13}, {fileID: 9999}]") +
            Camera(11, "HUD", 2, 1, "[{fileID: 23}]") + Camera(21, "Outra", 4, 1));
        var full = Write("Pilha-Limite.unity", Camera(1, "Base", 1, 0,
            string.Concat(Enumerable.Range(1, 9).Select(i => "\n  - {fileID: " + (i * 10 + 3) + "}"))) +
            string.Concat(Enumerable.Range(1, 9).Select(i => Camera(10 * i + 1, "Camada " + i, 2, 1))));
        var prefab = Write("Painel.prefab", Camera(1, "Painel", 2, 1));
        Write("Painel.prefab.meta", "guid: " + GuidOf(915));
        var instance = Write("Pilha-Prefab.unity", Camera(1, "Base", 1, 0, "[{fileID: 210}, {fileID: 220}]") +
            string.Concat(new[] { 210, 220 }.Select(key => $$"""
                --- !u!1001 &{{key + 1}}
                PrefabInstance:
                  m_SourcePrefab: {fileID: 100100000, guid: {{GuidOf(915)}}, type: 3}
                --- !u!20 &{{key}} stripped
                Camera:
                  m_CorrespondingSourceObject: {fileID: 3, guid: {{GuidOf(915)}}, type: 3}
                  m_PrefabInstance: {fileID: {{key + 1}}}
                """ + "\n")));
        var (plan, valid) = Task.Run(() => ConvertPackage(root, [main, malformed, full, prefab, instance])).GetAwaiter().GetResult();
        VerifyCameraStack(valid, "Pilha-URP");
        JsonObject Scene(string label) => valid.Objects("scenes").Single(s => s.S("name") == label);
        JsonArray Stack(JsonObject s) => s.Item("entities", s.S("camera"))!["camera"].A("cameraStack");
        var warnings = Scene("Pilha-Com-Avisos");
        Check(Stack(warnings).Count == 1 && warnings.Item("entities", Stack(warnings)[0]!.ToString()).S("name") == "HUD",
            "Rejeitar referências externas, ausentes, repetidas, de componente incorreto e câmeras Base.");
        Check(Stack(Scene("Pilha-Limite")).Count == 8 && plan.Notes.Keys.Any(n => n.Contains("oito primeiras")),
            "Limitar a pilha de importação e avisar sobre o corte.");
        var aliased = Scene("Pilha-Prefab");
        var ids = Stack(aliased).Select(id => id!.ToString()).ToArray();
        Check(ids.Length == 2 && ids.Distinct().Count() == 2 && ids.All(id => aliased.Item("entities", id).S("name") == "Painel"),
            "Associar referências stripped de Camera às duas instâncias corretas do mesmo prefab.");
    }
}
