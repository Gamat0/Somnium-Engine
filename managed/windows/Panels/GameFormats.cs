// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    sealed record GameFormat(string Kind, string Name, int Width = 0, int Height = 0);
    static readonly GameFormat ProjectFormat = new("project", "Projeto"), FreeFormat = new("free", "Ajuste livre");
    static readonly GameFormat[] AspectFormats = [
        new("ratio", "16:9", 16, 9), new("ratio", "16:10", 16, 10), new("ratio", "21:9", 21, 9),
        new("ratio", "4:3", 4, 3), new("ratio", "1:1", 1, 1), new("ratio", "3:4", 3, 4),
        new("ratio", "9:16", 9, 16)
    ];
    GameFormat gameFormat = ProjectFormat;
    string GameFormatsPath => Path.Combine(Documents, "Preferencias", "FormatosJogo.json");
    static GameFormat ReferenceFormat(BuildSize size) => new("reference", size.Name, size.Width, size.Height);
    static GameFormat LegacyGameFormat(int index) => index > 0 && index < TargetSizes.Length
        ? ReferenceFormat(TargetSizes[index]) : ProjectFormat;

    // Só os leitores de layouts antigos precisam do índice da lista de compilação.
    int gameSize => gameFormat.Kind == "reference" ? Math.Max(0, Array.FindIndex(TargetSizes,
        item => item.Width == gameFormat.Width && item.Height == gameFormat.Height)) : 0;
    object GameFormatLayout() => new
    {
        kind = gameFormat.Kind, name = gameFormat.Name, width = gameFormat.Width, height = gameFormat.Height
    };
    static GameFormat ReadGameFormatLayout(JsonObject layout)
    {
        if (!layout.ContainsKey("gameFormat")) return LegacyGameFormat((int)layout.N("gameSize"));
        if (layout["gameFormat"] is not JsonObject item) return ProjectFormat;
        string kind = item.S("kind");
        if (kind == "free") return FreeFormat;
        if (item["width"] is not JsonValue w || !w.TryGetValue<int>(out int width) ||
            item["height"] is not JsonValue h || !h.TryGetValue<int>(out int height)) return ProjectFormat;
        if (kind == "reference" && TargetSizes.Skip(1).FirstOrDefault(t => t.Width == width && t.Height == height) is { } size)
            return ReferenceFormat(size);
        if (kind == "ratio") return AspectFormats.FirstOrDefault(f => f.Width == width && f.Height == height) ?? ProjectFormat;
        if (kind == "custom" && item["name"] is JsonValue n && n.TryGetValue<string>(out var name))
        {
            var format = new GameFormat(kind, name, width, height);
            if (FormatIssue(format, []) == null) return format;
        }
        return ProjectFormat;
    }
    void RestoreGameFormat(JsonObject layout)
    {
        gameFormat = ReadGameFormatLayout(layout);
        tools.Invalidate(); gamebar.Invalidate(); secondTabs.Invalidate();
    }
    void ChooseGameFormat(GameFormat format)
    {
        gameFormat = format;
        LayoutEditor(); tools.Invalidate(); gamebar.Invalidate(); secondTabs.Invalidate(); view.Focus();
    }
    void ChooseGameSize(int index) => ChooseGameFormat(LegacyGameFormat(index));

    Rectangle GamePreviewBounds(Size available)
    {
        var format = player || covers ? ProjectFormat : gameFormat;
        if (format == FreeFormat) return new(Point.Empty, available);
        double aspect = format == ProjectFormat
            ? project.N("width", 1280) / Math.Max(1, project.N("height", 720))
            : format.Width / (double)format.Height;
        int w = Math.Max(1, (int)Math.Round(Math.Min(available.Width, available.Height * aspect)));
        int h = Math.Max(1, (int)Math.Round(Math.Min(available.Height, available.Width / aspect)));
        return new((available.Width - w) / 2, (available.Height - h) / 2, w, h);
    }

    const int FormatNameLimit = 32, FormatCountLimit = 32;
    static string? FormatIssue(GameFormat format, List<GameFormat> saved)
    {
        string name = format.Name;
        if (string.IsNullOrWhiteSpace(name)) return "Digite um nome para o formato.";
        if (name.Length > FormatNameLimit || name != name.Trim() || name.Any(char.IsControl))
            return $"Use um nome de até {FormatNameLimit} caracteres em uma linha.";
        bool Same(string other) => string.Equals(name, other, StringComparison.OrdinalIgnoreCase);
        if (Same(FreeFormat.Name) || TargetSizes.Any(t => Same(t.Name)) || AspectFormats.Any(f => Same(f.Name)) || saved.Any(f => Same(f.Name)))
            return "Já existe um formato com esse nome.";
        if (format.Width is < 1 or > 16384 || format.Height is < 1 or > 16384)
            return "Use números inteiros de 1 a 16384 nos dois campos.";
        if (format.Width > format.Height * 32 || format.Height > format.Width * 32)
            return "Use uma proporção entre 1:32 e 32:1.";
        if (saved.Count >= FormatCountLimit) return "Remova um formato para salvar outro.";
        return null;
    }
    static List<GameFormat> ReadGameFormats(string path)
    {
        var file = new FileInfo(path);
        if (!file.Exists) return [];
        if (file.Length > 65536 || file.Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new InvalidDataException("Arquivo de formatos da vista Jogo inválido.");
        var entries = JsonSerializer.Deserialize<List<GameFormat>>(File.ReadAllText(path), JsonSerializerOptions.Web);
        if (entries == null || entries.Count > FormatCountLimit) throw new InvalidDataException("Lista de formatos inválida.");
        var saved = new List<GameFormat>();
        foreach (var format in entries)
        {
            if (format?.Kind != "custom" || FormatIssue(format, saved) != null) throw new InvalidDataException("Formato de jogo inválido.");
            saved.Add(format);
        }
        return saved;
    }
    static void SaveGameFormat(string path, GameFormat format, bool remove = false)
    {
        // Cada janela tem seu projeto. Releia o perfil compartilhado antes de substituir a lista.
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var guard = new FileStream(path + ".lock", FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
        var saved = ReadGameFormats(path);
        if (remove)
        {
            if (!saved.Remove(format)) throw new InvalidDataException("O formato já foi removido ou alterado em outra janela.");
        }
        else
        {
            if (format.Kind != "custom") throw new InvalidDataException("Escolha um formato personalizado.");
            if (FormatIssue(format, saved) is { } issue) throw new InvalidDataException(issue);
            saved.Add(format);
        }
        string temp = path + "." + Id() + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(saved, JsonSerializerOptions.Web));
            File.Move(temp, path, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
