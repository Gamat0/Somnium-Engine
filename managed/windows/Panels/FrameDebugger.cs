// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    static readonly string[] ShadeNames = ["Sombreado", "Aramado", "Com arestas", "Albedo", "Normais", "Coordenadas UV", "Distância", "Rugosidade", "Metal"];
    SceneShading shading;
    int drawLimit = -1;
    bool commandsVisible, autoFreeze;
    double inspectTime;
    bool DebuggingFrame => !player && !covers && showProject && tab == 4;
    void ChooseShading(SceneShading mode)
    {
        shading = mode; drawLimit = -1; needsFrame = true; tools.Invalidate(); bottom.Invalidate();
    }
    void ShadingMenu() => MenuAt(ShadeNames.Select((title, i) => ((int)shading == i ? "✓   " + title : title,
        (Action)(() => { if (ViewingGame) ViewTab(false); ChooseShading((SceneShading)i); }))));
    void FrameDebugger()
    {
        commandsVisible = true; ShowTab(4); drawLimit = -1;
        inspectTime = clock.Elapsed.TotalSeconds;
        if (game != null && !paused) { autoFreeze = true; Pause(true); }
        needsFrame = true;
    }
    void LeaveDebugger()
    {
        drawLimit = -1;
        if (autoFreeze && game != null && paused) Pause(false);
        autoFreeze = false; needsFrame = true;
    }
    void LimitDraw(int count)
    {
        if (gpu == null) return;
        drawLimit = Math.Clamp(count, 0, gpu.DrawEvents.Count);
        needsFrame = true; bottom.Invalidate();
    }
    void PaintDrawList(Sheet s)
    {
        if (gpu == null) return;
        var list = gpu.DrawEvents;
        int total = list.Count, k = drawLimit < 0 ? total : Math.Min(total, drawLimit);
        s.Fill(new(0, 24, s.W, 23), Chrome.Row);
        s.Button("Completo", new(4, 26, 79, 19), "Mostrar todas as chamadas", () => { drawLimit = -1; needsFrame = true; bottom.Invalidate(); }, drawLimit < 0);
        s.IconButton("left", new(89, 25, 23, 21), "Chamada anterior", k > 0 ? () => LimitDraw(k - 1) : null);
        s.IconButton("next", new(113, 25, 23, 21), "Próxima chamada", k < total ? () => LimitDraw(k + 1) : null);
        s.Label($"{k} / {total}", new(140, 25, 80, 21), Chrome.Light, 12);
        var track = new Rectangle(219, 26, s.W - 413, 20);
        if (track.Width > 60)
        {
            s.Rule(track.X, 35, track.Width, Chrome.Black);
            s.Fill(new(track.X + k * (track.Width - 10) / Math.Max(1, total), 30, 10, 10), Chrome.Light, 5);
            void Step(int x) => LimitDraw((int)Math.Round(total * (x - track.X - 5) / (double)(track.Width - 10)));
            s.Area(track, "Reproduzir chamadas do quadro", () => Step(bottom.MouseAt.X),
                slide: (a, b, last) => Step(b.X), cursor: Cursors.SizeWE);
        }
        if (s.W > 410) s.Button(ShadeNames[(int)shading], new(s.W - 172, 26, 136, 19), "Modo de desenho", ShadingMenu, drop: true);
        s.IconButton("close", new(s.W - 25, 26, 23, 19), "Fechar depurador", () => { commandsVisible = false; ShowTab(1); });
        int w = s.W, side = Math.Min(276, w * 4 / 10), right = w - side - 2, top = 68, h = s.H - top;
        s.Fill(new(0, 47, right, 21), Chrome.Head); s.Fill(new(right + 1, 47, w - right - 1, 21), Chrome.Head);
        s.Label("#", new(8, 47, 37, 20)); s.Label("Objeto", new(55, 47, right - 219, 20));
        if (right > 322) s.Label("Passe", new(right - 198, 47, 96, 20));
        s.Label("Triângulos", new(right - 95, 47, 80, 20), Chrome.Text, 12, false, 2);
        s.Label("DrawIndexedInstanced", new(right + 10, 47, side - 12, 21), Chrome.Light, 12.5f, true);
        s.Col(right, 47, h + 21);
        if (h < 1) return;
        bottom.Clamp(total * 19, h);
        var before = s.G.Save(); s.G.SetClip(new Rectangle(0, top, right, h));
        for (int i = bottom.Offset / 19; i < total && i <= (bottom.Offset + h) / 19; i++)
        {
            var item = list[i];
            int y = top + i * 19 - bottom.Offset;
            var r = new Rectangle(0, y, right - 12, 19);
            s.Fill(r, item.Number == k ? Chrome.Blue : s.Hot(r) ? Chrome.Button : i % 2 == 0 ? Chrome.Body : Chrome.Row);
            var ink = item.Number > k ? Chrome.Quiet : Chrome.Text;
            s.Label(item.Number.ToString(), new(8, y, 38, 19), ink);
            s.Icon(item.SubjectId == "" ? "image" : "mesh", 38, y + 1, 15);
            s.Label(item.Name, new(57, y, right - (right > 322 ? 256 : 153), 19), ink);
            if (right > 322) s.Label(item.Stage, new(right - 198, y, 106, 19), ink);
            s.Label(item.Triangles.ToString("N0"), new(right - 92, y, 74, 19), ink, 12.5f, false, 2);
            s.Area(r, item.Name, () => LimitDraw(item.Number), () => { if (item.SubjectId != "") PickEntity(item.SubjectId); });
        }
        s.G.Restore(before);
        s.Scrollbar(new(right - 12, top, 12, h), total * 19, bottom.Offset, y => { bottom.Offset = y; bottom.Invalidate(); });
        if (k <= 0) return;
        var current = list[k - 1];
        int row = 70;
        void Field(string name, string data)
        {
            s.Label(name, new(right + 10, row, side / 2 - 10, 18), Chrome.Quiet);
            s.Label(data, new(right + side / 2, row, side / 2 - 7, 18), Chrome.Light, 12.5f, false, 2); row += 19;
        }
        Field("Objeto", current.Name); Field("Passe", current.Stage);
        Field("Malha", current.Mesh.ToString()); Field("Índices", (current.Triangles * 3).ToString("N0"));
        Field("Textura", current.Texture == 0 ? "Branca" : current.Texture.ToString());
        Field("Programa", current.Shader == 0 ? "Padrão" : "Grafo " + current.Shader);
        Field("Opacidade", current.Opacity.ToString("0.###"));
        Field("Projeta sombra", current.CastsShadow ? "Sim" : "Não");
        if (current.SubjectId != "") s.Button("Selecionar objeto", new(right + 10, row + 5, side - 18, 21), "Selecionar na hierarquia", () => PickEntity(current.SubjectId), false, "target");
    }
}
