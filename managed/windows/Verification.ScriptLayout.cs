// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    async Task VerifyScriptLayout(Action<bool, string> check)
    {
        var original = expanded.ToArray();
        LoadProject(Read(Library("flat.somnium")));
        CreateEntity("empty");
        var file = new ScriptSource(Id(), "Aviso.cs", """
            using UnityEngine;
            public class Aviso : MonoBehaviour
            {
                static Aviso() => throw new System.Exception("A análise não deve executar o jogo.");
                [Space, Space(4), Header("Mensagem"), TextArea(2, 4)]
                public string texto = "Antes";
                [SerializeField, Multiline] private string notas = "A\nB";
                [TextArea, Space(-50)] public int numero = 1;
                [Space(10000), Multiline(200)] public string longo = "";
            }
            """).ToJson();
        project.A("scripts").Add(file);
        Attach(ActiveEntity!, file);
        var component = ActiveEntity!.Objects("components").Single();
        ResetAnalyzer();
        using var session = new NativeSession();
        var analysis = await ScriptAnalysis.Analyze(session, ScriptSnapshot());
        Expect(analysis.Success, string.Join(Environment.NewLine, analysis.Issues));
        AcceptAnalysis(analysis, false);
        var fields = ScriptFields(component).ToDictionary(f => f.Name);
        check(fields["texto"] is { Spacing: 12, TextArea: true, MinLines: 2, MaxLines: 4 }
            && fields["notas"] is { TextArea: false, MinLines: 3, MaxLines: 3 },
            "Analisar Space, TextArea e Multiline sem executar o construtor do script");
        check(fields["numero"] is { Spacing: 0, MinLines: 0 } && fields["longo"] is { Spacing: 128, MaxLines: 12 },
            "Restringir alturas excessivas e respeitar o tipo do campo");
        SetSections(false, "component-" + component.S("id"));
        details.Offset = 0;
        Rectangle FieldRect(string name, bool save = false)
        {
            using var image = new Bitmap(details.Width, details.Height);
            details.DrawToBitmap(image, details.ClientRectangle);
            if (save) image.Save(Path.Combine(test!, "editor-texto-multilinha.png"), ImageFormat.Png);
            return details.Targets.Last(t => t.Tip.StartsWith(name + "   ·   Enter") && t.Click != null).Area;
        }
        void Open(Rectangle area) => details.Exercise(new Point(area.Left + 10, area.Top + 10));
        var text = FieldRect("Texto");
        var notes = FieldRect("Notas");
        check(text.Width > notes.Width && text.Bottom < notes.Top, "Área de texto abaixo da legenda e notas na coluna de valores");
        var before = undo.Count;
        Open(text);
        check(activeField is { Multiline: true, WordWrap: true, AcceptsReturn: true }, "Edição multilinha no Inspetor");
        activeField!.Text = "Um\r\nDois\r\nTrês\r\nQuatro\r\nCinco";
        details.Focus();
        if (activeField != null) view.Focus();
        var edited = FieldRect("Texto", true);
        check(component["values"].S("texto") == "Um\nDois\nTrês\nQuatro\nCinco" && undo.Count == before + 1
            && edited.Height > text.Height && edited.Height <= Face(12.5f).Height * 4 + 6,
            "Preservar o texto inteiro acima do limite de linhas visíveis e criar um único histórico");
        Open(FieldRect("Notas"));
        check(activeField is { Multiline: true, WordWrap: false } && activeField.Text == "A\r\nB",
            "Multiline mantém as quebras de linha explícitas");
        activeField!.Text = new string('x', 2049);
        check(activeField.Text.Length == 2049, "Editar mais de 2.048 caracteres em Multiline");
        activeField.Text = new string('x', ScriptField.TextLimit + 1);
        check(activeField.Text.Length == ScriptField.TextLimit + 1 && activeField.ForeColor == Chrome.Error,
            "Colagem excessiva sinalizada sem cortar o rascunho");
        activeField.Text = "A\r\nB";
        details.Focus();
        if (activeField != null) view.Focus();
        check(undo.Count == before + 1, "Sair do campo sem alterações preserva o histórico");
        History(false);
        check(ActiveEntity!.Objects("components").Single()["values"]?["texto"] == null,
            "Desfazer o texto multilinha recupera o valor inicial do código");
        await VerifyScriptPrecision(check);
        expanded.Clear(); expanded.UnionWith(original); details.Offset = 0;
    }
}
