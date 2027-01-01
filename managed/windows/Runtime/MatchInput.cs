// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

// Registros em minúsculas seguem os nomes da ponte de simulação em TypeScript.
internal sealed record SeatInput(int slot, int serial, string name, string[] held, string[] taps,
    double[] pointer, double[] look, double[] pad, double[] rightStick);

internal sealed record PartyInput(string mode, bool shared, SeatInput[] seats);
internal sealed record PlayerLabel(int Slot, string Name);

// A mensagem enviada pelo convidado nunca contém o número da vaga nem uma pose.
internal sealed record ControlSample(string[] Held, string[] Taps, string[] Clicks, double[] Pointer,
    double[] Look, double[] Pad, double[] RightStick, long Echo = 0)
{
    internal static ControlSample Capture(GameInput source) => new(
        source.Held.Take(48).ToArray(), source.Taps.Take(48).ToArray(), source.Clicks.Take(8).ToArray(),
        source.Pointer.Select(x => Math.Clamp(x, -4, 4)).ToArray(),
        source.Look.Select(x => Math.Clamp(x, -8192, 8192)).ToArray(), [.. source.Pad], [.. source.RightStick]);

    internal void Validate()
    {
        static bool Codes(string[]? keys) => keys is { Length: <= 48 } &&
            keys.All(x => x is { Length: > 0 and <= 30 } && x.All(c => char.IsAsciiLetterOrDigit(c) || c == ':'));
        static bool Pair(double[]? values, double max) => values is [var x, var y] && Math.Abs(x) <= max && Math.Abs(y) <= max;
        if (!Codes(Held) || !Codes(Taps) || Clicks is not { Length: <= 8 } ||
            !Clicks.All(x => x is { Length: > 0 and <= 160 } && !x.Any(char.IsControl)) ||
            !Pair(Pad, 1) || !Pair(RightStick, 1) || !Pair(Pointer, 4) || !Pair(Look, 8192))
            throw new InvalidDataException("Entrada de jogador fora dos limites.");
    }

    internal void Accumulate(GameInput dest)
    {
        dest.Held.Clear(); dest.Held.UnionWith(Held);
        foreach (string code in Taps) if (dest.Taps.Count < 48) dest.Taps.Add(code);
        foreach (string id in Clicks) if (dest.Clicks.Count < 8) dest.Clicks.Add(id);
        dest.Pointer = Pointer; dest.Pad = Pad; dest.RightStick = RightStick;
        for (int k = 0; k < 2; k++) dest.Look[k] = Math.Clamp(dest.Look[k] + Look[k], -8192, 8192);
    }
}

internal static class MatchInput
{
    internal static SeatInput Seat(GameInput input, int slot, int serial, string name) =>
        new(slot, serial, name, [.. input.Held], [.. input.Taps], [.. input.Pointer], [.. input.Look], [.. input.Pad], [.. input.RightStick]);

    internal static void Merge(GameInput output, GameInput input)
    {
        output.Held.UnionWith(input.Held);
        output.Taps.UnionWith(input.Taps);
        output.Clicks.AddRange(input.Clicks.Take(8));
        if (input.Clicks.Count != 0 || input.Held.Contains("Mouse0")) output.Pointer = [.. input.Pointer];
        for (int k = 0; k < 2; k++)
        {
            output.Pad[k] = Math.Clamp(output.Pad[k] + input.Pad[k], -1, 1);
            output.RightStick[k] = Math.Clamp(output.RightStick[k] + input.RightStick[k], -1, 1);
            output.Look[k] = Math.Clamp(output.Look[k] + input.Look[k], -8192, 8192);
        }
    }

    // O teclado reserva as setas, Enter e o teclado numérico para a segunda vaga.
    internal static GameInput Split(GameInput source, GameInput second)
    {
        var first = new GameInput { Pad = source.Pad, Pointer = source.Pointer, Look = source.Look, RightStick = source.RightStick };
        static void Copy(IEnumerable<string> keys, HashSet<string> a, HashSet<string> b)
        {
            foreach (var key in keys)
            {
                if (key.StartsWith("Arrow", StringComparison.Ordinal) || key.StartsWith("Numpad", StringComparison.Ordinal) ||
                    key == "Enter" || key == "ControlRight" || key == "ShiftRight")
                {
                    b.Add(key);
                    if (key == "Enter") b.Add("Space");
                    if (key == "Numpad0") b.Add("KeyE");
                }
                else a.Add(key);
            }
        }
        second.Held.RemoveWhere(key => !key.StartsWith("pad:", StringComparison.Ordinal));
        Copy(source.Held, first.Held, second.Held);
        Copy(source.Taps, first.Taps, second.Taps);
        first.Clicks.AddRange(source.Clicks);
        return first;
    }
}
