// SPDX-License-Identifier: MIT
using System.Globalization;

namespace Somnium;

/// <summary>Conversão de cores HTML em sRGB. O alfa, quando presente, ocupa a última posição.</summary>
public static class ColorUtility
{
    /// <summary>Aceita #RGB, #RGBA, #RRGGBB, #RRGGBBAA ou um nome de cor da Web.</summary>
    public static bool TryParseHtmlString(string? htmlString, out Color color)
    {
        color = Color.clear;
        ReadOnlySpan<char> text = htmlString.AsSpan().Trim();
        if (text.IsEmpty) return false;
        if (text[0] != '#') return Named(text, out color);

        ReadOnlySpan<char> digits = text[1..];
        if (digits.Length is not (3 or 4 or 6 or 8)) return false;
        bool shorthand = digits.Length <= 4;
        uint rgba = 0;
        foreach (char c in digits)
        {
            int nibble = c switch
            {
                >= '0' and <= '9' => c - '0',
                >= 'a' and <= 'f' => c - 'a' + 10,
                >= 'A' and <= 'F' => c - 'A' + 10,
                _ => -1
            };
            if (nibble < 0) return false;
            rgba = shorthand ? (rgba << 8) | (uint)(nibble * 17) : (rgba << 4) | (uint)nibble;
        }
        if (digits.Length is 3 or 6) rgba = (rgba << 8) | 255;
        color = new Color32((byte)(rgba >> 24), (byte)((rgba >> 16) & 255), (byte)((rgba >> 8) & 255), (byte)(rgba & 255));
        return true;
    }

    private static bool Named(ReadOnlySpan<char> text, out Color color)
    {
        color = Color.clear;
        if (text.Equals("transparent", StringComparison.OrdinalIgnoreCase)) return true;
        if (text.Length > 32) return false;
        foreach (char c in text)
            if (!char.IsAsciiLetter(c)) return false;

        // A tabela de nomes de System.Drawing.Primitives é gerenciada e
        // independente do GDI+. As cores do tema do sistema ficam de fora.
        string name = text.ToString().Replace("grey", "gray", StringComparison.OrdinalIgnoreCase);
        var known = System.Drawing.Color.FromName(name);
        if (!known.IsKnownColor || known.IsSystemColor) return false;
        color = new Color32(known.R, known.G, known.B, known.A);
        return true;
    }

    public static string ToHtmlStringRGB(Color color)
    {
        Color32 c = color;
        uint rgb = ((uint)c.r << 16) | ((uint)c.g << 8) | c.b;
        return rgb.ToString("X6", CultureInfo.InvariantCulture);
    }

    public static string ToHtmlStringRGBA(Color color)
    {
        Color32 c = color;
        uint rgba = ((uint)c.r << 24) | ((uint)c.g << 16) | ((uint)c.b << 8) | c.a;
        return rgba.ToString("X8", CultureInfo.InvariantCulture);
    }
}
