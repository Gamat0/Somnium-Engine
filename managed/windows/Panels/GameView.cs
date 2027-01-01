// SPDX-License-Identifier: MIT
using System.Text.RegularExpressions;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    readonly DockSurface gamebar = new(), stats = new();
    JsonArray? hudPreview;
    int previewLanguage;
    bool maximizeOnPlay, hideUI;
    double playRate = 1;
    void BuildGameView()
    {
        gamebar.Report = stats.Report = Failure;
        gamebar.AccessibleName = "Opções da câmera de jogo"; stats.AccessibleName = "Estatísticas de quadros";
        gamebar.Render = PaintGameBar; stats.Render = PaintStats;
        space.Controls.Add(gamebar); host.Controls.Add(stats);
        stats.Hide();
    }
    void ResetPlayTools()
    {
        previewLanguage = 0; gameFormat = ProjectFormat; playRate = 1; hudPreview = null; hideUI = false; statsVisible = false;
        stats.Hide(); ResetSamples(); ResetDiagnostics();
    }
    void ToggleStats()
    {
        statsVisible = !statsVisible;
        UpdateStatsBounds(); gamebar.Invalidate(); tools.Invalidate();
        if (statsVisible) { needsFrame = true; stats.Invalidate(); }
    }
    void UpdateStatsBounds()
    {
        if (player || covers) return;
        stats.Visible = statsVisible && !immersive && host.Width >= 248 && host.Height >= 166;
        if (!stats.Visible) return;
        // Em vistas estreitas deixe livre o centro, onde o Jogo apresenta a pausa.
        int available = host.Height - 12;
        if (ViewingGame && host.Width < 650) available = Math.Min(available, host.Height / 2 - 24);
        int height = available >= 228 ? 228 : available >= 196 ? 196 : 148;
        // Reserve o canto superior direito para a bússola da Cena.
        stats.SetBounds(host.Width - 238, ViewingGame ? 6 : host.Height - height - 6, 232, height);
        stats.BringToFront();
    }
    string PreviewLocale
    {
        get
        {
            var list = project["translations"].A("locales");
            return game?.Language ?? (list.Count > 0 ? list[Math.Clamp(previewLanguage, 0, list.Count - 1)]!.ToString() : "pt-BR");
        }
    }
    JsonArray HudPreview()
    {
        if (hudPreview != null) return hudPreview;
        var translation = project["translations"];
        var locale = translation.A("locales").Select(l => l!.ToString()).ToList().IndexOf(PreviewLocale);
        var texts = translation.Objects("rows").ToDictionary(r => r.S("key"), r => r.A("values"));
        string health = scene.Objects("entities").FirstOrDefault(e => e.S("tag") == "player")?["controller"].S("health", "0") ?? "0";
        string Label(string value)
        {
            if (value.StartsWith("@@", StringComparison.Ordinal)) value = value[1..];
            else if (value.StartsWith('@') && texts.TryGetValue(value[1..], out var words))
            {
                string translated = locale < 0 || locale >= words.Count ? "" : words[locale]!.ToString();
                value = translated != "" ? translated : words.FirstOrDefault()?.ToString() ?? value;
            }
            return Regex.Replace(value, @"\{([\w.-]+)\}", m => m.Groups[1].Value == "health" ? health : "0");
        }
        var result = new JsonArray();
        var entities = scene.Objects("entities").ToDictionary(e => e.S("id"));
        foreach (var e in entities.Values)
        {
            if (e["ui"] is not JsonObject item || !e.B("active", true)) continue;
            bool visible = true;
            for (var p = entities.GetValueOrDefault(e.S("parent")); p != null; p = entities.GetValueOrDefault(p.S("parent")))
                if (!p.B("active", true)) { visible = false; break; }
            if (!visible) continue;
            var component = item.DeepClone().AsObject(); component["id"] = e.S("id"); component["text"] = Label(item.S("text"));
            result.Add(component);
        }
        return hudPreview = result;
    }
    void PickLanguage()
    {
        var list = project["translations"].A("locales");
        MenuAt(list.Select((lang, index) => ((PreviewLocale == lang!.ToString() ? "✓   " : "     ") + lang, (Action)(() =>
        {
            if (game != null) game.Language = lang.ToString();
            previewLanguage = index; hudPreview = null; needsFrame = true; gamebar.Invalidate(); view.Focus();
        }))));
    }
    void ToggleMuted()
    {
        muted = !muted; if (game != null) game.Muted = muted; gamebar.Invalidate(); view.Focus();
    }
    void ToggleHud() { hideUI = !hideUI; gamebar.Invalidate(); needsFrame = true; view.Focus(); }
    void PaintGameBar(Sheet s)
    {
        s.Fill(s.Bounds, Chrome.Head); s.Rule(0, s.H - 1, s.W);
        int w = s.W, field = Math.Clamp(w - 171, 96, 170);
        GameFormatButton(s, gamebar, new(3, 2, field, 18));
        int x = field + 7;
        if (w >= 570)
        {
            s.Button(PreviewLocale, new(x, 2, 77, 18), "Idioma", PickLanguage, drop: true); x += 80;
        }
        if (w >= 490)
        {
            s.Button($"{playRate:0.##}×", new(x, 2, 62, 18), "Velocidade da simulação", () =>
                MenuAt(new[] { .1, .25, .5, 1, 1.5, 2 }.Select(v => ($"{v:0.##}×", (Action)(() => { playRate = v; gamebar.Invalidate(); view.Focus(); })))), drop: true);
            x += 66;
        }
        if (w - x >= 270)
        {
            s.Button(game?.Room is { } room ? $"Sala   J{room.Slot+1}   ·   F6" : "Multiplayer", new(x,2,96,18), "Multiplayer  ·  F6", ShowMatchWindow, game?.Room != null);
            x += 100;
        }
        if (w - x >= 256) s.Label(EscReleasesPointer ? "Esc · soltar" : $"{view.Width} × {view.Height}", new(x + 3, 0, w - x - 164, 21), Chrome.Text, 11.6f);
        s.IconButton("expand", new(w - 160, 1, 25, 20), "Maximizar ao jogar", () => { maximizeOnPlay = !maximizeOnPlay; gamebar.Invalidate(); view.Focus(); }, maximizeOnPlay);
        s.IconButton("sound", new(w - 132, 1, 25, 20), muted ? "Ativar áudio do jogo" : "Silenciar jogo", ToggleMuted, muted);
        s.IconButton(hideUI ? "hidden" : "eye", new(w - 105, 1, 25, 20), "Alternar interface", ToggleHud, hideUI);
        s.Button("Stats", new(w - 76, 2, 48, 18), "Estatísticas", ToggleStats, statsVisible);
        s.IconButton("more", new(w - 25, 1, 23, 20), "Opções da partida", () => MenuAt([
            (confineOnPlay ? "✓ Prender mouse ao jogar" : "Prender mouse ao jogar", ToggleGamePointer),
            (FpsMouse ? "✓ Mouse FPS (projeto)" : "Mouse FPS (projeto)", ToggleFpsMouse),
            ("Multiplayer   F6",ShowMatchWindow),("Idioma",PickLanguage),("Profiler",ShowProfiler),("Capturar imagem",CaptureView),
            ("Maximizar vista",()=>{immersive=true;LayoutEditor();view.Focus();})]));
    }
}
