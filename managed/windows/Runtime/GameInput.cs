// SPDX-License-Identifier: MIT
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Somnium.Windows;

public sealed class GameInput
{
    internal sealed record Gamepad(string name, double[] axes, double[] buttons);
    internal Gamepad?[] Gamepads { get; set; } = new Gamepad?[4];
    // A gravação usa o espaço normalizado da vista, independente do tamanho da janela.
    internal sealed record Contact(int Id, double X, double Y, double DX, double DY, int Phase)
    {
        internal bool Valid => Id is >= 0 and <= 65535 && Phase is >= 0 and <= 4 &&
            Math.Abs(X) <= 65536 && Math.Abs(Y) <= 65536 && Math.Abs(DX) <= 131072 && Math.Abs(DY) <= 131072;
    }
    internal List<Contact> Contacts { get; set; } = [];
    internal bool TouchSupported { get; set; } = TouchHardware;
    static readonly bool TouchHardware = OperatingSystem.IsWindows() && GetSystemMetrics(95) > 0;
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int metric);
    [DllImport("user32.dll")] static extern bool GetPointerType(uint id, out uint type);

    internal void Touch(int id, Point p, Size size, int phase)
    {
        if (size.Width <= 0 || size.Height <= 0) return;
        int index = Contacts.FindIndex(t => t.Id == id);
        if (phase == 4)
        {
            if (index >= 0 && Contacts[index].Phase < 3) Contacts[index] = Contacts[index] with { Phase = 4 };
            return;
        }
        double x = p.X / (double)size.Width, y = 1 - p.Y / (double)size.Height;
        if (phase == 0)
        {
            TouchSupported = true;
            var start = new Contact(id, x, y, 0, 0, 0);
            if (index >= 0) Contacts[index] = start;
            else if (Contacts.Count < 32) Contacts.Add(start);
            return;
        }
        if (index < 0 || Contacts[index].Phase >= 3) return;
        var last = Contacts[index];
        if (phase == 1 && last.Phase == 0) phase = 0;
        Contacts[index] = new Contact(id, x, y, last.DX + x - last.X, last.DY + y - last.Y, phase);
    }
    internal double[] MouseDelta { get; set; } = [0, 0];
    internal double[] Scroll { get; set; } = [0, 0];
    internal string InputString { get; set; } = "";
    internal bool ResetAxes { get; set; }
    internal int? CursorLock { get; set; }
    internal const int TextLimit = 1024;
    char highSurrogate;
    Point? lastPointer;

    internal void Type(char c)
    {
        if (char.IsHighSurrogate(c)) { highSurrogate = c; return; }
        if (char.IsLowSurrogate(c))
        {
            if (highSurrogate != 0 && InputString.Length <= TextLimit - 2)
                InputString += new string([highSurrogate, c]);
        }
        else if ((!char.IsControl(c) || c is '\b' or '\t' or '\n' or '\r') && InputString.Length < TextLimit)
            InputString += c;
        highSurrogate = default;
    }

    internal void LeavePointer() => lastPointer = null;
    internal void RelativeMotion(double dx, double dy)
    {
        LeavePointer();
        Array.Clear(Pointer);
        MouseDelta[0] += dx; MouseDelta[1] -= dy;
        Look[0] += dx; Look[1] += dy;
    }

    internal void MovePointer(Point p, Size bounds, bool looking)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0) { LeavePointer(); return; }
        Pointer[0] = p.X * 2.0 / bounds.Width - 1;
        Pointer[1] = 1 - p.Y * 2.0 / bounds.Height;
        if (lastPointer is Point last)
        {
            int dx = p.X - last.X, dy = p.Y - last.Y;
            MouseDelta[0] += dx; MouseDelta[1] -= dy;
            if (looking) { Look[0] += dx; Look[1] += dy; }
        }
        lastPointer = p;
    }

    public HashSet<string> Held { get; } = [];
    public HashSet<string> Taps { get; } = [];
    public List<string> Clicks { get; } = [];
    public double[] Look { get; set; } = [0, 0];
    public double[] Pointer { get; set; } = [0, 0];
    public double[] Pad { get; set; } = [0, 0];
    public double[] RightStick { get; set; } = [0, 0];

    public void Press(string code)
    {
        if (Held.Add(code)) Taps.Add(code);
    }

    public void Release(string code) => Held.Remove(code);
    public void Press(Keys key) => Press(PhysicalCode(key & Keys.KeyCode));
    public void Release(Keys key) => Release(PhysicalCode(key & Keys.KeyCode));
    long keyBits;
    string PhysicalCode(Keys key) => PhysicalCode(key, keyBits);
    internal static string PhysicalCode(Keys key, long bits)
    {
        bool extended = (bits & (1 << 24)) != 0;
        return key switch
        {
            Keys.ShiftKey when ((bits >> 16) & 255) == 0x36 => "ShiftRight",
            Keys.ControlKey when extended => "ControlRight",
            Keys.Menu when extended => "AltRight",
            Keys.Enter when extended => "NumpadEnter",
            _ => Code(key)
        };
    }

    // Observa somente as mensagens da vista de jogo. O WinForms reúne os dois
    // lados dos modificadores em KeyCode e não expõe a roda horizontal.
    sealed class ViewMessages(GameInput input, Control view, Func<bool> playing) : NativeWindow
    {
        protected override void WndProc(ref Message m)
        {
            // WM_POINTERUPDATE, DOWN, UP, CAPTURECHANGED. Continue encaminhando
            // a mensagem para preservar cliques e gestos nativos do Windows.
            if ((m.Msg is 0x245 or 0x246 or 0x247 or 0x24C) && playing())
            {
                long bits = m.WParam.ToInt64();
                int id = (int)(bits & 65535);
                if (m.Msg == 0x24C || ((bits >> 16) & 0x8000) != 0)
                    input.Touch(id, default, view.ClientSize, 4);
                else if (GetPointerType((uint)id, out var kind) && kind == 2)
                {
                    long xy = m.LParam.ToInt64();
                    var point = new Point(unchecked((short)xy), unchecked((short)(xy >> 16)));
                    input.Touch(id, view.PointToClient(point), view.ClientSize,
                        m.Msg == 0x246 ? 0 : m.Msg == 0x247 ? 3 : 1);
                }
            }
            if (m.Msg == 0x020E && playing()) // WM_MOUSEHWHEEL
            {
                input.Scroll[0] += unchecked((short)(m.WParam.ToInt64() >> 16)) / 120d;
                m.Result = 0;
                return;
            }
            if (m.Msg is not (0x0100 or 0x0101 or 0x0104 or 0x0105)) { base.WndProc(ref m); return; }
            long previous = input.keyBits;
            input.keyBits = m.LParam.ToInt64();
            try { base.WndProc(ref m); }
            finally { input.keyBits = previous; }
        }
    }

    internal void Connect(Control view, Func<bool> playing)
    {
        var listener = new ViewMessages(this, view, playing);
        if (view.IsHandleCreated) listener.AssignHandle(view.Handle);
        view.HandleCreated += (_, _) => listener.AssignHandle(view.Handle);
        view.HandleDestroyed += (_, _) => listener.ReleaseHandle();
        view.KeyPress += (_, e) => { if (playing()) { Type(e.KeyChar); e.Handled = true; } };
        view.PreviewKeyDown += (_, e) =>
        {
            if (playing() && e.KeyCode is Keys.Up or Keys.Down or Keys.Left or Keys.Right or Keys.Tab or Keys.Enter or Keys.Space)
                e.IsInputKey = true;
        };
        view.MouseWheel += (_, e) => { if (playing()) Scroll[1] += e.Delta / 120d; };
        view.MouseLeave += (_, _) => LeavePointer();
    }
    internal static string? MouseCode(MouseButtons button) => button switch
    {
        MouseButtons.Left => "Mouse0",
        MouseButtons.Middle => "Mouse1",
        MouseButtons.Right => "Mouse2",
        MouseButtons.XButton1 => "Mouse3",
        MouseButtons.XButton2 => "Mouse4",
        _ => null
    };

    public static string Code(Keys key) => key switch
    {
        >= Keys.A and <= Keys.Z => "Key" + key,
        >= Keys.D0 and <= Keys.D9 => "Digit" + (key - Keys.D0),
        >= Keys.NumPad0 and <= Keys.NumPad9 => "Numpad" + (key - Keys.NumPad0),
        Keys.Enter => "Enter",
        Keys.Up => "ArrowUp",
        Keys.Down => "ArrowDown",
        Keys.Left => "ArrowLeft",
        Keys.Right => "ArrowRight",
        Keys.Back => "Backspace",
        Keys.ShiftKey or Keys.LShiftKey => "ShiftLeft",
        Keys.RShiftKey => "ShiftRight",
        Keys.ControlKey or Keys.LControlKey => "ControlLeft",
        Keys.RControlKey => "ControlRight",
        Keys.Menu or Keys.LMenu => "AltLeft",
        Keys.RMenu => "AltRight",
        Keys.PageUp => "PageUp",
        Keys.PageDown => "PageDown",
        Keys.OemMinus => "Minus",
        Keys.Oemplus => "Equal",
        Keys.OemOpenBrackets => "BracketLeft",
        Keys.OemCloseBrackets => "BracketRight",
        Keys.OemPipe => "Backslash",
        Keys.OemBackslash => "IntlBackslash",
        Keys.OemSemicolon => "Semicolon",
        Keys.OemQuotes => "Quote",
        Keys.Oemtilde => "Backquote",
        Keys.Oemcomma => "Comma",
        Keys.OemPeriod => "Period",
        Keys.OemQuestion => "Slash",
        Keys.Add => "NumpadAdd",
        Keys.Subtract => "NumpadSubtract",
        Keys.Multiply => "NumpadMultiply",
        Keys.Divide => "NumpadDivide",
        Keys.Decimal => "NumpadDecimal",
        Keys.CapsLock => "CapsLock",
        Keys.Scroll => "ScrollLock",
        Keys.LWin => "MetaLeft",
        Keys.RWin => "MetaRight",
        _ => key.ToString()
    };

    internal void Consume()
    {
        Taps.Clear();
        Clicks.Clear();
        Array.Clear(Look);
        Array.Clear(MouseDelta);
        Array.Clear(Scroll);
        InputString = "";
        for (int i = Contacts.Count - 1; i >= 0; i--)
        {
            var t = Contacts[i];
            if (t.Phase >= 3) Contacts.RemoveAt(i);
            else if (t.Phase != 2) Contacts[i] = t with { DX = 0, DY = 0, Phase = 2 };
        }
        ResetAxes = false;
    }

    public void Clear()
    {
        Consume();
        Held.Clear();
        Contacts.Clear();
        Array.Clear(Pad);
        Array.Clear(RightStick);
        Array.Clear(Gamepads);
        LeavePointer();
        highSurrogate = default;
        ResetAxes = true;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct PadState
    {
        public uint Packet;
        public ushort Buttons;
        public byte LeftTrigger, RightTrigger;
        public short LX, LY, RX, RY;
    }

    [DllImport("xinput1_4.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern uint XInputGetState(uint index, out PadState state);

    // Mesma ordem da Gamepad API no navegador e dos códigos em engine/input-actions.ts.
    internal static readonly (int Mask, string Name, string Label)[] PadButtons =
    [
        (0x1000, "pad:jump", "A"), (0x2000, "pad:use", "B"),
        (0x4000, "pad:fire", "X"), (0x8000, "pad:y", "Y"),
        (0x0100, "pad:lb", "LB"), (0x0200, "pad:rb", "RB"),
        (0, "pad:lt", "Gatilho LT"), (0, "pad:rt", "Gatilho RT"),
        (0x0020, "pad:back", "Voltar"), (0x0010, "pad:start", "Iniciar"),
        (0x0040, "pad:ls", "Clique esquerdo"), (0x0080, "pad:rs", "Clique direito"),
        (1, "pad:up", "Cima"), (2, "pad:down", "Baixo"),
        (4, "pad:left", "Esquerda"), (8, "pad:right", "Direita")
    ];

    internal void ApplyButtons(ushort buttons, byte left, byte right)
    {
        foreach (var (mask, name, _) in PadButtons)
        {
            bool down = name switch
            {
                "pad:lt" => left >= 128,
                "pad:rt" => right >= 128,
                _ => (buttons & mask) != 0
            };
            if (down) Press(name);
            else Release(name);
        }
    }
    readonly long[] nextPoll = new long[4];
    readonly uint?[] packets = new uint?[4];

    internal static Gamepad Snapshot(uint index, PadState pad)
    {
        static double Raw(short n) => n / (n < 0 ? 32768d : 32767d);
        double lt = pad.LeftTrigger / 255d, rt = pad.RightTrigger / 255d;
        double[] buttons = new double[PadButtons.Length];
        for (int i = 0; i < buttons.Length; i++) buttons[i] = (pad.Buttons & PadButtons[i].Mask) != 0 ? 1 : 0;
        buttons[6] = lt; buttons[7] = rt;
        return new($"XInput {index + 1}", [Raw(pad.LX), -Raw(pad.LY), Raw(pad.RX), -Raw(pad.RY), lt, rt], buttons);
    }

    public void PollGamepad()
    {
        for (uint i = 0; i < 4; i++) Poll(i, i == 0);
    }
    internal void PollGamepad(uint index)
    {
        if (index < 4) Poll(index, true);
    }
    void Poll(uint index, bool primary)
    {
        long now = Environment.TickCount64;
        if (now < nextPoll[index]) return;
        if (XInputGetState(index, out var pad) != 0)
        {
            pad = default;
            nextPoll[index] = now + 900;
            Gamepads[index] = null;
            packets[index] = null;
        }
        else if (packets[index] != pad.Packet || Gamepads[index] == null)
        {
            packets[index] = pad.Packet;
            Gamepads[index] = Snapshot(index, pad);
        }
        if (!primary) return;
        static double Axis(int n) => Math.Abs(n) < 4915 ? 0 : Math.Clamp(n / 32767.0, -1, 1);
        Pad[0] = Axis(pad.LX);
        Pad[1] = Axis(pad.LY);
        RightStick[0] = Axis(pad.RX);
        RightStick[1] = -Axis(pad.RY);
        ApplyButtons(pad.Buttons, pad.LeftTrigger, pad.RightTrigger);
    }
}
