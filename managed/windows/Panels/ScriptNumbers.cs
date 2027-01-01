// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    // Leitura, digitação e arraste dos escalares C# não passam pelos controles
    // de transformação. Um clique sem edição não regrava o valor serializado.
    void DrawScriptNumber(Rows ui, Rectangle area, ScriptField field, Action<JsonNode?> commit)
    {
        string original = field.Value?.ToString() ?? "";
        void Write(string text)
        {
            try { commit(field.ParseNumber(text)); }
            catch (InvalidDataException ex) { Log(ex.Message, true); }
        }
        var s = ui.Surface;
        string key = "script|" + field.Name + "|" + area.Y;
        bool integer = field.Kind == "int";
        bool sliding = slidingField == key;
        bool valid = field.Warning == "";
        double value = 0, low = 0, high = 0;
        if (valid)
        {
            (low, high) = field.Limits();
            value = field.NumericValue;
            original = field.Format(value);
        }
        string shown = sliding ? field.Format(slidingValue) : original;
        double Bound(double n) => Math.Clamp(integer ? Math.Round(n) : n, low, high);
        void Preview(double next, bool end)
        {
            if (!ui.Enabled) return;
            slidingField = end ? "" : key;
            slidingValue = Bound(next);
            details.Invalidate();
            if (end && slidingValue != value) Write(field.Format(slidingValue));
        }
        if (valid && field.Min != null && field.Max != null && high > low && area.Width >= 96)
        {
            var rail = new Rectangle(area.Left, area.Top, Math.Max(32, area.Width / 3), area.Height);
            int width = rail.Width - 10, y = rail.Top + rail.Height / 2;
            double n = sliding ? slidingValue : value;
            double fraction = double.IsFinite(high - low) ? (n - low) / (high - low)
                : (n / 2 - low / 2) / (high / 2 - low / 2);
            int pos = (int)(Math.Clamp(fraction, 0, 1) * width);
            bool hot = sliding || s.Hot(rail);
            s.Fill(new(rail.Left + 4, y - 1, width + 2, 3), Chrome.Field, 1);
            s.Fill(new(rail.Left + 4, y - 1, pos, 3), hot ? Chrome.Active : Chrome.Dim, 1);
            s.Fill(new(rail.Left + pos, y - 5, 10, 10), hot ? Chrome.Light : Chrome.Quiet, 5);
            double Map(int x)
            {
                double t = Math.Clamp((x - rail.Left - 5.0) / width, 0, 1);
                return (1 - t) * low + t * high;
            }
            if (ui.Enabled) s.Area(rail, field.Label + "  ·  Ajustar", () => Preview(Map(details.MouseAt.X), true),
                slide: (_, b, end) => Preview(Map(b.X), end), cursor: Cursors.SizeWE);
            area = new(rail.Right + 4, area.Y, area.Right - rail.Right - 4, area.Height);
        }
        void Edit()
        {
            EditInline(area, field.Label, original, Write);
            if (!valid || activeField is not { } input) return;
            input.KeyDown += (_, e) =>
            {
                if (e.KeyCode is not (Keys.Up or Keys.Down)) return;
                e.SuppressKeyPress = true;
                if (!TryValue(input.Text, out double current)) return;
                double step = e.Shift ? 10 : integer ? 1 : e.Control ? .01 : .1;
                input.Text = field.Format(Bound(current + (e.KeyCode == Keys.Up ? step : -step)));
                input.SelectAll();
            };
        }
        string tip = field.Label + "  ·  " + field.Kind + "  ·  " + shown;
        ui.Cell(area, shown, tip, Edit, fontSize: shown.Length * 8 > area.Width ? 11.5f : 12.5f);
        if (sliding) s.Box(area, Chrome.Highlight);
        if (ui.Enabled && valid) s.Area(area, tip + "  ·  Clique para editar ou arraste", Edit,
            slide: (a, b, end) => Preview(value + (b.X - a.X) * (integer ? 1 : ModifierKeys.HasFlag(Keys.Shift) ? .1 : .01), end),
            cursor: Cursors.SizeWE);
    }
}
