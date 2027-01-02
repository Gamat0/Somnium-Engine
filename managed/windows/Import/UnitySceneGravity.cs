// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Text;

namespace Somnium.Windows;

// A origem acompanha apenas a cena local. Não participa da identidade do lote
// e não é incluída no projeto. Cada dimensão é lida no máximo uma vez por origem.
internal sealed class UnitySceneGravity(string folder)
{
    const double Fallback = -9.81;
    readonly record struct Simulation(string? Mode, bool Differs);
    readonly record struct Reading(double Y, string? Detail, double X = 0, double Z = 0,
        double? Speed = null, bool InvalidSpeed = false, Simulation Schedule = default, string? Matrix = null);
    readonly Lazy<string?> timing = new(() => ReadTiming(folder));
    readonly Lazy<Reading> plane = new(() => Read(folder, true));
    readonly Lazy<Reading> space = new(() => Read(folder, false));
    static bool ReadError(Exception e) => e is IOException or InvalidDataException or UnauthorizedAccessException
        or ArgumentException or NotSupportedException;

    internal static UnitySceneGravity? Find(string path, Dictionary<string, UnitySceneGravity> sources)
    {
        try
        {
            var file = new FileInfo(path);
            if (file.FullName.StartsWith(@"\\", StringComparison.Ordinal) || file.Directory == null ||
                new DriveInfo(file.Directory.Root.FullName).DriveType == DriveType.Network ||
                file.Attributes.HasFlag(FileAttributes.ReparsePoint)) return null;
            string? origin = null;
            for (var dir = file.Directory; dir != null; dir = dir.Parent)
            {
                if (dir.Attributes.HasFlag(FileAttributes.ReparsePoint)) return null;
                if (dir.Parent == null || !dir.Name.Equals("Assets", StringComparison.OrdinalIgnoreCase)) continue;
                var settings = new DirectoryInfo(Path.Combine(dir.Parent.FullName, "ProjectSettings"));
                if (!settings.Exists) continue;
                if (origin != null || settings.Attributes.HasFlag(FileAttributes.ReparsePoint)) return null;
                origin = settings.FullName;
            }
            if (origin == null) return null;
            if (!sources.TryGetValue(origin, out var source)) sources.Add(origin, source = new(origin));
            return source;
        }
        catch (Exception e) when (ReadError(e)) { return null; }
    }

    internal static void Apply(UnityDocument doc, bool flat, JsonObject scene, Action<string> note)
    {
        // A cena é um clone do destino. Opções ausentes na origem não devem ser herdadas.
        scene.Remove("gravityX");
        scene.Remove("gravityZ");
        scene.Remove("maxTranslationSpeed2D");
        var source = doc.GravitySource;
        string title = $"{doc.Title} · gravidade {(flat ? "2D" : "3D")}";
        if (source == null)
        {
            scene["gravity"] = Fallback;
            note($"{title} · sem origem local inequívoca. Usado Y = {Fallback}.");
            return;
        }
        var result = (flat ? source.plane : source.space).Value;
        // O passo e o modo não fazem parte da cena. Informe as diferenças sem criar campos inertes.
        string? timing = source.timing.Value;
        if (timing != null || result.Schedule.Differs)
        {
            string settings = string.Join(", ", new[] { timing, result.Schedule.Mode }.Where(s => s != null));
            note($"{doc.Title} · física {(flat ? "2D" : "3D")} de origem · {settings}. A Somnium mantém passos automáticos a 60 Hz.");
        }
        if (result.Matrix != null) note($"{doc.Title} · {result.Matrix}");
        scene["gravity"] = result.Y;
        if (result.Detail != null) note($"{title} · {result.Detail} Usado Y = {result.Y}.");
        void Axis(string key, string axis, double value)
        {
            if (Math.Abs(value) > 1e6) note($"{title} · {axis} fora do intervalo de ±1.000.000. Eixo omitido.");
            else if (value != 0) scene[key] = value;
        }
        Axis("gravityX", "X", result.X);
        // Como nas posições, inverta Z ao passar da origem para a cena, sem alterar a leitura compartilhada.
        if (!flat) Axis("gravityZ", "Z", -result.Z);
        else if (result.Speed is double speed) scene["maxTranslationSpeed2D"] = speed;
        else if (result.InvalidSpeed)
            note($"{doc.Title} · m_MaxTranslationSpeed inválido ou repetido. Use um valor finito de pelo menos 0,0001 que caiba em um float. Limite 2D omitido.");
    }

    static bool Number(string value, out double n) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out n) && double.IsFinite(n);

    static Reading Vector(string? value, string name, bool flat)
    {
        Reading invalid = new(Fallback, $"Confira m_Gravity e o formato de {name}.");
        if (value == null || !value.StartsWith('{') || !value.EndsWith('}')) return invalid;
        var axes = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (string part in value[1..^1].Split(','))
        {
            var pair = part.Split(':', StringSplitOptions.TrimEntries);
            if (pair.Length != 2 || pair[0] is not ("x" or "y" or "z") ||
                !Number(pair[1], out double n) || !axes.TryAdd(pair[0], n)) return invalid;
        }
        if (axes.Count != (flat ? 2 : 3) || !axes.TryGetValue("x", out double x) ||
            !axes.TryGetValue("y", out double y)) return invalid;
        double z = axes.GetValueOrDefault("z");
        return Math.Abs(y) > 1e6 ? new(Fallback, $"{name} com Y fora do intervalo de ±1.000.000.", x, z)
            : new(y, null, x, z);
    }

    static Reading Read(string dir, bool flat)
    {
        string name = flat ? "Physics2DSettings.asset" : "DynamicsManager.asset";
        try
        {
            var fields = Fields(dir, name, flat ? "--- !u!19 &1" : "--- !u!55 &1", flat ? "Physics2DSettings:" : "PhysicsManager:");
            if (fields == null) return new(Fallback, $"{name} ausente ou inacessível.");
            string? mode = fields.GetValueOrDefault("m_SimulationMode"), auto = fields.GetValueOrDefault("m_AutoSimulation");
            Simulation simulation = (mode, auto) switch
            {
                (null, null) => default,
                (null, "0" or "1") => new($"m_AutoSimulation = {auto}", auto == "0"),
                ("0" or "1" or "2", null) => new($"m_SimulationMode = {mode}", mode != "0"),
                _ => new("modo de simulação inválido ou ambíguo", true)
            };
            var result = Vector(fields.GetValueOrDefault("m_Gravity"), name, flat) with
            {
                Schedule = simulation,
                Matrix = MatrixNotice(fields.GetValueOrDefault("m_LayerCollisionMatrix"))
            };
            if (!flat || !fields.TryGetValue("m_MaxTranslationSpeed", out string? speed)) return result;
            return Number(speed, out double n) && n >= .0001 && float.IsFinite((float)n)
                ? result with { Speed = Math.Min(n, (double)float.MaxValue) } : result with { InvalidSpeed = true };
        }
        catch (Exception e) when (ReadError(e)) { return new(Fallback, $"Confira m_Gravity e o formato de {name}."); }
    }

    // Uma matriz de projeto 32 × 32 não equivale à máscara local de 16 bits do colisor.
    static string? MatrixNotice(string? value)
    {
        if (value == null) return null;
        const string prefix = "{_typeName: unsigned int, _data:";
        if (value.StartsWith(prefix, StringComparison.Ordinal) && value.EndsWith('}'))
            value = value[prefix.Length..^1].Trim();
        if (value.Length != 256 || !value.All(Uri.IsHexDigit)) return "m_LayerCollisionMatrix inválida. Confira os filtros de colisão.";
        return value.All(ch => ch is 'F' or 'f') ? null :
            "m_LayerCollisionMatrix contém pares de camadas desativados. Revise as máscaras dos colisores. A matriz global não foi importada.";
    }

    static double Step(Dictionary<string, string> fields, string scalar)
    {
        if (scalar != "") return Number(scalar, out double seconds) ? seconds : 0;
        // Formato racional do TimeManager. A taxa é dada em contagens por segundo.
        long Positive(string key) => long.TryParse(fields.GetValueOrDefault(key), NumberStyles.None,
            CultureInfo.InvariantCulture, out long n) && n > 0 ? n : 0;
        long numerator = Positive("m_Numerator");
        return numerator > 0 && fields.GetValueOrDefault("m_Rate") == ""
            ? (double)Positive("m_Count") * Positive("m_Denominator") / numerator : 0;
    }

    static string? ReadTiming(string dir)
    {
        try
        {
            var fields = Fields(dir, "TimeManager.asset", "--- !u!5 &1", "TimeManager:");
            if (fields == null) return null;
            var changes = new List<string>();
            if (fields.TryGetValue("Fixed Timestep", out var raw))
            {
                double step = Step(fields, raw);
                if (step <= 0) changes.Add("Fixed Timestep inválido ou repetido");
                // Tolere o arredondamento de um tick na taxa de 141.120.000 por segundo.
                else if (Math.Abs(step - 1.0 / 60) > 1e-8)
                    changes.Add($"passo de {step:G9} s");
            }
            if (fields.TryGetValue("m_TimeScale", out string? scale))
            {
                if (!Number(scale, out double factor) || factor < 0) changes.Add("m_TimeScale inválido ou repetido");
                else if (factor == 0) changes.Add("m_TimeScale = 0 (pausa)");
                else if (factor != 1) changes.Add($"m_TimeScale = {factor:G9}");
            }
            return changes.Count == 0 ? null : string.Join(", ", changes);
        }
        catch (Exception e) when (ReadError(e)) { return "TimeManager.asset inválido ou inacessível"; }
    }

    static Dictionary<string, string>? Fields(string dir, string name, string header, string root)
    {
        // O lote pode ter ficado aberto enquanto os scripts eram preparados.
        for (var parent = new DirectoryInfo(dir); parent != null; parent = parent.Parent)
            if (parent.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new InvalidDataException();
        string path = Path.Combine(dir, name);
        if (!File.Exists(path)) return null;
        if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint)) throw new InvalidDataException();
        using var stream = File.OpenRead(path);
        if (stream.Length > 1024 * 1024) throw new InvalidDataException();
        byte[] bytes = new byte[(int)stream.Length];
        stream.ReadExactly(bytes);
        string text = new UTF8Encoding(false, true).GetString(bytes).TrimStart('\uFEFF');
        using var reader = new StringReader(text);
        bool document = false, section = false, fixedStep = false, rate = false;
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        while (reader.ReadLine() is { } line)
        {
            if (line.Length > 8192 || line.Any(char.IsControl)) throw new InvalidDataException();
            line = line.TrimEnd();
            if (line.Length == 0 || line.TrimStart().StartsWith('#')) continue;
            if (!document && line is "%YAML 1.1" or "%TAG !u! tag:unity3d.com,2011:") continue;
            if (!document && line == header) { document = true; continue; }
            if (document && !section && line == root) { section = true; continue; }
            if (!section || !line.StartsWith("  ", StringComparison.Ordinal)) throw new InvalidDataException();
            int colon = line.IndexOf(':');
            if (colon < 0) continue;
            string key = line[..colon].Trim(), value = line[(colon + 1)..].Trim();
            // Só são aceitos campos de primeiro nível e os filhos exatos do passo racional.
            int depth = line.Length - line.TrimStart().Length;
            if (depth == 2)
            {
                fixedStep = key == "Fixed Timestep" && value == "";
                rate = false;
                if (key is not ("m_Gravity" or "m_MaxTranslationSpeed" or "m_SimulationMode" or "m_AutoSimulation"
                    or "m_LayerCollisionMatrix" or "Fixed Timestep" or "m_TimeScale")) continue;
            }
            else if (depth == 4 && fixedStep)
            {
                rate = key == "m_Rate" && value == "";
                if (key is not ("m_Count" or "m_Rate")) continue;
            }
            else if (depth != 6 || !rate || key is not ("m_Numerator" or "m_Denominator")) continue;
            if (!fields.TryAdd(key, value)) fields[key] = "?";
        }
        if (!section) throw new InvalidDataException();
        return fields;
    }
}
