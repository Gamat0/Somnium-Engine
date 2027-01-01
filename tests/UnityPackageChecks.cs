// SPDX-License-Identifier: MIT
using System.Formats.Tar;
using System.IO.Compression;
using System.Text;
using System.Buffers.Binary;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidDataException(reason);
    }

    static async Task<(UnityConversion Plan, JsonObject Valid)> ConvertPackage(string root, string[] filenames)
    {
        var before = filenames.Select(File.ReadAllBytes).ToArray();
        var listing = Directory.GetFileSystemEntries("fixtures", "*", SearchOption.AllDirectories);
        var original = Read(Path.Combine(root, "Library", "space.somnium"));
        string initial = original.ToJsonString();
        var catalog = Read(Path.Combine(root, "Library", "catalog.json"));
        using var service = new NativeSession(Path.Combine(root, "Runtime")) { Muted = true };
        var docs = UnityDocument.Open(filenames);
        var port = await UnityConversion.PrepareScripts(service, original, docs);
        var plan = new UnityConversion(original, catalog, original.Objects("scenes").First(), docs, port);
        var valid = await service.ValidateAsync(plan.Draft);
        var reopened = JsonNode.Parse(valid.ToJsonString())!.AsObject();
        var same = new UnityConversion(reopened, catalog, original.Objects("scenes").First(), docs.Reverse().ToArray());
        Check(same.Reused && JsonNode.DeepEquals(same.Draft, valid) &&
            same.Scenes.Count == plan.Scenes.Count && same.Prefabs.Count == plan.Prefabs.Count &&
            same.Scripts.Count == plan.Scripts.Count && same.Materials.Count == plan.Materials.Count &&
            same.LinkedMedia == plan.LinkedMedia && same.ImportedCalls == plan.ImportedCalls,
            "O lote repetido alterou o projeto, duplicou itens ou perdeu chamadas.");
        Check(filenames.Select((file, index) => File.ReadAllBytes(file).SequenceEqual(before[index])).All(same => same),
            "Alteração indevida do arquivo de origem.");
        Check(initial == original.ToJsonString(), "O projeto mudou antes da confirmação.");
        Check(listing.SequenceEqual(Directory.GetFileSystemEntries("fixtures", "*", SearchOption.AllDirectories)),
            "A importação criou arquivos na pasta de origem.");
        Console.WriteLine($"Documentos {docs.Length} • Cenas {plan.Scenes.Count} • Prefabs {plan.Prefabs.Count} • " +
            $"Materiais {plan.Materials.Count} • Scripts {plan.Scripts.Count} • Recursos {plan.LinkedMedia} • Instâncias {plan.Instances}");
        return (plan, valid);
    }

    sealed record Member(string Name, byte[] Data);
    static string GuidOf(int id) => id.ToString("x32");
    static Member Part(int id, string path, string text) => new(GuidOf(id) + "/" + path, Encoding.UTF8.GetBytes(text));
    static Member[] Group(int id, string path, byte[] data, string hints = "") =>
    [
        Part(id, "pathname", path),
        Part(id, "asset.meta", $"fileFormatVersion: 2\nguid: {GuidOf(id)}\n{hints}"),
        new(GuidOf(id) + "/asset", data)
    ];

    static byte[] Tar(params Member[] files)
    {
        using var tar = new MemoryStream();
        using (var writer = new TarWriter(tar, TarEntryFormat.Ustar, true))
        {
            foreach (var member in files)
            {
                using var body = new MemoryStream(member.Data, false);
                writer.WriteEntry(new UstarTarEntry(TarEntryType.RegularFile, member.Name) { DataStream = body });
            }
        }
        return tar.ToArray();
    }

    static byte[] Gzip(byte[] data)
    {
        using var file = new MemoryStream();
        using (var stream = new GZipStream(file, CompressionLevel.Fastest, true)) stream.Write(data);
        return file.ToArray();
    }

    static string Package(string name, params Member[] members)
    {
        string file = Path.Combine("fixtures", name + ".unitypackage");
        File.WriteAllBytes(file, Gzip(Tar(members)));
        return file;
    }

    static byte[] Png()
    {
        using var bitmap = new Bitmap(11, 7);
        bitmap.SetPixel(1, 1, Color.Coral);
        using var stream = new MemoryStream();
        bitmap.Save(stream, ImageFormat.Png);
        return stream.ToArray();
    }

    static byte[] Wave()
    {
        using var output = new MemoryStream();
        using var writer = new BinaryWriter(output);
        writer.Write("RIFF"u8); writer.Write(68); writer.Write("WAVEfmt "u8); writer.Write(16);
        writer.Write((short)1); writer.Write((short)1); writer.Write(8000); writer.Write(16000);
        writer.Write((short)2); writer.Write((short)16); writer.Write("data"u8); writer.Write(32);
        writer.Write(new byte[32]);
        return output.ToArray();
    }

    static void CheckWindow(UnityConversion plan, JsonObject valid)
    {
        using var preview = new TransferWindow(plan, valid, false)
        {
            TopLevel = false, FormBorderStyle = FormBorderStyle.None, Visible = true
        };
        preview.CreateControl();
        var list = preview.Controls.OfType<ListBox>().Single();
        var apply = preview.Controls.OfType<Button>().Single(b => b.Text == "Importar tudo");
        Check(list.Items.Count == plan.Standalone.Count + plan.Scripts.Count && !preview.Initial, "Lista da prévia.");
        bool image = false, audio = false, mesh = false;
        for (int i = 0; i < list.Items.Count; i++)
        {
            preview.SelectEntry(i);
            Check(apply.Enabled && preview.ActiveId != "", "A janela não aceitou um recurso válido.");
            string status = preview.PreviewStatus;
            if (status.StartsWith("Imagem")) image = status.Contains("11 × 7 px");
            if (status.StartsWith("Modelo")) mesh = status.Contains("triângulos");
            if (status.StartsWith("Áudio")) audio = status.Contains("8000 Hz");
        }
        Check(image && audio && mesh, "Prévias de imagem, áudio e modelo.");
        using var screenshot = new Bitmap(preview.Width, preview.Height);
        preview.DrawToBitmap(screenshot, new(Point.Empty, screenshot.Size));
        preview.Controls.OfType<Button>().Single(b => b.Text == "Cancelar").PerformClick();
        Check(preview.DialogResult == DialogResult.Cancel, "Cancelamento da prévia.");
    }

    static void Resources(string root)
    {
        var image = Group(11, "Assets/Arte/Estação.png", Png(), "TextureImporter:\n  spritePixelsToUnits: 48\n  spriteMode: 2");
        var model = Group(12, "Assets/Malha.obj",
            "mtllib inexistente.mtl\nv 0 0 0\nv 1 0 0\nv 0 1 0\nf 1 2 3\n"u8.ToArray());
        var audio = Group(13, "Assets/Silêncio.wav", Wave());
        var ignored = Group(14, "Assets/Outro.shader", "texto"u8.ToArray());
        var duplicate = Group(15, "Assets/Cópia.png", image[2].Data);
        var rawGltf = Group(16, "Assets/Externo.gltf", """{"buffers":[{"uri":"file:///fora.bin"}]}"""u8.ToArray());
        string path = Package("Recursos", [
            Part(10, "pathname", "Assets/Arte"), Part(10, "asset.meta", $"guid: {GuidOf(10)}\nfolderAsset: yes\n"),
            image[2], model[1], audio[1], image[0], Part(11, "preview.png", "miniatura descartada"),
            model[2], audio[2], audio[0], image[1], model[0], ..ignored, ..duplicate, ..rawGltf,
            ..Group(17, "Assets/Fora.dll", [0, 1, 2]), Part(12, "extra", "desconhecido"),
            ..Group(18, "Assets/Binária.unity", [0, 1, 2])
        ]);
        var docs = UnityDocument.Open([path]);
        Check(docs.Length == 4 && docs.Single(d => d.Guid == GuidOf(11)) is { Multiple: true, PixelsPerUnit: 48 },
            "Metadados de sprite e agrupamento fora de ordem.");
        var (plan, valid) = Task.Run(() => ConvertPackage(root, [path])).GetAwaiter().GetResult();
        Check(plan.Scenes.Count + plan.Scripts.Count + plan.Prefabs.Count + plan.Materials.Count == 0 &&
            plan.LinkedMedia == 3 && plan.Standalone.Count == 3 && valid.Objects("assets").Count() == 3,
            "Pacote só de recursos ou deduplicação.");
        foreach (string part in new[] { "Outro.shader", "Externo.gltf", "Fora.dll", "auxiliar", "idêntico", "Binária.unity" })
            Check(plan.Notes.Keys.Any(k => k.Contains(part)), "Aviso ausente. " + part);
        CheckWindow(plan, valid);

        string material = Path.Combine("fixtures", "Mármore.mat");
        File.WriteAllText(material, """
            %YAML 1.1
            --- !u!21 &2100000
            Material:
              m_Name: Mármore
              m_SavedProperties:
                m_TexEnvs:
                - _MainTex:
                    m_Texture: {fileID: 2800000, guid: IMAGEM, type: 3}
                    m_Scale: {x: 2, y: 3}
            """.Replace("IMAGEM", GuidOf(11)));
        File.WriteAllText(material + ".meta", "guid: " + GuidOf(22));
        string script = Package("Componente", Group(20, "Assets/Scripts/Elevador.cs", """
            using UnityEngine;
            public class Elevador : MonoBehaviour
            {
                public float altura = 5f;
                void Start() { throw new System.Exception("Não executar no importador"); }
            }
            """u8.ToArray()));
        var combined = Task.Run(() => ConvertPackage(root, [material, path, script])).GetAwaiter().GetResult();
        var texture = combined.Valid.Objects("assets").Single(a => a.S("kind") == "image");
        Check(combined.Plan.Materials.Single().S("asset") == texture.S("id"), "Material avulso e textura do pacote.");
        Check(combined.Plan.Scripts.Single().S("code").Contains("SomniumBehaviour"), "Conversão Roslyn.");
        Check(!combined.Plan.Standalone.Any(a => a.S("id") == texture.S("id")), "Imagem vinculada duplicada.");
    }

    static void ExternalPackage(string root, string file)
    {
        Console.WriteLine(Path.GetFileName(file));
        var (plan, valid) = Task.Run(() => ConvertPackage(root, [file])).GetAwaiter().GetResult();
        if (Path.GetFileNameWithoutExtension(file) == "Pilha-URP")
        {
            VerifyCameraStack(valid, "Pilha-URP");
            StackPixels(valid);
        }
        if (Path.GetFileNameWithoutExtension(file) is "Camera-URP" or "Camera-HDRP")
            VerifyCameraVolume(valid, Path.GetFileNameWithoutExtension(file), true);
        if (plan.Scenes.Any(s => s.S("name") == "Pipelines") && plan.Materials.Any(m => m.S("name") == "URP-Lit"))
            PipelinePackage(plan, valid);
        if (plan.Scenes.Any(s => s.S("name") is "Volume-URP" or "Volume-HDRP") && plan.Materials.Any(m => m.S("name") == "HDRP-Lit"))
            VolumePackage(valid);
        if (plan.Scenes.Any(s => s.S("name") == "Observatório") && plan.Scenes.Any(s => s.S("name") == "Vagalumes"))
        {
            Check(plan.Scenes.Count == 2 && plan.Prefabs.Count == 1 && plan.Materials.Count == 4 &&
                plan.Scripts.Count == 2 && plan.LinkedMedia == 1, "Conteúdo incompleto da amostra de duas cenas.");
            var scene = valid.Objects("scenes").Single(s => s.S("name") == "Observatório");
            var planet = scene.Objects("entities").Single(x => x.S("name") == "Planeta");
            var script = planet.Objects("components").Single();
            Check(script["values"].N("velocidade") == 75 && script["values"].S("alvo") ==
                scene.Objects("entities").Single(x => x.S("name") == "Praça").S("id"),
                "Referência de objeto e valor serializado do código.");
            Check(scene.Objects("entities").Count(o => o.S("prefab") != "") == 7, "Instâncias do farol.");
            Check(plan.LinkedMedia == 1 && valid.Objects("assets").Any(a => a.S("name") == "Estrela.png"),
                "Textura da segunda cena.");
        }
    }

    static void Rejections()
    {
        string path = Path.Combine("fixtures", "inválido.unitypackage");
        int rejected = 0;
        void Reject(byte[] gzip, string test, bool repeat = false)
        {
            File.WriteAllBytes(path, gzip);
            try { UnityDocument.Open(repeat ? [path, path] : [path]); }
            catch (InvalidDataException)
            {
                Check(File.ReadAllBytes(path).SequenceEqual(gzip), "Pacote inválido alterado.");
                rejected++;
                return;
            }
            throw new InvalidDataException("Entrada indevida aceita. " + test);
        }
        byte[] source = "public class Amostra {}"u8.ToArray();
        var good = Group(1, "Assets/Amostra.cs", source);
        var original = Tar(good);
        var compressed = Gzip(original);
        File.WriteAllBytes(path, compressed);
        Check(UnityDocument.Open([path]).Single().Title == "Amostra", "Controle da leitura de tar.");
        Reject(compressed, "GUID em dois pacotes", true);
        foreach (var name in new[]
        {
            "Assets/../Amostra.cs", "Assets//Amostra.cs", "Assets/./Amostra.cs", "Assets/CON.cs", "Assets/LPT1.cs",
            "Assets/a./Amostra.cs", "Assets/pasta /Amostra.cs", "Assets/C:/Amostra.cs", "Assets/x\\Amostra.cs",
            "Assets/arquivo\0/Amostra.cs", "Assets/arquivo\n/Amostra.cs", "/Assets/Amostra.cs",
            "//servidor/Amostra.cs", "Packages/Amostra.cs", "https://exemplo.invalid/Amostra.cs"
        })
            Reject(Gzip(Tar(Group(1, name, source))), "pathname " + name);
        foreach (var name in new[] { "../outside", "../" + GuidOf(1) + "/asset", GuidOf(1) + "/../asset",
            GuidOf(1) + "/pasta/asset", GuidOf(1) + "\\asset", GuidOf(0) + "/asset", new string('z', 32) + "/asset" })
            Reject(Gzip(Tar([..good, new Member(name, source)])), "caminho tar " + name);
        Reject(Gzip(Tar([..good, good[2]])), "entrada duplicada");
        Reject(Gzip(Tar([..good, ..Group(2, "Assets/amostra.cs", source)])), "pathname duplicado");
        Reject(Gzip(Tar([..good, ..Group(2, "Assets/Estação.cs", source),
            ..Group(3, "Assets/Estac\u0327a\u0303o.cs", source)])), "equivalência Unicode");
        Reject(Gzip(Tar([good[0], good[2]])), "metadados ausentes");
        Reject(Gzip(Tar([good[0], good[1]])), "dados ausentes");
        Reject(Gzip(Tar([good[1], good[2]])), "pathname ausente");
        Reject(Gzip(Tar([good[0], good[2], Part(1, "asset.meta", "guid: " + GuidOf(2))])), "GUID divergente");
        Reject(Gzip(Tar([..Group(1, "Assets/Amostra.cs", source, "guid: " + GuidOf(1))])), "GUID ambíguo");
        Reject(Gzip(Tar([..Group(1, "Assets/Amostra.cs", source, "folderAsset: yes")])), "dados em pasta");
        Reject(Gzip(Tar([..Group(1, "Assets/Amostra.cs", source, new string('x', 262145))])), "metadados extensos");
        Reject(Gzip(Tar([new Member(GuidOf(1) + "/pathname", [255, 254]), good[1], good[2]])), "UTF-8 inválido");
        Reject(Gzip(Tar(Group(1, "Assets/SemSuporte.dll", [33]))), "nenhum recurso compatível");
        Reject(Gzip(Tar(Group(1, "Assets/Amostra.cs", [65, 0, 66]))), "fonte binária");
        byte[] model = ObjConverter.Convert("v 0 0 0\nv 1 0 0\nv 0 1 0\nf 1 2 3\n"u8.ToArray());
        File.WriteAllBytes(path, Gzip(Tar(Group(1, "Assets/Malha.glb", model))));
        Check(UnityDocument.Open([path]).Single().Resource?.Kind == "model", "Modelo GLB incorporado.");
        int oldLength = BinaryPrimitives.ReadInt32LittleEndian(model.AsSpan(12));
        var json = JsonNode.Parse(model.AsSpan(20, oldLength))!.AsObject();
        json["extras"] = new JsonObject { ["uri"] = "file:///pasta/externo.png" };
        byte[] content = Encoding.UTF8.GetBytes(json.ToJsonString());
        int length = (content.Length + 3) & ~3;
        byte[] external = [.. model[..20], .. content, .. Enumerable.Repeat((byte)32, length - content.Length), .. model[(20 + oldLength)..]];
        BinaryPrimitives.WriteInt32LittleEndian(external.AsSpan(8), external.Length);
        BinaryPrimitives.WriteInt32LittleEndian(external.AsSpan(12), length);
        Reject(Gzip(Tar(Group(1, "Assets/Externo.glb", external))), "URI externa em extensão de modelo");
        Reject(compressed[..^3], "gzip truncado");
        Reject(Gzip(original[..^512]), "tar sem fim");
        var extra = new byte[original.Length + 512];
        original.CopyTo(extra, 0); extra[^1] = 1;
        Reject(Gzip(extra), "dados após o fim do tar");
        byte[] badChecksum = [.. original];
        badChecksum[101] ^= 1;
        Reject(Gzip(badChecksum), "checksum tar");
        byte[] corrupt = [.. compressed];
        corrupt[^8] ^= 1;
        Reject(corrupt, "checksum gzip");
        byte[] forged = [.. compressed];
        BinaryPrimitives.WriteUInt32LittleEndian(forged.AsSpan(forged.Length - 4), 64 * 1024 * 1024 + 512);
        Reject(forged, "limite de expansão");
        BinaryPrimitives.WriteUInt32LittleEndian(forged.AsSpan(forged.Length - 4), 1024);
        Reject(forged, "tamanho informado menor que os dados");

        byte[] ModifyHeader(Action<byte[]> edit)
        {
            byte[] changed = [.. original];
            edit(changed);
            Array.Fill(changed, (byte)32, 148, 8);
            int checksum = changed.Take(512).Sum(x => (int)x);
            string value = Convert.ToString(checksum, 8).PadLeft(6, '0') + "\0 ";
            Encoding.ASCII.GetBytes(value).CopyTo(changed, 148);
            return Gzip(changed);
        }
        foreach (char kind in new[] { '1', '2', '3', '4', '5', '6', 'x', 'g', 'L', 'K' })
            Reject(ModifyHeader(a => a[156] = (byte)kind), "tipo tar " + kind);
        Reject(ModifyHeader(a => a[345] = (byte)'/'), "prefixo tar");
        Reject(ModifyHeader(a => a[157] = (byte)'/'), "destino de link");
        Reject(ModifyHeader(a => a[124] = 255), "tamanho tar não octal");
        Reject(ModifyHeader(a => a[257] = (byte)'z'), "assinatura tar");
        Reject(ModifyHeader(a => a[96] = (byte)'x'), "dados ocultos no nome");
        Reject(ModifyHeader(a => Encoding.ASCII.GetBytes(Convert.ToString(AssetPayload.FileLimit + 1, 8)
            .PadLeft(11, '0') + "\0").CopyTo(a, 124)), "limite por arquivo");
        var large = Enumerable.Range(1, 129).SelectMany(n => Group(n, "Assets/Amostra" + n + ".cs", source)).ToArray();
        File.WriteAllBytes(path, Gzip(Tar(large[..^3])));
        Check(UnityDocument.Open([path]).Length == 128, "Limite válido de documentos.");
        Reject(Gzip(Tar(large)), "mais de 128 documentos");
        Console.WriteLine($"Pacotes inválidos e limites verificados • {rejected} casos recusados.");
    }

    static void Capsules(string root)
    {
        const string vertical = """
            --- !u!1 &1
            GameObject:
              m_Name: Guarda
            --- !u!4 &2
            Transform:
              m_GameObject: {fileID: 1}
              m_LocalScale: {x: 2, y: 1, z: 1}
            --- !u!136 &3
            CapsuleCollider:
              m_GameObject: {fileID: 1}
              m_Direction: 1
              m_Height: 4
              m_Radius: 0.25
              m_Center: {x: 1, y: 0, z: 2}
            --- !u!54 &4
            Rigidbody:
              m_GameObject: {fileID: 1}
              m_CollisionDetection: 2
              m_Constraints: 84
              m_AngularDamping: 0.68
              m_AngularDrag: 3
              m_Interpolate: 2
              m_ImplicitCom: 0
              m_CenterOfMass: {x: 1, y: 2, z: 3}
              m_ImplicitTensor: 0
              m_InertiaTensor: {x: 4, y: 5, z: 6}
              m_InertiaRotation: {x: 0.25881904, y: 0, z: 0, w: 0.9659258}
            """;
        const string horizontal = """
            --- !u!1 &1
            GameObject:
              m_Name: Túnel
            --- !u!4 &2
            Transform:
              m_GameObject: {fileID: 1}
            --- !u!70 &3
            CapsuleCollider2D:
              m_GameObject: {fileID: 1}
              m_Direction: 1
              m_IsTrigger: 1
              m_Size: {x: 5, y: 0.25}
            --- !u!50 &4
            Rigidbody2D:
              m_GameObject: {fileID: 1}
              m_CollisionDetectionMode: 1
              m_Constraints: 5
              m_AngularDrag: 0.39
              m_Interpolate: 1
            """;
        var automatic = vertical.Replace("m_ImplicitCom: 0", "m_ImplicitCom: 1")
            .Replace("m_ImplicitTensor: 0", "m_ImplicitTensor: 1")
            .Replace("m_Constraints: 84", "m_Constraints: 126")
            .Replace("m_Interpolate: 2", "m_Interpolate: 0");
        var autoMass = horizontal.Replace("m_IsTrigger: 1", "m_IsTrigger: 0\n  m_Density: 2.75")
            .Replace("m_Constraints: 5", "m_Simulated: 0\n  m_UseAutoMass: 1\n  m_Mass: 8.5");
        var shapeOnly = horizontal[..horizontal.IndexOf("--- !u!50", StringComparison.Ordinal)];
        byte[] Density(string value) => Encoding.UTF8.GetBytes(shapeOnly + $"  m_Density: {value}\n");
        var tilted = vertical.Replace("m_LocalScale:", "m_LocalRotation: {x: 0, y: 0, z: 0.38268343, w: 0.92387953}\n  m_LocalScale:");
        var box = tilted.Replace("!u!136", "!u!65").Replace("CapsuleCollider:", "BoxCollider:")
            .Replace("m_Height: 4", "m_Size: {x: 1, y: 4, z: 2}");
        var package = Package("Capsulas",
            [.. Group(84, "Assets/Guarda.unity", Encoding.UTF8.GetBytes(vertical)),
             .. Group(97, "Assets/Inclinada.unity", Encoding.UTF8.GetBytes(tilted)),
             .. Group(98, "Assets/Caixa.unity", Encoding.UTF8.GetBytes(box)),
             .. Group(91, "Assets/Automatico.unity", Encoding.UTF8.GetBytes(automatic)),
             .. Group(92, "Assets/Massa.unity", Encoding.UTF8.GetBytes(autoMass)),
             .. Group(93, "Assets/Densidade.unity", Density("3.25")),
             .. Group(94, "Assets/Negativa.unity", Density("-2")),
             .. Group(95, "Assets/Excessiva.unity", Density("1000001")),
             .. Group(96, "Assets/Invalida.unity", Density("0x7fc00000")),
             .. Group(85, "Assets/Tunel.unity", Encoding.UTF8.GetBytes(horizontal))]);
        var result = Task.Run(() => ConvertPackage(root, [package])).GetAwaiter().GetResult();
        JsonObject Body(string mode, string name) => result.Valid.Item("scenes",
            result.Plan.Scenes.Single(s => s.S("mode") == mode && s.S("name") == name).S("id"))
            .Objects("entities").Single(e => e["collider"] != null)["collider"]!.AsObject();
        var a = Body("3D", "Guarda");
        var b = Body("2D", "Tunel");
        var c = Body("3D", "Automatico");
        var d = Body("2D", "Massa");
        var inclined = Body("3D", "Inclinada");
        var crate = Body("3D", "Caixa");
        Check(inclined.S("capsuleAxis") == "y" && SceneData.Vec(inclined["size"]) == SceneData.Vec(a["size"]) &&
            SceneData.Vec(inclined["offset"]) == SceneData.Vec(a["offset"]), "Cápsula girada conserva o volume local.");
        Check(crate.S("shape") == "box" && SceneData.Vec(crate["size"]) == new System.Numerics.Vector3(1, 4, 2) &&
            SceneData.Vec(crate["offset"]) == SceneData.Vec(a["offset"]), "Caixa girada sem dupla rotação ou expansão.");
        Check(a["simulated"] == null && a["useAutoMass"] == null && a["density"] == null,
            "Corpo 3D sem parâmetros exclusivos da física 2D");
        Check(b.B("simulated") && b["useAutoMass"] != null && !b.B("useAutoMass") && b.N("density") == 1,
            "Padrões do Rigidbody2D e Collider2D quando os campos estão ausentes");
        Check(d["simulated"] != null && !d.B("simulated") && d.B("useAutoMass") && d.N("density") == 2.75 &&
            d.N("mass") == 8.5, "Desativar simulação e calcular massa automaticamente preserva a massa manual");
        Check(Body("2D", "Densidade").N("density") == 3.25 && Body("2D", "Negativa").N("density", -1) == 0 &&
            Body("2D", "Excessiva").N("density") == 1e6 && Body("2D", "Invalida").N("density") == 1,
            "Colisor sem corpo conserva densidade finita dentro dos limites da física 2D");
        Check(a.S("shape") == "capsule" && a.S("capsuleAxis") == "y" && a.B("continuous") &&
            SceneData.Vec(a["size"]) == new System.Numerics.Vector3(.5f, 4, 1) &&
            SceneData.Vec(a["offset"]) == new System.Numerics.Vector3(2, 0, -2), "Cápsula vertical com escala não uniforme");
        Check(b.S("shape") == "capsule" && b.S("capsuleAxis") == "x" && b.B("sensor") && b.B("continuous") &&
            SceneData.Vec(b["size"]) == new System.Numerics.Vector3(5, .25f, 1), "Cápsula horizontal 2D");
        Check(a.N("locks") == 2 && a.N("rotationLocks") == 5 && a.S("interpolation") == "extrapolate" &&
            Math.Abs(a.N("angularDamping") - .68) < 1e-5, "Y e giro XZ travados, arrasto atual e extrapolação");
        Check(SceneData.Vec(a["centerOfMass"]) == new System.Numerics.Vector3(1, 2, -3) &&
            SceneData.Vec(a["inertiaTensor"]) == new System.Numerics.Vector3(4, 5, 6) &&
            Math.Abs(SceneData.Vec(a["inertiaTensorRotation"]).X + 30) < 1e-4,
            "Centro manual em unidades físicas e orientação dos eixos de inércia");
        Check(b.N("locks") == 1 && b.N("rotationLocks") == 4 && b.S("interpolation") == "interpolate" &&
            Math.Abs(b.N("angularDamping") - .39) < 1e-5, "Bits de translação e giro 2D, arrasto antigo e interpolação");
        Check(c.N("locks") == 7 && c.N("rotationLocks") == 7 && c.S("interpolation") == "none" &&
            c["centerOfMass"] == null && c["inertiaTensor"] == null && c["inertiaTensorRotation"] == null,
            "Congelar tudo em 3D mantém automáticos o centro de massa e o tensor");
        Console.WriteLine("Importação de cápsulas 2D/3D, CCD, travas, giro, centro, tensor, simulação, massa automática e densidade OK.");
    }

    static void RenamedBatch(string root)
    {
        byte[] prefab = """
            --- !u!1 &1
            GameObject:
              m_Name: Lanterna
            --- !u!4 &2
            Transform:
              m_GameObject: {fileID: 1}
              m_Father: {fileID: 0}
            """u8.ToArray();
        byte[] scene = Encoding.UTF8.GetBytes("""
            --- !u!1001 &3
            PrefabInstance:
              m_Modification:
                m_TransformParent: {fileID: 0}
                m_Modifications: []
              m_SourcePrefab: {fileID: 100100000, guid: MODELO, type: 3}
            """.Replace("MODELO", GuidOf(601)));
        string Bundle(string name, byte[] source, int sceneId = 602) => Package(name,
            [.. Group(601, "Assets/" + name + ".prefab", source), .. Group(sceneId, "Assets/" + name + ".unity", scene)]);
        string first = Bundle("Ponte", prefab);
        var (plan, valid) = Task.Run(() => ConvertPackage(root, [first])).GetAwaiter().GetResult();
        var catalog = Read(Path.Combine(root, "Library", "catalog.json"));
        string model = plan.Prefabs.Single().S("id"), level = plan.Scenes.Single().S("id");
        valid.Item("prefabs", model)!["name"] = "Modelo local";
        var local = valid.Item("scenes", level)!;
        local["name"] = "Cena local";
        local.Objects("entities").Single(e => e.S("prefab") == model)["name"] = "Luz local";
        var reopened = JsonNode.Parse(valid.ToJsonString())!.AsObject();
        UnityConversion Import(string file, bool copy = false) => new(reopened, catalog,
            reopened.Objects("scenes").First(), UnityDocument.Open([file]), explicitCopy: copy);
        string renamed = Bundle("Passarela", prefab);
        var same = Import(renamed);
        Check(same.Reused && same.Instances == 1 && JsonNode.DeepEquals(same.Draft, valid),
            "Renomear cena e prefab com o mesmo GUID e conteúdo duplicou objetos ou perdeu edições locais.");
        var copy = Import(renamed, true);
        Check(!copy.Reused && copy.Scenes.Single().S("id") != level && copy.Prefabs.Single().S("id") != model &&
            JsonNode.DeepEquals(copy.Draft["unityImports"], valid["unityImports"]), "A cópia tomou o lugar do lote original.");
        Check(!Import(Bundle("Mudança", [.. prefab, 10, 35, 32, 65])).Reused &&
            !Import(Bundle("Outro", prefab, 603)).Reused, "O importador ignorou uma alteração de conteúdo ou de GUID.");
        var docs = UnityDocument.Open([first]);
        var originalKey = UnityDocument.BatchFingerprints(docs);
        reopened.Objects("unityImports").Last()["fingerprint"] = originalKey.Legacy;
        Check(originalKey.Legacy != originalKey.Current && Import(first).Reused,
            "O projeto anterior à mudança de chave deixou de reconhecer o lote original.");
        var loose = docs.Single(d => d.Extension == ".unity") with { Guid = "" };
        Check(UnityDocument.BatchFingerprints([loose]).Current !=
            UnityDocument.BatchFingerprints([loose with { Title = "Outro" }]).Current,
            "Cenas sem GUID e nomes diferentes não devem ser confundidas.");
        Console.WriteLine("Cena e prefab renomeados preservam referências, edições locais e cópia explícita.");
    }

    static void SpriteLightImport(string root)
    {
        const string lit = "a97c105638bdf8b4a8650670310a4cd3", unlit = "9dfc825aed78fcd4ba02077103263b40";
        static string NodeYaml(int id) => $$"""
            --- !u!1 &{{id}}
            GameObject:
              m_Name: Item{{id}}
            --- !u!4 &{{id + 1}}
            Transform:
              m_GameObject: {fileID: {{id}}}
            """ + "\n";
        static string Sprite(int id, string material, string layer) => NodeYaml(id) + $$"""
            --- !u!212 &{{id + 2}}
            SpriteRenderer:
              m_GameObject: {fileID: {{id}}}
              m_Sprite: {fileID: 21300000, guid: {{GuidOf(640)}}, type: 3}
              m_Materials:
              - {fileID: 2100000, guid: {{material}}, type: 2}
              m_SortingLayerID: {{layer}}
            """ + "\n";
        static string Light(int id, string mask, int style = 0, int type = 4, int power = 1) => NodeYaml(id) + $$"""
            --- !u!114 &{{id + 2}}
            MonoBehaviour:
              m_GameObject: {fileID: {{id}}}
              m_Script: {fileID: 11500000, guid: 073797afb82c5a1438f328866b10b3f0, type: 3}
              m_LightType: {{type}}
              m_BlendStyleIndex: {{style}}
              m_Color: {r: 0.5, g: 0, b: 1, a: 1}
              m_Intensity: {{power}}
              m_ApplyToSortingLayers: {{mask}}
            """ + "\n";
        const string material = """
            --- !u!21 &2100000
            Material:
              m_Name: Iluminado
              m_Shader: {fileID: 4800000, guid: e260cfa7296ee7642b167f1eb5be5023, type: 3}
            """;
        string source = Sprite(10, lit, "4294967295") + Sprite(20, unlit, "16777217") +
            Sprite(30, GuidOf(641), "-2147483648") + Sprite(40, GuidOf(642), "0") +
            Light(50, "00000000ffffffff01000001ffffffff", power: 3) + Light(60, "\n  - -1\n  - 2147483648") +
            Light(70, "[]", power: 70000) + Light(80, "00000000", style: 1) + Light(90, "00000000", type: 3) +
            Light(100, "incorrect") + Light(110, new string('f', 8200)) + Light(120, new string('1', 257 * 8));
        string file = Package("Sprites",
            [.. Group(640, "Assets/Luz.png", Png()), .. Group(641, "Assets/Lit.mat", Encoding.UTF8.GetBytes(material)),
             .. Group(643, "Assets/Janela.unity", Encoding.UTF8.GetBytes(source))]);
        var project = Read(Path.Combine(root, "Library", "space.somnium"));
        var catalog = Read(Path.Combine(root, "Library", "catalog.json"));
        var plan = new UnityConversion(project, catalog, project.Objects("scenes").First(), UnityDocument.Open([file]));
        JsonObject Item(int n) => plan.Scenes.Single().Objects("entities").Single(e => e.S("name") == "Item" + n);
        Check(Item(10)["mesh"].B("spriteLit") && Item(10)["mesh"]!["spriteLayer"]!.GetValue<int>() == -1 &&
            !Item(20)["mesh"].B("spriteLit") && Item(20)["mesh"]!["spriteLayer"]!.GetValue<int>() == 16777217 &&
            Item(30)["mesh"].B("spriteLit") && Item(30)["mesh"]!["spriteLayer"]!.GetValue<int>() == int.MinValue &&
            !Item(40)["mesh"].B("spriteLit"), "Não confundir sprites iluminados, sem luz ou desconhecidos.");
        var lamp = Item(50)["light"]!;
        Check(lamp.S("type") == "global2d" && lamp.N("power") == 3 && lamp.N("range") == 0 &&
            lamp.S("color") == "#8000ff" && !lamp.B("shadows", true), "Cor, tipo e energia da luz global.");
        Check(lamp.A("spriteLayers").Select(v => v!.GetValue<int>()).SequenceEqual([0, -1, 16777217]) &&
            Item(60)["light"].A("spriteLayers").Select(v => v!.GetValue<int>()).SequenceEqual([-1, int.MinValue]),
            "Camadas compactadas ou em lista perderam precisão.");
        foreach (int id in new[] { 70, 100, 110, 120 })
            Check(Item(id)["light"]!["spriteLayers"] is JsonArray { Count: 0 }, "Máscara inválida passou a iluminar tudo.");
        Check(Item(70)["light"].N("power") == 65504 && Item(80)["light"] == null && Item(90)["light"].S("type") == "spot2d" &&
            Item(90)["light"].N("range") == 5 && Item(90)["light"].N("outerAngle2D") == 360 &&
            Item(90)["light"].N("innerAngle2D") == 360 && Item(90)["light"].N("falloff2D") == .5 &&
            plan.Notes.Keys.Any(n => n.Contains("mesma camada")) && plan.Notes.Keys.Any(n => n.Contains("Blend Style")) &&
            plan.Notes.Keys.Any(n => n.Contains("Light2D local")), "Limites e diagnósticos das luzes 2D.");

        UnityConversion Probe(string yaml) => new(project, catalog, project.Objects("scenes").First(),
            [UnityDocument.Parse("Ensaio", ".unity", GuidOf(644), yaml)]);
        string Local(int n, string layers = "ffffffff", string extra = "") =>
            Light(n, layers, type: 3) + extra;
        const string savedMask = "0000000078563412ffffffffeb32a4f8i";
        var packed = Probe(Local(10, savedMask) + Light(20, savedMask));
        Check(packed.Scenes.Single().Objects("entities").Count(e => e["light"] != null &&
            e["light"].A("spriteLayers").Select(v => v!.GetValue<int>()).SequenceEqual([0, 0x12345678, -1, -123456789])) == 2,
            "Leitura da máscara com sufixo inteiro sem truncar o identificador.");
        var cones = Probe(Local(10, "[16777217,-1]", """
              m_PointLightOuterRadius: 7.25
              m_PointLightInnerRadius: 1.45
              m_PointLightOuterAngle: 112
              m_PointLightInnerAngle: 46
              m_FalloffIntensity: 0.35
            """ + "\n") +
            Local(20, "00000000", "  m_PointLightOuterRadius: -1\n  m_PointLightInnerRadius: 4\n  m_PointLightOuterAngle: -11\n  m_PointLightInnerAngle: 8\n  m_FalloffIntensity: 3\n") +
            Local(30, extra: "  m_PointLightOuterRadius: 2e9\n  m_PointLightInnerRadius: 2e8\n  m_PointLightOuterAngle: 400\n  m_FalloffIntensity: NaN\n") +
            Local(40, extra: "  m_PointLightOuterRadius: 0x40400000\n  m_PointLightOuterAngle: 45\n  m_Enabled: 0\n") +
            Local(50, extra: "  m_OverlapOperation: 1\n  m_LightCookieSprite: {fileID: 21300000}\n  m_ShadowIntensityEnabled: 1\n") +
            Light(60, "00000000", type: 1) + Light(70, "00000000", type: 2) + Light(80, "00000000", type: 5) +
            Light(90, "00000000", style: 2, type: 3));
        JsonNode? Cone(int n) => cones.Scenes.Single().Objects("entities").Single(e => e.S("name") == "Item" + n)["light"];
        Check(cones.Scenes.Single().S("mode") == "2D" && Cone(10).S("type") == "spot2d" &&
            Cone(10).N("range") == 7.25 && Math.Abs(Cone(10).N("innerRadius") - 1.45) < 1e-5 &&
            Cone(10).N("outerAngle2D") == 112 && Cone(10).N("innerAngle2D") == 46 &&
            Math.Abs(Cone(10).N("falloff2D") - .35) < 1e-5 && !Cone(10).B("shadows", true) &&
            Cone(10).A("spriteLayers").Select(v => v!.GetValue<int>()).SequenceEqual([16777217, -1]),
            "Raio, cone e camadas de uma Spot 2D.");
        Check(Cone(20).N("range") == 0 && Cone(20).N("innerRadius") == 0 &&
            Cone(20).N("outerAngle2D") == 0 && Cone(20).N("innerAngle2D") == 0 && Cone(20).N("falloff2D") == 1 &&
            Cone(30).N("range") == 1e6 && Cone(30).N("innerRadius") == 1e6 && Cone(30).N("outerAngle2D") == 360 &&
            Cone(30).N("falloff2D") == .5 && Cone(40).N("range") == 3 && Cone(40).N("innerAngle2D") == 45 &&
            !Cone(40).B("enabled", true), "Limites e valores inválidos de Spot 2D.");
        Check(new[] { 60, 70, 80, 90 }.All(n => Cone(n) == null) &&
            new[] { "Freeform", "Sprite", "Provider", "Blend Style", "mistura própria", "textura de projeção", "sem sombras" }
                .All(word => cones.Notes.Keys.Any(n => n.Contains(word))) &&
            !cones.Notes.Keys.Any(n => n.Contains("mesma camada")), "Efeitos sem suporte e falsos conflitos de luz global.");
        string eight = string.Concat(Enumerable.Range(1, 8).Select(i => Local(10 * i)));
        var within = Probe(eight + Local(90, "00000000") + Local(100, extra: "  m_Enabled: 0\n") +
            Local(110, "[]") + Local(120, extra: "  m_PointLightOuterAngle: 0\n") + Light(130, "ffffffff") +
            Local(140).Replace("r: 0.5, g: 0, b: 1", "r: 0, g: 0, b: 0"));
        Check(!within.Notes.Keys.Any(n => n.Contains("mesma camada")) &&
            Probe(eight + Local(90)).Notes.Keys.Any(n => n.Contains("8 luzes locais")), "Orçamento de luzes por camada.");
        Check(Probe(Local(10)).Scenes.Single().S("mode") == "2D" &&
            Probe(Local(10, extra: "  m_Enabled: 0\n")).Scenes.Single().S("mode") == "3D",
            "A luz local ativa deve identificar a cena 2D sem virar luz de cena 3D.");
        string lamp3d = NodeYaml(20) + "--- !u!108 &22\nLight:\n  m_GameObject: {fileID: 20}\n  m_Type: 2\n";
        Check(Probe(Local(10) + lamp3d).Scenes.Single().S("mode") == "3D" &&
            Probe(Local(10) + lamp3d.Replace("m_Name: Item20", "m_Name: Item20\n  m_IsActive: 0")).Scenes.Single().S("mode") == "2D",
            "Somente a luz 3D ativa deve impedir a detecção da cena 2D pela Spot.");
        var prefab = UnityDocument.Parse("Lanterna", ".prefab", GuidOf(645), Local(10));
        var instance = UnityDocument.Parse("Estação", ".unity", GuidOf(646), $$"""
            --- !u!1001 &301
            PrefabInstance:
              m_Modification:
                m_TransformParent: {fileID: 0}
                m_Modifications:
                - target: {fileID: 12, guid: {{prefab.Guid}}, type: 3}
                  propertyPath: m_PointLightOuterRadius
                  value: 14
                  objectReference: {fileID: 0}
                - target: {fileID: 12, guid: {{prefab.Guid}}, type: 3}
                  propertyPath: m_PointLightOuterAngle
                  value: 65
                  objectReference: {fileID: 0}
              m_SourcePrefab: {fileID: 100100000, guid: {{prefab.Guid}}, type: 3}
            """);
        var linked = new UnityConversion(project, catalog, project.Objects("scenes").First(), [prefab, instance]);
        var copy = linked.Scenes.Single().Objects("entities").Single(e => e["light"] != null)["light"]!;
        Check(linked.Prefabs.Single().Objects("entities").Single()["light"].N("range") == 5 &&
            copy.N("range") == 14 && copy.N("innerAngle2D") == 65 && copy.N("outerAngle2D") == 65 &&
            !linked.Notes.Keys.Any(n => n.Contains("Substituição de prefab")), "Substituições da Spot alteraram a origem ou geraram um falso aviso.");
        Console.WriteLine("Light2D · materiais, camadas exatas, limites e colisões OK.");
    }

    static void Light2DScenes(string root)
    {
        SpriteLightImport(root);
        const string camera = """
            --- !u!1 &1
            GameObject:
              m_Name: Main Camera
              m_TagString: MainCamera
            --- !u!4 &2
            Transform:
              m_GameObject: {fileID: 1}
            --- !u!20 &3
            Camera:
              m_GameObject: {fileID: 1}
              orthographic: 1
            --- !u!1 &4
            GameObject:
              m_Name: Global Light 2D
            --- !u!4 &5
            Transform:
              m_GameObject: {fileID: 4}
            """;
        const string light = """
            --- !u!114 &6
            MonoBehaviour:
              m_GameObject: {fileID: 4}
              m_Enabled: 1
              m_Script: {fileID: 11500000, guid: 073797afb82c5a1438f328866b10b3f0, type: 3}
              m_LightType: 4
            """;
        const string cube = """
            --- !u!33 &7
            MeshFilter:
              m_GameObject: {fileID: 4}
              m_Mesh: {fileID: 10202}
            --- !u!23 &8
            MeshRenderer:
              m_GameObject: {fileID: 4}
            """;
        string scene = camera + "\n" + light;
        var package = Package("Light2D",
            [.. Group(86, "Assets/Modelo.unity", Encoding.UTF8.GetBytes(scene.Replace("Global Light 2D", "Luar"))),
             .. Group(87, "Assets/Orto.unity", Encoding.UTF8.GetBytes(camera)),
             .. Group(88, "Assets/Malha.unity", Encoding.UTF8.GetBytes(scene + "\n" + cube)),
             .. Group(89, "Assets/Desligada.unity", Encoding.UTF8.GetBytes(scene.Replace("m_Enabled: 1", "m_Enabled: 0"))),
             .. Group(90, "Assets/Perspectiva.unity", Encoding.UTF8.GetBytes(scene.Replace("orthographic: 1", "orthographic: 0"))),
             .. Group(91, "Assets/Facho.unity", Encoding.UTF8.GetBytes(scene.Replace("m_LightType: 4", "m_LightType: 3") +
                "\n  m_PointLightOuterRadius: 7.25\n  m_PointLightInnerRadius: 1.5\n  m_PointLightOuterAngle: 112\n  m_PointLightInnerAngle: 46\n  m_FalloffIntensity: 0.35\n  m_ApplyToSortingLayers: ffffffffi\n"))]);
        var (plan, valid) = Task.Run(() => ConvertPackage(root, [package])).GetAwaiter().GetResult();
        string Mode(string title) => valid.Item("scenes", plan.Scenes.Single(s => s.S("name") == title).S("id")).S("mode");
        Check(Mode("Modelo") == "2D", "Light2D ativa identifica a cena 2D sem depender do nome ou de sprites.");
        foreach (string title in new[] { "Orto", "Malha", "Desligada", "Perspectiva" })
            Check(Mode(title) == "3D", "Cena 3D classificada como 2D: " + title);
        JsonNode Lamp(string title) => valid.Item("scenes", plan.Scenes.Single(s => s.S("name") == title).S("id"))!
            .Objects("entities").Single(e => e["light"] != null)["light"]!;
        Check(Lamp("Modelo").S("type") == "global2d" && Lamp("Modelo")["spriteLayers"] == null &&
            !Lamp("Desligada").B("enabled", true), "Reabertura da luz global ou habilitação da Light2D.");
        var cone = Lamp("Facho");
        Check(Mode("Facho") == "2D" && cone.S("type") == "spot2d" && cone.N("range") == 7.25 && cone.N("innerRadius") == 1.5 &&
            cone.N("outerAngle2D") == 112 && cone.N("innerAngle2D") == 46 && Math.Abs(cone.N("falloff2D") - .35) < 1e-5 &&
            cone.A("spriteLayers").Single()!.GetValue<int>() == -1, "A Spot 2D perdeu campos na validação do projeto.");
        Check(plan.Notes.Keys.Any(n => n.Contains("Light2D")) && !plan.Notes.Keys.Any(n => n.Contains("script omitido")),
            "Light2D precisa de aviso próprio, sem solicitar o código do pacote URP.");
        Console.WriteLine("Light2D do URP e distinção entre cenas 2D e 3D OK.");
    }

    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Directory.CreateDirectory("fixtures");
        if (args.Contains("--physics-only"))
        {
            ImportedPhysics(args[0]);
            return;
        }
        if (args.Contains("--settings-only"))
        {
            RenderSettingsChecks(args[0]);
            foreach (string path in args.Skip(1).Where(s => s != "--settings-only"))
            {
                var result = UnityRenderSettings.Inspect([path]) ?? throw new InvalidDataException("Projeto sem configurações.");
                foreach (var row in result.Reports) Console.WriteLine(row);
            }
            return;
        }
        EventImport(args[0]);
        if (args.Contains("--events-only")) return;
        RenderSettingsChecks(args[0]);
        RenamedBatch(args[0]);
        Rejections();
        Resources(args[0]);
        Pipelines(args[0]);
        CameraVolumes(args[0]);
        SkyboxChecks(args[0]);
        ScreenChecks();
        Capsules(args[0]);
        ImportedPhysics(args[0]);
        Light2DScenes(args[0]);
        foreach (var filename in args.Skip(1)) ExternalPackage(args[0], filename);
    }
}
