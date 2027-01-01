// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    async Task VerifyScriptPrecision(Action<bool, string> check)
    {
        if (test == null) throw new InvalidOperationException("Use um perfil de verificação isolado.");
        LoadProject(Read(Library("flat.somnium")));
        CreateEntity("empty");
        string owner = selected;
        var source = new ScriptSource(Id(), "Precisao.cs", """
            using UnityEngine;
            public class Precisao : MonoBehaviour
            {
                public int contador = 16777217;
                public int pontos = 1500000;
                public double distancia = 1234567.123456789;
                public double intervalo = 0.1234567890123;
                public float escala = 1.2345678f;
                public string mensagem = "sem edição";
                [TextArea(2, 3)] public string linhas;
                [Range(1, 15)] public int faixa = 4;
                [Min(5)] public double piso = 5;
            }
            """).ToJson();
        project.A("scripts").Add(source);
        Attach(ActiveEntity!, source);
        ResetAnalyzer();
        using var session = new NativeSession();
        var analysis = await ScriptAnalysis.Analyze(session, ScriptSnapshot());
        Expect(analysis.Success, string.Join(Environment.NewLine, analysis.Issues));
        JsonObject Component() => ActiveEntity!.Objects("components").Single();
        void InspectFields()
        {
            PickEntity(owner);
            AcceptAnalysis(analysis, false);
            SetSections(false, "component-" + Component().S("id"));
            details.Offset = 0;
        }
        InspectFields();
        var fields = ScriptFields(Component()).ToDictionary(f => f.Name);
        TextBox Open(string name)
        {
            using var image = new Bitmap(details.Width, details.Height);
            details.DrawToBitmap(image, details.ClientRectangle);
            string label = fields[name].Label;
            var area = details.Targets.Last(t => t.Click != null && (t.Tip == label ||
                t.Tip.StartsWith(label + "  ", StringComparison.Ordinal))).Area;
            details.Exercise(new Point(area.Left + 6, area.Top + 8));
            return activeField ?? throw new InvalidOperationException("Não abriu " + label);
        }
        void Finish()
        {
            details.Focus();
            if (activeField != null) view.Focus();
            Expect(activeField == null, "Encerrar edição do campo C#");
        }
        void Edit(string name, string draft)
        {
            var input = Open(name);
            input.SelectAll();
            input.SelectedText = draft;
            Finish();
        }
        var examples = new Dictionary<string, string>
        {
            ["contador"] = "16777217", ["pontos"] = "1500000", ["distancia"] = "1234567.123456789",
            ["intervalo"] = "0.1234567890123", ["escala"] = "1.2345678", ["mensagem"] = "sem edição"
        };
        void ReadOnlyPass(string step)
        {
            string before = project.ToJsonString();
            int history = undo.Count;
            foreach (var (name, expected) in examples)
            {
                var box = Open(name);
                check(box.Text == expected, step + " • " + name + " sem arredondamento ou corte");
                Finish();
            }
            check(before == project.ToJsonString() && undo.Count == history, step + " • abrir sem editar não grava nem cria histórico");
        }
        ReadOnlyPass("Valores iniciais");
        foreach (var (name, token) in new[] { ("contador", "2147483648"), ("escala", "1e39"),
            ("faixa", "20"), ("piso", "4"), ("mensagem", "false") })
        {
            var specimen = Component().DeepClone().AsObject();
            specimen["values"] = new JsonObject { [name] = JsonNode.Parse(token) };
            string before = specimen.ToJsonString();
            var field = ScriptFields(specimen).Single(f => f.Name == name);
            check(field.Warning != "" && field.Overridden && specimen.ToJsonString() == before,
                "Sinalizar dados inválidos sem substituir o original de " + name);
        }
        examples["mensagem"] = new string('ç', 2049);
        foreach (var (name, expected) in examples)
        {
            Edit(name, name == "mensagem" ? "temporário" : "0");
            Edit(name, expected.Replace('.', ','));
            check(Component()["values"].S(name) == expected, "Gravar o valor exato de " + name);
        }
        string limit = new string('x', ScriptField.TextLimit - 2) + "🧩";
        Edit("mensagem", "A\u2028B\u0085C");
        check(Component()["values"].S("mensagem") == "A\u2028B\u0085C", "Conservar os separadores Unicode literais");
        Edit("mensagem", limit);
        check(Component()["values"].S("mensagem") == limit, "Texto simples com 65.536 unidades UTF-16 e par substituto");
        Edit("mensagem", examples["mensagem"]);
        string lines = string.Concat(Enumerable.Repeat("x\r\n", ScriptField.TextLimit / 2));
        Edit("linhas", lines);
        check(Component()["values"].S("linhas") == lines.ReplaceLineEndings("\n"), "TextArea desconta o CR do controle do Windows");
        examples["linhas"] = lines;
        int count = undo.Count;
        string unchanged = project.ToJsonString();
        foreach (var (name, draft) in new[] { ("contador", "2147483648"), ("contador", "1.1"),
            ("distancia", "NaN"), ("escala", "1e39"), ("escala", "1e-99"), ("faixa", "16"), ("piso", "4"),
            ("mensagem", limit + "!") })
        {
            Edit(name, draft);
            check(undo.Count == count && project.ToJsonString() == unchanged && errorMessage,
                "Recusar valor inválido e avisar sem alterar " + name);
        }
        check(fields["faixa"].Normalize(999, scene)!.ToString() == "15" &&
            fields["piso"].Normalize(-10, scene)!.ToString() == "5", "Normalização conserva Range e Min explícitos");
        foreach (var (name, text) in new[] { ("contador", "-2147483648"), ("pontos", "2147483647"),
            ("escala", "3.4028235E+38"), ("escala", "1E-45"), ("distancia", "-1.7976931348623157E+308"),
            ("intervalo", "5E-324") })
        {
            Edit(name, text);
            check(Component()["values"].S(name) == text, "Extremo representável em " + name + " • " + text);
            Edit(name, examples[name]);
        }
        string file = Path.Combine(test, "campos-csharp.somnium");
        SavePortable(file);
        var stored = Component()["values"]!.ToJsonString();
        LoadProject(Read(file), file);
        InspectFields();
        check(Component()["values"]!.ToJsonString() == stored, "Reabrir o projeto conserva as substituições do componente");
        ReadOnlyPass("Projeto reaberto");

        var copy = project.DeepClone().AsObject();
        string prefab = Id();
        copy.A("prefabs").Add(new JsonObject { ["id"] = prefab, ["name"] = "Precisão",
            ["entities"] = new JsonArray(ActiveEntity!.DeepClone()) });
        var plan = new PrefabOperations(copy, scene.S("id"), ScriptFieldKind);
        var model = new PrefabStageModel(plan, prefab, Catalog, ScriptFields);
        using var window = new PrefabStageEditor(model, warp, types: scriptTypes);
        window.StartPosition = FormStartPosition.Manual;
        window.Location = new Point(-16000, -16000);
        window.Show(this);
        window.VerifyScalarControls(check, examples);
        window.Hide();
    }
}

internal sealed partial class PrefabStageEditor
{
    internal void VerifyScalarControls(Action<bool, string> check, Dictionary<string, string> examples)
    {
        string component = Current.Objects("components").Single().S("id");
        SetPage(2);
        ((Button)right.Controls["component." + component]!).PerformClick();
        TextBox Field(string name) => (TextBox)right.Controls[component + "." + name]!;
        string Saved(string name) => Current.Objects("components").Single()["values"].S(name);
        void Edit(string name, string draft)
        {
            var input = Field(name);
            input.Focus();
            input.SelectAll();
            input.SelectedText = draft;
            view.Focus();
        }
        foreach (var (name, expected) in examples)
        {
            var input = Field(name);
            input.Focus();
            check(input.Text == expected, "Prefab • valor completo de " + name);
            view.Focus();
        }
        check(!Stage.Modified && !Stage.CanUndo, "Prefab • abrir e sair sem criar edição");
        Edit("contador", "-2147483648");
        Edit("distancia", "0,1234567890123");
        string text = new string('a', ScriptField.TextLimit);
        Edit("mensagem", text);
        check(Saved("contador") == "-2147483648" && Saved("distancia") == "0.1234567890123" && Saved("mensagem") == text,
            "Prefab • gravar inteiro, double e texto de 65.536 unidades");
        Edit("mensagem", text + "x");
        check(error != null && Saved("mensagem") == text, "Prefab • recusar excesso sem truncar");
        Edit("faixa", "16");
        check(error != null && Saved("faixa") == "", "Prefab • recusar valor fora do Range");
        History(false); History(false); History(false);
        check(!Stage.Modified && !Stage.CanUndo && Saved("contador") == examples["contador"],
            "Prefab • desfazer cada edição em uma etapa");
    }
}
