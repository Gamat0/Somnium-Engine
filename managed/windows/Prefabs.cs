// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    JsonObject? PrefabRoot => PrefabOperations.Owner(scene, ActiveEntity);
    string SelectedPrefabId => PrefabRoot.S("prefab");

    void PrefabAssetMenu(string id)
    {
        if (busy || game != null) return;
        MenuAt([
            ("Abrir no modo de prefab…", () => OpenPrefabStage(id)),
            ("Instanciar na cena", () => InstantiatePrefab(id)),
            ("Localizar instâncias", () => LocatePrefabInstances(id)),
            (UsageMenuLabel, () => ShowSceneUses("prefabs", id)),
            ("Atualizar todas as instâncias", () => UpdatePrefabInstances(id)),
            ("Renomear prefab…", () => RenamePrefab(id)),
            ("Excluir prefab…", () => DeletePrefab(id)),
        ]);
    }

    void PrefabMenu()
    {
        if (busy || game != null) return;
        var root = PrefabRoot;
        string id = root.S("prefab");
        var items = new List<(string, Action)>();
        if (root != null)
        {
            items.Add(("Editar prefab isoladamente…", () => OpenPrefabStage(id)));
            items.Add(("Selecionar raiz da instância", () => PickEntity(root.S("id"))));
            items.Add(("Comparar com o prefab", ReviewPrefab));
            items.Add(("Aplicar ao prefab…", ApplyPrefab));
            items.Add(("Reverter instância…", RevertPrefab));
            items.Add(("Atualizar todas as instâncias…", () => UpdatePrefabInstances(id)));
            items.Add(("Localizar instâncias", () => LocatePrefabInstances(id)));
            items.Add(("Criar variante independente…", CreatePrefab));
            items.Add(("Desvincular instância", UnlinkPrefab));
        }
        else if (ActiveEntity != null) items.Add(("Criar prefab…", CreatePrefab));
        if (project.A("prefabs").Count > 0) items.Add(("Abrir prefab…", () =>
            MenuAt(project.Objects("prefabs").OrderBy(p => p.S("name")).Select(p =>
                (p.S("name"), (Action)(() => OpenPrefabStage(p.S("id"))))))));
        foreach (var file in project.Objects("prefabs").OrderBy(p => p.S("name")))
            items.Add(("Instanciar   /   " + file.S("name"), () => InstantiatePrefab(file.S("id"))));
        if (items.Count != 0) MenuAt(items);
        else Log("Selecione um objeto na hierarquia para criar o primeiro prefab.");
    }

    void ReviewPrefab()
    {
        if (game != null || busy || PrefabRoot is not { } root) return;
        try
        {
            var plan = new PrefabOperations(project, scene.S("id"), ScriptFieldKind);
            plan.Restore(root.S("prefab"), root.S("id"));
            if (plan.Differences.Count == 0)
            {
                Log("Esta instância corresponde ao modelo. A posição e o nome da raiz são locais.");
                return;
            }
            using var dialog = new Form
            {
                Text = "Alterações locais   /   " + root.S("name"),
                StartPosition = FormStartPosition.CenterParent,
                ShowInTaskbar = false,
                BackColor = Hex("#383838"),
                ForeColor = Hex("#d2d2d2"),
                Font = Face(12.5f),
                ClientSize = new Size(560, 340),
                MinimumSize = new Size(470, 250)
            };
            var title = $"{plan.Modified} alterados     {plan.Added} ausentes     {plan.Removed} somente na cena";
            dialog.Add(Caption(title, 530, 26, dialog.ForeColor, 12.5f, true), 11, 4);
            var list = dialog.Add(new ListBox
            {
                BackColor = Hex("#292929"),
                ForeColor = dialog.ForeColor,
                BorderStyle = BorderStyle.None,
                IntegralHeight = false,
                HorizontalScrollbar = true,
                Size = new Size(536, 254),
                Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right
            }, 12, 35);
            foreach (var (_, name, details) in plan.Differences) list.Items.Add($"{name}    •    {details}");
            var select = dialog.Add(Btn("Selecionar objeto", 140, () => dialog.DialogResult = DialogResult.OK, true), 296, 299);
            var close = dialog.Add(Btn("Fechar", 100, () => dialog.DialogResult = DialogResult.Cancel), 448, 299);
            select.Anchor = close.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            list.SelectedIndexChanged += (_, _) => select.Enabled = list.SelectedIndex >= 0 && plan.Differences[list.SelectedIndex].Id.Length > 0;
            list.DoubleClick += (_, _) => select.PerformClick();
            dialog.CancelButton = close;
            dialog.AcceptButton = select;
            list.SelectedIndex = 0;
            if (dialog.ShowDialog(this) == DialogResult.OK) PickEntity(plan.Differences[list.SelectedIndex].Id);
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or InvalidOperationException) { Failure(ex); }
    }

    void LocatePrefabInstances(string id)
    {
        var instances = (from sc in project.Objects("scenes")
                         from node in sc.Objects("entities")
                         where node.S("prefab") == id
                         select (sc, node)).ToList();
        if (instances.Count == 0) { Log("Não há instâncias deste prefab."); return; }
        MenuAt(instances.Select(pair => (
            pair.sc.S("name") + "   /   " + pair.node.S("name"),
            (Action)(() =>
            {
                if (scene != pair.sc) SelectScene(pair.sc.S("id"), pair.node.S("id"));
                else PickEntity(pair.node.S("id"));
            }))));
    }

    // Em todas as saídas antecipadas o projeto e o histórico continuam intactos.
    void EditPrefab(string operation, Func<PrefabOperations, string?> prepare)
    {
        if (busy || game != null) return;
        try
        {
            var plan = new PrefabOperations(project, scene.S("id"), ScriptFieldKind);
            var selection = prepare(plan);
            if (selection == null) return;
            Change(() =>
            {
                project = plan.Project;
                scene = plan.Scene;
                selected = scene.Item("entities", selection) == null ? "" : selection;
            });
            Log(operation);
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or InvalidOperationException)
        {
            Failure(ex);
        }
    }

    bool ConfirmPrefab(PrefabOperations plan, string text)
    {
        var details = new List<string> { text, "" };
        if (plan.Instances > 0) details.Add($"Instâncias afetadas    {plan.Instances}");
        if (plan.Scenes > 0) details.Add($"Cenas afetadas    {plan.Scenes}");
        if (plan.Added > 0) details.Add($"Objetos adicionados    {plan.Added}");
        if (plan.Modified > 0) details.Add($"Objetos modificados    {plan.Modified}");
        if (plan.Removed > 0) details.Add($"Objetos removidos    {plan.Removed}");
        if (plan.Outside > 0) details.Add("Referências externas permanecem locais à instância.");
        if (plan.Legacy) details.Add("O modelo antigo exigiu associação por nome e ordem dos filhos.");
        return MessageBox.Show(this, string.Join(Environment.NewLine, details), "Somnium  •  Prefabs",
            MessageBoxButtons.OKCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.OK;
    }

    void CreatePrefab()
    {
        var obj = PrefabRoot ?? ActiveEntity;
        if (obj == null || game != null || busy) { Log("Selecione o objeto que será a raiz do prefab."); return; }
        bool variant = obj.S("prefab") != "";
        string hint = obj.S("name") + (variant ? " (variante)" : "");
        string name = hint;
        for (int i = 2; project.Objects("prefabs").Any(p => p.S("name").Equals(name, StringComparison.OrdinalIgnoreCase)); ++i)
            name = hint + " " + i;
        var input = Ask(this, variant ? "Criar variante independente" : "Criar prefab com os filhos", name);
        if (string.IsNullOrWhiteSpace(input)) return;
        EditPrefab("Prefab criado   ·   " + input, plan =>
        {
            plan.Capture(obj.S("id"), input);
            if (plan.Outside > 0 && !ConfirmPrefab(plan, "Criar o modelo mantendo os vínculos externos somente nesta cena?")) return null;
            return obj.S("id");
        });
    }

    void InstantiatePrefab(string id)
    {
        var root = project.Item("prefabs", id).Objects("entities").FirstOrDefault();
        string parent = root == null ? "" : CreationParent(root);
        if (parent != "" && PrefabOperations.Owner(scene, treeById.GetValueOrDefault(parent)) != null) parent = "";
        string title = parent == "" && DefaultParent != "" ? "Prefab instanciado na raiz da cena" : "Prefab instanciado";
        string? inserted = null;
        EditPrefab(title, plan => inserted = plan.Insert(id, parent));
        if (parent != "" && inserted == selected) RevealInHierarchy();
    }

    void ApplyPrefab()
    {
        if (PrefabRoot is not { } root) { Log("Selecione uma instância para aplicar as alterações."); return; }
        EditPrefab("Prefab atualizado. Use Atualizar todas as instâncias para propagar as alterações.", plan =>
        {
            plan.Capture(root.S("id"));
            return ConfirmPrefab(plan, "Aplicar esta hierarquia ao prefab? As outras instâncias conservam seus ajustes até a próxima atualização.") ? selected : null;
        });
    }

    void RevertPrefab()
    {
        if (PrefabRoot is not { } root) return;
        EditPrefab("Instância restaurada", plan =>
        {
            plan.Restore(root.S("prefab"), root.S("id"));
            return ConfirmPrefab(plan, "Descartar os ajustes locais e restaurar esta instância?") ? root.S("id") : null;
        });
    }

    void UpdatePrefabInstances(string id) =>
        EditPrefab("Todas as instâncias foram atualizadas", plan =>
        {
            plan.Restore(id);
            return ConfirmPrefab(plan, "Substituir os ajustes locais de todas as instâncias deste prefab em todas as cenas?") ? selected : null;
        });

    void UnlinkPrefab()
    {
        if (PrefabRoot is not { } root) return;
        EditPrefab("Instância desvinculada", plan => { plan.Unlink(root.S("id")); return selected; });
    }

    void RenamePrefab(string id)
    {
        if (project.Item("prefabs", id) is not { } file || game != null || busy) return;
        string? name = Ask(this, "Renomear prefab", file.S("name"));
        if (string.IsNullOrWhiteSpace(name) || name == file.S("name")) return;
        EditPrefab("Prefab renomeado", plan => { plan.Rename(id, name); return selected; });
    }

    void DeletePrefab(string id)
    {
        if (project.Item("prefabs", id) is not { } file) return;
        EditPrefab("Prefab excluído. Os objetos das cenas foram mantidos.", plan =>
        {
            plan.Delete(id);
            return ConfirmPrefab(plan, $"Excluir “{file.S("name")}” e desvincular as instâncias existentes? Os objetos permanecerão nas cenas.") ? selected : null;
        });
    }
}
