// SPDX-License-Identifier: MIT
using System.Buffers.Binary;
using System.IO.Compression;

namespace Somnium.Windows;

// Mapas de altura representam dados lineares. O caminho PNG conserva os 16 bits
// sem passar pelos canais de 8 bits ou pela correção de cor de um Bitmap.
internal static class TerrainHeightmap
{
    const int Limit = 4097;
    static ReadOnlySpan<byte> Signature => [137, 80, 78, 71, 13, 10, 26, 10];
    static bool IsPng(string path) => ".png".Equals(Path.GetExtension(path), StringComparison.OrdinalIgnoreCase);

    static int Square(long count)
    {
        int side = (int)Math.Sqrt(count);
        if (side is < 2 or > Limit || side * side != count)
            throw new InvalidDataException("Use um mapa quadrado de 2 × 2 até 4097 × 4097. Confira os bits por amostra.");
        return side;
    }

    public static float[] Load(string path, int detail, int bits, bool bigEndian, bool flipY)
    {
        if (detail is < 2 or > 128) throw new ArgumentOutOfRangeException(nameof(detail));
        using var file = File.OpenRead(path);
        try
        {
            if (IsPng(path)) return ReadPng(file, detail, flipY);
            if (bits is not (8 or 16) || (bits == 16 && file.Length % 2 != 0))
                throw new InvalidDataException("Use RAW de 8 ou 16 bits sem cabeçalho, com amostras completas.");
            int side = Square(file.Length / (bits / 8));
            return ReadRows(file, detail, side, side, bits, 1, bigEndian, flipY, false);
        }
        catch (EndOfStreamException e) { throw new InvalidDataException("O mapa de alturas está incompleto.", e); }
    }

    // Só duas linhas descomprimidas são necessárias, mesmo para uma origem de 4097 × 4097.
    static float[] ReadRows(Stream stream, int detail, int width, int height, int bits, int channels,
        bool bigEndian, bool flipY, bool png)
    {
        int bytes = bits / 8, pixel = channels * bytes;
        int Channel(byte[] row, int pos) => bits == 8 ? row[pos] : bigEndian
            ? BinaryPrimitives.ReadUInt16BigEndian(row.AsSpan(pos)) : BinaryPrimitives.ReadUInt16LittleEndian(row.AsSpan(pos));
        double Value(byte[] row, int x)
        {
            int p = x * pixel;
            return channels <= 2 ? Channel(row, p) :
                .2126 * Channel(row, p) + .7152 * Channel(row, p + bytes) + .0722 * Channel(row, p + 2 * bytes);
        }
        var previous = new byte[width * pixel];
        var current = new byte[previous.Length];
        var result = new float[(detail + 1) * (detail + 1)];
        int target = 0;
        for (int y = 0; y < height; y++)
        {
            int filter = png ? stream.ReadByte() : 0;
            stream.ReadExactly(current);
            if (filter != 0) Unfilter(current, previous, pixel, filter);
            while (target <= detail && target * (height - 1) <= y * detail)
            {
                double dz = (target * (height - 1) - (y - 1) * detail) / (double)detail;
                int start = (flipY ? detail - target : target) * (detail + 1);
                for (int x = 0; x <= detail; x++)
                {
                    int column = x * (width - 1);
                    int x0 = column / detail, x1 = Math.Min(x0 + 1, width - 1);
                    double dx = column % detail / (double)detail;
                    double a = Value(previous, x0) * (1 - dx) + Value(previous, x1) * dx;
                    double b = Value(current, x0) * (1 - dx) + Value(current, x1) * dx;
                    result[start + x] = (float)((a * (1 - dz) + b * dz) / (bits == 8 ? 255 : 65535));
                }
                target++;
            }
            (previous, current) = (current, previous);
        }
        if (stream.ReadByte() != -1) throw new InvalidDataException("O mapa tem dados além da resolução declarada.");
        return result;
    }

    public static void Save(string path, float[] samples, int bits, bool bigEndian, bool flipY)
    {
        int side = Square(samples.Length);
        if (bits is not (8 or 16)) throw new InvalidDataException("Escolha 8 ou 16 bits por amostra.");
        if (samples.Any(h => !float.IsFinite(h))) throw new InvalidDataException("O mapa contém alturas inválidas.");
        bool png = IsPng(path);
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write))
            {
                void WriteRows(Stream output)
                {
                    var row = new byte[side * (bits / 8)];
                    for (int y = 0; y < side; y++)
                    {
                        int start = (flipY ? side - 1 - y : y) * side;
                        for (int x = 0; x < side; x++)
                        {
                            double h = Math.Clamp(samples[start + x], 0, 1);
                            if (bits == 8) row[x] = (byte)(h * 255 + .5);
                            else
                            {
                                ushort value = (ushort)(h * 65535 + .5);
                                if (png || bigEndian) BinaryPrimitives.WriteUInt16BigEndian(row.AsSpan(x * 2), value);
                                else BinaryPrimitives.WriteUInt16LittleEndian(row.AsSpan(x * 2), value);
                            }
                        }
                        if (png) output.WriteByte(0);
                        output.Write(row);
                    }
                }
                if (!png) WriteRows(file);
                else
                {
                    file.Write(Signature);
                    var header = new byte[13];
                    BinaryPrimitives.WriteInt32BigEndian(header, side);
                    BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), side);
                    header[8] = (byte)bits;
                    Chunk(file, "IHDR"u8, header);
                    using var data = new MemoryStream();
                    using (var z = new ZLibStream(data, CompressionLevel.Fastest, true)) WriteRows(z);
                    Chunk(file, "IDAT"u8, data.GetBuffer().AsSpan(0, (int)data.Length));
                    Chunk(file, "IEND"u8, []);
                }
            }
            File.Move(temp, path, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    static float[] ReadPng(Stream file, int detail, bool flipY)
    {
        Span<byte> prefix = stackalloc byte[8];
        Span<byte> checksum = stackalloc byte[4];
        file.ReadExactly(prefix);
        if (!prefix.SequenceEqual(Signature) || file.Length > 136L * 1024 * 1024)
            throw new InvalidDataException("O PNG é inválido ou excede 136 MiB.");
        int width = 0, height = 0, bits = 0, channels = 0;
        using var data = new MemoryStream();
        while (true)
        {
            file.ReadExactly(prefix);
            int length = BinaryPrimitives.ReadInt32BigEndian(prefix);
            var type = prefix[4..];
            if (length < 0 || length > file.Length - file.Position - 4 || width == 0 && !type.SequenceEqual("IHDR"u8))
                throw new InvalidDataException("Estrutura de PNG inválida.");
            var bytes = new byte[length];
            file.ReadExactly(bytes);
            file.ReadExactly(checksum);
            if (BinaryPrimitives.ReadUInt32BigEndian(checksum) != Crc(type, bytes))
                throw new InvalidDataException("O PNG está corrompido.");
            if (type.SequenceEqual("IHDR"u8))
            {
                if (length != 13 || width != 0) throw new InvalidDataException("Cabeçalho de PNG inválido.");
                width = BinaryPrimitives.ReadInt32BigEndian(bytes);
                height = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(4));
                bits = bytes[8];
                channels = bytes[9] switch { 0 => 1, 2 => 3, 4 => 2, 6 => 4, _ => 0 };
                if (width is < 2 or > Limit || height is < 2 or > Limit)
                    throw new InvalidDataException("O PNG deve ter de 2 a 4097 pixels por eixo.");
                if (bits is not (8 or 16) || channels == 0 || bytes[10] != 0 || bytes[11] != 0 || bytes[12] != 0)
                    throw new InvalidDataException("Use PNG cinza ou RGB de 8 ou 16 bits, sem paleta ou entrelaçamento.");
            }
            else if (type.SequenceEqual("IDAT"u8)) data.Write(bytes);
            else if (type.SequenceEqual("IEND"u8))
            {
                if (length != 0 || data.Length == 0 || file.Position != file.Length)
                    throw new InvalidDataException("Final de PNG inválido.");
                break;
            }
            else if ((type[0] & 32) == 0 && !type.SequenceEqual("PLTE"u8))
                throw new InvalidDataException("O PNG contém um bloco obrigatório desconhecido.");
        }
        data.Position = 0;
        using var z = new ZLibStream(data, CompressionMode.Decompress);
        return ReadRows(z, detail, width, height, bits, channels, true, flipY, true);
    }

    static void Unfilter(byte[] row, byte[] previous, int pixel, int filter)
    {
        static int Paeth(int a, int b, int c)
        {
            int x = Math.Abs(b - c), y = Math.Abs(a - c), z = Math.Abs(a + b - 2 * c);
            return x <= y && x <= z ? a : y <= z ? b : c;
        }
        for (int i = 0; i < row.Length; i++)
        {
            int left = i < pixel ? 0 : row[i - pixel], up = previous[i], corner = i < pixel ? 0 : previous[i - pixel];
            int prediction = filter switch
            {
                1 => left, 2 => up, 3 => (left + up) / 2, 4 => Paeth(left, up, corner),
                _ => throw new InvalidDataException("Filtro PNG inválido.")
            };
            row[i] = unchecked((byte)(row[i] + prediction));
        }
    }

    static void Chunk(Stream output, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        Span<byte> n = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(n, data.Length);
        output.Write(n); output.Write(type); output.Write(data);
        BinaryPrimitives.WriteUInt32BigEndian(n, Crc(type, data));
        output.Write(n);
    }
    static readonly uint[] CrcTable = Enumerable.Range(0, 256).Select(i =>
    {
        uint v = (uint)i;
        for (int k = 0; k < 8; k++) v = (v >> 1) ^ ((v & 1) == 0 ? 0u : 0xedb88320u);
        return v;
    }).ToArray();
    static uint Crc(ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        uint crc = uint.MaxValue;
        foreach (byte b in type) crc = CrcTable[(byte)(crc ^ b)] ^ (crc >> 8);
        foreach (byte b in data) crc = CrcTable[(byte)(crc ^ b)] ^ (crc >> 8);
        return ~crc;
    }
}
