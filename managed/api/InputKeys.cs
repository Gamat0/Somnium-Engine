// SPDX-License-Identifier: MIT
namespace Somnium;

public static partial class Input
{
    // O runtime compartilha os códigos físicos do navegador com o Windows.
    // "Mouse1" continua sendo o meio nos projetos existentes. A grafia
    // "mouse 1" e os índices da API usam a ordem esquerda, direita, meio.
    private static readonly string[] Mouse = ["Mouse0", "Mouse2", "Mouse1", "Mouse3", "Mouse4", "Mouse5", "Mouse6"];
    private static readonly string[] Codes = Enum.GetValues<KeyCode>().Select(Physical).ToArray();
    private static readonly Dictionary<string, string> Names = KeyNames();

    private static string Physical(KeyCode key) => key switch
    {
        KeyCode.None => "",
        >= KeyCode.A and <= KeyCode.Z => "Key" + key,
        >= KeyCode.Alpha0 and <= KeyCode.Alpha9 => "Digit" + (key - KeyCode.Alpha0),
        >= KeyCode.Keypad0 and <= KeyCode.Keypad9 => "Numpad" + (key - KeyCode.Keypad0),
        KeyCode.KeypadPeriod => "NumpadDecimal", KeyCode.KeypadDivide => "NumpadDivide",
        KeyCode.KeypadMultiply => "NumpadMultiply", KeyCode.KeypadMinus => "NumpadSubtract",
        KeyCode.KeypadPlus => "NumpadAdd", KeyCode.KeypadEnter => "NumpadEnter", KeyCode.KeypadEquals => "NumpadEqual",
        KeyCode.Return => "Enter", KeyCode.Numlock => "NumLock", KeyCode.Break => "Pause",
        KeyCode.Print or KeyCode.SysReq => "PrintScreen", KeyCode.Menu => "ContextMenu",
        KeyCode.UpArrow => "ArrowUp", KeyCode.DownArrow => "ArrowDown",
        KeyCode.LeftArrow => "ArrowLeft", KeyCode.RightArrow => "ArrowRight",
        KeyCode.LeftShift => "ShiftLeft", KeyCode.RightShift => "ShiftRight",
        KeyCode.LeftControl => "ControlLeft", KeyCode.RightControl => "ControlRight",
        KeyCode.LeftAlt => "AltLeft", KeyCode.RightAlt or KeyCode.AltGr => "AltRight",
        KeyCode.LeftCommand or KeyCode.LeftApple or KeyCode.LeftWindows or KeyCode.LeftMeta => "MetaLeft",
        KeyCode.RightCommand or KeyCode.RightApple or KeyCode.RightWindows or KeyCode.RightMeta => "MetaRight",
        KeyCode.LeftBracket or KeyCode.LeftCurlyBracket => "BracketLeft",
        KeyCode.RightBracket or KeyCode.RightCurlyBracket => "BracketRight",
        KeyCode.Tilde or KeyCode.BackQuote => "Backquote",
        KeyCode.Plus or KeyCode.Equals => "Equal", KeyCode.DoubleQuote => "Quote",
        KeyCode.Colon => "Semicolon", KeyCode.Pipe => "Backslash", KeyCode.Underscore => "Minus",
        KeyCode.Less => "Comma", KeyCode.Greater => "Period", KeyCode.Question => "Slash",
        KeyCode.Exclaim => "Digit1", KeyCode.At => "Digit2", KeyCode.Hash => "Digit3",
        KeyCode.Dollar => "Digit4", KeyCode.Percent => "Digit5", KeyCode.Caret => "Digit6",
        KeyCode.Ampersand => "Digit7", KeyCode.Asterisk => "Digit8", KeyCode.LeftParen => "Digit9",
        KeyCode.RightParen => "Digit0", KeyCode.Mouse1 => Mouse[1], KeyCode.Mouse2 => Mouse[2],
        _ => key.ToString()
    };

    private static Dictionary<string, string> KeyNames()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var code in Enum.GetValues<KeyCode>())
        {
            string name = code.ToString(), physical = Codes[(int)code];
            if (physical.Length == 0) continue;
            map[physical] = physical;
            if (!name.StartsWith("Mouse", StringComparison.Ordinal)) map[name] = physical;
            if (name.StartsWith("Joystick", StringComparison.Ordinal))
            {
                int split = name.IndexOf("Button", StringComparison.Ordinal);
                string slot = name["Joystick".Length..split];
                string button = name[(split + "Button".Length)..];
                map["joystick" + (slot == "" ? "" : " " + slot) + " button " + button] = physical;
            }
        }
        void Add(string physical, params string[] aliases)
        {
            foreach (var alias in aliases) map[alias] = physical;
        }
        for (int i = 0; i < Mouse.Length; i++) map["mouse " + i] = Mouse[i];
        for (int i = 0; i <= 9; i++)
        {
            Add("Digit" + i, i.ToString(), ")!@#$%^&*("[i].ToString());
            Add("Numpad" + i, "[" + i + "]", "keypad " + i);
        }
        Add("NumpadAdd", "[+]"); Add("NumpadSubtract", "[-]"); Add("NumpadDivide", "[/]");
        Add("NumpadDecimal", "[.]"); Add("NumpadMultiply", "[*]"); Add("NumpadEqual", "[=]");
        Add("NumpadEnter", "[enter]", "keypad enter");
        Add("ArrowUp", "up"); Add("ArrowDown", "down"); Add("ArrowLeft", "left"); Add("ArrowRight", "right");
        Add("ControlLeft", "left ctrl", "left control"); Add("ControlRight", "right ctrl", "right control");
        Add("ShiftLeft", "left shift"); Add("ShiftRight", "right shift"); Add("AltLeft", "left alt"); Add("AltRight", "right alt", "alt gr");
        Add("MetaLeft", "left cmd", "left command", "left windows", "left apple");
        Add("MetaRight", "right cmd", "right command", "right windows", "right apple");
        Add("PageUp", "page up"); Add("PageDown", "page down"); Add("CapsLock", "caps lock");
        Add("NumLock", "num lock"); Add("ScrollLock", "scroll lock"); Add("PrintScreen", "print screen");
        Add("Space", " "); Add("Enter", "\r", "\n"); Add("Tab", "\t"); Add("Escape", "esc");
        Add("Quote", "'", "\""); Add("Semicolon", ";", ":"); Add("Comma", ",", "<"); Add("Period", ".", ">");
        Add("Minus", "-", "_"); Add("Equal", "=", "+"); Add("Slash", "/", "?"); Add("Backslash", "\\", "|");
        Add("BracketLeft", "[", "{"); Add("BracketRight", "]", "}");
        Add("Backquote", "`", "~");
        return map;
    }

    internal static string Key(string code) => code == null ? "" : Names.GetValueOrDefault(code, code);
    internal static bool ReadKey(string op, KeyCode code, int index = 0) =>
        code != KeyCode.None && (uint)code < Codes.Length && Host.Flag(Host.Send(op, text: Codes[(int)code], x: index));
    private static bool ReadMouse(string op, int button) =>
        (uint)button < Mouse.Length && Host.Flag(Host.Send(op, text: Mouse[button]));
}
