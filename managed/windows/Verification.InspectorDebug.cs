// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    void VerifyInspectorDebug(Action<bool, string> record)
    {
        string State() => $"modo={inspectorDebug}, sujeito={debugSubject}, objeto={selected}, consulta='{inspectorFilter.Text}', " +
            $"normal='{NormalInspectorFilter}', campo={inspectorFilter.Bounds}, painel={details.Bounds}, foco={inspectorFilter.Focused}, " +
            $"linhas={debugTree.Rows.Count}, índice={debugIndex}, rolagem={details.Offset}, altura={DebugViewportHeight}, " +
            $"alvos de arraste=[{string.Join(", ", details.Targets.Where(h => h.Slide != null).Select(h => h.Tip + h.Area))}], " +
            $"cabeçalho=[{string.Join(", ", right.Targets.Select(h => h.Tip))}]";
        void check(bool ok, string label) => record(ok, ok ? label : label + " · " + State());
        static void Paint(DockSurface panel)
        {
            using var bitmap = new Bitmap(panel.Width, panel.Height);
            panel.DrawToBitmap(bitmap, panel.ClientRectangle);
        }
        void Click(DockSurface panel, string tip)
        {
            Paint(panel);
            var r = panel.Targets.LastOrDefault(t => t.Tip == tip && t.Click != null)?.Area ??
                throw new InvalidDataException($"Alvo ausente {tip} · {State()}");
            panel.Exercise(new(r.Left + r.Width / 2, r.Top + r.Height / 2));
        }
        bool Key(Keys key)
        {
            var e = new KeyEventArgs(key);
            Down(this, e); return e.SuppressKeyPress;
        }
        LoadProject(Read(Library("prism.somnium")));
        string original = project.ToJsonString(), material = CurrentMaterial.S("id");
        int edits = undo.Count, redos = redo.Count;
        var block = scene.Objects("entities").First(o => o.S("name") == "01_Bloco_Verde");
        string id = block.S("id"), other = scene.Objects("entities").First(o => o.S("id") != id).S("id");
        PickEntity(id); inspectorFilter.Text = "malha";
        var normalSections = expanded.ToArray();
        int initialHistory = inspections.Count;
        try
        {
            ToggleInspectorDebug();
            Paint(right); Paint(details);
            check(inspectorDebug && debugSubject.Id == id && inspectorFilter.Text == "" && NormalInspectorFilter == "malha"
                && inspectorFilter.Bottom < details.Top && right.Targets.Any(t => t.Tip == "Voltar ao modo Normal" && t.Click != null)
                && details.Targets.All(t => t.Tip != "Adicionar componente") && activeField == null,
                "Depuração abre uma árvore somente leitura sem misturar a busca de componentes");
            // DockSurface também registra a barra como arrastável. Somente ela pode
            // aceitar o gesto, com a faixa exata de 10 px e apenas quando há excedente.
            int extent = DebugContentTop + debugTree.Rows.Count * DebugRowHeight + 6;
            bool scrollable = extent > DebugViewportHeight && DebugViewportHeight >= 18;
            var rail = new Rectangle(details.Width - 10, 0, 10, DebugViewportHeight);
            var drags = details.Targets.Where(t => t.Slide != null).ToArray();
            check(drags.Length == (scrollable ? 1 : 0) && drags.All(t => t.Area == rail && t.Tip == "" && t.Click != null),
                "Nenhum campo de depuração permite editar por arraste, apenas a barra de rolagem aceita o gesto");
            if (scrollable)
            {
                var start = new Point(rail.Left + 4, 2);
                var end = new Point(start.X, rail.Bottom - 2);
                details.Exercise(start, end); Paint(details);
                check(details.Offset == extent - DebugViewportHeight && project.ToJsonString() == original && undo.Count == edits,
                    "Arrastar a barra de depuração até o fim preserva o projeto e o histórico");
                details.Exercise(end, start); Paint(details);
                check(details.Offset == 0, "O arraste inverso retorna ao primeiro campo");
            }
            Click(details, "$.position[0]"); Paint(details);
            var coordinate = debugTree.Rows[debugIndex];
            check(InspectorDebugTree.CopyText(coordinate, true) == "$.position[0]" &&
                InspectorDebugTree.CopyText(coordinate, false) == block["position"]![0]!.ToJsonString() &&
                details.Targets.Any(t => t.Tip == "Copiar valor JSON   Ctrl + C") &&
                details.Targets.Any(t => t.Tip == "Copiar caminho   Ctrl + Shift + C"),
                "O Inspetor fornece caminho e valor da coordenada sem tocar na área de transferência da máquina de teste");
            DrawFrame(); WindowShot("editor-inspetor-depuracao");
            Click(details, "$.position");
            check(!debugTree.Open("$.position") && !debugTree.Rows.Any(f => f.Path == "$.position[0]"),
                "Recolher uma lista oculta os elementos sem recolher os componentes normais");
            SetSections(false);
            check(Key(Keys.Control | Keys.F) && inspectorFilter.Focused, "Ctrl+F localiza campos em Depuração");
            inspectorFilter.Text = "MESH shape";
            check(debugTree.Rows.Single().Path == "$.mesh.shape" && Key(Keys.Enter) && inspectorFilter.Text == "" &&
                debugTree.Open("$.mesh") && debugTree.Rows[debugIndex].Path == "$.mesh.shape" && Key(Keys.Delete) && selected == id,
                "Localizar um campo recolhido, revelá-lo com Enter e proteger a seleção de Delete");
            SetSections(true); SetSections(false);
            check(inspections.Count == initialHistory && expanded.SetEquals(normalSections),
                "Abrir e fechar os ramos de depuração preserva o histórico e as seções normais");
            inspectorFilter.Text = "$.name";
            ToggleInspectLock(); PickEntity(other);
            check(debugSubject.Id == id && debugTree.Rows.Single().Value == block["name"],
                "O cadeado da depuração mantém o objeto inspecionado");
            ToggleInspectLock(); PickManyFromViewport([other, id], false);
            check(undo.Count == edits + 1 && redo.Count == redos, "A seleção do grupo registra apenas o gesto na Cena");
            edits = undo.Count;
            check(debugSubject.Id == id && selection.Count == 2 && debugTree.Rows.Single().Value == block["name"],
                "Uma seleção múltipla inspeciona os dados do objeto principal");
            ChooseMaterial(material);
            check(debugSubject.Kind == "material" && inspectorFilter.Visible &&
                debugTree.Rows.Single().Value == CurrentMaterial!["name"], "O mesmo caminho consulta valores serializados do material");
            VisitInspection(NearbyInspection(-1)!);
            check(debugSubject.Id == id && selection.Count == 2 && inspectorFilter.Text == "$.name",
                "Voltar pelo histórico de seleções mantém a consulta de depuração");
            PickEntity(""); inspectorFilter.Text = "$.entities[0].name";
            check(debugSubject.Kind == "scene" && debugTree.Rows.Single().Value == scene.A("entities")[0]!["name"],
                "Sem seleção, a árvore da cena resolve um índice e uma chave pelo caminho completo");
            VisitInspection(NearbyInspection(-1)!);
            Click(right, "Voltar ao modo Normal");
            check(!inspectorDebug && inspectorFilter.Text == "malha" && inspectorQuery == "malha" &&
                expanded.SetEquals(normalSections) && undo.Count == edits && redo.Count == redos && project.ToJsonString() == original,
                "Voltar ao modo Normal recupera o filtro original e mantém o documento e o histórico de edição");
        }
        finally
        {
            if (inspectorDebug) ToggleInspectorDebug();
            inspectLocked = false; inspectorFilter.Clear(); view.Focus();
        }

        var values = new JsonArray();
        int last = InspectorDebugTree.SearchLimit + 35;
        for (int i = 0; i <= last; ++i) values.Add(i);
        var sample = new JsonObject
        {
            ["tiles"] = values, ["a.b"] = "ação", ["empty"] = null, ["active"] = true,
            ["large"] = new string('z', InspectorDebugTree.CopyLimit + 1)
        };
        var tree = new InspectorDebugTree();
        tree.SetAll(true); tree.Build(sample, "");
        var array = tree.Rows.First();
        var text = tree.Rows.Last();
        check(tree.Rows.Count == sample.Count + InspectorDebugTree.Page + 1 && tree.Rows.Any(f => f.Pager)
            && text.Preview.Length < 220 && InspectorDebugTree.CopyText(text, false) == null &&
            InspectorDebugTree.CopyText(array, false) == null && InspectorDebugTree.CopyText(array, true) == "$.tiles",
            "Paginar coleções, abreviar strings e recusar cópias parciais de valores muito grandes");
        tree.Build(sample, "inexistente");
        check(tree.Partial && tree.Rows.Count == 0, "Uma busca limitada informa que a varredura foi parcial");
        tree.Build(sample, $"$.tiles[{last}]");
        var match = tree.Rows.Single();
        tree.Reveal(match); tree.Build(sample, "");
        check(tree.Rows.Single(f => f.Path == match.Path).Value!.GetValue<int>() == last,
            "O caminho direto revela uma página distante além do limite da busca");
        tree.Build(sample, "$[\"a.b\"]");
        check(InspectorDebugTree.CopyText(tree.Rows.Single(), false) == "\"ação\"",
            "Caminhos com chave pontuada e valores JSON em português são preservados");
        tree.Build(sample, "");
        check(tree.Rows.Single(f => f.Key == "empty").Preview == "null" &&
            tree.Rows.Single(f => f.Key == "active").Preview == "true", "Valores nulos e booleanos usam a grafia do JSON");
    }
}
