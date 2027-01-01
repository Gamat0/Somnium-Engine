// SPDX-License-Identifier: MIT
namespace Somnium;

public enum MultiplayerMode { Offline, Local, Lan }

/// <summary>A simulação é única. O anfitrião lê as entradas de todas as vagas.</summary>
public static class Multiplayer
{
    public const int maxPlayers = 4;
    public static MultiplayerMode mode => Host.Send("net:mode") switch
    {
        "lan" => MultiplayerMode.Lan, "local" => MultiplayerMode.Local, _ => MultiplayerMode.Offline
    };
    public static bool isHost => mode == MultiplayerMode.Lan;
    public static bool isActive => mode != MultiplayerMode.Offline;
    public static bool sharedInput => Host.Flag(Host.Send("net:shared"));
    public static int playerCount => (int)Host.Number(Host.Send("net:count"));

    /// <summary>Os índices são estáveis até a saída do jogador. A vaga zero é local.</summary>
    public static MultiplayerInput GetPlayer(int index) =>
        index >= 0 && index < maxPlayers ? new(index) : throw new ArgumentOutOfRangeException(nameof(index));
}

public readonly struct MultiplayerInput
{
    public int index { get; }
    internal MultiplayerInput(int index) => this.index = index;
    private string Read(string command, string text = "") => Host.Send(command, text: text, x: index);
    private Vector2 Pair(string command)
    {
        var pair = Read(command).AsSpan();
        int split = pair.IndexOf(',');
        return split < 0 ? Vector2.zero : new((float)Host.Number(pair[..split]), (float)Host.Number(pair[(split + 1)..]));
    }
    public string name => Read("net:name");
    public bool connected => Host.Flag(Read("net:active"));
    public bool joinedThisFrame => Host.Flag(Read("net:joined"));
    public bool leftThisFrame => Host.Flag(Read("net:left"));
    public Vector2 mousePosition => Pair("net:pointer");
    public Vector2 lookDelta => Pair("net:look");
    public Vector2 rightStick => Pair("net:stick");
    public bool GetKey(string code) => Host.Flag(Read("net:held", Input.Key(code)));
    public bool GetKeyDown(string code) => Host.Flag(Read("net:down", Input.Key(code)));
    public bool GetKeyUp(string code) => Host.Flag(Read("net:up", Input.Key(code)));
    public bool GetKey(KeyCode code) => Input.ReadKey("net:held", code, index);
    public bool GetKeyDown(KeyCode code) => Input.ReadKey("net:down", code, index);
    public bool GetKeyUp(KeyCode code) => Input.ReadKey("net:up", code, index);
    public bool GetButton(string action) => Host.Flag(Read("net:held", Input.Button(action)));
    public bool GetButtonDown(string action) => Host.Flag(Read("net:down", Input.Button(action)));
    public bool GetButtonUp(string action) => Host.Flag(Read("net:up", Input.Button(action)));
    public float GetAxis(string axis) => (float)Host.Number(Read("net:axis", Input.Axis(axis)));
    public float GetAxisRaw(string axis) => (float)Host.Number(Read("net:axisRaw", Input.Axis(axis)));
}
