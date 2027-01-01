// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    enum DiagnosticPage { History, Shadows, Physics }
    DiagnosticPage diagnosticPage;
    int diagnosticFilter, candidateSpots, candidatePoints;
    bool diagnosticDirty = true;
    Action? restoreDiagnosticSelection;

    bool DiagnosticSearch => tab == 3 && diagnosticPage != DiagnosticPage.History;
    static Rectangle DiagnosticSearchBounds(int width)
    {
        int field = Math.Clamp(width - 482, 112, 220);
        return new(width - field - 5, 49, field, 19);
    }

    void PaintDiagnosticSearch(Sheet s, Rectangle r)
    {
        bool clear = assetFilter.Text.Length != 0;
        s.Fill(r, assetFilter.Focused ? Chrome.Focus : clear ? Chrome.Active : s.Hot(r) ? Chrome.Thumb : Chrome.Line, 3);
        s.Fill(Rectangle.Inflate(r, -1, -1), Chrome.Field, 2);
        s.IconButton("search", new(r.X + 1, r.Y + 1, 16, 17), "Buscar por nome", () => { assetFilter.Focus(); assetFilter.SelectAll(); });
        if (clear) s.IconButton("close", new(r.Right - 17, r.Y + 1, 16, 17), "Limpar busca", assetFilter.Clear);
    }

    void ResetDiagnostics()
    {
        diagnosticRows.Clear(); diagnosticDirty = true;
        diagnosticPage = DiagnosticPage.History;
        diagnosticFilter = 0;
        restoreDiagnosticSelection = null;
    }

    void ShowShadowDiagnostics() => OpenDiagnostics(DiagnosticPage.Shadows);
    void ShowBodyDiagnostics() => OpenDiagnostics(DiagnosticPage.Physics);
    void OpenDiagnostics(DiagnosticPage page)
    {
        if (player || covers) return;
        if (page != diagnosticPage) diagnosticFilter = 0;
        diagnosticRows.Clear(); diagnosticDirty = true;
        diagnosticPage = page;
        profilerVisible = true;
        ShowTab(3);
        if (page != DiagnosticPage.History) needsFrame = true;
        bottom.Invalidate();
    }

    void DiagnosticLinks(Sheet s, int x, int y, int width)
    {
        int w = (width - 3) / 2;
        void Link(int left, string label, string icon, DiagnosticPage page, Action open)
        {
            var r = new Rectangle(left, y, w, 19);
            string tip = "Diagnóstico de " + label.ToLowerInvariant();
            bool on = tab == 3 && diagnosticPage == page;
            if (w >= 64) s.Button(label, r, tip, open, on, w >= 81 ? icon : "");
            else s.IconButton(icon, r, tip, open, on);
        }
        Link(x, "Sombras", "sun", DiagnosticPage.Shadows, ShowShadowDiagnostics);
        Link(x + w + 3, "Física", "collider", DiagnosticPage.Physics, ShowBodyDiagnostics);
    }

    // O runtime pode destruir o alvo ou trocar de cena antes de o botão ser solto.
    // O próprio nó precisa pertencer à cópia atual, mesmo que um ID tenha sido reutilizado.
    void LocateDiagnostic(JsonObject entity, bool frame)
    {
        var source = game?.Scene ?? scene;
        string id = entity.S("id");
        if (busy || id == "" || source.Item("entities", id) != entity || viewportDrag != DragKind.None) return;
        if (game != null && restoreDiagnosticSelection == null)
        {
            var ids = SelectedIds.ToArray();
            var (primary, anchor, asset, material, header) = (selected, selectionAnchor, selectedAsset, materialId, showSceneProperties);
            var (original, depth) = (lens, focusDepth);
            var (query, disabled, hidden, expanded, branches) = (search.Text, showDisabled, showHidden, treeExpanded, folded.ToArray());
            restoreDiagnosticSelection = () =>
            {
                (lens, focusDepth) = (original, depth);
                RestoreSelection(ids, primary, anchor);
                (selectedAsset, materialId, showSceneProperties) = (asset, material, header);
                folded.Clear(); folded.UnionWith(branches);
                (showDisabled, showHidden, treeExpanded) = (disabled, hidden, expanded);
                search.Text = query;
            };
            // FrameObjects pode editar a lente atual. A lente original precisa sobreviver ao Stop.
            lens = original?.DeepClone().AsObject();
        }
        RestoreDock(left);
        if (!showHierarchy || immersive)
        {
            immersive = false; showHierarchy = true; LayoutEditor();
        }
        SelectRow(id, Keys.None);
        RevealInHierarchy();
        if (!frame) return;
        ViewTab(false);
        FrameObjects(source, includeHidden: true);
    }

    void RestoreDiagnosticSelection()
    {
        diagnosticRows.Clear(); diagnosticDirty = true;
        restoreDiagnosticSelection?.Invoke();
        restoreDiagnosticSelection = null;
    }

    static readonly string[] bodyFilters = ["Todos", "Dobradiça", "Atrito", "Malha", "Sensores", "Molas"];
    static readonly string[] shadowFilters = ["Todas", "Direcionais", "Holofotes", "Pontuais", "Candidatas", "No atlas"];
    readonly record struct DiagnosticRow(JsonObject Entity, int Filters, SceneRenderer.DiagnosticLight? Light = null);
    readonly List<DiagnosticRow> diagnosticRows = [];
    readonly int[] diagnosticCounts = new int[6];

    void CollectDiagnostics(bool shadows)
    {
        diagnosticRows.Clear();
        Array.Clear(diagnosticCounts);
        candidateSpots = candidatePoints = 0;
        string query = assetFilter.Text.Trim();
        var compare = CultureInfo.GetCultureInfo("pt-BR").CompareInfo;
        void Add(DiagnosticRow row)
        {
            if (query != "" && compare.IndexOf(row.Entity.S("name"), query, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) < 0) return;
            diagnosticCounts[0]++;
            for (int f = 1; f < diagnosticCounts.Length; f++)
                if ((row.Filters & (1 << f)) != 0) diagnosticCounts[f]++;
            if (diagnosticFilter == 0 || (row.Filters & (1 << diagnosticFilter)) != 0) diagnosticRows.Add(row);
        }
        var source = game?.Scene ?? scene;
        if (shadows)
        {
            if (gpu == null) return;
            foreach (var light in gpu.DiagnosticLights(project, source, ViewingGame ? null : lens))
            {
                int type = light.Kind switch { "sun" => 1, "spot" => 2, _ => 3 };
                if (light.Exclusion == "")
                {
                    if (type == 2) candidateSpots++;
                    if (type == 3) candidatePoints++;
                }
                // Direcional usa um mapa próprio. Candidatas locais já escolhidas ficam só em "No atlas".
                int local = light.AtlasSlot >= 0 ? 1 << 5 : type != 1 && light.Exclusion == "" ? 1 << 4 : 0;
                Add(new(light.Entity, (1 << type) | local, light));
            }
            return;
        }

        // O filtro evita percorrer os triângulos. Apenas as linhas visíveis formatam valores.
        foreach (var entity in source.Objects("entities"))
        {
            if (entity["collider"] is not JsonObject c) continue;
            int mask = 0;
            var features = DiagnosticBody.Features(c);
            if (features.Hinge) mask |= 1 << 1;
            if (features.Friction) mask |= 1 << 2;
            if (features.Mesh) mask |= 1 << 3;
            if (c.B("sensor")) mask |= 1 << 4;
            if (features.Spring) mask |= 1 << 5;
            Add(new(entity, mask));
        }
    }

    string DiagnosticPairs()
    {
        if (game == null) return "";
        string solids = game.State["contactCount"] != null ? game.ContactCount.ToString("N0") : "—";
        string sensors = game.State["sensorCount"] != null ? game.SensorCount.ToString("N0") : "—";
        return $"Pares sólidos  {solids}    ·    Pares com gatilho  {sensors}";
    }

    void PaintDiagnostics(Sheet s)
    {
        bool shadows = diagnosticPage == DiagnosticPage.Shadows;
        if (diagnosticDirty)
        {
            CollectDiagnostics(shadows);
            diagnosticDirty = false;
        }
        var filters = shadows ? shadowFilters : bodyFilters;
        int width = s.W >= 310 ? 174 : 132;
        s.Button("Histórico", new(5, 26, 81, 19), "Histórico de quadros", ShowProfiler, symbol: "history");
        DiagnosticLinks(s, 89, 26, width);
        var sample = liveSample;
        string title = shadows
            ? sample is { } render ? $"Câmeras  {gpu?.RenderedCameras}    ·    Luzes locais na base  {render.Lights}    ·    Lotes de sombra  {render.ShadowBatches}" : ""
            : game == null ? "Configuração da cena"
            : sample is { Playing: true } play
            ? $"{(paused ? "Em pausa" : "Jogo")}    ·    Quadro  {game.State.N("frame"):N0}    ·    Passos  {play.Steps}    ·    Simulação  {play.SimMs:0.00} ms" : "";
        var summary = new Rectangle(96 + width, 25, s.W - 128 - width, 21);
        s.Label(title, summary, Chrome.Light, 12, false, 2);
        s.Area(summary, title, null);

        var field = DiagnosticSearchBounds(s.W);
        PaintDiagnosticSearch(s, field);
        int x = 5;
        int w = Math.Min(112, (field.X - 16) / filters.Length);
        for (int i = 0; i < filters.Length; i++)
        {
            int index = i;
            string label = filters[i] + "  " + diagnosticCounts[i];
            string tip = "Filtrar por " + filters[i].ToLowerInvariant();
            if (!shadows && i == 2) tip += " configurado, incluindo zero";
            if (shadows && i == 5) tip = "Luzes locais no atlas da câmera base";
            void Filter() { diagnosticDirty = true; diagnosticFilter = index; bottom.Offset = 0; bottom.Invalidate(); }
            s.Button(label, new(x, 49, w, 19), tip, Filter, diagnosticFilter == i);
            x += w + 2;
        }
        const string limits = "Por câmera    1 direcional    ·    2 holofotes    ·    1 pontual";
        const string limitHint = "No atlas indica as luzes locais escolhidas pela câmera base. As candidatas restantes podem ficar fora do enquadramento ou do limite. A direcional usa um mapa separado.";
        const string physicsHint = "Pares sólidos e pares com gatilho no último passo. Cada par conta uma vez, mesmo com vários pontos de contato. A duração inclui toda a simulação no host.";
        int top = 71;
        if (s.H >= 124)
        {
            var info = new Rectangle(8, 70, s.W - 16, 20);
            string text = shadows ? limits : "Colisores configurados    ·    Clique para selecionar    ·    Duplo clique para enquadrar";
            bool over = shadows && (candidateSpots > 2 || candidatePoints > 1);
            if (shadows && s.W >= 660)
                text += gpu?.HasShadowSourceQuery != true ? "    |    Consulta ao atlas indisponível"
                    : over ? "    |    Luzes locais acima do limite da base" : "    |    Atlas local da câmera base";
            if (!shadows && game != null)
            {
                string kernel = game.State.S("kernel");
                text = DiagnosticPairs() + (kernel == "" ? "" : $"    ·    Núcleo  {kernel}") +
                    $"    ·    Tempo  {game.State.N("time"):0.000} s    ·    Amostras de movimento  {game.BodyMotion?.Count ?? 0}";
            }
            s.Label(text, info, over ? Warn : Chrome.Quiet, 12);
            s.Area(info, shadows ? limits + $"\nCandidatas locais · {candidateSpots} holofotes e {candidatePoints} pontuais\n" + limitHint
                : text + "\n" + physicsHint + "\nAs amostras descrevem apenas os intervalos de movimento enviados para interpolação ou extrapolação.", null);
            top = 91;
        }
        int height = s.H - top;
        if (height <= 0) return;
        const int line = 22;
        int extent = diagnosticRows.Count * line;
        bottom.Clamp(extent, height);
        var state = s.G.Save();
        s.G.SetClip(new Rectangle(0, top, s.W, height));
        if (diagnosticRows.Count == 0)
            s.Label(diagnosticFilter == 0 && assetFilter.Text.Trim() == "" ? shadows ? "Nenhuma luz 3D nesta cena" : "Nenhum colisor nesta cena"
                : "Nenhum resultado para este filtro", new(8, top, s.W - 20, line), Chrome.Quiet);
        for (int i = bottom.Offset / line; i < diagnosticRows.Count && i * line < bottom.Offset + height; i++)
        {
            var row = diagnosticRows[i];
            var r = new Rectangle(0, top + i * line - bottom.Offset, s.W - 12, line);
            PaintDiagnosticRow(s, r, row, i);
        }
        s.G.Restore(state);
        s.Scrollbar(new(s.W - 11, top, 11, height), extent, bottom.Offset, v => { bottom.Offset = v; bottom.Invalidate(); });
    }

    void PaintDiagnosticRow(Sheet s, Rectangle r, DiagnosticRow row, int i)
    {
        var item = row.Entity;
        string name = item.S("name");
        if (name.Length == 0) name = item.S("id");
        bool linked = row.Light?.Linked == true;
        bool current = !linked && SelectedIds.Contains(item.S("id"));
        s.Fill(r, current || s.Hot(r) ? BrowserRowColor(s, r, current) : i % 2 == 0 ? Chrome.Row : Chrome.Body);
        if (current) s.Fill(new(0, r.Y, 3, r.Height), Chrome.SelectionMark);
        string icon, description, hint;
        if (row.Light is { } light)
        {
            string kind = light.Kind switch { "sun" => "Direcional", "spot" => "Holofote", _ => "Pontual" };
            icon = light.Kind switch { "sun" => "sun", "spot" => "spot", _ => "light" };
            string status = light.AtlasSlot switch
            {
                0 => "No atlas · vaga 1",
                1 => "No atlas · vaga 2",
                2 => "No atlas",
                _ => light.Kind == "sun" ? "Sol da base" : "Candidata"
            };
            if (light.Exclusion != "") status = light.Exclusion;
            else status += $" · {light.Strength:P0}";
            description = kind + " · " + status;
            hint = description;
            if (light.AtlasSlot >= 0)
                hint += "\nEscolhida no atlas de sombras da câmera base.";
            else if (light.Kind != "sun" && light.Exclusion == "")
                hint += gpu?.HasShadowSourceQuery == true ? "\nFora do atlas da câmera base neste quadro." : "\nConsulta ao atlas indisponível.";
            if (linked) { description += " · cena vinculada"; hint += "\nAbra a cena vinculada para selecionar."; }
        }
        else
        {
            var body = DiagnosticBody.Read(item, (game?.Scene ?? scene).S("mode") == "2D");
            icon = body.Hinge || body.Spring ? "link" : body.Mesh ? "mesh" : "collider";
            description = body.Summary;
            if (!item.B("active", true)) description += " · inativo";
            hint = body.Hint;
        }
        int split = Math.Min(380, Math.Max(112, r.Width * 2 / 5));
        s.Icon(icon, 6, r.Y + 3, 16);
        s.Label(name, new(28, r.Y, split - 34, r.Height), current ? Color.White : Chrome.Light);
        s.Label(description, new(split, r.Y, r.Width - split - 32, r.Height), current ? Color.White : Chrome.Text, 12);
        s.Area(new(0, r.Y, r.Width - 28, r.Height), name + "\n" + hint,
            linked ? null : () => LocateDiagnostic(item, false), linked ? null : () => LocateDiagnostic(item, true));
        s.IconButton("target", new(r.Right - 26, r.Y + 1, 24, 20), "Enquadrar na Cena · " + name,
            linked ? null : () => LocateDiagnostic(item, true));
    }
}
