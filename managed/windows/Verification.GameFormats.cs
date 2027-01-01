// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    void VerifyGameFormats(Action<bool, string> check)
    {
        static bool Matches(Control image, Control area, int width, int height) =>
            Math.Abs(image.Width * (double)height - image.Height * (double)width) <= Math.Max(width, height) &&
            (image.Width == area.ClientSize.Width || image.Height == area.ClientSize.Height) &&
            Math.Abs(image.Left * 2 + image.Width - area.ClientSize.Width) <= 1 &&
            Math.Abs(image.Top * 2 + image.Height - area.ClientSize.Height) <= 1;
        static bool Selector(DockSurface panel)
        {
            using var image = new Bitmap(panel.Width, panel.Height);
            panel.DrawToBitmap(image, panel.ClientRectangle);
            return panel.Targets.Any(t => t.Tip == "Proporção da prévia" && t.Click != null && t.Area.Width > 90);
        }
        JsonObject LayoutData() => JsonNode.Parse(SerializeLayout())!.AsObject();
        var previous = (gameFormat, paneSplit, viewRatio, previewGame, showLessons, immersive);
        var initialBuild = (buildTarget, buildResolution);
        string original = project.ToJsonString();
        string path = Path.Combine(test!, "Perfil", "Preferencias", "FormatosJogo-" + Id() + ".json");
        try
        {
            check(Enumerable.Range(0, TargetSizes.Length).All(i =>
                ReadGameFormatLayout(new JsonObject { ["gameSize"] = i }) == LegacyGameFormat(i)) &&
                LayoutData().N("gameSize") == 5, "Layouts antigos e tamanho de referência vertical da vista Jogo");
            var reference = LayoutData();
            reference["gameSize"] = 2;
            check(ReadGameFormatLayout(reference) == gameFormat, "Restaurar referência pelas dimensões, independentemente da ordem");
            using (var menu = CreateGameFormatMenu([]))
            {
                var items = menu.Items.OfType<ToolStripMenuItem>().ToList();
                var subitems = items.Where(item => item.HasDropDownItems).SelectMany(item => item.DropDownItems.OfType<ToolStripMenuItem>()).ToList();
                check(Selector(gamebar) && TargetSizes.Skip(1).All(t => subitems.Any(item => ReferenceFormat(t).Equals(item.Tag))) &&
                    AspectFormats.All(f => items.Any(item => f.Equals(item.Tag))), "Menu da vista Jogo preserva todos os tamanhos e oferece proporções");
                items.Single(item => item.Tag is GameFormat { Kind: "ratio", Width: 4, Height: 3 }).PerformClick();
                check(Matches(view, host, 4, 3) && ReadGameFormatLayout(LayoutData()) == gameFormat, "Prévia em 4:3 centralizada e salva no layout");
                items.Single(item => FreeFormat.Equals(item.Tag)).PerformClick();
                check(view.Bounds == host.ClientRectangle && ReadGameFormatLayout(LayoutData()) == FreeFormat,
                    "Ajuste livre ocupa integralmente a vista Jogo");
            }
            var tablet = new GameFormat("custom", "Tablet", 1536, 2048);
            var phone = new GameFormat("custom", "Celular & HUD", 1080, 2400);
            SaveGameFormat(path, tablet);
            using (var dialog = new GameFormatDialog(ReadGameFormats(path), "", 1080, 2400, path))
            {
                var name = dialog.Controls.OfType<TextBox>().Single(c => c.AccessibleName == "Nome");
                var width = dialog.Controls.OfType<TextBox>().Single(c => c.AccessibleName == "Largura");
                var save = (Button)dialog.AcceptButton!;
                bool rejected = !save.Enabled;
                foreach (string value in new[] { "  ", "tABLET ", "Projeto", "16:9", new string('x', 33) })
                {
                    name.Text = value; rejected &= !save.Enabled;
                }
                name.Text = "  " + phone.Name + "  ";
                foreach (string value in new[] { "", "0", "-10", "9,5", "texto", "16385", "1" })
                {
                    width.Text = value; rejected &= !save.Enabled;
                }
                width.Text = "1080";
                check(rejected && save.Enabled && dialog.Choice == phone, "Validar nomes, duplicatas, limites e dimensões inteiras antes de salvar");
                SaveGameFormat(path, dialog.Choice);
            }
            var formats = ReadGameFormats(path);
            check(formats.SequenceEqual([tablet, phone]), "Formatos personalizados disponíveis ao reabrir o perfil");
            Split(PaneSplit.Columns); ViewTab(false);
            check(Selector(secondTabs) && secondView.Bounds == secondHost.ClientRectangle && view.Bounds == host.ClientRectangle,
                "Ajuste livre e seletor de proporção também na vista secundária");
            using (var menu = CreateGameFormatMenu(formats))
                menu.Items.OfType<ToolStripMenuItem>().Where(i => i.HasDropDownItems)
                    .SelectMany(i => i.DropDownItems.OfType<ToolStripMenuItem>()).Single(i => phone.Equals(i.Tag)).PerformClick();
            DrawFrame();
            check(Matches(secondView, secondHost, 9, 20) && view.Bounds == host.ClientRectangle && secondGpu?.Width == secondView.Width,
                "Prévia personalizada na segunda câmera sem alterar o espaço da Cena");
            WindowShot("editor-jogo-formatos");
            var layout = LayoutData();
            SaveGameFormat(path, tablet, remove: true);
            check(ReadGameFormats(path).Single() == phone && ReadGameFormatLayout(layout) == phone, "Remover outro formato preserva a seleção do layout");
            SaveGameFormat(path, phone, remove: true);
            Split(PaneSplit.Rows); ViewTab(true); ChooseGameSize(0);
            RestoreGameFormat(layout); LayoutEditor();
            check(gameFormat == phone && ReadGameFormats(path).Count == 0 && Matches(view, host, 9, 20) &&
                secondView.Bounds == secondHost.ClientRectangle, "Layout restaura formato removido sem recriá-lo no perfil e mantém Cena em linhas");
            layout["gameFormat"]!["height"] = 0;
            check(ReadGameFormatLayout(layout) == ProjectFormat, "Formato inválido no layout volta à proporção do projeto");
            check(original == project.ToJsonString() && initialBuild == (buildTarget, buildResolution),
                "Trocar proporções mantém o projeto e o perfil de compilação intactos");
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
            if (previous.paneSplit == PaneSplit.Single) DisposeSecondView();
            (gameFormat, paneSplit, viewRatio, previewGame, showLessons, immersive) = previous;
            LayoutEditor(); tools.Invalidate(); gamebar.Invalidate(); secondTabs.Invalidate();
        }
    }
}
