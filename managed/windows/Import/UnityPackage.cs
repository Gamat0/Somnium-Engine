// SPDX-License-Identifier: MIT
using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace Somnium.Windows;

// A Unity grava um tar gzip. Cada pasta tem o GUID do recurso e os três
// arquivos podem aparecer em qualquer ordem. Nenhum nome vindo do tar passa
// por File, Directory ou pelo resolvedor de caminhos de modelos.
internal static class UnityPackage
{
    const int Block = 512, MaxGroups = 512, MaxHeaders = 2048;
    const long BatchLimit = 64L * 1024 * 1024;
    static readonly UTF8Encoding Utf8 = new(false, true);
    internal sealed record Asset(string Pathname, string Guid, string Hints, byte[] Contents);
    sealed class Parts
    {
        public byte[]? Contents;
        public string? Pathname, Meta;
    }

    static InvalidDataException Invalid(string detail) => new("Pacote da Unity inválido. " + detail);

    internal static List<Asset> Read(string path, HashSet<string> guids, List<string> notes,
        ref long expanded, ref long compressed)
    {
        string local = Path.GetFullPath(path);
        if (local.StartsWith(@"\\", StringComparison.Ordinal) || new DriveInfo(Path.GetPathRoot(local)!).DriveType == DriveType.Network ||
            (File.GetAttributes(local) & FileAttributes.ReparsePoint) != 0)
            throw Invalid("Selecione diretamente um arquivo local .unitypackage.");
        using var file = new FileStream(local, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (file.Length < 18 || (compressed += file.Length) > BatchLimit)
            throw Invalid("O lote de pacotes comprimidos deve ocupar até 64 MiB.");
        // O tamanho informado pelo gzip também é conferido durante a leitura.
        file.Seek(-4, SeekOrigin.End);
        Span<byte> trailer = stackalloc byte[4];
        file.ReadExactly(trailer);
        long length = BinaryPrimitives.ReadUInt32LittleEndian(trailer);
        if (length < Block * 2 || length % Block != 0) throw Invalid("Tamanho do tar incorreto.");
        if ((expanded += length) > BatchLimit) throw Invalid("O lote descompactado excede 64 MiB.");
        file.Position = 0;
        using var stream = new GZipStream(file, CompressionMode.Decompress);
        Dictionary<string, Parts> entries;
        try { entries = ReadTar(stream, length, notes); }
        catch (EndOfStreamException) { throw Invalid("O arquivo gzip foi interrompido antes do fim."); }
        catch (DecoderFallbackException) { throw Invalid("Caminhos e metadados precisam estar em UTF-8."); }
        var result = new List<Asset>();
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (guid, group) in entries)
        {
            if (!guids.Add(guid)) throw Invalid("GUID repetido no lote. " + guid);
            if (group.Pathname == null || group.Meta == null) throw Invalid("Faltam pathname ou asset.meta no grupo " + guid + ".");
            if (!paths.Add(group.Pathname)) throw Invalid("Dois recursos têm o mesmo caminho. " + group.Pathname);
            bool folder = CheckMeta(group.Meta, guid);
            if (folder)
            {
                if (group.Contents is { Length: > 0 }) throw Invalid("Uma pasta contém dados de arquivo.");
                continue;
            }
            if (group.Contents == null || group.Pathname == "Assets")
                throw Invalid("Faltam dados do recurso " + group.Pathname + ".");
            if (group.Pathname.EndsWith(".glb", StringComparison.OrdinalIgnoreCase)) EmbeddedModel(group.Contents);
            result.Add(new(group.Pathname, guid, group.Meta, group.Contents));
        }
        return result;
    }

    static Dictionary<string, Parts> ReadTar(Stream stream, long remaining, List<string> notes)
    {
        var groups = new Dictionary<string, Parts>(StringComparer.Ordinal);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Take(Span<byte> target)
        {
            if (target.Length > remaining) throw Invalid("Entrada maior que o espaço disponível no pacote.");
            stream.ReadExactly(target);
            remaining -= target.Length;
        }
        byte[] skip = new byte[8192];
        Span<byte> header = stackalloc byte[Block];
        while (true)
        {
            Take(header);
            if (header.IndexOfAnyExcept((byte)0) < 0)
            {
                // Dois blocos vazios encerram o tar. Não aceitar dados ocultos
                // depois do fim, mesmo se o gzip indicar um tamanho menor.
                do
                {
                    Take(header);
                    if (header.IndexOfAnyExcept((byte)0) >= 0) throw Invalid("Dados após o fim do tar.");
                } while (remaining > 0);
                if (stream.ReadByte() != -1) throw Invalid("O gzip contém dados excedentes.");
                return groups;
            }
            if (names.Count >= MaxHeaders) throw Invalid("O pacote ultrapassa 2048 entradas tar.");
            int checksum = 8 * 32;
            for (int i = 0; i < Block; i++) if (i is < 148 or >= 156) checksum += header[i];
            if (Octal(header.Slice(148, 8)) != checksum) throw Invalid("Soma de verificação tar incorreta.");
            if (!header.Slice(257, 5).SequenceEqual("ustar"u8) && header.Slice(257, 6).IndexOfAnyExcept((byte)0) >= 0)
                throw Invalid("Formato tar sem suporte.");
            long size = Octal(header.Slice(124, 12));
            if (size > AssetPayload.FileLimit) throw Invalid("Um arquivo excede 32 MiB.");
            if (size > remaining) throw Invalid("Dados de arquivo incompletos.");
            int count = (int)size;
            // Somente arquivos regulares e diretórios do formato básico.
            // Links, entradas especiais e substituições de nome não são seguidos.
            bool directory = header[156] == (byte)'5';
            if ((!directory && header[156] is not (0 or (byte)'0')) ||
                header.Slice(157, 100).IndexOfAnyExcept((byte)0) >= 0 ||
                header.Slice(345, 155).IndexOfAnyExcept((byte)0) >= 0)
                throw Invalid("Links, prefixos e extensões tar não são aceitos.");
            var raw = header[..100];
            int end = raw.IndexOf((byte)0);
            if (end >= 0 && raw[end..].IndexOfAnyExcept((byte)0) >= 0) throw Invalid("Nome tar ambíguo.");
            string name = Utf8.GetString(end < 0 ? raw : raw[..end]);
            bool root = directory && name is "." or "./";
            if (name.StartsWith("./", StringComparison.Ordinal)) name = name[2..];
            if (directory && name.EndsWith('/')) name = name[..^1];
            if (!names.Add(name)) throw Invalid("Entrada tar repetida.");
            if (root && count == 0) continue;
            if (name.Length < 32 || !ValidGuid(name[..32])) throw Invalid("Pasta com GUID inválido.");
            string guid = name[..32].ToLowerInvariant();
            if (directory)
            {
                if (name.Length != 32 || count != 0) throw Invalid("Pasta tar inválida.");
                continue;
            }
            if (name.Length < 34 || name[32] != '/' || !Segment(name[33..])) throw Invalid("Caminho tar inválido.");
            string member = name[33..];
            if (member is "pathname" or "asset" or "asset.meta")
            {
                if (!groups.TryGetValue(guid, out var group))
                {
                    if (groups.Count >= MaxGroups) throw Invalid("O pacote excede 512 grupos de recursos.");
                    groups.Add(guid, group = new Parts());
                }
                if (member == "pathname" && count > 4096 || member == "asset.meta" && count > 256 * 1024)
                    throw Invalid("Nome ou metadados muito extensos.");
                var data = new byte[count];
                Take(data);
                switch (member)
                {
                    case "asset": group.Contents = data; break;
                    case "asset.meta": group.Meta = Text(data); break;
                    case "pathname": group.Pathname = AssetPath(Text(data)); break;
                }
            }
            else
            {
                if (member != "preview.png") notes.Add("Entrada auxiliar desconhecida omitida do pacote.");
                for (int left = count; left > 0; left -= skip.Length) Take(skip.AsSpan(0, Math.Min(left, skip.Length)));
            }
            int padding = (Block - count % Block) % Block;
            Take(header[..padding]);
            if (header[..padding].IndexOfAnyExcept((byte)0) >= 0) throw Invalid("Preenchimento tar inválido.");
        }
    }

    static long Octal(ReadOnlySpan<byte> field)
    {
        bool started = false, finished = false;
        long value = 0;
        foreach (byte part in field)
        {
            if (part is 0 or 32) { if (started || part == 0) finished = true; continue; }
            if (finished || part is < 48 or > 55) throw Invalid("Campo numérico tar inválido.");
            value = value * 8 + part - 48;
            started = true;
        }
        if (!started) throw Invalid("Campo numérico tar vazio.");
        return value;
    }

    static string Text(byte[] bytes)
    {
        if (bytes.Contains((byte)0)) throw Invalid("Metadados com caractere NUL.");
        return Utf8.GetString(bytes).TrimStart('\uFEFF');
    }

    static bool Segment(string name)
    {
        if (name.Length is 0 or > 255 || name is "." or ".." || name.EndsWith('.') || name != name.Trim() ||
            name.Any(char.IsControl) || name.IndexOfAny(['/', '\\', ':', '*', '?', '"', '<', '>', '|']) >= 0) return false;
        string device = name.Split('.')[0].TrimEnd().ToUpperInvariant();
        if (device is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$") return false;
        return !(device.Length == 4 && device[..3] is "COM" or "LPT" && "123456789¹²³".Contains(device[3]));
    }

    static string AssetPath(string value)
    {
        string path = value.TrimEnd('\r', '\n').Normalize();
        var segments = path.Split('/');
        if (path.Length > 1024 || segments.Length > 64 || segments[0] != "Assets" || !segments.All(Segment))
            throw Invalid("O pathname deve ser um caminho relativo seguro dentro de Assets.");
        return path;
    }

    static bool ValidGuid(string value) => value.Length == 32 && value.All(Uri.IsHexDigit) && value.Any(c => c != '0');

    // ModelInfo valida a geometria. Antes disso, cubra também eventuais
    // referências em extensões glTF que o renderizador não reconhece.
    static void EmbeddedModel(ReadOnlySpan<byte> glb)
    {
        if (glb.Length < 28) throw Invalid("Modelo GLB incompleto.");
        int size = BinaryPrimitives.ReadInt32LittleEndian(glb[12..]);
        if (size < 2 || size > glb.Length - 28) throw Invalid("Tamanho JSON do GLB inválido.");
        var json = new Utf8JsonReader(glb.Slice(20, size));
        while (json.Read())
        {
            if (json.TokenType != JsonTokenType.PropertyName || !json.ValueTextEquals("uri"u8)) continue;
            if (!json.Read() || json.TokenType != JsonTokenType.String ||
                json.GetString()?.StartsWith("data:image/", StringComparison.Ordinal) != true)
                throw Invalid("O modelo GLB contém uma referência externa.");
        }
    }

    static bool CheckMeta(string text, string guid)
    {
        bool found = false, folder = false;
        using var lines = new StringReader(text);
        while (lines.ReadLine() is string line)
        {
            if (line.StartsWith("folderAsset:", StringComparison.Ordinal))
                folder = line[12..].Trim() is "yes" or "1" or "true";
            if (!line.StartsWith("guid:", StringComparison.Ordinal)) continue;
            if (found || !guid.Equals(line[5..].Trim(), StringComparison.OrdinalIgnoreCase))
                throw Invalid("O GUID do asset.meta não corresponde à pasta " + guid + ".");
            found = true;
        }
        if (!found) throw Invalid("O asset.meta não informa um GUID.");
        return folder;
    }
}
