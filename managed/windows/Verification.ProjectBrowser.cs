// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    // Exerce o navegador na cópia de Prisma e nas preferências isoladas de --test.
    void VerifyProjectBrowser(Action<bool, string> check)
    {
        if (test == null) throw new InvalidOperationException("Use o perfil de verificação.");
        string before = project.ToJsonString();
        int changes = undo.Count;
        var original = CurrentPlace();
        var previousSize = ClientSize;
        var layout = (assetSpacing, lastGridSize, lastListSize, hasBrowserZoom, assetTree, folderFraction, assetsRatio, browserSort, descending, folderOffset);
        var pins = browserPins.ToList();

        void Paint()
        {
            using var shot = new Bitmap(bottom.Width, bottom.Height);
            bottom.DrawToBitmap(shot, bottom.ClientRectangle);
        }
        Hit Find(string name)
        {
            Paint();
            return bottom.Targets.LastOrDefault(h => h.Tip == name && h.Click != null)
                ?? throw new InvalidDataException("Controle ausente no Projeto / " + name);
        }
        void Click(string label)
        {
            var r = Find(label).Area;
            bottom.Exercise(new Point(r.X + r.Width / 2, r.Y + r.Height / 2));
        }
        void Capture(string file)
        {
            DrawFrame(); Paint(); WindowShot(file);
        }
        try
        {
            assetTree = true; assetsRatio = .40f; LayoutEditor();
            ShowFolder("materials");
            assetFilter.Text = "tipo:Material ceramica";
            var one = VisibleProjectItems().Single();
            check(one.Label == "Material_Cerâmica" && one.Kind == "materials", "Projeto encontra materiais sem acentos e aceita tipo em português");
            assetFilter.Text = "t:AudioClip";
            check(VisibleProjectItems().SequenceEqual(Entries("audio")) && ActiveQuery.Types.SetEquals(["audio"]),
                "Filtro t:AudioClip restringe a pesquisa a clipes");
            assetFilter.Text = "t:TipoInexistente";
            check(VisibleProjectItems().Count == 0, "Um tipo inexistente não retorna itens sem relação");
            Click("Sem resultados   ·   Limpar busca");
            assetFilter.Text = "Giro";
            check(VisibleProjectItems().Count == 0 && folder == "materials", "Buscar em uma pasta respeita o escopo ativo");
            ScopeBrowser(true);
            var rotation = VisibleProjectItems();
            check(rotation.Count == 2 && rotation.Any(e => e.Label == "Giro.cs" && e.Kind == "scripts")
                && rotation.Any(e => e.Label == "Giro e inércia" && e.Kind == "lessons"),
                "A busca em Assets atravessa as pastas e inclui o tutorial de torque");
            ShowFolder("materials");
            assetFilter.Text = "t:Texture2D t:Script";
            var hits = VisibleProjectItems();
            check(hits.Count == 5 && hits.Count(e => e.Kind == "textures") == 3, "Busca combina tipos e inclui as texturas do projeto");
            Click("Salvar nos favoritos");
            string favorite = browserPins[0].Name;
            var query = BrowserAddress;
            ReadBrowserPins();
            check(browserPins.Count == pins.Count + 1 && browserPins[0].Location == query,
                "Favorito de pesquisa persiste apenas nas preferências do projeto");
            ShowFolder("scripts");
            Click(favorite);
            check(BrowserAddress == query && VisibleProjectItems().Count == 5, "Abrir favorito restaura a pasta e os termos");
            Click("Voltar   Alt + ←");
            check(folder == "scripts" && assetFilter.Text == "", "Voltar recupera a pasta anterior");
            Click("Avançar   Alt + →");
            check(BrowserAddress == query, "Avançar recupera os filtros da pesquisa");
            SetProjectSort(BrowserSort.Name, false);
            var names = VisibleProjectItems().Select(e => e.Label).ToArray();
            SetProjectSort(BrowserSort.Name, true);
            check(VisibleProjectItems().Select(e => e.Label).SequenceEqual(names.Reverse()), "Ordenação de nomes nos dois sentidos");
            SetProjectSort(BrowserSort.Type, false);
            Click("Exibir em grade");
            Paint();
            check(ProjectLayout().Tiles && thumbs.Count >= 3, "A grade produz miniaturas para as texturas visíveis");
            assetFilter.Text = "t:Material t:Texture2D t:Script";
            Click("Material_Lua");
            check(CurrentMaterial?.S("name") == "Material_Lua", "Uma célula da grade seleciona o material no Inspetor");
            Capture("editor-projeto-grade");
            Click("Exibir em lista");
            check(!ProjectLayout().Tiles && selectedAsset == materialId, "Mudar para lista conserva o material selecionado");
            assetFilter.Text = "t:Material t:Texture2D";
            ShowTab(2); assetFilter.Text = "teste do console"; ShowTab(1);
            check(assetFilter.Text == "t:Material t:Texture2D", "O filtro da biblioteca é independente da busca no Console");
            bottom.Focus();
            check(ProjectBrowserKey(Keys.End) && selectedAsset == VisibleProjectItems()[^1].Id && bottom.Offset > 0,
                "Navegação pelo teclado revela o último item mesmo fora da área visível");
            ProjectBrowserKey(Keys.Home);
            check(selectedAsset == VisibleProjectItems()[0].Id && bottom.Offset == 0, "Home revela o primeiro item da lista");
            assetFilter.Text = "t:Material";
            Click("Material_Lua");
            Capture("editor-projeto-pesquisa");
            ShowFolder("root");
            Click(favorite); Click("Remover dos favoritos");
            ReadBrowserPins();
            check(browserPins.SequenceEqual(pins), "Remover uma pesquisa preserva os demais favoritos");
            ShowFolder("root");
            assetFilter.Text = "giro.cs";
            check(VisibleProjectItems().Single().Kind == "scripts", "A raiz pesquisa por nome em todas as pastas");
            Click("Pesquisar na pasta atual");
            check(!SearchEverywhere && VisibleProjectItems().Count == folders.Length,
                "Pastas sai da busca por nome e volta à raiz");
            Click("Pesquisar em todas as pastas"); Click("Limpar busca");
            check(!SearchEverywhere, "Limpar busca cancela o escopo global mesmo sem palavras-chave");
            bottom.Focus();
            var firstFolder = VisibleProjectItems()[0].Id;
            ProjectBrowserKey(Keys.Home); ProjectBrowserKey(Keys.Enter);
            check(folder == firstFolder && ProjectBrowserKey(Keys.Alt | Keys.Left) && folder == "root",
                "Enter abre uma pasta e Alt + seta para a esquerda restaura a raiz");
            ClientSize = new(1100, 680);
            Click("Uma ou duas colunas");
            check(!assetTree && folderWidth == 0 && Find("Exibir em grade").Area.Right < bottom.Width,
                "Uma coluna utiliza a largura disponível com a janela compacta");
            SetAssetSpacing(67); SetAssetSpacing(16); SetProjectSort(BrowserSort.Type, true);
            var savedLayout = JsonNode.Parse(SerializeLayout())!.AsObject();
            RestoreBrowserLayout(new JsonObject { ["assetSpacing"] = 49 });
            check(assetTree && lastGridSize == 49 && browserSort == BrowserSort.Project && !descending,
                "Layouts antigos mantêm o tamanho da grade com os padrões de navegação");
            RestoreBrowserLayout(savedLayout);
            check(!assetTree && assetSpacing == 16 && lastGridSize == 67 && browserSort == BrowserSort.Type && descending,
                "O layout salva colunas, lista, escala da grade e direção da ordenação");
            var slider = Find("Tamanho das miniaturas").Area;
            Point Zoom(int value) => new(slider.X + 6 + value - 16, slider.Y + slider.Height / 2);
            bottom.Exercise(Zoom(24));
            string atClick = File.ReadAllText(BrowserZoomPath);
            bottom.Exercise(Zoom(24), Zoom(71), () =>
            {
                check(assetSpacing == 71 && File.ReadAllText(BrowserZoomPath) == atClick,
                    "O arrasto mostra a nova escala sem gravar cada movimento");
            });
            ShowFolder("scripts"); ShowTab(2); ShowTab(1);
            check(assetSpacing == 71 && ProjectLayout().IconSize == 71, "Trocar de pasta e aba preserva o zoom do Projeto");
            RestoreBrowserLayout(savedLayout);
            RestoreBrowserZoom();
            check(assetSpacing == 71 && lastListSize == 24 && !assetTree && browserSort == BrowserSort.Type,
                "Ao reabrir, o zoom escolhido prevalece sem alterar a árvore ou a ordenação do layout");
            Click("Exibir em lista");
            RestoreBrowserLayout(new JsonObject());
            RestoreBrowserZoom();
            check(assetSpacing == 24 && lastGridSize == 71, "A lista e a grade recuperam suas escalas independentes");
            Click("Exibir em grade");
            check(assetSpacing == 71, "Voltar à grade recupera o tamanho anterior das miniaturas");
            File.WriteAllText(BrowserZoomPath, "{");
            RestoreBrowserZoom();
            check(assetSpacing == 71, "Preferência de zoom inválida preserva o layout atual");
            File.Delete(BrowserZoomPath);
            check(project.ToJsonString() == before && undo.Count == changes, "Pesquisa, favoritos e navegação deixam o projeto e o histórico intactos");
        }
        finally
        {
            if (!browserPins.SequenceEqual(pins)) CommitBrowserPins(pins);
            (assetSpacing, lastGridSize, lastListSize, hasBrowserZoom, assetTree, folderFraction, assetsRatio, browserSort, descending, folderOffset) = layout;
            ClientSize = previousSize; LayoutEditor();
            browserPast.Clear(); browserFuture.Clear();
            RestorePlace(original); view.Focus(); DrawFrame();
        }
    }
}
