// SPDX-License-Identifier: MIT
using Somnium.Editor;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    void VerifyInspectorFilter(Action<bool, string> check)
    {
        static void Paint(DockSurface panel)
        {
            using var picture = new Bitmap(panel.Width, panel.Height);
            panel.DrawToBitmap(picture, panel.ClientRectangle);
        }
        static void Click(DockSurface panel, string label)
        {
            Paint(panel);
            var r = panel.Targets.Last(t => t.Tip == label && t.Click != null).Area;
            panel.Exercise(new Point(r.Left + r.Width / 2, r.Top + r.Height / 2));
        }
        bool Key(Keys keys)
        {
            var e = new KeyEventArgs(keys);
            Down(this, e);
            return e.SuppressKeyPress;
        }
        bool Has(string label) => details.Targets.Any(t => t.Tip == label);
        void Filter(string text) { inspectorFilter.Text = text; Paint(details); }
        void VerifyScroll(string last)
        {
            Rectangle Footer() => details.Targets.Single(t => t.Tip == "Adicionar componente" && t.Click != null).Area;
            void Wheel(int delta) => details.Wheel!(delta, Point.Empty);
            Paint(details);
            int limit = inspectorContentHeight - details.Height;
            check(limit > 54, "O objeto com 48 componentes excede a altura do Inspetor");
            details.Offset = 0;
            for (int n = 0; n < limit; n += 54) Wheel(54);
            Paint(details);
            var end = Footer();
            check(details.Offset == limit && end.Bottom <= details.Height && end.Height == 24,
                "O último passo da roda deixa o botão de adicionar componente inteiramente visível");
            for (int i = 0; i < 8; i++)
            {
                Wheel(54);
                Expect(details.Offset == limit, "A roda ultrapassou o fim antes da pintura");
                Paint(details);
                Expect(Footer() == end, "A lista saltou no fim do Inspetor");
            }
            Wheel(-54);
            check(details.Offset == limit - 54, "A primeira rolagem de volta responde sem acumular passos no fim");
            Wheel(54);
            expanded.Remove(last);
            Paint(details);
            check(details.Offset < limit && details.Offset == inspectorContentHeight - details.Height && Footer() == end,
                "Recolher o último componente corrige a imagem e os alvos no mesmo quadro");
            expanded.Add(last);
            Paint(details);
            for (int n = 0; n < limit; n += 54) Wheel(54);
            Paint(details);
            check(details.Offset == limit && Footer() == end, "Reabrir o componente restaura o alcance da roda");
            for (int n = 0; n <= limit + 54; n += 54) Wheel(-54);
            Paint(details);
            check(details.Offset == 0 && Has("Nome"), "A roda retorna ao início da lista sem deslocar o cabeçalho");
        }
        var original = expanded.ToArray();
        var known = knownComponents.ToArray();
        try
        {
            LoadProject(Read(Library("flat.somnium")));
            CreateEntity("empty");
            string other = selected;
            CreateEntity("empty");
            var obj = ActiveEntity!;
            obj["name"] = "Corredor";
            AddComponent("mesh", "sprite");
            AddComponent("collider", "capsule");
            MakeDynamic();
            AddComponent("light", variant: "spot");
            var file = new ScriptSource(Id(), "Girar.cs", File.ReadAllText(Library("Girar.txt"))).ToJson();
            project.A("scripts").Add(file);
            Attach(obj, file); Attach(obj, file);
            SetSections(false);
            expanded.Add("rigidbody");
            var before = expanded.ToArray();
            string json = project.ToJsonString();
            int steps = undo.Count;
            details.Focus();
            check(inspectorFilter.Visible && inspectorFilter.Bottom < details.Top && Key(Keys.Control | Keys.F)
                && inspectorFilter.Focused && !Key(Keys.Delete) && !Key(Keys.W) && !Key(Keys.Control | Keys.A),
                "Ctrl+F localiza componentes no Inspetor e a digitação não altera a seleção nem a ferramenta");
            Filter("fisica 2D capsula");
            check(inspectorMatches.Single().Key == "collider" && Has("Colisor   ·   CapsuleCollider2D") &&
                !Has("Travar posição X") && Has("Nome") && Has("Adicionar componente"),
                "Filtro por grupo e forma sem acentos mantém o cabeçalho do objeto e a inclusão de componentes");
            Filter("UnityEngine.Rigidbody2D");
            check(inspectorMatches.Single().Key == "rigidbody" && Has("Travar posição X") &&
                !Has("Colisor   ·   CapsuleCollider2D"), "Corpo e colisor são resultados independentes da busca por API");
            Filter("corpo rigido");
            check(inspectorMatches.Single().Key == "rigidbody", "Nome local de corpo rígido no Inspetor");
            Filter("SpriteRenderer");
            check(inspectorMatches.Single().Key == "mesh", "O nome da API corresponde ao renderizador do sprite");
            Filter("física");
            check(inspectorMatches.Select(m => m.Key).SequenceEqual(["rigidbody", "collider"]) &&
                inspectorCount.StartsWith("2 / ", StringComparison.Ordinal), "Contagem e ordem das seções filtradas");
            DrawFrame(); WindowShot("editor-inspetor-filtro");
            Filter("componente ausente");
            check(inspectorMatches.Count == 0 && Has("Nenhum componente encontrado") && Has("Limpar filtro"),
                "O Inspetor distingue uma busca vazia de uma busca sem resultados");
            Click(details, "Limpar filtro");
            check(inspectorFilter.Text == "" && expanded.SetEquals(before) && undo.Count == steps && project.ToJsonString() == json,
                "Limpar a busca conserva as seções abertas, os dados e o histórico de desfazer");

            for (int i = 2; i < 48; i++) Attach(obj, file);
            SetSections(false);
            details.Offset = 80; Paint(details);
            Click(right, "Filtrar componentes   Ctrl + F");
            Filter("c# girar.cs");
            string last = "component-" + obj.Objects("components").Last().S("id");
            check(inspectorMatches.Count == 48 && details.Offset == 0 && Key(Keys.Up) && inspectorCursor == last,
                "Busca de scripts inclui cada instância e permite navegar até a última");
            Paint(details);
            check(details.Offset > 0 && Key(Keys.Enter) && expanded.Contains(last) && !inspectorFilter.Focused,
                "Enter revela e abre o script escolhido fora da área inicial");
            Click(right, "Limpar filtro de componentes");
            check(details.Offset == 80 && inspectorFilter.Text == "" && expanded.Contains(last),
                "O botão de limpar restaura a rolagem e mantém a seção aberta pelo usuário");
            VerifyScroll(last);
            PickManyFromViewport([other, obj.S("id")], false);
            Filter("refletor");
            check(inspectorMatches.Single().Key == "light" && InspectedGroup(obj).Count() == 2 && selection.Count == 2,
                "Filtrar a seleção múltipla preserva o grupo e pesquisa o objeto principal");
            ToggleInspectLock(); PickEntity(other); Paint(details);
            check(InspectedObject == obj && inspectorMatches.Single().Key == "light" && InspectedGroup(obj).Single() == obj,
                "O filtro acompanha o objeto fixado no Inspetor");
            ToggleInspectLock(); Paint(details);
            check(InspectedObject == ActiveEntity && inspectorMatches.Count == 0 && inspectorFilter.Text == "refletor",
                "Desafixar aplica o mesmo filtro à seleção atual");
            FocusInspectorFilter();
            check(Key(Keys.Escape) && inspectorFilter.Text == "" && Key(Keys.Escape) && details.Focused,
                "Esc limpa o filtro e, com a busca vazia, devolve o foco às propriedades");
            Filter("transformacao");
            PickEntity(""); Paint(details);
            check(!inspectorFilter.Visible && inspectorFilter.Text == "" && details.Top == 24 && Has("Ambiente e névoa"),
                "As propriedades da cena recuperam o painel inteiro sem filtro de componentes");
        }
        finally
        {
            inspectorFilter.Clear(); inspectLocked = false;
            expanded.Clear(); expanded.UnionWith(original);
            knownComponents.Clear(); knownComponents.UnionWith(known);
            details.Offset = 0; view.Focus();
        }
    }
}
