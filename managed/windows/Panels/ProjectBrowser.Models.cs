// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Runtime.InteropServices;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    // No máximo 6,75 MiB de pixels. Não conservamos as malhas nem os dados do GLB.
    const int ModelThumbSize = 96, ModelThumbLimit = 192;
    sealed record ModelThumbnail(WeakReference<JsonNode> Source, Bitmap? Image)
    {
        public long Used;
    }
    readonly Dictionary<string, ModelThumbnail> modelThumbs = [];
    long modelThumbClock;
    int modelGeneration, visibleModelCells;
    bool modelLoading;

    void DisposeModelThumbs()
    {
        modelGeneration++;
        foreach (var thumb in modelThumbs.Values) thumb.Image?.Dispose();
        modelThumbs.Clear();
    }

    event Action? modelThumbnailReady;
    Bitmap? ModelThumb(ProjectEntry entry)
    {
        if (++visibleModelCells > ModelThumbLimit || entry.Data["data"] is not JsonNode source) return null;
        if (modelThumbs.TryGetValue(entry.Id, out var cached))
        {
            if (cached.Source.TryGetTarget(out var old) && ReferenceEquals(old, source))
            {
                cached.Used = ++modelThumbClock;
                return cached.Image;
            }
            cached.Image?.Dispose();
            modelThumbs.Remove(entry.Id);
        }
        // Sem fila de itens obsoletos ao rolar ou pesquisar. A próxima pintura
        // escolhe a primeira célula visível que ainda não tem uma prévia.
        if (!modelLoading)
            LoadModelThumb(entry.Id, new(source), AssetPayload.From(entry.Data), modelGeneration);
        return null;
    }

    async void LoadModelThumb(string id, WeakReference<JsonNode> source, AssetPayload payload, int generation)
    {
        modelLoading = true;
        Bitmap? image = null;
        try
        {
            // O trabalho em segundo plano usa apenas a cópia imutável do conteúdo.
            // O cache e os recursos GDI+ pertencem exclusivamente à thread da janela.
            var pixels = await Task.Run(() => RenderModelThumb(payload));
            if (generation != modelGeneration || IsDisposed || Disposing) return;
            if (pixels != null)
            {
                image = new Bitmap(ModelThumbSize, ModelThumbSize, PixelFormat.Format32bppArgb);
                var bits = image.LockBits(new(0, 0, ModelThumbSize, ModelThumbSize),
                    ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                try { Marshal.Copy(pixels, 0, bits.Scan0, pixels.Length); }
                finally { image.UnlockBits(bits); }
            }
            if (modelThumbs.Count >= ModelThumbLimit)
            {
                var oldest = modelThumbs.MinBy(pair => pair.Value.Used);
                oldest.Value.Image?.Dispose();
                modelThumbs.Remove(oldest.Key);
            }
            modelThumbs[id] = new(source, image) { Used = ++modelThumbClock };
            image = null;
        }
        finally
        {
            image?.Dispose();
            modelLoading = false;
            if (!IsDisposed && !Disposing) modelThumbnailReady?.Invoke();
            if (!IsDisposed && !Disposing && tab == 1 && showProject && assetSpacing >= 32)
                bottom.Invalidate();
        }
    }

    static int[]? RenderModelThumb(AssetPayload payload)
    {
        try
        {
            var mesh = ModelingFiles.ReadGlb(payload.Bytes(), true, out _);
            return mesh == null ? null : RasterModelThumb(mesh);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Arquivos animados, inválidos ou acima dos limites do modelador
            // conservam o ícone de modelo, sem novas tentativas a cada pintura.
            Debug.WriteLine($"Miniatura de {payload.Name}: {ex.Message}");
            return null;
        }
    }

    static int[]? RasterModelThumb(ModelingMesh mesh)
    {
        const int samples = 3, side = ModelThumbSize * samples;
        var size = new Size(side, side);
        var span = mesh.MaxPoint - mesh.MinPoint;
        float horizontal = Math.Max(span.X, span.Z);
        bool flat = Math.Min(span.X, span.Z) < .25f * span.Y;
        var camera = new ModelingCamera
        {
            Ortho = true, Target = mesh.Center, Distance = mesh.Radius,
            Yaw = span.Z > span.X * 1.4f ? 1.09f : .48f,
            Pitch = flat ? .14f : span.Y < horizontal * .22f ? .77f : span.Y > horizontal ? .24f : .43f
        };
        if (flat) camera.Yaw = span.Z > span.X ? 1.39f : .18f;
        camera.Prepare(size, mesh);

        // Enquadre o contorno projetado. Uma esfera desperdiçaria espaço
        // em peças estreitas ou com a origem longe do centro da geometria.
        var lo = new Vector2(float.MaxValue);
        var hi = new Vector2(float.MinValue);
        foreach (var point in mesh.Points)
        {
            var p = camera.Pixels(point - mesh.Center);
            lo = Vector2.Min(lo, p);
            hi = Vector2.Max(hi, p);
        }
        var center = (hi + lo) * .5f;
        camera.Target += center.X * camera.Right - center.Y * camera.Up;
        camera.Distance *= Math.Max(hi.X - lo.X, hi.Y - lo.Y) / (1.84f * camera.Extent.Y);
        if (camera.Distance < .00002f) return null;
        camera.Prepare(size, mesh);
        var depth = new ModelingDepth();
        depth.Update(camera, mesh);

        var key = Vector3.Normalize(-.65f * camera.Right + .86f * camera.Up + .68f * camera.Facing);
        var rim = Vector3.Normalize(camera.Right + .48f * camera.Up - .32f * camera.Facing);
        var colors = new int[mesh.Faces.Length];
        for (int i = 0; i < colors.Length; i++)
        {
            var normal = mesh.Normals[i];
            if (Vector3.Dot(normal, camera.Facing) < 0) normal = -normal;
            float diffuse = Math.Max(0, Vector3.Dot(normal, key));
            float edge = Math.Max(0, Vector3.Dot(normal, rim));
            float light = .57f + .55f * diffuse + .19f * edge;
            int color = mesh.Faces[i].Rgb;
            int Channel(int shift, float bias) => Math.Min(255, (int)(((color >> shift) & 255) * light + bias));
            colors[i] = Channel(16, 5 * diffuse) << 16 | Channel(8, 4) << 8 | Channel(0, 7 + 10 * edge);
        }

        // Redução 3 × 3 com cobertura alfa para preservar recortes finos.
        var pixels = new int[ModelThumbSize * ModelThumbSize];
        int covered = 0, brightness = 0;
        for (int y = 0; y < ModelThumbSize; y++)
        for (int x = 0; x < ModelThumbSize; x++)
        {
            int red = 0, green = 0, blue = 0, hits = 0;
            for (int dy = 0; dy < samples; dy++)
            for (int dx = 0; dx < samples; dx++)
            {
                int face = depth.FaceAt(new(x * samples + dx, y * samples + dy));
                if (face < 0) continue;
                int rgb = colors[face];
                red += rgb >> 16;
                green += rgb >> 8 & 255;
                blue += rgb & 255;
                hits++;
            }
            if (hits == 0) continue;
            int alpha = hits * 255 / (samples * samples);
            pixels[y * ModelThumbSize + x] = alpha << 24 | red / hits << 16 | green / hits << 8 | blue / hits;
            covered += hits;
            brightness += 3 * red + 6 * green + blue;
        }
        if (covered == 0) return null;

        // Compense silhuetas escuras e a perda de traços subpixel no painel
        // grafite. O ajuste só afeta a prévia, nunca as cores do recurso.
        float gain = Math.Clamp(1050f * covered / Math.Max(1, brightness), 1, 2);
        float coverage = Math.Clamp(.05f * side * side / covered, 1, 3);
        if (gain > 1 || coverage > 1)
            for (int i = 0; i < pixels.Length; i++)
            {
                int color = pixels[i];
                if (color == 0) continue;
                int Tint(int shift) => Math.Min(255, (int)(((color >> shift) & 255) * gain + 18 * (gain - 1)));
                int alpha = Math.Min(255, (int)((color >>> 24) * coverage));
                pixels[i] = alpha << 24 | Tint(16) << 16 | Tint(8) << 8 | Tint(0);
            }
        return pixels;
    }
}
