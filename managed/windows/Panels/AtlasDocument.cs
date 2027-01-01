// SPDX-License-Identifier: MIT
using System.Text;

namespace Somnium.Windows;

// Uma sessão é uma lista de referências às imagens já decodificadas.
// Cópias, rearranjos e o histórico local compartilham os mesmos pixels.
internal sealed class AtlasImage : IDisposable
{
    public string Name { get; }
    public string? PathOnDisk { get; }
    public Bitmap Pixels { get; }
    public long Area => (long)Pixels.Width * Pixels.Height;
    AtlasImage(string name, string? path, byte[] data)
    {
        Name = name;
        PathOnDisk = path;
        try { Pixels = TextureDecoder.Decode(data); }
        catch (InvalidDataException ex) { throw new InvalidDataException($"Falha ao abrir {name}. {ex.Message}", ex); }
    }
    public static AtlasImage Open(string path)
    {
        var file = new FileInfo(path);
        if (!file.Exists || file.Length is <= 0 or > 32 * 1024 * 1024)
            throw new InvalidDataException($"Escolha um PNG de até 32 MiB. Arquivo com problema • {file.Name}");
        var bytes = File.ReadAllBytes(file.FullName);
        if (!bytes.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
            throw new InvalidDataException($"O arquivo {file.Name} não é um PNG.");
        return new(file.Name, file.FullName, bytes);
    }
    public static AtlasImage FromAsset(JsonObject image)
    {
        if (image.S("kind") != "image") throw new InvalidDataException("Escolha uma textura do projeto.");
        return new(image.S("name"), null, SceneData.Decode(image.S("data")));
    }
    public void Dispose() => Pixels.Dispose();
    public override string ToString() => Name;
}

internal sealed class AtlasDocument : IDisposable
{
    public const int MaxFrames = 4096;
    public const long MaxArea = 67_108_864;
    sealed record State(AtlasImage[] Frames, int Selected);
    State current = new([], -1);
    readonly List<State> history = [], future = [];
    readonly HashSet<AtlasImage> pool = [];
    public IReadOnlyList<AtlasImage> Frames => current.Frames;
    public int Selected
    {
        get => current.Selected;
        set => current = current with { Selected = Frames.Count == 0 ? -1 : Math.Clamp(value, 0, Frames.Count - 1) };
    }
    public bool CanUndo => history.Count > 0;
    public bool CanRedo => future.Count > 0;

    public void AddFiles(IEnumerable<string> paths) => Append(paths.Select(AtlasImage.Open));
    public void AddTextures(IEnumerable<JsonObject> images) => Append(images.Select(AtlasImage.FromAsset));
    void Append(IEnumerable<AtlasImage> images)
    {
        var batch = new List<AtlasImage>();
        long pixels = Frames.Distinct().Sum(f => f.Area);
        try
        {
            foreach (var image in images)
            {
                batch.Add(image);
                if (batch.Count + Frames.Count > MaxFrames)
                    throw new InvalidDataException("A sequência aceita até 4.096 quadros.");
                pixels += image.Area;
                if (pixels > MaxArea)
                    throw new InvalidDataException("As imagens juntas ultrapassam 67.108.864 pixels (8.192 × 8.192).");
            }
        }
        catch
        {
            foreach (var frame in batch) frame.Dispose();
            throw;
        }
        if (batch.Count == 0) return;
        pool.UnionWith(batch);
        Commit([.. Frames, .. batch], Frames.Count);
    }

    public void Move(int to)
    {
        if (Selected < 0 || to < 0 || to >= Frames.Count || Selected == to) return;
        var rows = Frames.ToList();
        var current = rows[Selected]; rows.RemoveAt(Selected); rows.Insert(to, current);
        Commit([.. rows], to);
    }
    public void Sort()
    {
        if (Selected < 0) return;
        var ordered = Frames.Select((item, i) => (item, i))
            .OrderBy(x => x.item.Name, StringComparer.Create(CultureInfo.CurrentCulture, CompareOptions.IgnoreCase | CompareOptions.NumericOrdering)).ToList();
        Commit(ordered.Select(x => x.item).ToArray(), ordered.FindIndex(x => x.i == Selected));
    }
    public void Reverse()
    {
        if (Selected >= 0) Commit(Frames.Reverse().ToArray(), Frames.Count - Selected - 1);
    }
    public void Duplicate()
    {
        if (Selected < 0) return;
        if (Frames.Count >= MaxFrames) throw new InvalidDataException("A sequência aceita até 4.096 quadros.");
        var rows = Frames.ToList();
        rows.Insert(Selected + 1, rows[Selected]); Commit([.. rows], Selected + 1);
    }
    public void Remove()
    {
        if (Selected < 0) return;
        var rows = Frames.ToList(); rows.RemoveAt(Selected);
        Commit([.. rows], Math.Min(Selected, rows.Count - 1));
    }
    public void Clear() { if (Frames.Count > 0) Commit([], -1); }
    void Commit(AtlasImage[] rows, int selection)
    {
        if (rows.SequenceEqual(Frames)) { Selected = selection; return; }
        history.Add(current);
        if (history.Count > 40) history.RemoveAt(0);
        future.Clear();
        current = new(rows, selection);
        Collect();
        while (history.Count > 0 && pool.Sum(x => x.Area) > MaxArea)
        {
            history.RemoveAt(0);
            Collect();
        }
    }
    void Collect()
    {
        var live = history.Concat(future).Append(current).SelectMany(x => x.Frames).ToHashSet();
        foreach (var image in pool.Where(x => !live.Contains(x)).ToArray())
        {
            pool.Remove(image); image.Dispose();
        }
    }
    public void Undo(bool redo)
    {
        var stack = redo ? future : history;
        if (stack.Count == 0) return;
        (redo ? history : future).Add(current);
        current = stack[^1]; stack.RemoveAt(stack.Count - 1);
    }
    public void Dispose() { foreach (var image in pool) image.Dispose(); pool.Clear(); }
}

internal enum AtlasFit { Original, Contain, Stretch }
internal enum AtlasAnchor { Center, Bottom, Top }
internal sealed record AtlasOptions(int Columns = 0, int Width = 0, int Height = 0, int Border = 0,
    AtlasFit Fit = AtlasFit.Original, AtlasAnchor Anchor = AtlasAnchor.Center, double Fps = 12, bool Loop = true, bool PingPong = false);

internal sealed class AtlasGrid : IDisposable
{
    Bitmap? pixels;
    public Bitmap Pixels => pixels ??= Render();
    public IReadOnlyList<AtlasImage> Frames { get; }
    public SpriteLayout Layout { get; private set; }
    public Size Size { get; }
    public Size Cell { get; }
    readonly Rectangle[] destinations;
    public Rectangle Destination(int index) => destinations[index];
    public Rectangle Bounds(int index) => new((index % Layout.Columns) * Cell.Width, (index / Layout.Columns) * Cell.Height, Cell.Width, Cell.Height);

    public AtlasGrid(IReadOnlyList<AtlasImage> frames, AtlasOptions options)
    {
        if (frames.Count == 0) throw new InvalidDataException("Adicione quadros em PNG ou escolha texturas do projeto.");
        if (frames.Count > AtlasDocument.MaxFrames || options.Columns is < 0 or > 512 ||
            options.Border is < 0 or > 8191 || options.Width is < 0 or > 16384 || options.Height is < 0 or > 16384)
            throw new InvalidDataException("Revise as dimensões da célula, a margem e o número de colunas.");
        Frames = Array.AsReadOnly(frames.ToArray());
        var columns = options.Columns == 0 ? (int)Math.Ceiling(Math.Sqrt(frames.Count)) : options.Columns;
        var rows = (frames.Count - 1) / columns + 1;
        if (rows > 512) throw new InvalidDataException("A grade aceita até 512 linhas. Aumente o número de colunas.");
        Layout = new(columns, rows, 0, frames.Count - 1, null, options.Fps, options.Loop, options.PingPong);
        Layout.Apply(new JsonObject());
        int border = options.Border;
        int width = options.Width == 0 ? frames.Max(x => x.Pixels.Width) + 2 * border : options.Width;
        int height = options.Height == 0 ? frames.Max(x => x.Pixels.Height) + 2 * border : options.Height;
        int availableW = width - 2 * border, availableH = height - 2 * border;
        if (availableW < 1 || availableH < 1)
            throw new InvalidDataException("A margem ocupa a célula inteira. Reduza a margem ou aumente a célula.");
        Cell = new(width, height);
        Size = new(columns * width, rows * height);
        if (Size.Width > 16384 || Size.Height > 16384 || (long)Size.Width * Size.Height > AtlasDocument.MaxArea)
            throw new InvalidDataException("A folha excede 16.384 pixels por eixo ou 8.192 × 8.192 pixels ao todo.");
        destinations = new Rectangle[frames.Count];
        for (int i = 0; i < frames.Count; i++)
        {
            var source = frames[i].Pixels;
            int w = source.Width, h = source.Height;
            if (options.Fit == AtlasFit.Contain)
            {
                double factor = Math.Min((double)availableW / w, (double)availableH / h);
                w = Math.Max(1, (int)Math.Round(w * factor)); h = Math.Max(1, (int)Math.Round(h * factor));
            }
            else if (options.Fit == AtlasFit.Stretch) { w = availableW; h = availableH; }
            else if (w > availableW || h > availableH)
                throw new InvalidDataException($"Quadro {i} não cabe em tamanho original. Amplie a célula ou escolha Ajustar.");
            var cell = Bounds(i);
            int y = options.Anchor switch { AtlasAnchor.Top => 0, AtlasAnchor.Bottom => availableH - h, _ => (availableH - h) / 2 };
            destinations[i] = new(cell.X + border + (availableW - w) / 2, cell.Y + border + y, w, h);
        }
    }

    // Canal alfa independente. A cópia 1:1 inclui o RGB dos pixels de alfa
    // zero e não passa pela conversão de cores pré-multiplicadas do GDI+.
    Bitmap Render()
    {
        var atlas = new Bitmap(Size.Width, Size.Height, PixelFormat.Format32bppArgb);
        try { CopyPixels(atlas); return atlas; }
        catch { atlas.Dispose(); throw; }
    }
    unsafe void CopyPixels(Bitmap atlas)
    {
        var output = atlas.LockBits(new(Point.Empty, Size), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        try
        {
            for (int y = 0; y < Size.Height; y++)
                new Span<uint>((byte*)output.Scan0 + y * output.Stride, Size.Width).Clear();
            for (int i = 0; i < Frames.Count; i++)
            {
                var source = Frames[i].Pixels;
                var dest = Destination(i);
                int w = source.Width, h = source.Height;
                var input = source.LockBits(new(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try
                {
                    for (int y = 0; y < dest.Height; y++)
                    {
                        int sy = (2 * y + 1) * h / (2 * dest.Height);
                        var from = new ReadOnlySpan<uint>((byte*)input.Scan0 + sy * input.Stride, w);
                        var to = new Span<uint>((byte*)output.Scan0 + (y + dest.Y) * output.Stride + dest.X * 4, dest.Width);
                        if (w == dest.Width) from.CopyTo(to);
                        else for (int x = 0; x < dest.Width; x++) to[x] = from[(2 * x + 1) * w / (2 * dest.Width)];
                    }
                }
                finally { source.UnlockBits(input); }
            }
        }
        finally { atlas.UnlockBits(output); }
    }
    public byte[] Encode()
    {
        using var bytes = new MemoryStream();
        Pixels.Save(bytes, ImageFormat.Png);
        if (bytes.Length > 32 * 1024 * 1024)
            throw new InvalidDataException("O PNG excede 32 MiB. Reduza o tamanho ou salve a folha fora do projeto.");
        return bytes.ToArray();
    }
    public void Playback(double fps, bool loop, bool pingPong)
    {
        var updated = Layout with { Fps = fps, Loop = loop, PingPong = pingPong };
        updated.Apply(new JsonObject());
        Layout = updated;
    }
    public void Save(string path, bool overwrite)
    {
        string output = Path.GetFullPath(path);
        if (!output.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Escolha um arquivo com extensão .png.");
        if (Frames.Any(x => string.Equals(x.PathOnDisk, output, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Escolha um destino diferente dos PNGs de origem.");
        string tmp = Path.Combine(Path.GetDirectoryName(output)!, Id() + ".tmp");
        var stream = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (stream) Pixels.Save(stream, ImageFormat.Png);
            File.Move(tmp, output, overwrite);
        }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }
    public void Dispose() => pixels?.Dispose();
}

internal sealed class AtlasPlan
{
    public JsonObject Original { get; }
    public JsonObject OriginalScene { get; }
    public JsonObject Project { get; }
    public JsonObject Scene { get; }
    public JsonObject? Target { get; }
    public JsonObject Image { get; }
    public static string FileName(string name)
    {
        name = name.Trim();
        if (name.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) name = name[..^4].Trim();
        if (name.Length is < 1 or > 252 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.EndsWith('.'))
            throw new InvalidDataException("Escolha um nome válido de 1 a 252 caracteres para a folha.");
        return name + ".png";
    }
    public AtlasPlan(JsonObject project, JsonObject scene, JsonObject catalog, AtlasGrid grid, string name, bool sprite)
    {
        Original = project; OriginalScene = scene;
        string file = FileName(name);
        if (project.Objects("assets").Any(x => x.S("name").Equals(file, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Já existe um recurso com esse nome. Escolha outro nome para a folha.");
        if (project.A("assets").Count >= 2000) throw new InvalidDataException("O projeto já contém 2.000 recursos.");
        var png = grid.Encode();
        Image = new JsonObject { ["name"] = file, ["kind"] = "image", ["id"] = Id(), ["data"] = "data:image/png;base64," + Convert.ToBase64String(png) };
        if (sprite)
        {
            var plan = new SpritePlan(project, scene, catalog, "", Image, grid.Layout, grid.Size, true);
            Project = plan.Project; Scene = plan.Scene; Target = plan.Target;
        }
        else
        {
            Project = project.DeepClone().AsObject();
            Scene = Project.Item("scenes", scene.S("id")) ?? throw new InvalidDataException("A cena não está mais aberta.");
            Project.A("assets").Add(Image);
            if (Encoding.UTF8.GetByteCount(Project.ToJsonString()) > 96L * 1024 * 1024)
                throw new InvalidDataException("O projeto com esta folha ultrapassaria 96 MiB.");
        }
    }
}
