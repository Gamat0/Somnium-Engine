// SPDX-License-Identifier: MIT
using System.Text;
using System.Text.RegularExpressions;
using System.Numerics;
using System.Security.Cryptography;

namespace Somnium.Windows;

// Leitor de campos serializados em texto. Aceita apenas o subconjunto usado pelo
// conversor, sem avaliar tags, aliases, scripts ou referências a caminhos.
internal sealed class UnityBlock(string kind, long id, bool stripped = false)
{
    internal string Kind { get; } = kind;
    internal long FileId { get; } = id;
    internal bool Stripped { get; } = stripped;
    internal readonly Dictionary<string, string> Fields = new(StringComparer.Ordinal);
    // Linhas longas ou quebradas só podem ser lidas como texto de um campo C# declarado.
    internal const int MaxScriptText = 65536;
    internal const int MaxEncodedText = MaxScriptText * 10 + 2;
    internal Dictionary<string, string>? ScriptText;
    internal bool HasScriptField(string key) => Fields.ContainsKey(key) || ScriptText?.ContainsKey(key) == true;
    internal Dictionary<string, List<UnityBlock>>? Persistent { get; set; }
    internal List<UnityEventPatch>? EventChanges { get; set; }
    internal HashSet<(long Id, string Guid)>? RemovedComponents { get; set; }
    internal readonly HashSet<string> Keywords = new(StringComparer.Ordinal);
    internal readonly List<long> ProfileComponents = [];
    internal List<long>? CameraEntries { get; private set; }
    internal void ReadCameraReferences(string text)
    {
        var items = CameraEntries ??= [];
        var rest = text.AsSpan().Trim().TrimStart('[').TrimEnd(']').Trim();
        while (rest.Length != 0)
        {
            int end = rest.IndexOf('}');
            if (end < 0 || rest[0] != '{') { items.Add(0); return; }
            string value = rest[..(end + 1)].ToString();
            // Nunca vincule o fileID de um documento externo a um componente local.
            items.Add(Part(value, "guid") == "" ? Reference(value) : 0);
            rest = rest[(end + 1)..].TrimStart();
            if (rest.Length == 0) break;
            if (rest[0] != ',') { items.Add(0); return; }
            rest = rest[1..].TrimStart();
        }
    }
    internal readonly List<(long Target, string Key, string Value)> Changes = [];
    public string this[string key] => Fields.GetValueOrDefault(key, "");
    static string Quoted(string raw, bool script = false)
    {
        var output = new StringBuilder(raw.Length);
        for (int i = 0; i < raw.Length; i++)
        {
            char ch = raw[i]; output.Append(ch);
            if (ch != '\\' || i + 1 >= raw.Length) continue;
            char escape = raw[++i];
            if (script && escape is '0' or 'a' or 'v' or 'e' or ' ' or 'N' or '_' or 'L' or 'P')
            {
                output.Append(escape switch
                {
                    '0' => "u0000", 'a' => "u0007", 'v' => "u000b", 'e' => "u001b", ' ' => "u0020",
                    'N' => "u0085", '_' => "u00a0", 'L' => "u2028", _ => "u2029"
                });
                continue;
            }
            int limit = escape == 'x' ? 2 : escape == 'U' ? 8 : 0;
            if (limit > 0 && i + limit < raw.Length && int.TryParse(raw.AsSpan(i + 1, limit), NumberStyles.HexNumber,
               CultureInfo.InvariantCulture, out int code) && Rune.IsValid(code))
            {
                // Aspas, barras e controles em hexadecimal também precisam de escape no JSON.
                if (script && code <= char.MaxValue) output.Append('u').Append(code.ToString("x4", CultureInfo.InvariantCulture));
                else { output.Length--; output.Append(char.ConvertFromUtf32(code)); }
                i += limit;
            }
            else output.Append(escape);
        }
        return output.ToString();
    }
    internal string? ScriptString(string key)
    {
        var raw = ScriptText?.GetValueOrDefault(key) ?? this[key];
        if (raw.Length > MaxEncodedText) return null;
        if (raw.StartsWith('"'))
        {
            try { return JsonSerializer.Deserialize<string>(Quoted(raw, script: true)); }
            catch (JsonException) { return null; }
        }
        if (raw.StartsWith('\''))
        {
            if (raw.Length < 2 || !raw.EndsWith('\'')) return null;
            string interior = raw[1..^1];
            if (interior.Replace("''", "").Contains('\'')) return null;
            return interior.Replace("''", "'");
        }
        // Blocos válidos já chegam entre aspas. Um indicador cru sinaliza leitura inválida.
        return raw.StartsWith('|') || raw.StartsWith('>') ? null : raw;
    }
    public string Name(string key, string fallback = "")
    {
        var raw = this[key];
        if (raw.StartsWith('"') && raw.EndsWith('"') && raw.Length >= 2)
        {
            try { return JsonSerializer.Deserialize<string>(Quoted(raw)) ?? fallback; } catch (JsonException) { }
        }
        if (raw.StartsWith('\'') && raw.EndsWith('\'') && raw.Length >= 2) return raw[1..^1].Replace("''", "'");
        return raw == "" ? fallback : raw;
    }
    internal static float Scalar(string text, float fallback = 0)
    {
        if (text.StartsWith("0x", StringComparison.Ordinal) && text.Length >= 10 &&
          uint.TryParse(text.AsSpan(2, 8), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var bits))
        {
            float f = BitConverter.UInt32BitsToSingle(bits);
            return float.IsFinite(f) ? f : fallback;
        }
        return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var val) && float.IsFinite(val) ? val : fallback;
    }
    internal float Num(string key, float fallback = 0) => Scalar(this[key], fallback);
    internal static string Part(string table, string name)
    {
        if (table.Length == 0) return "";
        var values = table.AsSpan().Trim().TrimStart('{').TrimEnd('}');
        foreach (var field in values.Split(','))
        {
            var pair = values[field];
            int pos = pair.IndexOf(':');
            if (pos >= 0 && pair[..pos].Trim().SequenceEqual(name)) return pair[(pos + 1)..].Trim().ToString();
        }
        return "";
    }
    internal static long Reference(string text) => long.TryParse(Part(text, "fileID"), NumberStyles.Integer, CultureInfo.InvariantCulture, out long id) ? id : 0;
    internal string GuidOf(string key) => Part(this[key], "guid").ToLowerInvariant();
    internal long Ref(string key) => Reference(this[key]);
    internal float Read(string key, string component, float fallback = 0) =>
        Fields.TryGetValue(key + "." + component, out var val) ? Scalar(val, fallback) : Scalar(Part(this[key], component), fallback);
    internal Vector3 Vector(string key, float n = 0) => new(Read(key, "x", n), Read(key, "y", n), Read(key, "z", n));
    internal string ColorOf(string key, string fallback = "#ffffff")
    {
        if (this[key].Length == 0) return fallback;
        int Byte(string channel) => (int)Math.Round(255 * Math.Clamp(Read(key, channel), 0, 1));
        return $"#{Byte("r"):x2}{Byte("g"):x2}{Byte("b"):x2}";
    }
    internal UnityBlock WithChanges(IEnumerable<(long Target, string Key, string Value)> changes)
    {
        var copy = new UnityBlock(Kind, FileId, Stripped)
        {
            CameraEntries = CameraEntries, Persistent = Persistent,
            EventChanges = EventChanges, RemovedComponents = RemovedComponents
        };
        foreach (var (key, val) in Fields) copy.Fields[key] = val;
        if (ScriptText != null) copy.ScriptText = new(ScriptText, StringComparer.Ordinal);
        foreach (var (_, key, value) in changes)
        {
            if (value.Length > 8192)
            {
                if (Kind == "MonoBehaviour") (copy.ScriptText ??= new(StringComparer.Ordinal))[key] = value;
                continue;
            }
            copy.ScriptText?.Remove(key);
            copy.Fields[key == "m_Materials.Array.data[0]" ? "m_Materials" : key] = value;
        }
        return copy;
    }
}

internal sealed record UnityDocument(string Title, string Extension, string Guid, UnityBlock[] Blocks,
    AssetPayload? Resource = null, float PixelsPerUnit = 100, bool Multiple = false)
{
    internal string? PackagePath { get; init; }
    internal string? GraphText { get; init; }
    internal bool FlipGreen { get; init; }
    internal bool HeightAsNormal { get; init; }
    internal bool LinearTexture { get; init; }
    internal string[] ImportNotes { get; init; } = [];
    internal UnityRenderSettings? RenderSettings { get; init; }
    internal UnitySceneGravity? GravitySource { get; init; }
    // O leitor descarta comentários e campos sem conversão. Guarde só o resumo
    // do original, antes de perder esses dados ou de converter uma malha em GLB.
    string? SourceHash { get; init; }
    static readonly Regex Head = new(@"^--- !u!\d+ &(-?\d+)( stripped)?\s*$", RegexOptions.NonBacktracking | RegexOptions.CultureInvariant);
    static readonly Regex MetaId = new(@"^guid:\s*([a-fA-F0-9]{32})\s*$", RegexOptions.NonBacktracking | RegexOptions.Multiline);
    static readonly UTF8Encoding Encoding = new(false, true);
    static readonly Regex Units = new(@"^ *spritePixelsToUnits: *(\S+)", RegexOptions.NonBacktracking | RegexOptions.Multiline);
    static readonly Regex Sliced = new(@"^ *spriteMode: *2\s*$", RegexOptions.NonBacktracking | RegexOptions.Multiline);
    static readonly Regex Green = new(@"^ *flipGreenChannel: *1\s*$", RegexOptions.NonBacktracking | RegexOptions.Multiline);
    static readonly Regex Linear = new(@"^ *sRGBTexture: *0\s*$", RegexOptions.NonBacktracking | RegexOptions.Multiline);
    static readonly Regex Height = new(@"^ *convertToNormalMap: *1\s*$", RegexOptions.NonBacktracking | RegexOptions.Multiline);
    internal static bool Media(string path) => Path.GetExtension(path).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".webp" or ".glb" or ".fbx" or ".obj" or ".cs";
    internal static bool PhysicsExtension(string ext) =>
        ext is ".physicmaterial" or ".physicsmaterial" or ".physicsmaterial2d";
    internal static bool PhysicsBlock(UnityBlock b) =>
        b.Kind is "PhysicMaterial" or "PhysicsMaterial" or "PhysicsMaterial2D";

    // O texto já está em UTF-16LE no Windows. Evita duplicar em memória os
    // recursos em base64 e mantém os fileIDs de 64 bits exatamente como vieram.
    static string TextHash(string value) =>
        Convert.ToHexStringLower(SHA256.HashData(System.Runtime.InteropServices.MemoryMarshal.AsBytes(value.AsSpan())));

    internal static (string Current, string Legacy) BatchFingerprints(UnityDocument[] documents)
    {
        if (documents.Length == 0) return ("", "");
        var parts = new string[documents.Length];
        string[]? legacy = null;
        for (int i = 0; i < documents.Length; i++)
        {
            var doc = documents[i];
            if (doc.SourceHash == null && doc.GraphText == null && doc.Resource == null) return ("", "");
            // A origem afeta o aproveitamento de mídias sem vínculo. Não use o
            // caminho do pacote nem a pasta local como parte da identidade.
            var data = new
            {
                doc.Title, doc.Extension, doc.Guid, doc.SourceHash,
                doc.PixelsPerUnit, doc.Multiple, doc.FlipGreen, doc.HeightAsNormal, doc.LinearTexture,
                Graph = doc.GraphText == null ? null : TextHash(doc.GraphText),
                Media = doc.Resource is not AssetPayload asset ? null : new
                {
                    asset.Name, asset.Kind, Content = TextHash(asset.Content),
                    Standalone = doc.PackagePath != null && asset.Kind != "script"
                }
            };
            static string Digest<T>(T value) => Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value)));
            parts[i] = Digest(data);
            // Com .meta válido, renomear a cena ou o prefab não altera sua identidade.
            // Preserve também a chave dos projetos que incluíam o nome de origem.
            if (doc.Extension is (".unity" or ".prefab") && doc.Guid.Length == 32 && doc.Guid.Any(c => c != '0'))
            {
                legacy ??= (string[])parts.Clone();
                legacy[i] = parts[i];
                parts[i] = Digest(data with { Title = "" });
            }
            else if (legacy != null) legacy[i] = parts[i];
        }
        // Resumos de largura fixa preservam a multiplicidade, mesmo sem GUIDs.
        static string Combine(string[] keys)
        {
            Array.Sort(keys, StringComparer.Ordinal);
            return Convert.ToHexStringLower(SHA256.HashData(Encoding.GetBytes("Somnium.UnityBatch.v1:" + string.Concat(keys))));
        }
        var current = Combine(parts);
        return (current, legacy == null ? current : Combine(legacy));
    }

    internal static UnityDocument[] Open(string[] files)
    {
        if (files.Length is < 1 or > 128) throw new InvalidDataException("Selecione de 1 a 128 arquivos ou pacotes.");
        var result = new List<UnityDocument>();
        var gravity = new Dictionary<string, UnitySceneGravity>(StringComparer.OrdinalIgnoreCase);
        var guids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var notes = new List<string>();
        long bytes = 0, compressed = 0, payloadSize = 0;
        void Add(UnityDocument doc)
        {
            if (doc.Extension == ".asset" && !doc.Blocks.Any(b => b.GuidOf("m_Script") == VolumeProfileId || PhysicsBlock(b)))
            {
                notes.Add(doc.Title + ".asset não é um perfil de volume compatível.");
                return;
            }
            if (result.Count >= 128) throw new InvalidDataException("O lote excede 128 documentos e recursos compatíveis.");
            if ((payloadSize += doc.Resource?.Content.Length ?? 0) > 96L * 1024 * 1024)
                throw new InvalidDataException("Os recursos convertidos excedem 96 MiB.");
            result.Add(doc);
        }
        UnityDocument Resource(string name, string ext, string guid, string hints, AssetPayload payload, byte[]? source)
        {
            float units = Math.Clamp(UnityBlock.Scalar(Units.Match(hints).Groups[1].Value, 100), .01f, 100000);
            return new(name, ext, guid, [], payload, units, Sliced.IsMatch(hints))
            {
                SourceHash = source == null || ext == ".cs" ? null : Convert.ToHexStringLower(SHA256.HashData(source)),
                FlipGreen = Green.IsMatch(hints), HeightAsNormal = Height.IsMatch(hints), LinearTexture = Linear.IsMatch(hints)
            };
        }
        void FromPackage(UnityPackage.Asset asset)
        {
            string name = Path.GetFileName(asset.Pathname);
            string title = Path.GetFileNameWithoutExtension(name), ext = Path.GetExtension(name).ToLowerInvariant();
            UnityDocument doc;
            if (Media(name) || ext == ".wav")
            {
                var payload = AssetPayload.ReadBytes(name, asset.Contents);
                doc = Resource(title, ext, asset.Guid, asset.Hints, payload, asset.Contents);
            }
            else if (ext is ".unity" or ".prefab" or ".mat" or ".asset" or ".shadergraph" or ".shadersubgraph" || PhysicsExtension(ext))
            {
                if (ext == ".asset" && asset.Contents.AsSpan().IndexOf("d7fd9488000d3734a9e00ee676215985"u8) < 0 &&
                    asset.Contents.AsSpan().IndexOf("PhysicMaterial:"u8) < 0 && asset.Contents.AsSpan().IndexOf("PhysicsMaterial"u8) < 0)
                {
                    notes.Add("Recurso .asset sem perfil de volume omitido. " + asset.Pathname);
                    return;
                }
                if (asset.Contents.Contains((byte)0))
                {
                    notes.Add("Documento binário omitido. Exporte em texto. " + asset.Pathname);
                    return;
                }
                doc = Parse(title, ext, asset.Guid, Encoding.GetString(asset.Contents).TrimStart('\uFEFF'));
            }
            else
            {
                notes.Add("Formato sem suporte omitido. " + asset.Pathname);
                return;
            }
            Add(doc with { PackagePath = asset.Pathname });
        }
        byte[] ReadData(string path, int limit)
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (stream.Length > limit || (bytes += stream.Length) > 64L * 1024 * 1024)
                throw new InvalidDataException("O limite é 32 MiB por arquivo e 64 MiB no total.");
            var data = new byte[(int)stream.Length];
            stream.ReadExactly(data);
            return data;
        }
        string Read(string path, int limit)
        {
            var data = ReadData(path, limit);
            if (data.Contains((byte)0)) throw new InvalidDataException("Arquivo binário. Exporte a cena ou o prefab em texto.");
            return Encoding.GetString(data).TrimStart('\uFEFF');
        }
        foreach (string path in files)
        {
            if (UnityRenderSettings.IsSettings(path)) continue;
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".unitypackage")
            {
                foreach (var entry in UnityPackage.Read(path, guids, notes, ref bytes, ref compressed))
                    FromPackage(entry);
                continue;
            }
            if (ext is not (".unity" or ".prefab" or ".mat" or ".asset" or ".shadergraph" or ".shadersubgraph") &&
                !PhysicsExtension(ext) && !Media(path)) throw new InvalidDataException("Escolha cenas, prefabs, materiais ou recursos compatíveis.");
            string meta = path + ".meta", guid = "", hints = "";
            if (File.Exists(meta))
            {
                var info = new FileInfo(meta);
                if ((info.Attributes & FileAttributes.ReparsePoint) == 0 && info.Length <= 256 * 1024)
                {
                    hints = Read(meta, 256 * 1024);
                    guid = MetaId.Match(hints).Groups[1].Value.ToLowerInvariant();
                }
            }
            if (guid != "" && !guids.Add(guid)) throw new InvalidDataException("Dois arquivos têm o mesmo GUID. Revise os arquivos .meta.");
            if (Media(path))
            {
                // O leitor de scripts também reconhece os marcadores de codificação do arquivo local.
                byte[]? source = null;
                AssetPayload payload;
                if (ext == ".cs")
                {
                    if ((bytes += new FileInfo(path).Length) > 64L * 1024 * 1024) throw new InvalidDataException("O lote excede 64 MiB.");
                    payload = AssetPayload.ReadFile(path);
                }
                else
                {
                    source = ReadData(path, AssetPayload.FileLimit);
                    payload = AssetPayload.ReadBytes(Path.GetFileName(path), source);
                }
                Add(Resource(Path.GetFileNameWithoutExtension(path), ext, guid, hints, payload, source));
            }
            else
            {
                var doc = Parse(Path.GetFileNameWithoutExtension(path), ext, guid, Read(path, 32 * 1024 * 1024));
                if (ext == ".unity") doc = doc with { GravitySource = UnitySceneGravity.Find(path, gravity) };
                Add(doc);
            }
        }
        if (result.Count == 0 && files.Any(UnityRenderSettings.IsSettings))
            throw new InvalidDataException("Selecione também uma cena, um prefab ou um material para analisar a qualidade da origem.");
        if (result.Count == 0)
            throw new InvalidDataException("O pacote não contém recursos compatíveis. " + notes.FirstOrDefault());
        result[0] = result[0] with { ImportNotes = notes.ToArray(), RenderSettings = UnityRenderSettings.Inspect(files) };
        return result.ToArray();
    }
    internal const string VolumeProfileId = "d7fd9488000d3734a9e00ee676215985";
    internal static UnityDocument Parse(string name, string extension, string guid, string text)
    {
        if (extension is ".shadergraph" or ".shadersubgraph") return new(name, extension, guid, []) { GraphText = text };
        using var lines = new StringReader(text);
        var blocks = new List<UnityBlock>();
        var ids = new HashSet<long>();
        int number = 0; UnityBlock? block = null;
        var eventReader = new UnityEventReader();
        bool removedComponents = false;
        string parent = "", property = "", value = "", texture = "", targetGuid = "", reference = "";
        long target = 0;
        StringBuilder? folded = null;
        UnityBlockScalar? scalar = null;
        void FinishScalar()
        {
            if (scalar == null) return;
            if (block!.Kind == "PrefabInstance") value = scalar.AsQuotedScalar();
            else
            {
                (block.ScriptText ??= new(StringComparer.Ordinal))[parent] = scalar.AsQuotedScalar();
                parent = "";
            }
            scalar = null;
        }
        int blanks = 0;
        void FinishText()
        {
            if (folded != null)
                (block!.ScriptText ??= new(StringComparer.Ordinal))[parent] = folded.ToString();
            folded = null;
            blanks = 0;
        }
        void Flush()
        {
            if (block != null && target != 0 && property != "")
            {
                if (property.Contains(".m_PersistentCalls.", StringComparison.Ordinal))
                    (block.EventChanges ??= []).Add(new(target, targetGuid, property, value, reference));
                else block.Changes.Add((target, property, value.Length == 0 ? reference : value));
            }
            target = 0; property = value = targetGuid = reference = "";
        }
        InvalidDataException Invalid(string reason) => new($"{name}{extension}, linha {number}. {reason}");
        while (lines.ReadLine() is string line)
        {
            if (++number > 600000) throw Invalid("Documento extenso demais.");
            if (line.Length > 4 * 1024 * 1024) throw Invalid("Bloco de dados muito extenso.");
            if (scalar != null)
            {
                bool hasBreak = lines.Peek() != -1 || text.EndsWith('\n') || text.EndsWith('\r');
                if (scalar.Consume(line, hasBreak)) continue;
                FinishScalar();
            }
            if (block?.Kind == "MonoBehaviour" && parent != "")
            {
                // O emissor YAML pode quebrar linhas no meio de uma frase ou usar
                // uma barra final para continuar uma cadeia entre aspas sem espaço.
                if (string.IsNullOrWhiteSpace(line)) { blanks++; continue; }
                string startText = block.ScriptText?.GetValueOrDefault(parent) ?? block[parent];
                if (line.StartsWith("    ", StringComparison.Ordinal) && startText.Length > 0 &&
                    startText[0] is not ('{' or '[' or '>' or '|') && parent != "m_ApplyToSortingLayers")
                {
                    folded ??= new(startText);
                    if (folded.Length <= UnityBlock.MaxEncodedText)
                    {
                        int backslashes = 0;
                        if (startText[0] == '"')
                            for (int i = folded.Length - 1; i >= 0 && folded[i] == '\\'; i--) backslashes++;
                        if (backslashes % 2 == 1) folded.Length--;
                        else if (blanks == 0) folded.Append(' ');
                        for (int i = 0; i < blanks; i++) folded.Append(startText[0] == '"' ? "\\n" : "\n");
                        folded.Append(line.AsSpan().Trim());
                        blanks = 0;
                    }
                    continue;
                }
                FinishText();
            }
            if (line.StartsWith("---", StringComparison.Ordinal))
            {
                Flush();
                Match start = Head.Match(line);
                if (!start.Success || !long.TryParse(start.Groups[1].Value, out long id) || id == 0 || !ids.Add(id))
                    throw Invalid("Identificador de objeto duplicado ou inválido.");
                if (blocks.Count >= 65000) throw Invalid("Há mais de 65 mil blocos.");
                string kind = lines.ReadLine()?.Trim() ?? ""; number++;
                if (kind.Length is < 2 or > 128 || !kind.EndsWith(':')) throw Invalid("Bloco sem tipo de componente.");
                block = new(kind[..^1], id, start.Groups[2].Success); texture = "";
                eventReader.Reset(); removedComponents = false;
                blocks.Add(block); parent = ""; continue;
            }
            if (string.IsNullOrWhiteSpace(line) || line[0] is '%' or '#') continue;
            if (block == null) throw Invalid("Selecione um arquivo de cena ou prefab serializado como texto.");
            if (line.Length > 8192)
            {
                // Uma máscara fora do limite não pode parecer um campo ausente
                // e acabar iluminando todas as camadas.
                if (block.Kind == "MonoBehaviour" && (line.StartsWith("  m_ApplyToSortingLayers:", StringComparison.Ordinal) ||
                    parent == "m_ApplyToSortingLayers" && line.AsSpan().TrimStart().StartsWith("- ")))
                    block.Fields["m_ApplyToSortingLayers"] = "!";
                else if (block.Kind == "MonoBehaviour" && line.StartsWith("  ", StringComparison.Ordinal) &&
                    line[2] is not (' ' or '-') && line.IndexOf(':') is > 2 and <= 98)
                {
                    int colon = line.IndexOf(':');
                    parent = line[2..colon];
                    string raw = line[(colon + 1)..].Trim();
                    if (raw.StartsWith('|') || raw.StartsWith('>')) scalar = new(raw, 2);
                    else (block.ScriptText ??= new(StringComparer.Ordinal))[parent] = raw;
                }
                else if (block.Kind == "PrefabInstance" && property != "" && !property.Contains('.') &&
                    property is not ("m_Name" or "m_IsActive" or "m_Enabled") && line.AsSpan().TrimStart().StartsWith("value:"))
                    value = line.AsSpan().TrimStart()[6..].Trim().ToString();
                continue;
            }
            string trimmed = line.TrimStart(' ');
            int depth = line.Length - trimmed.Length;
            bool item = trimmed.StartsWith("- ", StringComparison.Ordinal);
            if (item) trimmed = trimmed[2..].TrimStart();
            if (!item && depth <= 4) removedComponents = false;
            if (removedComponents && item && trimmed.StartsWith('{'))
            {
                (block.RemovedComponents ??= []).Add((UnityBlock.Reference(trimmed), UnityBlock.Part(trimmed, "guid").ToLowerInvariant()));
                continue;
            }
            if (block.Kind == "MonoBehaviour" && parent == "m_Cameras" && item)
            {
                block.ReadCameraReferences(trimmed);
                continue;
            }
            if (block.Kind == "MonoBehaviour" && parent == "m_ApplyToSortingLayers" && item)
            {
                string previous = block[parent];
                if (previous == "!" || previous.Length > 3328 || trimmed.Length > 11) block.Fields[parent] = "!";
                else if (previous == "") block.Fields[parent] = "[" + trimmed + "]";
                else block.Fields[parent] = previous.EndsWith(']') ? previous[..^1] + "," + trimmed + "]" : "!";
                continue;
            }
            if (extension == ".asset" && parent == "components" && item)
            {
                block.ProfileComponents.Add(UnityBlock.Reference(trimmed));
                continue;
            }
            if (block.Kind == "Material" && item && parent == "m_ValidKeywords")
            {
                block.Keywords.Add(trimmed);
                continue;
            }
            if (parent == "m_Materials" && item && trimmed.StartsWith('{'))
            {
                if (block["m_Materials"] == "") block.Fields["m_Materials"] = trimmed;
                else block.Fields["extraMaterials"] = "1";
                continue;
            }
            int split = trimmed.IndexOf(':');
            if (split <= 0 || split > 96) continue;
            string key = trimmed[..split], val = trimmed[(split + 1)..].Trim();
            if (block.Kind == "MonoBehaviour" && eventReader.Read(block, parent, depth, item, key, val)) continue;
            if (extension == ".asset" && depth == 4 && key is "m_OverrideState" or "m_Value")
                block.Fields[parent + "." + key] = val;
            if (depth == 2 && !item)
            {
                if (block.Kind == "PrefabInstance") Flush();
                if (block.Kind == "MonoBehaviour" && key == "m_Cameras" && val is not ("" or "[]"))
                    block.ReadCameraReferences(val);
                if (block.Kind == "Material" && key is "m_ValidKeywords" or "m_ShaderKeywords")
                    block.Keywords.UnionWith(val.Trim('[', ']').Split([' ', ','], StringSplitOptions.RemoveEmptyEntries));
                parent = key; block.Fields[key] = val;
                if (block.Kind == "MonoBehaviour")
                {
                    block.ScriptText?.Remove(key);
                    if (val.StartsWith('|') || val.StartsWith('>')) scalar = new(val, depth);
                }
                continue;
            }
            if (block.Kind == "Material")
            {
                if (item && (key.StartsWith('_') || parent == "m_SavedProperties" && !key.StartsWith("m_", StringComparison.Ordinal)))
                {
                    block.Fields[key] = val; texture = val == "" ? key : "";
                }
                else if (texture != "" && key is "m_Texture" or "m_Scale" or "m_Offset") block.Fields[texture + "." + key] = val;
            }
            if (parent == "m_CullingMask" && key == "m_Bits") block.Fields["cullingBits"] = val;
            if (parent is "m_VolumeLayerMask" or "volumeLayerMask" && key == "m_Bits") block.Fields["volumeBits"] = val;
            if (parent == "m_Shadows" && key == "m_Type") block.Fields["shadowType"] = val;
            if (parent == "m_Shadows" && key == "m_Strength") block.Fields["shadowStrength"] = val;
            if (depth == 4 && !item && block.Kind is "HingeJoint" or "HingeJoint2D" &&
                parent is "m_Anchor" or "m_ConnectedAnchor" or "m_Axis" or "m_Motor" or "m_Limits" or "m_AngleLimits" or "m_Spring")
                block.Fields[parent + "." + key] = val;
            if (block.Kind != "PrefabInstance") continue;
            switch (key)
            {
                case "m_TransformParent": block.Fields[key] = val; break;
                case "target" when item:
                    Flush(); target = UnityBlock.Reference(val);
                    targetGuid = UnityBlock.Part(val, "guid").ToLowerInvariant();
                    break;
                case "propertyPath": property = val; break;
                case "value":
                    value = val;
                    if (property != "" && !property.Contains('.') && property is not ("m_Name" or "m_IsActive" or "m_Enabled")
                        && (val.StartsWith('|') || val.StartsWith('>'))) scalar = new(val, depth);
                    break;
                case "objectReference": reference = val; break;
                case "m_RemovedComponents" or "m_RemovedGameObjects" when val != "[]":
                    removedComponents = key == "m_RemovedComponents";
                    block.Fields["removed"] = "1";
                    break;
            }
        }
        FinishScalar();
        FinishText();
        Flush();
        if (blocks.Count == 0) throw Invalid("Não foram encontrados objetos em texto.");
        return new(name, extension, guid, blocks.ToArray()) { SourceHash = TextHash(text) };
    }
}
