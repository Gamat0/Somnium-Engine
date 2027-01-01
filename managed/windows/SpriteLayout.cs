// SPDX-License-Identifier: MIT
using System.Text;

namespace Somnium.Windows;

// As coordenadas seguem a textura do Direct3D. A imagem começa no topo à
// esquerda e os índices avançam por linha, a partir de zero.
internal sealed record SpriteLayout(int Columns, int Rows, int Start, int End, int? Fixed, double Fps, bool Loop, bool PingPong)
{
    public int Count => Rows * Columns;
    public int LastStep => (End - Start) * (PingPong ? 2 : 1);
    public bool Moves => Fixed == null && Fps > 0 && End > Start;
    public static SpriteLayout From(JsonObject? mesh)
    {
        var sheet = mesh?["sheet"];
        int columns = Math.Clamp((int)sheet.N("columns", mesh.N("frames", 1)), 1, 512);
        int rows = Math.Clamp((int)sheet.N("rows", 1), 1, 512);
        int start = Math.Clamp((int)sheet.N("start"), 0, columns * rows - 1);
        int end = Math.Clamp((int)sheet.N("end", columns * rows - 1), start, columns * rows - 1);
        int? pinned = sheet?["fixed"] == null ? null : Math.Clamp((int)sheet.N("fixed"), 0, columns * rows - 1);
        return new(columns, rows, start, end, pinned, Math.Clamp(mesh.N("fps", 8), 0, 120),
            sheet.B("loop", true), sheet.B("pingpong"));
    }
    public SpriteLayout Resize(int columns, int rows)
    {
        int last = columns * rows - 1;
        return this with
        {
            Columns = columns,
            Rows = rows,
            Start = Math.Min(Start, last),
            End = End == Count - 1 ? last : Math.Min(End, last),
            Fixed = Fixed == null ? null : Math.Min(Fixed.Value, last)
        };
    }
    public JsonObject Apply(JsonObject mesh)
    {
        if (Columns is < 1 or > 512 || Rows is < 1 or > 512 || Start < 0 || End < Start || End >= Count ||
            Fixed is < 0 || Fixed >= Count || Fps is < 0 or > 120 || !double.IsFinite(Fps))
            throw new InvalidDataException("Revise os limites da grade, os quadros e a taxa de reprodução.");
        var sheet = new JsonObject
        {
            ["columns"] = Columns,
            ["rows"] = Rows,
            ["start"] = Start,
            ["end"] = End,
            ["loop"] = Loop,
            ["pingpong"] = PingPong
        };
        if (Fixed is int index) sheet["fixed"] = index;
        mesh["shape"] = "sprite";
        mesh["sheet"] = sheet;
        mesh["frames"] = 1;
        mesh["fps"] = Fps;
        return mesh;
    }

    // A mesma função que configura UVTransform no desenho D3D12 decide
    // os modos de repetição e o quadro exato no limite de dois intervalos.
    public int Frame(JsonObject mesh, double time)
    {
        var region = SceneData.TextureRegion(mesh, time);
        return (int)Math.Round(region.W * Rows) * Columns + (int)Math.Round(region.Z * Columns);
    }
    public RectangleF Region(Size size, int index)
    {
        float width = size.Width / (float)Columns, height = size.Height / (float)Rows;
        return new((index % Columns) * width, (index / Columns) * height, width, height);
    }
    public int Hit(RectangleF view, Point location)
    {
        if (!view.Contains(location) || view.Width <= 0 || view.Height <= 0) return -1;
        int x = Math.Clamp((int)((location.X - view.X) * Columns / view.Width), 0, Columns - 1);
        int y = Math.Clamp((int)((location.Y - view.Y) * Rows / view.Height), 0, Rows - 1);
        return y * Columns + x;
    }
}

internal sealed class SpritePlan
{
    public JsonObject Project { get; }
    public JsonObject Scene { get; }
    public JsonObject Target { get; }

    public static JsonObject Import(string path)
    {
        var file = new FileInfo(path);
        if (!file.Exists || file.Length is <= 0 or > 32 * 1024 * 1024) throw new InvalidDataException("Escolha uma imagem de até 32 MiB.");
        var data = File.ReadAllBytes(file.FullName);
        var bytes = data.AsSpan();
        string mime = bytes.StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) ? "png" :
            bytes.StartsWith(new byte[] { 255, 216, 255 }) ? "jpeg" :
            bytes.StartsWith("GIF87a"u8) || bytes.StartsWith("GIF89a"u8) ? "gif" :
            bytes.Length >= 12 && bytes.StartsWith("RIFF"u8) && bytes[8..].StartsWith("WEBP"u8) ? "webp" :
            throw new InvalidDataException("Use uma imagem PNG, JPEG, GIF ou WebP.");
        return new JsonObject
        {
            ["id"] = Id(),
            ["name"] = file.Name,
            ["kind"] = "image",
            ["data"] = "data:image/" + mime + ";base64," + Convert.ToBase64String(data)
        };
    }

    public SpritePlan(JsonObject project, JsonObject scene, JsonObject catalog, string targetId, JsonObject image,
        SpriteLayout layout, Size size, bool matchAspect)
    {
        if (size.Width < layout.Columns || size.Height < layout.Rows)
            throw new InvalidDataException("Cada célula precisa ter pelo menos um pixel em cada direção.");
        if (image.S("kind") != "image") throw new InvalidDataException("Escolha uma imagem do projeto.");
        Project = project.DeepClone().AsObject();
        Scene = Project.Item("scenes", scene.S("id")) ?? throw new InvalidDataException("A cena não está mais aberta.");
        string assetId = image.S("id");
        if (Project.Item("assets", assetId) == null)
        {
            if (Project.A("assets").Count >= 2000) throw new InvalidDataException("O projeto atingiu o limite de 2.000 recursos.");
            Project.A("assets").Add(image.DeepClone());
        }
        if (targetId == "")
        {
            if (Scene.A("entities").Count >= 8192) throw new InvalidDataException("A cena atingiu o limite de 8.192 objetos.");
            Target = catalog["entity"]!.DeepClone().AsObject();
            string name = Path.GetFileNameWithoutExtension(image.S("name")).Trim();
            if (name.Length == 0) name = "Sprite";
            Target["name"] = name;
            Target["id"] = Id();
            var mesh = catalog["defaults"]!["mesh"]!.DeepClone().AsObject();
            mesh["color"] = "#ffffff";
            mesh["unlit"] = true;
            mesh["cast"] = false;
            Target["mesh"] = mesh;
            Scene.A("entities").Add(Target);
        }
        else
        {
            Target = Scene.Item("entities", targetId) ?? throw new InvalidDataException("O objeto foi removido.");
            if (Target["mesh"].S("shape") != "sprite") throw new InvalidDataException("Escolha um sprite ou crie um objeto novo.");
        }
        var surface = layout.Apply(Target["mesh"]!.AsObject());
        surface["asset"] = assetId;
        if (matchAspect)
        {
            double ratio = size.Width * (double)layout.Rows / (size.Height * (double)layout.Columns);
            double oldX = AnimationClip.Read(Target, 6);
            double newX = Math.CopySign(Math.Abs(AnimationClip.Read(Target, 7)) * ratio, oldX);
            if (Math.Abs(newX) > 1e6) throw new InvalidDataException("A proporção excede a escala permitida.");
            Target["scale"]![0] = newX;
        }
        if (Encoding.UTF8.GetByteCount(Project.ToJsonString()) > 96L * 1024 * 1024)
            throw new InvalidDataException("O projeto com esta imagem ultrapassaria 96 MiB.");
    }
}
