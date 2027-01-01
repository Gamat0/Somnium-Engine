// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    // Os mesmos caminhos, tipos e miniaturas da busca global. Nesta janela a
    // seleção é provisória até Enter, duplo clique ou o botão de confirmação.
    List<SearchEntry> ReferenceItems(string folder, Action<string> apply, string emptyLabel, Action? extra = null)
    {
        bool objects = folder == "entities";
        var group = objects ? SearchGroup.Hierarchy : SearchGroup.Project;
        var choices = new List<SearchEntry>();
        if (emptyLabel != "")
            choices.Add(new(group, "", emptyLabel, "clear", "Sem referência", "Remover vínculo", "limpar desvincular nenhum",
                "Desvincular", () => apply("")));
        var source = objects ? SceneSearchItems() : Entries(folder).Select(AssetSearchItem);
        foreach (var row in source)
        {
            string key = objects ? row.Entity.S("id") : row.File!.Id;
            choices.Add(row with { Id = key, Open = () => apply(key), Verb = "Selecionar", Reveal = null });
        }
        if (extra != null)
        {
            bool material = folder == "materials";
            string text = material ? "Criar a partir da seleção…" : "Importar arquivo…";
            choices.Add(new(group, "action/new", material ? "Novo material…" : "Importar…", "plus",
                "Recursos", text, "", material ? "Criar" : "Importar", extra));
        }
        return choices;
    }
    void PickReference(string folder, string current, string title, Action<string> set, string empty = "Nenhum", Action? extra = null)
    {
        if (!CanEdit) return;
        var origin = project;
        var options = ReferenceItems(folder, key => { if (key != current) set(key); }, empty, extra);
        using var picker = new SearchWindow(this, options, current, "Selecionar   /   " + title);
        if (picker.ShowDialog(this) == DialogResult.OK && CanEdit && project == origin) picker.Choice?.Open();
    }
    void AssetReference(string type, string current, Action<string> set)
    {
        string folder = type switch { "audio" => "audio", "model" => "models", _ => "textures" };
        PickReference(folder, current, FolderName(folder), set, "Nenhum", ImportFile);
    }
    void ObjectReference(string current, Action<string> set, string empty = "Nenhum") =>
        PickReference("entities", current, "GameObject", set, empty);

    void MeshReference(JsonObject obj)
    {
        var mesh = obj["mesh"]!.AsObject();
        string current = mesh.S("material");
        var targets = InspectedGroup(obj).Select(e => e["mesh"]).OfType<JsonObject>().Where(SupportsMaterial).ToList();
        if (targets.Any(m => m.S("material") != current)) current = "mixed";
        PickReference("materials", current, "Material", key =>
        {
            if (key == "")
            {
                if (targets.Any(m => m.S("material") != ""))
                    Change(() => { foreach (var target in targets) target.Remove("material"); });
            }
            else if (project.Item("materials", key) is { } material)
                Change(() => { foreach (var target in targets) BindSurface(target, material); });
        }, "Local · manter aparência", obj == ActiveEntity ? NewMaterial : null);
    }
}
