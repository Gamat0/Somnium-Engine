// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    int checks;
    void Check(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException(name);
        checks++;
    }
    void Reject(Action operation, string reason)
    {
        try { operation(); }
        catch (Exception e) when (e is InvalidDataException or FormatException or IOException or JsonException)
        { checks++; return; }
        throw new InvalidOperationException("Era necessário recusar " + reason);
    }

    static void WriteClip(string path)
    {
        using var file = new BinaryWriter(File.Create(path));
        const int frames = 1200;
        file.Write("RIFF"u8); file.Write(36 + 2 * frames); file.Write("WAVEfmt "u8);
        file.Write(16); file.Write((short)1); file.Write((short)1); file.Write(12000); file.Write(24000);
        file.Write((short)2); file.Write((short)16); file.Write("data"u8); file.Write(2 * frames);
        for (int i = 0; i < frames; i++) file.Write((short)0);
    }

    static void WriteImages()
    {
        using var image = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(image))
        {
            g.Clear(Color.CornflowerBlue);
            g.FillRectangle(Brushes.Gold, 12, 8, 8, 16);
        }
        image.Save("cor.png", ImageFormat.Png);
        image.Save("marca.jpg", ImageFormat.Jpeg);
        image.Save("outro.jpeg", ImageFormat.Jpeg);
        image.Save("amostra.gif", ImageFormat.Gif);
        image.Save("camada.tiff", ImageFormat.Tiff);
        image.Save("camada2.tif", ImageFormat.Tiff);
        image.Save("ceu.bmp", ImageFormat.Bmp);
        byte[] png = File.ReadAllBytes("cor.png");
        using var icon = new BinaryWriter(File.Create("simbolo.ico"));
        icon.Write((short)0); icon.Write((short)1); icon.Write((short)1);
        icon.Write((byte)32); icon.Write((byte)32); icon.Write((short)0);
        icon.Write((short)1); icon.Write((short)32); icon.Write(png.Length); icon.Write(22); icon.Write(png);
        using (var g = Graphics.FromImage(image)) g.Clear(Color.Tomato);
        image.Save("substituta.png", ImageFormat.Png);
    }

    static byte[] Rewrite(byte[] glb, Action<JsonObject> mutate)
    {
        int oldSize = BitConverter.ToInt32(glb, 12);
        var doc = JsonNode.Parse(glb.AsSpan(20, oldSize))!.AsObject();
        mutate(doc);
        var json = JsonSerializer.SerializeToUtf8Bytes(doc);
        int size = (json.Length + 3) & ~3;
        using var result = new MemoryStream();
        using var writer = new BinaryWriter(result);
        writer.Write(glb, 0, 8);
        writer.Write(glb.Length + size - oldSize);
        writer.Write(size);
        writer.Write(0x4e4f534a);
        writer.Write(json);
        while ((result.Length & 3) != 0) writer.Write((byte)' ');
        writer.Write(glb, 20 + oldSize, glb.Length - 20 - oldSize);
        return result.ToArray();
    }

    void Tests()
    {
        string library = Path.GetFullPath("../d3d12/Library");
        var catalog = Read(Path.Combine(library, "catalog.json"));
        project = Read(Path.Combine(library, "flat.somnium"));
        scene = project.Objects("scenes").First();
        int originalAssets = project.A("assets").Count, originalScripts = project.A("scripts").Count;
        Directory.SetCurrentDirectory(Directory.CreateDirectory(warp ? "warp" : "gpu").FullName);
        WriteImages();
        WriteClip("silencio.wav");
        File.WriteAllText("Teste.cs", "public class Teste { }", Encoding.UTF8);
        File.WriteAllText("Forma.obj", """
            # Forma côncava, índices negativos e UV
            mtllib NaoAbrir.mtl
            v -1 -1 0
            v 1 -1 0
            v 1 1 0
            v 0 0 0
            v -1 1 0
            vt 0 0
            vt 1 0
            vt 1 1
            vt 0.5 0.5
            vt 0 1
            vn 0 0 1
            f -5/1/1 -4/2/1 -3/3/1 -2/4/1 -1/5/1
            """);
        var converted = AssetPayload.ReadFile("Forma.obj");
        var bytes = converted.Bytes();
        var info = ModelInfo.Inspect(bytes);
        Check(converted.Kind == "model" && converted.Name == "Forma.glb", "Formato de saída do OBJ");
        Check(info.Triangles == 3 && info.Vertices == 9, "Triangular polígono côncavo");
        Check(info.Center == Vector3.Zero && Math.Abs(info.Radius - MathF.Sqrt(2)) < 1e-5f, "Limites do modelo");
        var moved = Rewrite(bytes, doc =>
        {
            doc["nodes"]![0]!["translation"] = new JsonArray(5, 1, 0);
            doc.A("nodes").Add(new JsonObject { ["scale"] = new JsonArray(2, 2, 2), ["children"] = new JsonArray(0) });
            doc["scenes"]![0]!["nodes"] = new JsonArray(1);
        });
        var bounds = ModelInfo.Inspect(moved);
        Check(bounds.Center == new Vector3(10, 2, 0) && Math.Abs(bounds.Radius - 2 * info.Radius) < .001f,
            "Enquadrar nós transformados");
        Reject(() => ModelInfo.Inspect(Rewrite(bytes, doc => doc["nodes"]![0]!["children"] = new JsonArray(0))), "hierarquia cíclica");
        Reject(() => ModelInfo.Inspect(Rewrite(bytes, doc => doc["accessors"]![0]!["count"] = 10000000)), "leitura além do buffer");
        var triangle = ObjConverter.Convert("v 0 0 0\nv 1 0 0\nv 0 1 0\nf 1 2 3"u8.ToArray());
        Check(ModelInfo.Inspect(triangle).Triangles == 1, "Gerar normais de OBJ simples");
        File.WriteAllBytes("Triangulo.glb", triangle);
        var wave = PcmInfo.Inspect(File.ReadAllBytes("silencio.wav"));
        Check(wave.Rate == 12000 && wave.Channels == 1 && wave.Frames == 1200 && wave.Bits == 16, "Inspeção de WAV");
        Reject(() => PcmInfo.Inspect(new byte[50]), "áudio desconhecido");
        Reject(() => ModelInfo.Inspect(bytes[..^1]), "GLB truncado");
        Reject(() => ObjConverter.Convert("v 0 0 0\nf 1 2 3"u8.ToArray()), "índice OBJ inexistente");
        Reject(() => ObjConverter.Convert("v 0 0 0\nv 1 0 0\nv 2 0 0\nf 1 2 3"u8.ToArray()), "triângulo degenerado");
        Reject(() => ObjConverter.Convert("v NaN 0 0"u8.ToArray()), "número não finito");
        Reject(() => ObjConverter.Convert("v 0 0 0"u8.ToArray()), "OBJ sem malha");
        File.WriteAllText("erro.png", "imagem inválida");
        File.WriteAllText("nao-suportado.txt", "teste");
        File.WriteAllText("nome com espaço.cs", "class Invalido {}");
        Reject(() => AssetPayload.ReadFile("erro.png"), "imagem corrompida");
        Reject(() => AssetPayload.ReadFile("nome com espaço.cs"), "nome C# inválido");
        Reject(() => AssetPayload.ReadFile("nao-suportado.txt"), "formato desconhecido");
        string[] files = ["cor.png", "marca.jpg", "outro.jpeg", "amostra.gif", "camada.tiff", "camada2.tif",
            "ceu.bmp", "simbolo.ico", "silencio.wav", "Forma.obj", "Triangulo.glb", "Teste.cs"];
        var originals = files.ToDictionary(path => path, File.ReadAllBytes);
        var before = project.ToJsonString();
        ImportFiles(["cor.png", "erro.png"]);
        Reject(WaitForImport, "lote parcial");
        Check(project.ToJsonString() == before && saved == 0, "Falha de lote mantém o projeto");
        ImportFiles(files);
        WaitForImport();
        Check(project.A("assets").Count - originalAssets == 11 && project.A("scripts").Count == originalScripts + 1, "Importação em lote");
        Check(saved == 1 && folder == "scripts" && project.Item("scripts", selectedAsset)!.S("name") == "Teste.cs", "Histórico e foco do último arquivo");
        ImportFiles(files);
        WaitForImport();
        Check(saved == 1 && project.A("assets").Count == originalAssets + 11, "Reimportação idêntica não cria cópias");
        File.Copy("substituta.png", "ceu.png", true);
        var collision = AssetsLibrary.Import(project, ["ceu.png"]);
        Check(collision.Draft.Item("assets", collision.Selected)!.S("name") == "ceu (2).png", "Nome já usado recebe sufixo");
        Check(!AssetsLibrary.Import(collision.Draft, ["ceu.png"]).Changed, "Reimportação do arquivo com sufixo");
        foreach (var name in new[] { "camada.png", "camada2.png", "ceu.png", "simbolo.png" })
        {
            var asset = project.Objects("assets").Single(a => a.S("name") == name);
            Check(asset.S("data").StartsWith("data:image/png;base64,"), name + " convertido");
            using var picture = TextureDecoder.Decode(AssetPayload.From(asset).Bytes());
            Check(picture.Size == new Size(32, 32), name + " decodificado");
        }
        string Key(string name) => project.Objects("assets").Single(a => a.S("name") == name).S("id");
        string color = Key("cor.png"), audio = Key("silencio.wav"), form = Key("Forma.glb"), script = selectedAsset;
        var target = catalog["entity"]!.DeepClone().AsObject();
        target["name"] = "Cubo";
        target["id"] = "obj";
        foreach (string field in new[] { "mesh", "ui", "sound" })
            target[field] = catalog["defaults"]![field]!.DeepClone();
        target["mesh"]!["asset"] = color;
        target["ui"]!["asset"] = color;
        target["ui"]!["type"] = "image";
        target["sound"]!["asset"] = audio;
        target["components"] = new JsonArray(new JsonObject
        {
            ["id"] = "componente", ["script"] = script, ["enabled"] = true, ["values"] = new JsonObject()
        });
        scene.A("entities").Add(target);
        Check(AssetsLibrary.References(project, color).Count == 2, "Referências de interface e malha");
        Check(AssetsLibrary.References(project, audio).Single().EntityId == "obj", "Vínculo de som");
        Check(AssetsLibrary.References(project, script).Single().SceneId == scene.S("id"), "Vínculo do script");
        var extra = project.DeepClone().AsObject();
        extra["materials"] = new JsonArray(new JsonObject { ["id"] = "mat", ["name"] = "Piso", ["asset"] = color });
        extra["prefabs"] = new JsonArray(new JsonObject { ["id"] = "pf", ["name"] = "Teste", ["entities"] = new JsonArray(target.DeepClone()) });
        Check(AssetsLibrary.References(extra, color).Count == 5, "Materiais e prefabs");
        Reject(() => AssetsLibrary.Revise(project, color, "cor", null, true), "exclusão de imagem em uso");
        Reject(() => AssetsLibrary.Revise(project, script, "script", null, true), "exclusão de script em uso");
        Reject(() => AssetsLibrary.Revise(project, color, "nome", converted, false), "troca de tipo");
        Reject(() => AssetsLibrary.Revise(project, color, " ", null, false), "nome vazio");
        var substitute = AssetPayload.ReadFile("substituta.png");
        Run("", () => UpdateAssets(() => AssetsLibrary.Revise(project, color, "Nova cor", substitute, false)));
        WaitForImport();
        var changed = AssetsLibrary.Find(project, color)!;
        Check(changed.S("name") == "Nova cor" && changed.S("data") == substitute.Content, "Substituir e renomear");
        Check(AssetsLibrary.References(project, color).Count == 2, "Conservar referências e ID");
        Check(saved == 2 && selectedAsset == color && folder == "textures", "Aplicar mudança no histórico");
        foreach (string id in new[] { color, form, audio, script })
            Preview(AssetsLibrary.Find(project, id)!);
        Run("", () => UpdateAssets(() => AssetsLibrary.Revise(project, form, "", null, true)));
        WaitForImport();
        Check(AssetsLibrary.Find(project, form) == null && saved == 3, "Excluir recurso livre");
        Check(files.All(path => originals[path].SequenceEqual(File.ReadAllBytes(path))), "Arquivos de origem preservados");
        Console.WriteLine($"OK   {checks} verificações de recursos   ·   {(warp ? "WARP" : "GPU")}");
    }

    void Preview(JsonObject item)
    {
        using var form = new AssetsEditor(project, item, warp);
        form.StartPosition = FormStartPosition.Manual;
        form.Location = new(-16000, -16000);
        form.Show();
        Application.DoEvents();
        form.Refresh();
        var panel = form.Controls.OfType<AssetsPreview>().Single();
        using var bitmap = new Bitmap(form.Width, form.Height);
        form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
        if (item.S("kind") == "model")
        {
            using var shot = panel.CaptureModel();
            var origin = panel.PointToScreen(Point.Empty);
            using var g = Graphics.FromImage(bitmap);
            g.DrawImageUnscaled(shot, origin.X - form.Left, origin.Y - form.Top);
            var blank = shot.GetPixel(2, 2);
            int pixels = 0;
            for (int y = 0; y < shot.Height; y += 8)
                for (int x = 0; x < shot.Width; x += 8)
                    if (blank != shot.GetPixel(x, y)) pixels++;
            Check(pixels > 30, "Malha OBJ visível na prévia D3D12");
        }
        bitmap.Save("resource-" + item.S("kind", "script") + ".png", ImageFormat.Png);
        Check(form.NewName == item.S("name"), "Janela de recurso " + item.S("name"));
        form.Hide();
    }
}
