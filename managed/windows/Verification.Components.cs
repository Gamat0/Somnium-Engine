// SPDX-License-Identifier: MIT
using Somnium.Editor;
namespace Somnium.Windows;

internal sealed partial class Studio
{
    sealed partial class ComponentPalette
    {
        internal void VerifyMenu(Action<bool, string> check, string folder, bool reopened)
        {
            void Key(Keys key)
            {
                Message message = default;
                Expect(ProcessCmdKey(ref message, key), "Atalho da paleta: " + key);
            }
            void Paint(string name = "")
            {
                using var shot = new Bitmap(layout.Width, layout.Height);
                layout.DrawToBitmap(shot, layout.ClientRectangle);
                if (name != "") shot.Save(Path.Combine(folder, name + ".png"), ImageFormat.Png);
            }
            void Click(string tip)
            {
                Paint();
                var area = layout.Targets.Last(t => t.Tip == tip).Area;
                layout.Exercise(new Point(area.Left + area.Width / 2, area.Top + area.Height / 2));
            }
            if (reopened)
            {
                Key(Keys.Control | Keys.D2);
                check(visible.Any(e => e.Item?.Id == "collider-capsule"), "Favoritos disponíveis depois de reabrir a paleta");
                Key(Keys.Control | Keys.D3);
                check(visible.First().Item?.Id == "collider-capsule", "Ordem dos componentes recentes");
                Key(Keys.Escape);
                return;
            }
            Paint("editor-adicionar");
            Click("Física 2D");
            check(group == "Física 2D" && visible.All(e => e.Item?.Group == group) && visible.Count >= 4,
                "Abrir uma categoria de componentes com o ponteiro");
            if (favorites.Contains("collider-capsule")) Click("Remover dos favoritos · Cápsula");
            Click("Adicionar aos favoritos · Cápsula");
            Paint("editor-componentes");
            Key(Keys.Back);
            check(Home && visible[index].Caption == "Física 2D", "Voltar para a categoria selecionada pelo teclado");
            Key(Keys.Right);
            filter.Text = "fisica capsula";
            check(visible.Single().Item?.Alias == "CapsuleCollider2D", "Buscar sem acentos por categoria e nome");
            filter.Text = "corpo rigido";
            check(visible.Single().Item?.Alias == "Rigidbody2D", "Buscar o corpo rígido pelo termo em português");
            filter.Text = "UnityEngine.CapsuleCollider2D";
            Key(Keys.Enter);
            check(Choice?.Id == "collider-capsule", "Escolher o componente pelo nome da API");
        }
    }

    void VerifyComponents(Action<bool, string> check)
    {
        var original = expanded.ToArray();
        LoadProject(Read(Library("flat.somnium")));
        CreateEntity("empty");
        var entity = ActiveEntity!;
        entity["name"] = "Corredor";
        ComponentOption choice;
        using (var picker = new ComponentPalette(this, entity))
        {
            picker.Show(this); picker.VerifyMenu(check, test!, false);
            choice = picker.Choice!;
        }
        using (var picker = new ComponentPalette(this, entity))
        {
            picker.Show(this); picker.VerifyMenu(check, test!, true);
        }
        choice.Run();
        var body = entity["collider"]!.AsObject();
        body["mass"] = 2.5;
        AvailableComponents(entity).Single(x => x.Id == "rigidbody").Run();
        check(body.S("type") == "dynamic" && body.S("shape") == "capsule" && body.N("mass") == 2.5 &&
            entity["rigidbody"] == null, "Corpo e colisor compartilham forma e massa sem duplicar o componente");
        void Paint()
        {
            using var bitmap = new Bitmap(details.Width, details.Height);
            details.DrawToBitmap(bitmap, details.ClientRectangle);
        }
        void Press(string tip)
        {
            Paint();
            var rect = details.Targets.Last(t => t.Tip == tip && t.Click != null).Area;
            details.Exercise(new Point(rect.Left + rect.Width / 2, rect.Top + rect.Height / 2));
        }
        SetSections(true);
        Press("Travar posição X");
        check(body.N("locks") == 1, "Restringir movimento pelo Inspetor");
        DrawFrame(); WindowShot("editor-corpo");
        History(false);
        entity = ActiveEntity!;
        check(entity["collider"].N("locks") == 0, "Desfazer a restrição do corpo");
        var options = AvailableComponents(entity);
        options.Single(x => x.Id == "ui-button").Run();
        options.Single(x => x.Id == "light-spot").Run();
        check(entity["ui"].S("type") == "button" && entity["light"].S("type") == "spot",
            "Adicionar botão e refletor já configurados");
        CreateEntity("empty");
        var child = ActiveEntity!;
        child["parent"] = entity.S("id");
        var blocked = AvailableComponents(child);
        check(blocked.Single(x => x.Id == "rigidbody").Block != null &&
            blocked.Single(x => x.Id == "collider-box").Block != null && MatchHierarchy(child, "is:child"),
            "Explicar a restrição da física nos objetos filhos");
        var file = new ScriptSource(Id(), "Girar.cs", File.ReadAllText(Library("Girar.txt"))).ToJson();
        project.A("scripts").Add(file);
        Attach(child, file); Attach(child, file);
        var scripts = child.Objects("components").ToArray();
        SetSections(false);
        Paint();
        check(scripts.All(script => !expanded.Contains("component-" + script.S("id"))),
            "Recolher tudo inclui scripts recém-criados");
        Press("Desativar Girar.cs   (Script)");
        check(scripts[0].B("enabled") && !scripts[1].B("enabled"), "Ativar e desativar scripts pelo cabeçalho recolhido");
        MoveScript(child, scripts[1], -1);
        check(child.A("components")[0] == scripts[1], "Reordenar scripts sem perder a referência");
        History(false);
        check(ActiveEntity!.A("components")[0].S("id") == scripts[0].S("id"), "Desfazer a mudança de ordem dos scripts");

        var first = ActiveEntity!;
        var second = scene.Item("entities", entity.S("id"))!;
        var instance = first.Objects("components").Last();
        Attach(second, file);
        bool refused = false;
        try { ScriptDestinations(first, instance, [first, second]); }
        catch (InvalidDataException) { refused = true; }
        check(refused && second.A("components").Count == 1, "A colagem de valores exige uma instância correspondente em cada objeto");
        Attach(second, file);
        var matches = ScriptDestinations(first, instance, [first, second]);
        check(matches[first.S("id")] == instance.S("id") && matches[second.S("id")] == second.A("components")[1].S("id"),
            "Duas instâncias do mesmo script usam a posição dentro do tipo ao colar em grupo");

        string a = first.S("id"), b = second.S("id");
        JsonObject A() => scene.Item("entities", a)!;
        JsonObject B() => scene.Item("entities", b)!;
        bool Scale(JsonObject target, double x, double y, double z) =>
            target.A("scale").Select(TransformNumber).SequenceEqual(new[] { x, y, z });
        first["scale"] = new JsonArray(2, -3, 4);
        second["scale"] = new JsonArray(4, -3, 8);
        PickManyFromViewport([b, a], false);
        SetSections(false, "transform");
        details.Offset = 0;
        Paint();
        check(details.Targets.Any(t => t.Tip.StartsWith("Escala X  ·  Valores diferentes") && t.Context != null) &&
            details.Targets.Any(t => t.Tip == "Escala Y  ·  Clique para editar ou arraste" && t.Context != null) &&
            details.Targets.Any(t => t.Tip.StartsWith("Posição  ·  Botão direito") && t.Context != null),
            "Valores mistos e menus de contexto por eixo e por vetor no Inspetor");
        int count = undo.Count;
        Press("Manter proporções de escala");
        check(proportionalScale && undo.Count == count, "Ativar a corrente não altera a cena");
        EditTransform(A(), "scale", 0, 8);
        check(Scale(A(), 8, -12, 16) && Scale(B(), 8, -6, 16), "A escala proporcional preserva as razões de cada objeto");
        History(false);
        check(Scale(A(), 2, -3, 4) && Scale(B(), 4, -3, 8), "Um desfazer restaura todas as escalas");
        B()["scale"]![0] = 0;
        count = undo.Count;
        EditTransform(A(), "scale", 0, 3);
        check(undo.Count == count && Scale(A(), 2, -3, 4) && Scale(B(), 0, -3, 8),
            "Eixo de referência zerado impede alteração parcial");
        B()["scale"]![0] = 1;
        EditTransform(A(), "scale", 0, 200000);
        check(undo.Count == count && Scale(A(), 2, -3, 4) && Scale(B(), 1, -3, 8),
            "Proporção fora do intervalo preserva a seleção e o histórico");
        ApplyTransformValues(A(), "scale", 2, [1], reset: true);
        check(Scale(A(), 2, -3, 1) && Scale(B(), 1, -3, 1), "Redefinir um só eixo ignora a corrente");
        Press("Editar eixos de escala separadamente");
        B()["locked"] = true;
        ApplyTransformValues(A(), "scale", -1, [1, 2, 3]);
        check(Scale(A(), 1, 2, 3) && Scale(B(), 1, -3, 1), "Colar um vetor preserva objetos bloqueados");
        double[] sample = [-2.5, 0, .00000019];
        check(ParseTransformText(TransformText(sample), 3, out var parsed) && sample.SequenceEqual(parsed) &&
            ParseTransformText("2,5", 1, out var scalar) && scalar[0] == 2.5 &&
            !ParseTransformText("NaN", 1, out _) && !ParseTransformText("1, 2", 3, out _) && !ParseTransformText("1000001", 1, out _),
            "Texto de transformação preserva precisão e rejeita valores incompletos ou inválidos");
        expanded.Clear(); expanded.UnionWith(original); details.Offset = 0;
    }
}
