// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    static void RenderSettingsChecks(string root)
    {
        string folder = Path.Combine("fixtures", "Projeto da ponte");
        string config = Directory.CreateDirectory(Path.Combine(folder, "ProjectSettings")).FullName;
        string assets = Directory.CreateDirectory(Path.Combine(folder, "Assets", "Settings")).FullName;
        string scene = Path.Combine(Directory.CreateDirectory(Path.Combine(folder, "Assets", "Scenes")).FullName, "Ponte.unity");
        string quality = Path.Combine(config, "QualitySettings.asset");
        string graphics = Path.Combine(config, "GraphicsSettings.asset");
        File.WriteAllText(scene, """
            --- !u!1 &1
            GameObject:
              m_Name: Ponte
            --- !u!4 &2
            Transform:
              m_GameObject: {fileID: 1}
            """);
        string Ref(int id) => $"{{fileID: 11400000, guid: {GuidOf(id)}, type: 2}}";
        const string None = "{fileID: 0}";
        void SetQuality(string desktop, int windows = 1) => File.WriteAllText(quality, $"""
            --- !u!47 &1
            QualitySettings:
              m_CurrentQuality: 0
              m_QualitySettings:
              - serializedVersion: 5
                name: Mobile
                customRenderPipeline: {Ref(1)}
                excludedTargetPlatforms:
                - Standalone
              - serializedVersion: 5
                name: PC
                customRenderPipeline: {desktop}
              m_PerPlatformDefaultQuality:
                Standalone: {windows}
            """);
        void SetGraphics(string value) => File.WriteAllText(graphics, $"--- !u!30 &1\nGraphicsSettings:\n  m_CustomRenderPipeline: {value}\n");
        string Asset(string name, int id, string script, string scale, int shadow)
        {
            string path = Path.Combine(assets, name + ".asset");
            File.WriteAllText(path + ".meta", "fileFormatVersion: 2\nguid: " + GuidOf(id));
            File.WriteAllText(path, $"--- !u!114 &11400000\nMonoBehaviour:\n  m_Script: {{fileID: 11500000, guid: {script}, type: 3}}\n" +
                $"  k_AssetVersion: 14\n  m_RenderScale: {scale}\n  m_MainLightShadowmapResolution: {shadow}\n");
            return path;
        }
        const string urp = "bf2edee5c58d82540a51f03df9d42094";
        Asset("Celular", 1, urp, "0.8", 1024);
        Asset("Computador", 2, urp, "1", 2048);
        Asset("Padrão", 3, "0cf1dab834d4ec34195b920ea7bbf9ec", "1", 4096);
        Asset("Próprio", 4, GuidOf(19), "1", 0);
        string Report()
        {
            var settings = UnityRenderSettings.Inspect([scene])!;
            return settings.Reports[settings.Selected];
        }
        SetGraphics(None);
        Check(Report().Contains("não resolvido"), "Não inferir Built-in sem QualitySettings.");
        SetQuality(Ref(2));
        var original = Read(Path.Combine(root, "Library", "space.somnium"));
        var catalog = Read(Path.Combine(root, "Library", "catalog.json"));
        string loose = Path.Combine("fixtures", "Avulsa.unity");
        File.Copy(scene, loose, true);
        var standalone = new UnityConversion(original, catalog, original.Objects("scenes").First(), UnityDocument.Open([loose]));
        using (var detached = new TransferWindow(standalone, standalone.Draft, true) { TopLevel = false })
        {
            Check(detached.Controls.OfType<Button>().Any(c => c.Text == "Pasta da Unity…") &&
                UnityRenderSettings.QualityFile(folder) == quality && UnityRenderSettings.QualityFile(assets) == null,
                "Consulta manual da pasta de uma cena avulsa.");
            Check(UnityDocument.Open([loose, quality]).Single().RenderSettings?.Selected == 1,
                "O vínculo manual não leu a qualidade Standalone do projeto escolhido.");
        }
        var docs = UnityDocument.Open([scene, quality, graphics]);
        Check(docs.Length == 1, "Arquivos de configuração entraram no lote como recursos.");
        var first = new UnityConversion(original, catalog, original.Objects("scenes").First(), docs);
        using var form = new TransferWindow(first, first.Draft, true) { TopLevel = false };
        var selector = form.Controls.OfType<ComboBox>().Single(c => c.AccessibleName == "Qualidade da origem Unity");
        var report = form.Controls.OfType<TextBox>().Single(c => c.AccessibleName == "Resumo da conversão");
        Check(selector.SelectedIndex == 1 && report.Text.Contains("Qualidade → URP · Computador.asset") &&
            report.Text.Contains("2048 px") && report.Text.Contains("Editor · 0 · Mobile"), "Nível do Windows e nível atual distintos.");
        selector.SelectedIndex = 0;
        Check(report.Text.Contains("Celular.asset") && report.Text.Contains("1024 px"), "Comparar qualidade na prévia.");
        SetGraphics(Ref(3));
        Check(Report().Contains("Computador.asset"), "Uma atribuição de qualidade tem precedência.");
        SetQuality(None);
        Check(Report().Contains("GraphicsSettings → HDRP"), "Padrão do GraphicsSettings não resolvido.");
        var same = new UnityConversion(first.Draft, catalog, original.Objects("scenes").First(), UnityDocument.Open([scene]));
        Check(same.Reused && same.RenderSettings!.Reports[1].Contains("HDRP") && JsonNode.DeepEquals(same.Draft, first.Draft),
            "A revisão de qualidade duplicou uma cena ou usou configuração antiga.");
        SetQuality(Ref(6));
        Check(Report().Contains(GuidOf(6)) && !Report().Contains("HDRP"), "GUID ausente não deve usar fallback.");
        SetQuality(Ref(4));
        Check(Report().Contains("desconhecido"), "Script de pipeline desconhecido.");
        SetQuality(None);
        SetGraphics(None);
        Check(Report().Contains("Built-in"), "As duas referências estão vazias.");
        SetGraphics(Ref(6));
        Check(Report().Contains("não resolvido") && !Report().Contains("Built-in"), "Referência perdida em Graphics.");
        SetQuality(Ref(1), 15);
        Check(Report().Contains("não resolvido"), "Índice Standalone inválido.");
        SetQuality(Ref(2));
        Asset("Duplicado", 2, urp, "1", 2048);
        Check(Report().Contains("duplicado"), "Dois arquivos com o mesmo GUID.");
        File.WriteAllBytes(quality, new byte[1024 * 1024 + 1]);
        Check(Report().Contains("não resolvido"), "Limite de leitura de qualidade.");
        Console.WriteLine("RENDER-01 · níveis, relatório, URP, HDRP, Built-in, referências ausentes, cópia e limites OK.");
    }
}
