// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    sealed partial class LayoutPicker
    {
        internal void VerifyPicker(Action<bool, string> check, string folder)
        {
            void Key(Keys keys)
            {
                Message msg = default; Expect(ProcessCmdKey(ref msg, keys), "Tecla de layout " + keys);
            }
            void Capture(string name)
            {
                using var shot = new Bitmap(panel.Width, panel.Height);
                panel.DrawToBitmap(shot, panel.ClientRectangle);
                shot.Save(Path.Combine(folder, name + ".png"), ImageFormat.Png);
            }
            Key(Keys.Control | Keys.N);
            input.Text = "Compacto"; Key(Keys.Enter);
            check(Naming && notice != "" && items.Count == LayoutNames.Length, "Layout salvo não pode substituir um modelo de fábrica");
            input.Text = "Celular e cena"; Key(Keys.Enter);
            check(Custom && Current.Name == "Celular e cena" && !input.Visible, "Salvar um layout com nome e selecionar a cópia");
            Key(Keys.F2); input.Text = "Cena para celular"; Key(Keys.Enter);
            Key(Keys.Control | Keys.D);
            check(store!.Current.Startup == Current.Id && Current.Name == "Cena para celular",
                "Renomear e marcar o layout inicial sem depender da posição na lista");
            Capture("editor-layouts");
            Key(Keys.Delete); Key(Keys.Escape);
            check(Custom && Current.Id == store.Current.Startup, "Cancelar remoção conserva o layout inicial");
            Key(Keys.Home); Key(Keys.Delete);
            check(!Custom && editing == Operation.Browse, "Modelos de fábrica não podem ser removidos");
            Key(Keys.End); Key(Keys.Enter);
        }
    }

    void VerifyLayoutLibrary(Action<bool, string> check)
    {
        var original = JsonNode.Parse(SerializeLayout())!.AsObject();
        string before = project.ToJsonString();
        string path = Path.Combine(test!, "Perfil", "Preferencias", "Layouts-" + Id() + ".json");
        try
        {
            ApplyLayout(2); viewRatio = .56f; assetSpacing = lastGridSize = 53;
            gridVisible = false; localAxes = true;
            ChooseGameFormat(new("custom", "Celular", 1080, 2400));
            var initial = new LayoutStore(path); var other = new LayoutStore(path);
            using var chooser = new LayoutPicker(this, initial);
            chooser.Show(this); chooser.VerifyPicker(check, test!);
            check(chooser.AfterClose != null, "Selecionar com Enter agenda a aplicação do layout");
            ApplyLayout(0); ChooseGameSize(0);
            gridVisible = true; localAxes = false;
            chooser.AfterClose!();
            check(paneSplit == PaneSplit.Columns && !showLessons && Math.Abs(viewRatio - .56) < .001 && !gridVisible
                && localAxes && assetSpacing == 53 && gameFormat.Name == "Celular" && gameFormat.Height == 2400,
                "Layout local restaura divisão, grade, eixos, tamanho de miniaturas e proporção do jogo");
            var disk = new LayoutStore(path);
            var stored = disk.Current.Items.Single();
            check(stored.Name == "Cena para celular" && disk.Current.Startup == stored.Id, "Perfil persistente reaberto pelo ID");
            bool refused = false;
            try { other.Write("", "Outro perfil", original); }
            catch (InvalidDataException) { refused = true; }
            check(refused && ReadLayouts(path).Items.Single().Id == stored.Id,
                "Outra janela não pode apagar layouts salvos após a abertura do menu");
            disk.Write(stored.Id, stored.Name, original);
            UseLayout(ReadLayouts(path).Items.Single());
            check(JsonNode.DeepEquals(JsonNode.Parse(SerializeLayout()), original), "Atualizar o layout preserva o nome e troca sua disposição");
            disk.Delete(stored.Id);
            check(ReadLayouts(path) is { Items.Count: 0, Startup: "" }, "Remover o layout inicial volta ao padrão");
            disk.SetStartup("preset2");
            check(ReadLayouts(path).Startup == "preset2", "Os layouts de fábrica também podem ser escolhidos ao iniciar");
            File.WriteAllText(path, "{\"version\":1,\"items\":null}");
            bool invalid = false;
            try { ReadLayouts(path); }
            catch (InvalidDataException) { invalid = true; }
            check(invalid && File.ReadAllText(path).Contains("null"), "Perfil de layouts danificado é preservado");
            check(project.ToJsonString() == before, "Biblioteca local de layouts não grava preferências no jogo");
        }
        finally
        {
            ApplyLayoutData(original);
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
