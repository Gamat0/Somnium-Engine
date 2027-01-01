// SPDX-License-Identifier: MIT
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Somnium.Windows;

// Windows Imaging Component usa os codecs registrados para o usuário,
// inclusive o WebP quando a extensão está instalada. O Bitmap resultante
// pode sobreviver ao stream, à fábrica e ao decodificador da primeira imagem.
internal static class TextureDecoder
{
    const string Codecs = "WindowsCodecs.dll";
    static readonly Guid Bgra32 = new("6fddc324-4e03-4bfe-b185-3d77768dc90f");

    [DllImport("shlwapi.dll", ExactSpelling = true)]
    static extern nint SHCreateMemStream([In] byte[] data, int length);
    [DllImport(Codecs, ExactSpelling = true)]
    static extern int WICCreateImagingFactory_Proxy(int sdkVersion, out nint factory);
    [DllImport(Codecs, ExactSpelling = true)]
    static extern int IWICImagingFactory_CreateDecoderFromStream_Proxy(
        nint factory, nint stream, nint vendor, int options, out nint decoder);
    [DllImport(Codecs, ExactSpelling = true)]
    static extern int IWICBitmapDecoder_GetFrame_Proxy(nint decoder, int index, out nint frame);
    [DllImport(Codecs, ExactSpelling = true)]
    static extern int IWICBitmapSource_GetSize_Proxy(nint frame, out int width, out int height);
    [DllImport(Codecs, ExactSpelling = true)]
    static extern int WICConvertBitmapSource(in Guid format, nint frame, out nint converted);
    [DllImport(Codecs, ExactSpelling = true)]
    static extern int IWICBitmapSource_CopyPixels_Proxy(nint source, nint rect, int stride, int size, nint dest);

    public static Bitmap Decode(byte[] bytes)
    {
        bool webp = bytes.Length >= 12 && bytes.AsSpan(0, 4).SequenceEqual("RIFF"u8) &&
                    bytes.AsSpan(8, 4).SequenceEqual("WEBP"u8);
        void Check(int hr)
        {
            if (hr >= 0) return;
            string reason = webp && hr == unchecked((int)0x88982f50)
                ? "O codec WebP do Windows não está disponível. Converta a imagem para PNG ou instale a extensão WebP."
                : $"O Windows não conseguiu decodificar a imagem (0x{hr:X8}).";
            throw new InvalidDataException(reason);
        }

        nint stream = 0, factory = 0, decoder = 0, frame = 0, converted = 0;
        try
        {
            Check(WICCreateImagingFactory_Proxy(0x236, out factory));
            stream = SHCreateMemStream(bytes, bytes.Length);
            if (stream == 0) throw new InvalidDataException("Não foi possível abrir a imagem.");
            Check(IWICImagingFactory_CreateDecoderFromStream_Proxy(factory, stream, 0, 0, out decoder));
            Check(IWICBitmapDecoder_GetFrame_Proxy(decoder, 0, out frame));
            Check(IWICBitmapSource_GetSize_Proxy(frame, out int width, out int height));
            if (width is < 1 or > 16384 || height is < 1 or > 16384 || (long)width * height > 67_108_864)
                throw new InvalidDataException("A imagem excede a capacidade do renderizador.");
            Check(WICConvertBitmapSource(in Bgra32, frame, out converted));
            var image = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            try
            {
                var bits = image.LockBits(new(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                try { Check(IWICBitmapSource_CopyPixels_Proxy(converted, 0, bits.Stride, bits.Stride * height, bits.Scan0)); }
                finally { image.UnlockBits(bits); }
                return image;
            }
            catch { image.Dispose(); throw; }
        }
        finally
        {
            if (converted != 0) Marshal.Release(converted);
            if (frame != 0) Marshal.Release(frame);
            if (decoder != 0) Marshal.Release(decoder);
            if (factory != 0) Marshal.Release(factory);
            if (stream != 0) Marshal.Release(stream);
        }
    }
}
