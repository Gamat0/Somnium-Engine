// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    static void SceneGravityChecks()
    {
        string fixtures = Directory.CreateDirectory(Path.Combine("fixtures", "Gravidade-" + Id())).FullName;
        string root = Directory.CreateDirectory(Path.Combine(fixtures, "Planetas")).FullName;
        string settings = Directory.CreateDirectory(Path.Combine(root, "ProjectSettings")).FullName;
        string levels = Directory.CreateDirectory(Path.Combine(root, "Assets", "Cenas")).FullName;
        string file2 = Path.Combine(settings, "Physics2DSettings.asset"), file3 = Path.Combine(settings, "DynamicsManager.asset");
        const string header2 = "--- !u!19 &1\nPhysics2DSettings:\n";
        const string header3 = "--- !u!55 &1\nPhysicsManager:\n";
        const string source2 = header2 + "  m_Gravity: {x: 0, y: -4.25}\n  m_MaxTranslationSpeed: 100\n";
        const string source3 = "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n" + header3 +
            "  m_ClothGravity: {x: 0, y: -80, z: 0}\n  m_Gravity: {x: 0, y: 2.5e+0, z: 0}\n";
        File.WriteAllText(file2, source2);
        File.WriteAllText(file3, source3);
        string Body(int id, bool flat) => $"""
            --- !u!1 &{id}
            GameObject:
              m_Name: Corpo{id}
            --- !u!4 &{id + 1}
            Transform:
              m_GameObject: {Link(id)}
            --- !u!{(flat ? 61 : 65)} &{id + 2}
            BoxCollider{(flat ? "2D" : "")}:
              m_GameObject: {Link(id)}
            --- !u!{(flat ? 50 : 54)} &{id + 3}
            Rigidbody{(flat ? "2D" : "")}:
              m_GameObject: {Link(id)}
              {(flat ? "m_GravityScale: 0.5" : "m_UseGravity: 1")}
            """ + "\n";
        static string Link(int id) => $"{{fileID: {id}}}";
        string Make(string dir, string name, string contents)
        {
            string path = Path.Combine(Directory.CreateDirectory(dir).FullName, name + ".unity");
            File.WriteAllText(path, contents);
            return path;
        }
        string plane = Make(levels, "Plano", Body(1, true)), space = Make(levels, "Espaço", Body(1, false));
        string mix = Make(levels, "Mista", Body(1, true) + Body(11, false));
        var project = JsonNode.Parse("""
            {"scenes":[{"name":"Base","id":"base","gravity":-22,"gravityX":9,"gravityZ":-7,
             "maxTranslationSpeed2D":40,"entities":[{"id":"cam","camera":{}}]}]}
            """)!.AsObject();
        var catalog = JsonNode.Parse("""{"entity":{},"defaults":{"collider":{"type":"static","gravity":0}}}""")!.AsObject();
        var blank = project.Objects("scenes").Single();
        UnityConversion Import(params string[] files) => new(project, catalog, blank, UnityDocument.Open(files));
        static bool Notice(UnityConversion p, string text) => p.Notes.Keys.Any(n => n.Contains(text, StringComparison.Ordinal));
        const string speed = "maxTranslationSpeed2D";
        static bool NoAxes(JsonObject scene) => !scene.ContainsKey("gravityX") && !scene.ContainsKey("gravityZ");
        static bool NoExtras(JsonObject scene) => NoAxes(scene) && !scene.ContainsKey("maxTranslationSpeed2D");
        var plan = Import(plane, space, mix);
        Check(plan.Scenes[0].N(speed) == 100 && NoAxes(plan.Scenes[0]) && NoExtras(plan.Scenes[1]) &&
            NoExtras(plan.Scenes[2]) && blank.N("gravityX") == 9 && blank.N("gravityZ") == -7 && blank.N(speed) == 40,
            "Ler o teto 2D da origem, sem herdar eixos nem limites da cena de destino.");
        Check(plan.Scenes[0].S("mode") == "2D" && plan.Scenes[0].N("gravity") == -4.25 &&
            plan.Scenes[1].S("mode") == "3D" && plan.Scenes[1].N("gravity") == 2.5,
            "A cena deve ler o Y da própria dimensão, sem usar a gravidade de tecidos.");
        Check(plan.Scenes[2].S("mode") == "3D" && plan.Scenes[2].N("gravity") == 2.5 &&
            Notice(plan, "2D e 3D") && Notice(plan, "gravidade 3D"), "A cena mista usa e informa a gravidade 3D.");
        Check(plan.Scenes[0].Objects("entities").First()["collider"].N("gravity") == .5 &&
            plan.Scenes[1].Objects("entities").First()["collider"].N("gravity") == 1 &&
            project.A("scenes").Count == 1 && blank.N("gravity") == -22 && File.ReadAllText(file2) == source2 &&
            File.ReadAllText(file3) == source3, "Preservar os fatores dos corpos, a cena de destino e as fontes.");
        Console.WriteLine("GRAVIDADE-01 · dimensões, cena mista, tecidos, escala do corpo e destino OK.");

        // A configuração do projeto não faz parte da identidade de uma cena ou de um lote.
        var previous = new UnityConversion(project, catalog, blank,
            [UnityDocument.Parse("Plano", ".unity", "", File.ReadAllText(plane))]);
        var local = new UnityConversion(previous.Draft, catalog, blank, UnityDocument.Open([plane]));
        Check(local.Reused && JsonNode.DeepEquals(previous.Draft, local.Draft) && local.Scenes[0].N("gravity") == -9.81,
            "Uma cena importada antes de conhecer a origem mantém o vínculo do lote.");
        plan.Scenes[0]["gravity"] = -17;
        plan.Scenes[0]["gravityX"] = 7;
        plan.Scenes[0][speed] = 62;
        var reopened = JsonNode.Parse(plan.Draft.ToJsonString())!.AsObject();
        File.WriteAllText(file2, source2.Replace("-4.25", "-6.5").Replace("x: 0", "x: 3.25").Replace(": 100", ": 75"));
        var again = UnityDocument.Open([mix, space, plane]);
        var reused = new UnityConversion(reopened, catalog, blank, again);
        Check(reused.Reused && JsonNode.DeepEquals(reused.Draft, reopened) && reused.Scenes[0].N("gravity") == -17 &&
            Notice(reused, "gravidade das cenas existentes"), "Repetir um lote preserva a edição e a identidade anterior.");
        var copy = new UnityConversion(reopened, catalog, blank, again, explicitCopy: true);
        Check(!copy.Reused && copy.Scenes.Single(s => s.S("mode") == "2D").N("gravity") == -6.5 &&
            copy.Draft.A("unityImports").Count == 1 && reopened.A("scenes").Count == 4 &&
            new UnityConversion(copy.Draft, catalog, blank, again).Scenes[0].N("gravity") == -17,
            "Só a cópia explícita usa o novo ajuste, sem trocar o destino do lote.");
        var copy2D = copy.Scenes.Single(s => s.S("mode") == "2D");
        Check(copy2D.N("gravityX") == 3.25 && copy2D.N(speed) == 75 &&
            reused.Scenes[0].N("gravityX") == 7 && reused.Scenes[0].N(speed) == 62,
            "A cópia recebe novos eixos e limite, enquanto o lote original conserva as edições.");
        Check(!copy.Draft.ToJsonString().Contains("ProjectSettings") && !copy.Draft.ToJsonString().Contains("Planetas"),
            "Não gravar caminhos da origem na cena.");
        Console.WriteLine("GRAVIDADE-02 · reabertura, lote invertido, edição local e cópia explícita OK.");

        File.WriteAllText(file2, header2 + "  m_Gravity: {y: -3.125, x: -4}\n");
        File.WriteAllText(file3, header3 + "  m_Gravity: {x: 7, y: 0, z: -2}\n");
        var axes = Import(plane, space);
        Check(axes.Scenes[0].N("gravity") == -3.125 && axes.Scenes[1].N("gravity", -1) == 0 &&
            axes.Scenes[0].N("gravityX") == -4 && !axes.Scenes[0].ContainsKey("gravityZ") &&
            !axes.Scenes[0].ContainsKey(speed) && axes.Scenes[1].N("gravityX") == 7 &&
            axes.Scenes[1].N("gravityZ") == 2 && !Notice(axes, "Valores não importados"),
            "Preservar X = 7 e Y = 0 ao converter Z de -2 para 2. Não preencher um limite 2D ausente.");
        string other = Path.Combine(fixtures, "Outro");
        string otherSettings = Directory.CreateDirectory(Path.Combine(other, "ProjectSettings")).FullName;
        File.WriteAllText(Path.Combine(otherSettings, "Physics2DSettings.asset"), source2);
        string independent = Make(Path.Combine(other, "Assets"), "Paralelo", Body(1, true));
        string loose = Make(fixtures, "Avulsa", Body(1, true));
        string pack = Path.Combine(levels, "Avulso.unitypackage");
        File.WriteAllBytes(pack, Gzip(Tar(Group(99, "Assets/Cenas/Pacote.unity", File.ReadAllBytes(plane)))));
        var separate = Import(plane, independent, loose, pack);
        Check(separate.Scenes.Select(s => s.N("gravity")).SequenceEqual(new[] { -3.125, -4.25, -9.81, -9.81 }) &&
            NoExtras(separate.Scenes[2]) && NoExtras(separate.Scenes[3]) && Notice(separate, "sem origem local"), "Não emprestar configurações entre projetos, avulsos ou pacotes.");
        string quality = Path.Combine(settings, "QualitySettings.asset");
        File.WriteAllText(quality, "--- !u!47 &1\nQualitySettings:\n  m_CurrentQuality: 0\n");
        Check(Import(loose, quality).Scenes.Single().N("gravity") == -9.81,
            "O vínculo manual de qualidade não define a origem física de uma cena avulsa.");
        string nested = Path.Combine(levels, "Interno");
        Directory.CreateDirectory(Path.Combine(nested, "ProjectSettings"));
        string ambiguous = Make(Path.Combine(nested, "Assets"), "Dois projetos", Body(1, true));
        var uncertain = Import(ambiguous);
        Check(uncertain.Scenes.Single().N("gravity") == -9.81 && Notice(uncertain, "sem origem local"),
            "Não escolher arbitrariamente entre duas raízes possíveis.");
        Console.WriteLine("GRAVIDADE-03 · eixos, zero, origens independentes, pacote e ambiguidades OK.");

        void Reject(string input)
        {
            File.WriteAllText(file3, input);
            var invalid = Import(space);
            Check(invalid.Scenes.Single().N("gravity") == -9.81 && NoExtras(invalid.Scenes.Single()) &&
                Notice(invalid, "DynamicsManager.asset"),
                "Uma configuração inválida não pode alterar a gravidade nem passar despercebida.");
        }
        foreach (string bad in new[] { "{x: 0, y: 2}", "{x: 0, z: 0}", "{x: 0, y: 1, y: 2, z: 0}",
            "{x: NaN, y: -4, z: 0}", "{x: 0, y: Infinity, z: 0}", "{x: 0, y: 1e999, z: 0}",
            "{x: 0, y: 1000001, z: 0}", "{x: 0, y: 2,5, z: 0}", "{x: 0, y: 4, z: 0} extra" })
            Reject(header3 + "  m_Gravity: " + bad);
        Reject(header3 + "  m_ClothGravity: {x: 0, y: -1, z: 0}");
        Reject(source3 + "  m_Gravity: {x: 0, y: 4, z: 0}");
        Reject(source3 + "  m_Gravity : {x: 0, y: 4, z: 0}");
        Reject(source3 + source3);
        Reject(header2 + "  m_Gravity: {x: 0, y: 4, z: 0}");
        Reject(source3 + new string(' ', 1024 * 1024));
        File.WriteAllBytes(file3, [0xff, 0xfe, 0x00]);
        Check(Import(space).Scenes.Single().N("gravity") == -9.81, "Recusar configuração binária.");
        File.Delete(file3);
        var absent = Import(space);
        Check(absent.Scenes.Single().N("gravity") == -9.81 && Notice(absent, "DynamicsManager.asset"),
            "Não usar a gravidade 2D em 3D quando falta DynamicsManager.");
        File.WriteAllText(file2, header2 + "  m_Gravity: {x: 0, y: -3, z: 1}");
        var wrong = Import(plane);
        Check(wrong.Scenes.Single().N("gravity") == -9.81 && Notice(wrong, "Physics2DSettings.asset"),
            "Um vetor 3D não é uma configuração 2D válida.");
        Console.WriteLine("GRAVIDADE-04 · vetores, limites, arquivos ausentes, duplicados e malformados OK.");

        const string vector2 = header2 + "  m_Gravity: {x: -3.5, y: 13.25}\n";
        const string vector3 = header3 + "  m_Gravity: {x: 1.5, y: -4.25, z: 2}\n";
        File.WriteAllText(file2, vector2 + "  m_MaxTranslationSpeed: 1e-4\n");
        File.WriteAllText(file3, vector3 + "  m_MaxTranslationSpeed: 80\n");
        var worlds = Import(plane, space, mix);
        Check(worlds.Scenes[0].N("gravityX") == -3.5 && worlds.Scenes[0].N("gravity") == 13.25 &&
            !worlds.Scenes[0].ContainsKey("gravityZ") && worlds.Scenes[0].N(speed) == .0001,
            "Gravidade 2D e limite mínimo representável.");
        Check(worlds.Scenes.Skip(1).All(scene => scene.N("gravityX") == 1.5 && scene.N("gravity") == -4.25 &&
            scene.N("gravityZ") == -2 && !scene.ContainsKey(speed)) && Notice(worlds, "gravidade 3D"),
            "Cena 3D e cena mista invertem Z positivo uma vez, sem o limite 2D.");

        var savedWorlds = JsonNode.Parse(worlds.Draft.ToJsonString())!.AsObject();
        File.WriteAllText(file3, vector3.Replace("z: 2", "z: -5"));
        var sameFiles = UnityDocument.Open([mix, space, plane]);
        var sameWorlds = new UnityConversion(savedWorlds, catalog, blank, sameFiles);
        Check(sameWorlds.Reused && JsonNode.DeepEquals(sameWorlds.Draft, worlds.Draft) &&
            sameWorlds.Scenes.Count(s => s.S("mode") == "3D" && s.N("gravityZ") == -2) == 2,
            "Reabrir e repetir o lote preserva Z salvo mesmo após mudança na origem.");
        var copiedWorlds = new UnityConversion(savedWorlds, catalog, blank, sameFiles, explicitCopy: true);
        Check(!copiedWorlds.Reused && copiedWorlds.Scenes.Count(s => s.S("mode") == "3D" && s.N("gravityZ") == 5) == 2 &&
            !copiedWorlds.Scenes.Single(s => s.S("mode") == "2D").ContainsKey("gravityZ"),
            "A cópia explícita inverte o novo Z uma vez nas duas cenas espaciais e mantém a cena 2D sem Z.");

        File.WriteAllText(file2, header2 + "  m_Gravity: {x: -0, y: 0}\n  m_Outro:\n    m_MaxTranslationSpeed: 10\n");
        var still = Import(plane).Scenes.Single();
        Check(still.N("gravity", -1) == 0 && NoExtras(still), "Não herdar eixos nulos ou ler um teto aninhado.");
        File.WriteAllText(file3, header3 + "  m_Gravity: {x: 1000000, y: -1000000, z: -1e6}\n");
        var edge = Import(space).Scenes.Single();
        Check(edge.N("gravityX") == 1e6 && edge.N("gravity") == -1e6 && edge.N("gravityZ") == 1e6,
            "O intervalo de gravidade inclui ambos os extremos.");
        File.WriteAllText(file3, header3 + "  m_Gravity: {x: 1000001, y: -2, z: 3}\n");
        var large = Import(space);
        Check(!large.Scenes[0].ContainsKey("gravityX") && large.Scenes[0].N("gravity") == -2 &&
            large.Scenes[0].N("gravityZ") == -3 && Notice(large, "X fora do intervalo"),
            "Descartar apenas o eixo X fora do intervalo e avisar.");
        File.WriteAllText(file3, header3 + "  m_Gravity: {x: -3, y: 2, z: -1000001}\n");
        var negative = Import(space);
        Check(negative.Scenes[0].N("gravityX") == -3 && !negative.Scenes[0].ContainsKey("gravityZ") &&
            Notice(negative, "Z fora do intervalo"), "Descartar apenas o eixo Z fora do intervalo e avisar.");
        File.WriteAllText(file3, header3 + "  m_Gravity: {x: 3, y: -1000001, z: -4}\n");
        var yOutside = Import(space);
        Check(yOutside.Scenes[0].N("gravityX") == 3 && yOutside.Scenes[0].N("gravity") == -9.81 &&
            yOutside.Scenes[0].N("gravityZ") == 4 && Notice(yOutside, "Y fora do intervalo"),
            "Um Y fora da faixa usa a gravidade anterior de compatibilidade e mantém X e Z válidos.");
        Check(JsonNode.DeepEquals(worlds.Draft, JsonNode.Parse(worlds.Draft.ToJsonString())),
            "Preservar os campos opcionais após gravar e reler a cena em JSON.");
        Console.WriteLine("GRAVIDADE-05 · vetores 2D e 3D, cena mista e limites por eixo OK.");

        foreach (string limit in new[] { "0", "-3", "0.0000999", "1,5", "NaN", "Infinity", "1e9999", "1e100", "3.403e38", "",
            "3\n  m_MaxTranslationSpeed: 7" })
        {
            File.WriteAllText(file2, vector2 + "  m_MaxTranslationSpeed: " + limit + "\n");
            var invalid = Import(plane);
            Check(!invalid.Scenes[0].ContainsKey(speed) && invalid.Scenes[0].N("gravityX") == -3.5 &&
                invalid.Scenes[0].N("gravity") == 13.25 && Notice(invalid, "m_MaxTranslationSpeed"),
                "Teto inválido não deve substituir a gravidade nem preencher a opção.");
        }
        File.WriteAllText(file2, header2 + "  m_Gravity: {}\n  m_MaxTranslationSpeed: 2.5e1\n");
        var usable = Import(plane);
        Check(usable.Scenes[0].N("gravity") == -9.81 && NoAxes(usable.Scenes[0]) && usable.Scenes[0].N(speed) == 25 &&
            Notice(usable, "m_Gravity"), "Uma gravidade inválida não descarta um teto 2D válido.");
        Console.WriteLine("GRAVIDADE-06 · limite opcional, inválido e independente da gravidade OK.");

        string timeFile = Path.Combine(settings, "TimeManager.asset");
        const string time = "--- !u!5 &1\nTimeManager:\n";
        string full = new('f', 256), restricted = "e" + full[1..];
        string Wrapped(string hex) => "{_typeName: unsigned int, _data: " + hex + "}";
        void Models(bool modern3D, string bits)
        {
            string simulation = "  m_SimulationMode: 0\n", automatic = "  m_AutoSimulation: 1\n";
            File.WriteAllText(file2, header2 + (modern3D ? "  serializedVersion: 4\n" + automatic : "  serializedVersion: 5\n" + simulation) +
                "  m_Gravity: {x: 0, y: 0}\n  m_MaxTranslationSpeed: 100\n  m_LayerCollisionMatrix: " + bits + "\n");
            File.WriteAllText(file3, header3 + (modern3D ? "  serializedVersion: 23\n" + simulation : "  serializedVersion: 13\n" + automatic) +
                "  m_Gravity: {x: 0, y: -9.81, z: 0}\n  m_LayerCollisionMatrix: " + (modern3D ? Wrapped(bits) : bits) + "\n");
        }
        File.WriteAllText(timeFile, time + "  Fixed Timestep: 0.02\n  Maximum Allowed Timestep: 0.33333334\n  m_TimeScale: 1\n");
        foreach (bool modern3D in new[] { false, true })
        {
            Models(modern3D, full);
            var two = Import(plane);
            var three = Import(space);
            Check(two.Scenes[0].N("gravity", -1) == 0 && two.Scenes[0].N(speed) == 100 &&
                three.Scenes[0].N("gravity") == -9.81 && !Notice(three, "m_Gravity") && NoExtras(three.Scenes[0]),
                "Ler pela dimensão, preservar gravidade zero e distinguir a leitura válida do valor de reserva.");
            Check(Notice(two, $"{.02:G9} s") && Notice(three, "60 Hz") && Notice(modern3D ? three : two, "m_SimulationMode = 0") &&
                Notice(modern3D ? two : three, "m_AutoSimulation = 1"), "Explicar o passo original e o modo declarado em cada arquivo.");
            Check(!Notice(two, "m_LayerCollisionMatrix") && !Notice(three, "m_LayerCollisionMatrix") &&
                !Notice(two, "m_TimeScale"), "Um filtro sem restrição e a escala unitária dispensam aviso.");
            Models(modern3D, restricted);
            var mixed = Import(mix);
            Check(Notice(Import(plane), "pares de camadas") && Notice(mixed, "pares de camadas") &&
                Notice(mixed, modern3D ? "m_SimulationMode = 0" : "m_AutoSimulation = 1"),
                "Reconhecer a matriz direta e _data com um bit desligado. A cena mista segue a configuração 3D.");
        }
        Console.WriteLine("GRAVIDADE-07 · v13/v5, v23/v4, modos, passo escalar e matrizes OK.");

        const string rational = "  Fixed Timestep:\n    m_Count: 2822399\n    m_Rate:\n      m_Denominator: 1\n      m_Numerator: 141120000\n";
        File.WriteAllText(file2, source2 + "  m_AutoSimulation: 0\n");
        File.WriteAllText(file3, source3);
        File.WriteAllText(timeFile, time + rational + "  m_TimeScale: 0\n");
        var paused = Import(plane);
        Check(Notice(paused, $"{2822399d / 141120000:G9} s") && Notice(paused, "m_TimeScale = 0 (pausa)") && Notice(paused, "m_AutoSimulation = 0") &&
            paused.Scenes[0].N("gravity") == -4.25, "Reconhecer o passo racional, a pausa e a simulação automática desativada.");
        Check(!Notice(Import(space), "m_AutoSimulation") && !Notice(Import(space), "m_SimulationMode"),
            "Não deduzir um modo quando ele falta.");
        File.WriteAllText(timeFile, time + rational.Replace("2822399", "1").Replace("141120000", "120").Replace("Denominator: 1", "Denominator: 2"));
        Check(!Notice(Import(space), "60 Hz") && Notice(Import(plane), "m_AutoSimulation = 0"),
            "A fração 1 × 2 / 120 coincide com a Somnium. O modo manual continua visível.");
        foreach (var broken in new[] { "  Fixed Timestep: 0\n", "  Fixed Timestep: NaN\n",
            "  Fixed Timestep: 0.02\n  Fixed Timestep: 0.03\n", rational.Replace("141120000", "0"),
            rational.Replace("m_Rate:", "m_Unrelated:"), rational.Replace("m_Count: 2822399", "m_Count: -1") })
        {
            File.WriteAllText(timeFile, time + broken + "  m_TimeScale: 0\n");
            var badTime = Import(space);
            Check(Notice(badTime, "Fixed Timestep inválido") && Notice(badTime, "m_TimeScale = 0") &&
                badTime.Scenes[0].N("gravity") == 2.5, "Um passo inválido não descarta gravidade nem escala válidas.");
        }
        File.WriteAllText(timeFile, time + "  m_Extra:\n    Fixed Timestep: 1\n    m_TimeScale: 0\n");
        Check(!Notice(Import(space), "60 Hz"), "Ignorar homônimos aninhados e não supor campos ausentes.");
        File.WriteAllText(timeFile, time + "  Fixed Timestep: 0.01\n  m_TimeScale: -1\n");
        File.WriteAllText(file3, source3 + "  m_SimulationMode: 1\n  m_LayerCollisionMatrix: abc\n");
        var changed = Import(space);
        Check(Notice(changed, $"{.01:G9} s") && Notice(changed, "m_TimeScale inválido") && Notice(changed, "m_SimulationMode = 1") &&
            Notice(changed, "m_LayerCollisionMatrix inválida"), "Separar campos válidos de avisos independentes.");
        File.WriteAllText(timeFile, time + "  Fixed Timestep: 0.02\n  m_TimeScale: 1\n");
        File.WriteAllText(file3, source3 + "  m_AutoSimulation: 1\n  m_SimulationMode: 0\n");
        var conflict = Import(space);
        Check(Notice(conflict, "modo de simulação inválido ou ambíguo") && conflict.Scenes[0].N("gravity") == 2.5,
            "Não escolher arbitrariamente entre dois modos declarados.");
        File.WriteAllText(file3, source3);
        File.WriteAllText(Path.Combine(otherSettings, "TimeManager.asset"), time + "  Fixed Timestep: 0.025\n");
        var joined = Import(space, independent);
        Check(joined.Notes.Keys.Any(s => s.Contains("Espaço") && s.Contains($"{.02:G9} s")) &&
            joined.Notes.Keys.Any(s => s.Contains("Paralelo") && s.Contains($"{.025:G9} s")),
            "Distinguir a configuração de tempo de cada projeto no mesmo lote.");
        File.WriteAllText(timeFile, header2 + "  Fixed Timestep: 0.1\n");
        var wrongHeader = Import(space);
        Check(Notice(wrongHeader, "TimeManager.asset inválido") && wrongHeader.Scenes[0].N("gravity") == 2.5,
            "Não aceitar um documento de outra classe como arquivo de tempo.");
        File.WriteAllText(timeFile, time + "  Fixed Timestep: 0.02\n" + new string(' ', 1024 * 1024));
        Check(Notice(Import(space), "TimeManager.asset inválido"), "Recusar um arquivo de tempo maior que o limite do leitor.");
        File.Delete(timeFile);
        var noTime = Import(space);
        Check(!Notice(noTime, "60 Hz") && !Notice(noTime, "TimeManager") && noTime.Scenes[0].N("gravity") == 2.5,
            "Sem arquivo de tempo, manter a leitura anterior sem alegar um passo.");
        Check(new UnityConversion(changed.Draft, catalog, blank, UnityDocument.Open([space])).Reused &&
            !changed.Draft.ToJsonString().Contains("TimeManager"), "As configurações não entram na identidade nem no projeto.");
        Console.WriteLine("GRAVIDADE-08 · passo racional, zero, ausência, erros e reimportação OK.");
    }

    static void RenderSettingsChecks(string root)
    {
        SceneGravityChecks();
        string folder = Path.Combine("fixtures", "Projeto da ponte");
        string config = Directory.CreateDirectory(Path.Combine(folder, "ProjectSettings")).FullName;
        string assets = Directory.CreateDirectory(Path.Combine(folder, "Assets", "Settings")).FullName;
        string scene = Path.Combine(Directory.CreateDirectory(Path.Combine(folder, "Assets", "Scenes")).FullName, "Ponte.unity");
        string quality = Path.Combine(config, "QualitySettings.asset");
        string graphics = Path.Combine(config, "GraphicsSettings.asset");
        File.WriteAllText(scene, """
            --- !u!1 &1
            GameObject:
              m_Name: Ponte
            --- !u!4 &2
            Transform:
              m_GameObject: {fileID: 1}
            """);
        string Ref(int id) => $"{{fileID: 11400000, guid: {GuidOf(id)}, type: 2}}";
        const string None = "{fileID: 0}";
        void SetQuality(string desktop, int windows = 1, int current = 0) => File.WriteAllText(quality, $"""
            --- !u!47 &1
            QualitySettings:
              m_CurrentQuality: {current}
              m_QualitySettings:
              - serializedVersion: 5
                name: Mobile
                customRenderPipeline: {Ref(1)}
                excludedTargetPlatforms:
                - Standalone
              - serializedVersion: 5
                name: PC
                customRenderPipeline: {desktop}
              m_PerPlatformDefaultQuality:
                Standalone: {windows}
                WebGL: 0
                Android: 0
            """);
        void SetGraphics(string value) => File.WriteAllText(graphics, $"--- !u!30 &1\nGraphicsSettings:\n  m_CustomRenderPipeline: {value}\n");
        string Asset(string name, int id, string script, string scale, int shadow)
        {
            string path = Path.Combine(assets, name + ".asset");
            File.WriteAllText(path + ".meta", "fileFormatVersion: 2\nguid: " + GuidOf(id));
            File.WriteAllText(path, $"--- !u!114 &11400000\nMonoBehaviour:\n  m_Script: {{fileID: 11500000, guid: {script}, type: 3}}\n" +
                $"  k_AssetVersion: 14\n  m_RenderScale: {scale}\n  m_MainLightShadowmapResolution: {shadow}\n");
            return path;
        }
        const string urp = "bf2edee5c58d82540a51f03df9d42094";
        void Options(string path, int cascades, int enabled) => File.AppendAllText(path,
            $"  m_ShadowCascadeCount: {cascades}\n  m_RequireDepthTexture: {enabled}\n  m_RequireOpaqueTexture: {enabled}\n" +
            $"  m_AdditionalLightShadowsSupported: {enabled}\n  m_SoftShadowsSupported: {enabled}\n");
        Options(Asset("Celular", 1, urp, "0.8", 1024), 1, 0);
        Options(Asset("Computador", 2, urp, "1", 2048), 4, 1);
        Asset("Padrão", 3, "0cf1dab834d4ec34195b920ea7bbf9ec", "1", 4096);
        Asset("Próprio", 4, GuidOf(19), "1", 0);
        string Report()
        {
            var settings = UnityRenderSettings.Inspect([scene])!;
            return settings.Reports[settings.Selected];
        }
        SetGraphics(None);
        Check(Report().Contains("não resolvido"), "Não inferir Built-in sem QualitySettings.");
        SetQuality(Ref(2));
        var original = Read(Path.Combine(root, "Library", "space.somnium"));
        var catalog = Read(Path.Combine(root, "Library", "catalog.json"));
        string loose = Path.Combine("fixtures", "Avulsa.unity");
        File.Copy(scene, loose, true);
        var standalone = new UnityConversion(original, catalog, original.Objects("scenes").First(), UnityDocument.Open([loose]));
        using (var detached = new TransferWindow(standalone, standalone.Draft, true) { TopLevel = false })
        {
            Check(detached.Controls.OfType<Button>().Any(c => c.Text == "Pasta da Unity…") &&
                UnityRenderSettings.QualityFile(folder) == quality && UnityRenderSettings.QualityFile(assets) == null,
                "Consulta manual da pasta de uma cena avulsa.");
            Check(UnityDocument.Open([loose, quality]).Single().RenderSettings?.Selected == 1,
                "O vínculo manual não leu a qualidade Standalone do projeto escolhido.");
        }
        var docs = UnityDocument.Open([scene, quality, graphics]);
        Check(docs.Length == 1, "Arquivos de configuração entraram no lote como recursos.");
        var first = new UnityConversion(original, catalog, original.Objects("scenes").First(), docs);
        using var form = new TransferWindow(first, first.Draft, true) { TopLevel = false };
        var selector = form.Controls.OfType<ComboBox>().Single(c => c.AccessibleName == "Qualidade da origem Unity");
        var report = form.Controls.OfType<TextBox>().Single(c => c.AccessibleName == "Resumo da conversão");
        Check(selector.SelectedIndex == 1 && report.Text.Contains("Qualidade → URP · Computador.asset") &&
            report.Text.Contains("2048 px") && report.Text.Contains("Editor · 0 · Mobile"), "Nível do Windows e nível atual distintos.");
        var target = form.Controls.OfType<ComboBox>().Single(c => c.AccessibleName == "Plataforma da origem Unity");
        string desktopReport = report.Text, draft = first.Draft.ToJsonString();
        Check(target.Text == "Windows" && desktopReport.Contains("4 cascatas") && desktopReport.Contains("escala 1 ·") &&
            desktopReport.Contains("profundidade sim") && desktopReport.Contains("opacos sim") &&
            desktopReport.Contains("sombras adicionais sim") && desktopReport.Contains("sombras suaves sim"),
            "O diagnóstico deve mostrar as opções do perfil do Windows.");
        target.SelectedItem = "WebGL";
        Check(selector.SelectedIndex == 0 && report.Text.Contains("Celular.asset") && report.Text.Contains("1024 px") &&
            report.Text.Contains($"escala {0.8f:0.###} ·") && report.Text.Contains("1 cascata") &&
            report.Text.Contains("profundidade não") && report.Text.Contains("opacos não") &&
            report.Text.Contains("sombras adicionais não") && report.Text.Contains("sombras suaves não") &&
            !report.Text.Contains("Computador.asset"), "WebGL deve usar o perfil móvel mesmo com GraphicsSettings vazio.");
        target.SelectedItem = "Windows";
        Check(selector.SelectedIndex == 1 && report.Text == desktopReport && first.Draft.ToJsonString() == draft,
            "Voltar ao perfil inicial não altera o projeto nem retém opções do outro nível.");
        selector.SelectedIndex = 0;
        Check(target.Text == "Manual" && report.Text.Contains("Celular.asset"), "Comparar qualidade na prévia.");
        selector.SelectedIndex = 1;
        target.SelectedItem = "Editor";
        Check(selector.SelectedIndex == 0, "A qualidade gravada no editor é independente do Windows.");
        target.SelectedItem = "Windows";
        target.SelectedItem = "Android";
        Check(selector.SelectedIndex == 0 && report.Text.Contains("Celular.asset"), "Padrão do Android.");
        target.SelectedItem = "WebGL";
        Check(form.PipelineReport?.StartsWith("WebGL · ") == true, "Identificar a plataforma mesmo com o mesmo nível.");
        Console.WriteLine("RENDER-02 · plataformas, qualidade da origem, cascatas e texturas sem alterar o destino OK.");
        SetGraphics(Ref(3));
        Check(Report().Contains("Computador.asset"), "Uma atribuição de qualidade tem precedência.");
        SetQuality(None);
        Check(Report().Contains("GraphicsSettings → HDRP"), "Padrão do GraphicsSettings não resolvido.");
        var same = new UnityConversion(first.Draft, catalog, original.Objects("scenes").First(), UnityDocument.Open([scene]));
        Check(same.Reused && same.RenderSettings!.Reports[1].Contains("HDRP") &&
            same.RenderSettings.Reports[0].Contains("Qualidade → URP · Celular.asset") &&
            JsonNode.DeepEquals(same.Draft, first.Draft),
            "A revisão de qualidade duplicou uma cena ou usou configuração antiga.");
        SetQuality(Ref(6));
        Check(Report().Contains(GuidOf(6)) && !Report().Contains("HDRP"), "GUID ausente não deve usar fallback.");
        SetQuality(Ref(4));
        Check(Report().Contains("desconhecido"), "Script de pipeline desconhecido.");
        SetQuality(None);
        SetGraphics(None);
        Check(Report().Contains("Built-in"), "As duas referências estão vazias.");
        SetGraphics(Ref(6));
        Check(Report().Contains("não resolvido") && !Report().Contains("Built-in"), "Referência perdida em Graphics.");
        SetQuality(Ref(1), 15);
        Check(Report().Contains("não resolvido"), "Índice Standalone inválido.");
        SetGraphics(None);
        SetQuality(Ref(2), current: 1);
        var saved = UnityRenderSettings.Inspect([scene])!;
        Check(saved.Targets.Single(t => t.Name == "Editor").Level == 1 &&
            saved.Targets.Single(t => t.Name == "WebGL").Level == 0 &&
            saved.Reports[1].Contains("Computador.asset") && saved.Reports[0].Contains("Celular.asset"),
            "O perfil salvo no editor não deve substituir o padrão WebGL.");
        File.AppendAllText(quality, "\n    WebGL: 1\n");
        var ambiguous = UnityRenderSettings.Inspect([scene])!;
        Check(ambiguous.Targets.Single(t => t.Name == "WebGL").Level == -1 && Report().Contains("Computador.asset"),
            "Padrão repetido não pode contaminar outras plataformas.");
        var invalid = new UnityConversion(first.Draft, catalog, original.Objects("scenes").First(), UnityDocument.Open([scene]));
        using (var preview = new TransferWindow(invalid, invalid.Draft, true) { TopLevel = false })
        {
            var platform = preview.Controls.OfType<ComboBox>().Single(c => c.AccessibleName == target.AccessibleName);
            var level = preview.Controls.OfType<ComboBox>().Single(c => c.AccessibleName == selector.AccessibleName);
            platform.SelectedItem = "WebGL";
            Check(level.SelectedIndex == -1 && preview.PipelineReport?.Contains("WebGL sem nível válido") == true,
                "Não exibir outro perfil quando o padrão é ambíguo.");
            level.SelectedIndex = 0;
            Check(platform.Text == "Manual" && preview.PipelineReport?.Contains("Celular.asset") == true,
                "Permitir análise explícita mesmo sem padrão de plataforma.");
        }
        Options(Asset("Compartilhado", 5, urp, "1", 1024), 1, 0);
        File.WriteAllText(quality, "--- !u!47 &1\nQualitySettings:\n  m_CurrentQuality: 5\n  m_QualitySettings:\n" +
            string.Concat(Enumerable.Range(0, 6).Select(i =>
                $"  - serializedVersion: 5\n    name: Faixa {i}\n    customRenderPipeline: {Ref(5)}\n")) +
            "  m_PerPlatformDefaultQuality:\n    Standalone: 5\n    WebGL: 3\n    Android: 2\n");
        var shared = UnityRenderSettings.Inspect([scene])!;
        Check(shared.Selected == 5 && shared.Targets.Single(t => t.Name == "WebGL").Level == 3 &&
            shared.Targets.Single(t => t.Name == "Android").Level == 2 && shared.Reports.Length == 6 &&
            shared.Reports.All(r => r.Contains("Qualidade → URP · Compartilhado.asset")),
            "Os seis níveis podem compartilhar um único perfil.");
        SetQuality(Ref(2));
        const string grid = "  m_ColorGradingMode: 0\n  m_ColorGradingLutSize: 32\n";
        var mobile = Path.Combine(assets, "Celular.asset");
        var desktop = Path.Combine(assets, "Computador.asset");
        string oldMobile = File.ReadAllText(mobile);
        string oldDesktop = File.ReadAllText(desktop);
        var lens = Path.Combine(Path.GetDirectoryName(scene)!, "Lente.unity");
        File.WriteAllText(lens, File.ReadAllText(scene) + "\n" + """
            --- !u!20 &3
            Camera:
              m_GameObject: {fileID: 1}
              m_Enabled: 1
            --- !u!114 &4
            MonoBehaviour:
              m_GameObject: {fileID: 1}
              m_Enabled: 1
              m_Script: {fileID: 11500000, guid: a79441f348de89743a2939f4d699eac1, type: 3}
              m_RenderPostProcessing: 1
            """);
        bool UsesGrade(params string[] files)
        {
            var import = new UnityConversion(original, catalog, original.Objects("scenes").First(), UnityDocument.Open(files));
            var view = import.Scenes.Single().Objects("entities").Single(o => o["camera"] != null)["camera"]!.AsObject();
            Check(view.S("pipelineData") == "urp" && view.B("postProcessing"), "A câmera não recebeu o perfil de origem.");
            Check(view.ContainsKey("colorGradingMode") == view.ContainsKey("colorGradingLutSize"), "Gradação incompleta.");
            return view.S("colorGradingMode") == "ldr" && view.N("colorGradingLutSize") == 32;
        }
        File.WriteAllText(desktop, oldDesktop.TrimEnd() + "\n" + grid);
        Check(!UsesGrade(lens), "Nível sem gradação explícita.");
        File.WriteAllText(mobile, oldMobile.TrimEnd() + "\n" + grid);
        Check(UsesGrade(lens), "A gradação é comum aos dois níveis.");
        string looseLens = Path.Combine("fixtures", "AvulsaLente.unity");
        File.Copy(lens, looseLens, true);
        Check(!UsesGrade(looseLens, quality), "Um relatório anexado a uma cena avulsa não define o perfil de cor.");
        SetQuality(None);
        SetGraphics(Ref(2));
        Check(UsesGrade(lens), "A atribuição global resolve o nível sem referência própria.");
        SetQuality(Ref(2));
        foreach (var other in new[] { grid.Replace("Mode: 0", "Mode: 1"), grid.Replace("32", "16"), grid + grid })
        {
            File.WriteAllText(mobile, oldMobile.TrimEnd() + "\n" + other);
            Check(!UsesGrade(lens), "Gradação divergente ou repetida aplicada à câmera.");
        }
        File.WriteAllText(mobile, oldMobile);
        File.WriteAllText(desktop, oldDesktop);
        Asset("Duplicado", 2, urp, "1", 2048);
        Check(Report().Contains("duplicado"), "Dois arquivos com o mesmo GUID.");
        File.WriteAllBytes(quality, new byte[1024 * 1024 + 1]);
        Check(Report().Contains("não resolvido"), "Limite de leitura de qualidade.");
        Console.WriteLine("RENDER-01 · níveis, relatório, URP, HDRP, Built-in, referências ausentes, cópia e limites OK.");
    }
}
