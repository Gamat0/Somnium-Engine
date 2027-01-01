// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    void VerifySceneReferences(Action<bool, string> check)
    {
        LoadProject(Read(Library("prism.somnium")));
        var material = Entries("materials").Single(f => f.Label == "Material_Dourado");
        SelectFile(material);
        var target = SelectedUsageTarget()!;
        var items = UsageItems(target);
        var prior = (selected, materialId, undo.Count, project.ToJsonString());
        check(target.Id == material.Id && items.Count == 7 && items.All(i => i.Entity?["mesh"].S("material") == material.Id),
            "Sete objetos do Prisma usam o material Dourado");
        check(SearchIndex().Single(i => i.Id == "cmd/references").Keywords.Contains(material.Label),
            "A busca rápida oferece as referências do item escolhido no Projeto");
        using (var dialog = new SearchWindow(this, items, title: "Referências na cena", usage: target))
        {
            dialog.Show(this);
            using var image = new Bitmap(dialog.panel.Width, dialog.panel.Height);
            dialog.panel.DrawToBitmap(image, dialog.panel.ClientRectangle);
            image.Save(Path.Combine(test!, "editor-usos.png"), ImageFormat.Png);
            dialog.query.Text = "t:MeshRenderer tampa";
            dialog.Navigate(Keys.Tab);
            check(dialog.results.Count == 3 && dialog.results.All(item => item.Type == "Material"),
                "O filtro de referências combina tipo de componente e nome");
            dialog.query.Text = "sem_resultados";
            dialog.Navigate(Keys.Shift | Keys.Enter);
            check(dialog.DialogResult != DialogResult.OK && !dialog.SelectMatches, "Lista vazia preserva a seleção anterior");
            dialog.Navigate(Keys.Escape);
            check(prior == (selected, materialId, undo.Count, project.ToJsonString()), "Cancelar referências preserva seleção, material e cena");
        }
        using (var dialog = new SearchWindow(this, items, title: "Referências na cena", usage: target))
        {
            dialog.Show(this); dialog.query.Text = "Tampa";
            var matched = dialog.results.Select(i => i.Entity.S("id")).ToArray();
            foreach (var item in dialog.results) folded.Add(item.Entity.S("parent"));
            search.Text = "câmera";
            dialog.Navigate(Keys.Shift | Keys.Enter); ApplyUsageResult(dialog);
            check(dialog.SelectMatches && selection.SetEquals(matched) && search.Text == "" &&
                matched.All(id => hierarchy.Any(row => row.obj.S("id") == id)),
                "Selecionar os resultados abre todos os seus ramos sem selecionar outros objetos");
            check(undo.Count == prior.Count && project.ToJsonString() == prior.Item4,
                "A busca e a seleção em grupo deixam intactos o conteúdo e a pilha de desfazer");
        }
        var block = scene.Objects("entities").Single(n => n.S("name") == "01_Bloco_Verde");
        PickEntity(block.S("id"));
        var linked = SelectedUsageTarget()!;
        var children = UsageItems(linked);
        check(linked.Kind == "entities" && children.Any(c => c.Entity.S("parent") == block.S("id") && c.Type == "Filho"),
            "As referências a um objeto distinguem os filhos diretos");
        using (var dialog = new SearchWindow(this, children, title: "Referências na cena", usage: linked))
        {
            dialog.Show(this); dialog.query.Text = "Filho";
            dialog.Navigate(Keys.Control | Keys.Enter); ApplyUsageResult(dialog);
            check(dialog.Reveal && ActiveEntity.S("name") == "Tampa iluminada" && ActiveEntity.S("parent") == block.S("id"),
                "Ctrl+Enter revela o objeto cujo vínculo corresponde à busca");
        }

        // Os identificadores repetem-se de propósito em coleções diferentes.
        var probe = JsonNode.Parse("""
        {"name":"ref","tag":"ref","parent":"ref","prefab":"ref","mesh":{"material":"ref","asset":"modelo","shape":"model","normalMap":"ref"},
         "camera":{"follow":"ref","volumeAnchor":"ref","cameraStack":["ref"]},"collider":{"joint":{"target":"ref"}},
         "agent":{"target":"ref"},"ui":{"asset":"ref"},"sound":{"asset":"ref"},
         "components":[{"script":"ref","values":{"legenda":"ref"}}],
         "logic":{"nodes":[{"kind":"action","action":"spawn","target":"ref"}]},
         "rules":[{"action":"scene","target":"ref"},{"action":"disable","target":"ref"}]}
        """)!.AsObject();
        string[] Links(string kind, string id = "ref") => UsageLinks(probe, new(kind, id, "", ""), ["ref"]).ToArray();
        check(Links("entities").SequenceEqual(["Filho", "Agente", "Junta", "Seguir", "Âncora de volumes", "Pilha de câmeras", "Ação"]),
            "Alvos, juntas, câmeras e ações usam IDs sem promover texto livre a referência");
        probe["components"]![0]!["events"] = JsonNode.Parse("""
        {"aoMudar":[{"target":"ref","mode":"string","argument":"ref"},
        {"target":"outro","mode":"GameObject","argument":"ref"}]}
        """);
        check(Links("entities").Skip(7).SequenceEqual(["Evento C# · aoMudar", "Argumento C# · aoMudar"]),
            "Apenas os alvos e argumentos GameObject contam como referências de eventos");
        check(Links("prefabs").SequenceEqual(["Instância", "Criação"]) && Links("scenes").SequenceEqual(["Troca de cena"]),
            "Distinguir uma instância, a criação por lógica visual e a troca de cena");
        check(Links("textures").SequenceEqual(["Malha", "Material", "Interface"]) && Links("models", "modelo").SequenceEqual(["Modelo"])
            && Links("scripts").SequenceEqual(["Script C#"]) && Links("audio").SequenceEqual(["Som"]),
            "Referências em mapas da malha, material compartilhado, interface, modelos, scripts e áudio");
        check(UsageItems(new("materials", "inexistente", material.Label, material.Symbol)).Count == 0,
            "Um nome idêntico não substitui um identificador ausente");
    }
}
