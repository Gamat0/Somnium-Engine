// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    void VerifyQuickSearch(Action<bool, string> check)
    {
        LoadProject(Read(Library("prism.somnium")));
        var block = scene.Objects("entities").Single(e => e.S("name") == "01_Bloco_Verde");
        string id = block.S("id");
        PickEntity(id);
        var original = project.ToJsonString();
        int changes = undo.Count;
        using (var dialog = new SearchWindow(this))
        {
            dialog.Show(this);
            void Paint(string name = "")
            {
                var panel = dialog.panel;
                using var shot = new Bitmap(panel.Width, panel.Height);
                panel.DrawToBitmap(shot, panel.ClientRectangle);
                if (name != "") shot.Save(Path.Combine(test!, name + ".png"), ImageFormat.Png);
            }
            dialog.query.Text = "p:t:Material ceramica";
            check(dialog.results.Single().Name == "Material_Cerâmica", "Busca global por tipo de recurso e nome sem acentos");
            dialog.query.Text = "p:t:Material";
            Paint("editor-busca-global");
            var panel = dialog.panel;
            var clear = panel.Targets.Single(t => t.Tip == "Limpar busca").Area;
            panel.Exercise(new(clear.Left + 3, clear.Top + 4));
            check(dialog.query.Text == "" && dialog.results.Count > project.A("materials").Count,
                "Limpar o campo com o ponteiro remove também o prefixo da origem");
            dialog.query.Text = "h:t:UnityEngine.MeshRenderer nome:01_Bloco_Verde";
            check(dialog.results.Single().Entity == block, "Busca global por componente e nome no painel Hierarquia");
            dialog.query.Text = "h:estado:raiz -t:Camera";
            check(dialog.results.Count > 0 && dialog.results.All(i => i.Entity.S("parent") == "" && i.Entity!["camera"] == null),
                "Resultados da Hierarquia seguem filtros de estado e exclusão por tipo");
            dialog.query.Text = ">skybox";
            check(dialog.results.Single().Id == "cmd/skybox", "Busca só de comandos encontra iluminação e Skybox");
            dialog.query.Text = ">Salvar";
            check(dialog.results.Count > 1 && dialog.results.First().Id == "cmd/save" &&
                dialog.results.First().Shortcut == ShortcutMap.KeyName(shortcuts["save"]),
                "Nome exato precede prefixos e a busca exibe o atalho atual");
            dialog.query.Text = "c:";
            check(dialog.results.Count > 0 && dialog.results.All(i => i.Group == SearchGroup.Components)
                && dialog.results.Count == AvailableComponents(block).Count(o => o.Block == null),
                "Lista de componentes mostra as ações permitidas na seleção atual");
            dialog.Navigate(Keys.Control | Keys.D3);
            check(dialog.query.Text == "" && dialog.results.All(i => i.File != null), "Troca de origem pelo teclado substitui o prefixo");
            dialog.Navigate(Keys.Control | Keys.End);
            check(dialog.results.Count > 5 && dialog.index == dialog.results.Count - 1, "Ctrl+End percorre até o último resultado");
            dialog.Navigate(Keys.PageUp);
            check(dialog.index < dialog.results.Count - 1, "Page Up volta por página");
            dialog.query.Text = "fantasma–sem–resultados";
            dialog.Navigate(Keys.Enter); Paint();
            check(dialog.Choice == null && dialog.results.Count == 0, "Uma consulta vazia de resultados não executa a ação anterior");
            dialog.query.Text = "t:material lua";
            dialog.Navigate(Keys.Control | Keys.Enter);
            check(dialog.Reveal && dialog.Choice?.Name == "Material_Lua", "Ctrl+Enter escolhe localização no Projeto");
            RunSearchEntry(dialog.Choice!, true);
            check(tab == 1 && folder == "materials" && selectedAsset == dialog.Choice!.File!.Id && project.ToJsonString() == original,
                "Revelar material no Projeto não altera a malha selecionada");
        }
        using (var dialog = new SearchWindow(this))
        {
            dialog.Show(this);
            dialog.Navigate(Keys.Control | Keys.D6);
            check(dialog.results.Single().Name == "Material_Lua", "A seção Recentes recupera o recurso desta sessão");
            dialog.query.Text = "h:01_Bloco_Verde";
            dialog.Navigate(Keys.Enter);
            RunSearchEntry(dialog.Choice!, false);
            check(selected == id && showHierarchy && !previewGame && project.ToJsonString() == original && undo.Count == changes,
                "Enquadrar pela busca seleciona o objeto sem modificar o projeto nem o histórico");
        }
        var many = Enumerable.Range(0, 650).Select(n => new SearchEntry(SearchGroup.Hierarchy, n.ToString(), $"Peça {n}",
            "cube", "Objeto", "", "", "Enquadrar", () => { })).ToList();
        var stats = new int[6];
        var hits = QuerySearch(many, "peca", SearchGroup.All, stats);
        check(stats[0] == 650 && hits.Count == 650 && hits.Any(x => x.Id == "649"),
            "Listas com mais de 500 itens continuam acessíveis até o último resultado");
        recentSearch.Clear();
    }
}
