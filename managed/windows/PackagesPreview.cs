// SPDX-License-Identifier: MIT
using System.Text;

namespace Somnium.Windows;

internal sealed partial class PackagesDialog
{
    void DrawList(Sheet s)
    {
        s.Fill(s.Bounds, Chrome.Body);
        if (visible.Count == 0)
        {
            s.Icon("package", (s.W - 44) / 2, s.H / 2 - 69, 44, Chrome.Quiet);
            s.Label(catalog.Items.Count == 0 ? "Este projeto ainda não contém recursos." : "Nenhum item corresponde à busca.",
                new(10, s.H / 2 - 9, s.W - 20, 24), Chrome.Light, 13, true, 1);
            s.Label("Use Abrir pacote para conferir um arquivo local.", new(10, s.H / 2 + 17, s.W - 20, 24),
                Chrome.Text, 12.5f, false, 1);
            return;
        }
        int right = s.W - 10;
        list.Clamp(visible.Count * Row, list.Height);
        for (int i = list.Offset / Row; i < visible.Count; i++)
        {
            int y = i * Row - list.Offset;
            if (y >= s.H) break;
            var item = visible[i];
            var rect = new Rectangle(0, y, right, Row);
            bool manual = roots.Contains(item.Key), required = !manual && included.Contains(item.Key);
            bool selected = current == item;
            Color other = selected ? Chrome.Light : Chrome.Text;
            var blue = selected ? Color.White : Hex("#9FCFFF");
            s.Fill(rect, selected ? Chrome.Blue : s.Hot(rect) ? Chrome.Selected : i % 2 == 0 ? Chrome.Body : Chrome.Row);
            s.Area(rect, item.Name, () => { current = item; Describe(); list.Invalidate(); }, () => Toggle(item));
            var check = new Rectangle(13, y + 7, 14, 14);
            s.Fill(check, required ? Chrome.Active : Chrome.Field, 2);
            s.Box(check, Chrome.Black);
            if (manual || required) s.Icon(manual ? "check" : "link", 13, y + 7, 14, Color.White);
            s.Area(new(0, y, 38, Row), manual ? "Desmarcar " + item.Name :
                required ? "Manter explicitamente " + item.Name : "Marcar " + item.Name, () => Toggle(item));
            string icon = item.Key.Kind == "assets" ? item.Data.S("kind") switch
            { "audio" => "sound", "model" => "cube", _ => "image" } : item.Key.Icon;
            s.Icon(icon, 42, y + 5, 17, Chrome.Light);
            s.Label(item.Name, new(66, y, right - 304, Row), Chrome.Light, 12.5f, manual);
            s.Label(item.Key.Category, new(right - 222, y, 80, Row), other, 12);
            var entry = Plan?.Entries.GetValueOrDefault(item.Key);
            string state = entry != null ? entry.Status : required ? "Dependência" : manual ? "Selecionado" : "";
            s.Label(state, new(right - 149, y, 137, Row), required || entry?.Reuse == true ? blue : other, 12, false, 2);
        }
        s.Scrollbar(new(right, 0, 10, s.H), visible.Count * Row, list.Offset, at => { list.Offset = at; list.Invalidate(); });
    }

    void Describe()
    {
        title.Text = current?.Name ?? "Nenhum item selecionado";
        detail.Text = current?.Key.Category ?? "";
        if (current == null) { preview.Clear(); return; }
        var item = current;
        var data = item.Data;
        var text = new StringBuilder();
        text.AppendLine("ID de origem").AppendLine(item.Key.Id).AppendLine();
        if (Plan?.Entries.GetValueOrDefault(item.Key) is PackageDestination target)
        {
            detail.Text += "     ·     " + target.Status;
            text.AppendLine("Destino").AppendLine(target.Name).AppendLine(target.Id).AppendLine();
        }
        if (item.Needs.Count > 0)
        {
            text.AppendLine("Dependências");
            foreach (var link in item.Needs.Take(80))
                text.Append("• ").AppendLine(catalog.Items[link].Name);
            if (item.Needs.Count > 80) text.AppendLine("…");
            text.AppendLine();
        }
        foreach (var id in item.Scenes)
            text.Append("Cena    ").AppendLine(catalog.Scenes[id].S("name"));
        if (included.Contains(item.Key) && !roots.Contains(item.Key))
        {
            text.AppendLine("Necessário para");
            foreach (var parent in catalog.Items.Values.Where(i => included.Contains(i.Key) && i.Needs.Contains(item.Key)).Take(24))
                text.Append("• ").AppendLine(parent.Name);
            text.AppendLine();
        }
        switch (item.Key.Kind)
        {
            case "assets":
                string uri = data.S("data");
                int b = uri.IndexOf(';');
                if (b is > 5 and < 56)
                    text.AppendLine(uri[5..b]).AppendLine($"Conteúdo    {Math.Max(0, uri.Length - b - 8) * .75 / 1024:N1} KiB");
                break;
            case "scripts":
                text.AppendLine("Código C#").AppendLine().Append(data.S("code"));
                break;
            case "materials":
                text.AppendLine("Material").AppendLine(data.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
                break;
            case "prefabs":
                text.AppendLine().Append(data.A("entities").Count).AppendLine(" objetos no prefab");
                foreach (var entity in data.Objects("entities").Take(96))
                {
                    text.Append("• ").AppendLine(entity.S("name"));
                    if (entity["script"] is JsonObject lua && text.Length < 180_000)
                        text.AppendLine("    Script Lua").AppendLine(lua.S("code")).AppendLine();
                    if (entity.A("components").Count > 0)
                        text.Append("    C#    ").AppendLine(entity.A("components").Count.ToString());
                }
                if (data.A("entities").Count > 96) text.AppendLine("…");
                break;
        }
        preview.Text = text.ToString().ReplaceLineEndings();
        preview.Select(0, 0);
    }

    void MapScenes()
    {
        if (selection == null || selection.Scenes.Length == 0) return;
        using var dialog = new Form
        {
            Text = "Somnium   /   Destinos das regras de cena",
            ClientSize = new Size(600, 242),
            BackColor = Chrome.Body,
            ForeColor = Chrome.Text,
            Font = Face(12.5f),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            MaximizeBox = false,
            MinimizeBox = false,
            ShowInTaskbar = false
        };
        var plan = new Dictionary<string, string>(sceneMap);
        var source = dialog.Add(new EditorChoice(384), 188, 51);
        var target = dialog.Add(new EditorChoice(384), 188, 91);
        var destinations = project.Objects("scenes").ToArray();
        var count = dialog.Add(Caption("", 544, 28, Chrome.Text, 12.5f), 19, 133);
        dialog.Add(Caption("Escolha uma cena local para cada destino de regra do pacote.", 555, 29, Chrome.Light, 13, true), 19, 9);
        dialog.Add(Caption("Cena na origem", 160, 25, Chrome.Text, 12.5f), 20, 51);
        dialog.Add(Caption("Cena no projeto", 160, 25, Chrome.Text, 12.5f), 20, 91);
        string SceneLabel(JsonObject scene) => scene.S("name") + "    ·    " + scene.S("mode") + "    ·    " + scene.S("id");
        foreach (var id in selection.Scenes) source.Items.Add(SceneLabel(catalog.Scenes[id]));
        target.Items.Add("Escolher cena…");
        foreach (var scene in destinations) target.Items.Add(SceneLabel(scene));
        void Totals() => count.Text = $"Destinos definidos    {selection.Scenes.Count(plan.ContainsKey)} de {selection.Scenes.Length}";
        source.SelectedIndexChanged += (_, _) =>
        {
            string id = selection.Scenes[source.SelectedIndex];
            int index = Array.FindIndex(destinations, sc => sc.S("id") == plan.GetValueOrDefault(id));
            target.SelectedIndex = index + 1;
        };
        target.SelectionChangeCommitted += (_, _) =>
        {
            string id = selection.Scenes[source.SelectedIndex];
            if (target.SelectedIndex <= 0) plan.Remove(id);
            else plan[id] = destinations[target.SelectedIndex - 1].S("id");
            Totals();
        };
        source.SelectedIndex = Math.Max(0, Array.FindIndex(selection.Scenes, id => !plan.ContainsKey(id)));
        Totals();
        dialog.Add(Command("Confirmar", 105, () => dialog.DialogResult = DialogResult.OK, true), 466, 192);
        dialog.CancelButton = dialog.Add(Command("Cancelar", 95, () => dialog.DialogResult = DialogResult.Cancel), 363, 192);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        sceneMap.Clear();
        foreach (var pair in plan) sceneMap[pair.Key] = pair.Value;
        Recompute();
    }
}
