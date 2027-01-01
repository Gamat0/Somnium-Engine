// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    // É uma ferramenta da janela, como o modo local/global. Não altera o formato da cena.
    bool proportionalScale;
    static double TransformNumber(JsonNode? node) =>
        node is JsonValue v && v.TryGetValue<double>(out var n) ? n : SceneData.Number(node);

    int MixedAxes(JsonObject[] targets, string key, double[] values)
    {
        int bits = 0;
        foreach (var other in targets)
        {
            var vector = DisplayTransform(other).A(key);
            for (int i = 0; i < values.Length; i++)
                if ((bits & (1 << i)) == 0 && TransformNumber(vector[i]) != values[i]) bits |= 1 << i;
            if (bits == 7) break;
        }
        return bits;
    }

    void TransformRow(Rows ui, JsonObject obj, JsonObject[] targets, string key)
    {
        var values = DisplayTransform(obj).A(key).Select(TransformNumber).ToArray();
        int mixed = targets.Length > 1 ? MixedAxes(targets, key, values) : 0;
        string label = TitleOf(key);
        var r = ui.CaptionRow(label, label + "  ·  Botão direito para copiar, colar ou redefinir", transform: true,
            context: ui.Enabled ? () => TransformFieldMenu(obj, key, -1) : null);
        if (key == "scale")
            ui.Surface.IconButton("link", new(1, r.Y, 17, r.Height),
                proportionalScale ? "Editar eixos de escala separadamente" : "Manter proporções de escala",
                ui.Enabled ? () => { proportionalScale = !proportionalScale; details.Invalidate(); } : null,
                proportionalScale, color: proportionalScale ? Color.White : Chrome.Dim);
        ui.VectorAt(r, label, values, (axis, value) => EditTransform(obj, key, axis, value),
            mixed: mixed, context: axis => TransformFieldMenu(obj, key, axis),
            preview: (axis, value) => PreviewTransform(obj, key, axis, value));
    }

    static string TransformText(double[] values) => string.Join(", ", values.Select(n => n.ToString("R", CultureInfo.InvariantCulture)));

    static bool ParseTransformText(string text, int length, out double[] values)
    {
        values = new double[length];
        if (text.Length > 256) return false;
        string[] parts = length == 1 ? [text] : text.Trim().Trim('(', ')', '[', ']').Split(',');
        if (parts.Length != length) return false;
        for (int i = 0; i < length; i++)
            if (!TryValue(parts[i], out values[i]) || Math.Abs(values[i]) > 1e6) return false;
        return true;
    }

    void TransformFieldMenu(JsonObject obj, string key, int axis)
    {
        if (!CanEdit || obj.Root != project) return;
        bool row = axis < 0;
        string title = TitleOf(key).ToLowerInvariant() + (row ? "" : " " + "XYZ"[axis]);
        void Copy()
        {
            var vector = obj.A(key);
            double[] values = row ? vector.Select(TransformNumber).ToArray() : [TransformNumber(vector[axis])];
            Clipboard.SetText(TransformText(values));
            Log($"Copiado de {obj.S("name")}   ·   {title}   ·   {TransformText(values)}");
        }
        void Paste()
        {
            if (!ParseTransformText(Clipboard.GetText(), row ? 3 : 1, out var values))
            {
                Log(row ? "Use três números separados por vírgula, como 1.5, 0, 2." : "Copie um número entre -1000000 e 1000000.", true);
                return;
            }
            ApplyTransformValues(obj, key, axis, values);
        }
        void Reset()
        {
            double n = key == "scale" ? 1 : 0;
            ApplyTransformValues(obj, key, axis, row ? [n, n, n] : [n], reset: true);
        }
        MenuAt([("Copiar " + title, Copy), ("Colar " + title, Paste), ("Redefinir " + title, Reset)], 2);
    }

    void EditTransform(JsonObject obj, string key, int axis, double value) => ApplyTransformValues(obj, key, axis, [value]);

    void PreviewTransform(JsonObject obj, string key, int axis, double? value)
    {
        needsFrame = true;
        transformSample++;
        var drafts = transformDrafts;
        transformDrafts = null;
        if (value is double n)
            ApplyTransformValues(obj, key, axis, [n], preview: drafts ?? []);
    }

    void ApplyTransformValues(JsonObject obj, string key, int axis, double[] input, bool reset = false,
        Dictionary<JsonObject, JsonObject>? preview = null)
    {
        if (!CanEdit || obj.Root != project) return;
        if (obj.B("locked")) { if (preview == null) Log("Desbloqueie o objeto para editar sua transformação."); return; }
        bool linked = key == "scale" && proportionalScale && axis >= 0 && !reset;
        // Calcule todos os destinos antes de tocar no documento ou no histórico.
        var edits = new List<(JsonObject Target, int Axis, double Value)>();
        foreach (var target in InspectedGroup(obj))
        {
            if (target.B("locked")) continue;
            var vector = target.A(key);
            double before = axis < 0 ? 0 : TransformNumber(vector[axis]);
            if (linked && before == 0 && input[0] != 0)
            {
                if (preview == null) Log($"O eixo de escala de {target.S("name")} está zerado. Desative a corrente ou redefina a escala.", true);
                return;
            }
            for (int i = 0; i < 3; i++)
            {
                if (axis >= 0 && axis != i && !linked) continue;
                double current = TransformNumber(vector[i]);
                double next = axis < 0 ? input[i] : axis == i ? input[0] :
                    before == input[0] ? current : current * (input[0] / before);
                if (!double.IsFinite(next) || Math.Abs(next) > 1e6)
                {
                    if (preview == null) Log("Transformação fora do intervalo de -1000000 a 1000000.", true);
                    return;
                }
                if (next != current || preview != null) edits.Add((target, i, next));
            }
        }
        if (preview != null)
        {
            foreach (var (target, i, next) in edits)
            {
                if (!preview.TryGetValue(target, out var draft)) preview[target] = draft = target.DeepClone().AsObject();
                draft.A(key)[i] = next;
            }
            transformDrafts = preview;
        }
        else if (edits.Count > 0)
            Change(() => { foreach (var (target, i, next) in edits) target.A(key)[i] = next; });
    }
}
