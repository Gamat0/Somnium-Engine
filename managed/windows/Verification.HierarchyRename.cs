// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    void VerifyHierarchyRename(Action<bool, string> check)
    {
        LoadProject(Read(Library("space.somnium")));
        string Make(string name, string parent = "", bool locked = false)
        {
            var obj = Catalog["entity"]!.DeepClone().AsObject();
            string id = Id();
            obj["id"] = id; obj["name"] = name; obj["parent"] = parent; obj["locked"] = locked;
            scene.A("entities").Add(obj);
            return id;
        }
        string group = Make("Passarela");
        string post = Make("Poste central");
        string lamp = Make("Luz da entrada", group);
        string fixedLamp = Make("Luz de emergência", group, true);
        string arch = Make("Luz do arco", group);
        string pier = Make("Luz do cais", group);
        Make("Farol_01", group);
        SetSelectionOnly(post);
        selection.UnionWith([pier, arch, fixedLamp, lamp]);
        RefreshEditor();
        string initial = project.ToJsonString();
        int history = undo.Count;
        var batch = HierarchyRenameTargets();
        check(batch.Items.Select(i => i.Id).SequenceEqual([lamp, fixedLamp, arch, pier, post]),
            "Renomear na ordem da árvore, independente da ordem de seleção e criação");
        var pattern = new HierarchyRenamePattern("Farol", null, "", "", "", true, 1, 2, "_");
        var preview = batch.Preview(pattern);
        check(preview.Ready && preview.Duplicates == 1 && preview.States[0] == "Repetido" &&
            preview.States[1] == "Bloqueado" && preview.Names[2] == "Farol_02",
            "Alertar sobre irmão fora da seleção e numerar sem contar bloqueados");
        check(batch.Preview(pattern with { Numbered = false }).Duplicates == 3,
            "Alertar sobre nomes repetidos apenas no mesmo ramo");
        check(batch.Preview(pattern with { Base = new string('a', 253) }).Ready &&
            !batch.Preview(pattern with { Base = new string('a', 254) }).Ready &&
            !batch.Preview(pattern with { Base = "   ", Numbered = false }).Ready &&
            !batch.Preview(pattern with { Find = "Luz", Replacement = new string('b', 256) }).Ready,
            "Validar comprimento final, espaços em branco e expansão de substituições");
        using var dialog = new HierarchyRenameDialog(batch)
        {
            StartPosition = FormStartPosition.Manual, Location = new Point(-16000, -16000),
            FormBorderStyle = FormBorderStyle.None
        };
        dialog.Show(this);
        TextBox Field(string name) => dialog.Controls.OfType<TextBox>().Single(c => c.AccessibleName == name);
        var apply = (Button)dialog.AcceptButton!;
        bool idle = !apply.Enabled;
        dialog.Controls.OfType<RadioButton>().Single(c => c.Text == "Substituir texto").Checked = true;
        bool missing = !apply.Enabled;
        Field("Procurar").Text = "Luz"; Field("Substituir por").Text = "Lanterna";
        check(idle && missing && apply.Enabled && dialog.Preview.Changed == 3 &&
            dialog.Preview.Names[0] == "Lanterna da entrada" && dialog.Preview.Names[4] == "Poste central",
            "Substituir texto na prévia e evitar mudanças vazias");
        dialog.Controls.OfType<RadioButton>().Single(c => c.Text == "Nome base").Checked = true;
        Field("Nome base").Text = "Lanterna"; Field("Prefixo").Text = "Cais_"; Field("Sufixo").Text = "_Azul";
        dialog.Controls.OfType<CheckBox>().Single().Checked = true;
        Field("Início").Text = "-1";
        bool invalid = !apply.Enabled;
        Field("Início").Text = "8"; Field("Dígitos").Text = "0";
        invalid &= !apply.Enabled;
        Field("Dígitos").Text = "3";
        preview = dialog.Preview;
        check(invalid && apply.Enabled && preview.Changed == 4 &&
            preview.Names.SequenceEqual(["Cais_Lanterna_Azul_008", "Luz de emergência", "Cais_Lanterna_Azul_009",
                "Cais_Lanterna_Azul_010", "Cais_Lanterna_Azul_011"]),
            "Validar opções e combinar prefixo, nome, sufixo e numeração na prévia");
        dialog.Controls.OfType<DataGridView>().Single().ClearSelection();
        dialog.Refresh();
        using var shot = new Bitmap(dialog.Width, dialog.Height);
        dialog.DrawToBitmap(shot, dialog.ClientRectangle);
        shot.Save(Path.Combine(test!, "editor-renomear-lote.png"), ImageFormat.Png);
        ((Button)dialog.CancelButton!).PerformClick(); dialog.Hide();
        check(dialog.DialogResult == DialogResult.Cancel && project.ToJsonString() == initial && undo.Count == history,
            "Cancelar a renomeação mantém o documento e o histórico intactos");
        var current = scene.Item("entities", post)!;
        current["locked"] = true;
        bool refused = !ApplyHierarchyRename(batch, preview);
        current["locked"] = false;
        check(refused && project.ToJsonString() == initial && undo.Count == history,
            "Recusar o lote inteiro se a proteção mudar durante a prévia");
        bool applied = ApplyHierarchyRename(batch, preview);
        check(applied && undo.Count == history + 1 && selection.Count == 5 && selected == post &&
            batch.Items.Select(item => item.Object.S("name")).SequenceEqual(preview.Names),
            "Aplicar os nomes exibidos sem trocar IDs, seleção ou objeto ativo");
        string changed = project.ToJsonString();
        History(false);
        bool restored = project.ToJsonString() == initial;
        History(true);
        check(restored && project.ToJsonString() == changed, "Desfazer e refazer todo o lote em uma etapa");
    }
}
