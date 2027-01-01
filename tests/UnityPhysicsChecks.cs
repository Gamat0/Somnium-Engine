// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    static void ImportedPhysics(string root)
    {
        // IDs adjacentes acima de 2^53 precisam permanecer distintos.
        const string stage = """
            --- !u!1 &1
            GameObject:
              m_Name: Porta
            --- !u!4 &2
            Transform:
              m_GameObject: {fileID: 1}
              m_LocalPosition: {x: 1, y: 2, z: 3}
            --- !u!65 &3
            BoxCollider:
              m_GameObject: {fileID: 1}
              m_Material: {fileID: 13400000, guid: GRIP, type: 2}
            --- !u!54 &9007199254740992
            Rigidbody:
              m_GameObject: {fileID: 1}
            --- !u!59 &5
            HingeJoint:
              m_GameObject: {fileID: 1}
              m_ConnectedBody: {fileID: 9007199254740993}
              m_Anchor: {x: 0.5, y: 0, z: 0.3}
              m_Axis: {x: 0, y: 1, z: 0}
              m_AutoConfigureConnectedAnchor: 1
              m_ConnectedAnchor: {x: 0, y: 0, z: 0}
              m_UseSpring: 1
              m_UseAcceleration: 1
              m_Spring:
                spring: 24
                damper: 4
                targetPosition: 60
              m_UseMotor: 1
              m_Motor:
                targetVelocity: 83
                force: 150
                freeSpin: 1
              m_UseLimits: 1
              m_Limits:
                min: -25
                max: 40
              m_BreakForce: Infinity
              m_BreakTorque: Infinity
            --- !u!1 &6
            GameObject:
              m_Name: Suporte
            --- !u!4 &7
            Transform:
              m_GameObject: {fileID: 6}
              m_LocalPosition: {x: 3, y: -1, z: 1}
              m_LocalRotation: {x: 0, y: 0, z: 0.7071068, w: 0.7071068}
              m_LocalScale: {x: -2, y: 0.5, z: 3}
            --- !u!135 &8
            SphereCollider:
              m_GameObject: {fileID: 6}
              m_Material: {fileID: 13400000, guid: OLD, type: 2}
            --- !u!54 &9007199254740993
            Rigidbody:
              m_GameObject: {fileID: 6}
              m_IsKinematic: 1
            --- !u!1 &10
            GameObject:
              m_Name: Plano
            --- !u!4 &11
            Transform:
              m_GameObject: {fileID: 10}
            --- !u!64 &12
            MeshCollider:
              m_GameObject: {fileID: 10}
              m_Mesh: {fileID: 10209, guid: 0000000000000000e000000000000000, type: 0}
              m_Material: {fileID: 13400000, guid: GRIP, type: 2}
            --- !u!1 &13
            GameObject:
              m_Name: Malha
            --- !u!4 &14
            Transform:
              m_GameObject: {fileID: 13}
            --- !u!64 &15
            MeshCollider:
              m_GameObject: {fileID: 13}
              m_Mesh: {fileID: 4300000, guid: MODEL, type: 3}
            """;
        const string flat = """
            --- !u!1 &1
            GameObject:
              m_Name: Janela
            --- !u!4 &2
            Transform:
              m_GameObject: {fileID: 1}
              m_LocalPosition: {x: 2, y: 3, z: 0}
            --- !u!61 &3
            BoxCollider2D:
              m_GameObject: {fileID: 1}
            --- !u!50 &4
            Rigidbody2D:
              m_GameObject: {fileID: 1}
              m_Material: {fileID: 6200000, guid: FLOOR, type: 2}
            --- !u!233 &5
            HingeJoint2D:
              m_GameObject: {fileID: 1}
              m_ConnectedRigidBody: {fileID: 0}
              m_Anchor: {x: 1, y: -0.5}
              m_UseConnectedAnchor: 0
              m_UseMotor: 1
              m_Motor:
                m_MotorSpeed: 120
                m_MaximumMotorForce: 300
              m_UseLimits: 1
              m_AngleLimits:
                m_LowerAngle: -18
                m_UpperAngle: 30
            """;
        const string grip = """
            --- !u!134 &13400000
            PhysicsMaterial:
              m_DynamicFriction: 0.27
              m_StaticFriction: 0.85
              m_Bounciness: 0.12
              m_FrictionCombine: 1
              m_BounceCombine: 3
            """;
        const string floor = """
            --- !u!62 &6200000
            PhysicsMaterial2D:
              friction: 0.47
              bounciness: 0.32
              m_FrictionCombine: 1
              m_BounceCombine: 4
            """;
        static byte[] Encode(string source) => Encoding.UTF8.GetBytes(source
            .Replace("GRIP", GuidOf(704)).Replace("FLOOR", GuidOf(705)).Replace("OLD", GuidOf(706))
            .Replace("MODEL", GuidOf(707)).Replace("PREFAB", GuidOf(710)));
        byte[] triangle = ObjConverter.Convert("v 0 0 0\nv 1 0 0\nv 0 1 0\nf 1 2 3\n"u8.ToArray());
        string invalid = stage.Replace("m_ConnectedBody: {fileID: 9007199254740993}", "m_ConnectedBody: {fileID: 42}")
            .Replace("m_Material: {fileID: 13400000, guid: GRIP", "m_Material: {fileID: 6200000, guid: FLOOR")
            .Replace("m_Mesh: {fileID: 10209", "m_Convex: 1\n  m_Mesh: {fileID: 10209")
            .Replace("m_Mesh: {fileID: 4300000", "m_Mesh: {fileID: 0");
        string manual = stage.Replace("m_AutoConfigureConnectedAnchor: 1", "m_AutoConfigureConnectedAnchor: 0")
            .Replace("m_ConnectedAnchor: {x: 0, y: 0, z: 0}", "m_ConnectedAnchor: {x: 1, y: 2, z: 4}");
        var files = new List<Member>();
        void Add(int id, string name, string source) => files.AddRange(Group(id, "Assets/" + name, Encode(source)));
        Add(701, "Teste3D.unity", stage);
        Add(702, "Teste2D.unity", flat);
        Add(703, "Invalida.unity", invalid);
        Add(704, "Borracha.physicsMaterial", grip);
        Add(705, "Base.physicsMaterial2D", floor);
        string legacyGrip = grip.Replace("PhysicsMaterial:", "PhysicMaterial:")
            .Replace("m_FrictionCombine: 1", "m_FrictionCombine: 2");
        Add(706, "Antigo.physicMaterial", legacyGrip);
        files.AddRange(Group(707, "Assets/Triangulo.glb", triangle));
        Add(708, "Manual.unity", manual);
        Add(709, "Substituir.unity", flat.Replace("BoxCollider2D:", "BoxCollider2D:\n  m_Material: {fileID: 6200001}") +
            "\n" + floor.Replace("6200000", "6200001").Replace("0.47", "0.125").Replace("m_FrictionCombine: 1", "m_FrictionCombine: 3"));
        Add(710, "Porta.prefab", stage[..stage.IndexOf("--- !u!1 &6", StringComparison.Ordinal)]
            .Replace("m_ConnectedBody: {fileID: 9007199254740993}", "m_ConnectedBody: {fileID: 0}"));
        Add(711, "Instancia.unity", stage[stage.IndexOf("--- !u!1 &6", StringComparison.Ordinal)..] + "\n" + """
            --- !u!1001 &222
            PrefabInstance:
              m_Modification:
                m_TransformParent: {fileID: 0}
                m_Modifications:
                - target: {fileID: 5, guid: PREFAB, type: 3}
                  propertyPath: m_ConnectedBody
                  value:
                  objectReference: {fileID: 9007199254740993}
                - target: {fileID: 5, guid: PREFAB, type: 3}
                  propertyPath: m_Spring.targetPosition
                  value: 15
                  objectReference: {fileID: 0}
              m_SourcePrefab: {fileID: 100100000, guid: PREFAB, type: 3}
            """);
        Add(712, "Referencia.unity", stage.Replace("m_ConnectedBody: {fileID: 9007199254740993}",
            "m_ConnectedBody: {fileID: 9223372036854775808}"));
        Add(713, "Ancoras.unity", stage.Replace("m_Axis: {x: 0, y: 1, z: 0}", "m_Axis: {x: 0, y: 0, z: 0}"));
        Add(714, "Iluminar.unity", """
            --- !u!1 &1
            GameObject:
              m_Name: Refletor
            --- !u!4 &2
            Transform:
              m_GameObject: {fileID: 1}
            --- !u!108 &3
            Light:
              m_GameObject: {fileID: 1}
              m_Type: 0
              m_Shadows:
                m_Type: 1
                m_Strength: 0.375
            --- !u!1 &4
            GameObject:
              m_Name: Ocultador
            --- !u!4 &5
            Transform:
              m_GameObject: {fileID: 4}
            --- !u!33 &6
            MeshFilter:
              m_GameObject: {fileID: 4}
              m_Mesh: {fileID: 10202, guid: 0000000000000000e000000000000000, type: 0}
            --- !u!23 &7
            MeshRenderer:
              m_GameObject: {fileID: 4}
              m_CastShadows: 3
            """);
        var package = Package("Fisica", files.ToArray());
        var (plan, valid) = Task.Run(() => ConvertPackage(root, [package])).GetAwaiter().GetResult();
        static JsonObject Item(JsonObject input, string title, string name) =>
            input.Objects("scenes").Single(s => s.S("name") == title).Objects("entities").Single(o => o.S("name") == name);
        static void NearPhysical(double actual, double expected) =>
            Check(Math.Abs(actual - expected) < 1e-5, $"Física do importador esperava {expected} e recebeu {actual}.");
        static void Validate3D(JsonObject door, JsonObject support, JsonObject plane)
        {
            var body = door["collider"]!.AsObject();
            var joint = body["joint"]!.AsObject();
            Check(body.S("type") == "dynamic" && joint.S("kind") == "hinge" && joint.S("target") == support.S("id") &&
                support["collider"].S("type") == "kinematic", "Alvo 3D na cena reaberta.");
            Check(joint.B("motor") && joint.B("freeSpin") && joint.B("limits") && joint.B("autoAnchor") &&
                joint.N("motorSpeed") == 83 && joint.N("motorTorque") == 150 && joint.N("minAngle") == -25 &&
                joint.N("maxAngle") == 40, "Motor e limites 3D.");
            Check(SceneData.Vec(joint["axis"]) == -Vector3.UnitY && SceneData.Vec(joint["pivot"]) == new Vector3(.5f, 0, -.3f),
                "Conversão de eixo e pivô 3D.");
            var pivot = Vector3.Transform(SceneData.Vec(joint["pivot"]), SceneData.Transform(door));
            var anchor = Vector3.Transform(SceneData.Vec(joint["anchor"]), SceneData.Transform(support));
            NearPhysical(Vector3.Distance(pivot, anchor), 0);
            NearPhysical(body.N("friction"), .27);
            NearPhysical(body.N("staticFriction"), .85);
            NearPhysical(body.N("bounce"), .12);
            Check(body.S("frictionCombine") == "multiply" && body.S("bounceCombine") == "maximum", "Combinação 3D.");
            var mesh = plane["collider"]!["triangleMesh"]!.AsObject();
            Check(mesh.A("indices").Count == 6 && mesh.A("vertices").Count == 4 &&
                mesh.A("vertices").All(v => {var p = SceneData.Vec(v); return Math.Abs(p.X) == 5 && p.Y == 0 && Math.Abs(p.Z) == 5;}),
                "Plano convertido para uma superfície 10 × 10 no plano XZ.");
        }
        static void Validate2D(JsonObject window)
        {
            var body = window["collider"]!.AsObject();
            var joint = body["joint"]!.AsObject();
            Check(joint.S("target") == "" && joint.B("motor") && joint.B("limits") && joint.N("motorSpeed") == 120 &&
                joint.N("motorTorque") == 300 && joint.N("minAngle") == -18 && joint.N("maxAngle") == 30 &&
                SceneData.Vec(joint["anchor"]) == new Vector3(3, 2.5f, 0), "Dobradiça 2D no mundo.");
            NearPhysical(body.N("friction"), .47);
            NearPhysical(body.N("bounce"), .32);
            Check(body["staticFriction"] == null && body.S("frictionCombine") == "mean" &&
                body.S("bounceCombine") == "maximum", "Combinação geométrica 2D.");
        }
        JsonObject Scene3D(string name) => Item(valid, "Teste3D", name);
        Validate3D(Scene3D("Porta"), Scene3D("Suporte"), Scene3D("Plano"));
        Validate2D(Item(valid, "Teste2D", "Janela"));
        Check(!Item(valid, "Teste2D", "Janela")["collider"]!["joint"].B("useConnectedAnchor", true), "Pivô 2D livre.");
        var spring = Scene3D("Porta")["collider"]!["joint"]!.AsObject();
        Check(spring.B("spring") && spring.B("useAcceleration") && spring.N("springStrength") == 24 &&
            spring.N("springDamper") == 4 && spring.N("springTarget") == 60, "Mola e alvo fora dos batentes.");
        Check(Scene3D("Suporte")["collider"].S("frictionCombine") == "minimum", "Material legado com mínimo.");
        Check(Scene3D("Malha")["collider"]!["triangleMesh"]!.AsObject().A("indices").Count == 3,
            "Colisor independente do MeshRenderer com GLB externo.");
        Check(Scene3D("Plano")["collider"].S("frictionCombine") == "multiply", "Material físico em malha.");
        Check(Item(valid, "Invalida", "Porta")["collider"]!["joint"] == null &&
            Item(valid, "Referencia", "Porta")["collider"]!["joint"] == null &&
            Item(valid, "Ancoras", "Porta")["collider"]!["joint"] == null &&
            Item(valid, "Invalida", "Plano")["collider"] == null && Item(valid, "Invalida", "Malha")["collider"] == null,
            "Corpo ausente, casco convexo e malha ausente não recebem substitutos.");
        foreach (string part in new[] {"Corpo conectado", "Material físico ausente", "casco convexo", "sem malha reconhecida",
            "Referência de corpo inválida", "Eixo nulo"})
            Check(plan.Notes.Keys.Any(k => k.Contains(part)), "Faltou diagnóstico de " + part);
        var manualJoint = Item(valid, "Manual", "Porta")["collider"]!["joint"]!.AsObject();
        Check(!manualJoint.B("autoAnchor") && SceneData.Vec(manualJoint["anchor"]) == new Vector3(1, 2, -4),
            "Âncora explícita preservada.");
        var replaced = Item(valid, "Substituir", "Janela")["collider"]!.AsObject();
        Check(replaced.N("friction") == .125 && replaced.S("frictionCombine") == "minimum",
            "Material explícito do colisor 2D tem prioridade sobre o do Rigidbody2D.");
        var fromPrefab = Item(valid, "Instancia", "Porta")["collider"]!["joint"]!.AsObject();
        Check(fromPrefab.S("target") == Item(valid, "Instancia", "Suporte").S("id") &&
            fromPrefab.N("springTarget") == 15, "Alvo e mola da instância de prefab.");
        var lamp = Item(valid, "Iluminar", "Refletor")["light"]!.AsObject();
        Check(lamp.S("type") == "spot" && lamp.B("shadows") && lamp.B("hardShadows") &&
            lamp.N("shadowStrength") == .375 && Item(valid, "Iluminar", "Ocultador")["mesh"].S("shadowMode") == "only",
            "Sombras da luz e emissor invisível.");
        // Os mesmos dados devem funcionar como arquivos avulsos, resolvendo
        // os materiais pelos GUIDs dos metadados, sem depender de um pacote.
        string Loose(int id, string name, byte[] content)
        {
            var path = Path.Combine("fixtures", name);
            File.WriteAllBytes(path, content);
            File.WriteAllText(path + ".meta", "guid: " + GuidOf(id));
            return path;
        }
        string[] loose = [
            Loose(701, "Teste3D.unity", Encode(stage)),
            Loose(702, "Teste2D.unity", Encode(flat)),
            Loose(704, "Borracha.physicsMaterial", Encode(grip)),
            Loose(705, "Base.physicsMaterial2D", Encode(floor)),
            Loose(706, "Antigo.physicMaterial", Encode(legacyGrip)),
            Loose(707, "Triangulo.glb", triangle)
        ];
        var (_, separate) = Task.Run(() => ConvertPackage(root, loose)).GetAwaiter().GetResult();
        JsonObject Separate3D(string key) => Item(separate, "Teste3D", key);
        Validate3D(Separate3D("Porta"), Separate3D("Suporte"), Separate3D("Plano"));
        Validate2D(Item(separate, "Teste2D", "Janela"));
        Check(Separate3D("Malha")["collider"]!["triangleMesh"]!.AsObject().A("indices").Count == 3,
            "A malha avulsa precisa manter os três índices do triângulo.");
        Console.WriteLine("OK importação física de dobradiças 2D/3D, molas, filtros de materiais, malhas e reimportação.");
    }
}
