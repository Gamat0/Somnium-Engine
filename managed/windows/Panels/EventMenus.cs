// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    static readonly (string State, string Label)[] EventStates =
        [("Off", "Desligado"), ("EditorAndRuntime", "Editor e execução"), ("RuntimeOnly", "Em execução")];

    static string EventStateName(JsonObject call) =>
        EventStates.FirstOrDefault(item => item.State == call.S("state")).Label ?? "Em execução";

    // Um submenu por instância, com grupos separados para a assinatura do
    // emissor e os métodos que recebem um valor definido pelo autor.
    ContextMenuStrip EventMenu(ScriptEvents.Field field, JsonObject call, ScriptEvents.Method[] methods,
        Action<ScriptEvents.Method?> choose)
    {
        var menu = new ContextMenuStrip
        {
            Font = Face(13), BackColor = Chrome.Head, ForeColor = Chrome.Light,
            ShowImageMargin = false, ShowCheckMargin = true, Renderer = new DarkMenuRenderer(),
            Padding = new Padding(1, 3, 1, 3)
        };
        ToolStripMenuItem ActionItem(string title, ScriptEvents.Method? method)
        {
            var item = new ToolStripMenuItem(title.Replace("&", "&&"))
            {
                Checked = method?.Matches(call) ?? call.S("method") == "",
                Tag = method, ToolTipText = method == null ? "Limpar a função" : method.Group + "." + method.Label
            };
            item.Click += (_, _) => details.Guard(() => choose(method));
            return item;
        }
        menu.Items.Add(ActionItem("Sem função", null));
        menu.Items.Add(new ToolStripSeparator());
        if (methods.Length == 0) menu.Items.Add(new ToolStripMenuItem("Nenhuma função compatível") { Enabled = false });
        foreach (var group in methods.GroupBy(m => m.Component))
        {
            var sub = new ToolStripMenuItem(group.First().Group.Replace("&", "&&"))
                { Checked = group.Any(m => m.Matches(call)) };
            sub.DropDown.BackColor = Chrome.Head;
            sub.DropDown.ForeColor = Chrome.Light;
            sub.DropDown.Font = Face(13);
            sub.DropDown.Renderer = menu.Renderer;
            foreach (bool dynamic in new[] { true, false })
            {
                var items = group.Where(m => m.Dynamic == dynamic).OrderBy(m => m.Label, StringComparer.OrdinalIgnoreCase).ToArray();
                if (items.Length == 0) continue;
                if (sub.DropDownItems.Count > 0) sub.DropDownItems.Add(new ToolStripSeparator());
                string caption = dynamic ? "Dinâmico  ·  " + string.Join(", ", field.Parameters) : "Parâmetros estáticos";
                sub.DropDownItems.Add(new ToolStripMenuItem(caption) { Enabled = false, Font = Face(12, true) });
                foreach (var method in items) sub.DropDownItems.Add(ActionItem(method.Label, method));
            }
            menu.Items.Add(sub);
        }
        return menu;
    }

    void ShowEventMenu(Rectangle r, ScriptEvents.Field field, JsonObject call, ScriptEvents.Method[] methods,
        Action<ScriptEvents.Method?> choose)
    {
        if (!CanEdit) return;
        var menu = EventMenu(field, call, methods, choose);
        if (test != null && verifyEventMenu != null)
        {
            using (menu) verifyEventMenu(menu);
            return;
        }
        menu.Closed += (_, _) => { if (!IsDisposed) BeginInvoke(menu.Dispose); };
        menu.Show(details, r.Left, r.Bottom);
    }
}
