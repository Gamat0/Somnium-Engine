// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    void AddScreenPass(JsonObject obj, string? materialId = null)
    {
        if (!CanEdit || obj.Root != project || !CameraStackEdit.Base(obj) || obj["camera"] is not JsonObject camera ||
            camera.A("screenPasses").Count >= CameraStackEdit.PassLimit) return;
        if (materialId != null)
        {
            if (project.Item("materials", materialId)?["graph"] == null) return;
            Change(() => CameraStackEdit.AddPass(camera, materialId));
            return;
        }
        if (project.A("materials").Count >= 1000) { Log("O projeto já tem 1.000 materiais.", true); return; }
        var names = project.Objects("materials").Select(m => m.S("name")).ToHashSet(StringComparer.OrdinalIgnoreCase);
        string name = "Tons de cinza";
        for (int i = 2; names.Contains(name); i++) name = "Tons de cinza " + i;
        var material = new JsonObject { ["id"] = Id(), ["name"] = name };
        CopySurface(material, Catalog["defaults"]!["mesh"]!.AsObject());
        material["graph"] = GraphModel.Preset("gray");
        Change(() =>
        {
            project["materials"] ??= new JsonArray();
            project.A("materials").Add(material);
            camera["postProcessing"] = true;
            CameraStackEdit.AddPass(camera, material.S("id"));
        });
        Log("Passe adicionado. Edite o grafo de “" + name + "” na biblioteca de materiais.");
    }

    void ScreenPassRows(Rows ui, JsonObject obj, JsonObject camera)
    {
        var passes = camera.Objects("screenPasses").ToArray();
        var graphs = project.Objects("materials").Where(m => m["graph"] != null).ToArray();
        void Choose(Action<string> set)
        {
            if (graphs.Length == 0) { Log("Crie ou edite um material com grafo na biblioteca."); return; }
            MenuAt(graphs.Select(m => (m.S("name"), (Action)(() => set(m.S("id"))))));
        }
        for (int i = 0; i < passes.Length; i++)
        {
            int index = i;
            var pass = passes[index];
            var material = project.Item("materials", pass.S("material"));
            void Edit(string key, JsonNode value)
            {
                if (pass.Root == project && !JsonNode.DeepEquals(pass[key], value)) Change(() => pass[key] = value);
            }
            void Move(int by)
            {
                if (pass.Root == project) Change(() => CameraStackEdit.MoveOrRemovePass(camera, index, by));
            }
            ui.CameraItem(index + 1, material.S("name", "Material ausente"), () => Choose(id => Edit("material", id)),
                index == 0 ? null : () => Move(-1), index == passes.Length - 1 ? null : () => Move(1), () => Move(0), true);
            string warning = CameraStackEdit.PassWarning(material);
            if (warning != "") ui.Notice(warning);
            ui.Toggle("Passe ativo", pass.B("enabled", true), () => Edit("enabled", !pass.B("enabled", true)));
            ui.ScaleAt(ui.CaptionRow("Força"), "Força do passe " + (index + 1), pass.N("intensity", 1),
                0, 1, n => Edit("intensity", n));
            ui.Y += 4;
        }
        if (passes.Length >= CameraStackEdit.PassLimit) return;
        if (graphs.Length > 0)
            ui.Button("Adicionar passe de tela…", () => Choose(id => AddScreenPass(obj, id)), "plus");
        ui.Button("Criar passe em tons de cinza", () => AddScreenPass(obj), "material");
    }
}
