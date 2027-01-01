// SPDX-License-Identifier: MIT
namespace Somnium;

public static class Time
{
    public static float deltaTime { get; private set; }
    public static float fixedDeltaTime { get; private set; } = 1f / 60;
    public static float time => (float)timeAsDouble;
    public static double timeAsDouble { get; private set; }
    public static int frameCount { get; private set; }

    internal static void Set(double delta, double total, int frame)
    {
        deltaTime = (float)delta;
        fixedDeltaTime = delta > 0 ? deltaTime : 1f / 60;
        timeAsDouble = total;
        frameCount = frame;
    }
}

public enum KeyCode
{
    A, B, C, D, E, F, G, H, I, J, K, L, M, N, O, P, Q, R, S, T, U, V, W, X, Y, Z,
    Alpha0, Alpha1, Alpha2, Alpha3, Alpha4, Alpha5, Alpha6, Alpha7, Alpha8, Alpha9,
    Space, Return, Escape, Tab, Backspace, Delete, Insert, Home, End, PageUp, PageDown,
    UpArrow, DownArrow, LeftArrow, RightArrow, LeftShift, RightShift, LeftControl, RightControl,
    LeftAlt, RightAlt, Mouse0, Mouse1, Mouse2, Mouse3, Mouse4,
    F1, F2, F3, F4, F5, F6, F7, F8, F9, F10, F11, F12,
    // Acrescentar ao final preserva os valores de scripts já compilados.
    None, Clear, Pause, Break, Print, Help, SysReq, Menu, CapsLock, ScrollLock, Numlock,
    LeftCommand, RightCommand, LeftApple, RightApple, LeftWindows, RightWindows, LeftMeta, RightMeta, AltGr,
    F13, F14, F15, F16, F17, F18, F19, F20, F21, F22, F23, F24,
    Keypad0, Keypad1, Keypad2, Keypad3, Keypad4, Keypad5, Keypad6, Keypad7, Keypad8, Keypad9,
    KeypadPeriod, KeypadDivide, KeypadMultiply, KeypadMinus, KeypadPlus, KeypadEnter, KeypadEquals,
    Exclaim, DoubleQuote, Hash, Dollar, Percent, Ampersand, Quote, LeftParen, RightParen, Asterisk,
    Plus, Comma, Minus, Period, Slash, Colon, Semicolon, Less, Equals, Greater, Question, At,
    LeftBracket, Backslash, RightBracket, Caret, Underscore, BackQuote, LeftCurlyBracket, Pipe,
    RightCurlyBracket, Tilde, Mouse5, Mouse6,
    JoystickButton0, JoystickButton1, JoystickButton2, JoystickButton3, JoystickButton4,
    JoystickButton5, JoystickButton6, JoystickButton7, JoystickButton8, JoystickButton9,
    JoystickButton10, JoystickButton11, JoystickButton12, JoystickButton13, JoystickButton14,
    JoystickButton15, JoystickButton16, JoystickButton17, JoystickButton18, JoystickButton19,
    Joystick1Button0, Joystick1Button1, Joystick1Button2, Joystick1Button3, Joystick1Button4,
    Joystick1Button5, Joystick1Button6, Joystick1Button7, Joystick1Button8, Joystick1Button9,
    Joystick1Button10, Joystick1Button11, Joystick1Button12, Joystick1Button13, Joystick1Button14,
    Joystick1Button15, Joystick1Button16, Joystick1Button17, Joystick1Button18, Joystick1Button19,
    Joystick2Button0, Joystick2Button1, Joystick2Button2, Joystick2Button3, Joystick2Button4,
    Joystick2Button5, Joystick2Button6, Joystick2Button7, Joystick2Button8, Joystick2Button9,
    Joystick2Button10, Joystick2Button11, Joystick2Button12, Joystick2Button13, Joystick2Button14,
    Joystick2Button15, Joystick2Button16, Joystick2Button17, Joystick2Button18, Joystick2Button19,
    Joystick3Button0, Joystick3Button1, Joystick3Button2, Joystick3Button3, Joystick3Button4,
    Joystick3Button5, Joystick3Button6, Joystick3Button7, Joystick3Button8, Joystick3Button9,
    Joystick3Button10, Joystick3Button11, Joystick3Button12, Joystick3Button13, Joystick3Button14,
    Joystick3Button15, Joystick3Button16, Joystick3Button17, Joystick3Button18, Joystick3Button19,
    Joystick4Button0, Joystick4Button1, Joystick4Button2, Joystick4Button3, Joystick4Button4,
    Joystick4Button5, Joystick4Button6, Joystick4Button7, Joystick4Button8, Joystick4Button9,
    Joystick4Button10, Joystick4Button11, Joystick4Button12, Joystick4Button13, Joystick4Button14,
    Joystick4Button15, Joystick4Button16, Joystick4Button17, Joystick4Button18, Joystick4Button19,
    Joystick5Button0, Joystick5Button1, Joystick5Button2, Joystick5Button3, Joystick5Button4,
    Joystick5Button5, Joystick5Button6, Joystick5Button7, Joystick5Button8, Joystick5Button9,
    Joystick5Button10, Joystick5Button11, Joystick5Button12, Joystick5Button13, Joystick5Button14,
    Joystick5Button15, Joystick5Button16, Joystick5Button17, Joystick5Button18, Joystick5Button19,
    Joystick6Button0, Joystick6Button1, Joystick6Button2, Joystick6Button3, Joystick6Button4,
    Joystick6Button5, Joystick6Button6, Joystick6Button7, Joystick6Button8, Joystick6Button9,
    Joystick6Button10, Joystick6Button11, Joystick6Button12, Joystick6Button13, Joystick6Button14,
    Joystick6Button15, Joystick6Button16, Joystick6Button17, Joystick6Button18, Joystick6Button19,
    Joystick7Button0, Joystick7Button1, Joystick7Button2, Joystick7Button3, Joystick7Button4,
    Joystick7Button5, Joystick7Button6, Joystick7Button7, Joystick7Button8, Joystick7Button9,
    Joystick7Button10, Joystick7Button11, Joystick7Button12, Joystick7Button13, Joystick7Button14,
    Joystick7Button15, Joystick7Button16, Joystick7Button17, Joystick7Button18, Joystick7Button19,
    Joystick8Button0, Joystick8Button1, Joystick8Button2, Joystick8Button3, Joystick8Button4,
    Joystick8Button5, Joystick8Button6, Joystick8Button7, Joystick8Button8, Joystick8Button9,
    Joystick8Button10, Joystick8Button11, Joystick8Button12, Joystick8Button13, Joystick8Button14,
    Joystick8Button15, Joystick8Button16, Joystick8Button17, Joystick8Button18, Joystick8Button19
}

public static partial class Input
{
    internal static string Button(string action) => action switch
    {
        "Jump" => "jump", "Fire1" or "Fire" => "fire", "Use" or "Interact" => "use",
        "Left" => "left", "Right" => "right", "Up" => "up", "Down" => "down",
        _ => action
    };

    public static bool GetKey(string code) => Host.Flag(Host.Send("key", text: Key(code)));
    public static bool GetKeyDown(string code) => Host.Flag(Host.Send("pressed", text: Key(code)));
    public static bool GetKeyUp(string code) => Host.Flag(Host.Send("released", text: Key(code)));
    public static bool GetKey(KeyCode code) => ReadKey("key", code);
    public static bool GetKeyDown(KeyCode code) => ReadKey("pressed", code);
    public static bool GetKeyUp(KeyCode code) => ReadKey("released", code);
    public static bool GetButton(string action) => Host.Flag(Host.Send("key", text: Button(action)));
    public static bool GetButtonDown(string action) => Host.Flag(Host.Send("pressed", text: Button(action)));
    public static bool GetButtonUp(string action) => Host.Flag(Host.Send("released", text: Button(action)));
    public static bool GetMouseButton(int button) => ReadMouse("key", button);
    public static bool GetMouseButtonDown(int button) => ReadMouse("pressed", button);
    public static bool GetMouseButtonUp(int button) => ReadMouse("released", button);
    public static Vector2 mousePosition => new((float)Host.Number(Host.Send("mx")), (float)Host.Number(Host.Send("my")));
    public static Vector3 mouseScreenPosition
    {
        get
        {
            var point = mousePosition;
            return new((point.x + 1) * Screen.width * .5f, (point.y + 1) * Screen.height * .5f, 0);
        }
    }
    internal static string Axis(string name) => name switch
    {
        "Horizontal" or "horizontal" or "X" => "x",
        "Vertical" or "vertical" or "Y" => "y",
        _ => name
    };
    public static float GetAxis(string name) => (float)Host.Number(Host.Send("axis", text: Axis(name)));
    public static float GetAxisRaw(string name) => (float)Host.Number(Host.Send("axisRaw", text: Axis(name)));
    public static bool anyKey => Host.Flag(Host.Send("anyKey"));
    public static bool anyKeyDown => Host.Flag(Host.Send("anyKeyDown"));
    public static string inputString => Host.Send("inputString");
    public static bool mousePresent => Host.Flag(Host.Send("mousePresent"));
    public static Vector2 mouseScrollDelta => new((float)Host.Number(Host.Send("scrollX")), (float)Host.Number(Host.Send("scrollY")));
    public static void ResetInputAxes() => Host.Send("resetInput");
    public static string[] GetJoystickNames()
    {
        var names = Host.Send("joystickNames");
        if (names.Length == 0) return [];
        using var json = System.Text.Json.JsonDocument.Parse(names);
        return json.RootElement.EnumerateArray().Select(name => name.GetString() ?? "").ToArray();
    }
}

public static class Debug
{
    public static void Log(object? value) => Host.Send("log", Runtime.CurrentId, value?.ToString() ?? "null");
    public static void LogWarning(object? value) => Host.Send("warn", Runtime.CurrentId, value?.ToString() ?? "null");
    public static void LogError(object? value) => Host.Send("error", Runtime.CurrentId, value?.ToString() ?? "null");
}

public static class Game
{
    public static GameObject? player => GameObject.Find("$player");
    public static float score => (float)Host.Number(Host.Send("score"));
    public static float health => (float)Host.Number(Host.Send("health"));
    public static float AddScore(float points = 1) => (float)Host.Number(Host.Send("score", x: points));
    public static float Damage(float points = 1) => (float)Host.Number(Host.Send("damage", x: points));
    public static void Show(string message, float seconds = 2) => Host.Send("message", text: message, x: seconds);
    public static void Win(string message = "") => Host.Send("win", text: message);
    public static void Lose(string message = "") => Host.Send("lose", text: message);
    public static void LoadScene(string nameOrId) => Host.Send("scene", text: nameOrId);
    public static void Restart() => Host.Send("restart");
    public static double GetVariable(string key) => Host.Number(Host.Send("read", text: key));
    public static void SetVariable(string key, double value) => Host.Send("write", text: key, x: value);
    public static bool Save(string key, double value) => Host.Flag(Host.Send("save", text: key, x: value));
    public static double Restore(string key) => Host.Number(Host.Send("restore", text: key));
    public static GameObject? Spawn(string prefab, Vector3 position) =>
        Runtime.Reference(Host.Send("spawn", Runtime.CurrentId, prefab, position.x, position.y, position.z));
    public static void PlaySound(string nameOrId) => GameObject.Find(nameOrId)?.GetComponent<AudioSource>()?.Play();
    public static void StopSound(string nameOrId) => GameObject.Find(nameOrId)?.GetComponent<AudioSource>()?.Stop();
    public static void PlayAnimation(string nameOrId) => GameObject.Find(nameOrId)?.GetComponent<Animator>()?.Play();
    public static bool IsAimingAt(string nameOrTag = "", float range = 100) =>
        Host.Flag(Host.Send("aim", text: nameOrTag, x: range));
    public static void SetText(string nameOrId, string text)
    {
        if (GameObject.Find(nameOrId)?.GetComponent<UIElement>() is { } element)
            element.text = text;
    }
}
