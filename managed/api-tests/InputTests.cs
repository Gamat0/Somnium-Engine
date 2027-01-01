// SPDX-License-Identifier: MIT
using Somnium;

namespace Somnium.ApiTests;

internal static partial class Program
{
    private static void InputOperations()
    {
        var previous = Runtime.Call;
        bool reset = false;
        bool multi = true;
        string touches = "";
        Runtime.Call = (op, id, text, x, y, z) =>
        {
            if (op == "resetInput") reset = true;
            if (op == "setMultiTouch") multi = x == 1;
            return op switch
            {
                "touchSupported" when touches.Length > 0 => "1",
                "touches" => touches,
                "multiTouch" => multi ? "1" : "0",
                "axis" when text == "x" => "0.3",
                "axisRaw" when text == "x" => "1",
                "axis" when text == "Mouse X" => "-3.25",
                "axisRaw" when text == "Aceleração" => "0.75",
                "net:axis" when text == "y" && x == 2 => "-0.4",
                "net:axisRaw" when text == "Freio" && x == 2 => "-1",
                "net:down" when text == "Joystick2Button13" && x == 2 => "1",
                "net:up" when text == "NumpadEqual" && x == 2 => "1",
                "key" when text is "Mouse2" or "Numpad7" or "JoystickButton3" or "Semicolon" => "1",
                "pressed" when text is "Mouse1" or "NumpadAdd" or "ControlRight" or "ArrowUp" => "1",
                "released" when text is "Mouse2" or "Quote" or "Joystick8Button19" or "Fire2" => "1",
                "inputString" => "ação\n",
                "anyKey" or "anyKeyDown" or "mousePresent" => "1",
                "scrollX" => "-0.5", "scrollY" => "2",
                "joystickNames" => """["Controle A","","B \"USB\""]""",
                _ => ""
            };
        };
        try
        {
            Equal(Input.GetAxis("Horizontal"), .3f);
            Equal(Input.GetAxisRaw("X"), 1f);
            Equal(Input.GetAxis("Mouse X"), -3.25f);
            Equal(Input.GetAxisRaw("Aceleração"), .75f);
            Equal(Input.GetAxis("Ausente"), 0f);
            Equal(Input.anyKey && Input.anyKeyDown && Input.mousePresent, true);
            Equal(Input.inputString, "ação\n");
            Equal(Input.mouseScrollDelta, new Vector2(-.5f, 2));
            Equal(string.Join('|', Input.GetJoystickNames()), "Controle A||B \"USB\"");
            Equal(Input.GetMouseButton(1) && Input.GetKey(KeyCode.Mouse1) && Input.GetKey("mouse 1"), true);
            Equal(!Input.GetKey("Mouse1") && Input.GetKey("Mouse2") && !Input.GetMouseButton(2), true);
            Equal(Input.GetMouseButtonDown(2) && Input.GetKeyDown(KeyCode.Mouse2) && Input.GetKeyDown("mouse 2"), true);
            Equal(Input.GetMouseButtonUp(1) && Input.GetKeyUp(KeyCode.Mouse1), true);
            Equal(Input.GetKey(KeyCode.Keypad7) && Input.GetKey("[7]"), true);
            Equal(Input.GetKeyDown("[+]") && Input.GetKeyDown(KeyCode.KeypadPlus), true);
            Equal(Input.GetKey(";") && Input.GetKey(KeyCode.Semicolon) && Input.GetKeyUp("'"), true);
            Equal(Input.GetKeyDown("right ctrl") && Input.GetKeyDown("up"), true);
            Equal(Input.GetButtonUp("Fire2"), true);
            Equal(Input.GetKey(KeyCode.JoystickButton3) && Input.GetKey("joystick button 3"), true);
            Equal(Input.GetKeyUp(KeyCode.Joystick8Button19) && Input.GetKeyUp("joystick 8 button 19"), true);
            Equal(Input.GetMouseButton(-1) || Input.GetKey(KeyCode.None) || Input.GetKey((KeyCode)10000), false);
            var player = Multiplayer.GetPlayer(2);
            Equal(player.GetAxis("Vertical"), -.4f);
            Equal(player.GetAxisRaw("Freio"), -1f);
            Equal(Multiplayer.GetPlayer(0).GetAxisRaw("Freio"), 0f);
            Equal(player.GetKeyDown(KeyCode.Joystick2Button13) && player.GetKeyDown("joystick 2 button 13"), true);
            Equal(player.GetKeyUp(KeyCode.KeypadEquals), true);
            Input.ResetInputAxes();
            Equal(reset, true);
            Equal(Input.touchSupported || Input.touchCount != 0, false);
            touches = """
                [{"id":8,"x":12.5,"y":50,"dx":-2,"dy":4,"phase":1,"dt":0.02,"pressure":0.25,"tapCount":2},
                 {"id":3,"x":72,"y":2,"dx":0,"dy":0,"phase":4,"dt":0.01,"pressure":0,"tapCount":1}]
                """;
            Equal(Input.touchSupported && Input.multiTouchEnabled, true);
            Equal(Input.touchCount, 2);
            Touch first = Input.GetTouch(0);
            Equal(first.fingerId, 8);
            Equal(first.phase, TouchPhase.Moved);
            Equal(first.position, new Vector2(12.5f, 50));
            Equal(first.deltaPosition, new Vector2(-2, 4));
            Equal(first.deltaTime, .02f);
            Equal(first.pressure, .25f);
            Equal(first.tapCount, 2);
            Input.touches[1].phase = TouchPhase.Ended;
            Equal(Input.GetTouch(1).phase, TouchPhase.Canceled);
            Input.multiTouchEnabled = false;
            Equal(Input.multiTouchEnabled, false);
            Input.multiTouchEnabled = true;
            Equal(Input.multiTouchEnabled, true);
            touches = "[]";
            Equal(Input.touches.Length, 0);
            bool invalid = false;
            try { _ = Input.GetTouch(0); }
            catch (ArgumentOutOfRangeException) { invalid = true; }
            Equal(invalid, true);
        }
        finally { Runtime.Call = previous; }
    }
}
