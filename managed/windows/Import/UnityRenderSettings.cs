// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Somnium.Windows;

// O diagnóstico é local. A prévia de outro nível de qualidade não altera a cena.
internal sealed record UnityRenderSettings(string[] Levels, string[] Reports, int Selected)
{
    internal (string Name, int Level)[] Targets { get; init; } = [];
    // Uma cena pode ser exportada para outra plataforma. Só transporte uma
    // grade comum a todos os níveis resolvidos, inclusive o padrão global usado.
    internal bool CommonLdr32 { get; init; }
    const string Quality = "QualitySettings.asset", Graphics = "GraphicsSettings.asset";
    const string Urp = "bf2edee5c58d82540a51f03df9d42094", Hdrp = "0cf1dab834d4ec34195b920ea7bbf9ec";
    static readonly StringComparer Paths = StringComparer.OrdinalIgnoreCase;
    static readonly UTF8Encoding Utf8 = new(false, true);
    static readonly Regex Reference = new(@"^\{fileID: *(-?[0-9]+)(?:, *guid: *([a-fA-F0-9]{32}), *type: *[0-9]+)?\}$",
        RegexOptions.NonBacktracking | RegexOptions.CultureInvariant);
    static bool ReadError(Exception e) => e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or NotSupportedException;
    static UnityRenderSettings Unknown(string detail) => new([], ["Pipeline não resolvido. " + detail], 0);

    internal static bool IsSettings(string file) =>
        Paths.Equals(Path.GetFileName(Path.GetDirectoryName(file)), "ProjectSettings") &&
        (Paths.Equals(Path.GetFileName(file), Quality) || Paths.Equals(Path.GetFileName(file), Graphics));

    internal static string? QualityFile(string root)
    {
        try
        {
            string folder = Path.Combine(Path.GetFullPath(root), "ProjectSettings");
            if (folder.StartsWith(@"\\", StringComparison.Ordinal) || !LocalFolder(folder)) return null;
            string file = Path.Combine(folder, Quality);
            return File.Exists(file) && (File.GetAttributes(file) & FileAttributes.ReparsePoint) == 0 ? file : null;
        }
        catch (Exception e) when (ReadError(e)) { return null; }
    }

    internal static UnityRenderSettings? Inspect(string[] files)
    {
        try
        {
            var projects = new HashSet<string>(Paths);
            foreach (var file in files)
            {
                bool settings = IsSettings(file);
                if (!settings && Path.GetExtension(file).ToLowerInvariant() is not (".unity" or ".prefab" or ".mat")) continue;
                var path = Path.GetFullPath(file);
                if (path.StartsWith(@"\\", StringComparison.Ordinal)) continue;
                var dir = new FileInfo(path).Directory;
                while (dir?.Parent != null)
                {
                    if ((dir.Attributes & FileAttributes.ReparsePoint) != 0) break;
                    if (settings || Paths.Equals(dir.Name, "Assets"))
                    {
                        var root = dir.Parent.FullName;
                        if (LocalFolder(root) && LocalFolder(Path.Combine(root, "ProjectSettings"))) projects.Add(root);
                        break;
                    }
                    dir = dir.Parent;
                }
            }
            return projects.Count switch
            {
                0 => null,
                1 => ReadProject(projects.Single()),
                _ => Unknown("O lote reúne vários projetos. Analise cada projeto separadamente.")
            };
        }
        catch (Exception e) when (ReadError(e)) { return Unknown("Confira o acesso e o formato de ProjectSettings."); }
    }

    static bool LocalFolder(string folder)
    {
        if (!Directory.Exists(folder)) return false;
        for (var dir = new DirectoryInfo(folder); dir != null; dir = dir.Parent)
            if ((dir.Attributes & FileAttributes.ReparsePoint) != 0) return false;
        return true;
    }

    static string[] Read(string path, int limit = 1024 * 1024)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException();
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (stream.Length > limit) throw new InvalidDataException();
        byte[] bytes = new byte[(int)stream.Length];
        stream.ReadExactly(bytes);
        var lines = Utf8.GetString(bytes).TrimStart('\uFEFF').ReplaceLineEndings("\n").Split('\n');
        if (lines.Length > 32768 || lines.Any(l => l.Length > 8192 || l.Any(char.IsControl))) throw new InvalidDataException();
        return lines;
    }

    static string? Field(IEnumerable<string> lines, string prefix)
    {
        string? found = null;
        foreach (var line in lines)
            if (line.StartsWith(prefix, StringComparison.Ordinal))
            {
                if (found != null) throw new InvalidDataException();
                found = line[prefix.Length..].Trim();
            }
        return found;
    }

    static int Index(string? value) => int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : -1;
    static string[] Document(string path, string header, string root)
    {
        var lines = Read(path);
        if (lines.Count(l => l.StartsWith("---", StringComparison.Ordinal)) != 1 ||
            !lines.Contains(header) || !lines.Contains(root)) throw new InvalidDataException();
        return lines;
    }

    static UnityRenderSettings ReadProject(string root)
    {
        string settings = Path.Combine(root, "ProjectSettings");
        var file = Path.Combine(settings, Quality);
        if (!File.Exists(file)) return Unknown("Falta QualitySettings.asset para confirmar a qualidade do Windows.");
        var quality = Document(file, "--- !u!47 &1", "QualitySettings:");
        int current = Index(Field(quality, "  m_CurrentQuality:"));
        int start = Array.IndexOf(quality, "  m_QualitySettings:");
        if (start < 0) return Unknown("A lista de QualitySettings.asset está ausente.");
        int platform = Array.IndexOf(quality, "  m_PerPlatformDefaultQuality:");
        var defaults = platform < 0 ? Array.Empty<string>() : quality.Skip(platform + 1)
            .TakeWhile(l => l.StartsWith("    ", StringComparison.Ordinal)).ToArray();
        int PlatformLevel(string key)
        {
            try { return Index(Field(defaults, $"    {key}:")); }
            catch (InvalidDataException) { return -1; } // Não adivinhe o nível em caso de duplicata.
        }
        int windows = PlatformLevel("Standalone"), web = PlatformLevel("WebGL"), android = PlatformLevel("Android");
        var levels = new List<string>();
        var refs = new List<string?>();
        for (int i = start + 1; i < quality.Length && quality[i].StartsWith("  - ", StringComparison.Ordinal);)
        {
            if (levels.Count == 64) return Unknown("Há mais de 64 níveis de qualidade.");
            int begin = i++;
            while (i < quality.Length && (quality[i].Length == 0 || quality[i].StartsWith("    ", StringComparison.Ordinal))) i++;
            var fields = quality[(begin + 1)..i];
            var name = Field(fields, "    name:")?.Trim('"', '\'');
            levels.Add($"{levels.Count} · {(name is { Length: > 0 and <= 80 } ? name : "Sem nome")}");
            refs.Add(Field(fields, "    customRenderPipeline:"));
        }
        if (levels.Count == 0) return Unknown("A lista de qualidade está vazia ou em formato incompatível.");
        string? fallback = null;
        try { fallback = Field(Document(Path.Combine(settings, Graphics), "--- !u!30 &1", "GraphicsSettings:"), "  m_CustomRenderPipeline:"); }
        catch (Exception e) when (ReadError(e)) { /* Um nível com atribuição própria independe de Graphics. */ }

        var cache = new Dictionary<string, string>(StringComparer.Ordinal);
        var ldr = new HashSet<string>(StringComparer.Ordinal);
        int withLdr = 0;
        // Inclusive quando a leitura falha, consulte a pasta uma única vez por lote.
        var assets = new Lazy<Dictionary<string, string?>>(() => IndexSettings(root));
        string Resolve(string? value, bool global = false)
        {
            string source = global ? "GraphicsSettings" : "Qualidade";
            var match = Reference.Match(value ?? "");
            if (!match.Success) return $"Pipeline não resolvido. Confira {(global ? Graphics : Quality)}.";
            string id = match.Groups[1].Value, guid = match.Groups[2].Value.ToLowerInvariant();
            if (id == "0" && guid == "") return global ? "Built-in · sem atribuição em Qualidade e GraphicsSettings." : Resolve(fallback, true);
            if (id == "0" || guid == "" || guid.All(c => c == '0')) return $"{source} · referência inválida, pipeline não resolvido.";
            if (!cache.TryGetValue(value!, out var result))
            {
                try
                {
                    if (!assets.Value.TryGetValue(guid, out var path))
                        result = $"não resolvido · GUID {guid} ausente em Assets e Assets/Settings. Confira o .meta.";
                    else if (path == null) result = $"não resolvido · GUID {guid} duplicado.";
                    else
                    {
                        result = Describe(path, id, out bool ldr32);
                        if (ldr32) ldr.Add(value!);
                    }
                }
                catch (Exception e) when (ReadError(e)) { result = $"não resolvido · confira o acesso, o limite de leitura e o fileID {id} do GUID {guid}."; }
                cache[value!] = result;
            }
            if (ldr.Contains(value!)) withLdr++;
            return $"{source} → {result}";
        }
        string Name(int i) => i >= 0 && i < levels.Count ? levels[i] : "indefinido";
        int Valid(int i) => i >= 0 && i < levels.Count ? i : -1;
        (string Name, int Level)[] targets =
        [
            ("Windows", Valid(windows)), ("WebGL", Valid(web)), ("Android", Valid(android)), ("Editor", Valid(current))
        ];
        string status = $"Windows (Standalone) · {Name(windows)}   |   WebGL · {Name(web)}   |   Android · {Name(android)}   |   Editor · {Name(current)}";
        var reports = refs.Select((r, i) => $"Nível {levels[i]} · {Resolve(r)}").ToList();
        int selected = windows;
        if (windows < 0 || windows >= levels.Count)
        {
            selected = levels.Count;
            levels.Add("Escolher nível");
            reports.Add("Pipeline não resolvido. Selecione um nível para analisar a origem.");
        }
        return new(levels.ToArray(), reports.Select(r => r + Environment.NewLine + "   " + status).ToArray(), selected)
        {
            Targets = targets,
            CommonLdr32 = withLdr == refs.Count
        };
    }

    // Consulta somente .asset.meta diretamente nestes dois diretórios. Nunca segue
    // um caminho vindo do YAML e nunca enumera o restante da árvore do projeto.
    static Dictionary<string, string?> IndexSettings(string root)
    {
        var result = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var folder in new[] { Path.Combine(root, "Assets", "Settings"), Path.Combine(root, "Assets") })
        {
            if (!LocalFolder(folder)) continue;
            int total = 0;
            foreach (var meta in Directory.EnumerateFileSystemEntries(folder))
            {
                if (++total > 512) throw new InvalidDataException();
                if (!meta.EndsWith(".asset.meta", StringComparison.OrdinalIgnoreCase)) continue;
                var guid = Field(Read(meta, 16 * 1024), "guid:");
                if (guid == null || guid.Length != 32) continue;
                if (!result.TryAdd(guid, meta[..^5])) result[guid] = null;
            }
        }
        return result;
    }

    static string Describe(string path, string id, out bool ldr32)
    {
        ldr32 = false;
        var lines = Document(path, "--- !u!114 &" + id, "MonoBehaviour:");
        var reference = Reference.Match(Field(lines, "  m_Script:") ?? "");
        string script = reference.Groups[1].Value == "11500000" ? reference.Groups[2].Value.ToLowerInvariant() : "";
        var name = Path.GetFileName(path);
        var version = Index(Field(lines, "  k_AssetVersion:"));
        string suffix = version < 0 ? "" : $" · revisão {version}";
        if (script == Hdrp) return $"HDRP · {name}{suffix}";
        if (script != Urp) return $"não resolvido · {name} usa um script ausente ou desconhecido.";
        float scale = UnityBlock.Scalar(Field(lines, "  m_RenderScale:") ?? "", -1);
        int shadow = Index(Field(lines, "  m_MainLightShadowmapResolution:"));
        if (scale > 0) suffix += $" · escala {scale:0.###}";
        if (shadow > 0) suffix += $" · sombra {shadow} px";
        int cascades = Index(Field(lines, "  m_ShadowCascadeCount:"));
        if (cascades is >= 1 and <= 4) suffix += cascades == 1 ? " · 1 cascata" : $" · {cascades} cascatas";
        var options = new List<string>();
        ldr32 = Field(lines, "  m_ColorGradingMode:") == "0" && Field(lines, "  m_ColorGradingLutSize:") == "32";
        if (ldr32) options.Add("gradação LDR 32");
        void Flag(string key, string label)
        {
            string? value = Field(lines, "  " + key + ":");
            if (value is "0" or "1") options.Add(label + (value == "1" ? " sim" : " não"));
        }
        Flag("m_RequireDepthTexture", "textura de profundidade");
        Flag("m_RequireOpaqueTexture", "textura de opacos");
        Flag("m_AdditionalLightShadowsSupported", "sombras adicionais");
        Flag("m_SoftShadowsSupported", "sombras suaves");
        if (options.Count != 0) suffix += Environment.NewLine + "   URP · " + string.Join(" · ", options);
        return $"URP · {name}{suffix}";
    }
}
