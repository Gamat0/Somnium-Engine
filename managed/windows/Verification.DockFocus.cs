// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    void VerifyDockFocus(Action<bool, string> check)
    {
        static void Paint(DockSurface panel)
        {
            using var shot = new Bitmap(panel.Width, panel.Height);
            panel.DrawToBitmap(shot, panel.ClientRectangle);
        }
        static void Double(DockSurface panel, Point p)
        {
            Paint(panel);
            panel.Exercise(p);
            Paint(panel);
            panel.ExerciseDouble(p);
        }
        var size = ClientSize;
        string before = project.ToJsonString();
        var original = SerializeLayout();
        try
        {
            ResetLayout(); ViewTab(false); ShowFolder("materials");
            using (var probe = new DockSurface { Size = new(80, 40) })
            {
                int presses = 0, scroll = 0;
                probe.Render = s => s.Button("Ação", s.Bounds, "Ação", () => presses++);
                probe.Wheel = (amount, _) => scroll += amount;
                Paint(probe);
                probe.Exercise(new(20, 12), new Point(21, 12), () => probe.Capture = false);
                check(presses == 0, "Perder a captura não ativa o botão");
                probe.Exercise(new(20, 12));
                check(presses == 1, "O clique seguinte funciona uma vez");
                for (int n = 0; n < 4; ++n) probe.ExerciseWheel(-30);
                check(scroll == 54, "Quatro incrementos de touchpad formam um entalhe");
            }
            foreach (var panel in new[] { left, bottom, right, tools, tutorials })
            {
                string layout = SerializeLayout();
                Double(panel, new(32, 13));
                check(maximizedDock == panel && panel.Visible && panel.Width == space.Width && top.Visible && status.Visible &&
                    (panel == tools ? host.Visible : !host.Visible) && SerializeLayout() == layout,
                    "Maximizar pelo título preserva a configuração de " + panel.AccessibleName);
                if (panel == bottom) WindowShot("editor-painel-ampliado");
                check(EditorKeys(new KeyEventArgs(Keys.Shift | Keys.Space)) && maximizedDock == null && left.Visible &&
                    bottom.Visible && right.Visible && host.Visible && SerializeLayout() == layout,
                    "Restaurar por atalho devolve o layout de " + panel.AccessibleName);
            }
            Split(PaneSplit.Columns);
            viewRatio = .43f; LayoutEditor();
            Double(tools, new(109, 12));
            check(maximizedDock == tools && previewGame && !secondHost.Visible && gamebar.Visible,
                "Maximizar a aba Jogo oculta a segunda vista e mantém a barra de proporção");
            Double(tools, new(109, 12));
            check(maximizedDock == null && secondHost.Visible && viewRatio == .43f && paneSplit == PaneSplit.Columns,
                "Duplo clique restaura a divisão e a proporção entre as duas vistas");
            ViewTab(false); Split(PaneSplit.Single);
            bottom.Focus();
            check(EditorKeys(new KeyEventArgs(Keys.Shift | Keys.Space)) && maximizedDock == bottom,
                "Maximizar o painel do Projeto em foco pelo teclado");
            check(EditorKeys(new KeyEventArgs(Keys.Escape)) && maximizedDock == null,
                "Esc restaura o layout sem perder o painel Projeto");
            ToggleDock(right);
            ShowTab(2);
            check(maximizedDock == null && bottom.Visible && tab == 2, "Abrir o Console sai do Inspetor maximizado");
            int height = host.Height;
            profilerVisible = commandsVisible = false;
            CloseWorkspaceTab();
            check(tab == 1 && bottom.Visible && !consoleTabOpen, "Fechar Console preserva o Projeto");
            CloseWorkspaceTab();
            check(!bottom.Visible && host.Height > height, "Fechar a última aba devolve espaço à vista");
            ShowTab(2);
            check(bottom.Visible && consoleTabOpen && tab == 2, "Reabrir Console restaura o painel");
            ShowTab(1); ToggleDock(bottom);
            LocateObject(scene.Objects("entities").First().S("id"), true);
            check(maximizedDock == null && left.Visible && host.Visible, "Localizar do Projeto maximizado revela Hierarquia e Cena");
            foreach (int width in new[] { 980, 1100, 1120, 1121, 1230, 1240, 1270, 1280, 1290, 1490, 1600, 1920 })
            {
                ClientSize = new(width, 743);
                LayoutEditor(); Paint(top); Paint(tools);
                var header = top.Targets.Where(t => t.Area.Y >= 22).Select(t => t.Area).ToArray();
                bool disjoint = header.All(r => top.ClientRectangle.Contains(r)) &&
                    header.SelectMany((a, i) => header.Skip(i + 1).Select(b => !a.IntersectsWith(b))).All(ok => ok);
                var items = tools.Targets.Where(t => t.Tip == PlanarViewTip || t.Tip.StartsWith("Favoritos de câmera") ||
                    t.Tip == "Modo de desenho" || t.Tip == "Céu, sol e iluminação" || t.Tip == "Opções da vista" || t.Tip == "Estatísticas").ToList();
                check(disjoint && items.Count(t => t.Tip != "Estatísticas") == 5 && items.All(t => t.Area.Left >= (tools.Width >= 406 ? 258 : 156))
                    && items.All(t => !items.Any(u => t != u && t.Area.IntersectsWith(u.Area))),
                    $"Sem sobreposições na barra de ferramentas e na aba Cena a {width} px");
            }
            ClientSize = new(980, 640);
            ToggleDock(bottom);
            OpenLesson(0);
            check(maximizedDock == null && tutorials.Visible, "A aula restaura a área de trabalho compacta");
            lessonStep = 2;
            ToggleTutorials();
            check(!tutorials.Visible && right.Visible, "Ocultar a aula revela o Inspetor");
            ToggleTutorials();
            check(tutorials.Visible && lessonStep == 2, "Reabrir a aula mantém a etapa");
            var selectionBefore = selected;
            Instructions(0)[2].Run();
            check(right.Visible && lessonStep == 2, "Mostrar o Inspetor funciona na janela mínima");
            PickEntity(selectionBefore);
            EndLesson(); ResetLayout(); ClientSize = size;
            VerifyShortcutProfiles(Path.Combine(test!, "atalhos-perfis.json"), check);
            string prefs = Path.Combine(test!, "perfil-atalho-anterior.json");
            File.WriteAllText(prefs, JsonSerializer.Serialize(new { save = (int)(Keys.Control | Keys.B) }));
            var legacy = ShortcutMap.Load(prefs);
            check(legacy["save"] == (Keys.Control | Keys.B) && legacy["bookmarks"] == Keys.None,
                "Um atalho Ctrl+B personalizado em versões anteriores tem prioridade");
            check(project.ToJsonString() == before, "Ampliar, restaurar e redimensionar não altera os dados do projeto");
        }
        finally
        {
            ClientSize = size;
            RestoreDock(); ResetLayout(); ApplyLayoutData(JsonNode.Parse(original)!.AsObject());
        }
    }
}
