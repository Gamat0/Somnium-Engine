// SPDX-License-Identifier: MIT
using System.Globalization;
namespace Somnium.Windows;

// O YAML da Unity guarda as chamadas como uma sequência dentro do campo do
// evento. Não procure m_Target soltos, pois outros componentes também os usam.
internal sealed class UnityEventReader
{
    bool persistent, calls, arguments;
    UnityBlock? row;
    int count;

    internal void Reset()
    {
        persistent = calls = arguments = false;
        row = null;
    }

    internal bool Read(UnityBlock owner, string parent, int depth, bool item, string key, string value)
    {
        if (depth <= 2) { Reset(); return false; }
        if (depth == 4)
        {
            Reset();
            persistent = parent.Length > 0 && !item && key == "m_PersistentCalls" && value == "";
            return persistent;
        }
        if (!persistent) return false;
        if (depth == 6 && !item)
        {
            calls = key == "m_Calls" && value == "";
            row = null;
            return true;
        }
        if (!calls) return true;
        if (depth == 6 && item)
        {
            row = null; arguments = false;
            if (key != "m_Target") return true;
            var fields = owner.Persistent ??= new(StringComparer.Ordinal);
            if (!fields.TryGetValue(parent, out var list)) fields.Add(parent, list = []);
            if (list.Count >= ScriptEvents.Limit || ++count > 16384)
                throw new InvalidDataException("Limite de chamadas de eventos excedido. Use até 256 por campo e 16.384 por documento.");
            row = new("PersistentCall", 0);
            list.Add(row);
            row.Fields["m_Target"] = value;
            return true;
        }
        if (row == null || item) return true;
        if (depth == 8)
        {
            arguments = key == "m_Arguments" && value == "";
            if (key is "m_MethodName" or "m_Mode" or "m_CallState") row.Fields[key] = value;
        }
        else if (depth == 10 && arguments && key is "m_ObjectArgument" or "m_IntArgument" or "m_FloatArgument" or "m_StringArgument" or "m_BoolArgument")
            row.Fields[key] = value;
        return true;
    }
}

internal sealed partial class Studio
{
    internal sealed partial class UnityConversion
    {
        readonly JsonObject? eventMethods;
        internal int ImportedCalls { get; private set; }

        // Só depois de criar todas as instâncias é possível distinguir dois
        // receptores da mesma classe no mesmo objeto, inclusive em prefabs.
        void LinkEvents(List<EventEndpoint> emitters)
        {
            if (emitters.Count == 0) return;
            var types = byScriptGuid.Values.Where(x => x.Type != null)
                .DistinctBy(v => v.Source.Id).ToDictionary(v => v.Source.Id, v => v.Type!);
            var scope = new JsonObject();
            foreach (var emitter in emitters)
            {
                var origin = emitter.Source;
                var script = emitter.Script!;
                if (!types.TryGetValue(script.S("script"), out var type)) continue;
                if (origin.Persistent != null)
                    foreach (string fieldName in origin.Persistent.Keys) emitter.Rows(fieldName);
                if (emitter.Calls is not { } data) continue;
                var found = new HashSet<string>(StringComparer.Ordinal);
                var declared = type.Objects("events").Select(e => e.S("name")).ToHashSet(StringComparer.Ordinal);
                foreach (var spec in type.Objects("events"))
                {
                    var name = spec.S("name");
                    string? key = IsUnityButton(origin) && name == "aoClicar" && data.ContainsKey("m_OnClick") ? "m_OnClick" :
                        data.ContainsKey(name) ? name : spec.A("aliases").Select(a => a!.ToString())
                        .FirstOrDefault(a => !declared.Contains(a) && data.ContainsKey(a) && !found.Contains(a));
                    if (key == null || !found.Add(key)) continue;
                    var field = new ScriptEvents.Field(name, name, name,
                        spec.A("parameters").Select(v => v!.ToString()).ToArray(), "", "", false);
                    var converted = new JsonArray();
                    foreach (var input in data[key])
                    {
                        var output = ConvertCall(input, field);
                        if (output == null) { Note("Vínculo de evento omitido. Revise o objeto, a função e os argumentos no Inspetor."); continue; }
                        converted.Add(output);
                        ImportedCalls++;
                    }
                    if (converted.Count != 0) ScriptEvents.Store(script, field, converted);
                }
                if (data.Keys.Any(k => !found.Contains(k))) Note("Um evento sem campo compatível foi omitido.");
            }

            JsonObject? ConvertCall(EventRow entry, ScriptEvents.Field field)
            {
                var row = entry.Data;
                if (entry.Target.Resolve(row, "m_Target") is not { } endpoint) return null;
                var receptor = endpoint.Source;
                var target = endpoint.Owner;
                var component = receptor.Kind switch
                {
                    "GameObject" => "$GameObject",
                    "Transform" or "RectTransform" => "$Transform",
                    "Light" => "$Light",
                    "HingeJoint" => "$HingeJoint",
                    "HingeJoint2D" => "$HingeJoint2D",
                    "Camera" => "$Camera",
                    "AudioSource" => "$AudioSource",
                    "MeshRenderer" or "SpriteRenderer" => "$Renderer",
                    "Animator" => "$Animator",
                    "MonoBehaviour" when endpoint.Script != null => endpoint.Script.S("id"),
                    _ => ""
                };
                string state = row["m_CallState"] switch { "0" => "Off", "1" => "EditorAndRuntime", "2" => "RuntimeOnly", _ => "" };
                string mode = row["m_Mode"] switch
                {
                    "0" => field.Parameters.Length > 0 ? "dynamic" : "void", "1" => "void", "2" => "GameObject",
                    "3" => "int", "4" => "float", "5" => "string", "6" => "bool", _ => ""
                };
                string method = row.Name("m_MethodName");
                if (component == "" || mode == "" || state == "" || method.Length is 0 or > 128) return null;
                if (component is "$HingeJoint" or "$HingeJoint2D")
                    scope["mode"] = physics2d.Contains(target.S("id")) ? "2D" : "3D";
                // Use a lista do seletor sem carregar o assembly do projeto.
                var match = ScriptEvents.Methods(target, field, scope, types, eventMethods)
                    .FirstOrDefault(m => m.Name == method && m.Component == component && m.Mode == mode);
                if (match == null) return null;
                var call = ScriptEvents.Empty();
                call["target"] = target.S("id");
                call["state"] = state;
                ScriptEvents.Assign(call, match);
                switch (mode)
                {
                    case "int":
                        if (!int.TryParse(row["m_IntArgument"], NumberStyles.Integer, CultureInfo.InvariantCulture, out var n)) return null;
                        call["argument"] = n; break;
                    case "float":
                        float value = row.Num("m_FloatArgument", float.NaN);
                        if (!float.IsFinite(value)) return null;
                        call["argument"] = value; break;
                    case "string":
                        string text = row.Name("m_StringArgument");
                        if (text.Length > 2048 || !row.Fields.ContainsKey("m_StringArgument")) return null;
                        call["argument"] = text; break;
                    case "bool":
                        if (row["m_BoolArgument"] is not ("1" or "0")) return null;
                        call["argument"] = row["m_BoolArgument"] == "1"; break;
                    case "GameObject":
                        const string k = "m_ObjectArgument";
                        if (row.GuidOf(k) == "" && UnityBlock.Part(row[k], "fileID") == "0") call["argument"] = "";
                        else if (entry.Argument.Resolve(row, k) is { Source.Kind: "GameObject" } linked)
                            call["argument"] = linked.Owner.S("id");
                        else return null;
                        break;
                }
                return call;
            }
        }
    }
}
