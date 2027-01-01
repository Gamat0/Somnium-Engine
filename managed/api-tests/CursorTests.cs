// SPDX-License-Identifier: MIT
namespace Somnium.ApiTests;

internal static partial class Program
{
    private static void CursorOperations()
    {
        static void Reject<T>(Action action) where T : Exception
        {
            try { action(); }
            catch (T) { checks++; return; }
            throw new Exception($"Esperava {typeof(T).Name} ao testar o cursor.");
        }

        var previous = Runtime.Call;
        var last = (op: "", text: "", x: 0d, y: 0d, z: 0d);
        int calls = 0;
        Runtime.Call = (op, id, text, x, y, z) =>
        {
            calls++;
            Equal(id, "");
            last = (op, text, x, y, z);
            return op switch { "cursorLock" => "2", "cursorVisible" => "0", _ => "" };
        };
        try
        {
            Cursor.lockState = CursorLockMode.Locked;
            Equal(last, ("cursorSetLock", "", 1d, 0d, 0d));
            Equal(Cursor.lockState, CursorLockMode.Confined);
            Cursor.visible = true;
            Equal(last, ("cursorSetVisible", "", 1d, 0d, 0d));
            Equal(Cursor.visible, false);
            Cursor.visible = false;
            Equal(last, ("cursorSetVisible", "", 0d, 0d, 0d));

            var t = new Texture2D(3, 2, TextureFormat.RGBA32, false);
            int before = calls;
            Reject<ArgumentOutOfRangeException>(() => Cursor.lockState = (CursorLockMode)3);
            Reject<ArgumentOutOfRangeException>(() => Cursor.SetCursor(null, default, (CursorMode)2));
            Reject<InvalidOperationException>(() => Cursor.SetCursor(t, default, CursorMode.Auto));
            Reject<ArgumentOutOfRangeException>(() => new Texture2D(0, 1));
            Reject<ArgumentOutOfRangeException>(() => new Texture2D(1, 65));
            Reject<ArgumentOutOfRangeException>(() => new Texture2D(1, 1, (TextureFormat)0, false));
            Reject<NotSupportedException>(() => new Texture2D(1, 1, TextureFormat.RGBA32, true));
            Reject<ArgumentOutOfRangeException>(() => t.SetPixel(-1, 1, Color.white));
            Reject<ArgumentOutOfRangeException>(() => t.SetPixel(0, 2, Color.white));
            Reject<ArgumentException>(() => t.SetPixels32(new Color32[5]));
            Reject<ArgumentOutOfRangeException>(() => t.SetPixels32(new Color32[6], 1));
            t.SetPixels32([new(11, 22, 33, 44), default, default, default, default, new(1, 2, 3, 4)]);
            t.SetPixel(0, 1, Color.red);
            t.Apply();
            foreach (var h in new Vector2[] { new(-1, 0), new(3, 0), new(0, 2), new(.5f, 0), new(0, float.NaN) })
                Reject<ArgumentOutOfRangeException>(() => Cursor.SetCursor(t, h, CursorMode.Auto));
            Equal(calls, before);

            t.SetPixel(0, 1, Color.white);
            Cursor.SetCursor(t, new(2, 1), CursorMode.ForceSoftware);
            byte[] expected = [255, 0, 0, 255, 0, 0, 0, 0, 1, 2, 3, 4, 11, 22, 33, 44, 0, 0, 0, 0, 0, 0, 0, 0];
            Equal(last, ("cursorSetShape", Convert.ToBase64String(expected), 3d, 2d, 65794d));
            t.Apply(false, true);
            Equal(t.isReadable, false);
            Reject<InvalidOperationException>(() => t.SetPixel(0, 0, Color.red));
            expected[1] = expected[2] = 255;
            Cursor.SetCursor(t, Vector2.zero, CursorMode.Auto);
            Equal(last, ("cursorSetShape", Convert.ToBase64String(expected), 3d, 2d, 0d));
            var max = new Texture2D(64, 64);
            max.Apply();
            Cursor.SetCursor(max, new(63, 63), CursorMode.Auto);
            Equal(Convert.FromBase64String(last.text).Length, 16384);
            Cursor.SetCursor(null, default, CursorMode.Auto);
            Equal(last, ("cursorSetShape", "", 0d, 0d, 0d));

            Runtime.Call = (op, _, _, _, _, _) => op == "cursorVisible" ? "1" : "0";
            Equal(Cursor.visible, true);
            Equal(Cursor.lockState, CursorLockMode.None);
        }
        finally { Runtime.Call = previous; }
    }
}
