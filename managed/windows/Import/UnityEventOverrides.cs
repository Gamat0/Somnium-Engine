// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

// O alvo da alteração pertence ao prefab. Já objectReference, quando local,
// aponta para o arquivo que contém a instância (uma cena ou outro prefab).
internal readonly record struct UnityEventPatch(long Target, string Guid, string Path, string Value, string Reference);

internal sealed partial class Studio
{
    internal sealed partial class UnityConversion
    {
        // Um documento pequeno pode ser instanciado milhares de vezes. Contar
        // a expansão antes de alocar as linhas, inclusive listas criadas do zero.
        int expandedEvents;
        void ReserveEvents(int count)
        {
            if ((expandedEvents += count) > 65536)
                throw new InvalidDataException("O lote ultrapassa 65.536 chamadas de eventos ao expandir os prefabs.");
        }

        sealed class EventScope(string guid, List<EventEndpoint> emitters)
        {
            internal string Guid => guid;
            internal List<EventEndpoint> Emitters => emitters;
            internal readonly Dictionary<long, EventEndpoint> Objects = [];

            internal void Register(IEnumerable<UnityBlock> entries, Dictionary<long, string> owners,
                Dictionary<long, JsonObject> instances, List<JsonObject> entities)
            {
                var index = entities.ToDictionary(o => o.S("id"));
                foreach (var block in entries)
                {
                    if (block.Stripped || !owners.TryGetValue(block.FileId, out var id)) continue;
                    var endpoint = new EventEndpoint(this, block, index[id], instances.GetValueOrDefault(block.FileId));
                    Objects.Add(block.FileId, endpoint);
                    if (endpoint.Script != null) Emitters.Add(endpoint);
                }
            }

            internal EventEndpoint? Resolve(UnityBlock row, string key)
            {
                string external = row.GuidOf(key);
                return external == "" || external == guid ? Objects.GetValueOrDefault(row.Ref(key)) : null;
            }
        }

        sealed class EventEndpoint(EventScope scope, UnityBlock source, JsonObject owner, JsonObject? script)
        {
            internal readonly UnityBlock Source = source;
            internal readonly JsonObject Owner = owner;
            internal readonly JsonObject? Script = script;
            internal Dictionary<string, List<EventRow>>? Calls;

            internal List<EventRow> Rows(string name)
            {
                Calls ??= new(StringComparer.Ordinal);
                if (!Calls.TryGetValue(name, out var rows))
                {
                    rows = Source.Persistent?.GetValueOrDefault(name)?.Select(b => new EventRow(b, scope)).ToList() ?? [];
                    Calls.Add(name, rows);
                }
                return rows;
            }
        }

        sealed class EventRow(UnityBlock source, EventScope local)
        {
            UnityBlock? edited;
            internal UnityBlock Data => edited ?? source;
            internal EventScope Target = local, Argument = local;
            internal void Set(string key, string value)
            {
                // Nunca editar o YAML de origem, compartilhado por todas as instâncias.
                (edited ??= source.WithChanges([])).Fields[key] = value;
            }
        }

        void LinkInstance(EventScope parent, EventScope child, UnityBlock instance, IEnumerable<UnityBlock> aliases)
        {
            const string field = "m_CorrespondingSourceObject";
            foreach (var alias in aliases)
            {
                if (alias.GuidOf(field) != child.Guid || !child.Objects.TryGetValue(alias.Ref(field), out var original) ||
                    original.Source.Kind != alias.Kind) continue;
                parent.Objects[alias.FileId] = original;
            }
            if (instance.EventChanges == null) return;
            // A Unity pode escrever Array.size após os campos do novo elemento.
            foreach (var patch in instance.EventChanges.OrderBy(p => !p.Path.EndsWith(".Array.size", StringComparison.Ordinal)))
            {
                if ((patch.Guid != "" && patch.Guid != child.Guid) ||
                    !child.Objects.TryGetValue(patch.Target, out var emitter) || emitter.Script == null ||
                    !ApplyEventPatch(emitter, patch, parent, child))
                    Note("Substituição de evento não reconhecida. Confira a instância do prefab no Inspetor.");
            }
        }

        bool ApplyEventPatch(EventEndpoint emitter, UnityEventPatch patch, EventScope parent, EventScope child)
        {
            const string marker = ".m_PersistentCalls.m_Calls.Array.";
            int split = patch.Path.IndexOf(marker, StringComparison.Ordinal);
            if (split <= 0 || split > 128) return false;
            string key = patch.Path[..split];
            string path = patch.Path[(split + marker.Length)..];
            if (path == "size")
            {
                if (!int.TryParse(patch.Value, NumberStyles.None, CultureInfo.InvariantCulture, out int size)) return false;
                if (size > ScriptEvents.Limit) throw new InvalidDataException("O evento do prefab ultrapassa 256 chamadas.");
                var list = emitter.Rows(key);
                if (size < list.Count) list.RemoveRange(size, list.Count - size);
                else ReserveEvents(size - list.Count);
                while (list.Count < size) list.Add(new(new UnityBlock("PersistentCall", 0), child));
                return true;
            }
            int end = path.IndexOf("].", StringComparison.Ordinal);
            if (!path.StartsWith("data[", StringComparison.Ordinal) || end <= 5 ||
                !int.TryParse(path.AsSpan(5, end - 5), NumberStyles.None, CultureInfo.InvariantCulture, out int index) ||
                index >= ScriptEvents.Limit) return false;
            var rows = emitter.Rows(key);
            if (index >= rows.Count) return false;
            var row = rows[index];
            string property = path[(end + 2)..];
            switch (property)
            {
                case "m_TargetAssemblyTypeName" or "m_Arguments.m_ObjectArgumentAssemblyTypeName":
                    return true;
                case "m_Target" or "m_Arguments.m_ObjectArgument":
                    var scope = UnityBlock.Part(patch.Reference, "guid").Equals(child.Guid, StringComparison.OrdinalIgnoreCase) ? child : parent;
                    if (property == "m_Target") row.Target = scope;
                    else row.Argument = scope;
                    row.Set(property == "m_Target" ? property : "m_ObjectArgument", patch.Reference);
                    return true;
                case "m_MethodName" or "m_Mode" or "m_CallState":
                    row.Set(property, patch.Value);
                    return true;
                case "m_Arguments.m_BoolArgument" or "m_Arguments.m_FloatArgument" or
                     "m_Arguments.m_IntArgument" or "m_Arguments.m_StringArgument":
                    row.Set(property["m_Arguments.".Length..], patch.Value);
                    return true;
                default: return false;
            }
        }
    }
}
