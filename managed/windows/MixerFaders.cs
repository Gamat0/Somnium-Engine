// SPDX-License-Identifier: MIT
using Source = Somnium.Windows.MixerModel.Source;

namespace Somnium.Windows;

internal sealed partial class MixerDialog
{
    const int RowHeight = 66;
    static readonly Color green = Hex("#77CC9B"), amber = Hex("#E7BA6B"), cyan = Hex("#7DBAE8");

    static string Decibels(double value) => value <= 0 ? "−∞ dB" :
        (20 * Math.Log10(value)).ToString("0.0", CultureInfo.CurrentCulture) + " dB";

    void Fader(Sheet sheet, DockSurface control, Rectangle bounds, Source? source)
    {
        double value = source?.Volume ?? mix.Master;
        int x = bounds.X + 5, y = bounds.Y + bounds.Height / 2, travel = bounds.Width - 10;
        int knob = x + (int)Math.Round(value * travel);
        sheet.Fill(new(x, y - 2, travel, 4), Chrome.Black);
        sheet.Fill(new(x, y - 2, knob - x, 4), Chrome.Active);
        for (int i = 0; i <= 10; i++)
            sheet.Fill(new(x + i * travel / 10, y + 4, 1, i % 5 == 0 ? 4 : 2), Chrome.Dim);
        sheet.Fill(new(knob - 5, y - 8, 10, 16), Chrome.Line, 2);
        sheet.Fill(new(knob - 4, y - 7, 8, 14), sheet.Hot(bounds) ? Color.White : Chrome.Light, 2);
        sheet.Fill(new(knob, y - 5, 1, 10), Chrome.Dim);
        void Slide(int at)
        {
            if (source != null && source != current) SelectSource(source);
            var gain = Math.Round(Math.Clamp((double)(at - x) / Math.Max(1, travel), 0, 1), 4);
            SetGain(source, gain);
        }
        sheet.Area(bounds, source == null ? "Volume geral" : "Volume de " + source.Name,
            () => Slide(control.MouseAt.X), slide: (_, to, _) => Slide(to.X), cursor: Cursors.SizeWE);
    }

    static void Level(Sheet sheet, int x, int y, int width, double peak)
    {
        sheet.Fill(new(x, y, width, 4), Chrome.Split);
        if (peak <= 0) return;
        int pixels = (int)Math.Round(width * Math.Clamp(1 + 20 * Math.Log10(peak) / 60, 0, 1));
        int warning = width * 9 / 10;
        sheet.Fill(new(x, y, Math.Min(warning, pixels), 4), green);
        if (pixels > warning) sheet.Fill(new(x + warning, y, pixels - warning, 4), amber);
        if (peak >= 1) sheet.Fill(new(x + width - 4, y, 4, 4), Chrome.Error);
    }

    void DrawMaster(Sheet s)
    {
        s.Fill(s.Bounds, Chrome.Row);
        s.Icon("audio", 16, 15, 22, Chrome.Light);
        s.Label("Master", new(46, 10, 114, 24), Chrome.Light, 14, true);
        s.Label("Volume do projeto", new(16, 37, 154, 24));
        int x = 180, w = Math.Max(90, s.W - x - 107);
        Fader(s, master, new(x - 5, 7, w + 10, 26), null);
        double left = 0, right = 0;
        foreach (var item in meters.Values)
        {
            left = Math.Max(left, item.Left);
            right = Math.Max(right, item.Right);
        }
        Level(s, x, 42, w, left);
        Level(s, x, 49, w, right);
        s.Label("Pico por fonte    L / R", new(x, 58, w, 21), Chrome.Quiet, 11.5f);
        s.Label(mix.Master.ToString("P0"), new(s.W - 91, 10, 75, 20), Chrome.Light, 13, true, 2);
        s.Label(Decibels(mix.Master), new(s.W - 91, 35, 75, 19), Chrome.Text, 12, false, 2);
    }

    void DrawChannels(Sheet s)
    {
        s.Fill(s.Bounds, Chrome.Body);
        if (visible.Count == 0)
        {
            string label = mix.Sources.Count == 0 ? "A cena ainda não tem fontes de áudio." : "Nenhuma fonte encontrada.";
            string help = mix.Sources.Count == 0 ? "Escolha o objeto na lista acima e clique em + Fonte." : "Altere a busca para ver outras fontes.";
            s.Icon("sound", s.W / 2 - 18, s.H / 2 - 68, 36, Chrome.Quiet);
            s.Label(label, new(10, s.H / 2 - 20, s.W - 20, 25), Chrome.Light, 14, true, 1);
            s.Label(help, new(10, s.H / 2 + 7, s.W - 20, 25), Chrome.Text, 12.5f, false, 1);
            return;
        }
        channels.Clamp(visible.Count * RowHeight, s.H);
        int width = s.W - 11;
        int nameWidth = Math.Clamp(width * 32 / 100, 150, 330);
        int x = nameWidth + 122, bar = width - x - 98;
        for (int i = channels.Offset / RowHeight; i < visible.Count; i++)
        {
            int y = i * RowHeight - channels.Offset;
            if (y >= s.H) break;
            var item = visible[i];
            bool selected = item == current;
            bool playing = meters.TryGetValue(item.Id, out var meter);
            bool audible = mix.Audible(item);
            var row = new Rectangle(0, y, width, RowHeight - 1);
            var fill = selected ? Hex("#364D62") : s.Hot(row) ? Chrome.Head : i % 2 == 0 ? Chrome.Body : Chrome.Row;
            s.Fill(row, fill);
            if (selected) s.Fill(new(0, y, 3, RowHeight - 1), Chrome.Highlight);
            s.Rule(0, y + RowHeight - 1, width);
            s.Icon("sound", 11, y + 11, 16, playing && audible ? green : Chrome.Text);
            s.Label(item.Name, new(34, y + 6, nameWidth - 39, 22), item.Active ? Chrome.Light : Chrome.Quiet, 13, selected);
            s.Label(mix.Clip(item)?.Label ?? "Clipe ausente", new(34, y + 32, nameWidth - 39, 21), Chrome.Text, 11.5f);
            s.Area(row, item.Name + (item.Active ? "" : "   ·   Objeto inativo"), () => SelectSource(item));
            void ToggleButton(string label, int left, bool on, Color highlight, string tip, Action action)
            {
                var hit = new Rectangle(left, y + 18, 26, 26);
                s.Fill(hit, on ? highlight : s.Hot(hit) ? Chrome.Over : Chrome.Button, 2);
                s.Label(label, hit, on ? Chrome.Black : Chrome.Light, 12.5f, true, 1);
                s.Area(hit, tip, () => Guard(action));
            }
            ToggleButton("M", nameWidth, item.Muted, Chrome.Error, "Silenciar " + item.Name, () => mix.ToggleMute(item));
            ToggleButton("S", nameWidth + 31, item.Solo, amber, "Solo de " + item.Name, () => mix.ToggleSolo(item));
            s.IconButton(playing ? "stop" : "play", new(nameWidth + 66, y + 18, 28, 26),
                (playing ? "Parar " : "Reproduzir ") + item.Name,
                item.Playable ? () => Guard(() =>
                {
                    SelectSource(item);
                    if (playing) mix.Stop(item);
                    else Preview(item);
                }) : null, playing, true);
            Fader(s, channels, new(x - 5, y + 8, bar + 10, 24), item);
            Level(s, x, y + 39, bar, meter?.Left ?? 0);
            Level(s, x, y + 46, bar, meter?.Right ?? 0);
            s.Label(item.Volume.ToString("P0"), new(width - 86, y + 8, 75, 22), audible ? Chrome.Light : Chrome.Quiet, 12.5f, true, 2);
            s.Label(audible ? Decibels(item.Volume) : "Silêncio", new(width - 86, y + 31, 75, 21), Chrome.Text, 12, false, 2);
        }
        s.Scrollbar(new(s.W - 10, 0, 10, s.H), visible.Count * RowHeight, channels.Offset,
            at => { channels.Offset = at; channels.Invalidate(); });
    }

    void DrawWaveform(Sheet s)
    {
        s.Fill(s.Bounds, Chrome.Split);
        if (current == null || wave == null)
        {
            s.Label("Sem forma de onda", s.Bounds, Chrome.Quiet, 12.5f, false, 1);
            return;
        }
        bool active = meters.TryGetValue(current.Id, out var meter);
        double time = meter?.Time ?? 0;
        double progress = time / wave.Duration;
        int n = s.W - 12, middle = (s.H - 25) / 2;
        s.Rule(6, middle, n, Chrome.Head);
        for (int x = 0; x < n; x++)
        {
            int i = x * wave.Peaks.Length / n;
            int radius = Math.Min(middle - 3, (int)Math.Round(wave.Peaks[i] * (middle - 3)));
            if (radius > 0) s.Fill(new(x + 6, middle - radius, 1, radius * 2), x < progress * n ? green : cyan);
        }
        if (active)
        {
            s.Col(6 + (int)Math.Round(n * progress), 5, s.H - 34, Color.White);
            void Seek(int x)
            {
                mix.Seek(current, (x - 6d) / n);
                RefreshMeters();
            }
            s.Area(new(5, 0, n + 2, s.H - 25), "Arraste para mudar a posição da pré-escuta.",
                () => Seek(waveform.MouseAt.X), slide: (_, to, _) => Seek(to.X), cursor: Cursors.SizeWE);
        }
        s.Label(mix.Paused && active ? "Pausada" : active ? "Tocando" : "Parada",
            new(8, s.H - 24, 99, 22), active ? green : Chrome.Text, 12);
        s.Label($"{time:0.00} / {wave.Duration:0.00} s", new(109, s.H - 24, s.W - 118, 22),
            Chrome.Text, 12, false, 2);
    }
}
