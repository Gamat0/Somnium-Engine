// SPDX-License-Identifier: MIT
using System.Runtime.InteropServices;
using FormsCursor = System.Windows.Forms.Cursor;

namespace Somnium.Windows;

// O cursor transparente é uma propriedade da vista. Não altera o contador
// ShowCursor do Windows quando o mouse sai do jogo ou passa por uma barra.
internal sealed class GameCursor : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    struct IconInfo
    {
        public int Icon, HotX, HotY;
        public nint Mask, Color;
    }

    [DllImport("user32.dll")] static extern nint CreateIconIndirect(in IconInfo icon);
    [DllImport("user32.dll")] static extern bool DestroyIcon(nint handle);
    [DllImport("gdi32.dll")] static extern nint CreateBitmap(int w, int h, uint planes, uint bits, byte[] pixels);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(nint handle);

    readonly nint handle;
    public FormsCursor Native { get; }
    public Bitmap? Software { get; }
    public Point Hotspot { get; }
    bool disposed;

    GameCursor(nint handle, Point hotspot, Bitmap? software)
    {
        this.handle = handle;
        Hotspot = hotspot;
        Software = software;
        Native = new FormsCursor(handle);
    }

    static nint Create(Bitmap image, Point hot)
    {
        // Máscara AND monocromática com linhas alinhadas a 16 bits.
        var mask = new byte[((image.Width + 15) / 16) * 2 * image.Height];
        Array.Fill(mask, (byte)255);
        var info = new IconInfo { HotX = hot.X, HotY = hot.Y, Color = image.GetHbitmap(Color.FromArgb(0)) };
        try
        {
            info.Mask = CreateBitmap(image.Width, image.Height, 1, 1, mask);
            return info.Mask == 0 ? 0 : CreateIconIndirect(in info);
        }
        finally
        {
            if (info.Mask != 0) DeleteObject(info.Mask);
            DeleteObject(info.Color);
        }
    }

    public static GameCursor? Read(JsonObject request)
    {
        using var blank = new Bitmap(16, 16);
        if (!request.B("visible", true))
        {
            var transparent = Create(blank, Point.Empty);
            return transparent == 0 ? null : new(transparent, Point.Empty, null);
        }
        if (request["shape"] is not JsonObject shape) return null;
        int w = (int)shape.N("width"), h = (int)shape.N("height");
        var hot = new Point((int)shape.N("hotX"), (int)shape.N("hotY"));
        if (w is < 1 or > 64 || h is < 1 or > 64 || !new Rectangle(0, 0, w, h).Contains(hot)) return null;
        string rgba = shape.S("rgba");
        var bytes = new byte[w * h * 4];
        if (rgba.Length != (bytes.Length + 2) / 3 * 4 ||
            !Convert.TryFromBase64String(rgba, bytes, out int length) || length != bytes.Length) return null;
        using var image = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        for (int y = 0, i = 0; y < h; y++)
            for (int x = 0; x < w; x++, i += 4)
                image.SetPixel(x, y, Color.FromArgb(bytes[i + 3], bytes[i], bytes[i + 1], bytes[i + 2]));
        if (!shape.B("software") && Create(image, hot) is var native && native != 0)
            return new(native, hot, null);
        var hidden = Create(blank, Point.Empty);
        if (hidden == 0) return null;
        var padded = new Bitmap(w + 2, h + 2);
        using (var graphics = Graphics.FromImage(padded)) graphics.DrawImageUnscaled(image, 1, 1);
        return new(hidden, hot, padded);
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        Software?.Dispose();
        Native.Dispose();
        DestroyIcon(handle); // Cursor(IntPtr) não assume a propriedade do HCURSOR.
    }
}
