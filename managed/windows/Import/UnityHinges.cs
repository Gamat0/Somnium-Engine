// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    internal sealed partial class UnityConversion
    {
        readonly List<(JsonObject Owner, UnityBlock Hinge, EventScope Scope)> hinges = [];
        static bool IsHinge(UnityBlock b) => b.Kind is "HingeJoint" or "HingeJoint2D" && b.Num("m_Enabled", 1) != 0;
        static bool IsConnectedBody(string key) => key is "m_ConnectedBody" or "m_ConnectedRigidBody" or "m_ConnectedRigidbody";
        static bool HingeOverride(string key) => IsConnectedBody(key) ||
            key is "m_EnableCollision" or "m_UseLimits" or "m_UseMotor" or "m_UseConnectedAnchor" or "m_AutoConfigureConnectedAnchor"
                or "m_Motor.targetVelocity" or "m_Motor.force" or "m_Motor.freeSpin" or "m_Motor.m_MotorSpeed" or "m_Motor.m_MaximumMotorForce"
                or "m_UseSpring" or "m_UseAcceleration" or "m_Spring.spring" or "m_Spring.damper" or "m_Spring.targetPosition"
                or "m_Limits.min" or "m_Limits.max" or "m_AngleLimits.m_LowerAngle" or "m_AngleLimits.m_UpperAngle" ||
            key.StartsWith("m_Axis.", StringComparison.Ordinal) || key.StartsWith("m_Anchor.", StringComparison.Ordinal) ||
            key.StartsWith("m_ConnectedAnchor.", StringComparison.Ordinal);

        static Matrix4x4 HingeTransform(JsonObject obj, bool flat)
        {
            if (!flat) return SceneData.Transform(obj);
            var scale = SceneData.Vec(obj["scale"], Vector3.One);
            var position = SceneData.Vec(obj["position"]);
            return Matrix4x4.CreateScale(scale.X, scale.Y, 1) *
                Matrix4x4.CreateRotationZ(SceneData.Vec(obj["rotation"]).Z * (MathF.PI / 180)) *
                Matrix4x4.CreateTranslation(position.X, position.Y, 0);
        }

        void ApplyHinge(JsonObject owner, UnityBlock hinge, EventScope scope)
        {
            bool flat = hinge.Kind == "HingeJoint2D";
            string title = owner.S("name") + " · " + hinge.Kind + " · ";
            if (owner["collider"] is not JsonObject col || col.S("type") != "dynamic" ||
                physics2d.Contains(owner.S("id")) != flat)
            {
                Note(title + "A dobradiça requer um corpo dinâmico na raiz com colisor da mesma dimensão.");
                return;
            }
            if (col["joint"] != null)
            {
                Note(title + "Apenas uma junta por corpo foi mantida.");
                return;
            }
            if (hinge.Ref("m_ConnectedArticulationBody") != 0)
            {
                Note(title + "A articulação conectada não tem conversão.");
                return;
            }
            JsonObject? target = null;
            string field = hinge.Fields.Keys.FirstOrDefault(IsConnectedBody) ?? "m_ConnectedBody";
            if (hinge[field] != "" && !long.TryParse(UnityBlock.Part(hinge[field], "fileID"),
                NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
            {
                Note(title + "Referência de corpo inválida. A junta foi omitida para evitar fixação indevida ao mundo.");
                return;
            }
            if (hinge.Ref(field) != 0)
            {
                var other = scope.Resolve(hinge, field);
                if (other == null || other.Source.Kind != (flat ? "Rigidbody2D" : "Rigidbody") ||
                    other.Owner == owner || other.Owner["collider"] == null || physics2d.Contains(other.Owner.S("id")) != flat)
                {
                    Note(title + "Corpo conectado ausente ou incompatível. A junta foi omitida para evitar fixação indevida ao mundo.");
                    return;
                }
                target = other.Owner;
            }
            var pivot = Position(hinge.Vector("m_Anchor"));
            var anchor = Position(hinge.Vector("m_ConnectedAnchor"));
            bool automatic = hinge.Num("m_AutoConfigureConnectedAnchor", 1) != 0;
            if (flat) pivot.Z = anchor.Z = 0;
            if (automatic)
            {
                // A cópia serializada da âncora automática pode estar zerada.
                // Calcule na geometria da instância, após substituições do prefab.
                anchor = Vector3.Transform(pivot, HingeTransform(owner, flat));
                if (target != null)
                {
                    if (!Matrix4x4.Invert(HingeTransform(target, flat), out var inverse))
                    {
                        Note(title + "Escala nula no alvo impede o cálculo da âncora. A junta foi omitida.");
                        return;
                    }
                    anchor = Vector3.Transform(anchor, inverse);
                }
            }
            static bool Point(Vector3 v) => Math.Abs(v.X) <= 1e6f && Math.Abs(v.Y) <= 1e6f && Math.Abs(v.Z) <= 1e6f;
            if (!Point(pivot) || !Point(anchor))
            {
                Note(title + "Âncora ou pivô fora dos limites da Somnium. A junta foi omitida.");
                return;
            }
            float Clamp(float value, float min, float max)
            {
                if (value < min || value > max) Note(title + "Parâmetro da junta limitado ao intervalo aceito.");
                return Math.Clamp(value, min, max);
            }
            float min = Clamp(flat ? hinge.Read("m_AngleLimits", "m_LowerAngle") : hinge.Read("m_Limits", "min"), -180, 180);
            float max = Clamp(flat ? hinge.Read("m_AngleLimits", "m_UpperAngle") : hinge.Read("m_Limits", "max"), -180, 180);
            bool limits = hinge.Num("m_UseLimits") != 0;
            if (min > max)
            {
                Note(title + "Batentes invertidos. Os limites foram desativados.");
                min = -180; max = 180;
                limits = false;
            }
            var joint = new JsonObject
            {
                ["kind"] = "hinge", ["target"] = target.S("id"), ["connected"] = hinge.Num("m_EnableCollision") != 0,
                ["distance"] = 0, ["stiffness"] = 0, ["damper"] = 0,
                ["pivot"] = Coordinates(pivot), ["anchor"] = Coordinates(anchor), ["autoAnchor"] = automatic,
                ["limits"] = limits, ["minAngle"] = min, ["maxAngle"] = max,
                ["motor"] = hinge.Num("m_UseMotor") != 0,
                ["motorSpeed"] = Clamp(hinge.Read("m_Motor", flat ? "m_MotorSpeed" : "targetVelocity"), -1e6f, 1e6f),
                ["motorTorque"] = Clamp(hinge.Read("m_Motor", flat ? "m_MaximumMotorForce" : "force"), 0, 1e9f)
            };
            if (flat) joint["useConnectedAnchor"] = hinge.Num("m_UseConnectedAnchor", 1) != 0;
            else
            {
                // Rotações são vetores axiais. A reflexão de Z inverte X e Y
                // do eixo, preservando o sinal dos ângulos e da velocidade.
                bool hasAxis = hinge.Fields.ContainsKey("m_Axis") ||
                    hinge.Fields.Keys.Any(k => k.StartsWith("m_Axis.", StringComparison.Ordinal));
                var axis = -Position(hasAxis ? hinge.Vector("m_Axis") : Vector3.UnitX);
                if (!Point(axis) || axis.LengthSquared() < 1e-16f)
                {
                    Note(title + "Eixo nulo ou inválido. A junta foi omitida.");
                    return;
                }
                joint["axis"] = Coordinates(Vector3.Normalize(axis));
                joint["freeSpin"] = hinge.Read("m_Motor", "freeSpin") != 0;
                joint["spring"] = hinge.Num("m_UseSpring") != 0;
                joint["springStrength"] = Clamp(hinge.Read("m_Spring", "spring"), 0, 1e9f);
                joint["springDamper"] = Clamp(hinge.Read("m_Spring", "damper"), 0, 1e9f);
                joint["springTarget"] = Clamp(hinge.Read("m_Spring", "targetPosition"), -180, 180);
                joint["useAcceleration"] = hinge.Num("m_UseAcceleration") != 0;
                if (hinge.Num("m_AutoConfigureConnectedOrientation", 1) == 0 ||
                    hinge.Num("m_MassScale", 1) != 1 || hinge.Num("m_ConnectedMassScale", 1) != 1 ||
                    hinge.Read("m_Limits", "bounciness") != 0 || hinge.Read("m_Limits", "contactDistance") != 0)
                    Note(title + "A referência usa a orientação inicial, sem escala de massa ou opções extras dos batentes.");
            }
            if (float.IsFinite(hinge.Num("m_BreakForce", float.PositiveInfinity)) ||
                float.IsFinite(hinge.Num("m_BreakTorque", float.PositiveInfinity)))
                Note(title + "Ruptura por força ou torque não foi convertida.");
            col["joint"] = joint;
        }
    }
}
