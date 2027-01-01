// SPDX-License-Identifier: MIT
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Text.Json.Nodes;
using static Somnium.Windows.SceneData;

namespace Somnium.Windows;

public sealed partial class SceneRenderer
{
    readonly record struct TextureEntry(int Id, string Version);

    int ImageTexture(string asset, JsonObject file, bool linearData = false)
    {
        string key = (linearData ? "data:" : "image:") + asset;
        var data = file["data"];
        var previous = textures.GetValueOrDefault(key);
        if (previous.Id > 0 && ReferenceEquals(data, assetSources.GetValueOrDefault(key)))
            return previous.Id;
        var encoded = Text(data);
        int id = previous.Id;
        if (id == 0 || !string.Equals(encoded, previous.Version, StringComparison.Ordinal))
        {
            id = UploadImage(Decode(encoded), id, linearData);
            textures[key] = new(id, encoded);
        }
        assetSources[key] = data;
        return id;
    }

    int UploadImage(byte[] data, int id = 0, bool linearData = false)
    {
        using var image = TextureDecoder.Decode(data);
        if (id == 0) id = ++nextTexture;
        gpu.Texture(id, image, linearData);
        return id;
    }

    int TextTexture(string objectId, string label)
    {
        string key = "text:" + objectId;
        if (textures.TryGetValue(key, out var found) && found.Version == label) return found.Id;
        using var bitmap = new Bitmap(1024, 256, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.Clear(Color.Transparent);
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            using var font = new Font("Segoe UI", 170, FontStyle.Bold, GraphicsUnit.Pixel);
            using var format = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
                FormatFlags = StringFormatFlags.NoWrap,
            };
            var width = g.MeasureString(label, font, int.MaxValue, format).Width;
            g.TranslateTransform(512, 128);
            if (width > 1000) g.ScaleTransform(1000f / width, 1);
            g.DrawString(label, font, Brushes.White, 0, 0, format);
        }
        int id = found.Id == 0 ? ++nextTexture : found.Id;
        gpu.Texture(id, bitmap);
        textures[key] = new(id, label);
        return id;
    }
}
