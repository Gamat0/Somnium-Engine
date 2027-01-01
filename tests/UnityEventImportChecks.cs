// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    static void EventImport(string root)
    {
        string folder = Path.GetFullPath("fixtures");
        const string guid = "beef1234cdef1234beef1234cdef1234";
        string script = Path.Combine(folder, "SinalDaCena.cs");
        File.Copy(Path.Combine(root, "..", "..", "tests", "fixtures", "SinalDaCena.cs"), script);
        File.WriteAllText(script + ".meta", "guid: " + guid);
        const long receiver = 9223372036854775807;
        static string Call(long id, string method, int mode, string arg, int state = 2, string guid = "") =>
            $"      - m_Target: {{fileID: {id}{guid}}}\n        m_MethodName: {method}\n        m_Mode: {mode}\n        m_Arguments:\n          {arg}\n        m_CallState: {state}\n";
        static string Header(long id, long obj) => $"--- !u!114 &{id}\nMonoBehaviour:\n  m_GameObject: {{fileID: {obj}}}\n  m_Script: {{fileID: 11500000, guid: {guid}, type: 3}}\n";
        var yaml = "%YAML 1.1\n--- !u!1 &1\nGameObject:\n  m_Name: Origem\n" + Header(2, 1)
            + "  aoMudar:\n    m_PersistentCalls:\n      m_Calls:\n"
            + Call(7, "set_enabled", 0, "m_BoolArgument: 0") + Call(8, "SetActive", 6, "m_BoolArgument: 1")
            + "  aoIniciar:\n    m_PersistentCalls:\n      m_Calls:\n"
            + Call(receiver, "Limpar", 1, "m_IntArgument: 0") + Call(receiver, "Somar", 3, "m_IntArgument: 12", 1)
            + Call(receiver, "Iluminar", 4, "m_FloatArgument: 2.5") + Call(receiver, "Legenda", 5, "m_StringArgument: \"Sinal de mar\\xE9\"")
            + Call(receiver, "Trocar", 2, "m_ObjectArgument: {fileID: 8}") + Call(receiver, "Somar", 3, "m_IntArgument: 50", 0)
            + Call(receiver, "Somar", 3, "m_IntArgument: 0", 2, ", guid: " + guid)
            + Call(999, "Somar", 3, "m_IntArgument: 1") + Call(receiver, "Somar", 3, "m_IntArgument: 99999999999")
            + Call(receiver, "Legenda", 4, "m_FloatArgument: 0") + Call(receiver, "Inválido", 1, "m_IntArgument: 0")
            + Call(receiver, "Trocar", 2, "m_ObjectArgument: {fileID: 8, guid: " + guid + "}")
            + "--- !u!1 &3\nGameObject:\n  m_Name: Destino\n" + Header(4, 3) + Header(receiver, 3)
            + "--- !u!1 &6\nGameObject:\n  m_Name: Sol\n--- !u!108 &7\nLight:\n  m_GameObject: {fileID: 6}\n  m_Type: 1\n"
            + "--- !u!1 &8\nGameObject:\n  m_Name: Arg\n";
        string path = Path.Combine(folder, "Sinais.unity");
        File.WriteAllText(path, yaml);
        Verify(path, script);
        VerifyBlockStrings();
        VerifyHiddenValues();
        VerifyInstances();
        VerifyButton();

        void VerifyBlockStrings()
        {
            const string first = "%YAML 1.1\n--- !u!114 &11\nMonoBehaviour:\n  texto: ";
            static UnityBlock Parse(string body) => UnityDocument.Parse("Bloco", ".unity", "",
                first + body).Blocks.Single();
            static void Expect(string yaml, string? expected)
            {
                var block = Parse(yaml);
                Check(block.ScriptString("texto") == expected, "Texto em bloco incorreto para " + yaml);
            }
            Expect("|\n    um\n    dois\n\n", "um\ndois\n");
            Expect("|-\n    um  \n\n    dois\n\n", "um  \n\ndois");
            Expect("|+\r\n    um\r\n\r\n", "um\n\n");
            Expect("|2- # recuo explícito\n      linha\n    outra\n", "  linha\noutra");
            Expect("|-2\n    \\n  \"c:\\pasta\" \\U0001F680\n", "\\n  \"c:\\pasta\" \\U0001F680");
            Expect("|\n\n    início\n    \tcom tabulação\n", "\ninício\n\tcom tabulação\n");
            Expect(">\n    um\n    dois\n\n    três\n\n\n    quatro\n", "um dois\ntrês\n\nquatro\n");
            Expect(">-1\n   início\n     código\n     linha\n   fim\n", "início\n  código\n  linha\nfim");
            Expect(">+2\n    frase\n\n      extra\n\n    final\n\n", "frase\n\n  extra\n\nfinal\n\n");
            Expect(">-\n    sem\n    quebra final", "sem quebra final");
            Expect("|\n    sem quebra final", "sem quebra final");
            Expect("|\n\n", "");
            Expect(">+\n\n\n", "\n\n");
            Expect("|-\n\n\n", "");
            Expect("|0\n    erro\n", null);
            Expect("|++\n    erro\n", null);
            Expect(">2- # comentário\n   erro\n", null);
            Expect("| fora do formato\n    erro\n", null);
            Expect("|\n     \n    erro\n", null);
            Expect(">\n      erro\n    de recuo\n", null);
            Expect("|\n  \tm_GameObject: {fileID: 33}\n", null);
            Expect("|2\n   \tfora do recuo\n", null);
            Expect("|2-\n    \tisto é texto\n", "\tisto é texto");
            Expect("|-\n  proximo: 33\n", "");
            Expect("|\n    # marca\n    resto  \n  # comentário externo\n  proximo: 33\n", "# marca\nresto  \n");
            Expect(">-\n    a\n      trecho\n\n    b\n", "a\n  trecho\n\nb");
            Expect("|-\n    >- \\x21 \"\\\\\" &ancora *nome\n", ">- \\x21 \"\\\\\" &ancora *nome");
            var neighbor = Parse("|-\n    --- !u!1 &77\n    m_GameObject: {fileID: 8}\n    m_PersistentCalls:\n"
                + "      m_Calls:\n      - m_Target: {fileID: 7}\n    # isto é texto\n  proximo: 19\n");
            Check(neighbor.ScriptString("texto") == "--- !u!1 &77\nm_GameObject: {fileID: 8}\nm_PersistentCalls:\n"
                + "  m_Calls:\n  - m_Target: {fileID: 7}\n# isto é texto" && neighbor["proximo"] == "19"
                && neighbor["m_GameObject"] == "" && neighbor.Persistent == null, "Conteúdo invadiu outro campo ou evento.");
            var patch = UnityDocument.Parse("Instância", ".unity", "",
                "--- !u!1001 &10\nPrefabInstance:\n  m_Modification:\n    m_Modifications:\n"
                + "    - target: {fileID: 11}\n      propertyPath: texto\n      value: >-\n"
                + "        primeiro\n        segundo\n        propertyPath: outra\n      objectReference: {fileID: 0}\n");
            var copy = neighbor.WithChanges(patch.Blocks.Single().Changes);
            Check(copy.ScriptString("texto") == "primeiro segundo propertyPath: outra" && copy["proximo"] == "19"
                && neighbor.ScriptString("texto")!.StartsWith("---"), "A substituição de texto alterou o Prefab original.");
            Console.WriteLine("YAML • texto literal e dobrado, recuos, terminações, campo vizinho e instância de Prefab.");
        }

        void VerifyHiddenValues()
        {
            string source = Path.Combine(folder, "CamposDaCena.cs");
            string level = Path.Combine(folder, "Campos.unity");
            var id = GuidOf(4857);
            File.WriteAllText(source, """
                using UnityEngine;
                using UnityEngine.Serialization;
                public class CamposDaCena : MonoBehaviour
                {
                    [HideInInspector] public int oculto = 5;
                    [SerializeField, HideInInspector, FormerlySerializedAs("antigo")] private int pontos = 2;
                    [System.NonSerialized, HideInInspector] public int temporario = 3;
                    [HideInInspector] private int privado = 4;
                    public int total => pontos + privado;
                    public int vidas, placar;
                    public float alcance, subnormal;
                    public double tempo, leitura;
                    public string mensagem, livro, aspas;
                    [HideInInspector, FormerlySerializedAs("descricao")] public string texto;
                    public Vector2 direcao;
                }
                """);
            File.WriteAllText(source + ".meta", "guid: " + id);
            string message = new string('é', 2047) + "🚀";
            string large = new('b', 65536);
            File.WriteAllText(level, "%YAML 1.1\n--- !u!1 &1\nGameObject:\n  m_Name: Placar\n"
                + Header(2, 1).Replace(guid, id) + "  oculto: 17\n  antigo: 22\n  temporario: 87\n  privado: 9\n"
                + Header(3, 1).Replace(guid, id) + "  antigo: 22\n  pontos: 34\n"
                + Header(4, 1).Replace(guid, id) + "  vidas: 1500000\n  placar: 16777217\n  alcance: 3.25e7\n"
                + "  tempo: 1234567.123456789\n  leitura: 0.1234567890123\n  direcao: {x: 1500000, y: -1500000}\n"
                + "  mensagem: \"" + new string('é', 2047) + "\\U0001F680\"\n  livro: '" + large + "'\n"
                + "  aspas: \"\\x22Luz\\x22\\n\\x5C\"\n"
                + Header(5, 1).Replace(guid, id) + "  vidas: 2147483648\n  placar: 3.5\n  alcance: 1e90\n"
                + "  tempo: 1e500\n  leitura: NaN\n  subnormal: 1e-95\n  mensagem: \"\\xZZ\"\n  livro: " + large + "!\n"
                + Header(6, 1).Replace(guid, id) + "  vidas: -2147483648\n  placar: 2147483647\n  alcance: 0x40000000(2)\n"
                + "  leitura: 0x3ff0000000000000\n  tempo: -2.5e-100\n  aspas: 'D''água'\n"
                + "  mensagem: \"Primeira frase\n    e a conti\\\n    nuação.\"\n  livro: Um texto\n    em duas linhas.\n"
                + Header(7, 1).Replace(guid, id) + "  descricao: |-\r\n    título\r\n      # literal\r\n    --- !u!1 &77\r\n"
                + "  mensagem: >+\n    Uma frase\n    longa.\n\n    Outra linha.\n\n"
                + "  livro: |-\n    " + large[..^2] + "🚀\n  placar: 10\n"
                + Header(8, 1).Replace(guid, id) + "  mensagem: |\n    " + large + "\n"
                + "  aspas: |0\n    inválido\n  vidas: 42\n  texto: |+\n    fim");
            var (plan, valid) = Task.Run(() => ConvertPackage(root, [level, source])).GetAwaiter().GetResult();
            var scene = valid.Item("scenes", plan.Scenes.Single().S("id"))!;
            var values = scene.Objects("entities").Single(o => o.S("name") == "Placar")
                .Objects("components").Select(c => c["values"]!.AsObject()).ToArray();
            Check(values.Length == 7 && values[0].Count == 2 && values[0]["oculto"]?.ToString() == "17"
                && values[0]["pontos"]?.ToString() == "22" && values[1].Count == 1 && values[1]["pontos"]?.ToString() == "34",
                "Preservar os campos ocultos serializáveis por instância e preferir o nome atual ao antigo.");
            var data = values[2];
            Check(data["vidas"]?.GetValue<int>() == 1500000 && data["placar"]?.GetValue<int>() == 16777217 &&
                data["alcance"]?.GetValue<float>() == 3.25e7f && data["tempo"]?.GetValue<double>() == 1234567.123456789 &&
                data["leitura"]?.GetValue<double>() == .1234567890123 &&
                data["direcao"]?.ToJsonString() == "[1000000,-1000000]", "Preservar a precisão somente nos escalares.");
            Check(data["mensagem"]?.ToString() == message && data["livro"]?.ToString() == large &&
                data["aspas"]?.ToString() == "\"Luz\"\n\\", "Texto de 2.049 e 65.536 unidades UTF-16 e escapes YAML.");
            Check(values[3].Count == 0 && new[] { "vidas", "placar", "alcance", "tempo", "leitura", "subnormal", "mensagem", "livro" }
                .All(key => plan.Notes.Keys.Any(note => note.Contains("campo " + key + " ("))),
                "Rejeitar escalares inválidos e textos acima do limite com diagnóstico por campo.");
            Check(values[4]["vidas"]?.GetValue<int>() == int.MinValue && values[4]["placar"]?.GetValue<int>() == int.MaxValue &&
                values[4]["alcance"]?.GetValue<float>() == 2 && values[4]["leitura"]?.GetValue<double>() == 1 &&
                values[4]["tempo"]?.GetValue<double>() == -2.5e-100 && values[4]["aspas"]?.ToString() == "D'água",
                "Limites de int, hexadecimal IEEE, notação científica e aspas simples.");
            Check(values[4]["mensagem"]?.ToString() == "Primeira frase e a continuação." &&
                values[4]["livro"]?.ToString() == "Um texto em duas linhas.", "Continuações de linha em YAML.");
            Check(values[5]["texto"]?.ToString() == "título\n  # literal\n--- !u!1 &77" &&
                values[5]["mensagem"]?.ToString() == "Uma frase longa.\nOutra linha.\n\n" &&
                values[5]["livro"]?.ToString() == large[..^2] + "🚀" && values[5]["placar"]?.GetValue<int>() == 10,
                "Blocos válidos até 65.536 unidades, nome antigo e preservação do campo seguinte.");
            Check(values[6].Count == 2 && values[6]["vidas"]?.GetValue<int>() == 42 && values[6]["texto"]?.ToString() == "fim"
                && plan.Notes.Keys.Any(note => note.Contains("campo mensagem (string)") && note.Contains("65.536"))
                && plan.Notes.Keys.Any(note => note.Contains("campo aspas (string)") && note.Contains("YAML")),
                "Excesso após quebra final ou cabeçalho inválido deve ser avisado sem perder a próxima chave.");
            Console.WriteLine("C# • escalares int, float e double, texto longo, escapes YAML e avisos validados.");
            Console.WriteLine("C# • campos ocultos, nomes anteriores e exclusões de serialização validados.");
        }

        void VerifyButton()
        {
            string button = Path.Combine(folder, "Botão.unity");
            string scene = "%YAML 1.1\n--- !u!1 &1\nGameObject:\n  m_Name: Apagar\n"
                + Header(2, 1).Replace(guid, "4e29b1a8efbd4b44bb3f3716e73f07ff")
                + "  m_OnClick:\n    m_PersistentCalls:\n      m_Calls:\n"
                + Call(3, "SetActive", 6, "m_BoolArgument: 0")
                + "--- !u!1 &3\nGameObject:\n  m_Name: Alvo\n";
            File.WriteAllText(button, scene);
            var (plan, valid) = Task.Run(() => ConvertPackage(root, [button])).GetAwaiter().GetResult();
            var converted = valid.Item("scenes", plan.Scenes.Single().S("id"))!;
            var source = converted.Objects("entities").Single(o => o.S("name") == "Apagar");
            var receiver = converted.Objects("entities").Single(o => o.S("name") == "Alvo");
            var row = source.Objects("components").Single()["events"]!["aoClicar"]![0]!;
            Check(plan.Scripts.Count == 1 && plan.ImportedCalls == 1 && source["ui"].S("type") == "button"
                && row.S("target") == receiver.S("id") && row.S("component") == "$GameObject"
                && row.S("method") == "SetActive" && !row.B("argument", true), "Evento de botão sem script de usuário.");
            VerifyLinksWindow(plan, valid, 0, "GameObject.SetActive(false)", "Botão");
            Console.WriteLine("UnityEvent • Button.onClick e destino nativo sem scripts do usuário.");
        }

        void VerifyInstances()
        {
            // IDs adjacentes acima de 2^53 identificam dois scripts da mesma classe no mesmo filho.
            const long first = 9007199254740992, second = first + 1;
            const string start = "  aoIniciar:\n    m_PersistentCalls:\n      m_Calls:\n";
            const string change = "  aoMudar:\n    m_PersistentCalls:\n      m_Calls:\n";
            const string array = "aoIniciar.m_PersistentCalls.m_Calls.Array.";
            string prefabGuid = GuidOf(928);
            string model = Path.Combine(folder, "Campainha.prefab");
            string level = Path.Combine(folder, "Campainhas.unity");
            static string ObjectAt(int id, string name, int parent = 0) =>
                $"--- !u!1 &{id}\nGameObject:\n  m_Name: {name}\n--- !u!4 &{id + 1}\nTransform:\n" +
                $"  m_GameObject: {{fileID: {id}}}\n  m_Father: {{fileID: {parent}}}\n";
            string source = "%YAML 1.1\n" + ObjectAt(10, "Campainha") + Header(12, 10) + start
                + Call(second, "Somar", 3, "m_IntArgument: 3")
                + Call(second, "Somar", 3, "m_IntArgument: 1")
                + Call(second, "Somar", 3, "m_IntArgument: 7")
                + Call(first, "Somar", 3, "m_IntArgument: 500", 0)
                + change + Call(second, "Somar", 3, "m_IntArgument: 2")
                + ObjectAt(20, "Contador", 11) + Header(first, 20) + "  contador: 100\n"
                + Header(second, 20) + "  contador: 20\n";
            File.WriteAllText(model, source);
            File.WriteAllText(model + ".meta", "guid: " + prefabGuid);
            string Modify(long id, string property, string value, long reference = 0) =>
                $"    - target: {{fileID: {id}, guid: {prefabGuid}, type: 3}}\n      propertyPath: {property}\n" +
                $"      value: {value}\n      objectReference: {{fileID: {reference}}}\n";
            string Instance(int id, string name, string edits) =>
                $"--- !u!1001 &{id}\nPrefabInstance:\n  m_Modification:\n    m_TransformParent: {{fileID: 0}}\n    m_Modifications:\n"
                + Modify(10, "m_Name", name) + edits
                + $"  m_SourcePrefab: {{fileID: 100100000, guid: {prefabGuid}, type: 3}}\n"
                + $"--- !u!114 &{id + 1} stripped\nMonoBehaviour:\n  m_PrefabInstance: {{fileID: {id}}}\n"
                + $"  m_CorrespondingSourceObject: {{fileID: {second}, guid: {prefabGuid}, type: 3}}\n"
                + $"  m_Script: {{fileID: 11500000, guid: {guid}, type: 3}}\n";
            File.WriteAllText(level, "%YAML 1.1\n" + ObjectAt(1, "Central") + Header(3, 1)
                + "  contador: 200\n" + start + Call(201, "Somar", 3, "m_IntArgument: 4")
                + Instance(100, "Esquerda", Modify(12, array + "data[0].m_Arguments.m_IntArgument", "11")
                    + Modify(12, array + "data[1].m_CallState", "0") + Modify(12, array + "data[2].m_Target", "", 3))
                + Instance(200, "Direita", Modify(12, "aoMudar.m_PersistentCalls.m_Calls.Array.size", "0"))
                + "--- !u!1 &202 stripped\nGameObject:\n  m_PrefabInstance: {fileID: 200}\n"
                + $"  m_CorrespondingSourceObject: {{fileID: 10, guid: {prefabGuid}, type: 3}}\n"
                + Header(203, 202) + start + Call(3, "Somar", 3, "m_IntArgument: 10")
                + Instance(300, "Sem receptor",
                    $"    m_RemovedComponents:\n    - {{fileID: {second}, guid: {prefabGuid}, type: 3}}\n"));

            var (plan, valid) = Task.Run(() => ConvertPackage(root, [level, model, script])).GetAwaiter().GetResult();
            Check(plan.Instances == 3 && plan.Prefabs.Count == 1 && plan.Scenes.Count == 1, "Importar as três instâncias no mesmo lote.");
            const string saved = "Eventos-Instancias.somnium";
            File.WriteAllText(saved, valid.ToJsonString());
            var reopened = Read(saved);
            Check(JsonNode.DeepEquals(valid, reopened) && File.ReadAllText(model) == source, "Preservar o projeto salvo e o arquivo .prefab original.");
            var prefab = reopened.Item("prefabs", plan.Prefabs.Single().S("id"))!;
            var scene = reopened.Item("scenes", plan.Scenes.Single().S("id"))!;
            JsonObject Node(string name) => scene.Objects("entities").Single(o => o.S("name") == name);
            static JsonObject Child(JsonObject scope, JsonObject parent) =>
                scope.Objects("entities").Single(o => o.S("parent") == parent.S("id"));
            static JsonObject[] CallsOf(JsonObject owner, string key) =>
                owner.Objects("components").First()["events"].Objects(key).ToArray();
            var original = prefab.Objects("entities").Single(o => o.S("name") == "Campainha");
            var central = Node("Central");
            var left = Node("Esquerda");
            var right = Node("Direita");
            var removed = Node("Sem receptor");
            Check(Child(scene, removed).A("components").Count == 1 && CallsOf(removed, "aoMudar").Length == 0 &&
                CallsOf(removed, "aoIniciar").Single().S("state") == "Off",
                "Um receptor removido não pode reaparecer ou desviar chamadas ao script vizinho.");
            Check(right.A("components").Count == 2 &&
                right.Objects("components").Last()["events"].Objects("aoIniciar").Single().S("target") == central.S("id") &&
                left.A("components").Count == 1 && original.A("components").Count == 1,
                "O componente de evento acrescentado à instância não pode modificar o modelo nem outra cópia.");
            var originalChild = Child(prefab, original);
            var leftChild = Child(scene, left);
            var rightChild = Child(scene, right);
            var receivers = new[] { originalChild, leftChild, rightChild };
            Check(receivers.Select(x => x.S("id")).Distinct().Count() == 3 &&
                receivers.SelectMany(x => x.Objects("components")).Select(c => c.S("id")).Distinct().Count() == 6,
                "Cada cópia precisa de IDs de objeto e de componentes independentes.");
            foreach (var (owner, child) in new[] { (original, originalChild), (left, leftChild), (right, rightChild) })
            {
                if (owner != original)
                    Check(owner.S("prefab") == prefab.S("id") && child["prefabLink"].S("root") == owner.S("id") &&
                        child["prefabLink"].S("source") == originalChild.S("id"), "Perda do vínculo com o prefab em " + owner.S("name"));
                var scripts = child.Objects("components").ToArray();
                var calls = CallsOf(owner, "aoIniciar");
                Check(scripts.Length == 2 && scripts[0]["values"].N("contador") == 100 && scripts[1]["values"].N("contador") == 20
                    && calls.Length == 4, "Componentes ou chamadas em falta em " + owner.S("name"));
                for (int i = 0; i < calls.Length; ++i)
                {
                    bool external = owner == left && i == 2;
                    var target = external ? central : child;
                    var recipient = external ? central.Objects("components").Single() : scripts[i == 3 ? 0 : 1];
                    int expected = i switch { 0 => owner == left ? 11 : 3, 1 => 1, 2 => 7, _ => 500 };
                    bool off = i == 3 || owner == left && i == 1;
                    Check(calls[i].S("target") == target.S("id") && calls[i].S("component") == recipient.S("id")
                        && calls[i].S("method") == "Somar" && calls[i].S("mode") == "int" && calls[i].N("argument") == expected
                        && calls[i].S("state") == (off ? "Off" : "RuntimeOnly"), $"Vínculo incorreto em {owner.S("name")}.aoIniciar[{i}].");
                }
                var changes = CallsOf(owner, "aoMudar");
                Check(owner == right ? changes.Length == 0 : changes.Length == 1 && changes[0].N("argument") == 2 &&
                    changes[0].S("target") == child.S("id") && changes[0].S("component") == scripts[1].S("id"),
                    "Array.size só deve esvaziar aoMudar da instância direita.");
            }
            var link = CallsOf(central, "aoIniciar").Single();
            Check(link.S("target") == rightChild.S("id") && link.S("component") == rightChild.Objects("components").Last().S("id")
                && link.N("argument") == 4, "MonoBehaviour stripped precisa identificar o segundo script da instância direita.");

            Task.Run(async () =>
            {
                using var game = new NativeSession(Path.Combine(root, "Runtime")) { Muted = true };
                await game.StartAsync(reopened, scene.S("id"));
                await game.TickAsync(2, new GameInput());
                string Result(JsonObject obj) => game.Scene.Item("entities", obj.S("id")).S("name");
                Check(Result(leftChild) == "Contagem 33" && Result(rightChild) == "Contagem 35" && Result(central) == "Contagem 217",
                    $"Contagens após reabrir e jogar. Esquerda {Result(leftChild)}, direita {Result(rightChild)}, central {Result(central)}.");
            }).GetAwaiter().GetResult();
            Check(JsonNode.DeepEquals(valid, reopened), "Jogar não deve alterar os vínculos salvos das instâncias ou do prefab.");
            Console.WriteLine("UnityEvent • três instâncias, scripts adicionados e removidos, substituições, referências cruzadas e reprodução do projeto reaberto.");
        }

        void Verify(string scenePath, string sourcePath)
        {
            var (plan, valid) = Task.Run(() => ConvertPackage(root, [scenePath, sourcePath])).GetAwaiter().GetResult();
            Check(plan.ImportedCalls == 8, "Esperados 8 vínculos. Recebidos " + plan.ImportedCalls + " " + string.Join(" ", plan.Notes.Keys));
            var scene = valid.Item("scenes", plan.Scenes.Single().S("id"))!;
            JsonObject Node(string name) => scene.Objects("entities").Single(o => o.S("name") == name);
            var receiverId = Node("Destino").Objects("components").Last().S("id");
            var fields = Node("Origem").Objects("components").Single()["events"]!.AsObject();
            var listeners = fields.Objects("aoIniciar").ToArray();
            var dynamic = fields.Objects("aoMudar").ToArray();
            Check(dynamic.Length == 2 && dynamic[0].S("mode") == "dynamic" && dynamic[0].S("component") == "$Light"
                && dynamic[0].S("target") == Node("Sol").S("id") && dynamic[1].S("component") == "$GameObject"
                && dynamic[1].B("argument"), "Ligação dinâmica ou booleana.");
            Check(listeners.Length == 6 && listeners.All(o => o.S("target") == Node("Destino").S("id") && o.S("component") == receiverId)
                && listeners[0].S("method") == "Limpar" && listeners[0].S("mode") == "void"
                && listeners[1].N("argument") == 12 && listeners[1].S("state") == "EditorAndRuntime"
                && listeners[2].N("argument") == 2.5 && listeners[3].S("argument") == "Sinal de maré"
                && listeners[4].S("argument") == Node("Arg").S("id") && listeners[5].S("state") == "Off",
                "Ordem, receptor, argumentos ou estados de UnityEvent divergentes.");
            Check(plan.Notes.Any(p => p.Key.Contains("Vínculo de evento omitido") && p.Value == 6), "Seis vínculos inválidos deveriam ser omitidos.");
            {
                var initial = valid.ToJsonString();
                Task.Run(async () =>
                {
                    using var game = new NativeSession(Path.Combine(root, "Runtime")) { Muted = true };
                    await game.StartAsync(valid, scene.S("id"));
                    await game.TickAsync(2, new GameInput());
                    var playing = game.Scene.Objects("entities").ToList();
                    Check(playing.Any(x => x.S("name") == "Contagem 12"), "Estado Off deve impedir a segunda soma.");
                    Check(playing.Any(x => x.S("name") == "Sinal de maré"), "Receptor com argumento GameObject e texto fixo.");
                    Check(!playing.Single(x => x.S("name") == "Sol")["light"].B("enabled", true), "Chamada dinâmica para a luz.");
                }).GetAwaiter().GetResult();
                Check(initial == valid.ToJsonString(), "A simulação deve preservar a autoria.");
            }
            File.WriteAllText("Eventos-importados.json", valid.ToJsonString());
            Console.WriteLine("UnityEvent • oito chamadas importadas e reabertas no teste de limites.");
        }
    }

    static void VerifyLinksWindow(UnityConversion plan, JsonObject valid, int index, string expected, string label)
    {
        string untouched = valid.ToJsonString();
        using var preview = new TransferWindow(plan, valid, true)
        {
            TopLevel = false, FormBorderStyle = FormBorderStyle.None, Visible = true
        };
        preview.CreateControl();
        preview.SelectEntry(index);
        var toggle = preview.Controls.OfType<Button>().Single(b => b.Text.StartsWith("Ver vínculos ("));
        var apply = preview.Controls.OfType<Button>().Single(b => b.Text == "Importar tudo");
        Check(toggle.Visible && apply.Enabled, "Prévia indisponível. " + preview.PreviewStatus);
        toggle.PerformClick();
        var field = preview.Controls.OfType<TextBox>().Single(t => t.AccessibleName == "Vínculos de eventos");
        Check(field.Visible && field.ReadOnly && field.Text.Contains(expected), "Vínculo ausente na prévia " + field.Text);
        using var screenshot = new Bitmap(preview.Width, preview.Height);
        preview.DrawToBitmap(screenshot, new(Point.Empty, screenshot.Size));
        screenshot.Save("Vínculos-" + label + ".png", ImageFormat.Png);
        toggle.PerformClick();
        Check(!field.Visible && apply.Enabled && valid.ToJsonString() == untouched, "A prévia deve preservar o projeto.");
    }
}
