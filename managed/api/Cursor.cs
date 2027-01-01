// SPDX-License-Identifier: MIT
namespace Somnium;

public enum CursorLockMode { None = 0, Locked = 1, Confined = 2 }
public enum CursorMode { Auto = 0, ForceSoftware = 1 }

public static class Cursor
{
    public static CursorLockMode lockState
    {
        get => Host.Send("cursorLock") switch
        {
            "1" => CursorLockMode.Locked,
            "2" => CursorLockMode.Confined,
            _ => CursorLockMode.None
        };
        set
        {
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            Host.Send("cursorSetLock", x: (int)value);
        }
    }

    public static bool visible
    {
        get => Host.Send("cursorVisible") is "" or "1" or "true";
        set => Host.Send("cursorSetVisible", x: value ? 1 : 0);
    }

    /// <summary>O ponto de clique usa pixels inteiros a partir do canto superior esquerdo.</summary>
    public static void SetCursor(Texture2D? texture, Vector2 hotspot, CursorMode cursorMode)
    {
        if (!Enum.IsDefined(cursorMode)) throw new ArgumentOutOfRangeException(nameof(cursorMode));
        if (texture is null)
        {
            Host.Send("cursorSetShape");
            return;
        }

        static bool Inside(float coordinate, int size) =>
            coordinate >= 0 && coordinate < size && float.IsInteger(coordinate);
        if (!Inside(hotspot.x, texture.width) || !Inside(hotspot.y, texture.height))
            throw new ArgumentOutOfRangeException(nameof(hotspot), "Escolha um pixel dentro da textura.");
        int packed = (int)hotspot.x | ((int)hotspot.y << 8) | ((int)cursorMode << 16);
        Host.Send("cursorSetShape", text: texture.CursorData, x: texture.width, y: texture.height, z: packed);
    }
}

public enum TextureFormat { RGBA32 = 4 }

/// <summary>Textura procedural de cursor RGBA32, até 64 × 64 pixels, sem mipmaps.</summary>
public sealed class Texture2D
{
    public int width { get; }
    public int height { get; }
    public TextureFormat format => TextureFormat.RGBA32;
    public bool isReadable => pixels != null;
    private byte[]? pixels;
    private string? applied;
    private byte[] Pixels => pixels ?? throw new InvalidOperationException("A textura não é mais editável.");
    internal string CursorData => applied ?? throw new InvalidOperationException("Use Apply antes de definir o cursor.");

    public Texture2D(int width, int height) : this(width, height, TextureFormat.RGBA32, false) { }

    public Texture2D(int width, int height, TextureFormat textureFormat, bool mipChain)
    {
        if (width is < 1 or > 64) throw new ArgumentOutOfRangeException(nameof(width));
        if (height is < 1 or > 64) throw new ArgumentOutOfRangeException(nameof(height));
        if (textureFormat != TextureFormat.RGBA32) throw new ArgumentOutOfRangeException(nameof(textureFormat));
        if (mipChain) throw new NotSupportedException("Texturas de cursor não têm mipmaps.");
        this.width = width;
        this.height = height;
        pixels = new byte[width * height * 4];
    }

    // Os scripts contam as linhas de baixo para cima. A ponte recebe a primeira linha do topo.
    private void Write(byte[] data, int x, int y, Color32 color)
    {
        int index = ((height - 1 - y) * width + x) * 4;
        data[index] = color.r;
        data[index + 1] = color.g;
        data[index + 2] = color.b;
        data[index + 3] = color.a;
    }

    public void SetPixel(int x, int y, Color color)
    {
        if ((uint)x >= width) throw new ArgumentOutOfRangeException(nameof(x));
        if ((uint)y >= height) throw new ArgumentOutOfRangeException(nameof(y));
        Write(Pixels, x, y, color);
    }

    public void SetPixels32(Color32[] colors, int miplevel = 0)
    {
        ArgumentNullException.ThrowIfNull(colors);
        if (miplevel != 0) throw new ArgumentOutOfRangeException(nameof(miplevel));
        if (colors.Length != width * height)
            throw new ArgumentException("Forneça uma cor para cada pixel da textura.", nameof(colors));
        var data = Pixels;
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                Write(data, x, y, colors[y * width + x]);
    }

    public void Apply(bool updateMipmaps = true, bool makeNoLongerReadable = false)
    {
        applied = Convert.ToBase64String(Pixels);
        if (makeNoLongerReadable) pixels = null;
    }
}
