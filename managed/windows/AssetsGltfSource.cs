// SPDX-License-Identifier: MIT
using Microsoft.Win32.SafeHandles;
using System.Runtime.InteropServices;

namespace Somnium.Windows;

// Todas as leituras de uma importação passam pelo mesmo limite e pela mesma
// raiz. Não há resolução automática de URI com o navegador ou com a rede.
internal sealed class GltfSource
{
    readonly string directory;
    readonly ISet<string>? included;
    public readonly byte[] Json;

    public GltfSource(string path, ISet<string>? included)
    {
        this.included = included;
        string full = Path.GetFullPath(path);
        if (full.Length < 4 || !char.IsAsciiLetter(full[0]) || full[1] != ':' || full[2] != '\\' ||
            new DriveInfo(full[..3]).DriveType is not (DriveType.Fixed or DriveType.Removable or DriveType.CDRom or DriveType.Ram))
            throw LocalOnly();
        directory = Path.GetDirectoryName(full)!;
        if (!directory.EndsWith('\\')) directory += '\\';
        Json = ReadLocal(full, AssetPayload.FileLimit, null);
    }

    static InvalidDataException LocalOnly() => new(
        "Use arquivos locais na pasta do glTF ou em suas subpastas, sem links, URLs ou referências a outras pastas.");

    static void CheckName(string name)
    {
        if (name.Length is < 1 or > 255 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            name[^1] is '.' or ' ' || name.Any(char.IsControl)) throw LocalOnly();
        string stem = name.Split('.', 2)[0].TrimEnd().ToUpperInvariant();
        if (stem is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$" ||
            stem.Length == 4 && (stem[..3] is "COM" or "LPT") && "0123456789¹²³".Contains(stem[3]))
            throw LocalOnly();
    }

    string Resolve(string uri)
    {
        if (uri.Length is < 1 or > 32767 || uri.IndexOfAny(['\\', ':', '?', '#']) >= 0) throw LocalOnly();
        var parts = uri.Split('/');
        for (int n = 0; n < parts.Length; ++n)
        {
            var raw = parts[n];
            if (raw == ".") continue;
            for (int i = 0; i < raw.Length; ++i)
            {
                if (raw[i] != '%') continue;
                if (i + 2 >= raw.Length || !Uri.IsHexDigit(raw[i + 1]) || !Uri.IsHexDigit(raw[i + 2]))
                    throw LocalOnly();
                i += 2;
            }
            string segment = Uri.UnescapeDataString(raw);
            // Barras, nomes de dispositivo, dupla codificação e segmentos ".."
            // são rejeitados antes de consultar o sistema de arquivos.
            CheckName(segment);
            for (int i = 0; i + 2 < segment.Length; ++i)
                if (segment[i] == '%' && Uri.IsHexDigit(segment[i + 1]) && Uri.IsHexDigit(segment[i + 2]))
                    throw LocalOnly();
            parts[n] = segment;
        }
        string path = Path.GetFullPath(Path.Combine(directory, Path.Combine(parts)));
        if (!path.StartsWith(directory, StringComparison.OrdinalIgnoreCase) || path.Length <= directory.Length)
            throw LocalOnly();
        return path;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern uint GetFinalPathNameByHandleW(SafeFileHandle file, [Out] char[] name, uint capacity, uint flags);

    [StructLayout(LayoutKind.Sequential)]
    struct StandardInfo
    {
        public long AllocationSize, EndOfFile;
        public uint NumberOfLinks;
        public byte DeletePending, Directory;
    }

    [DllImport("kernel32.dll")]
    static extern bool GetFileInformationByHandleEx(SafeFileHandle file, int type, out StandardInfo info, int size);

    static void CheckLength(long size, int remaining, int? expected)
    {
        if (size < 1) throw new InvalidDataException("O glTF contém um arquivo ou bloco vazio.");
        if (size > AssetPayload.FileLimit) throw new InvalidDataException("O arquivo excede 32 MiB.");
        if (expected.HasValue && size != expected.Value)
            throw new InvalidDataException("O tamanho do buffer difere de byteLength no glTF.");
        if (size > remaining) throw new InvalidDataException("A conversão do glTF excede 32 MiB.");
    }

    static byte[] ReadLocal(string full, int remaining, int? expected)
    {
        string at = full[..3];
        foreach (string name in full[3..].Split('\\'))
        {
            CheckName(name);
            at = Path.Combine(at, name);
            if ((File.GetAttributes(at) & FileAttributes.ReparsePoint) != 0) throw LocalOnly();
        }
        using var stream = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.SequentialScan);
        // Confere o destino do próprio descritor aberto antes de ler os bytes.
        // Uma troca de diretório após a verificação dos componentes não autoriza
        // a leitura de um arquivo que tenha outro caminho final.
        var actual = new char[full.Length + 5];
        uint length = GetFinalPathNameByHandleW(stream.SafeFileHandle, actual, (uint)actual.Length, 0);
        if (length != actual.Length - 1 ||
            !actual.AsSpan(0, (int)length).Equals((@"\\?\" + full).AsSpan(), StringComparison.OrdinalIgnoreCase))
            throw LocalOnly();
        // Um hard link não tem o atributo ReparsePoint. Recuse arquivos com
        // vários nomes, pois outra entrada pode ficar fora da pasta escolhida.
        const int FileStandardInfo = 1;
        if (!GetFileInformationByHandleEx(stream.SafeFileHandle, FileStandardInfo, out var info, Marshal.SizeOf<StandardInfo>()) ||
            info.NumberOfLinks != 1 || info.Directory != 0 || info.DeletePending != 0) throw LocalOnly();
        CheckLength(info.EndOfFile, remaining, expected);
        byte[] bytes = new byte[(int)info.EndOfFile];
        stream.ReadExactly(bytes);
        return bytes;
    }

    public byte[] Fetch(string uri, int remaining, out string media, int? expected = null)
    {
        media = "";
        if (!uri.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
        {
            string path = Resolve(uri);
            var payload = ReadLocal(path, remaining, expected);
            if (expected.HasValue) included?.Add(path);
            return payload;
        }

        static InvalidDataException BadData() => new("URI de dados do glTF inválida. Use binário, PNG ou JPEG em Base64.");
        int split = uri.IndexOf(',');
        if (split is < 5 or > 128) throw BadData();
        media = uri[5..split].ToLowerInvariant();
        bool base64 = media.EndsWith(";base64", StringComparison.Ordinal);
        if (base64) media = media[..^7];
        if (expected.HasValue ? media is not ("" or "application/octet-stream" or "application/gltf-buffer")
                             : media is not ("image/png" or "image/jpeg" or "image/webp")) throw BadData();
        var text = uri.AsSpan(split + 1);
        if (base64)
        {
            if (text.Length == 0 || text.Length % 4 != 0) throw BadData();
            int count = text.Length / 4 * 3 - (text[^1] == '=' ? 1 : 0) - (text[^2] == '=' ? 1 : 0);
            CheckLength(count, remaining, expected);
            byte[] bytes = new byte[count];
            if (!Convert.TryFromBase64Chars(text, bytes, out int written) || written != count) throw BadData();
            return bytes;
        }

        // Uma data URI também pode representar octetos diretamente como %HH.
        int size = 0;
        for (int i = 0; i < text.Length; ++i)
        {
            if (text[i] == '%')
            {
                if (i + 2 >= text.Length || !Uri.IsHexDigit(text[i + 1]) || !Uri.IsHexDigit(text[i + 2])) throw BadData();
                i += 2;
            }
            else if (text[i] is < '!' or > '~' or '#') throw BadData();
            size++;
        }
        CheckLength(size, remaining, expected);
        byte[] decoded = new byte[size];
        for (int i = 0, j = 0; i < text.Length; ++i)
        {
            if (text[i] != '%') decoded[j++] = (byte)text[i];
            else
            {
                decoded[j++] = (byte)(Uri.FromHex(text[i + 1]) * 16 + Uri.FromHex(text[i + 2]));
                i += 2;
            }
        }
        return decoded;
    }
}
