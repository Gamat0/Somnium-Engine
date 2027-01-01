// SPDX-License-Identifier: MIT
using System.Text.RegularExpressions;

namespace Somnium.Windows;

internal sealed partial class SettingsModel
{
    public const int ActionLimit = 64;
    public JsonArray NamedActions => Draft.A("inputActions");

    // Equivalente ao esquema portátil de engine/input-actions.ts. O editor
    // destaca o campo incorreto antes de enviar o projeto para validação final.
    static readonly Regex InputName = new(@"\A[\p{L}_][\p{L}\p{M}\p{Nd}_ -]*\z", RegexOptions.CultureInvariant);
    static readonly Regex InputCode = new(@"\A(?:Key[A-Z]|Digit[0-9]|Numpad[0-9]|Mouse[0-4]|F(?:[1-9]|1[0-9]|2[0-4])|Arrow(?:Up|Down|Left|Right)|(?:Shift|Control|Alt)(?:Left|Right)|Space|Enter|Escape|Tab|Backspace|Delete|Insert|Home|End|PageUp|PageDown)\z",
        RegexOptions.CultureInvariant);
    static readonly Regex ReservedCode = new(InputCode.ToString(), RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    static readonly HashSet<string> CommonNames = new(
        ["left", "right", "up", "down", "jump", "use", "fire", "interact", "fire1", "horizontal", "vertical"],
        StringComparer.OrdinalIgnoreCase);

    internal static bool KnownCode(string code) => InputCode.IsMatch(code) || GameInput.PadButtons.Any(b => b.Name == code);

    public static string ToggleDevice(string raw, string code) =>
        KeysOf(raw).Contains(code) ? string.Join(',', KeysOf(raw).Where(item => item != code)) : AddBinding(raw, code);

    public int AddInputAction()
    {
        if (NamedActions.Count >= ActionLimit) throw new InvalidDataException("O projeto aceita até 64 ações adicionais.");
        var names = Draft.Objects("inputActions").Select(item => item.S("name")).ToHashSet(StringComparer.OrdinalIgnoreCase);
        string candidate = "NovaAcao";
        for (int i = 2; names.Contains(candidate); i++) candidate = "NovaAcao" + i;
        Draft["inputActions"] ??= new JsonArray();
        NamedActions.Add(new JsonObject { ["name"] = candidate, ["bindings"] = "" });
        return NamedActions.Count - 1;
    }

    public void RemoveInputAction(int row)
    {
        if ((uint)row >= NamedActions.Count) throw new InvalidDataException("Selecione uma ação adicional.");
        NamedActions.RemoveAt(row);
        if (NamedActions.Count == 0 && original["inputActions"] == null) Draft.Remove("inputActions");
    }

    public (int Row, string Error)? InputError()
    {
        if (NamedActions.Count > ActionLimit) return (0, "O projeto aceita até 64 ações adicionais.");
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int row = 0; row < NamedActions.Count; row++)
        {
            var entry = NamedActions[row];
            string name = entry.S("name"), raw = entry.S("bindings");
            if (name.Length is 0 or > 48 || name != name.Trim() || !InputName.IsMatch(name))
                return (row, "Dê um nome de até 48 caracteres à ação. Comece com letra ou _ e use letras, números, espaços, _ ou -.");
            if (CommonNames.Contains(name) || ReservedCode.IsMatch(name))
                return (row, "Nome reservado pela entrada do jogo. Escolha outro nome para " + name + ".");
            if (!names.Add(name.Normalize())) return (row, "O nome " + name + " está repetido nas ações.");
            if (raw.Length > 256) return (row, "A ação " + name + " aceita até 256 caracteres de entrada.");
            if (raw.Length == 0) continue;
            HashSet<string> codes = [];
            foreach (string code in raw.Split(',', StringSplitOptions.TrimEntries))
            {
                if (!KnownCode(code)) return (row, $"Entrada inválida em {name}. Use Capturar ou Dispositivos.");
                if (!codes.Add(code)) return (row, $"O código {code} aparece mais de uma vez em {name}.");
            }
        }
        return null;
    }
}
