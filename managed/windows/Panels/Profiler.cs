// SPDX-License-Identifier: MIT
using System.Text;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    // Duração de parede no host. Render inclui gravação de comandos, sincronização e apresentação.
    internal readonly record struct Sample(long Index, double Elapsed, double SimMs, double DrawMs, double GpuMs, int Steps,
        int Calls, int Triangles, int Entities, long Heap, int Collections, bool Playing, int Width, int Height,
        int ColorBatches, int ShadowBatches, int Composition, int Lights, int LightCells, int Groups, int HiddenByDetail, int Culled, bool GameView, bool Paused);
    readonly Queue<Sample> samples = new();
    bool recording = true, profilerVisible, statsVisible;
    long nextSample, profileAt = -1, lastSampleTick, profileRefresh, statsRefresh, playInspectRefresh;
    int prevCollections;
    double simulationMs;
    int measuredSteps;
    Sample? liveSample;
    void ResetSamples()
    {
        liveSample = null;
        samples.Clear(); profileAt = -1; nextSample = lastSampleTick = 0; simulationMs = 0; measuredSteps = 0;
        prevCollections = GC.CollectionCount(0);
        if (tab == 3) bottom.Invalidate();
    }
    void CaptureSample(long start, JsonObject current)
    {
        if (player || covers) return;
        long now = Stopwatch.GetTimestamp();
        double elapsed = lastSampleTick == 0 ? 0 : Stopwatch.GetElapsedTime(lastSampleTick, now).TotalMilliseconds;
        lastSampleTick = now;
        int collections = GC.CollectionCount(0);
        if (recording || statsVisible || (tab == 3 && diagnosticPage != DiagnosticPage.History))
        {
            // A leitura ao vivo não avança o histórico quando o usuário congelou uma amostra.
            liveSample = new Sample(recording ? ++nextSample : nextSample, elapsed, simulationMs, Stopwatch.GetElapsedTime(start, now).TotalMilliseconds,
                gpu!.GpuMilliseconds, measuredSteps, gpu.DrawCount, gpu.TriangleCount, current.A("entities").Count, GC.GetTotalMemory(false),
                Math.Max(0, collections - prevCollections), game != null, view.Width, view.Height,
                gpu.ColorBatches, gpu.ShadowBatches, gpu.PostProcessPasses, gpu.LocalLightCount, gpu.LightCells, gpu.Levels.Count, gpu.HiddenByDetail, gpu.Culled, ViewingGame, paused);
            if (recording)
            {
                while (samples.Count >= 480) samples.Dequeue();
                samples.Enqueue(liveSample.Value);
            }
        }
        prevCollections = collections; simulationMs = 0; measuredSteps = 0;
        diagnosticDirty = true;
        long stamp = clock.ElapsedMilliseconds;
        bool singleFrame = paused || game == null;
        if (tab == 3 && (singleFrame || stamp - profileRefresh > 90)) { bottom.Invalidate(); profileRefresh = stamp; }
        if (statsVisible && (singleFrame || stamp - statsRefresh > 225)) { stats.Invalidate(); statsRefresh = stamp; }
        if (game != null && (stamp - playInspectRefresh > 180 || paused))
        {
            playInspectRefresh = stamp;
            if (left.Visible) RebuildTree();
            if (right.Visible && CurrentMaterial == null) details.Invalidate();
        }
    }
    void ShowProfiler()
    {
        OpenDiagnostics(DiagnosticPage.History);
    }
    void ToggleRecord()
    {
        recording = !recording; profileAt = -1; lastSampleTick = 0; bottom.Invalidate(); stats.Invalidate();
    }
    void SaveProfile()
    {
        if (samples.Count == 0) return;
        using var file = new SaveFileDialog { Filter = "Dados de desempenho|*.csv", FileName = SafeName(project.S("name")) + "-desempenho.csv" };
        if (file.ShowDialog(this) != DialogResult.OK) return;
        File.WriteAllText(file.FileName, ProfileCsv(), Encoding.UTF8);
        Log("Histórico de desempenho salvo.");
    }
    string ProfileCsv()
    {
        var data = new StringBuilder("sample,wall_ms,simulation_ms,render_ms,gpu_last_complete_ms,steps,draws,triangles,objects,managed_bytes,gc0,playing,width,height,color_batches,shadow_batches,post_passes,local_lights,light_tile_pairs,lod_groups,hidden_by_lod,frustum_culled\n");
        foreach (var f in samples)
            data.AppendLine(FormattableString.Invariant($"{f.Index},{f.Elapsed:0.000},{f.SimMs:0.000},{f.DrawMs:0.000},{f.GpuMs:0.000},{f.Steps},{f.Calls},{f.Triangles},{f.Entities},{f.Heap},{f.Collections},{(f.Playing ? 1 : 0)},{f.Width},{f.Height},{f.ColorBatches},{f.ShadowBatches},{f.Composition},{f.Lights},{f.LightCells},{f.Groups},{f.HiddenByDetail},{f.Culled}"));
        return data.ToString();
    }
    void PaintProfiler(Sheet s)
    {
        s.Fill(new(0, 24, s.W, 23), Chrome.Row);
        s.IconButton("close", new(s.W - 25, 26, 23, 19), "Fechar Profiler", () => { profilerVisible = false; ShowTab(1); });
        if (diagnosticPage != DiagnosticPage.History) { PaintDiagnostics(s); return; }
        s.Button(recording ? "Gravando" : "Retomar", new(5, 26, 94, 19), "Gravar ou congelar amostras", ToggleRecord, recording, recording ? "pause" : "play");
        s.IconButton("clear", new(103, 26, 23, 19), "Limpar amostras", ResetSamples);
        s.IconButton("save", new(129, 26, 24, 19), "Salvar como CSV", samples.Count > 0 ? SaveProfile : null);
        s.Col(157, 26, 18);
        var items = samples.ToArray(); int n = items.Length;
        int focus = Array.FindIndex(items, f => f.Index == profileAt);
        if (focus < 0) focus = n - 1;
        void Move(int by)
        {
            if (n == 0) return;
            recording = false; profileAt = items[Math.Clamp(focus + by, 0, n - 1)].Index; bottom.Invalidate();
        }
        s.IconButton("left", new(163, 26, 24, 19), "Amostra anterior", () => Move(-1));
        s.IconButton("next", new(188, 26, 24, 19), "Amostra seguinte", () => Move(1));
        int tabs = s.W >= 418 ? 166 : 50;
        if (s.W >= 300) DiagnosticLinks(s, s.W - 30 - tabs, 26, tabs);
        s.Label(n == 0 ? "Sem amostras" : $"Amostra {items[focus].Index}    /    {nextSample}", new(219, 25, s.W - tabs - 254, 21));
        if (n == 0 || s.H <= 50) return;
        var f = items[focus];
        int info = Math.Min(244, s.W * 4 / 10), graph = s.W - info;
        int graphTop = 52, graphHeight = Math.Max(20, s.H - graphTop - 27), graphLeft = 46, baseline = graphTop + graphHeight;
        var bg = new Rectangle(graphLeft, graphTop, graph - graphLeft - 11, graphHeight);
        if (bg.Width < 24) return;
        s.Fill(bg, Chrome.Field);
        var renderColor = Hex("#69B1DF"); var simColor = Hex("#75CCA0");
        int perBar = Math.Clamp(bg.Width / 120, 2, 8);
        int count = Math.Min(n, bg.Width / perBar);
        int start = Math.Clamp(focus - count + 1, 0, Math.Max(0, n - count));
        var slice = items.AsSpan(start, count);
        double max = 33.333;
        foreach (var v in slice) max = Math.Max(max, v.SimMs + v.DrawMs);
        double cap = max <= 33.34 ? 33.333 : Math.Ceiling(max / 10) * 10;
        for (int i = 0; i <= 4; i++)
        {
            int y = baseline - i * graphHeight / 4;
            s.Rule(graphLeft, y, bg.Width, Chrome.Row);
            if (i % 2 == 0) s.Label((cap * i / 4).ToString("0.#"), new(0, y - 8, 39, 16), Chrome.Quiet, 11.5f, false, 2);
        }
        for (int i = 0; i < count; i++)
        {
            var item = slice[i];
            int x = bg.X + i * perBar, w = Math.Max(1, perBar - 1);
            int sim = (int)Math.Round(item.SimMs / cap * bg.Height);
            int draw = Math.Max(1, (int)Math.Round(item.DrawMs / cap * bg.Height));
            s.Fill(new(x, baseline - sim, w, sim), simColor);
            s.Fill(new(x, baseline - sim - draw, w, draw), renderColor);
            if (item.Collections > 0) s.Fill(new(x, bg.Top, w, 4), Warn);
            if (focus == start + i) s.Col(x, bg.Top, bg.Height, Chrome.Light);
        }
        void Scrub(Point point)
        {
            int i = Math.Clamp((point.X - bg.Left) / perBar, 0, count - 1);
            recording = false; profileAt = items[start + i].Index; bottom.Invalidate();
        }
        s.Area(bg, "Inspecionar amostra", () => Scrub(bottom.MouseAt), slide: (a, b, end) => Scrub(b), cursor: Cursors.Cross);
        s.Label("ms", new(4, baseline + 2, 32, 19), Chrome.Quiet, 11.5f);
        s.Label("Simulação", new(47, baseline + 3, 84, 18), simColor, 12);
        s.Label("Renderização", new(139, baseline + 3, 95, 18), renderColor, 12);
        if (graph > 305) s.Label("GC", new(250, baseline + 3, 38, 18), Warn, 12);
        s.Col(graph, 47, s.H - 47);
        int line = 49;
        void Row(string label, string value, Color? ink = null)
        {
            var w = info / 2;
            s.Label(label, new(graph + 8, line, w - 8, 18), ink ?? Chrome.Text, 12);
            s.Label(value, new(graph + w, line, w - 8, 18), Chrome.Light, 12, false, 2); line += 18;
        }
        Row(f.GameView ? "Jogo" : "Cena", $"{f.Width} × {f.Height}");
        Row("Intervalo", $"{f.Elapsed:0.00} ms");
        Row("Simulação", $"{f.SimMs:0.00} ms", simColor);
        Row("Renderização", $"{f.DrawMs:0.00} ms", renderColor);
        Row("GPU concluída", f.GpuMs >= 0 ? $"{f.GpuMs:0.00} ms" : "—", Warn);
        Row("Passos", f.Steps.ToString());
        Row("Lotes / desenhos", $"{f.ColorBatches:N0} / {f.Calls:N0}");
        Row("Sombras / pós", $"{f.ShadowBatches:N0} / {f.Composition}");
        Row("Triângulos", f.Triangles.ToString("N0"));
        Row("Objetos / luzes", $"{f.Entities:N0} / {f.Lights:N0}");
        Row("Heap .NET", $"{f.Heap / 1048576.0:0.0} MiB");
        Row("Coletas GC 0", f.Collections.ToString(), Warn);
        if (s.H >= 313) Row("Luz × bloco", f.LightCells > 0 ? f.LightCells.ToString("N0") : "—");
        if (s.H >= 327) Row("Fora da câmera", f.Culled.ToString("N0"));
        if (s.H >= 346) Row("Grupos / ocultos", $"{f.Groups:N0} / {f.HiddenByDetail:N0}");
        if (s.H >= 380)
        {
            var area = new Rectangle(graph + 7, line + 6, info - 15, 47);
            TextRenderer.DrawText(s.G, "GPU exibe a última medição concluída. A memória inclui o editor.", Face(11.5f), area, Chrome.Quiet, TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
        }
    }
    void PaintStats(Sheet s)
    {
        s.Fill(s.Bounds, Chrome.Field); s.Box(s.Bounds, Chrome.Black);
        s.Label("Estatísticas", new(9, 1, 95, 20), Chrome.Light, 12.5f, true);
        s.Label(game == null ? ViewingGame ? "Prévia" : "Cena" : paused ? "Em pausa" : "Jogo",
            new(102, 1, s.W - 156, 20), Chrome.Quiet, 12, false, 2);
        s.IconButton("external", new(s.W - 47, 2, 20, 18), "Abrir Profiler", ShowProfiler);
        s.IconButton("close", new(s.W - 24, 2, 20, 18), "Ocultar estatísticas", ToggleStats);
        s.Rule(6, 22, s.W - 12);
        DiagnosticLinks(s, 7, s.H - 25, s.W - 14);
        if (liveSample is not { } last) return;
        int y = 24;
        void Info(string title, string value, string tip = "")
        {
            s.Label(title, new(9, y, 113, 16), Chrome.Quiet, 11.8f);
            s.Label(value, new(122, y, s.W - 131, 16), Chrome.Light, 11.8f, false, 2);
            if (tip != "") s.Area(new(5, y, s.W - 10, 16), tip, null);
            y += 16;
        }
        if (s.H >= 196)
        {
            var cadence = game != null && recording && !paused
                ? samples.Reverse().Take(60).TakeWhile(f => f.Playing && !f.Paused && f.Elapsed > 0).Select(f => f.Elapsed).DefaultIfEmpty(0).Average() : 0;
            if (last.Playing && !last.Paused)
                Info("Apresentação", cadence > 0 ? $"{1000 / cadence:0.0} fps" : "—", "Intervalo médio dos últimos quadros gravados em jogo.");
            else Info("Câmeras", gpu?.RenderedCameras.ToString() ?? "—");
            Info("Resolução", $"{last.Width} × {last.Height}");
        }
        Info("Renderização", $"{last.DrawMs:0.00} ms", "Tempo do Editor para preparar e apresentar o quadro.");
        Info("GPU concluída", last.GpuMs >= 0 ? $"{last.GpuMs:0.00} ms" : "—", "Tempo da última medição concluída pela GPU.");
        Info("Lotes / desenhos", $"{last.ColorBatches:N0} / {last.Calls:N0}");
        Info("Lotes de sombra", last.ShadowBatches.ToString("N0"), "Soma dos lotes de sombra de todas as câmeras deste quadro.");
        if (s.H >= 228)
        {
            Info("Luzes locais", last.Lights.ToString("N0"), "Luzes locais da câmera base.");
            Info("Triângulos", last.Triangles.ToString("N0"));
        }
        if (last.Playing)
        {
            Info("Simulação", $"{last.SimMs:0.00} ms", "Tempo total de simulação no host, incluindo scripts e física.");
            Info("Passos", last.Steps.ToString(), "Passos fixos executados pelo host neste quadro.");
        }
        else
        {
            Info("Objetos", last.Entities.ToString("N0"));
            Info("Pós-processamento", last.Composition.ToString("N0"), "Passagens de pós-processamento.");
        }
        if (s.H >= 196)
        {
            if (game != null && game.State["contactCount"] != null && game.State["sensorCount"] != null)
                Info("Sólidos / gatilhos", $"{game.ContactCount:N0} / {game.SensorCount:N0}", DiagnosticPairs());
            else Info("Heap .NET", $"{last.Heap / 1048576.0:0.0} MiB");
        }
    }
}
