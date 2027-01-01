// SPDX-License-Identifier: MIT
using System.Runtime.InteropServices;
namespace Somnium.Windows;

internal sealed partial class Studio
{
    internal sealed partial class UnityConversion
    {
        // WIC entrega BGRA direto. Desenhar com GDI+ antes de separar os canais
        // pode destruir o metal e a oclusão em texels de suavidade zero.
        readonly record struct Range01(float Min, float Max)
        {
            public byte Apply(float value) => (byte)Math.Clamp((int)MathF.Round(255 * Min + (Max - Min) * value), 0, 255);
            public static Range01 Full => new(0, 1);
        }
        // Os padrões são R, A e G para as máscaras convencionais. No Shader
        // Graph, cada saída da amostra pode ter outro papel. Preserve a
        // precisão em luz linear até o arredondamento da máscara de destino.
        readonly record struct MaskInput(int Offset, bool Srgb = false)
        {
            static readonly float[] ToLinear = Enumerable.Range(0, 256).Select(i =>
                i <= 10 ? i / 12.92f : 255 * MathF.Pow((i / 255f + .055f) / 1.055f, 2.4f)).ToArray();

            public float Read(byte[] row, int start)
            {
                byte b = row[start + Offset];
                return Srgb ? ToLinear[b] : b;
            }
        }

        readonly record struct Channels(string Base, string Metal, string Smooth, string Occlusion,
            Range01 Alpha, Range01 MetalRange, Range01 SmoothRange, Range01 OcclusionRange,
            MaskInput? MetalInput = null, MaskInput? SmoothInput = null, MaskInput? OcclusionInput = null);
        readonly Dictionary<Channels, string> baked = [];
        long generatedBytes;

        string Bake(Channels channels, string name)
        {
            if (baked.TryGetValue(channels, out var existing)) return existing;
            bool color = channels.Base != "";
            var metalInput = channels.MetalInput ?? new MaskInput(2);
            var smoothInput = channels.SmoothInput ?? new MaskInput(3);
            var occlusionInput = channels.OcclusionInput ?? new MaskInput(1);
            int width = 0, height = 0;
            byte[] output = [];
            foreach (var key in new[] { channels.Base, channels.Metal, channels.Smooth, channels.Occlusion }.Distinct())
            {
                if (key == "") continue;
                var data = Draft.Item("assets", key)!;
                using var source = TextureDecoder.Decode(SceneData.Decode(data.S("data")));
                int w = source.Width, h = source.Height;
                if (width == 0)
                {
                    width = Math.Min(w, 4096); height = Math.Min(h, 4096);
                    output = new byte[width * height * 4];
                    Array.Fill(output, (byte)255);
                }
                if (width != w || height != h)
                    Note($"Mapa de {name} reamostrado de {w} × {h} para {width} × {height}.");
                bool metal = key == channels.Metal, smooth = key == channels.Smooth, ao = key == channels.Occlusion;
                var bits = source.LockBits(new(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                bool changed = false;
                try
                {
                    byte[] row = new byte[4 * w];
                    for (int y = 0; y < height; y++)
                    {
                        int v = (2 * y + 1) * h / (2 * height);
                        Marshal.Copy(bits.Scan0 + v * bits.Stride, row, 0, row.Length);
                        for (int x = 0; x < width; x++)
                        {
                            int i = 4 * ((2 * x + 1) * w / (2 * width)), o = 4 * (y * width + x);
                            if (color)
                            {
                                output[o] = row[i]; output[o + 1] = row[i + 1]; output[o + 2] = row[i + 2];
                                output[o + 3] = channels.Alpha.Apply(row[i + 3]);
                                changed |= output[o + 3] != row[i + 3];
                            }
                            else
                            {
                                if (metal) output[o] = channels.MetalRange.Apply(metalInput.Read(row, i));
                                if (smooth) output[o + 1] = (byte)(255 - channels.SmoothRange.Apply(smoothInput.Read(row, i)));
                                if (ao) output[o + 2] = channels.OcclusionRange.Apply(occlusionInput.Read(row, i));
                            }
                        }
                    }
                }
                finally { source.UnlockBits(bits); }
                if (color && !changed && w == width && h == height) return baked[channels] = key;
            }
            using var image = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            var target = image.LockBits(new(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try { Marshal.Copy(output, 0, target.Scan0, output.Length); }
            finally { image.UnlockBits(target); }
            var file = SurfaceBake.Encode(image, Id(), Unique("assets", name + (color ? " · Base.png" : " · ORM.png")));
            var duplicate = Draft.Objects("assets").FirstOrDefault(a => a.S("data") == file.S("data"));
            if (duplicate != null) return baked[channels] = duplicate.S("id");
            if ((generatedBytes += file.S("data").Length) > 96L * 1024 * 1024)
                throw new InvalidDataException("As texturas convertidas excedem 96 MiB.");
            Draft.A("assets").Add(file);
            return baked[channels] = file.S("id");
        }
    }
}
