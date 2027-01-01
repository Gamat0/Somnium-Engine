// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

// A pré-escuta usa uma instância própria da mesma saída PCM da partida. O
// runtime continua independente do editor quando compilado só com Runtime/*.cs.
internal sealed partial class NativeAudio
{
    internal sealed record Waveform(float[] Peaks, double Duration, int Rate, int Channels, bool Loopable);
    internal sealed record Meter(double Time, double Duration, double Left, double Right);
    readonly Dictionary<string, Waveform> envelopes = [];
    internal string? PreviewFailure => failure;

    Clip? PreviewClip(JsonObject sound, out string key, out bool imported)
    {
        string asset = sound.S("asset"), tone = sound.S("tone");
        imported = assets.TryGetValue(asset, out var data);
        key = imported ? "file." + asset : "tone." + tone;
        if (asset != "" && !imported) throw new InvalidDataException("O clipe associado está ausente.");
        if (!imported && tone == "none") return null;
        if (!decoded.TryGetValue(key, out var clip)) decoded[key] = clip = imported ? Wave(data!) : Effect(tone);
        return clip;
    }

    internal Waveform? PreviewWaveform(JsonObject sound)
    {
        var clip = PreviewClip(sound, out string key, out bool imported);
        if (clip == null) return null;
        if (envelopes.TryGetValue(key, out var existing)) return existing;
        int length = clip.Samples.Length / clip.Channels;
        float[] peaks = new float[512];
        for (int i = 0; i < peaks.Length; i++)
        {
            int start = (int)((long)i * length / peaks.Length);
            int end = Math.Max(start + 1, (int)((long)(i + 1) * length / peaks.Length));
            int stride = Math.Max(1, (end - start) / 256);
            for (int f = start; f < end; f += stride)
                for (int c = 0; c < clip.Channels; c++)
                    peaks[i] = Math.Max(peaks[i], Math.Abs(clip.Samples[f * clip.Channels + c]));
        }
        return envelopes[key] = new(peaks, (double)length / clip.Rate, clip.Rate, clip.Channels, imported);
    }

    internal bool PreviewPlay(string id, JsonObject sound, JsonArray location, JsonArray listener, double gain)
    {
        var clip = PreviewClip(sound, out _, out bool imported);
        if (clip == null) return false;
        if (failure != null) throw new IOException(failure);
        lock (voices)
        {
            voices.RemoveAll(v => v.Id == id);
            if (Muted)
            {
                // Testes sem dispositivo. Mix continua aplicando silêncio na saída.
                if (voices.Count >= 64) voices.RemoveAt(0);
                voices.Add(new Voice(id, clip, imported && sound.B("loop"), sound.B("spatial"), 1));
            }
            else
            {
                // A voz parte com ganho unitário. O fader final é aplicado ainda
                // sob o mesmo bloqueio, antes da primeira leitura de amostras.
                var config = sound.DeepClone().AsObject();
                config["volume"] = 1d;
                Play(new JsonObject { ["id"] = id, ["sound"] = config, ["position"] = location.DeepClone() }, listener);
            }
            PreviewGain(id, sound.B("spatial"), location, listener, gain);
        }
        return true;
    }

    internal void PreviewGain(string id, bool spatial, JsonArray location, JsonArray listener, double gain)
    {
        lock (voices)
        {
            var voice = voices.FirstOrDefault(v => v.Id == id);
            if (voice == null) return;
            voice.Left = voice.Right = 1;
            if (spatial) voice.Position(location, listener);
            voice.Left *= gain;
            voice.Right *= gain;
        }
    }

    internal void PreviewSeek(string id, double progress)
    {
        lock (voices)
        {
            var voice = voices.FirstOrDefault(v => v.Id == id);
            if (voice == null || !double.IsFinite(progress)) return;
            int length = voice.Clip.Samples.Length / voice.Clip.Channels;
            voice.Cursor = Math.Clamp(progress * length, 0, length - 1);
        }
    }

    internal Dictionary<string, Meter> PreviewMeters()
    {
        (string Id, Clip Clip, double Cursor, double Left, double Right)[] snapshot;
        lock (voices) snapshot = voices.Select(v => (v.Id, v.Clip, v.Cursor, v.Left, v.Right)).ToArray();
        Dictionary<string, Meter> result = [];
        foreach (var (id, clip, cursor, l, r) in snapshot)
        {
            int n = clip.Samples.Length / clip.Channels;
            int end = Math.Min(n, Math.Max(1, (int)cursor));
            int start = Math.Max(0, end - clip.Rate / 20);
            float left = 0, right = 0;
            for (int f = start; f < end; f++)
            {
                int index = f * clip.Channels;
                left = Math.Max(left, Math.Abs(clip.Samples[index]));
                right = Math.Max(right, Math.Abs(clip.Samples[index + clip.Channels - 1]));
            }
            result[id] = new(cursor / clip.Rate, (double)n / clip.Rate, left * l * Volume, right * r * Volume);
        }
        return result;
    }

    internal bool MixSilently(Span<short> buffer)
    {
        if (!Muted || output != null || buffer.Length is < 2 or > 2048 || buffer.Length % 2 != 0)
            throw new InvalidOperationException("A verificação de áudio requer um mixer mudo e um bloco estéreo.");
        return Mix(buffer);
    }
}
