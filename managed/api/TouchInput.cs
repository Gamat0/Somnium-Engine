// SPDX-License-Identifier: MIT
using System.Text.Json;

namespace Somnium;

public enum TouchPhase { Began, Moved, Stationary, Ended, Canceled }

/// <summary>Posição e deslocamento em pixels da tela do jogo, com a origem no canto inferior esquerdo.</summary>
public struct Touch
{
    public int fingerId { get; set; }
    public Vector2 position { get; set; }
    public Vector2 deltaPosition { get; set; }
    public float deltaTime { get; set; }
    public TouchPhase phase { get; set; }
    public float pressure { get; set; }
    public int tapCount { get; set; }
}

public static partial class Input
{
    public static bool touchSupported => Host.Flag(Host.Send("touchSupported"));
    public static bool multiTouchEnabled
    {
        get => Host.Flag(Host.Send("multiTouch"));
        set => Host.Send("setMultiTouch", x: value ? 1 : 0);
    }

    public static int touchCount => ReadTouches().Length;
    public static Touch[] touches => (Touch[])ReadTouches().Clone();
    public static Touch GetTouch(int index)
    {
        var snapshot = ReadTouches();
        if ((uint)index >= snapshot.Length) throw new ArgumentOutOfRangeException(nameof(index));
        return snapshot[index];
    }

    // A troca de modo ou ResetInputAxes pode alterar a lista no mesmo quadro.
    // Reutilize o resultado só quando a ponte devolver o mesmo conteúdo.
    private static string lastTouchData = "";
    private static Touch[] lastTouches = [];
    private static Touch[] ReadTouches()
    {
        string data = Host.Send("touches");
        if (data == lastTouchData) return lastTouches;
        if (data.Length == 0 || data == "[]")
        {
            lastTouchData = data;
            return lastTouches = [];
        }
        using var json = JsonDocument.Parse(data);
        var snapshot = new Touch[json.RootElement.GetArrayLength()];
        int index = 0;
        foreach (var item in json.RootElement.EnumerateArray())
        {
            snapshot[index++] = new Touch
            {
                fingerId = item.GetProperty("id").GetInt32(),
                position = new(item.GetProperty("x").GetSingle(), item.GetProperty("y").GetSingle()),
                deltaPosition = new(item.GetProperty("dx").GetSingle(), item.GetProperty("dy").GetSingle()),
                deltaTime = item.GetProperty("dt").GetSingle(),
                phase = (TouchPhase)item.GetProperty("phase").GetInt32(),
                pressure = item.GetProperty("pressure").GetSingle(),
                tapCount = item.GetProperty("tapCount").GetInt32()
            };
        }
        lastTouchData = data;
        return lastTouches = snapshot;
    }
}
