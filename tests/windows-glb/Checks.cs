// SPDX-License-Identifier: MIT
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Somnium.Windows;

// Observações apenas no binário do teste. O buffer retornado é o mesmo
// selecionado para picking, envio ao Direct3D 12 e cálculo da iluminação.
public sealed partial class SceneRenderer
{
    internal (Geometry Geometry, DrawData Draw) Observe(string id, int primitive = 0)
    {
        var draw = pickable.Where(item => item.Id == id).ElementAt(primitive).Draw;
        return (geometries[draw.Mesh], draw);
    }
    internal int BufferCount => geometries.Count;
}

internal sealed class GlbChecks
{
    readonly SceneRenderer gpu;
    readonly string backend;
    readonly JsonObject project = new(), scene = new(), file = new();
    readonly List<string> warnings = [];
    readonly JsonObject left, right;
    int checks;

    void Check(bool test, string message)
    {
        if (!test) throw new InvalidDataException(message);
        checks++;
    }

    void Near(Vector3 actual, Vector3 expected, string test)
    {
        Check(Vector3.Distance(actual, expected) < .00015f, $"{test}   {actual} != {expected}");
    }

    static JsonObject Instance(string id, float x, string clip) => new()
    {
        ["id"] = id, ["active"] = true, ["position"] = new JsonArray(x, 0, 0),
        ["mesh"] = new JsonObject { ["shape"] = "model", ["asset"] = "sample", ["clip"] = clip, ["cast"] = true }
    };

    GlbChecks(SceneRenderer gpu, string backend)
    {
        this.gpu = gpu;
        this.backend = backend;
        gpu.Warning += message => warnings.Add(message);
        file["id"] = "sample";
        file["kind"] = "model";
        file["name"] = "Teste";
        project["assets"] = new JsonArray(file);
        left = Instance("A", -1.6f, "Alta");
        right = Instance("B", 1.6f, "Baixa");
        var camera = new JsonObject
        {
            ["id"] = "camera", ["position"] = new JsonArray(0,0,10),
            ["camera"] = new JsonObject { ["projection"] = "orthographic", ["size"] = 3.8 }
        };
        scene["camera"] = "camera";
        scene["ambient"] = "#ffffff";
        scene["background"] = "#192331";
        scene["entities"] = new JsonArray(camera, left, right);
        gpu.ShowSky = false;
        gpu.ShowGrid = false;
    }

    void Source(byte[] bytes)
    {
        file["data"] = "data:model/gltf-binary;base64," + Convert.ToBase64String(bytes);
        warnings.Clear();
    }

    void Frame(float t, string? clip = null, string? snapshot = null)
    {
        if (clip != null) left["mesh"]!["clip"] = clip;
        gpu.Render(project, scene, t, null);
        if (warnings.Count != 0) throw new InvalidDataException(string.Join("\n", warnings));
        if (snapshot != null)
        {
            using var frame = gpu.Capture();
            frame.Save(backend + "-" + snapshot + ".png", ImageFormat.Png);
        }
    }

    Vector3 Point(int vertex, string entity = "A", int primitive = 0) =>
        gpu.Observe(entity, primitive).Geometry.Vertices[vertex].Position;
    Vector3 Normal(int vertex) => gpu.Observe("A").Geometry.Vertices[vertex].Normal;

    void Collision(int count)
    {
        var body = PhysicsMesh.Bake(left, project);
        var points = body["vertices"]!.AsArray();
        var indices = body["indices"]!.AsArray();
        int index = 0;
        for (int part = 0; part < count; ++part)
        {
            var (geometry, draw) = gpu.Observe("A", part);
            foreach (int vertex in geometry.Indices)
            {
                var expected = Vector3.Transform(geometry.Vertices[vertex].Position, draw.World);
                var local = SceneData.Vec(points[(int)SceneData.Number(indices[index++])]);
                Near(Vector3.Transform(local, SceneData.Transform(left)), expected, "Posição física do GLB no espaço mundial");
            }
        }
        Check(indices.Count == index, "Todas as instâncias e primitivas do GLB estão na malha de colisão");
    }

    void Strip()
    {
        var strip = new GlbFixture().Strip();
        byte[] source = strip.Bytes();
        Source(source);
        if (backend == "gpu") File.WriteAllBytes("faixas.glb", source);
        Frame(0, "Alta", "inicio");
        Collision(1);
        var a = gpu.Observe("A");
        var b = gpu.Observe("B");
        Check(a.Draw.Mesh != b.Draw.Mesh && !ReferenceEquals(a.Geometry, b.Geometry), "Instâncias independentes");
        Check(a.Draw.Flags.HasFlag(DrawFlags.CastShadow) && a.Draw.Flags.HasFlag(DrawFlags.Unlit), "Sombras e material");
        Near(Point(0), new(-1, -.3f, 0), "Raiz");
        Near(Point(5), new(1, .3f, 0), "Matriz inversa de ligação");
        Near(a.Draw.World.Translation, new(-1.6f, 0, 0), "Transformação única da entidade");
        int buffers = gpu.BufferCount;
        Frame(.5f, "Alta", "duas-poses");
        Near(Point(5), new(1, .8f, 0), "Movimento da segunda articulação");
        Near(Point(5, "B"), new(1, -.2f, 0), "Outro clipe da mesma malha");
        Near(Point(1), new(0, -.05f, 0), "Mistura das influências");
        Near(Point(3), new(-1, .3f, 0), "Área imóvel");
        Check(gpu.Observe("A").Draw.Mesh == a.Draw.Mesh && gpu.Observe("B").Draw.Mesh == b.Draw.Mesh, "IDs estáveis");
        Check(ReferenceEquals(a.Geometry, gpu.Observe("A").Geometry), "Reuso dos vértices");
        var screen = gpu.ScreenPoint(new(-.7f, .55f, 0))!.Value;
        Check(gpu.Pick((int)screen.X, (int)screen.Y, true) == "A", "Picking acompanha a pele deformada");
        Frame(.5f, "Giro", "giro");
        static Vector3 Rotated(Vector3 p)
        {
            var pivot = new Vector3(.5f, 0, 0);
            return pivot + Vector3.Transform(p - pivot, Matrix4x4.CreateRotationZ(MathF.PI / 4));
        }
        Near(Point(5), Rotated(new(1, .3f, 0)), "Interpolação de quaternion");
        Frame(.5f, "Escala");
        Near(Normal(2), Vector3.Normalize(new Vector3(1 / 1.5f, 1 / .75f, 0)), "Normal em escala não uniforme");
        Frame(.5f, "Relevo");
        Near(Point(5), new(1.075f, .4f, 0), "Delta esparso");
        Near(Point(2), new(1.025f, -.325f, 0), "Segundo alvo");
        Near(Normal(5), Vector3.Normalize(new Vector3(0, .25f, 1)), "Normal interpolada do alvo");
        Frame(.5f, "Misto", "misto");
        Near(Point(5), Rotated(new(1.075f, .4f, 0)), "Morph antes da pose óssea");
        Frame(.49f, "Degrau");
        Near(Point(5), new(1, .3f, 0), "STEP antes da chave");
        Frame(.5f, "Degrau");
        Near(Point(5), new(1, 1.3f, 0), "STEP no instante da chave");
        Frame(.5f, "Curva");
        Near(Point(5), new(1.1125f, .45f, 0), "CUBICSPLINE para pesos");
        Near(Point(2), new(1.05f, -.35f, 0), "CUBICSPLINE intercala os alvos");
        Frame(.5f, "Raiz");
        Near(Point(5), new(1.25f, .55f, 0), "Hierarquia dos ossos");
        Frame(1.5f, "Alta");
        Near(Point(5), new(1, .8f, 0), "Repetição do clipe");
        Frame(-.5f, "Alta");
        Near(Point(5), new(1, .8f, 0), "Tempo negativo");
        Frame(.5f, "inexistente");
        Near(Point(5), new(1, .8f, 0), "Clipe padrão");
        for (int i = 0; i < 16; i++)
        {
            right["id"] = "nova" + i;
            Frame(i / 20f, "Misto");
        }
        Check(gpu.BufferCount == buffers, "Reciclagem de buffers ao remover e adicionar instâncias");
        right["id"] = "B";

        Source(new GlbFixture().Strip(secondSet: true).Bytes());
        Frame(.5f, "Alta");
        Near(Point(0), new(-1, -.05f, 0), "Segundo conjunto de juntas e pesos normalizados");

        var noInverse = new GlbFixture().Strip();
        noInverse.Skin.Remove("inverseBindMatrices");
        noInverse.Document.Remove("animations");
        noInverse.Item(2).Remove("translation");
        Source(noInverse.Bytes());
        Frame(0);
        Near(Point(5), new(1, .3f, 0), "Matriz de ligação ausente equivale à identidade");

        var withoutNormals = new GlbFixture().Strip();
        withoutNormals.Attributes.Remove("NORMAL");
        Source(withoutNormals.Bytes());
        Frame(.5f, "Alta");
        Near(Normal(4), Vector3.UnitZ, "Normal gerada pelos triângulos");
    }

    void StaticAndMorph()
    {
        var shape = new GlbFixture().Strip();
        shape.Item(0).Remove("skin");
        shape.Item(0).Remove("weights");
        shape.Item(0)["translation"] = new JsonArray(.15f, .1f, 0);
        shape.Item(1)["children"]!.AsArray().Add(3);
        shape.Document["nodes"]!.AsArray().Add(new JsonObject
        {
            ["mesh"] = 0, ["weights"] = new JsonArray(0, 1), ["translation"] = new JsonArray(-.2f, -.5f, 0)
        });
        Source(shape.Bytes());
        Frame(0, "Raiz");
        Collision(2);
        Frame(.1f, "Raiz");
        Near(Point(5), new(1.15f, .5f, 0), "Peso padrão da malha");
        Near(Point(5, "A", 1), new(1, .3f, 0), "Peso sobrescrito pelo nó");
        Near(Point(2, "A", 1), new(1.1f, -.4f, 0), "Malha compartilhada com pesos diferentes");
        Near(gpu.Observe("A", 1).Draw.World.Translation, new(-1.75f, -.45f, 0), "Composição de nós sem skin");
        Check(gpu.Observe("A", 1).Draw.Mesh != gpu.Observe("A").Draw.Mesh, "Buffers independentes por nó");
        shape.Document.Remove("animations");
        shape.Item(3).Remove("weights");
        shape.Mesh.Remove("weights");
        shape.Primitive.Remove("targets");
        shape.Attributes.Remove("JOINTS_0");
        shape.Attributes.Remove("WEIGHTS_0");
        Source(shape.Bytes());
        Frame(0);
        Check(gpu.Observe("A").Draw.Mesh == gpu.Observe("B").Draw.Mesh, "Geometria estática compartilhada");
        Near(gpu.Observe("A").Draw.World.Translation, new(-1.45f, .1f, 0), "Transformação de nó estático");
    }

    void InvalidInput()
    {
        void Fails(GlbFixture fixture, string label)
        {
            Source(fixture.Bytes());
            gpu.Render(project, scene, .3, null);
            Check(warnings.Count == 1, label);
            gpu.Render(project, scene, .4, null);
            Check(warnings.Count == 1, "Cache de falha " + label);
        }
        Fails(new GlbFixture().Strip(invalidJoint: true), "Articulação fora dos limites");
        Fails(new GlbFixture().Strip(invalidSparse: true), "Índice esparso fora dos limites");
        void Change(Action<GlbFixture> edit, string label)
        {
            var sample = new GlbFixture().Strip();
            edit(sample);
            Fails(sample, label);
        }
        Change(f => f.Skin["joints"] = new JsonArray(1, 1), "Articulação duplicada");
        Change(f => f.Skin["joints"] = new JsonArray(1, 9), "Nó inexistente");
        Change(f => f.Attributes.Remove("WEIGHTS_0"), "Faltam pesos");
        Change(f => f.Access(f.Attributes["JOINTS_0"])["normalized"] = true, "Índices normalizados");
        Change(f => f.Access(f.Attributes["WEIGHTS_0"])["count"] = 5, "Número de pesos diferente");
        Change(f => f.Access(f.Skin["inverseBindMatrices"])["count"] = 1, "Falta matriz de ligação");
        Change(f => f.Access(f.Skin["inverseBindMatrices"])["type"] = "VEC4", "Formato de matriz incorreto");
        Change(f => f.Access(f.Attributes["POSITION"])["byteOffset"] = int.MaxValue, "Offset inválido");
        Change(f => f.Access(f.Primitive["targets"]![0]!["POSITION"])["sparse"]!["count"] = 3, "Dados esparsos truncados");
        Change(f => f.Item(0)["weights"] = new JsonArray(1, 1, 1), "Número de alvos diferente");
        Change(f => f.Item(1)["children"] = new JsonArray(1), "Ciclo na hierarquia");
        Change(f => f.Document["animations"]![0]!["samplers"]![0]!["interpolation"] = "INVALID", "Interpolação desconhecida");
        Source(new GlbFixture().Strip().Bytes());
        Frame(.5f, "Alta");
        Near(Point(5), new(1, .8f, 0), "Substituir conteúdo inválido por uma malha válida");
    }

    void Flag()
    {
        var source = new GlbFixture().Flag().Bytes();
        Source(source);
        File.WriteAllBytes("bandeira.glb", source);
        scene["entities"]!.AsArray().Add(new JsonObject
        {
            ["id"] = "sun", ["position"] = new JsonArray(-1, 2, 3),
            ["light"] = new JsonObject { ["type"] = "sun", ["color"] = "#fff3de", ["power"] = 3.4f }
        });
        scene["power"] = 1.2f;
        right["mesh"]!["clip"] = "Retorno";
        Frame(.36f, "Vento", "bandeira-a");
        var sample = gpu.Observe("A");
        if (backend == "gpu")
        {
            foreach (var (id, name) in new[] { ("A", "Vento"), ("B", "Retorno") })
            {
                var vertices = gpu.Observe(id).Geometry.Vertices;
                File.WriteAllText(name + ".json", JsonSerializer.Serialize(vertices.Select(v =>
                    new[] { v.Position.X, v.Position.Y, v.Position.Z })));
            }
        }
        int count = sample.Geometry.Vertices.Length;
        Check(count == 97 * 61 && sample.Geometry.Indices.Length == 96 * 60 * 6, "Grade da bandeira");
        Check(sample.Geometry.Vertices[count / 2].UV == new Vector2(.5f, .5f), "UV central da bandeira");
        Check(sample.Geometry.Vertices.All(v => Math.Abs(v.Normal.Length() - 1) < .0001f), "Normais unitárias da bandeira");
        Check(Vector3.Distance(Point(count - 1), Point(count - 1, "B")) > .1f, "Clipes opostos da bandeira");
        var reference = sample.Geometry.Vertices.ToArray();
        Frame(1.12f, "Vento", "bandeira-b");
        Check(Vector3.Distance(Point(count - 1), reference[^1].Position) > .1f, "Deformação temporal da bandeira");
        Frame(2.36f, "Vento");
        Check(reference.Zip(sample.Geometry.Vertices, (a, b) => Vector3.Distance(a.Position, b.Position)).Max() < .0001f,
            "O laço da animação retorna à pose sem acumular deformação");
        Check(reference.Zip(sample.Geometry.Vertices, (a, b) => a.Color == b.Color && a.UV == b.UV).All(ok => ok),
            "UVs e cores preservados");
    }

    static void Run(bool warp)
    {
        using var panel = new Panel() { Size = new(768, 420) };
        using var renderer = new SceneRenderer(panel.Handle, panel.Width, panel.Height,
            Path.Combine(AppContext.BaseDirectory, "Shaders"), warp);
        var suite = new GlbChecks(renderer, warp ? "warp" : "gpu");
        suite.Strip();
        suite.StaticAndMorph();
        suite.InvalidInput();
        suite.Flag();
        Console.WriteLine($"OK   {suite.checks} verificações GLB   ·   {renderer.Adapter}");
    }

    static byte[] Pixels(Bitmap image)
    {
        var data = image.LockBits(new Rectangle(System.Drawing.Point.Empty, image.Size), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            var bytes = new byte[data.Stride * image.Height];
            Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
            return bytes;
        }
        finally { image.UnlockBits(data); }
    }

    static void Compare(string frame)
    {
        using var gpu = new Bitmap("gpu-" + frame + ".png");
        using var warp = new Bitmap("warp-" + frame + ".png");
        var a = Pixels(gpu);
        var b = Pixels(warp);
        int changed = 0, visible = 0;
        long difference = 0;
        for (int i = 0; i < a.Length; i += 4)
        {
            int error = Math.Abs(a[i] - b[i]) + Math.Abs(a[i + 1] - b[i + 1]) + Math.Abs(a[i + 2] - b[i + 2]);
            difference += error;
            if (error > 24) changed++;
            if (Math.Abs(a[i] - a[0]) + Math.Abs(a[i + 1] - a[1]) + Math.Abs(a[i + 2] - a[2]) > 40) visible++;
        }
        double count = a.Length / 4.0;
        double mean = difference / (count * 3);
        if (mean > 1.5 || changed / count > .01 || visible / count < .02)
            throw new InvalidDataException("Diferença de renderização em " + frame);
        Console.WriteLine($"OK   {frame}   ·   erro médio RGB {mean:0.0000} / 255   ·   {changed} pixels divergentes");
    }

    [STAThread]
    static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        try
        {
            if (!args.Contains("--warp")) Run(false);
            Run(true);
            if (!args.Contains("--warp"))
                foreach (string frame in new[] { "inicio", "duas-poses", "giro", "misto", "bandeira-a", "bandeira-b" }) Compare(frame);
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}
