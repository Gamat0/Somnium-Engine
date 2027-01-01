// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

// As definições vêm de editor/template-looks.ts e ficam junto do catálogo da instalação.
internal static class TemplateLooks
{
    public static void Apply(JsonObject project, JsonObject catalog, string key)
    {
        if (key == "original") return;
        var preset = catalog.Objects("looks").SingleOrDefault(item => item.S("key") == key)?["profile"] as JsonObject
            ?? throw new InvalidDataException("Estilo de projeto desconhecido.");
        var scenes = project.Objects("scenes").ToArray();
        var sizes = scenes.ToDictionary(s => s.S("id"), s => (s["volumes"] as JsonArray)?.Count + 1 ?? 1);
        if (scenes.Any(s => sizes[s.S("id")] + s.Objects("additive").Sum(a => sizes.GetValueOrDefault(a.S("scene"))) > 16))
            throw new InvalidDataException("A composição atingiu o limite de 16 volumes.");
        foreach (var scene in scenes) Append(scene, preset);
    }

    internal static void Append(JsonObject scene, JsonObject preset)
    {
        var list = (scene["volumes"] ??= new JsonArray()).AsArray();
        var profile = preset.DeepClone().AsObject();
        profile["priority"] = list.OfType<JsonObject>().Aggregate(preset.N("priority", 100),
            (top, layer) => Math.Max(top, layer.N("priority") + 1));
        list.Add(profile);
    }
}

internal sealed partial class Hub
{
    internal int? LastPreview { get; private set; }
    void PlayPreview()
    {
        if (CanStyle) LastPreview = DesktopLauncher.OpenPreview(chosen!.Key, look, app.Software);
    }

    string look = "original";
    bool CanStyle => page == HubPage.Create && duplicate == null && chosen?.Category == "Exemplos";
    string TileImage(HubTile tile) => CanStyle && look != "original" && tile.Category == "Exemplos"
        ? tile.Key + "-" + look : tile.Cover;
    void SetLook(string key) { look = key; Invalidate(); }
    bool LookShortcut(Keys key)
    {
        if (!CanStyle) return false;
        if (key == Keys.F5) { PlayPreview(); return true; }
        if ((key & Keys.Modifiers) != Keys.Control) return false;
        int index = (int)(key & Keys.KeyCode) - (int)Keys.D1;
        if (index < 0 || index >= app.Catalog.A("looks").Count) return false;
        SetLook(app.Catalog.A("looks")[index]!.S("key"));
        return true;
    }
    void DrawLooks(Graphics g, int x, int w)
    {
        var styles = app.Catalog.Objects("looks").ToArray();
        int width = Math.Min(82, (w - 211) / styles.Length);
        int left = x + w - width * styles.Length;
        if (left - x >= 294) TextAt(g, "Estilo", new(left - 61, 23, 54, 38), 13, Secondary, true, Centered);
        int i = 0;
        foreach (var option in styles)
        {
            string id = option.S("key");
            var r = new Rectangle(left + i++ * width, 23, width - 3, 38);
            bool selected = id == look;
            Round(g, selected ? Selected : (hover == "look-" + id ? Hot : Tile), r, 6);
            TextAt(g, option.S("name"), r, 13, selected ? Frost : Secondary, true, Centered);
            Hit("look-" + id, r, () => SetLook(id));
        }
    }
}
