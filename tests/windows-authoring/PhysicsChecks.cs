// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal static partial class AuthoringChecks
{
    static void CheckHingeData(PhysicsModel source, string target)
    {
        var scene = Copy(source.Scene);
        var other = Get(scene, target);
        other["rotation"] = new JsonArray(15, -25, 57);
        other["scale"] = new JsonArray(-2, .5, 3);
        var owner = Get(scene, source.Selected);
        owner["rotation"] = new JsonArray(-35, 17, 73);
        owner["scale"] = new JsonArray(.25, 2, -1);
        var m = new PhysicsModel(scene, Catalog, source.Selected);
        m.Set(m.Collider!, "friction", .25);
        m.SeparateGrip(true);
        Near(m.Collider!.N("staticFriction"), .25, "O atrito estático começa com o dinâmico");
        m.Set(m.Collider!, "staticFriction", .8);
        Reject(() => m.Set(m.Collider!, "staticFriction", 4.1), "atrito estático inválido");
        m.SeparateGrip(false);
        Verify(!m.Collider!.ContainsKey("staticFriction"), "Voltar ao atrito único");
        m.History(false);
        Near(m.Collider!.N("staticFriction"), .8, "Desfazer restaura o atrito independente");
        m.ConfigureJoint("hinge");
        var j = m.Joint!;
        m.Axis("pivot", 0, .75);
        m.Axis("pivot", 1, -.25);
        m.Axis("axis", 0, 1);
        m.Axis("axis", 2, 0);
        Reject(() => m.Axis("axis", 0, 0), "eixo nulo");
        m.FitJoint();
        var point = PhysicsModel.PivotPoint(m.Target!, j, false);
        void At(Vector3 expected, string message) =>
            Near(Vector3.Distance(PhysicsModel.AnchorPoint(m.Scene, m.Joint!), expected), 0, message, .00025);
        At(point, "Ajustar a dobradiça no mundo");
        m.Set(j, "target", target);
        At(point, "Conectar preserva âncora em alvo com escala espelhada");
        var move = new Vector3(.5f, -.625f, 0);
        m.Drag(3, SceneData.Vec(j["anchor"]), Vector3.One, move, false);
        At(point + move, "Arrastar em XY respeita os eixos locais do alvo");
        m.History(false);
        At(point, "Desfazer o arrasto");
        m.History(true);
        At(point + move, "Refazer o arrasto");
        m.ConfigureJoint("spring");
        At(point + move, "Trocar para mola preserva âncora no mundo");
        m.ConfigureJoint("hinge");
        At(point + move, "Reconectar dobradiça preserva âncora");
        m.FitJoint();
        At(point, "Ajuste com alvo");
        j = m.Joint!;
        m.Set(j, "target", "");
        At(point, "Desconectar sem deslocar o pivô");
        m.Set(j, "motor", true);
        m.Set(j, "motorTorque", 25);
        m.Set(j, "motorSpeed", -120);
        m.Set(j, "spring", true);
        m.Set(j, "springStrength", 24);
        m.Set(j, "springDamper", 4);
        m.Set(j, "springTarget", 60);
        m.Set(j, "useAcceleration", true);
        Reject(() => m.Set(j, "springTarget", 181), "alvo angular inválido");
        Reject(() => m.Set(j, "springDamper", -1), "amortecimento negativo");
        m.Set(j, "limits", true);
        m.Set(j, "minAngle", -15);
        m.Set(j, "maxAngle", 35);
        Reject(() => m.Set(j, "motorTorque", -1), "torque negativo");
        Reject(() => m.Set(j, "minAngle", 36), "limites invertidos");
        var reopened = JsonNode.Parse(m.Scene.ToJsonString())!.AsObject();
        var saved = Get(reopened, m.Selected)["collider"]!.AsObject();
        Verify(JsonNode.DeepEquals(saved["joint"], j), "Persistência dos parâmetros da dobradiça");
        Near(saved.N("friction"), .25, "Atrito dinâmico após reabrir");
        Near(saved.N("staticFriction"), .8, "Atrito estático após reabrir");
        Verify(source.Joint == null && !source.Collider!.ContainsKey("staticFriction"), "Edição isolada da cena original");
    }

    static void CheckCenterOfMass(PhysicsModel source)
    {
        var scene = Copy(source.Scene);
        var entity = Get(scene, source.Selected);
        entity["scale"] = new JsonArray(-2, .5, 3);
        entity["collider"]!["offset"] = new JsonArray(.25, -3, 2);
        entity["collider"]!["sensor"] = false;
        var model = new PhysicsModel(scene, Catalog, source.Selected);
        var body = model.Collider!;
        Reject(() => model.Set(body, "centerOfMass", new JsonArray(0, 1)), "centro incompleto");
        Reject(() => model.Axis("centerOfMass", 1, -1000001), "centro fora dos limites");
        if (model.Flat) Reject(() => model.Axis("centerOfMass", 2, 1), "centro Z em 2D");
        Verify(!model.Modified && !model.CanUndo, "Centro automático não cria dados ao abrir");
        model.AutomaticCenterOfMass(false);
        Near(PhysicsRotation.ReadAxis(body, "centerOfMass", 0), -.5, "Centro com escala invertida");
        Near(PhysicsRotation.ReadAxis(body, "centerOfMass", 1), -1.5, "Centro com escala fracionária");
        Near(PhysicsRotation.ReadAxis(body, "centerOfMass", 2), model.Flat ? 0 : 6, "Centro conforme a dimensão");
        model.Axis("centerOfMass", 0, 1.25);
        model.Axis("offset", 0, 2);
        model.AutomaticCenterOfMass(false);
        var reopened = Get(JsonNode.Parse(model.Scene.ToJsonString())!.AsObject(), source.Selected)["collider"]!.AsObject();
        Near(PhysicsRotation.ReadAxis(reopened, "centerOfMass", 0), 1.25, "Centro manual independente da escala e do colisor");
        model.AutomaticCenterOfMass(true);
        Verify(!body.ContainsKey("centerOfMass"), "Centro automático por ausência do vetor");
        model.History(false);
        Near(PhysicsRotation.ReadAxis(model.Collider!, "centerOfMass", 0), 1.25, "Desfazer centro automático");
        model.History(true);
        body = model.Collider!;
        Verify(!body.ContainsKey("centerOfMass"), "Refazer centro automático");
        model.Axis("centerOfMass", 1, 3);
        Near(PhysicsRotation.ReadAxis(body, "centerOfMass", 0), -4, "Primeira edição de um eixo usa o centro atual dos outros");
        model.AutomaticCenterOfMass(true);
        model.Set(body, "sensor", true);
        model.AutomaticCenterOfMass(false);
        Verify(SceneData.Vec(body["centerOfMass"]) == Vector3.Zero, "Sensor inicia na origem");
        while (model.CanUndo) model.History(false);
        Verify(!model.Modified, "Desfazer as alterações do centro de massa");
    }

    static void CheckRotationData(PhysicsModel source)
    {
        CheckCenterOfMass(source);
        var model = new PhysicsModel(source.Scene, Catalog, source.Selected);
        var body = model.Collider!;
        bool flat = model.Flat;
        Near(PhysicsRotation.Damping(body), .05, "Amortecimento inicial");
        Near(PhysicsRotation.Limit(body), 50 * 180 / Math.PI, "Limite inicial em graus por segundo");
        Verify(!PhysicsRotation.SpeedLimited(body) && !body.ContainsKey("maxLinearVelocity"),
            "Corpo antigo abre sem limite linear explícito");
        Verify(!model.Modified, "Consultar valores iniciais não altera um projeto antigo.");
        Reject(() => model.Set(body, "angularVelocity", new JsonArray(1, 2)), "vetor de rotação incompleto");
        Reject(() => model.Set(body, "angularVelocity", new JsonArray(0, "giro", 0)), "giro inválido");
        Reject(() => model.Set(body, "angularDamping", -1), "amortecimento negativo");
        Reject(() => model.Set(body, "maxAngularVelocity", 1000001), "limite angular inválido");
        Reject(() => model.Set(body, "maxLinearVelocity", -1), "limite linear negativo");
        Reject(() => model.Set(body, "maxLinearVelocity", 1e17), "limite linear excessivo");
        Reject(() => model.Set(body, "rotationLocks", .5), "travas fracionárias");
        Reject(() => model.Set(body, "interpolation", "spline"), "interpolação desconhecida");
        Reject(() => model.Set(body, "inertiaTensor", new JsonArray(1, -2, 3)), "inércia negativa");
        Reject(() => model.Axis("inertiaTensorRotation", 2, 25), "orientação com inércia automática");
        if (flat)
        {
            Reject(() => model.Axis("angularVelocity", 0, 1), "giro X em 2D");
            Reject(() => model.Set(body, "rotationLocks", 2), "trava Y em 2D");
            Reject(() => model.Set(body, "inertiaTensor", new JsonArray(1, 1, 0)), "inércia Z nula em 2D");
        }
        else
        {
            model.Axis("angularVelocity", 0, PhysicsRotation.Radians(-90));
            model.Axis("angularVelocity", 1, PhysicsRotation.Radians(45));
            model.Set(body, "maxAngularVelocity", PhysicsRotation.Radians(720));
            model.Set(body, "maxLinearVelocity", PhysicsRotation.UnlimitedSpeed);
            Verify(!PhysicsRotation.SpeedLimited(body), "Sentinela de velocidade sem limite");
            model.Set(body, "maxLinearVelocity", 0);
        }
        model.Axis("angularVelocity", 2, PhysicsRotation.Radians(180));
        model.Set(body, "angularDamping", .15);
        model.Set(body, "rotationLocks", flat ? 4 : 3);
        model.Set(body, "interpolation", "interpolate");
        model.AutomaticInertia(false);
        model.Axis("inertiaTensor", 2, 2.5);
        if (flat) Reject(() => model.Axis("inertiaTensorRotation", 2, 25), "orientação de inércia em 2D");
        else
        {
            model.Axis("inertiaTensor", 0, 0);
            Reject(() => model.Axis("inertiaTensorRotation", 0, 1000001), "orientação fora dos limites");
            model.Axis("inertiaTensorRotation", 1, 30);
            model.Axis("inertiaTensorRotation", 0, -45);
            model.Axis("inertiaTensorRotation", 2, 10);
        }
        var saved = JsonNode.Parse(model.Scene.ToJsonString())!.AsObject();
        var reopened = Get(saved, source.Selected)["collider"]!.AsObject();
        if (!flat) Verify(PhysicsRotation.SpeedLimited(reopened) && reopened.N("maxLinearVelocity", -1) == 0,
            "Zero permanece um limite linear válido após reabrir");
        Near(PhysicsRotation.ReadAxis(reopened, "angularVelocity", 0), flat ? 0 : -Math.PI / 2, "Giro X");
        Near(PhysicsRotation.ReadAxis(reopened, "angularVelocity", 1), flat ? 0 : Math.PI / 4, "Giro Y");
        Near(PhysicsRotation.ReadAxis(reopened, "angularVelocity", 2), Math.PI, "Giro Z salvo em radianos");
        Near(PhysicsRotation.ReadAxis(reopened, "inertiaTensor", 2), 2.5, "Inércia salva");
        if (!flat) Verify(SceneData.Vec(reopened["inertiaTensorRotation"]) == new Vector3(-45, 30, 10),
            "Orientação de inércia em graus salva por eixo");
        Verify(reopened.N("rotationLocks") == (flat ? 4 : 3) && reopened.S("interpolation") == "interpolate" &&
            reopened.N("angularDamping") == .15, "Reabrir travas, amortecimento e interpolação");
        if (!flat) Near(PhysicsRotation.Limit(reopened), 720, "Limite convertido ao reabrir");
        model.AutomaticInertia(true);
        Verify(!body.ContainsKey("inertiaTensor") && !body.ContainsKey("inertiaTensorRotation"),
            "Inércia automática remove o tensor e a orientação");
        model.History(false);
        Near(PhysicsRotation.ReadAxis(model.Collider!, "inertiaTensor", 2), 2.5, "Desfazer a inércia automática");
        if (!flat) Near(PhysicsRotation.ReadAxis(model.Collider!, "inertiaTensorRotation", 1), 30, "Restaurar orientação na mesma ação");
        model.History(true);
        Verify(!model.Collider!.ContainsKey("inertiaTensor") && !model.Collider!.ContainsKey("inertiaTensorRotation"),
            "Refazer a inércia automática");
        while (model.CanUndo) model.History(false);
        Verify(!model.Modified, "Histórico devolve o corpo original sem campos opcionais adicionais");
    }

    static async Task CheckRotationPreview(string runtime, JsonObject project)
    {
        var scene = Copy(First(project));
        bool flat = scene.S("mode") == "2D";
        scene["gravity"] = 0;
        string AddRotor(string label, int x, bool locked)
        {
            var rotor = Entity(scene, label);
            rotor["position"] = new JsonArray(x, 0, 0);
            rotor["rotation"] = new JsonArray(0, 0, 0);
            var body = Default("collider");
            body["type"] = "dynamic";
            body["angularVelocity"] = new JsonArray(0, 0, PhysicsRotation.Radians(180));
            body["angularDamping"] = 0;
            body["rotationLocks"] = locked ? 4 : 0;
            if (!flat) body["maxAngularVelocity"] = PhysicsRotation.Radians(90);
            rotor["collider"] = body;
            return rotor.S("id");
        }
        string free = AddRotor("Rotor", 50, false);
        string frozen = AddRotor("Rotor travado", 60, true);
        using var world = new PhysicsPreview(scene, free, runtime);
        await world.StartAsync(project);
        await world.StepAsync(15);
        Near(SceneData.Vec(Get(world.Scene, free)["rotation"]).Z, flat ? 45 : 22.5,
            "Giro inicial com limite 3D após 1/4 s", .002);
        Near(SceneData.Vec(Get(world.Scene, frozen)["rotation"]).Z, 0, "Trava do eixo angular Z");
        Near(SceneData.Vec(Get(world.Scene, frozen)["collider"]?["angularVelocity"]).Length(), 0,
            "A trava transmite a volta da velocidade angular a zero mesmo com a pose parada");
        Near(SceneData.Vec(Get(world.Scene, free)["collider"]?["angularVelocity"]).Z,
            flat ? Math.PI : Math.PI / 2, "Velocidade angular da prévia em radianos por segundo");
        Near(SceneData.Vec(Get(scene, free)["rotation"]).Z, 0, "A prévia preserva a pose original");
        Console.WriteLine($"OK rotação {scene.S("mode")} em 15 passos, limite 3D e eixo Z travado");
    }

    static async Task<JsonObject> CheckPhysicsData(string root, JsonObject flat, JsonObject stage)
    {
        string runtime = Path.Combine(root, "Runtime");
        await CheckScenePhysicsData(runtime, flat);
        await CheckScenePhysicsData(runtime, stage);
        await CheckSurfacePreview(runtime, stage);
        await CheckRotationPreview(runtime, flat);
        await CheckRotationPreview(runtime, stage);
        await CheckBodyIntervals(runtime, flat);
        await CheckBodyIntervals(runtime, stage);
        var solid = First(stage);
        var floor = Entity(solid, "Piso");
        floor["position"] = new JsonArray(0, -.5, 0);
        floor["scale"] = new JsonArray(18, 1, 18);
        floor["collider"] = Default("collider");
        var cube = Entity(solid, "Objeto em queda");
        cube["position"] = new JsonArray(0, 3, 0);
        string id = cube.S("id");
        var child = Entity(solid, "Filho", id);
        var model = new PhysicsModel(solid, Catalog, child.S("id"));
        Reject(() => model.AddBody(true), "colisor em filho");
        Reject(model.AddAgent, "agente em filho");
        model.Select(id);
        model.AddBody(true);
        CheckHingeData(model, floor.S("id"));
        CheckMeshData(model);
        CheckRotationData(model);
        CheckColliderOrientation();
        model.Set(model.Collider!, "shape", "sphere");
        Reject(() => model.Set(model.Collider!, "continuous", "sim"), "colisão contínua inválida");
        Reject(() => model.Set(model.Collider!, "bounceCombine", "invalid"), "combinação inválida");
        model.Set(model.Collider!, "continuous", true);
        model.Set(model.Collider!, "frictionCombine", "multiply");
        Reject(() => model.Set(model.Collider!, "mass", 0), "massa zero");
        Reject(() => model.Toggle("layer", 0), "camada vazia");
        model.Toggle("layer", 15);
        Verify(model.Collider.N("layer") == 32769, "Camadas combinadas");
        model.History(false);
        Verify(model.Collider.N("layer") == 1, "Histórico de camadas");
        model.History(true);
        Verify(model.Collider.N("layer") == 32769, "Reaplicar camadas");
        model.Axis("size", 0, 2);
        model.Axis("offset", 1, .25);
        var box = PhysicsBounds.Read(model.Target!, false);
        Near(box.Half.X, .5, "Raio mínimo da esfera");
        Near(box.Center.Y, 3.25, "Deslocamento em espaço mundial");
        model.Set(model.Collider!, "shape", "capsule");
        model.Set(model.Collider!, "capsuleAxis", "x");
        var capsule = PhysicsBounds.Read(model.Target!, false);
        Verify(capsule.CapsuleAxis == 0 && capsule.Radius == .5f && capsule.Half.X == 1, "Cápsula horizontal");
        model.Drag(2, Vector3.Zero, capsule.Half, new Vector3(0, .25f, 0), false);
        capsule = PhysicsBounds.Read(model.Target!, false);
        Verify(capsule.Half == new Vector3(1, .75f, .75f), "Alça transversal mantém o raio da cápsula");
        model.History(false);
        model.History(false);
        model.History(false);
        model.Set(model.Scene, "gravity", -10);
        var other = Get(model.Scene, floor.S("id"))["collider"]!.AsObject();
        Verify(PhysicsBounds.CanContact(other, model.Collider!), "Contato entre corpo dinâmico e piso");
        var tiles = Entity(model.Scene, "Mapa");
        tiles["tiles"] = Default("tiles");
        tiles["tiles"]!["solid"] = true;
        tiles["position"] = new JsonArray(15, 0, 0);
        tiles["tiles"]!["data"] = new JsonObject { ["0,0"] = "#ffffff", ["1,0"] = "#cccccc", ["3,0"] = "#ffffff" };
        var spans = PhysicsBounds.SolidTiles(tiles).ToList();
        Verify(spans.Count == 2 && spans[0].Half.X == 1, "Agrupar células contínuas");

        var source = model.Target!;
        source["script"] = new JsonObject { ["code"] = "dangerLua" };
        source["components"] = new JsonArray(new JsonObject { ["id"] = "dangerCSharp" });
        source["behavior"] = new JsonObject { ["id"] = "dangerExtension" };
        source["rules"] = new JsonArray(new RuleEntry("start", "", "destroy", "", "dangerRule", false).Write());
        source["sound"] = Default("sound");
        var data = PhysicsPreview.Payload(stage, model.Scene, id);
        Verify(!data.ToJsonString().Contains("danger") && data.A("scripts").Count == 0 &&
            Get(First(data), id)["sound"] == null, "Código do projeto atravessou a fronteira de simulação");
        var original = model.Scene.ToJsonString();
        using (var world = new PhysicsPreview(model.Scene, id, runtime))
        {
            await world.StartAsync(stage);
            await world.StepAsync(30);
            double y = AnimationClip.Read(Get(world.Scene, id), 1);
            Verify(y is > 1.5 and < 2.1, $"Queda livre em meio segundo {y}");
            await world.StepAsync(90);
            Near(AnimationClip.Read(Get(world.Scene, id), 1), .25, "Pouso usando deslocamento do colisor", .002);
            Verify(world.Contacts == 1 && world.Frame == 120, $"Contato com piso no quadro {world.Frame}, contatos {world.Contacts}");
        }
        Verify(original == model.Scene.ToJsonString(), "A simulação gravou poses no documento de trabalho.");
        other["sensor"] = true;
        using (var sensor = new PhysicsPreview(model.Scene, id, runtime))
        {
            await sensor.StartAsync(stage);
            await sensor.StepAsync(50);
            Verify(sensor.Contacts == 1, $"Entrada detectada pelo gatilho {sensor.Contacts}");
            await sensor.StepAsync(30);
            Verify(sensor.Contacts == 0 && AnimationClip.Read(Get(sensor.Scene, id), 1) < -3, "Saída sem resposta física");
        }
        other["sensor"] = false;
        other["layer"] = 2;
        model.Set(model.Collider!, "mask", 1);
        Verify(!PhysicsBounds.Filters(other, model.Collider!), "Filtro unilateral");
        using (var masked = new PhysicsPreview(model.Scene, id, runtime))
        {
            await masked.StartAsync(stage);
            await masked.StepAsync(100);
            Verify(masked.Contacts == 0 && AnimationClip.Read(Get(masked.Scene, id), 1) < -5, "Máscara do motor");
        }
        Verify(cube["collider"] == null, "A prévia editou o objeto original.");
        Console.WriteLine("OK gravidade, esfera, pisos, gatilho, camadas recíprocas, restrições de raiz e exclusão de scripts");

        var scene = First(flat);
        scene["background"] = "#213142";
        var agent = Entity(scene, "Explorador");
        agent["position"] = new JsonArray(-4, 0, 0);
        agent["scale"] = new JsonArray(.65, .65, 1);
        agent["mesh"]!["shape"] = "circle";
        agent["mesh"]!["color"] = "#ffc679";
        var goal = Entity(scene, "Destino");
        goal["position"] = new JsonArray(4, 0, 0);
        goal["mesh"]!["shape"] = "circle";
        goal["mesh"]!["color"] = "#66cc9a";
        var wall = Entity(scene, "Parede");
        wall["scale"] = new JsonArray(1, 3, 1);
        wall["mesh"]!["color"] = "#a9bccc";
        wall["collider"] = Default("collider");
        var zone = Entity(scene, "Zona de chegada");
        zone["position"] = new JsonArray(4, 0, 0);
        zone["scale"] = new JsonArray(2, 2, 1);
        zone.Remove("mesh");
        zone["collider"] = Default("collider");
        zone["collider"]!["sensor"] = true;
        var nav = new PhysicsModel(scene, Catalog, agent.S("id"));
        nav.AddAgent();
        CheckRotationData(nav);
        var tracker = nav.Agent!;
        nav.Set(nav.Collider!, "shape", "sphere");
        nav.Set(tracker, "target", goal.S("id"));
        nav.Set(tracker, "speed", 3);
        nav.Set(tracker, "range", 9);
        nav.Set(tracker, "stop", .4);
        nav.Set(tracker, "grid", .25);
        Reject(() => nav.Set(tracker, "target", nav.Selected), "agente mirando a si próprio");
        Reject(() => nav.Set(tracker, "grid", .01), "grade muito pequena");
        flat.A("scenes")[0] = nav.Scene;
        File.WriteAllText("Physics.somnium", flat.ToJsonString());
        var reopened = Read("Physics.somnium");
        using (var test = new NativeSession(runtime) { Muted = true }) await test.ValidateAsync(reopened);
        using (var world = new PhysicsPreview(First(reopened), nav.Selected, runtime))
        {
            await world.StartAsync(reopened);
            for (int i = 0; i < 65; ++i) await world.StepAsync(5);
            var end = world.Trail.Last();
            Verify(world.Trail.Any(v => Math.Abs(v.Y) >= 1.8f), "Agente não contornou a parede");
            Verify(Vector3.Distance(end, new Vector3(4, 0, 0)) < .55f && world.Contacts == 1, $"Chegada do agente {end}, contatos {world.Contacts}");
        }
        Console.WriteLine("OK navegação do motor em 325 passos com desvio de parede e chegada à zona de gatilho");
        return reopened;
    }
    static void CheckPhysicsWindow(string baseDir, JsonObject project)
    {
        CheckScenePhysicsWindow(Read(Path.Combine(baseDir, "Library", "flat.somnium")));
        CheckScenePhysicsWindow(Read(Path.Combine(baseDir, "Library", "space.somnium")));
        CheckTorqueRendering(baseDir);
        CheckPendulumSession(baseDir);
        CheckColliderWindow(baseDir, project);
        CheckImpactWindow(baseDir);
        string original = project.ToJsonString();
        var scene = First(project);
        using var editor = new PhysicsEditor(project, scene, Catalog, scene.Objects("entities").Single(o => o["agent"] != null).S("id"),
            null, true, Path.Combine(baseDir, "Runtime"))
        {
            StartPosition = FormStartPosition.Manual,
            Location = new Point(-16000, -16000)
        };
        Exception? error = null;
        editor.Shown += (_, _) => editor.BeginInvoke(new Action(async () =>
        {
            try { await editor.CheckWindow(); }
            catch (Exception failure) { error = failure; }
            finally { editor.Close(); }
        }));
        Application.Run(editor);
        if (error != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();
        Verify(original == project.ToJsonString(), "A janela de física alterou o documento.");
        Console.WriteLine("OK edição por alças, máscaras e prévia nativa da trajetória sobreposta ao quadro D3D12");
    }
}

internal sealed partial class PhysicsEditor
{
    void CheckRotationFields()
    {
        var oldSize = Size;
        Size = MinimumSize;
        PerformLayout();
        NumericUpDown Numeric(string id) => (NumericUpDown)inspector.Controls[id]!;
        CheckBox Toggle(string id) => (CheckBox)inspector.Controls[id]!;
        var body = Model.Collider!;
        AuthoringChecks.Verify((inspector.Controls["angularVelocityX"] == null) == Model.Flat &&
            (inspector.Controls["limitLinearVelocity"] == null) == Model.Flat &&
            (inspector.Controls["freezeRotationY"] == null) == Model.Flat &&
            (inspector.Controls["maxAngularVelocity"] == null) == Model.Flat,
            "Exibir somente eixos e limites da dimensão atual");
        AuthoringChecks.Verify(Numeric("angularDamping").Value == .05m && Toggle("automaticInertia").Checked &&
            Toggle("automaticCenterOfMass").Checked && inspector.Controls["centerOfMassX"] == null,
            "Padrões de rotação sem alteração no arquivo");
        Numeric("angularVelocityZ").Value = -180;
        Numeric("angularDamping").Value = .125m;
        Toggle("freezeRotationZ").Checked = true;
        ((AuthoringChoice)inspector.Controls["interpolation"]!).SelectedIndex = 2;
        AuthoringChecks.Near(PhysicsRotation.ReadAxis(body, "angularVelocity", 2), -Math.PI, "Graus no painel, radianos no modelo");
        AuthoringChecks.Verify(body.N("angularDamping") == .125 && body.N("rotationLocks") == 4 &&
            body.N("locks") == 0 && body.S("interpolation") == "extrapolate", "Travas angulares independentes e interpolação");
        if (!Model.Flat)
        {
            Numeric("maxAngularVelocity").Value = 720;
            Toggle("limitLinearVelocity").Checked = true;
            Numeric("maxLinearVelocity").Value = 0;
            AuthoringChecks.Verify(PhysicsRotation.SpeedLimited(body) && body.N("maxLinearVelocity", -1) == 0,
                "Limite linear definido na janela de física");
            Toggle("limitLinearVelocity").Checked = false;
            AuthoringChecks.Verify(!PhysicsRotation.SpeedLimited(body) && inspector.Controls["maxLinearVelocity"] == null,
                "Desligar o limite linear oculta o valor");
            Toggle("freezeRotationX").Checked = true;
            AuthoringChecks.Near(body.N("maxAngularVelocity"), 4 * Math.PI, "Limite 3D em radianos");
            AuthoringChecks.Verify(body.N("rotationLocks") == 5, "Trava combinada XZ");
        }
        inspector.AutoScrollPosition = new Point(0, 300);
        int before = inspector.AutoScrollPosition.Y;
        Toggle("automaticCenterOfMass").Checked = false;
        AuthoringChecks.Verify(inspector.AutoScrollPosition.Y == before && !inspector.HorizontalScroll.Visible &&
            (inspector.Controls["centerOfMassZ"] == null) == Model.Flat, "Centro com eixos locais e rolagem preservada");
        Numeric("centerOfMassX").Value = -.5m;
        Numeric("centerOfMassY").Value = .75m;
        if (!Model.Flat) Numeric("centerOfMassZ").Value = 1;
        AuthoringChecks.Verify(SceneData.Vec(body["centerOfMass"]) == new Vector3(-.5f, .75f, Model.Flat ? 0 : 1),
            "Centro de massa manual pela janela");
        Toggle("automaticInertia").Checked = false;
        AuthoringChecks.Verify(inspector.AutoScrollPosition.Y == before && !inspector.HorizontalScroll.Visible,
            "Conservar a rolagem vertical ao exibir o tensor na largura mínima");
        Numeric("inertiaTensorZ").Value = 3.125m;
        AuthoringChecks.Near(PhysicsRotation.ReadAxis(body, "inertiaTensor", 2), 3.125, "Inércia manual");
        AuthoringChecks.Verify((inspector.Controls["inertiaTensorRotationY"] == null) == Model.Flat,
            "Orientação de inércia disponível somente em 3D");
        if (!Model.Flat)
        {
            Numeric("inertiaTensorRotationY").Value = -30;
            AuthoringChecks.Near(PhysicsRotation.ReadAxis(body, "inertiaTensorRotation", 1), -30, "Orientação em graus");
        }
        Toggle("automaticInertia").Checked = true;
        AuthoringChecks.Verify(!body.ContainsKey("inertiaTensor") && !body.ContainsKey("inertiaTensorRotation") &&
            inspector.Controls["inertiaTensorZ"] == null && inspector.Controls["inertiaTensorRotationY"] == null &&
            Numeric("centerOfMassX").Value == -.5m, "Remover o tensor e sua orientação sem alterar o centro");
        Toggle("automaticCenterOfMass").Checked = true;
        AuthoringChecks.Verify(!body.ContainsKey("centerOfMass") && inspector.Controls["centerOfMassX"] == null,
            "Remover o centro manual pela janela");
        Model.Set(body, "type", "kinematic");
        RefreshModel();
        AuthoringChecks.Verify((inspector.Controls["angularVelocityZ"] != null) == Model.Flat &&
            inspector.Controls["angularVelocityX"] == null && inspector.Controls["angularDamping"] == null &&
            inspector.Controls["automaticInertia"] == null && inspector.Controls["interpolation"] != null,
            "Cinemáticos mantêm interpolação e permitem giro inicial somente em 2D");
        while (Model.CanUndo) Model.History(false);
        RefreshModel();
        AuthoringChecks.Verify(!Model.Modified, "Desfazer as edições de giro");
        inspector.AutoScrollPosition = Point.Empty;
        Size = oldSize;
    }

    public async Task CheckWindow()
    {
        timer.Stop();
        // A execução sem foco também recebe "minimizar todas as janelas".
        // Um quadro capturado nesse estado conteria só a barra de título.
        void DrawVisibleFrame()
        {
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Render();
            AuthoringChecks.Verify(Drawable && renderer != null && renderError == null,
                renderError ?? "A prévia precisa de uma área de desenho visível.");
        }
        if (renderer == null || renderError != null) throw new Exception(renderError ?? "Renderizador indisponível");
        DrawVisibleFrame();
        var midpoint = Point.Round(overlay.Handle(0) ??
            throw new InvalidOperationException("Alça do centro ausente na vista de edição."));
        Press(null, new MouseEventArgs(MouseButtons.Left, 1, midpoint.X, midpoint.Y, 0));
        Motion(null, new MouseEventArgs(MouseButtons.Left, 1, midpoint.X + 35, midpoint.Y, 0));
        Release();
        AuthoringChecks.Verify(SceneData.Vec(Model.Collider!["offset"]).X > .15, "Alça do centro");
        History(false);
        SwitchPage(Section.Body);
        CheckRotationFields();
        ((AuthoringChoice)inspector.Controls["shape"]!).SelectedIndex = 2;
        ((AuthoringChoice)inspector.Controls["capsuleAxis"]!).SelectedIndex = 0;
        ((NumericUpDown)inspector.Controls["sizeX"]!).Value = 2;
        ((CheckBox)inspector.Controls["continuous"]!).Checked = true;
        FocusTarget();
        Render();
        AuthoringChecks.Verify(PhysicsBounds.Read(Model.Target!, true).CapsuleAxis == 0 && renderError == null, "Visualizar cápsula 2D");
        using (var frame = renderer.Capture())
        using (var shot = new Bitmap(Width, Height))
        {
            DrawToBitmap(shot, new Rectangle(Point.Empty, Size));
            using var drawing = Graphics.FromImage(shot);
            var bounds = RectangleToScreen(ClientRectangle);
            drawing.DrawImageUnscaled(frame, view.Left + bounds.Left - Left, view.Top + bounds.Top - Top);
            shot.Save("Capsule.png", ImageFormat.Png);
            Console.WriteLine(Path.GetFullPath("Capsule.png"));
        }
        History(false);
        History(false);
        History(false);
        History(false);
        ((CheckBox)inspector.Controls["continuous"]!).Checked = true;
        ((AuthoringChoice)inspector.Controls["bounceCombine"]!).SelectedIndex = 1;
        AuthoringChecks.Verify(Model.Collider.B("continuous") && Model.Collider.S("bounceCombine") == "average", "Controle de CCD e restituição");
        History(false);
        History(false);
        SwitchPage(Section.Layers);
        ((CheckBox)inspector.Controls["layer2"]!).Checked = true;
        AuthoringChecks.Verify(Model.Collider.N("layer") == 5, "Alternar camada pela lista");
        ((CheckBox)inspector.Controls["mask0"]!).Checked = false;
        AuthoringChecks.Verify(Model.Collider.N("mask") == 65534, "Alterar máscara pela lista");
        History(false);
        History(false);
        SwitchPage(Section.Agent);
        showGrid.Checked = true;
        await BeginPreview(true);
        AuthoringChecks.Verify(preview is { Ready: true, Frame: 1 } && !Editable, "Passo isolado de física");
        for (int i = 0; i < 34; ++i) await Advance(5);
        DrawVisibleFrame();
        AuthoringChecks.Verify(preview!.Trail.Count > 20, "Traçado do agente");
        using var screen = renderer.Capture();
        using var screenshot = new Bitmap(Width, Height);
        DrawToBitmap(screenshot, new Rectangle(Point.Empty, Size));
        using var canvas = Graphics.FromImage(screenshot);
        var rect = RectangleToScreen(ClientRectangle);
        canvas.DrawImageUnscaled(screen, view.Left + rect.Left - Left, view.Top + rect.Top - Top);
        screenshot.Save("Physics.png", ImageFormat.Png);
        Console.WriteLine(Path.GetFullPath("Physics.png"));
        WindowState = FormWindowState.Minimized;
        EndPreview();
        Render();
        AuthoringChecks.Verify(Editable && !Model.Modified && renderError == null, "Parar preserva a pose de edição");
        SwitchPage(Section.Joints);
        ChangeBody(()=>Model.ConfigureJoint("spring"),true);
        FocusTarget(); Render();
        AuthoringChecks.Verify(WindowState == FormWindowState.Minimized && dirty &&
            overlay.Handle(0) == null && overlay.Handle(3) == null && Model.Joint != null,
            "A janela minimizada conserva a junta sem reutilizar alças nem descartar a atualização");
        WindowState = FormWindowState.Normal;
        await Pulse();
        AuthoringChecks.Verify(Drawable && overlay.Handle(0) != null && renderError == null,
            "Restaurar atualiza a projeção do corpo no primeiro quadro");
        var initial=SceneData.Vec(Model.Joint!["anchor"]);
        var handlePoint = Point.Round(overlay.Handle(3) ??
            throw new InvalidOperationException(renderError ?? warning ?? "Alça da junta ausente na vista de edição."));
        // O primeiro clique pode chegar antes do próximo pulso do temporizador.
        WindowState = FormWindowState.Minimized;
        AuthoringChecks.Verify(overlay.Handle(3) == null, "Minimizar descarta a posição da alça anterior");
        WindowState = FormWindowState.Normal;
        Press(null,new MouseEventArgs(MouseButtons.Left,1,handlePoint.X,handlePoint.Y,0));
        AuthoringChecks.Verify(handle == 3, "A junta responde no primeiro clique após a restauração");
        Motion(null,new MouseEventArgs(MouseButtons.Left,1,handlePoint.X+47,handlePoint.Y-16,0));
        Release();
        var after=SceneData.Vec(Model.Joint!["anchor"]);
        AuthoringChecks.Verify(after.X>initial.X+.1&&after.Y>initial.Y,"Mover âncora de mola no plano XY");
        Console.WriteLine("OK minimizar, parar a prévia, restaurar e arrastar a âncora no primeiro clique");
        var joint=Model.Joint!;
        ((CheckBox)inspector.Controls["freezeX"]!).Checked=true;
        ((NumericUpDown)inspector.Controls["friction"]!).Value=.45m;
        ((NumericUpDown)inspector.Controls["stiffness"]!).Value=63.5m;
        AuthoringChecks.Verify(Model.Collider.N("locks")==1&&Model.Collider.N("friction")==.45&&joint.N("stiffness")==63.5,"Painel de juntas e travas");
        Render();
        using(var frame=renderer.Capture())
        using(var shot=new Bitmap(Width,Height)){
            DrawToBitmap(shot,new Rectangle(Point.Empty,Size));
            using var c=Graphics.FromImage(shot);
            c.DrawImageUnscaled(frame,view.Left+rect.Left-Left,view.Top+rect.Top-Top);
            shot.Save("Joints.png",ImageFormat.Png);
        }
        await BeginPreview(true);
        for(int tick=0;tick<8;tick++)await Advance(5);
        AuthoringChecks.Verify(preview is {Ready:true,Frame:41}&&preview.Trail.Max(p=>p.X)-preview.Trail.Min(p=>p.X)<.001,"Eixo X travado na simulação");
        EndPreview();
        while(Model.CanUndo)History(false);
        AuthoringChecks.Verify(Editable&&!Model.Modified&&Model.Joint==null,"Desfazer toda a edição da mola");
        Console.WriteLine(Path.GetFullPath("Joints.png"));
    }
}
