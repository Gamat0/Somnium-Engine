// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    // Executado depois de VerifyProjectBrowser com o Prisma no perfil isolado.
    void VerifySavedSearches(Action<bool, string> check)
    {
        if (test == null) throw new InvalidOperationException("Use o perfil de verificação.");
        var original = CurrentPlace();
        var layout = (assetTree, favoritesOpen, rootOpen, folderOffset);
        var pins = browserPins.ToList();
        var past = browserPast.ToList();
        var future = browserFuture.ToList();
        var data = project;
        string before = project.ToJsonString();
        int changes = undo.Count, undone = redo.Count;
        Hit Target(string tip)
        {
            using var image = new Bitmap(bottom.Width, bottom.Height);
            bottom.DrawToBitmap(image, bottom.ClientRectangle);
            return bottom.Targets.Last(h => h.Tip == tip && h.Click != null);
        }
        try
        {
            assetTree = favoritesOpen = true; folderOffset = 0; ArrangeBrowser();
            ShowFolder("scripts"); assetFilter.Text = "Giro";
            var local = BrowserAddress;
            check(Target("Salvar pesquisa como…").Area.Right < folderWidth,
                "O cabeçalho de Favoritos oferece salvar a pesquisa com nome");
            SaveBrowserPin(local, "  Giro na pasta  ");
            ScopeBrowser(true);
            var global = BrowserAddress;
            SaveBrowserPin(global, "Giro em Assets");
            SaveBrowserPin(local, "Movimento local");
            SaveBrowserPin(local, "   ");
            SaveBrowserPin(global, null);
            ReadBrowserPins();
            check(browserPins.Count == pins.Count + 2 && browserPins[0] == new BrowserBookmark("Giro em Assets", global)
                && browserPins[1] == new BrowserBookmark("Movimento local", local) && browserPins.Skip(2).SequenceEqual(pins),
                "Pesquisas homônimas em escopos diferentes persistem e renomear conserva a ordem e os favoritos antigos");
            try
            {
                project = new JsonObject { ["id"] = Id() };
                ReadBrowserPins();
                check(BrowserPinAt(local) == null && BrowserPinAt(global) == null, "Outro projeto não herda as pesquisas do Prisma");
            }
            finally { project = data; ReadBrowserPins(); }

            var area = Target("Movimento local").Area;
            bottom.Exercise(new Point(area.X + area.Width / 2, area.Y + area.Height / 2));
            check(BrowserAddress == local && !SearchEverywhere && VisibleProjectItems().Single().Label == "Giro.cs",
                "Abrir pela árvore restaura a pasta e o filtro de nome");
            ShowFolder("materials"); assetFilter.Text = "tipo:Material ceramica";
            var typed = BrowserAddress;
            SaveBrowserPin(typed, "Cerâmicas");
            var toolbar = Target(BrowserFavoritesTip);
            check(toolbar.Area.Left >= Target("Remover dos favoritos").Area.Right &&
                Target("Pesquisa favorita   ·   Cerâmicas").Context != null,
                "A seta dos favoritos tem área própria e a pesquisa ativa oferece menu de contexto");
            DrawFrame(); WindowShot("editor-projeto-favoritos");

            ToggleAssetTree();
            ShowFolder("textures");
            var previous = CurrentPlace();
            check(Target(BrowserFavoritesTip).Area.Right <= bottom.Width && folderWidth == 0,
                "O menu de favoritos permanece acessível com a árvore oculta");
            using (var menu = CreateBrowserFavoritesMenu())
            {
                var commands = menu.Items.OfType<ToolStripMenuItem>().ToList();
                var all = commands.Single(i => i.Text?.Trim() == "Giro em Assets");
                check(all.ShortcutKeyDisplayString == "Assets" &&
                    commands.Single(i => i.Text?.Trim() == "Movimento local").ShortcutKeyDisplayString == "Scripts",
                    "O menu distingue a busca em Assets da pesquisa na pasta de scripts");
                all.PerformClick();
            }
            check(!assetTree && BrowserAddress == global && SearchEverywhere, "O menu reabre a pesquisa sem mudar o layout de uma coluna");
            MoveInBrowser(false);
            check(CurrentPlace() == previous, "Voltar recupera a pasta anterior à pesquisa salva");
            MoveInBrowser(true);
            check(BrowserAddress == global, "Avançar recupera o escopo e os termos da pesquisa salva");
            using (var menu = CreateBrowserFavoritesMenu())
                menu.Items.OfType<ToolStripMenuItem>().Single(i => i.Text?.Trim() == "Cerâmicas").PerformClick();
            check(BrowserAddress == typed && SearchEverywhere && !filterAll && VisibleProjectItems().Single().Label == "Material_Cerâmica",
                "Filtro de tipo restaura a consulta original sem forçar o escopo depois de limpar o tipo");
            using (var menu = CreateBrowserFavoritesMenu())
            {
                var actions = menu.Items.OfType<ToolStripMenuItem>();
                check(actions.Any(i => i.Text == "Renomear favorito…"), "O menu em uma coluna permite renomear o favorito ativo");
                actions.Single(i => i.Text == "Remover dos favoritos").PerformClick();
            }
            ReadBrowserPins();
            check(!assetTree && BrowserPinAt(typed) == null && BrowserAddress == typed && BrowserPinAt(local) != null
                && BrowserPinAt(global) != null, "Remover uma pesquisa pelo menu preserva a consulta em uso e os demais favoritos");
            check(project.ToJsonString() == before && undo.Count == changes && redo.Count == undone,
                "Gerenciar pesquisas salvas não modifica os arquivos de autoria nem o histórico de edição");
        }
        finally
        {
            if (!browserPins.SequenceEqual(pins)) CommitBrowserPins(pins);
            browserPast.Clear(); browserPast.AddRange(past); browserFuture.Clear(); browserFuture.AddRange(future);
            (assetTree, favoritesOpen, rootOpen, folderOffset) = layout;
            ArrangeBrowser(); RestorePlace(original); view.Focus(); DrawFrame();
        }
    }
}
