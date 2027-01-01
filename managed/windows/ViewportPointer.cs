// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Runtime.InteropServices;

namespace Somnium.Windows;

using Cursor = System.Windows.Forms.Cursor;

// Os testes de navegação têm um cursor próprio, sem acesso ao ponteiro da área de trabalho.
internal interface IFlightCursor
{
    Rectangle Clip { get; set; }
    Point Position { get; set; }
    void Hide();
    void Show();
    bool Register(nint target);
    void Unregister();
}

internal sealed class WindowsFlightCursor : IFlightCursor
{
    public Rectangle Clip
    {
        get => Cursor.Clip;
        set => Cursor.Clip = value == SystemInformation.VirtualScreen ? Rectangle.Empty : value;
    }
    public Point Position { get => Cursor.Position; set => Cursor.Position = value; }
    public void Hide() => Cursor.Hide();
    public void Show() => Cursor.Show();

    [StructLayout(LayoutKind.Sequential)]
    struct Device
    {
        public ushort Page, Usage;
        public uint Flags;
        public nint Target;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Header
    {
        public uint Kind, Size;
        public nint Device, Parameters;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Packet
    {
        public Header Header;
        public ushort Flags;
        public uint Buttons, RawButtons;
        public int X, Y;
        public uint Extra;
    }

    [DllImport("user32.dll")]
    static extern uint GetRegisteredRawInputDevices(nint devices, ref uint count, uint size);
    [DllImport("user32.dll")]
    static extern bool RegisterRawInputDevices(in Device device, uint count, uint size);
    [DllImport("user32.dll")]
    static extern uint GetRawInputData(nint packet, uint command, out Packet data, ref uint size, uint headerSize);

    static readonly uint deviceSize = (uint)Marshal.SizeOf<Device>();
    static readonly uint packetSize = (uint)Marshal.SizeOf<Packet>();
    static readonly uint headerSize = (uint)Marshal.SizeOf<Header>();

    public bool Register(nint target)
    {
        // O registro é por processo. Preserve um registro anterior, inclusive de uma extensão.
        uint count = 0;
        if (SystemInformation.TerminalServerSession ||
            GetRegisteredRawInputDevices(0, ref count, deviceSize) != 0 || count != 0) return false;
        var mouse = new Device { Page = 1, Usage = 2, Target = target };
        return RegisterRawInputDevices(mouse, 1, deviceSize);
    }

    public void Unregister()
    {
        var mouse = new Device { Page = 1, Usage = 2, Flags = 1 }; // RIDEV_REMOVE
        RegisterRawInputDevices(mouse, 1, deviceSize);
    }

    public static void Receive(FlightPointer pointer, nint handle)
    {
        const uint input = 0x10000003; // RID_INPUT
        uint size = packetSize;
        if (GetRawInputData(handle, input, out var packet, ref size, headerSize) != packetSize)
        {
            pointer.UseScreenMotion();
            return;
        }
        if (packet.Header.Kind != 0) return;
        if ((packet.Flags & 1) != 0) pointer.UseScreenMotion(); // Mesa digitalizadora
        else pointer.AddMotion(packet.X, packet.Y);
    }
}

internal sealed class FlightPointer : IDisposable
{
    readonly IFlightCursor cursor;
    readonly Point original, center;
    readonly Rectangle initialClip, viewport;
    Rectangle clip;
    Vector2 motion;
    bool hidden, disposed;
    public bool Raw { get; private set; }
    public bool HasMotion => motion != Vector2.Zero;
    public bool OwnsClip => !disposed && cursor.Clip == clip;
    public Point Center => center;

    public FlightPointer(IFlightCursor cursor, nint target, Point original, Rectangle bounds, bool centerLock = false)
    {
        this.cursor = cursor;
        this.original = original;
        initialClip = cursor.Clip;
        viewport = Rectangle.Intersect(bounds, initialClip);
        if (viewport.IsEmpty || (!centerLock && !viewport.Contains(original)))
            throw new ArgumentException("Área inválida para capturar o mouse.");
        center = new Point(viewport.Left + viewport.Width / 2, viewport.Top + viewport.Height / 2);
        try
        {
            cursor.Hide();
            hidden = true;
            Raw = cursor.Register(target);
            if (Raw)
            {
                var anchor = centerLock ? center : original;
                cursor.Clip = clip = new Rectangle(anchor, new Size(1, 1));
                if (centerLock && OwnsClip) cursor.Position = anchor;
            }
            else UseScreenMotion();
        }
        catch { Dispose(); throw; }
    }

    public void AddMotion(int dx, int dy)
    {
        if (Raw) motion += new Vector2(dx, dy);
    }

    public Vector2 TakeMotion()
    {
        var result = motion;
        motion = default;
        return result;
    }

    // Em sessões remotas ou com dispositivos absolutos, use a posição atual.
    // Mensagens enfileiradas pelo próprio reposicionamento terão deslocamento zero.
    public void UseScreenMotion()
    {
        if (disposed) return;
        StopRaw();
        cursor.Clip = clip = viewport;
        cursor.Position = center;
    }

    public void ScreenMotion()
    {
        if (disposed || Raw) return;
        var position = cursor.Position;
        if (position == center) return;
        motion += new Vector2(position.X - center.X, position.Y - center.Y);
        cursor.Position = center;
    }

    void StopRaw()
    {
        if (!Raw) return;
        Raw = false;
        cursor.Unregister();
    }

    public void Dispose() => Release(true);

    public void Release(bool restorePosition)
    {
        if (disposed) return;
        disposed = true;
        try
        {
            StopRaw();
            // Outra janela pode já ter assumido a restrição após Alt+Tab.
            var currentClip = cursor.Clip;
            if (currentClip == clip) cursor.Clip = initialClip;
            if (restorePosition && (currentClip == clip || currentClip == initialClip)) cursor.Position = original;
        }
        finally { if (hidden) cursor.Show(); }
    }
}
