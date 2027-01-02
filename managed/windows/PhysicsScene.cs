// SPDX-License-Identifier: MIT
using System.Runtime.CompilerServices;

namespace Somnium.Windows;

internal static class PhysicsScene
{
    public const string Speed = "maxTranslationSpeed2D";
    public const double DefaultSpeed = 100, MinimumSpeed = .0001, MaximumSpeed = float.MaxValue;
    public const string SpeedLabel = "Máx. por passo (m)";
    public const string LimitTip = "Distância máxima por passo da física 2D. Desmarque para usar a cena sem limite.";
    public static readonly string[] Fields = ["gravityX", "gravity", "gravityZ", Speed];
    static readonly ConditionalWeakTable<JsonObject, JsonNode> previousSpeed = new();

    public static string SpeedHint(double distance) =>
        $"A 60 Hz, {distance:G6} m por passo equivalem a {distance * 60:G6} m/s.";

    public static void Validate(string key, JsonNode value, bool flat)
    {
        if (value is not JsonValue scalar || scalar.TryGetValue<string>(out _) ||
            !scalar.TryGetValue<double>(out double number) &&
            !double.TryParse(value.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out number) ||
            !(key switch
            {
                "gravity" or "gravityX" => Math.Abs(number) <= 1e6,
                "gravityZ" => !flat && Math.Abs(number) <= 1e6,
                Speed => flat && number is >= MinimumSpeed and <= MaximumSpeed,
                _ => false
            }))
            throw new InvalidDataException("Campo ou valor inválido para a física desta cena.");
    }

    // O último limite fica apenas na sessão. Uma cena sem limite não grava o campo.
    public static void LimitTranslation(JsonObject scene, bool enabled)
    {
        if (scene.S("mode") != "2D" || enabled == (scene[Speed] != null)) return;
        if (enabled) scene[Speed] = previousSpeed.TryGetValue(scene, out var saved) ? saved.DeepClone() : DefaultSpeed;
        else if (scene.Remove(Speed, out var old)) previousSpeed.AddOrUpdate(scene, old!);
    }

    // Um limite importado pode exceder o alcance decimal de NumericUpDown.
    public static TextBox SpeedInput(JsonObject scene, int width, Color background, Color ink, Action<double> write)
    {
        var box = new TextBox
        {
            Name = Speed, AccessibleName = SpeedLabel, Width = width, TextAlign = HorizontalAlignment.Right,
            Font = Face(12.5f), BackColor = background, ForeColor = ink, BorderStyle = BorderStyle.FixedSingle,
            Text = scene.N(Speed, DefaultSpeed).ToString("G", CultureInfo.CurrentCulture)
        };
        Tips.SetToolTip(box, SpeedHint(scene.N(Speed, DefaultSpeed)));
        bool valid = true;
        box.TextChanged += (_, _) =>
        {
            valid = double.TryParse(box.Text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double n)
                && n is >= MinimumSpeed and <= MaximumSpeed;
            box.ForeColor = valid ? ink : Color.Salmon;
            Tips.SetToolTip(box, valid ? SpeedHint(n) : "Informe ao menos 0,0001 m por passo. Use vírgula, ponto ou notação científica.");
            if (valid && scene[Speed] != null && n != scene.N(Speed)) write(n);
        };
        box.Leave += (_, _) =>
        {
            if (!valid) box.Text = scene.N(Speed, DefaultSpeed).ToString("G", CultureInfo.CurrentCulture);
        };
        return box;
    }
}
