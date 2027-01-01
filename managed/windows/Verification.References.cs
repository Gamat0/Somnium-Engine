// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    void VerifyReferencePicker(Action<bool, string> check)
    {
        LoadProject(Read(Library("prism.somnium")));
        var same = scene.Objects("entities").Where(obj => obj.S("name") == "Tampa iluminada").ToArray();
        check(same.Length > 1, "Cena de prova contém objetos de mesmo nome em ramos diferentes");
        string chosen = same[1].S("id");
        PickEntity(same[0].S("id"));
        var previous = (selected, materialId, undo.Count, project.ToJsonString());
        var options = ReferenceItems("entities", key => chosen = key, "Nenhum");
        using (var dialog = new SearchWindow(this, options, chosen, "Selecionar   /   GameObject"))
        {
            dialog.Show(this);
            check(dialog.results[dialog.index].Id == chosen, "Seletor de referências abre no objeto atual");
            dialog.query.Text = "t:MeshRenderer tampa";
            check(dialog.results.Count >= 2 && dialog.results.All(o => o.Entity?["mesh"] != null) &&
                dialog.results.Select(o => o.Path).Distinct().Count() == dialog.results.Count,
                "Caminhos e filtro de componente distinguem objetos com o mesmo nome");
            using var image = new Bitmap(dialog.panel.Width, dialog.panel.Height);
            dialog.panel.DrawToBitmap(image, dialog.panel.ClientRectangle);
            image.Save(Path.Combine(test!, "editor-referencia.png"), ImageFormat.Png);
            dialog.Navigate(Keys.Down);
            dialog.Navigate(Keys.Escape);
            check(dialog.Choice == null && chosen == same[1].S("id") &&
                (selected, materialId, undo.Count, project.ToJsonString()) == previous,
                "Cancelar a busca deixa a seleção e o valor do campo intactos");
        }
        using (var dialog = new SearchWindow(this, options, chosen, "Selecionar   /   GameObject"))
        {
            dialog.Show(this);
            dialog.query.Text = "Tampa 01_Bloco_Verde";
            check(dialog.results.Count == 1 && dialog.results[0].Entity == same[0], "Buscar referência por nome e caminho do pai");
            dialog.Navigate(Keys.Enter);
            check(chosen == same[1].S("id") && dialog.Choice != null, "Enter confirma uma referência sem antecipar a escrita");
            dialog.Choice!.Open();
            check(chosen == same[0].S("id"), "Atribuir pelo identificador do objeto certo");
            options[0].Open();
            check(chosen == "", "Remover vínculo de objeto pelo item Nenhum");
        }
        foreach (string folder in new[] { "materials", "textures", "audio", "models" })
        {
            var choices = ReferenceItems(folder, _ => { }, "Nenhum", () => { });
            check(choices.Count == Entries(folder).Count() + 2 && choices.Skip(1).SkipLast(1).All(o =>
                o.File?.Kind == folder && o.Reveal == null) && choices[0].Id == "" && choices[^1].Id == "action/new",
                "Referências limitadas ao tipo compatível com o campo de " + FolderName(folder));
        }
        var target = scene.Objects("entities").Single(x => x.S("name") == "01_Bloco_Verde");
        PickEntity(target.S("id"));
        var before = target["mesh"]!.ToJsonString();
        var samples = ReferenceItems("materials", ApplyMaterial, "Local");
        using (var dialog = new SearchWindow(this, samples, target["mesh"].S("material"), "Selecionar   /   Material"))
        {
            dialog.Show(this);
            dialog.query.Text = "material ceramica";
            dialog.Navigate(Keys.Enter);
            check(dialog.Choice?.Name == "Material_Cerâmica" && target["mesh"]!.ToJsonString() == before,
                "Prévia do material preserva a malha até a confirmação");
            dialog.Choice!.Open();
            check(target["mesh"].S("material") == dialog.Choice.Id && undo.Count == 1,
                "A escolha de um material gera uma única alteração");
            History(false);
            check(ActiveEntity!["mesh"]!.ToJsonString() == before, "Desfazer o material recupera a aparência anterior");
        }
    }
}
