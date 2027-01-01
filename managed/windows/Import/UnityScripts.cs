// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    internal sealed partial class UnityConversion
    {
        internal sealed record PortedSource(UnityDocument File, ScriptSource Source, JsonObject? Type);
        internal sealed record PortPlan(List<PortedSource> Files, List<string> Warnings)
        {
            internal JsonObject? NativeMethods { get; set; }
            internal List<PortedSource> Existing { get; } = [];
        }
        internal List<JsonObject> Scripts { get; } = [];
        readonly Dictionary<string, PortedSource> byScriptGuid = [];

        // Só a fonte selecionada pelo autor entra no compilador. A análise
        // sintática e a emissão de diagnóstico não ativam nenhum componente.
        internal static async Task<PortPlan> PrepareScripts(NativeSession session, JsonObject project, UnityDocument[] files,
            bool explicitCopy = false)
        {
            var plan = new PortPlan([], []);
            var scripts = WithButtonSource(files, project).Where(d => d.Resource?.Kind == "script").ToArray();
            if (scripts.Length == 0) return plan;
            JsonObject? saved = null;
            if (project.A("unityImports").Count > 0)
            {
                var fingerprint = BatchKey(project, files);
                saved = project.Objects("unityImports").LastOrDefault(b => b.S("fingerprint") == fingerprint);
                if (saved != null && !explicitCopy && CompleteBatch(project, saved)) return plan;
            }
            var existing = project.Objects("scripts").Select(ScriptSource.Read).ToList();
            var reserved = existing.Select(f => f.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var sourceFiles = new Dictionary<string, UnityDocument>();
            var raw = new JsonArray();
            // Não ligue um componente a código de outro lote apenas porque o nome coincide.
            if (saved != null)
            {
                var prior = saved.A("scripts").Select(v => v!.ToString()).ToHashSet(StringComparer.Ordinal);
                ScriptAnalysis? analysis = null;
                foreach (var file in scripts)
                {
                    string name = file.Resource!.Name;
                    var local = existing.FirstOrDefault(s => prior.Contains(s.Id) && string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));
                    if (local == null || file.Guid == "" || scripts.Count(d => string.Equals(d.Resource!.Name, name, StringComparison.OrdinalIgnoreCase)) != 1)
                        continue;
                    analysis ??= await ScriptAnalysis.Analyze(session, existing.ToArray());
                    plan.NativeMethods = analysis.NativeMethods;
                    if (analysis.Success && analysis.Types.TryGetValue(local.Id, out var type))
                    {
                        plan.Existing.Add(new(file, local, type));
                        plan.Warnings.Add(name + " já pertence a este lote. A cópia usará o script atual do projeto.");
                    }
                }
            }
            await ReuseButtonSource(session, project, scripts, plan);
            foreach (var file in scripts)
            {
                if (plan.Existing.Any(s => s.File == file)) continue;
                var item = file.Resource!;
                if (!reserved.Add(item.Name))
                {
                    plan.Warnings.Add(item.Name + " já existe. A cópia atual foi preservada."); continue;
                }
                if (raw.Count + existing.Count >= 512) { plan.Warnings.Add("Limite de scripts atingido."); continue; }
                string id = Id();
                sourceFiles.Add(id, file); raw.Add(item.Object(id, item.Name));
            }
            if (raw.Count == 0) return plan;
            var converted = await session.PortSourcesAsync(raw);
            var candidates = converted.Objects("scripts").Select(ScriptSource.Read).ToList();
            // Se uma API estiver ausente tente aproveitar os demais arquivos.
            // Recompile o conjunto para detectar uma dependência indireta.
            for (int pass = 0; pass < 6 && candidates.Count > 0; pass++)
            {
                var batch = existing.Concat(candidates).ToArray(); ScriptWorkspace.Validate(batch);
                var analysis = await ScriptAnalysis.Analyze(session, batch);
                if (analysis.Success)
                {
                    plan.NativeMethods = analysis.NativeMethods;
                    foreach (var candidate in candidates)
                    {
                        var file = sourceFiles[candidate.Id];
                        plan.Files.Add(new(file, candidate, analysis.Types.GetValueOrDefault(candidate.Id)));
                    }
                    return plan;
                }
                var errors = analysis.Issues.Where(e => e.Error).ToLookup(e => e.File, StringComparer.OrdinalIgnoreCase);
                int rejected = candidates.RemoveAll(c =>
                {
                    var error = errors[c.Name].FirstOrDefault();
                    if (error == null) return false;
                    plan.Warnings.Add("C# omitido. " + error);
                    return true;
                });
                if (rejected == 0)
                {
                    plan.Warnings.Add("Confira o código do projeto. " + analysis.Issues.First(e => e.Error)); break;
                }
            }
            foreach (var item in candidates) plan.Warnings.Add(item.Name + " omitido por dependências não resolvidas.");
            return plan;
        }

        // A precisão do campo C# não depende dos limites de posição da cena.
        static JsonNode? ScriptNumber(string raw, string kind)
        {
            var culture = CultureInfo.InvariantCulture;
            if (kind == "int")
                return int.TryParse(raw, NumberStyles.Integer, culture, out int integer) ? JsonValue.Create(integer) : null;
            if (raw.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                // O YAML da Unity pode incluir a representação decimal depois dos bits IEEE.
                int end = raw.IndexOf('(');
                if (end >= 0 && !raw.EndsWith(')')) return null;
                var hex = raw.AsSpan(2, (end < 0 ? raw.Length : end) - 2);
                if (hex.Length == 8 && uint.TryParse(hex, NumberStyles.AllowHexSpecifier, culture, out var bits))
                {
                    float f = BitConverter.UInt32BitsToSingle(bits);
                    if (!float.IsFinite(f)) return null;
                    return kind == "float" ? JsonValue.Create(f) : JsonValue.Create((double)f);
                }
                if (kind == "double" && hex.Length == 16 && ulong.TryParse(hex, NumberStyles.AllowHexSpecifier, culture, out var wide))
                {
                    double d = BitConverter.UInt64BitsToDouble(wide);
                    if (double.IsFinite(d)) return JsonValue.Create(d);
                }
                return null;
            }
            // TryParse aceita expoentes abaixo do mínimo como zero. Avise quando a mantissa não era zero.
            bool Underflow()
            {
                int exp = raw.AsSpan().IndexOfAny('e', 'E');
                return raw.AsSpan(0, exp < 0 ? raw.Length : exp).IndexOfAnyInRange('1', '9') >= 0;
            }
            if (kind == "float")
                return float.TryParse(raw, NumberStyles.Float, culture, out var single) && float.IsFinite(single) && (single != 0 || !Underflow())
                    ? JsonValue.Create(single) : null;
            return double.TryParse(raw, NumberStyles.Float, culture, out var real) && double.IsFinite(real) && (real != 0 || !Underflow())
                ? JsonValue.Create(real) : null;
        }

        void AttachScripts(JsonObject obj, List<UnityBlock> fields, IReadOnlyDictionary<long, string> owners,
            Dictionary<long, JsonObject> instances)
        {
            foreach (var block in fields.Where(x => x.Kind == "MonoBehaviour"))
            {
                if (IsUnityButton(block))
                {
                    AttachUnityButton(obj, block, instances, fields.FirstOrDefault(f => f.Kind == "RectTransform"));
                    continue;
                }
                if (!byScriptGuid.TryGetValue(block.GuidOf("m_Script"), out var item) || item.Type == null)
                {
                    Note("Componente de script omitido. Selecione o .cs compatível com seu .meta."); continue;
                }
                if (obj.A("components").Count >= 64) { Note("O objeto atingiu o limite de componentes."); continue; }
                JsonObject values = new();
                foreach (var field in item.Type.Objects("fields").Concat(item.Type.Objects("hiddenFields")))
                {
                    string name = field.S("name"), kind = field.S("kind");
                    string? source = block.HasScriptField(name) ? name :
                        field.A("aliases").Select(v => v!.ToString()).FirstOrDefault(block.HasScriptField);
                    if (source == null) continue;
                    void Omitted(string reason) => Note($"{item.Source.Name} · campo {name} ({kind}) omitido. {reason}");
                    if (kind != "string" && block.ScriptText?.ContainsKey(source) == true)
                    {
                        Omitted("Linha longa ou quebrada em campo que não aceita texto.");
                        continue;
                    }
                    static float Limit(float n) => Math.Clamp(n, -1e6f, 1e6f);
                    float Channel(string k) => Limit(block.Read(source, k));
                    switch (kind)
                    {
                        case "bool": values[name] = block.Num(source) != 0; break;
                        case "int" or "float" or "double":
                            if (ScriptNumber(block[source], kind) is { } number) values[name] = number;
                            else Omitted("Valor inválido ou fora do intervalo do tipo.");
                            break;
                        case "string":
                            string? text = block.ScriptString(source);
                            if (text == null) Omitted("Texto YAML inválido ou em formato não suportado.");
                            else if (text.Length > UnityBlock.MaxScriptText) Omitted("Texto acima de 65.536 unidades UTF-16.");
                            else values[name] = text;
                            break;
                        case "Vector2": values[name] = new JsonArray(Channel("x"), Channel("y")); break;
                        case "Vector3": values[name] = new JsonArray(Channel("x"), Channel("y"), Channel("z")); break;
                        case "Color": values[name] = new JsonArray(Channel("r"), Channel("g"), Channel("b"), Channel("a")); break;
                        case "GameObject":
                            if (block.GuidOf(source) == "" && owners.TryGetValue(block.Ref(source), out var to)) values[name] = to;
                            else if (block.Ref(source) != 0) Note("Referência externa de script omitida. Atribua o objeto no Inspetor.");
                            break;
                    }
                }
                obj["components"] ??= new JsonArray();
                var instance = new JsonObject
                {
                    ["id"] = Id(),
                    ["script"] = item.Source.Id,
                    ["enabled"] = block.Num("m_Enabled", 1) != 0,
                    ["values"] = values
                };
                instances.Add(block.FileId, instance);
                obj.A("components").Add(instance);
            }
        }
    }
}
