// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    internal sealed partial class UnityConversion
    {
        // Um registro liga o lote de origem aos IDs de destino, nunca a nomes ou caminhos locais.
        // O conteúdo atual de cada item pode ter sido editado após a importação.
        internal bool Reused { get; private set; }
        internal bool MissingItems { get; private set; }
        static string BatchKey(JsonObject project, UnityDocument[] files)
        {
            var (current, legacy) = UnityDocument.BatchFingerprints(files);
            if (current == legacy) return current;
            var imports = project.Objects("unityImports");
            return imports.Any(b => b.S("fingerprint") == current) || !imports.Any(b => b.S("fingerprint") == legacy)
                ? current : legacy;
        }

        static bool CompleteBatch(JsonObject project, JsonObject record)
        {
            bool any = false;
            foreach (var bucket in new[] { "scenes", "prefabs", "materials", "scripts", "assets" })
                foreach (var id in record.A(bucket))
                {
                    if (project.Item(bucket, id?.ToString() ?? "") == null) return false;
                    any = true;
                }
            return any;
        }

        bool FindBatch(string fingerprint)
        {
            if (fingerprint.Length == 0) return false;
            var saved = Draft.Objects("unityImports").LastOrDefault(b => b.S("fingerprint") == fingerprint);
            if (saved == null) return false;
            var groups = new (string Bucket, List<JsonObject> Target)[] {
                ("scenes", Scenes), ("prefabs", Prefabs), ("materials", Materials),
                ("scripts", Scripts), ("assets", Standalone)
            };
            var found = new List<(List<JsonObject> Group, JsonObject Item)>();
            foreach (var (bucket, group) in groups)
            {
                foreach (var key in saved.A(bucket))
                {
                    var item = Draft.Item(bucket, key?.ToString() ?? "");
                    if (item == null)
                    {
                        MissingItems = true;
                        Note("Parte deste lote foi excluída. Uma nova cópia manterá as edições e os itens anteriores.");
                        return false;
                    }
                    found.Add((group, item));
                }
            }
            if (found.Count == 0) return false;
            foreach (var (group, item) in found) group.Add(item);
            Instances = Scenes.Sum(s => s.Objects("entities").Count(o => o.S("prefab") != ""));
            ImportedCalls = Scenes.Concat(Prefabs).SelectMany(doc => doc.Objects("entities"))
                .SelectMany(entity => entity.Objects("components")).Sum(script => ScriptEvents.Calls(script).Count());
            Reused = true;
            Note("Este lote já está no projeto. A prévia mostra os itens atuais, incluindo alterações e novos nomes.");
            Note("Localizar seleciona o item no painel Projeto e mantém a cena, os arquivos e o histórico de edição.");
            return true;
        }

        void RecordBatch(string fingerprint, bool explicitCopy)
        {
            if (fingerprint.Length == 0) return;
            var log = Draft["unityImports"] as JsonArray ?? new JsonArray();
            var previous = log.OfType<JsonObject>().LastOrDefault(b => b.S("fingerprint") == fingerprint);
            // Uma cópia voluntária não passa a ser o destino original do lote.
            if (previous != null && explicitCopy) return;
            var media = assets.Values.Concat(baked.Values).Concat(Standalone.Select(m => m.S("id")))
                .Where(id => id != "").Distinct(StringComparer.Ordinal).ToArray();
            if (media.Length > 128)
            {
                Note("Mais de 128 mídias vinculadas. Este lote não será reconhecido na próxima importação.");
                return;
            }
            static JsonArray Ids(List<JsonObject> group) =>
                new(group.Select(o => (JsonNode?)JsonValue.Create(o.S("id"))).ToArray());
            var saved = new JsonObject {
                ["fingerprint"] = fingerprint,
                ["scenes"] = Ids(Scenes), ["prefabs"] = Ids(Prefabs),
                ["materials"] = Ids(Materials),
                ["scripts"] = new JsonArray(Scripts.Select(s => s.S("id")).Concat(byScriptGuid.Values.Select(v => v.Source.Id))
                    .Distinct(StringComparer.Ordinal).Select(id => (JsonNode?)JsonValue.Create(id)).ToArray()),
                ["assets"] = new JsonArray(media.Select(id => (JsonNode?)JsonValue.Create(id)).ToArray())
            };
            if (previous != null) log.Remove(previous);
            while (log.Count >= 64) log.RemoveAt(0);
            log.Add(saved);
            if (log.Parent == null) Draft["unityImports"] = log;
        }
    }
}
