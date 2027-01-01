// SPDX-License-Identifier: MIT
using System.Runtime.InteropServices;

namespace Somnium.Windows;

// A ordem das trilhas e os coeficientes seguem native/animation.cpp.
// Os índices das chaves não mudam durante o arraste, mesmo entre duas trilhas.
internal sealed class AnimationClip
{
    public static readonly string[] Tracks = ["x", "y", "z", "rx", "ry", "rz", "sx", "sy", "sz", "opacity", "intensity"];
    public static readonly string[] Labels =
        ["Posição X", "Posição Y", "Posição Z", "Rotação X", "Rotação Y", "Rotação Z", "Escala X", "Escala Y", "Escala Z", "Opacidade", "Intensidade"];
    public static readonly string[] Curves = ["linear", "smooth", "step"];
    public static readonly string[] CurveLabels = ["Linear", "Suave", "Degrau"];
    public readonly record struct Key(int Track, double Time, double Value, int Ease);
    public readonly record struct Clock(double Time, bool Reverse, bool Ended);
    public double Duration { get; private set; }
    public bool Loop { get; set; }
    public bool PingPong { get; set; }
    public bool Auto { get; set; }
    public readonly int[] EnabledTracks;
    readonly double[] initial;
    readonly List<Key> keys = [];
    public IReadOnlyList<Key> Keys => keys;
    int[][]? sorted;
    double[]? packed;
    readonly double[] result = new double[3 + Tracks.Length];
    [DllImport("Somnium.Graphics.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.System32)]
    static extern int sg_sample_clip([In] double[] keys, int count, double time, double duration,
        int loop, int pingpong, [Out] double[] result);

    void Invalidate()
    {
        sorted = null;
        packed = null;
    }
    public int[] Lane(int track)
    {
        // OrderBy é estável. O runtime mantém a primeira chave coincidente no
        // instante exato e usa a última para iniciar o próximo intervalo.
        sorted ??= Enumerable.Range(0, Tracks.Length).Select(k => Enumerable.Range(0, keys.Count)
            .Where(i => keys[i].Track == k).OrderBy(i => keys[i].Time).ToArray()).ToArray();
        return sorted[track];
    }
    public AnimationClip(JsonObject entity, JsonObject? animator)
    {
        Duration = animator.N("duration", 2);
        Loop = animator.B("loop", true);
        Auto = animator.B("auto", true);
        PingPong = animator.B("pingpong");
        foreach (var item in animator.Objects("keys"))
        {
            int track = Array.IndexOf(Tracks, item.S("track"));
            int ease = Array.IndexOf(Curves, item.S("ease"));
            if (track < 0 || ease < 0) throw new InvalidDataException("A animação contém uma trilha ou curva desconhecida.");
            keys.Add(new Key(track, item.N("time"), item.N("value"), ease));
        }
        EnabledTracks = Enumerable.Range(0, Tracks.Length).Where(k =>
            k < 9 || entity[k == 9 ? "mesh" : "light"] != null || keys.Any(key => key.Track == k)).ToArray();
        initial = Tracks.Select((track, index) => Read(entity, index)).ToArray();
    }
    static string Channel(int track) => track < 3 ? "position" : track < 6 ? "rotation" : "scale";
    public static double Read(JsonObject obj, int track) => track switch
    {
        9 => obj["mesh"].N("opacity", 1),
        10 => obj["light"].N("power"),
        _ => double.TryParse(obj[Channel(track)]?[track % 3]?.ToString(), NumberStyles.Float,
            CultureInfo.InvariantCulture, out var value) && double.IsFinite(value) ? value : track >= 6 ? 1 : 0
    };

    public JsonObject Document()
    {
        JsonArray frames = [];
        foreach (var key in keys)
        {
            frames.Add(new JsonObject
            {
                ["time"] = key.Time,
                ["track"] = Tracks[key.Track],
                ["value"] = key.Value,
                ["ease"] = Curves[key.Ease]
            });
        }
        return new JsonObject
        {
            ["duration"] = Duration,
            ["loop"] = Loop,
            ["auto"] = Auto,
            ["pingpong"] = PingPong,
            ["keys"] = frames
        };
    }

    public void Resize(double duration, bool retime)
    {
        if (duration < .01 || duration > 3600 || !double.IsFinite(duration))
            throw new ArgumentOutOfRangeException(nameof(duration));
        if (retime)
        {
            for (int i = 0; i < keys.Count; ++i)
                keys[i] = keys[i] with { Time = Math.Clamp(keys[i].Time / Duration * duration, -1e6, 1e6) };
            Invalidate();
        }
        Duration = duration;
    }

    public int At(int track, double t)
    {
        foreach (int i in Lane(track))
            if (Math.Abs(keys[i].Time - t) < 1e-7) return i;
        return -1;
    }
    public int Put(Key key, int index = -1)
    {
        if (!EnabledTracks.Contains(key.Track) || key.Ease < 0 || key.Ease >= Curves.Length ||
            !double.IsFinite(key.Time) || !double.IsFinite(key.Value))
            throw new InvalidDataException("Quadro-chave inválido.");
        var safe = key with { Time = Math.Clamp(key.Time, 0, Duration), Value = Math.Clamp(key.Value, -1e6, 1e6) };
        if (index < 0) index = At(safe.Track, safe.Time);
        if (index < 0)
        {
            if (keys.Count >= 10000) throw new InvalidDataException("O limite de 10.000 chaves foi atingido.");
            index = keys.Count;
            keys.Add(safe);
        }
        else keys[index] = safe;
        Invalidate();
        return index;
    }
    public void Remove(int index)
    {
        keys.RemoveAt(index);
        Invalidate();
    }

    public Clock Cursor(double elapsed)
    {
        double cycle = Duration * (PingPong ? 2 : 1);
        double t = Loop ? elapsed % cycle : Math.Min(elapsed, cycle);
        return new Clock(t > Duration ? cycle - t : t, t > Duration, !Loop && elapsed >= cycle);
    }

    // Curvas do editor usam busca binária. Essa amostra também dá o valor
    // inicial ao inserir uma chave entre duas chaves existentes.
    public double Sample(int track, double time)
    {
        int[] lane = Lane(track);
        if (lane.Length == 0) return initial[track];
        double t = Math.Clamp(time, 0, Duration);
        int lo = 0, hi = lane.Length;
        while (lo < hi)
        {
            int i = (lo + hi) >> 1;
            if (keys[lane[i]].Time < t) lo = i + 1;
            else hi = i;
        }
        if (lo == 0) return keys[lane[0]].Value;
        var a = keys[lane[lo - 1]];
        if (lo == lane.Length) return a.Value;
        var b = keys[lane[lo]];
        double f = (t - a.Time) / (b.Time - a.Time);
        if (a.Ease == 1) f = f * f * (3 - 2 * f);
        if (a.Ease == 2 && f < 1) f = 0;
        return a.Value + (b.Value - a.Value) * f;
    }

    public Clock Preview(JsonObject target, double time, bool playing = false)
    {
        if (packed == null)
        {
            packed = new double[4 * keys.Count];
            for (int i = 0; i < keys.Count; i++)
            {
                var key = keys[i];
                packed[i * 4] = key.Time;
                packed[i * 4 + 1] = key.Value;
                packed[i * 4 + 2] = key.Track;
                packed[i * 4 + 3] = key.Ease;
            }
        }
        int mask = sg_sample_clip(packed, keys.Count, time, Duration, playing && Loop ? 1 : 0,
            playing && PingPong ? 1 : 0, result);
        if (mask < 0) throw new InvalidDataException("Falha ao avaliar o clipe de animação.");
        for (int track = 0; track < Tracks.Length; ++track)
        {
            double value = (mask & (1 << track)) != 0 ? result[track + 3] : initial[track];
            if (track < 9) target[Channel(track)]![track % 3] = value;
            else if (track == 9 && target["mesh"] is JsonObject mesh) mesh["opacity"] = Math.Clamp(value, 0, 1);
            else if (track == 10 && target["light"] is JsonObject light) light["power"] = Math.Max(0, value);
        }
        return new(result[0], result[1] != 0, result[2] != 0);
    }
}
