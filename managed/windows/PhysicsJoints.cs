// SPDX-License-Identifier: MIT
using System.Numerics;
namespace Somnium.Windows;

internal sealed partial class PhysicsModel
{
    public JsonObject? Joint => Collider?["joint"] as JsonObject;
    public void SeparateGrip(bool active)
    {
        if (Flat || Collider is not { } body || active == (body["staticFriction"] != null)) return;
        if (active) Set(body, "staticFriction", body.N("friction"));
        else { Remember(); body.Remove("staticFriction"); }
    }
    static JsonArray AnchorVector(Vector3 v) => new(v.X, v.Y, v.Z);
    internal static Vector3 JointPoint(JsonObject obj, Vector3 local, bool flat) =>
        SceneData.Vec(obj["position"]) + Vector3.Transform(local * SceneData.Vec(obj["scale"], Vector3.One),
            PhysicsBounds.Read(obj, flat).Turn);
    Vector3 AnchorLocal(Vector3 world, string target, bool displacement = false)
    {
        if (target == "" || Scene.Item("entities", target) is not JsonObject obj) return world;
        var scale = SceneData.Vec(obj["scale"], Vector3.One);
        if (Math.Abs(scale.X) < 1e-7f || Math.Abs(scale.Y) < 1e-7f || (!Flat && Math.Abs(scale.Z) < 1e-7f))
            throw new InvalidDataException("A escala do alvo deve ser diferente de zero.");
        if (Flat) scale.Z = 1;
        var delta = displacement ? world : world - SceneData.Vec(obj["position"]);
        return Vector3.Transform(delta, Quaternion.Conjugate(PhysicsBounds.Read(obj, Flat).Turn)) / scale;
    }
    public static Vector3 PivotPoint(JsonObject obj, JsonObject joint, bool flat) =>
        JointPoint(obj, SceneData.Vec(joint["pivot"]), flat);
    public static Vector3 AnchorPoint(JsonObject scene, JsonObject joint)
    {
        var anchor = SceneData.Vec(joint["anchor"]);
        if (joint.S("target") != "" && scene.Item("entities", joint.S("target")) is JsonObject parent)
        {
            bool flat = scene.S("mode") == "2D";
            if (joint.S("kind") == "hinge") return JointPoint(parent, anchor, flat);
            anchor += PhysicsBounds.Read(parent, flat).Center;
        }
        return anchor;
    }
    public void ConfigureJoint(string kind)
    {
        if (Collider is not JsonObject body || Target == null || body.S("type") != "dynamic")
            throw new InvalidDataException("Escolha um corpo dinâmico.");
        if (kind == "")
        {
            if (Joint == null) return;
            Remember(); body.Remove("joint"); return;
        }
        if (kind is not ("fixed" or "distance" or "rope" or "spring" or "hinge")) throw new InvalidDataException("Tipo de junta inválido.");
        if (Joint != null) { Set(Joint, "kind", kind); return; }
        var center = PhysicsBounds.Read(Target, Flat).Center;
        var point = kind switch { "hinge" => SceneData.Vec(Target["position"]), "fixed" => center, _ => center + Vector3.UnitY * 2 };
        Remember();
        body["joint"] = new JsonObject
        {
            ["kind"] = kind,
            ["target"] = "",
            ["anchor"] = new JsonArray(point.X, point.Y, point.Z),
            ["distance"] = 2.0,
            ["stiffness"] = 40.0,
            ["damper"] = 5.0,
            ["connected"] = false
        };
    }
    public void FitJoint()
    {
        if (Joint == null || Target == null) return;
        var self = PhysicsBounds.Read(Target, Flat).Center;
        if (Joint.S("kind") == "hinge")
        {
            Set(Joint, "anchor", AnchorVector(AnchorLocal(PivotPoint(Target, Joint, Flat), Joint.S("target"))));
        }
        else if (Joint.S("kind") == "fixed")
        {
            var other = AnchorPoint(Scene, Joint) - SceneData.Vec(Joint["anchor"]);
            var value = self - other;
            Set(Joint, "anchor", new JsonArray(value.X, value.Y, value.Z));
        }
        else
        {
            var delta = self - AnchorPoint(Scene, Joint);
            if (Flat) delta.Z = 0;
            Set(Joint, "distance", Math.Round(delta.Length(), 5));
        }
    }
    void ValidateDynamics(JsonObject parent, string key, JsonNode value)
    {
        if (parent == Joint)
        {
            if (key == "target" && value.ToString() != "" && Scene.Item("entities", value.ToString())?["collider"] == null)
                throw new InvalidDataException("O outro objeto precisa de um colisor.");
            if (key == "kind" && value.ToString() is not ("fixed" or "distance" or "rope" or "spring" or "hinge"))
                throw new InvalidDataException("Tipo de junta inválido.");
            if (key is "anchor" or "pivot" or "axis" && (value is not JsonArray { Count: 3 } a || a.Any(n => !double.TryParse(n?.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) || !double.IsFinite(v) || Math.Abs(v) > 1e6)))
                throw new InvalidDataException("Âncora fora dos limites da cena.");
            if (key == "axis" && SceneData.Vec(value).LengthSquared() < 1e-16f)
                throw new InvalidDataException("Defina uma direção para o eixo da dobradiça.");
            if (key is "motor" or "limits" or "freeSpin" or "useConnectedAnchor" or "spring" or "useAcceleration" &&
                value.GetValueKind() is not (JsonValueKind.True or JsonValueKind.False))
                throw new InvalidDataException("Escolha ligado ou desligado.");
            if (key is "minAngle" or "maxAngle" or "motorSpeed" or "motorTorque" or "springTarget" or "springStrength" or "springDamper")
            {
                if (!double.TryParse(value.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ||
                    !double.IsFinite(x) || !(key switch
                    {
                        "minAngle" => x >= -180 && x <= parent.N("maxAngle", 90),
                        "maxAngle" => x <= 180 && x >= parent.N("minAngle", -90),
                        "motorSpeed" => Math.Abs(x) <= 1e6,
                        "springTarget" => Math.Abs(x) <= 180,
                        _ => x is >= 0 and <= 1e9
                    })) throw new InvalidDataException("Confira os limites e o valor da dobradiça.");
            }
        }
        if (key is "friction" or "staticFriction" or "drag" or "locks" or "stiffness" or "damper" or "distance")
        {
            double max = key switch { "friction" or "staticFriction" => 4, "drag" => 1000, "locks" => 7, _ => 100000 };
            if (!double.TryParse(value.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ||
                !double.IsFinite(n) || n < 0 || n > max || key == "locks" && Math.Floor(n) != n)
                throw new InvalidDataException("Valor fora dos limites da física.");
        }
    }
}
internal sealed partial class PhysicsEditor
{
    void FrozenAxes(JsonObject body)
    {
        inspector.Add(Caption("Travar posição", 102, 24, Letters, 12.5f), 12, row);
        for (int i = 0; i < (Model.Flat ? 2 : 3); i++)
        {
            int bit = 1 << i;
            var flag = Flag(inspector, "XYZ"[i].ToString(), 117 + 64 * i, row, 62);
            flag.Name = "freeze" + "XYZ"[i]; flag.AccessibleName = "Travar posição " + "XYZ"[i];
            flag.Checked = ((int)body.N("locks") & bit) != 0;
            flag.CheckedChanged += (_, _) => ChangeBody(() => Model.Set(body, "locks", (int)body.N("locks") ^ bit));
        }
        row += 28;
    }
    void JointFields(JsonObject body)
    {
        Title("Ligação entre corpos");
        if (body.S("type") != "dynamic")
        {
            Note("A junta move um corpo dinâmico em relação ao mundo ou ao centro de outro corpo. O alvo pode ser estático, cinemático ou dinâmico.", 71);
            ActionRow("Mudar para dinâmico", () => ChangeBody(() => Model.Set(body, "type", "dynamic"), true), true);
            return;
        }
        if (Model.Joint is not JsonObject joint)
        {
            void Option(string kind, string title, string text)
            {
                ActionRow(title, () => ChangeBody(() => Model.ConfigureJoint(kind), true), true);
                Note(text, 40);
            }
            Option("fixed", "Fixa", "Prende o centro do colisor à âncora em todos os eixos livres.");
            Option("distance", "Distância", "Mantém o comprimento de uma haste. Permite oscilar em torno da âncora.");
            Option("rope", "Corda", "Só aplica tensão quando o corpo alcança o comprimento máximo.");
            Option("spring", "Mola", "Usa rigidez e amortecimento para voltar ao comprimento de repouso.");
            Option("hinge", "Dobradiça", "Gira ao redor de um pivô, com limites de ângulo e motor opcionais.");
            return;
        }
        Picker(joint, "kind", "Tipo", [new("fixed", "Fixa"), new("distance", "Distância"), new("rope", "Corda"), new("spring", "Mola"), new("hinge", "Dobradiça")]);
        var options = new List<Choice> { new("", "Mundo") };
        foreach (var e in Model.Scene.Objects("entities").Where(e => e != Model.Target && e["collider"] != null))
            options.Add(new(e.S("id"), e.S("name") + "   ·   " + (e.GetElementIndex() + 1)));
        Picker(joint, "target", "Conectar a", options);
        bool hinge = joint.S("kind") == "hinge";
        if (hinge) Vector(joint, "pivot", "Pivô local");
        Vector(joint, "anchor", "Âncora");
        Note(joint.S("target") == "" ? "Arraste o ponto azul para mover a âncora no mundo." :
            hinge ? "A âncora acompanha a posição, a escala e a rotação do alvo." :
            "A âncora é um deslocamento a partir do centro do outro colisor. Zero conecta os dois centros.", 46);
        if (joint.S("kind") is not ("fixed" or "hinge")) Number(joint, "distance", joint.S("kind") == "rope" ? "Comprimento máximo" : "Comprimento", 0, 100000);
        ActionRow("Ajustar à posição atual", () => ChangeBody(Model.FitJoint, true));
        if (hinge)
        {
            void Toggle(string key, string label)
            {
                var flag = Flag(inspector, label, 12, row, 291);
                flag.Name = key;
                flag.Checked = joint.B(key, key == "useConnectedAnchor");
                flag.CheckedChanged += (_, _) => ChangeBody(() => Model.Set(joint, key, flag.Checked), true);
                row += 28;
            }
            if (!Model.Flat) Vector(joint, "axis", "Eixo local");
            else
            {
                Toggle("useConnectedAnchor", "Manter o pivô preso à âncora");
                Note("Em 2D, a velocidade positiva do motor gira o objeto no sentido horário com o alvo parado.", 46);
            }
            Toggle("limits", "Limitar giro em torno da pose inicial");
            if (joint.B("limits"))
            {
                Number(joint, "minAngle", "Mínimo (°)", -180, 180, 1, 2, -90);
                Number(joint, "maxAngle", "Máximo (°)", -180, 180, 1, 2, 90);
            }
            Toggle("motor", "Motor");
            if (joint.B("motor"))
            {
                Number(joint, "motorSpeed", "Velocidade (°/s)", -1e6, 1e6, 5, 2, 90);
                Number(joint, "motorTorque", "Torque máx. (N·m)", 0, 1e9, 1, 3, 10);
                if (!Model.Flat) Toggle("freeSpin", "Giro livre acima da velocidade alvo");
            }
            if (!Model.Flat)
            {
                Toggle("spring", "Mola angular");
                if (joint.B("spring"))
                {
                    if (joint.B("motor")) Note("Desative o motor para a mola entrar em ação.", 40);
                    Number(joint, "springTarget", "Alvo (°)", -180, 180, 1, 2);
                    Number(joint, "springStrength", "Rigidez", 0, 1e9, 1, 3);
                    Number(joint, "springDamper", "Amortecimento", 0, 1e9, .1m, 3);
                    Toggle("useAcceleration", "Compensar a inércia");
                }
            }
        }
        if (joint.S("kind") == "spring")
        {
            Number(joint, "stiffness", "Rigidez", 0, 100000, .5m);
            Number(joint, "damper", "Amortecimento", 0, 100000, .2m);
        }
        if (joint.S("target") != "")
        {
            var collision = Flag(inspector, "Colisão entre os corpos ligados", 12, row, 294);
            collision.Name = "connected"; collision.Checked = joint.B("connected");
            collision.CheckedChanged += (_, _) => ChangeBody(() => Model.Set(joint, "connected", collision.Checked)); row += 28;
        }
        Title("Movimento");
        FrozenAxes(body);
        Number(body, "drag", "Arrasto linear", 0, 1000, .05m);
        Number(body, "friction", "Atrito", 0, 4, .05m);
        ActionRow("Remover junta", () => ChangeBody(() => Model.ConfigureJoint(""), true));
    }
}
