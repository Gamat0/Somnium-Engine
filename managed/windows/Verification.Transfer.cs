// SPDX-License-Identifier: MIT
using System.Numerics;
namespace Somnium.Windows;

internal sealed partial class Studio
{
    async Task VerifyTransfer(Action<bool, string> check)
    {
        // Conjunto escrito à mão para a compilação livre e sem nenhuma instalação externa.
        const string pathText = """
        %YAML 1.1
        %TAG !u! tag:unity3d.com,2011:
        --- !u!1 &100
        GameObject:
          m_Name: "Pra\xE7a"
          m_IsActive: 1
          m_Layer: 2
        --- !u!4 &101
        Transform:
          m_GameObject: {fileID: 100}
          m_LocalPosition: {x: 1, y: 0.5, z: 0x40000000}
          m_LocalRotation: {x: 0, y: 0.7071068, z: 0, w: 0.7071068}
          m_LocalScale: {x: 4, y: 1.2, z: 6}
          m_Father: {fileID: 0}
        --- !u!33 &102
        MeshFilter:
          m_GameObject: {fileID: 100}
          m_Mesh: {fileID: 10202, guid: 0000000000000000e000000000000000, type: 0}
        --- !u!23 &103
        MeshRenderer:
          m_GameObject: {fileID: 100}
          m_Materials:
          - {fileID: 2100000, guid: 11111111111111111111111111111111, type: 2}
        --- !u!65 &104
        BoxCollider:
          m_GameObject: {fileID: 100}
          m_Size: {x: 1, y: 1, z: 1}
          m_Center: {x: 0, y: 0.5, z: 0}
          m_IsTrigger: 1
        --- !u!114 &105
        MonoBehaviour:
          m_GameObject: {fileID: 100}
        --- !u!1 &200
        GameObject:
          m_Name: Filho
        --- !u!4 &201
        Transform:
          m_GameObject: {fileID: 200}
          m_Father: {fileID: 101}
          m_LocalPosition: {x: 0, y: 1.5, z: 0}
        --- !u!1 &300
        GameObject:
          m_Name: Olhar
          m_TagString: MainCamera
        --- !u!4 &301
        Transform:
          m_GameObject: {fileID: 300}
          m_LocalPosition: {x: 0, y: 1.5, z: -9}
        --- !u!20 &302
        Camera:
          m_GameObject: {fileID: 300}
          field of view: 49
          m_CullingMask:
            m_Bits: 4294967295
        """;
        const string coatText = """
        --- !u!21 &2100000
        Material:
          m_Name: Material_Jade
          m_SavedProperties:
            m_Floats:
            - _Smoothness: 0.85
            - _Metallic: 0.25
            m_Colors:
            - _BaseColor: {r: 0.14, g: 0.80, b: 0.68, a: 1}
        """;
        var empty = Read(Library("space.somnium")).Objects("scenes").First();
        var source = project.ToJsonString();
        var path = UnityDocument.Parse("Praça", ".unity", "", pathText);
        var coat = UnityDocument.Parse("Jade", ".mat", new string('1', 32), coatText);
        var plan = new UnityConversion(project, Catalog, empty, [path, coat]);
        using var runtime = new NativeSession { Muted = true };
        var valid = await runtime.ValidateAsync(plan.Draft);
        var current = valid.Objects("scenes").Last();
        JsonObject Find(string who) => current.Objects("entities").First(o => o.S("name") == who);
        var square = Find("Praça"); var child = Find("Filho");
        check(project.ToJsonString() == source && child.S("parent") == square.S("id") && SceneData.Vec(square["position"]) == new Vector3(1, .5f, -2)
            && Math.Abs(SceneData.Vec(square["rotation"]).Y + 90) < .01f, "Importar texto sem modificar o projeto. Unicode, float hexadecimal e orientação");
        check(square["mesh"].S("material") == plan.Materials[0].S("id") && square["mesh"].S("color") == "#24ccad" &&
              Math.Abs(square["mesh"].N("roughness") - .15) < .001 && plan.Materials[0].S("name") == "Material_Jade (2)",
              "Material por GUID, cor base, suavidade e nome duplicado");
        check(square["collider"].B("sensor") && square["collider"].N("layer") == 4 && square["components"] == null
              && Find("Olhar")["camera"].N("cullingMask") == 65535 && current.S("camera") == Find("Olhar").S("id")
              && plan.Notes.Keys.Any(k => k.Contains("script")), "Capturar máscaras, câmera e sensor e sinalizar script deixado de fora");
        bool invalid = false;
        try { UnityDocument.Parse("Falha", ".unity", "", pathText + "\n--- !u!1 &100\nGameObject:"); }
        catch (InvalidDataException) { invalid = true; }
        check(invalid, "Recusar documento de texto com IDs repetidos");
        async Task Inspect(UnityConversion change, JsonObject draft, string filename, int draws)
        {
            using var preview = new TransferWindow(change, draft, warp);
            preview.StartPosition = FormStartPosition.Manual; preview.Location = new Point(-16000, -16000);
            preview.FormBorderStyle = FormBorderStyle.None; preview.Show(this); await Task.Yield();
            check(preview.Draws >= draws, "Prévia de " + change.Scenes[0].S("name") + " no Direct3D 12. " + preview.PreviewStatus);
            using var bmp = new Bitmap(preview.Width, preview.Height);
            preview.DrawToBitmap(bmp, preview.ClientRectangle);
            bmp.Save(Path.Combine(test!, filename + ".png"), ImageFormat.Png);
            for (int i = 1; i < change.Scenes.Count; i++)
            {
                preview.SelectEntry(i);
                check(preview.Draws > 0, "Prévia da cena adicional " + change.Scenes[i].S("name"));
                if (change.Scenes[i].S("mode") == "2D")
                {
                    preview.DrawToBitmap(bmp, preview.ClientRectangle);
                    bmp.Save(Path.Combine(test!, "editor-vagalumes.png"), ImageFormat.Png);
                }
            }
            for (int i = change.Scenes.Count; i < change.Prefabs.Count + change.Materials.Count + change.Scenes.Count; i++)
            {
                preview.SelectEntry(i);
                check(preview.Draws > 0, "Prévia de recurso convertido " + i);
            }
            if (change.Scripts.Count > 0)
            {
                preview.SelectEntry(change.Scenes.Count + change.Prefabs.Count + change.Materials.Count);
                check(preview.PreviewStatus.Contains("Compilado sem executar"), "Prévia da fonte C# sem iniciar a partida");
                preview.DrawToBitmap(bmp, preview.ClientRectangle);
                bmp.Save(Path.Combine(test!, "editor-codigo-convertido.png"), ImageFormat.Png);
            }
            preview.Hide();
            FinishTransfer(change, draft, change.Scenes[0].S("id"), true);
            check(scene.S("id") == project.S("start") && scene.S("id") == change.Scenes[0].S("id"), "Importar e abrir a cópia na cena escolhida");
            if (change == plan)
            {
                var count = (undo.Count, redo.Count, revision);
                string snapshot = project.ToJsonString();
                var again = new UnityConversion(project, Catalog, empty, [coat, path]);
                check(again.Reused && JsonNode.DeepEquals(project, again.Draft), "Mesmo lote na ordem inversa preserva IDs e conteúdo");
                using var locate = new TransferWindow(again, again.Draft, warp);
                locate.StartPosition = FormStartPosition.Manual; locate.Location = new Point(-16000, -16000);
                locate.FormBorderStyle = FormBorderStyle.None; locate.Show(this); await Task.Yield();
                check(locate.AcceptButton is Button { Text: "Localizar" } && !locate.Initial && locate.Draws > 0,
                    "Reimportação mostra a versão local e oferece Localizar por padrão");
                locate.DrawToBitmap(bmp, locate.ClientRectangle);
                bmp.Save(Path.Combine(test!, "editor-reimportar.png"), ImageFormat.Png);
                locate.SelectEntry(1);
                string material = locate.ActiveId;
                locate.Hide();
                FinishTransfer(again, again.Draft, material, false);
                check(selectedAsset == material && project.ToJsonString() == snapshot && (undo.Count, redo.Count, revision) == count,
                    "Localizar o material existente preserva o histórico e a cena");
                var reopened = JsonNode.Parse(snapshot)!.AsObject();
                reopened.Item("scenes", scene.S("id"))!["name"] = "Minha praça";
                var edited = new UnityConversion(reopened, Catalog, empty, [path, coat]);
                check(edited.Reused && edited.Scenes.Single().S("name") == "Minha praça" && JsonNode.DeepEquals(edited.Draft, reopened),
                    "Reimportar após renomear conserva as edições locais");
                var duplicate = new UnityConversion(reopened, Catalog, empty, [path, coat], explicitCopy: true);
                check(!duplicate.Reused && duplicate.Draft.A("scenes").Count == reopened.A("scenes").Count + 1 &&
                    duplicate.Scenes.Single().S("id") != scene.S("id") && JsonNode.DeepEquals(duplicate.Draft["unityImports"], reopened["unityImports"]),
                    "Uma cópia explícita usa outro ID e mantém o vínculo com o primeiro lote");
                var different = new UnityConversion(reopened, Catalog, empty,
                    [UnityDocument.Parse("Praça", ".unity", "", pathText + "\n"), coat]);
                check(!different.Reused, "Fonte com conteúdo alterado permite nova conversão");
                var removed = reopened.DeepClone().AsObject();
                removed.A("scenes").Remove(removed.Item("scenes", scene.S("id"))!);
                var incomplete = new UnityConversion(removed, Catalog, empty, [path, coat]);
                check(incomplete.MissingItems && !incomplete.Reused && incomplete.Scenes.Count == 1,
                    "Itens removidos sinalizam um lote incompleto sem misturar cópias");
                var plain = project.DeepClone().AsObject(); plain.Remove("unityImports");
                check(MatchRoom.Signature(plain, scene.S("id")) == MatchRoom.Signature(project, scene.S("id")),
                    "Registro de importação não altera a assinatura multiplayer");
                TrimBuild(reopened);
                check(!reopened.ContainsKey("unityImports"), "O jogo exportado não inclui o histórico da importação");
            }
            History(false);
            check(project.ToJsonString() == source, "Desfazer a importação em um passo");
        }
        await Inspect(plan, valid, "editor-conversao", 1);
        var scripts = new[]{
            new UnityDocument("Curva",".cs","",[],new AssetPayload("script","Curva.cs",
                "using UnityEngine; using UnityEngine.SceneManagement; public class Curva : MonoBehaviour { public string texto = \"UnityEngine\"; void Start(){ Debug.Log(SceneManager.sceneCount); } }")),
            new UnityDocument("NaoCompila",".cs","",[],new AssetPayload("script","NaoCompila.cs",
                "using UnityEngine; public class NaoCompila : MonoBehaviour { void Update(){ UnityEditor.Selection.Clear(); } }"))
        };
        var partial = await UnityConversion.PrepareScripts(runtime, project, scripts);
        check(partial.Files.Count == 1 && partial.Files.Single().Source.Code.Contains("Curva : SomniumBehaviour") &&
              partial.Files.Single().Source.Code.Contains("\"UnityEngine\"") && partial.Warnings.Any(x => x.Contains("NaoCompila")),
              "Importar apenas o código compatível sem reescrever texto literal");
    }
}
