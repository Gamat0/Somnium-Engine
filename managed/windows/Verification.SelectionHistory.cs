// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    void VerifySelectionHistory(Action<bool, string> check)
    {
        LoadProject(Read(Library("prism.somnium")));
        var objects = scene.Objects("entities").Where(e => e["mesh"] != null).Take(3).ToArray();
        string a = objects[0].S("id"), b = objects[1].S("id"), c = objects[2].S("id");
        string material = CurrentMaterial.S("id"), before = project.ToJsonString();
        void Paint(bool capture = false)
        {
            using var bitmap = new Bitmap(right.Width, right.Height);
            right.DrawToBitmap(bitmap, right.ClientRectangle);
            if (capture) bitmap.Save(Path.Combine(test!, "editor-historico-inspetor.png"), ImageFormat.Png);
        }
        Hit Target(string tip) => right.Targets.Last(h => h.Tip == tip);
        void Click(string tip)
        {
            Paint();
            var r = Target(tip).Area;
            right.Exercise(new(r.Left + r.Width / 2, r.Top + r.Height / 2));
        }
        try
        {
            PickEntity(a); PickManyFromViewport([a, b], false); ChooseMaterial(material); PickEntity(c);
            int edits = undo.Count, undos = redo.Count;
            inspectorFilter.Text = "malha"; search.Text = "bloco";
            var location = BrowserAddress;
            Paint();
            check(inspections.Count == 4 && Target("Próxima seleção").Click == null &&
                Target("Seleção anterior").Area.Left >= Target("Inspetor").Area.Right &&
                Target("Histórico de seleções").Area.Right <= Target("Fixar no Inspetor").Area.Left,
                "O histórico distingue objeto, grupo e material sem sobrepor a aba ou o cadeado");
            Click("Seleção anterior");
            check(materialId == material && selectedAsset == material && selected == b && selection.SetEquals([a, b]),
                "Voltar restaura o material e o grupo de objetos selecionado naquele momento");
            Click("Seleção anterior"); Paint(true);
            check(selected == b && SelectedIds.SequenceEqual([a, b]) && CurrentMaterial == null && inspectorFilter.Text == "malha"
                && search.Text == "bloco" && BrowserAddress == location,
                "Restaurar um grupo preserva o objeto principal e os filtros do Inspetor, da Hierarquia e do Projeto");
            var options = InspectionMenu().ToList();
            check(options.Count == 4 && options.Single(o => o.Title.StartsWith('✓')).Title.Contains("2 objetos"),
                "O menu informa o tamanho do grupo e assinala a seleção atual");
            options.First().Run();
            check(selected == c && inspections.Count == 4 && inspectionIndex == 3,
                "Escolher um destino no menu move a posição sem criar entradas");
            Click("Seleção anterior"); Click("Próxima seleção"); Inspect();
            check(selected == c && inspections.Count == 4 && project.ToJsonString() == before &&
                undo.Count == edits && redo.Count == undos, "Navegar não modifica o projeto nem o histórico de edições");
            Click("Seleção anterior");
            ToggleInspectLock(); PickEntity(a); Paint();
            check(CurrentMaterial.S("id") == material && inspections.Count == 4 && Target("Seleção anterior").Click == null &&
                Target("Próxima seleção").Click == null && Target("Histórico de seleções").Click == null,
                "O cadeado suspende o histórico e preserva o material inspecionado");
            ToggleInspectLock(); PickEntity(a);
            check(InspectedObject == ActiveEntity && CurrentMaterial == null && selected == a && inspections.Count == 3 &&
                NearbyInspection(1) == null, "Uma nova seleção após voltar descarta o percurso seguinte e evita duplicatas");

            var extras = new List<JsonObject>();
            for (int i = 0; i < InspectionLimit + 2; i++)
            {
                var item = Catalog["entity"]!.DeepClone().AsObject();
                item["id"] = Id(); item["name"] = "Destino " + i;
                scene.A("entities").Add(item); extras.Add(item);
            }
            foreach (var entity in extras) PickEntity(entity.S("id"));
            check(inspections.Count == InspectionLimit && inspections[0].Primary == extras[2].S("id"),
                "Somente as 32 seleções mais recentes permanecem na memória da janela");
            scene.A("entities").Remove(extras[^2]); RefreshEditor();
            Click("Seleção anterior");
            check(selected == extras[^3].S("id"), "A navegação ignora um objeto removido");
            string first = scene.S("id");
            var second = scene.DeepClone().AsObject();
            second["id"] = Id(); project.A("scenes").Add(second);
            SelectScene(second.S("id"), a);
            check(inspections.Count == 1 && NearbyInspection(-1) == null && selected == a,
                "Cenas com objetos de mesmo identificador não compartilham o histórico");
            PickEntity(b); SelectScene(first, a); PickEntity(b);
            LoadProject(project.DeepClone().AsObject());
            check(inspections.Count == 1 && NearbyInspection(-1) == null,
                "Reabrir o projeto reinicia o histórico mesmo quando os identificadores são iguais");
        }
        finally { inspectorFilter.Clear(); search.Clear(); inspectLocked = false; view.Focus(); }
    }
}
