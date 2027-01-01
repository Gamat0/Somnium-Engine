// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    int checks;
    JsonObject Catalog = new();
    JsonObject? ActiveEntity => scene.Item("entities", selected);
    void PickEntity(string id) => selected = id;
    void FocusSelection() { }
    void Check(bool pass, string label)
    {
        if (!pass) throw new InvalidOperationException(label);
        checks++;
    }
    void Refuse(Action action, string label, string reason = "")
    {
        try { action(); }
        catch (InvalidDataException ex)
        {
            Check(ex.Message.Contains(reason), label + "   " + ex.Message);
            return;
        }
        throw new InvalidOperationException("Entrada aceita   " + label);
    }

    void RoundTrip(JsonObject original, byte[][] views, byte[][] images, byte[] output)
    {
        var (doc, bin) = Unpack(output);
        Check(ModelInfo.Inspect(output) is { Triangles: 11520, Vertices: 5917, Clips: 2 }, "Malha e clipes");
        Check(doc.A("buffers").Count == 1 && doc["buffers"]![0]!["uri"] == null, "Buffer BIN único");
        int used = doc["buffers"]![0]!["byteLength"]!.GetValue<int>();
        Check(output.Length % 4 == 0 && bin.Length - used is >= 0 and <= 3, "Alinhamento final");
        Check(doc.Objects("bufferViews").All(v => v.N("buffer") == 0 && v.N("byteOffset") % 4 == 0), "Offsets após fusão");
        foreach (string field in new[] { "asset", "scene", "scenes", "nodes", "meshes", "accessors", "animations",
                "skins", "materials", "textures", "samplers", "extras" })
            Check(JsonNode.DeepEquals(doc[field], original[field]), "Sem alterações em " + field);
        var allViews = doc.A("bufferViews");
        for (int i = 0; i < views.Length; ++i)
            Check(Slice(allViews[i], bin).SequenceEqual(views[i]), "Buffer " + i);
        var refs = doc.A("images");
        Check(refs.Count == images.Length + 1 && refs[0].S("name") == "Linho", "Metadados das imagens");
        Check(allViews.Count == views.Length + 5 && refs[1].N("bufferView") == refs[5].N("bufferView"), "Imagem compartilhada");
        for (int i = 0; i < refs.Count; ++i)
        {
            int index = refs[i]!["bufferView"]!.GetValue<int>();
            Check(refs[i]!["uri"] == null && refs[i].S("mimeType") == (i is 0 or 3 ? "image/jpeg" : "image/png"), "MIME " + i);
            Check(Slice(allViews[index], bin).SequenceEqual(images[i == 5 ? 1 : i]), "Textura preservada " + i);
        }
    }

    void Inline(JsonObject triangle, byte[] buffer)
    {
        foreach (string encoding in new[]
        {
            "data:application/octet-stream;base64," + Convert.ToBase64String(buffer),
            "data:application/gltf-buffer," + string.Concat(buffer.Select(b => "%" + b.ToString("X2")))
        })
        {
            JsonObject data = triangle.DeepClone().AsObject();
            data["buffers"]![0]!["uri"] = encoding;
            File.WriteAllText("fonte/inline.gltf", data.ToJsonString());
            var (doc, bin) = Unpack(AssetPayload.ReadFile("fonte/inline.gltf").Bytes());
            Check(doc["scenes"]![0]!["nodes"]![0]!.GetValue<int>() == 0 && bin.AsSpan(0, buffer.Length).SequenceEqual(buffer),
                "Dados embutidos e cena implícita");
        }

        var (sparse, bytes) = Unpack(new GlbFixture().Strip(secondSet: true).Bytes());
        sparse["buffers"]![0]!["uri"] = "data:application/gltf-buffer;base64," + Convert.ToBase64String(bytes);
        File.WriteAllText("fonte/faixa.gltf", sparse.ToJsonString());
        var result = Unpack(AssetPayload.ReadFile("fonte/faixa.gltf").Bytes());
        Check(result.Bin.SequenceEqual(bytes) && JsonNode.DeepEquals(sparse["accessors"], result.Doc["accessors"]),
            "Alvos esparsos e segundo conjunto de juntas");
    }

    void InvalidInput(JsonObject original)
    {
        const string path = "fonte/entrada.gltf";
        void Bad(string label, Action<JsonObject> alter, string reason = "")
        {
            var doc = original.DeepClone().AsObject();
            alter(doc);
            File.WriteAllText(path, doc.ToJsonString());
            Refuse(() => AssetsLibrary.Import(project, [path]), label, reason);
        }
        static void Change(JsonObject doc, string uri) => doc["buffers"]![0]!["uri"] = uri;
        foreach (string uri in new[]
        {
            "../externa/base.bin", "..\\externa\\base.bin", "%2e./externa/base.bin", "%2e%2e%2fexterna/base.bin",
            "%252e%252e/externa/base.bin", "https://127.0.0.1/base.bin", "//localhost/base.bin",
            "file:///C:/base.bin", "file%3A%2F%2F%2FC%3A/base.bin", @"\\localhost\share\base.bin",
            Path.GetFullPath("externa/base.bin"), "/base.bin", "C:base.bin", "C%3Abase.bin", "base.bin:arquivo",
            "base.bin%3a%3a$DATA", "base.bin.", "base.bin%20", "base.bin#fragmento", "base.bin?x=1",
            "NUL", "AUX.bin", "CONIN$", "COM1.foo", "LPT².txt", "base%00.bin", "base%C0%AF.bin",
            "base%2.bin", "base%GG.bin", "pasta%2fbase.bin", "pasta%5cbase.bin", "atalho/base.bin", "duplo.bin"
        }) Bad(uri, doc => Change(doc, uri), "arquivos locais");
        Refuse(() => AssetPayload.ReadFile(@"\\localhost\share\modelo.gltf"), "Raiz UNC", "arquivos locais");
        Refuse(() => AssetPayload.ReadFile(@"\\?\C:\modelo.gltf"), "Dispositivo Windows", "arquivos locais");
        Bad("URI de imagem externa", d => d["images"] = new JsonArray(new JsonObject { ["uri"] = "../externa/base.bin" }),
            "arquivos locais");
        Bad("Extensão externa", d => d["extensions"] = new JsonObject { ["extra"] = new JsonObject { ["uri"] = "teste.bin" } },
            "referência de arquivo");
        Bad("URI ausente", d => d["buffers"]![0]!.AsObject().Remove("uri"));
        Bad("URI numérica", d => d["buffers"]![0]!["uri"] = 42, "URI");
        Bad("Lista inválida", d => d["extensionsRequired"] = new JsonObject(), "estrutura");
        Bad("Arquivo ausente", d => Change(d, "ausente.bin"));
        Bad("Base64 inválido", d => Change(d, "data:application/octet-stream;base64,###="));
        Bad("Dados incompletos", d => Change(d, "data:application/octet-stream,%2"));
        Bad("Tipo inválido", d => Change(d, "data:image/png;base64,AA=="));
        Bad("Versão 1.0", d => d["asset"]!["version"] = "1.0");
        Bad("Versão mínima", d => d["asset"]!["minVersion"] = "2.1");
        Bad("Tamanho divergente", d => d["buffers"]![0]!["byteLength"] = 40, "byteLength");
        Bad("Estouro inteiro", d => d["buffers"]![0]!["byteLength"] = 2147483647);
        Bad("Limite de conversão", d => d["buffers"]![0]!["byteLength"] = AssetPayload.FileLimit, "32 MiB");
        Bad("Origem negativa", d => d["bufferViews"]![0]!["buffer"] = -1);
        Bad("Offset fora do buffer", d => d["bufferViews"]![1]!["byteOffset"] = 37);
        Bad("Tamanho zero", d => d["bufferViews"]![0]!["byteLength"] = 0);
        Bad("Referência cruzada", d =>
        {
            d.A("buffers").Add(d["buffers"]![0]!.DeepClone());
            d["bufferViews"]![1]!["byteOffset"] = 40;
        }, "buffer de origem");
        Bad("Referência a imagem futura", d =>
        {
            d["accessors"]![1]!["bufferView"] = 2;
            d["images"] = new JsonArray(new JsonObject { ["uri"] = "normal.png" });
        });
        Bad("Sem triângulos", d => d["meshes"]![0]!["primitives"]![0]!["mode"] = 1);
        Bad("Accessor muito grande", d => d["accessors"]![0]!["count"] = 42000);
        Bad("Passo inválido", d => d["bufferViews"]![0]!["byteStride"] = 13);
        Bad("Índice de cena", d => d["scene"] = 17);
        Bad("Árvore circular", d => d["nodes"]![0]!["children"] = new JsonArray(0), "circular");
        Bad("Filho ausente", d => d["nodes"]![0]!["children"] = new JsonArray(2));
        Bad("Objeto usado como lista", d => d["nodes"]![0]!["children"] = new JsonObject(), "estrutura");
        Bad("Esqueleto ausente", d => d["nodes"]![0]!["skin"] = 0);
        Bad("Articulação repetida", d => d["skins"] = new JsonArray(new JsonObject { ["joints"] = new JsonArray(0,0) }));
        Bad("Matriz de ligação", d => d["skins"] = new JsonArray(new JsonObject
            { ["joints"] = new JsonArray(0), ["inverseBindMatrices"] = 0 }), "Matrizes");
        Bad("Pesos sem alvo", d => d["meshes"]![0]!["weights"] = new JsonArray(1f), "pesos");
        Bad("UV inválida", d => d["meshes"]![0]!["primitives"]![0]!["attributes"]!["TEXCOORD_0"] = 0, "TEXCOORD_0");
        Bad("Amostras de animação", d => d["animations"] = new JsonArray(new JsonObject
        {
            ["samplers"] = new JsonArray(new JsonObject { ["input"] = 0, ["output"] = 0 }),
            ["channels"] = new JsonArray(new JsonObject { ["sampler"] = 0,
                ["target"] = new JsonObject { ["node"] = 0, ["path"] = "rotation" } })
        }), "Amostragem");
        Bad("Extensão obrigatória desconhecida", d => d["extensionsRequired"] = new JsonArray("KHR_draco_mesh_compression"));
        Bad("Meshopt", d => d["bufferViews"]![0]!["extensions"] = new JsonObject { ["EXT_meshopt_compression"] = new JsonObject() });
        Bad("Imagem inválida", d => d["images"] = new JsonArray(new JsonObject { ["uri"] = "base.bin" }));
        Bad("MIME divergente", d => d["images"] = new JsonArray(new JsonObject { ["uri"] = "normal.png", ["mimeType"] = "image/jpeg" }));
        Bad("Imagem duplicada", d => d["images"] = new JsonArray(new JsonObject { ["uri"] = "normal.png", ["bufferView"] = 0 }));
        Bad("Textura ausente", d => d["materials"] = new JsonArray(new JsonObject { ["normalTexture"] = new JsonObject { ["index"] = 1 } }));
        try
        {
            using (var large = File.Create("fonte/grande.bin")) large.SetLength(AssetPayload.FileLimit + 1L);
            using (var large = File.Create("fonte/grande.gltf")) large.SetLength(AssetPayload.FileLimit + 1L);
            Refuse(() => AssetPayload.ReadFile("fonte/grande.gltf"), "JSON acima de 32 MiB", "32 MiB");
            Bad("Binário extenso", d => Change(d, "grande.bin"), "32 MiB");
            Bad("Imagem extensa", d => d["images"] = new JsonArray(new JsonObject { ["uri"] = "grande.bin" }), "32 MiB");
        }
        finally
        {
            File.Delete("fonte/grande.bin");
            File.Delete("fonte/grande.gltf");
        }
        File.WriteAllText(path, original.ToJsonString().Replace("\"version\":", "\"version\":\"2.0\",\"version\":"));
        Refuse(() => AssetsLibrary.Import(project, [path]), "Chave duplicada");
        string snapshot = project.ToJsonString();
        Refuse(() => AssetsLibrary.Import(project, ["fonte/triângulo.gltf", path]), "Lote parcialmente inválido");
        Check(project.ToJsonString() == snapshot && saved == 0, "Transação preservada");
        Refuse(() => AssetsLibrary.Import(project, ["fonte/triângulo.gltf", "externa/base.bin"]), "Binário sem vínculo");
        Refuse(() => AssetsLibrary.Import(project, ["fonte/base.bin"]), "Binário isolado");
    }

    void Tests()
    {
        string library = Path.GetFullPath("../d3d12/Library");
        Catalog = Read(Path.Combine(library, "catalog.json"));
        project = Read(Path.Combine(library, "flat.somnium"));
        scene = project.Objects("scenes").First();
        Directory.SetCurrentDirectory(Directory.CreateDirectory(warp ? "warp" : "gpu").FullName);
        Check(AssetPayload.Filter().Contains("*.gltf") && AssetPayload.Filter("model").Contains("*.gltf"), "Filtro de arquivo");
        var (doc, views, images) = FlagFiles();
        var (triangle, triBytes) = Triangle();
        var paths = new[] { "fonte/tecido.GLTF", "fonte/geometria.gltf", "fonte/triângulo.gltf", "fonte/base.bin",
            "fonte/mapas da ilha/Linho âmbar.jpg", "fonte/normal.png", "fonte/vértices.bin", "fonte/outros dados.bin" };
        var before = paths.ToDictionary(p => p, File.ReadAllBytes);
        var asset = AssetPayload.ReadFile("fonte/tecido.GLTF");
        Check(asset.Kind == "model" && asset.Name == "tecido.glb", "GLB do glTF");
        RoundTrip(doc, views, images, asset.Bytes());
        Inline(triangle, triBytes);
        InvalidInput(triangle);
        var mesh = ModelingFiles.Open("fonte/triângulo.gltf", 0, out bool editable);
        Check(mesh.Faces.Length == 1 && !editable, "Modelagem estática");
        Refuse(() => ModelingFiles.Open("fonte/tecido.GLTF", 0), "Cópia estática de animação");
        int count = project.A("assets").Count;
        ImportFiles([paths[6], .. paths[..3], paths[3], paths[7]]);
        WaitForImport();
        Check(project.A("assets").Count == count + 3 && saved == 1 && folder == "models", "Importar e validar o lote");
        string currentId = selectedAsset;
        ImportFiles(paths[..3]);
        WaitForImport();
        Check(saved == 1 && selectedAsset == currentId, "Reaproveitar os recursos");
        var imported = project.Objects("assets").Single(f => f.S("name") == "tecido.glb");
        var pure = project.Objects("assets").Single(f => f.S("name") == "geometria.glb");
        Check(asset.Content == imported.S("data"), "Preservação no projeto");
        File.WriteAllBytes("geometria.glb", AssetPayload.From(pure).Bytes());
        File.WriteAllBytes("tecido.glb", asset.Bytes());
        var revised = AssetsLibrary.Revise(project, currentId, "Nova malha", asset, false);
        Check(revised.Draft.Item("assets", currentId).S("data") == asset.Content, "Substituição sem troca de ID");
        foreach (var file in before)
            Check(file.Value.SequenceEqual(File.ReadAllBytes(file.Key)), "Arquivo de origem intacto " + file.Key);
        Render(imported.S("id"));
        Console.WriteLine($"glTF   ·   {(warp ? "WARP" : "GPU")}   ·   {checks} verificações");
    }
}
