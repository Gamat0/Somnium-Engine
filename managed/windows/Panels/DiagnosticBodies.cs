// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal readonly record struct DiagnosticBody(bool Hinge, bool Friction, bool Mesh, bool Spring, string Summary, string Hint)
{
    static readonly CultureInfo Portuguese = CultureInfo.GetCultureInfo("pt-BR");
    static string Number(double value) => value.ToString("G", Portuguese);

    internal static (bool Hinge, bool Friction, bool Mesh, bool Spring) Features(JsonObject body)
    {
        var joint = body["joint"] as JsonObject;
        string kind = joint.S("kind");
        return (kind == "hinge", body["friction"] != null || body["staticFriction"] != null,
            body["triangleMesh"] is JsonObject, kind == "spring" || kind == "hinge" && joint.B("spring"));
    }

    // Apenas a configuração da entidade. Zero explícito também conta como atrito configurado.
    public static DiagnosticBody Read(JsonObject entity, bool planar = false)
    {
        if (entity["collider"] is not JsonObject body)
            return new(false, false, false, false, "Sem colisor", "Sem colisor configurado.");

        string type = body.S("type") switch
        {
            "static" => "Estático", "dynamic" => "Dinâmico", "kinematic" => "Cinemático", _ => "Tipo indefinido"
        };
        bool sensor = body.B("sensor");
        var surface = body["triangleMesh"] as JsonObject;
        var joint = body["joint"] as JsonObject;
        var (hinge, friction, mesh, spring) = Features(body);
        string shape = surface != null ? "malha" : body.S("shape", "box") switch
        {
            "box" => "caixa", "sphere" => "esfera/círculo", "capsule" => "cápsula", _ => "forma indefinida"
        };
        string summary = type + (sensor ? " · sensor" : "");
        string hint = summary + " · " + shape;
        if (surface != null)
        {
            // A validação dos índices pertence ao esquema. Aqui só lemos os tamanhos.
            int vertices = (surface["vertices"] as JsonArray)?.Count ?? 0;
            int indices = (surface["indices"] as JsonArray)?.Count ?? 0;
            summary += " · malha";
            if (vertices >= 3 && indices >= 3 && indices % 3 == 0)
            {
                int triangles = indices / 3;
                hint += $" · {vertices} vértices · {triangles} " + (triangles == 1 ? "triângulo" : "triângulos");
            }
            else hint += " incompleta";
        }
        if (hinge && joint != null)
        {
            summary += " · dobradiça";
            hint += joint.S("target") == "" ? "\nDobradiça ligada ao mundo" : "\nDobradiça ligada a outro corpo";
            hint += joint.B("limits")
                ? $" · limites de {Number(joint.N("minAngle", -90))}° a {Number(joint.N("maxAngle", 90))}°"
                : " · sem limites";
            hint += joint.B("motor")
                ? $"\nMotor · alvo {Number(joint.N("motorSpeed", 90))} °/s · torque máximo {Number(joint.N("motorTorque", 10))} N·m"
                : " · motor desligado";
        }
        if (spring && joint != null)
        {
            bool blocked = hinge && (planar || joint.B("motor"));
            summary += blocked ? " · mola inativa" : " · mola";
            if (hinge)
            {
                hint += $"\nMola angular · alvo {Number(joint.N("springTarget"))}°" +
                    $" · rigidez {Number(joint.N("springStrength"))} · amortecimento {Number(joint.N("springDamper"))}";
                if (planar) hint += "\nA mola angular exige uma cena 3D.";
                else if (blocked) hint += "\nO motor tem prioridade sobre a mola.";
                else if (joint.B("useAcceleration")) hint += "\nAcionamento por aceleração.";
            }
            else hint += $"\nMola · repouso {Number(joint.N("distance"))} · rigidez {Number(joint.N("stiffness"))}" +
                $" · amortecimento {Number(joint.N("damper"))}";
        }
        if (surface == null && !hinge && !spring && !sensor) summary += " · " + shape;

        bool dynamicSet = body["friction"] != null, staticSet = body["staticFriction"] != null;
        if (friction)
        {
            string sliding = Number(body.N("friction"));
            string grip = staticSet ? Number(body.N("staticFriction")) : sliding;
            string combine = body.S("frictionCombine") switch
            {
                "average" => "média", "minimum" => "mínimo", "multiply" => "produto",
                "maximum" => "máximo", _ => "padrão"
            };
            hint += "\nAtrito dinâmico " + sliding + (dynamicSet ? "" : " (padrão)") +
                " · estático " + grip + (staticSet ? "" : " (igual ao dinâmico)") + "\nCombinação de atrito · " + combine;
            if (sensor)
            {
                hint += "\nO sensor não aplica o atrito configurado.";
                if (summary.Length + " · atrito inativo".Length <= 40) summary += " · atrito inativo";
            }
            else
            {
                string values = staticSet ? $" {sliding}/{grip}" : " " + sliding;
                summary += " · atrito";
                if (summary.Length + values.Length <= 40) summary += values;
            }
        }
        else if (!sensor) hint += "\nAtrito padrão · 0";
        if (summary.Length > 40) summary = summary.Replace(" · ", ", ");
        return new(hinge, friction, mesh, spring, summary, hint);
    }
}
