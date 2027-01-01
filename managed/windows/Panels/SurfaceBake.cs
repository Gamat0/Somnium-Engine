// SPDX-License-Identifier: MIT
using System.Runtime.InteropServices;
using System.Drawing.Imaging;
namespace Somnium.Windows;

// Trabalho em BGRA de 8 bits. Os mapas contêm medidas lineares e não usam
// correção gama. O vermelho do ORM é oclusão, verde rugosidade e azul metal.
internal static class SurfaceBake
{
    internal readonly record struct Source(JsonObject? File, int Channel = 0, bool Invert = false, byte Value = 255);
    static byte[] Pixels(JsonObject file, int w, int h)
    {
        using var bitmap = TextureDecoder.Decode(SceneData.Decode(file.S("data")));
        using var scaled = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(scaled))
        {
            g.CompositingMode = CompositingMode.SourceCopy;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            using var edge = new ImageAttributes();
            edge.SetWrapMode(WrapMode.TileFlipXY);
            g.DrawImage(bitmap, new Rectangle(0, 0, w, h), 0, 0, bitmap.Width, bitmap.Height, GraphicsUnit.Pixel, edge);
        }
        var data = new byte[4 * w * h];
        var bits = scaled.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try { Marshal.Copy(bits.Scan0, data, 0, data.Length); }
        finally { scaled.UnlockBits(bits); }
        return data;
    }
    internal static Bitmap Build(int width, int height, Source[] sources, bool normals, float intensity = 2, bool tile = true, bool invertY = false)
    {
        if (width is < 1 or > 4096 || height is < 1 or > 4096 || sources.Length != (normals ? 1 : 3) || !float.IsFinite(intensity))
            throw new InvalidDataException("Dimensão ou canais inválidos.");
        int w = width, h = height;
        byte[] output = new byte[4 * w * h];
        var decoded = new Dictionary<string, byte[]>();
        byte[] Gray(Source s)
        {
            byte[] values = new byte[w * h];
            if (s.File == null) Array.Fill(values, s.Value);
            else
            {
                if (!decoded.TryGetValue(s.File.S("id"), out var data))
                    data = decoded[s.File.S("id")] = Pixels(s.File, w, h);
                for (int i = 0, p = 0; i < values.Length; i++, p += 4)
                {
                    values[i] = s.Channel switch
                    {
                        1 => data[p + 2],
                        2 => data[p + 1],
                        3 => data[p],
                        4 => data[p + 3],
                        _ => (byte)((54 * data[p + 2] + 183 * data[p + 1] + 19 * data[p] + 128) / 256)
                    };
                }
            }
            if (s.Invert) for (int i = 0; i < values.Length; i++) values[i] = (byte)(255 - values[i]);
            return values;
        }
        if (normals)
        {
            byte[] value = Gray(sources[0]);
            int Edge(int a, int n) => tile ? (a < 0 ? n - 1 : a == n ? 0 : a) : Math.Clamp(a, 0, n - 1);
            static byte Encode(float n) => (byte)Math.Clamp((int)(128 + n * 127.5f), 0, 255);
            for (int y = 0; y < h; y++)
            {
                int upper = Edge(y - 1, h) * w, mid = y * w, lower = Edge(y + 1, h) * w;
                for (int x = 0; x < w; x++)
                {
                    int l = Edge(x - 1, w), r = Edge(x + 1, w);
                    float gx = value[upper + l] - value[upper + r] + 2 * (value[mid + l] - value[mid + r]) + value[lower + l] - value[lower + r];
                    float gy = value[upper + l] - value[lower + l] + 2 * (value[upper + x] - value[lower + x]) + value[upper + r] - value[lower + r];
                    gx *= intensity / (8 * 255); gy *= intensity * (invertY ? -1 : 1) / (8 * 255);
                    float norm = 1 / MathF.Sqrt(gx * gx + gy * gy + 1);
                    int i = (mid + x) * 4;
                    output[i] = Encode(norm); output[i + 1] = Encode(gy * norm); output[i + 2] = Encode(gx * norm); output[i + 3] = 255;
                }
            }
        }
        else
        {
            for (int c = 0; c < 3; c++)
            {
                var value = Gray(sources[c]);
                for (int i = 0; i < w * h; i++) output[4 * i + 2 - c] = value[i];
            }
            for (int i = 3; i < output.Length; i += 4) output[i] = 255;
        }
        var result = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        var dst = result.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        try { Marshal.Copy(output, 0, dst.Scan0, output.Length); }
        finally { result.UnlockBits(dst); }
        return result;
    }
    public static JsonObject Encode(Bitmap image, string id, string name)
    {
        using var stream = new MemoryStream();
        image.Save(stream, ImageFormat.Png);
        string data = "data:image/png;base64," + Convert.ToBase64String(stream.GetBuffer(), 0, (int)stream.Length);
        if (data.Length > 45000000) throw new InvalidDataException("A imagem gerada excede o limite de um recurso.");
        return new JsonObject { ["id"] = id, ["kind"] = "image", ["name"] = name, ["data"] = data };
    }
    public static void Assign(JsonObject material, string id, bool normals)
    {
        if (normals)
        {
            material["normalMap"] = id; material["normalScale"] = 1; material["relief"] = 0;
        }
        else
        {
            material["metalRoughMap"] = id; material["occlusionMap"] = id; material["occlusionStrength"] = 1;
            material["roughness"] = 1; material["metalness"] = 1; material["occlusion"] = 1;
        }
    }
}
