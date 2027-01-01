// SPDX-License-Identifier: MIT
using System.Text.RegularExpressions;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    internal sealed partial class UnityConversion
    {
        // Chave interna fora do espaço de GUIDs da Unity (32 dígitos hexadecimais).
        const string ButtonSourceKey = "somnium:ugui-button";
        const string ButtonGuid = "4e29b1a8efbd4b44bb3f3716e73f07ff";
        static readonly Regex ButtonTypeNames = new(
            @"\b(?:class|struct|enum|interface|namespace|record)\s+(?:(?:class|struct)\s+)?@?(EventoDeClique[0-9]*)\b",
            RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

        internal static bool IsUnityButton(UnityBlock block)
        {
            if (block.Kind != "MonoBehaviour" || block.Stripped) return false;
            if (block.GuidOf("m_Script") == ButtonGuid) return true;
            string type = block.Name("m_EditorClassIdentifier").Trim();
            return type == "UnityEngine.UI.Button" ||
                type.EndsWith("::UnityEngine.UI.Button", StringComparison.Ordinal) ||
                type == "UnityEngine.UI.Button, UnityEngine.UI";
        }

        // O documento virtual só participa da compilação. A identidade do lote
        // continua sendo calculada a partir dos arquivos originais do usuário.
        internal static UnityDocument[] WithButtonSource(UnityDocument[] files, JsonObject project)
        {
            if (files.Any(f => f.Guid == ButtonSourceKey) ||
                !files.Any(f => (f.Extension is ".unity" or ".prefab") && f.Blocks.Any(IsUnityButton)))
                return files;

            var existing = project.Objects("scripts").FirstOrDefault(StandardClickSource);
            string stem;
            if (existing != null) stem = existing.S("name")[..^3];
            else
            {
                // Reserve nomes de arquivos e de classes, inclusive os que
                // chegam junto com a cena, antes de escolher o sufixo.
                var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                void Reserve(string name, string content)
                {
                    names.Add(Path.GetFileNameWithoutExtension(name));
                    if (!content.Contains(ClickClass, StringComparison.Ordinal)) return;
                    foreach (Match match in ButtonTypeNames.Matches(content)) names.Add(match.Groups[1].Value);
                }
                foreach (var local in project.Objects("scripts")) Reserve(local.S("name"), local.S("code"));
                foreach (var doc in files)
                    if (doc.Resource is { Kind: "script" } file) Reserve(file.Name, file.Content);
                stem = ClickClass;
                for (int n = 2; names.Contains(stem); n++) stem = ClickClass + n.ToString(CultureInfo.InvariantCulture);
            }
            var payload = new AssetPayload("script", stem + ".cs", ClickSource(stem));
            return [.. files, new UnityDocument(stem, ".cs", ButtonSourceKey, [], payload)];
        }

        static async Task ReuseButtonSource(NativeSession session, JsonObject project, UnityDocument[] scripts, PortPlan plan)
        {
            var file = scripts.FirstOrDefault(s => s.Guid == ButtonSourceKey);
            if (file == null || plan.Existing.Any(s => s.File.Guid == ButtonSourceKey)) return;
            var local = project.Objects("scripts").FirstOrDefault(s =>
                s.S("name") == file.Resource?.Name && StandardClickSource(s));
            if (local == null) return;
            var analysis = await ScriptAnalysis.Analyze(session, project.Objects("scripts").Select(ScriptSource.Read).ToArray());
            if (!analysis.Success || !analysis.Types.TryGetValue(local.S("id"), out var type)) return;
            plan.NativeMethods = analysis.NativeMethods;
            plan.Existing.Add(new(file, ScriptSource.Read(local), type));
        }

        int buttonIndex;

        void AttachUnityButton(JsonObject obj, UnityBlock block, Dictionary<long, JsonObject> instances,
            UnityBlock? rect = null)
        {
            if (obj["ui"] != null || instances.ContainsKey(block.FileId))
            {
                Note("Botão duplicado no mesmo objeto. Foi mantido o primeiro.");
                return;
            }
            var ui = Component("ui");
            ui["type"] = "button";
            ui["text"] = Short(obj.S("name"), "Botão");
            ui["align"] = "center";
            int index = buttonIndex++ % 40;
            ui["x"] = 12.5 + 25 * (index % 4);
            ui["y"] = 6 + 9.75 * (index / 4);
            if (rect != null)
            {
                // O Canvas da Somnium mede o centro em porcentagens a partir
                // do topo. A Unity mede o deslocamento do pivô a partir da base.
                void Axis(string axis, string size, double resolution, bool flip)
                {
                    double min = rect.Read("m_AnchorMin", axis, .5f);
                    double max = rect.Read("m_AnchorMax", axis, (float)min);
                    double pivot = rect.Read("m_Pivot", axis, .5f);
                    double offset = rect.Read("m_AnchoredPosition", axis);
                    double delta = rect.Read("m_SizeDelta", axis);
                    double extent = (max - min) * 100 + delta * 100 / resolution;
                    if (extent > 0) ui[size] = Math.Clamp(extent, 1, 100);
                    double center = (min + max) * 50 + (offset + (.5 - pivot) * delta) * 100 / resolution;
                    ui[axis] = Math.Clamp(flip ? 100 - center : center, 0, 100);
                }
                Axis("x", "width", Math.Max(1, Draft.N("width", 1280)), false);
                Axis("y", "height", Math.Max(1, Draft.N("height", 720)), true);
            }
            obj["ui"] = ui;
            Note("Botão UGUI convertido. Revise o texto, as cores e a posição no Canvas da Somnium.");
            if (!byScriptGuid.TryGetValue(ButtonSourceKey, out var script) || script.Type == null)
            {
                Note("O botão ficou sem o evento de clique. Confira a compilação e os limites de scripts.");
                return;
            }
            if (obj.A("components").Count >= 64)
            {
                Note("O objeto atingiu o limite de componentes. O botão ficou sem o evento de clique.");
                return;
            }
            bool enabled = block.Num("m_Enabled", 1) != 0 && block.Num("m_Interactable", 1) != 0;
            var instance = new JsonObject
            {
                ["id"] = Id(), ["script"] = script.Source.Id,
                ["enabled"] = enabled, ["values"] = new JsonObject()
            };
            obj["components"] ??= new JsonArray();
            obj.A("components").Add(instance);
            instances.Add(block.FileId, instance);
        }
    }
}
