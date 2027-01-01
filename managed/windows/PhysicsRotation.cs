// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

// O Inspetor e a janela de física mostram graus por segundo. O motor sempre
// recebe radianos por segundo, inclusive no componente Z dos corpos planos.
internal static class PhysicsRotation
{
    public const double Degrees = 180 / Math.PI;
    public const double MaxDegrees = 1e6 * Degrees;
    public const double UnlimitedSpeed = 1e16;
    public const double InitialSpeedLimit = 100;
    public const string SpeedTip = "Max Linear Velocity · Limita a velocidade total antes da simulação. Zero também é um limite válido.";
    public static bool SpeedLimited(JsonObject body) => body.N("maxLinearVelocity", UnlimitedSpeed) < UnlimitedSpeed;
    public const double MaxInertia = 1e12;
    public const double MinInertia2D = .000001;
    public const string InterpolationTip = "Suaviza a pose exibida entre passos da física. Interpolar usa as duas últimas poses. Extrapolar estima a próxima.";
    public const string InertiaTip = "O cálculo automático acompanha a massa e a forma. O modo manual começa em 1 kg·m² por eixo.";
    public const string CenterTip = "O centro de massa automático acompanha o centro do colisor com a escala aplicada. Em sensores, usa a origem. O valor manual é local e independe da escala.";
    public const string InertiaAxesTip = "Orientação local dos eixos de inércia em graus, na ordem Y, X, Z. Zero alinha os eixos aos do corpo.";
    public static readonly (string Id, string Label)[] Modes =
        [("none", "Nenhuma"), ("interpolate", "Interpolar"), ("extrapolate", "Extrapolar")];

    public static double Damping(JsonObject body) => body.N("angularDamping", .05);
    public static double Limit(JsonObject body) => body.N("maxAngularVelocity", 50) * Degrees;
    public static double Radians(double degrees) => Math.Clamp(degrees / Degrees, -1e6, 1e6);

    public static double ReadAxis(JsonObject body, string key, int axis)
    {
        if (body[key] is JsonArray { Count: 3 } vector && TryRead(vector[axis], out double value)) return value;
        return key == "inertiaTensor" ? 1 : 0;
    }

    public static JsonArray ManualCenter(JsonObject body, bool flat)
    {
        if (body.B("sensor")) return new JsonArray(0, 0, 0);
        double Coordinate(int i)
        {
            double scale = body.Parent?["scale"] is JsonArray { Count: 3 } axes && TryRead(axes[i], out double n) ? n : 1;
            return Math.Clamp(ReadAxis(body, "offset", i) * scale, -1e6, 1e6);
        }
        return new JsonArray(Coordinate(0), Coordinate(1), flat ? 0 : Coordinate(2));
    }

    public static JsonArray WithAxis(JsonObject body, string key, int axis, double value, bool flat)
    {
        var next = body[key] is JsonArray { Count: 3 } vector ? vector.DeepClone().AsArray() :
            key == "centerOfMass" ? ManualCenter(body, flat) :
            key == "inertiaTensor" ? new JsonArray(1, 1, 1) : new JsonArray(0, 0, 0);
        next[axis] = value;
        return next;
    }

    static bool TryRead(JsonNode? node, out double value)
    {
        value = 0;
        if (node is not JsonValue v || v.TryGetValue<string>(out _)) return false;
        if (v.TryGetValue<double>(out value)) return double.IsFinite(value);
        if (v.TryGetValue<float>(out float single)) { value = single; return float.IsFinite(single); }
        return double.TryParse(v.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value);
    }

    public static void Validate(string key, JsonNode value, bool flat)
    {
        bool ValidAxis(JsonNode? n) => TryRead(n, out double a) && (key == "inertiaTensor"
            ? a is >= 0 and <= MaxInertia : Math.Abs(a) <= 1e6);
        bool valid = key switch
        {
            "angularVelocity" or "inertiaTensor" or "centerOfMass" or "inertiaTensorRotation" =>
                value is JsonArray { Count: 3 } vector &&
                vector.All(ValidAxis) && (key != "inertiaTensor" || !flat || TryRead(vector[2], out double z) && z > 0),
            "rotationLocks" => TryRead(value, out double bits) && bits is >= 0 and <= 7 &&
                bits == Math.Truncate(bits) && (!flat || bits is 0 or 4),
            "angularDamping" => TryRead(value, out double n) && n is >= 0 and <= 1000,
            "maxAngularVelocity" => TryRead(value, out double limit) && limit is >= 0 and <= 1e6,
            "maxLinearVelocity" => !flat && TryRead(value, out double speed) && speed is >= 0 and <= UnlimitedSpeed,
            "interpolation" => Modes.Any(option => option.Id == value.ToString()),
            _ => true
        };
        if (!valid) throw new InvalidDataException("Parâmetro do corpo fora dos limites da física.");
    }
}

internal sealed partial class PhysicsModel
{
    public void AutomaticCenterOfMass(bool automatic)
    {
        if (Collider is not { } body || body.S("type") == "static" || automatic == (body["centerOfMass"] == null)) return;
        if (!automatic) Set(body, "centerOfMass", PhysicsRotation.ManualCenter(body, Flat));
        else
        {
            Root();
            Remember();
            body.Remove("centerOfMass");
        }
    }

    public void AutomaticInertia(bool automatic)
    {
        if (Collider is not { } body || body.S("type") != "dynamic") return;
        if (!automatic)
        {
            if (body["inertiaTensor"] == null) Set(body, "inertiaTensor", new JsonArray(1, 1, 1));
        }
        else if (body["inertiaTensor"] != null || body["inertiaTensorRotation"] != null)
        {
            Root();
            Remember();
            body.Remove("inertiaTensor");
            body.Remove("inertiaTensorRotation");
        }
    }
}

internal sealed partial class PhysicsEditor
{
    void RotationFields(JsonObject body, bool dynamic)
    {
        void Scalar(string key, string title, double value, double min, double max, int digits, decimal step,
            Action<double> edit, string tip)
        {
            var label = inspector.Add(Caption(title, 139, 24, Letters, 12.5f), 12, row);
            var number = NumberBox(title, key, 154, 149, min, max, digits, step, value);
            Tips.SetToolTip(label, tip);
            Tips.SetToolTip(number, tip);
            number.ValueChanged += (_, _) => ChangeBody(() => edit((double)number.Value));
            row += 28;
        }

        int first = Model.Flat ? 2 : 0;
        Title(Model.Flat ? "Rotação no plano" : "Velocidade e rotação");
        if (dynamic && !Model.Flat)
        {
            var limited = Flag(inspector, "Limitar velocidade", 12, row, 291);
            limited.Name = "limitLinearVelocity";
            limited.Checked = PhysicsRotation.SpeedLimited(body);
            Tips.SetToolTip(limited, PhysicsRotation.SpeedTip);
            limited.CheckedChanged += (_, _) => ChangeBody(() => Model.Set(body, "maxLinearVelocity",
                limited.Checked ? PhysicsRotation.InitialSpeedLimit : PhysicsRotation.UnlimitedSpeed), true);
            row += 28;
            if (limited.Checked)
                Scalar("maxLinearVelocity", "Vel. máx. (m/s)", body.N("maxLinearVelocity"),
                    0, PhysicsRotation.UnlimitedSpeed, 3, .5m,
                    value => Model.Set(body, "maxLinearVelocity", value, true), PhysicsRotation.SpeedTip);
        }
        if (dynamic || Model.Flat)
        {
            for (int i = first; i < 3; ++i)
            {
                int axis = i;
                char name = "XYZ"[axis];
                double degrees = PhysicsRotation.ReadAxis(body, "angularVelocity", axis) * PhysicsRotation.Degrees;
                Scalar("angularVelocity" + name, $"Giro inicial {name} (°/s)", degrees, -PhysicsRotation.MaxDegrees,
                    PhysicsRotation.MaxDegrees, 3, 5m, value => Model.Axis("angularVelocity", axis, PhysicsRotation.Radians(value)),
                    "Velocidade angular inicial em graus por segundo. Um valor negativo inverte o sentido.");
            }
        }
        if (dynamic)
            Scalar("angularDamping", "Arrasto angular", PhysicsRotation.Damping(body),
                0, 1000, 3, .05m, value => Model.Set(body, "angularDamping", value, true),
                "Quanto maior o amortecimento angular, mais rapidamente o giro diminui.");
        if (!Model.Flat)
            Scalar("maxAngularVelocity", "Giro máximo (°/s)", PhysicsRotation.Limit(body),
                0, PhysicsRotation.MaxDegrees, 3, 5m, value => Model.Set(body, "maxAngularVelocity", PhysicsRotation.Radians(value), true),
                "Limite da velocidade angular total em graus por segundo.");

        inspector.Add(Caption("Travar rotação", 108, 24, Letters, 12.5f), 12, row);
        for (int i = first; i < 3; ++i)
        {
            int bit = 1 << i;
            string name = "XYZ"[i].ToString();
            var flag = Flag(inspector, name, 122 + 60 * (i - first), row, 57);
            flag.Name = "freezeRotation" + name;
            flag.AccessibleName = "Travar rotação " + name;
            Tips.SetToolTip(flag, Model.Flat ? "Trava o giro em Z." : "Trava o giro no eixo principal de inércia " + name + ".");
            flag.Checked = ((int)body.N("rotationLocks") & bit) != 0;
            flag.CheckedChanged += (_, _) => ChangeBody(() => Model.Set(body, "rotationLocks",
                ((int)body.N("rotationLocks") ^ bit) & (Model.Flat ? 4 : 7)));
        }
        row += 28;

        var center = Flag(inspector, "Centro de massa automático", 12, row, 291);
        center.Name = "automaticCenterOfMass";
        center.Checked = body["centerOfMass"] == null;
        Tips.SetToolTip(center, PhysicsRotation.CenterTip);
        center.CheckedChanged += (_, _) => ChangeBody(() => Model.AutomaticCenterOfMass(center.Checked), true);
        row += 28;
        if (!center.Checked)
        {
            for (int i = 0; i < (Model.Flat ? 2 : 3); ++i)
            {
                int axis = i;
                char name = "XYZ"[axis];
                Scalar("centerOfMass" + name, $"Centro de massa {name}", PhysicsRotation.ReadAxis(body, "centerOfMass", axis),
                    -1e6, 1e6, 5, .1m, value => Model.Axis("centerOfMass", axis, value), PhysicsRotation.CenterTip);
            }
        }
        if (!dynamic) return;

        var automatic = Flag(inspector, "Inércia automática", 12, row, 291);
        automatic.Name = "automaticInertia";
        automatic.Checked = body["inertiaTensor"] == null;
        Tips.SetToolTip(automatic, PhysicsRotation.InertiaTip);
        automatic.CheckedChanged += (_, _) => ChangeBody(() => Model.AutomaticInertia(automatic.Checked), true);
        row += 28;
        if (automatic.Checked) return;
        for (int i = first; i < 3; ++i)
        {
            int axis = i;
            char name = "XYZ"[axis];
            Scalar("inertiaTensor" + name, $"Inércia {name} (kg·m²)", PhysicsRotation.ReadAxis(body, "inertiaTensor", axis),
                Model.Flat ? PhysicsRotation.MinInertia2D : 0, PhysicsRotation.MaxInertia, 6, .1m,
                value => Model.Axis("inertiaTensor", axis, value),
                Model.Flat ? "Momento de inércia positivo em torno de Z." :
                    "Momento de inércia no eixo local. Zero bloqueia a resposta ao torque nesse eixo.");
        }
        if (Model.Flat) return;
        Title("Eixos de inércia · ordem Y, X, Z");
        for (int i = 0; i < 3; ++i)
        {
            int axis = i;
            char name = "XYZ"[axis];
            Scalar("inertiaTensorRotation" + name, $"Ângulo {name} (°)", PhysicsRotation.ReadAxis(body, "inertiaTensorRotation", axis),
                -1e6, 1e6, 3, 5m, value => Model.Axis("inertiaTensorRotation", axis, value), PhysicsRotation.InertiaAxesTip);
        }
    }
}
