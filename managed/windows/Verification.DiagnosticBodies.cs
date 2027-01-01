// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    static void VerifyDiagnosticBodies(Action<bool, string> check)
    {
        var entity = new JsonObject { ["id"] = "id-privado", ["name"] = "nome-privado" };
        var empty = DiagnosticBody.Read(entity);
        check(!empty.Hinge && !empty.Friction && !empty.Mesh, "Diagnóstico sem colisor");
        var body = new JsonObject { ["type"] = "dynamic", ["shape"] = "capsule" };
        entity["collider"] = body;
        entity["mesh"] = new JsonObject { ["shape"] = "model" };
        var plain = DiagnosticBody.Read(entity);
        check(!plain.Friction && !plain.Mesh && plain.Summary.Contains("Dinâmico") && plain.Hint.Contains("cápsula"),
            "A malha visual não substitui a forma física");
        body["joint"] = new JsonObject { ["kind"] = "hinge", ["motor"] = true, ["limits"] = true };
        var defaults = DiagnosticBody.Read(entity);
        check(defaults.Hinge && defaults.Hint.Contains("ao mundo") && defaults.Hint.Contains("-90° a 90°") &&
            defaults.Hint.Contains("90 °/s") && defaults.Hint.Contains("10 N·m"), "Valores padrão da dobradiça");
        body["joint"] = new JsonObject
        {
            ["kind"] = "hinge", ["target"] = "alvo-privado", ["motor"] = true, ["motorSpeed"] = -12.5,
            ["motorTorque"] = 7, ["limits"] = true, ["minAngle"] = -35, ["maxAngle"] = 45
        };
        body["friction"] = .25;
        body["staticFriction"] = .75;
        body["frictionCombine"] = "multiply";
        string before = entity.ToJsonString();
        var hinge = DiagnosticBody.Read(entity);
        check(hinge.Hinge && hinge.Friction && !hinge.Mesh && hinge.Summary.Length <= 40 &&
            hinge.Hint.Contains("-35° a 45°") && hinge.Hint.Contains("-12,5 °/s") && hinge.Hint.Contains("7 N·m"),
            "Configuração da dobradiça, limites e motor");
        check(hinge.Hint.Contains("dinâmico 0,25") && hinge.Hint.Contains("estático 0,75") &&
            hinge.Hint.Contains("produto") && !hinge.Hint.Contains("privado") && before == entity.ToJsonString(),
            "Atritos separados, leitura sem identificação e sem alterar a cena");
        var springJoint = body["joint"]!.AsObject();
        springJoint["spring"] = true;
        springJoint["springTarget"] = -17.5;
        springJoint["springStrength"] = 46;
        springJoint["springDamper"] = 3;
        springJoint["useAcceleration"] = true;
        var overridden = DiagnosticBody.Read(entity);
        check(overridden.Hinge && overridden.Spring && overridden.Hint.Contains("prioridade") &&
            overridden.Summary.Contains("mola inativa"), "Aviso de prioridade do motor sobre a mola");
        springJoint["motor"] = false;
        var angular = DiagnosticBody.Read(entity);
        check(angular.Hint.Contains("-17,5°") && angular.Hint.Contains("rigidez 46") &&
            angular.Hint.Contains("amortecimento 3") && angular.Hint.Contains("aceleração") &&
            DiagnosticBody.Read(entity, true).Hint.Contains("exige uma cena 3D"), "Alvo e amortecimento da mola angular 3D");
        body["type"] = "kinematic";
        body["joint"] = new JsonObject { ["kind"] = "spring", ["distance"] = 4, ["stiffness"] = 31, ["damper"] = 5 };
        body.Remove("friction");
        body["staticFriction"] = 0;
        body["sensor"] = true;
        var sensor = DiagnosticBody.Read(entity);
        check(!sensor.Hinge && sensor.Spring && sensor.Hint.Contains("repouso 4") && sensor.Hint.Contains("rigidez 31") && sensor.Friction && sensor.Summary.Length <= 40 && sensor.Summary.Contains("Cinemático") &&
            sensor.Summary.Contains("sensor") && sensor.Hint.Contains("estático 0") && sensor.Hint.Contains("não aplica"),
            "Sensor com atrito estático zero explícito e junta de mola");
        body.Remove("joint");
        body.Remove("staticFriction");
        body["type"] = "static";
        body["sensor"] = false;
        body["friction"] = .2;
        body["triangleMesh"] = JsonNode.Parse("""
            {"vertices":[[0,0,0],[1,0,0],[1,1,0],[0,1,0]],"indices":[0,1,2,0,2,3]}
            """);
        var mesh = DiagnosticBody.Read(entity);
        check(mesh.Mesh && mesh.Friction && mesh.Summary.Contains("Estático") && mesh.Summary.Contains("malha") &&
            mesh.Hint.Contains("4 vértices") && mesh.Hint.Contains("2 triângulos") && mesh.Hint.Contains("igual ao dinâmico"),
            "Malha física indexada e atrito estático herdado");
    }
}
