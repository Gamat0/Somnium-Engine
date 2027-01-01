// SPDX-License-Identifier: MIT
using static Somnium.Windows.PanelChecks;
using System.Text;

namespace Somnium.Windows;

internal static class PackagesChecks
{
    static string folder = "";
    static JsonObject Project(string key) => Read(Path.Combine(folder, key + ".somnium"));
    static JsonObject Verify(PackagePlan plan, NativeSession session) => plan.Verify(session).GetAwaiter().GetResult();
    static PackageArchive Entire(JsonObject source)
    {
        var files = new PackageCatalog(source);
        return new PackageArchive(files, files.Select(files.Items.Keys));
    }

    [STAThread]
    public static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        WindowsFormsSynchronizationContext.AutoInstall = false;
        folder = Path.Combine(args[0], "build/d3d12/Library");
        using var session = new NativeSession { Muted = true };
        foreach (string key in new[] { "prism", "doors", "stars", "archipelago", "boreal", "orbit" })
        {
            var source = Project(key);
            var destination = Project("flat");
            var archive = PackageArchive.Parse(Entire(source).Encode());
            var plan = new PackagePlan(destination, archive);
            var accepted = Verify(plan, session);
            Check(destination.A("scripts").Count == 0 && destination.A("assets").Count == 0, "Prévia sem mutações");
            plan.Apply(accepted);
            foreach (string kind in PackageCatalog.Kinds)
                Check(destination.A(kind).Count == source.A(kind).Count, key + "   " + kind);
            var repeat = new PackagePlan(destination, archive);
            Check(repeat.Added == 0, key + " duplicou itens na segunda importação");
            Console.WriteLine(key + "   itens validados e reutilizados    " + plan.Added);
        }

        var orbit = new PackageCatalog(Project("orbit"));
        var pilot = orbit.Items.Values.Single(i => i.Name == "Piloto.cs");
        var dependencies = orbit.Select([pilot.Key]);
        Check(dependencies.Items.Any(i => i.Name == "Pulso" && i.Key.Kind == "prefabs") &&
            dependencies.Items.Any(i => i.Name == "Pulso.cs"), "Dependências de Instantiate e do prefab");
        var comment = Project("orbit");
        var changed = comment.Item("scripts", pilot.Key.Id)!;
        changed["code"] = changed.S("code") + "\n// Sonda e Instantiate(\"Sonda\", pos)\n/* Ondas */\n";
        var filtered = new PackageCatalog(comment).Select([pilot.Key]);
        Check(!filtered.Items.Any(i => i.Name is "Sonda" or "Sonda.cs" or "Ondas.cs"), "Comentários não criam dependências");
        var dropped = new PackageArchive(orbit, dependencies).Manifest();
        dropped.A("prefabs").Clear();
        Reject(() => PackageArchive.Parse(JsonSerializer.SerializeToUtf8Bytes(dropped)));
        var boreal = new PackageCatalog(Project("boreal"));
        var relay = boreal.Items.Values.Single(i => i.Name == "BorealRelay.cs");
        var sourceSet = boreal.Select([relay.Key]);
        Check(sourceSet.Items.Any(i => i.Name == "BorealMission.cs") && sourceSet.Items.Any(i => i.Name == "BorealAntenna.cs"),
            "Dependências C# indiretas");

        var record = Entire(Project("doors"));
        string path = Path.GetFullPath("troca.somniumpack");
        var bytes = record.Encode();
        PackageArchive.Save(path, bytes);
        Check(PackageArchive.ReadFile(path).Catalog.Items.Count == record.Catalog.Items.Count, "Arquivo local");
        bool collision = false;
        try { PackageArchive.Save(path, [1]); } catch (IOException) { collision = true; }
        Check(collision && File.ReadAllBytes(path).SequenceEqual(bytes), "Proteção de arquivo existente");
        var manifest = record.Manifest();
        void Invalid() => Reject(() => PackageArchive.Parse(JsonSerializer.SerializeToUtf8Bytes(manifest)));
        manifest["version"] = 2; Invalid();
        manifest["version"] = 1;
        manifest["scriptPath"] = "../test"; Invalid();
        manifest.Remove("scriptPath");
        var media = manifest.A("assets")[0]!.AsObject();
        media["data"] = "data:image/png;base64,ZmFrZQ=="; Invalid();
        media["id"] = "../invalid"; Invalid();
        Reject(() => PackageArchive.Parse(new byte[PackageArchive.Limit + 1]));
        bool duplicate = false;
        try { PackageArchive.Parse(Encoding.UTF8.GetBytes("{\"version\":1," + record.Manifest().ToJsonString()[1..])); }
        catch (Exception ex) when (ex is JsonException or InvalidDataException or ArgumentException) { duplicate = true; }
        Check(duplicate, "Propriedade JSON repetida");
        var unknown = record.Manifest();
        unknown.A("assets")[0]!["path"] = "desconhecido";
        Reject(() => PackageArchive.Parse(JsonSerializer.SerializeToUtf8Bytes(unknown))
            .ValidateStandalone(session).GetAwaiter().GetResult());
        TestCollisions(session);
        using var panel = new PackagesDialog(Project("flat"), "");
        Prepare(panel);
        panel.PreviewArchive(new PackageArchive(orbit, dependencies));
        Draw(panel, "packages");
        Check(panel.Plan?.Added == dependencies.Items.Length, "Seleção da prévia");
        var library = Child<DockSurface>(panel, "library");
        var click = library.Targets.First(t => t.Tip.StartsWith("Desmarcar Piloto.cs")).Area;
        library.Exercise(new Point(click.Left + 12, click.Top + 10));
        Check(panel.Plan == null, "Desmarcar a única raiz remove dependências automáticas");
        panel.PreviewArchive(Entire(Project("prism")));
        panel.ClientSize = new Size(948, 549);
        Draw(panel, "packages-min");
        Console.WriteLine("Pacotes • dependências e recusas de entradas inválidas verificadas.");
    }

    static void TestCollisions(NativeSession session)
    {
        var origin = Project("prism");
        var obj = origin.A("scenes")[0].Objects("entities").First(o => o.S("name") == "Piso").DeepClone().AsObject();
        string local = obj.S("id"), materialId = obj["mesh"].S("material"), imageId = obj["mesh"].S("asset");
        var script = new JsonObject
        {
            ["id"] = "script-test", ["name"] = "PacoteTeste.cs", ["code"] = """
                using Somnium;
                public class PacoteTeste : SomniumBehaviour
                {
                    public GameObject target;
                    public string text;
                    static PacoteTeste() { throw new System.Exception("Este construtor não deve ser executado."); }
                }
                """
        };
        origin.A("scripts").Add(script);
        obj["components"] = new JsonArray(new JsonObject
        {
            ["id"] = "component", ["script"] = script.S("id"), ["enabled"] = true,
            ["values"] = new JsonObject { ["target"] = local, ["text"] = imageId }
        });
        obj["script"] = new JsonObject { ["code"] = "-- spawn('inexistente',0,0,0)\nerror('Este código não deve ser executado.')" };
        JsonObject Rule(string action, string target) => new()
        {
            ["when"] = "click", ["test"] = "", ["action"] = action, ["value"] = "", ["target"] = target, ["once"] = true
        };
        var second = obj.DeepClone().AsObject();
        obj["rules"] = new JsonArray(Rule("spawn", "prefab-b"), Rule("scene", origin.S("start")));
        second["rules"] = new JsonArray(Rule("spawn", "prefab-a"));
        JsonObject Prefab(string id, string label, JsonObject entity) => new()
            { ["id"] = id, ["name"] = label, ["entities"] = new JsonArray(entity) };
        origin.A("prefabs").Add(Prefab("prefab-a", "Pacote A", obj));
        origin.A("prefabs").Add(Prefab("prefab-b", "Pacote B", second));
        var catalog = new PackageCatalog(origin);
        var packed = new PackageArchive(catalog, catalog.Select([new("prefabs", "prefab-a")]));
        var file = PackageArchive.Parse(packed.Encode());
        Check(file.Selection.Items.Length == 5 && file.Selection.Included == 4, "Fechamento transitivo e regras cíclicas");
        var missing = packed.Manifest();
        missing.A("assets").Clear();
        Reject(() => PackageArchive.Parse(JsonSerializer.SerializeToUtf8Bytes(missing)));
        var destination = Project("space");
        var media = origin.Item("assets", imageId)!.DeepClone().AsObject();
        media["data"] = origin.Objects("assets").First(a => a.S("id") != imageId).S("data");
        destination.A("assets").Add(media);
        destination.A("materials").Add(origin.Item("materials", materialId)!.DeepClone());
        destination.A("scripts").Add(new JsonObject
            { ["id"] = "script-test", ["name"] = "Local.cs", ["code"] = "public class Local {}" });
        destination.A("prefabs").Add(Prefab("prefab-a", "Pacote A",
            destination.A("scenes")[0]!.A("entities")[0]!.DeepClone().AsObject()));
        var snapshot = destination.ToJsonString();
        Reject(() => new PackagePlan(destination, file));
        var scenes = new Dictionary<string, string> { [origin.S("start")] = destination.S("start") };
        var plan = new PackagePlan(destination, file, scenes);
        Check(plan.Remapped == 4, "Colisões de IDs de recurso, material, script e prefab");
        var valid = Verify(plan, session);
        Check(destination.ToJsonString() == snapshot, "A validação alterou o projeto original");
        plan.Apply(valid);
        string Mapped(string kind, string id) => plan.Entries[new(kind, id)].Id;
        var first = destination.Item("prefabs", Mapped("prefabs", "prefab-a"))!.A("entities")[0]!;
        var b = destination.Item("prefabs", Mapped("prefabs", "prefab-b"))!.A("entities")[0]!;
        var component = first.A("components")[0]!;
        Check(first["mesh"].S("asset") == Mapped("assets", imageId) &&
            first["mesh"].S("material") == Mapped("materials", materialId) &&
            component.S("script") == Mapped("scripts", "script-test") &&
            component["values"].S("target") == local && component["values"].S("text") == imageId,
            "Remapeamento tipado, referências locais e campos de texto");
        Check(first.A("rules")[1].S("target") == destination.S("start") &&
            b.A("rules")[0].S("target") == Mapped("prefabs", "prefab-a"), "Cenas e spawns remapeados");
        Check(new PackagePlan(destination, file, scenes).Added == 0, "Reimportação após colisões");
        var conflict = destination.DeepClone().AsObject();
        conflict.Item("scripts", Mapped("scripts", "script-test"))!["code"] = "public class Outro {}";
        Reject(() => new PackagePlan(conflict, file, scenes));
        var corrupt = packed.Manifest();
        corrupt.A("scripts")[0]!["code"] = "class Incompleta {";
        var bad = PackageArchive.Parse(JsonSerializer.SerializeToUtf8Bytes(corrupt));
        var untouched = Project("space");
        var invalid = new PackagePlan(untouched, bad, scenes);
        Reject(() => Verify(invalid, session));
        Check(untouched.A("assets").Count == 0, "Falha de compilação alterou a biblioteca");
        // Um corpo local pode ter o mesmo identificador de um prefab que precisou
        // ser remapeado. Somente os campos de referência à biblioteca devem mudar.
        var linked = origin.DeepClone().AsObject();
        var parent = linked.Item("prefabs", "prefab-b")!;
        var root = parent.A("entities")[0]!.AsObject();
        root.Remove("rules");
        var otherBody = root.DeepClone().AsObject();
        otherBody["id"] = "prefab-a";
        otherBody.Remove("components");
        otherBody.Remove("script");
        otherBody["name"] = "Outro corpo";
        JsonObject Action(string action, string target, string next) =>
            new() { ["id"] = action, ["x"] = 0, ["y"] = 0, ["next"] = next, ["kind"] = "action",
                    ["action"] = action, ["target"] = target, ["value"] = "" };
        root["logic"] = new JsonObject
        {
            ["version"] = 1, ["enabled"] = true,
            ["nodes"] = new JsonArray(Action("spawn", "prefab-a", "disable"), Action("scene", origin.S("start"), ""),
                Action("disable", "prefab-a", "scene"), new JsonObject { ["id"] = "input", ["x"] = -10,
                    ["y"] = 5, ["next"] = "spawn", ["kind"] = "event", ["when"] = "click", ["test"] = "", ["once"] = false })
        };
        JsonObject Joint(string target) => new()
        {
            ["kind"] = "distance", ["target"] = target, ["anchor"] = new JsonArray(0, 1, 0),
            ["distance"] = 1, ["stiffness"] = 1, ["damper"] = 0, ["connected"] = true
        };
        var joint = Joint("prefab-a");
        root["collider"]!["joint"] = joint;
        otherBody["collider"]!["joint"] = Joint("");
        parent.A("entities").Add(otherBody);
        var extended = new PackageCatalog(linked);
        var extendedArchive = new PackageArchive(extended, extended.Select([new("prefabs", "prefab-b")]));
        var otherProject = Project("space");
        otherProject.A("prefabs").Add(destination.Item("prefabs", "prefab-a")!.DeepClone());
        var mapped = new PackagePlan(otherProject, extendedArchive, new Dictionary<string, string>
            { [linked.S("start")] = otherProject.S("start") });
        var draft = Verify(mapped, session);
        var body = draft.Item("prefabs", "prefab-b")!.A("entities")[0]!;
        var nodes = body["logic"].A("nodes");
        Check(nodes[0].S("target") == mapped.Entries[new("prefabs", "prefab-a")].Id &&
            nodes[0].S("target") != "prefab-a" && nodes[1].S("target") == otherProject.S("start") &&
            nodes[2].S("target") == "prefab-a" && nodes[3].S("next") == "spawn" &&
            body["collider"]?["joint"].S("target") == "prefab-a" &&
            draft.Item("prefabs", "prefab-b")!.A("entities")[1]!["collider"]!["joint"]!.S("target", "missing") == "",
            "Vínculos de lógica, juntas e referências locais");
        joint["target"] = "outside";
        Reject(() => new PackageCatalog(linked).Select([new("prefabs", "prefab-b")]));
        Console.WriteLine("Pacotes • colisões, ciclos, remapeamento e isolamento verificados.");
    }
}
