// SPDX-License-Identifier: MIT
using static Somnium.Windows.PanelChecks;

namespace Somnium.Windows;

internal static class MixerChecks
{
    // Bloco PCM constante para conferir ganhos. Nunca abre o dispositivo.
    static JsonObject Media()
    {
        const int rate = 8000, frames = 2000, bytes = frames * 4;
        using var memory = new MemoryStream();
        using var writer = new BinaryWriter(memory);
        writer.Write("RIFF"u8);
        writer.Write(36 + bytes);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)2);
        writer.Write(rate);
        writer.Write(rate * 4);
        writer.Write((short)4);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(bytes);
        for (int i = 0; i < frames; i++) { writer.Write((short)16384); writer.Write((short)-16384); }
        return new JsonObject
        {
            ["id"] = "test-clip", ["name"] = "Teste PCM.wav", ["kind"] = "audio",
            ["data"] = "data:audio/wav;base64," + Convert.ToBase64String(memory.ToArray())
        };
    }

    [STAThread]
    public static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        WindowsFormsSynchronizationContext.AutoInstall = false;
        using var session = new NativeSession { Muted = true };
        JsonObject ReadProject(string key) => Read(Path.Combine(args[0], "build/d3d12/Library", key + ".somnium"));
        foreach (var key in new[] { "prism", "doors", "stars", "archipelago", "boreal", "orbit" })
        {
            var project = ReadProject(key);
            int sources = 0;
            foreach (var scene in project.Objects("scenes"))
            {
                using var mix = new MixerModel(project, scene.S("id"), true);
                sources += mix.Sources.Count;
                Check(mix.Sources.Count == scene.Objects("entities").Count(e => e["sound"] != null), "Contagem por cena");
                foreach (var source in mix.Sources.Where(s => s.Playable))
                {
                    Check(mix.Waveform(source)!.Duration > 0, "Envelope do efeito");
                    mix.Play(source);
                    var buffer = new short[1024];
                    Check(mix.SilentStep(buffer) && buffer.All(s => s == 0), "Saída silenciada");
                    mix.ToggleMute(source); mix.ToggleSolo(source);
                    mix.ClearListening();
                    mix.Stop();
                }
                Check(!mix.Changed, "A pré-escuta alterou dados em " + key);
            }
            Console.WriteLine(key + "   fontes na cena ou nas cenas    " + sources);
        }
        var test = ReadProject("space");
        test.A("assets").Add(Media());
        var scene0 = test.A("scenes")[0]!.AsObject();
        string sceneId = scene0.S("id");
        using var model = new MixerModel(test, sceneId, true);
        Check(model.Sources.Count == 0, "Cena vazia");
        var first = model.Add(scene0.A("entities")[0].S("id"));
        var second = model.Add(scene0.A("entities")[1].S("id"));
        Reject(() => model.Add(first.Id));
        Reject(() => model.SetOption(first, "loop", true));
        model.Assign(first, model.Clips.Single(c => c.Imported));
        model.Assign(second, model.Clips.Single(c => c.Imported));
        model.SetOption(first, "loop", true);
        model.SetOption(first, "autoplay", true);
        model.SetVolume(first, 1);
        model.Master = .8;
        var wave = model.Waveform(first);
        Check(wave is { Rate: 8000, Channels: 2, Duration: .25 } && wave.Peaks.All(f => f == .5f), "Leitura de WAV estéreo");
        Check(model.PlayAll() == 2, "Duas vozes simultâneas");
        short[] samples = new short[1024];
        Check(model.SilentStep(samples) && samples.All(n => n == 0), "Bloco mudo com reprodução ativa");
        var meters = model.Meters();
        Check(meters[first.Id].Left == .4 && meters[second.Id].Right == .2, "Ganho por fonte aplicado antes da saída");
        model.SetVolume(first, .5);
        var now = model.Meters()[first.Id];
        Check(now.Left == .2 && now.Time == meters[first.Id].Time, "Fader preserva cursor");
        model.Pause(true);
        Check(!model.SilentStep(samples) && model.Meters()[first.Id].Time == now.Time, "Pausa");
        model.Pause(false);
        model.ToggleSolo(first);
        Check(model.Meters()[second.Id].Right == 0, "Solo");
        model.ToggleMute(first);
        Check(model.Meters()[first.Id].Left == 0, "Mudo");
        model.ClearListening();
        Check(model.Meters()[second.Id].Right > 0, "Sair de Solo");
        model.ToggleSolo(first);
        Check(model.PlayAll() == 1 && model.Meters()[second.Id].Right == 0, "Solo antes da reprodução");
        model.SilentStep(samples);
        model.ClearListening();
        Check(model.Meters()[second.Id].Right > 0 && model.Meters()[first.Id].Time == model.Meters()[second.Id].Time,
            "Retirar Solo mantém a sincronia");
        // O modelo 3D posiciona o Sol no centro. A prova de estéreo escolhe
        // explicitamente as posições em relação ao ouvinte na câmera.
        var centerX = first.Location[0]!.GetValue<double>();
        foreach (double delta in new[] { 0d, 4d, -4d })
        {
            model.SetOption(second, "spatial", false);
            second.Location[0] = centerX + delta;
            model.SetOption(second, "spatial", true);
            var spatial = model.Meters()[second.Id];
            Check(spatial.Left > 0 && spatial.Right > 0 &&
                Math.Sign(spatial.Right - spatial.Left) == Math.Sign(delta), "Panorama espacial em X " + delta);
        }
        model.Seek(first, .99);
        model.SilentStep(samples);
        Check(model.Meters()[first.Id].Time < .02, "Repetição de WAV");
        model.Stop();
        Check(model.Meters().Count == 0 && scene0.A("entities")[0]!["sound"] == null, "Parar e manter o projeto intacto");
        var result = session.ValidateAsync(model.Draft).GetAwaiter().GetResult();
        MixerModel.Apply(result, test, scene0);
        Check(test.N("volume") == .8 && scene0.A("entities")[0]!["sound"].B("loop") &&
            scene0.A("entities")[0]!["sound"].B("autoplay"), "Aplicação de fontes, clipe e volume");
        TestPanel(test, first.Id);
        using var empty = new MixerDialog(ReadProject("flat"), ReadProject("flat").S("start"), null, true);
        Prepare(empty);
        Draw(empty, "mixer-empty");
        Check(empty.Selected == null, "Sem seleção e sem fontes");
        empty.Controls.OfType<Panel>().SelectMany(p => p.Controls.OfType<Button>()).First(b => b.Text == "+ Fonte").PerformClick();
        Check(empty.Selected != null && empty.Model.Changed, "Adicionar fonte a uma cena vazia");
        Console.WriteLine("Mixer • pré-escuta muda, ganho, clipes, controles, estéreo espacial e repetição verificados.");
    }

    static void TestPanel(JsonObject project, string sourceId)
    {
        using var dialog = new MixerDialog(project, project.S("start"), sourceId, true);
        Prepare(dialog);
        Draw(dialog, "mixer");
        var channels = Child<DockSurface>(dialog, "channels");
        var master = Child<DockSurface>(dialog, "master");
        static void Click(DockSurface panel, string prefix)
        {
            var bounds = panel.Targets.First(t => t.Tip.StartsWith(prefix, StringComparison.Ordinal)).Area;
            panel.Exercise(new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2));
        }
        Click(channels, "Silenciar ");
        Click(channels, "Solo de ");
        Check(dialog.Selected!.Muted && dialog.Selected.Solo && !dialog.Model.Changed, "M e S são temporários");
        Click(channels, "Silenciar ");
        Click(channels, "Reproduzir ");
        Check(dialog.Model.Meters().Count == 1, "Tocar fonte no painel");
        Click(master, "Volume geral");
        Check(Math.Abs(dialog.Model.Master - .5) < .01, "Fader geral");
        Child<NumericUpDown>(dialog, "gain").Value = 23;
        Check(dialog.Selected.Volume == .23, "Volume da fonte selecionada");
        dialog.ClientSize = new Size(965, 623);
        Draw(dialog, "mixer-small");
        Child<EditorChoice>(dialog, "clips").SelectedIndex = 1;
        Check(dialog.Selected.Sound.S("asset") == "" && !dialog.Selected.Sound.B("loop"), "Troca de clipe por efeito");
        Check(project.N("volume") == .8, "Apenas a cópia de trabalho foi alterada");
    }
}
