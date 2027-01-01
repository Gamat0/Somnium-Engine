// SPDX-License-Identifier: MIT
using System.Text;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    static int checkedInputs;

    static void CheckInput(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
        checkedInputs++;
    }

    [STAThread]
    static int Main(string[] files)
    {
        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("pt-BR");
        var original = File.ReadAllBytes(files[0]);
        var source = UnityInputManager.Open(files[0]);
        var axes = source.Axes;
        CheckInput(axes.Count == 4 && source.Names.Count == 3 && source.PhysicalKeys == true, "Contagem");
        CheckInput(axes.All(a => a!.AsObject().Count == 15), "Campos completos");
        CheckInput(axes[0].S("name") == "Horizontal" && axes[0].S("type") == "buttons" &&
            axes[0].S("negativeButton") == "left" && axes[0].S("altPositiveButton") == "d" &&
            axes[0].S("descriptiveName") == "Andar: direita" && axes[0].B("snap"), "Teclado");
        CheckInput(axes[1].S("name") == "Horizontal" && axes[1].S("type") == "joystick" &&
            axes[1].N("dead") == .19 && axes[1].N("sensitivity") == 1 && axes[1].N("joyNum") == 1 &&
            axes[1].B("invert") && !axes[1].B("snap"), "Controle");
        CheckInput(axes[2].S("type") == "mouse" && axes[2].N("axis") == 2 &&
            axes[2].N("sensitivity") == .1 && axes[2].N("dead") == 0, "Mouse");
        CheckInput(axes[3].S("name") == "Ação" && axes[3].S("descriptiveName") == "Pulo d'água" &&
            axes[3].S("descriptiveNegativeName") == "Café" && axes[3].S("altPositiveButton") == "pad:jump" &&
            axes[3].S("positiveButton") == "joystick 1 button 0" && axes[3].N("gravity") == 3 && axes[3].B("snap"), "Textos");
        const string prefix = "InputManager:\n  m_Axes:\n", entry = "  - m_Name: Teste\n";
        void Reject(Action work)
        {
            try { work(); }
            catch (InvalidDataException ex) { CheckInput(ex.Message.Length > 0, "Diagnóstico"); return; }
            throw new InvalidOperationException("Entrada inválida aceita, verificação " + checkedInputs);
        }
        foreach (string invalid in new[] { "", "InputManager:\n", prefix, prefix + "  - type: 1",
            "MonoBehaviour:\n  m_Axes: []", "--- !u!1 &1\n" + prefix + entry, prefix + entry + prefix + entry,
            prefix + entry + "  m_Axes: []", prefix + entry + "    m_Name: Repetido", prefix + "  - m_Name: ",
            prefix + "  - m_Name: \" X\"", prefix + "  - m_Name: 'Fim", prefix + "  - m_Name: \"Sem fim",
            prefix + "  - m_Name: *ref", prefix + "  - m_Name: &ref", prefix + "  - m_Name: !tipo",
            prefix + "  - m_Name: \"\\u0000\"", prefix + "  - m_Name: \"\\U00110000\"",
            prefix + "  - m_Name: " + new string('A', 65), prefix + "  - m_Name: A\tB",
            prefix + string.Concat(Enumerable.Repeat(entry, 257)), new string('A', 1024 * 1024 + 1) })
            Reject(() => UnityInputManager.Parse(invalid));
        foreach (string invalid in new[] { "type: 3", "invert: 2", "snap: -1", "type: 1\n    axis: 4", "axis: -1", "axis: 28", "axis: 0.4",
            "joyNum: 9", "gravity: NaN", "dead: 1.1", "sensitivity: Infinity", "sensitivity: 1e9999",
            "gravity: -0.1", "sensitivity: 10001", "dead: 0,1", "type: []", "unknown: 1", "positiveButton: \"\\n\"",
            "positiveButton: " + new string('a', 65), "descriptiveName: " + new string('a', 129) })
            Reject(() => UnityInputManager.Parse(prefix + entry + "    " + invalid));
        var maximum = UnityInputManager.Parse(prefix + string.Concat(Enumerable.Repeat(entry, 256)));
        CheckInput(maximum.Axes.Count == 256, "256 entradas");
        var first = UnityInputManager.Parse("\uFEFFInputManager:\r\n  m_Axes:\r\n    - m_Name: 'Visão'\r\n      type: 2\r\n      axis: 27\r\n      joyNum: 8\r\n");
        CheckInput(first.Axes[0].N("joyNum") == 8 && first.Axes[0].N("axis") == 27, "BOM, CRLF e limites");
        File.WriteAllBytes("invalid.asset", [0xff, 0x01]);
        Reject(() => UnityInputManager.Open("invalid.asset"));
        File.WriteAllBytes("large.asset", new byte[UnityInputManager.MaxBytes + 1]);
        Reject(() => UnityInputManager.Open("large.asset"));

        using var studio = new Studio(["--test", Environment.CurrentDirectory]);
        studio.project = Read(Library("space.somnium"));
        studio.SelectScene(studio.project.S("start"), opening: true);
        var prior = UnityInputManager.Parse(prefix + "  - m_Name: Local\n    positiveButton: KeyL\n  - m_Name: Horizontal\n    positiveButton: KeyH\n");
        studio.project["inputAxes"] = prior.Axes.DeepClone();
        var previous = studio.project.A("inputAxes");
        var before = studio.project.ToJsonString();
        using (var preview = new UnityInputPreview(source, previous))
        {
            CheckInput(preview.CanApply && !preview.ReplaceAll && preview.Result.Count == 5 &&
                preview.Result[0].S("name") == "Local" && preview.Result[1].S("name") == "Horizontal", "Mesclar");
            preview.ReplaceAll = true;
            CheckInput(JsonNode.DeepEquals(preview.Result, axes), "Substituir tudo");
            preview.ReplaceAll = false;
            CheckInput(studio.project.ToJsonString() == before, "Prévia sem mutação");
        }
        using (var preview = new UnityInputPreview(maximum, previous))
        {
            CheckInput(!preview.CanApply, "Mesclar acima do limite");
            preview.ReplaceAll = true;
            CheckInput(preview.CanApply && preview.Result.Count == 256, "Substituição limitada a 256");
        }
        void Interact(bool accept)
        {
            bool opened = false;
            using var timer = new System.Windows.Forms.Timer { Interval = 80 };
            timer.Tick += (_, _) =>
            {
                if (Application.OpenForms.OfType<UnityInputPreview>().FirstOrDefault() is not { } preview) return;
                timer.Stop(); opened = true;
                preview.StartPosition = FormStartPosition.Manual;
                preview.Location = new Point(-16000, -16000);
                if (accept)
                {
                    using var image = new Bitmap(preview.Width, preview.Height);
                    preview.DrawToBitmap(image, preview.ClientRectangle);
                    image.Save("eixos.png", ImageFormat.Png);
                }
                (accept ? preview.AcceptButton : preview.CancelButton)!.PerformClick();
            };
            timer.Start();
            studio.ImportTextFiles([files[0]]);
            CheckInput(opened, "Importar da Unity abre a janela");
        }
        studio.ImportTextFiles([files[0], "Outra.unity"]);
        CheckInput(studio.project.ToJsonString() == before && studio.undo.Count == 0, "Recusar lote misto");
        Interact(false);
        CheckInput(studio.project.ToJsonString() == before && studio.undo.Count == 0, "Cancelar sem editar");
        Interact(true);
        var after = studio.project.ToJsonString();
        CheckInput(studio.undo.Count == 1 && studio.project.A("inputAxes").Count == 5, "Uma alteração");
        CheckInput(new SettingsModel(studio.project, studio.scene.S("id")).AxisError() == null, "Compatibilidade com o painel de eixos");
        studio.History(false);
        CheckInput(studio.project.ToJsonString() == before, "Ctrl+Z");
        studio.History(true);
        CheckInput(studio.project.ToJsonString() == after, "Ctrl+Y");
        using (var same = new UnityInputPreview(source, studio.project.A("inputAxes")))
        {
            CheckInput(!same.CanApply, "Reimportação idêntica");
            studio.ApplyInputAxes(same.Result);
            CheckInput(studio.undo.Count == 1, "Sem cópia no histórico");
        }
        var empty = UnityInputManager.Parse("InputManager:\n  m_Axes: []");
        using (var preview = new UnityInputPreview(empty, studio.project.A("inputAxes")))
        {
            CheckInput(!preview.CanApply, "Uma lista vazia preserva os eixos por padrão");
            preview.ReplaceAll = true;
            CheckInput(preview.CanApply && preview.Result.Count == 0, "Limpar explicitamente");
            studio.ApplyInputAxes(preview.Result);
            CheckInput(!studio.project.ContainsKey("inputAxes"), "Restaurar padrões");
            studio.History(false);
            CheckInput(studio.project.ToJsonString() == after, "Desfazer limpeza");
        }
        CheckInput(original.SequenceEqual(File.ReadAllBytes(files[0])), "Arquivo original intacto");
        File.WriteAllText("projeto.json", after);
        foreach (var path in files.Skip(1))
        {
            var real = UnityInputManager.Open(path);
            studio.ApplyInputAxes(real.Axes);
            CheckInput(new SettingsModel(studio.project, studio.scene.S("id")).AxisError() == null, "Eixos do projeto original");
            File.WriteAllText("unity.json", studio.project.ToJsonString());
            Console.WriteLine($"Projeto Unity · {real.Axes.Count} entradas, {real.Names.Count} nomes");
        }
        Console.WriteLine($"{checkedInputs} verificações · InputManager, prévia de eixos, validação, cancelamento, Ctrl+Z e Ctrl+Y");
        return 0;
    }
}
