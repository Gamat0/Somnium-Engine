// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class SettingsModel
{
    public const int AxisLimit = 256;
    public JsonArray Axes => Draft.A("inputAxes");
    public static readonly string[] AxisTypes = ["buttons", "mouse", "joystick"];

    static JsonObject AxisDefaults(string type)
    {
        if (!AxisTypes.Contains(type)) throw new InvalidDataException("Escolha um tipo de eixo.");
        return new JsonObject
        {
            ["type"] = type, ["negativeButton"] = "", ["positiveButton"] = "",
            ["altNegativeButton"] = "", ["altPositiveButton"] = "",
            ["gravity"] = type == "buttons" ? 3 : 0,
            ["dead"] = type switch { "buttons" => .001, "joystick" => .19, _ => 0 },
            ["sensitivity"] = type switch { "buttons" => 3, "joystick" => 1, _ => .1 },
            ["snap"] = type == "buttons", ["invert"] = false,
            ["axis"] = 0, ["joyNum"] = 0, ["descriptiveName"] = "", ["descriptiveNegativeName"] = ""
        };
    }

    JsonObject AxisAt(int row) => (uint)row < Axes.Count && Axes[row] is JsonObject item ? item :
        throw new InvalidDataException("Selecione um eixo.");

    public int AddAxis(string type = "buttons", int? duplicate = null)
    {
        if (Axes.Count >= AxisLimit) throw new InvalidDataException("O projeto aceita até 256 eixos.");
        JsonObject axis;
        if (duplicate is int source) axis = AxisAt(source).DeepClone().AsObject();
        else
        {
            axis = AxisDefaults(type);
            int n = 1;
            var names = Draft.Objects("inputAxes").Select(a => a.S("name")).ToHashSet();
            while (names.Contains("Eixo " + n)) n++;
            axis["name"] = "Eixo " + n;
        }
        Draft["inputAxes"] ??= new JsonArray();
        int index = duplicate + 1 ?? Axes.Count;
        Axes.Insert(index, axis);
        return index;
    }

    public void RemoveAxis(int row)
    {
        AxisAt(row);
        Axes.RemoveAt(row);
        if (Axes.Count == 0 && original["inputAxes"] == null) Draft.Remove("inputAxes");
    }

    // A troca de fonte preserva identificador, descrições, botões e ajustes manuais.
    public void SetAxisType(int row, string type, bool reset = false)
    {
        var axis = AxisAt(row);
        var defaults = AxisDefaults(type);
        var before = AxisDefaults(axis.S("type"));
        foreach (string key in new[] { "gravity", "dead", "sensitivity", "snap", "invert" })
            if (reset || JsonNode.DeepEquals(axis[key], before[key])) axis[key] = defaults[key]!.DeepClone();
        axis["type"] = type;
        if (!reset && type == "mouse" && axis.N("axis") > 3) axis["axis"] = 0;
    }

    public (int Row, string Error)? AxisError()
    {
        if (Draft.ContainsKey("inputAxes") && Draft["inputAxes"] is not JsonArray)
            return (0, "A lista de eixos é inválida.");
        if (Axes.Count > AxisLimit) return (0, "O projeto aceita até 256 eixos.");
        for (int i = 0; i < Axes.Count; i++)
        {
            if (Axes[i] is not JsonObject a) return (i, "Registro de eixo inválido.");
            bool Text(string key, int limit) => a[key] is JsonValue val && val.TryGetValue<string>(out var s)
                && s.Length <= limit && !s.Any(char.IsControl);
            bool Number(string key, int max, bool integer = false)
            {
                if (a[key] is not JsonValue val || val.TryGetValue<string>(out _)) return false;
                double n = a.N(key, double.NaN);
                return n >= 0 && n <= max && (!integer || n == Math.Truncate(n));
            }
            if (!Text("name", 64) || a.S("name").Length == 0 || a.S("name") != a.S("name").Trim())
                return (i, "Use um nome de 1 a 64 caracteres, sem espaços nas extremidades ou caracteres de controle.");
            if (!AxisTypes.Contains(a.S("type"))) return (i, "Escolha o tipo de entrada do eixo.");
            if (!Text("negativeButton", 64) || !Text("positiveButton", 64) ||
                !Text("altNegativeButton", 64) || !Text("altPositiveButton", 64))
                return (i, "Cada botão aceita até 64 caracteres, sem caracteres de controle.");
            if (!Text("descriptiveName", 128) || !Text("descriptiveNegativeName", 128))
                return (i, "Cada descrição aceita até 128 caracteres, sem caracteres de controle.");
            if (!Number("gravity", 10000) || !Number("sensitivity", 10000) || !Number("dead", 1))
                return (i, "Gravidade e sensibilidade devem estar entre 0 e 10000. Zona morta deve estar entre 0 e 1.");
            if (!Number("axis", 27, true) || !Number("joyNum", 8, true))
                return (i, "Use um canal de 0 a 27 e um controle de 0 a 8.");
            if (a.S("type") == "mouse" && a.N("axis") > 3)
                return (i, "O mouse aceita os canais de 0 a 3.");
            if (a["snap"]?.GetValueKind() is not (JsonValueKind.True or JsonValueKind.False) ||
                a["invert"]?.GetValueKind() is not (JsonValueKind.True or JsonValueKind.False))
                return (i, "Confira as opções de inversão e retorno a zero.");
        }
        return null;
    }
}
