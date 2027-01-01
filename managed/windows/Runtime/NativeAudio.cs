// SPDX-License-Identifier: MIT
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Somnium.Windows;

// Uma saída PCM por sessão. O ganho e o panorama são aplicados na mistura
// local. O volume do Windows e os dispositivos de outros apps não mudam.
internal sealed partial class NativeAudio : IDisposable
{
    private const int Rate = 44100;
    private sealed record Clip(float[] Samples, int Channels, int Rate);
    private sealed class Voice(string id, Clip clip, bool loop, bool spatial, double gain)
    {
        public readonly string Id = id;
        public readonly Clip Clip = clip;
        public readonly bool Loop = loop;
        public readonly bool Spatial = spatial;
        private readonly double gainValue = gain;
        public double Cursor;
        public double Left = gain, Right = gain;

        public void Position(JsonArray source, JsonArray listener)
        {
            double Delta(int axis) => source[axis]!.GetValue<double>() - listener[axis]!.GetValue<double>();
            double x = Delta(0), y = Delta(1), z = Delta(2);
            double scale = gainValue / (1 + Math.Sqrt(x * x + y * y + z * z) * 0.3);
            double pan = Math.Clamp(x / 8, -1, 1);
            Left = scale * Math.Sqrt(1 - pan);
            Right = scale * Math.Sqrt(1 + pan);
        }
    }
    private readonly List<Voice> voices = [];
    private readonly Dictionary<string, Clip> decoded = [];
    private readonly Dictionary<string, string> assets = [];
    private readonly AutoResetEvent available = new(false);
    private Thread? output;
    private volatile bool closing;
    private volatile bool paused;
    private volatile bool muted;
    private double volume = 1;
    private nint device;
    private volatile string? failure;
    public bool Muted { get => muted; set => muted = value; }
    public double Volume { get => Volatile.Read(ref volume); set => Volatile.Write(ref volume, value); }

    public void Open(JsonObject project)
    {
        Stop(null, false);
        decoded.Clear();
        assets.Clear();
        if (project["assets"] is JsonArray media)
            foreach (var item in media.OfType<JsonObject>())
                if (item["kind"]?.ToString() == "audio")
                    assets[item["id"]!.ToString()] = item["data"]!.ToString();
        Volume = project["volume"]?.GetValue<double>() ?? 1;
        paused = false;
    }

    public void Pause(bool pause)
    {
        paused = pause;
        available.Set();
    }

    public void Stop(string? id, bool loopsOnly)
    {
        lock (voices) voices.RemoveAll(v => id == null || (id == v.Id && (!loopsOnly || v.Loop)));
    }

    public void Play(JsonObject item, JsonArray listener)
    {
        if (failure != null) return;
        var source = item["sound"]!;
        string tone = source["tone"]!.ToString();
        string asset = source["asset"]!.ToString();
        bool imported = assets.TryGetValue(asset, out var data);
        bool loop = imported && source["loop"]!.GetValue<bool>();
        if ((!imported && tone == "none") || (Muted && !loop)) return;
        string key = imported ? "file." + asset : "tone." + tone;
        if (!decoded.TryGetValue(key, out var clip))
            decoded[key] = clip = imported ? Wave(data!) : Effect(tone);
        var voice = new Voice(item["id"]!.ToString(), clip, loop,
            source["spatial"]!.GetValue<bool>(), source["volume"]!.GetValue<double>());
        if (voice.Spatial) voice.Position(item["position"]!.AsArray(), listener);
        if (output == null)
        {
            var format = new Format();
            if (waveOutOpen(out device, uint.MaxValue, ref format, available.SafeWaitHandle.DangerousGetHandle(),
                            0, 0x50000 /* CALLBACK_EVENT */) != 0)
            {
                failure = "Saída de áudio indisponível.";
                throw new IOException(failure);
            }
            output = new Thread(Pump) { IsBackground = true, Name = "Somnium PCM" };
            output.Start();
        }
        lock (voices)
        {
            if (voices.Count >= 64) voices.RemoveAt(0);
            voices.Add(voice);
        }
        available.Set();
    }

    public void Update(Dictionary<string, JsonObject> objects, JsonArray listener)
    {
        lock (voices)
            foreach (var voice in voices)
                if (voice.Spatial && objects.TryGetValue(voice.Id, out var source))
                    voice.Position(source["position"]!.AsArray(), listener);
    }

    private bool Mix(Span<short> samples)
    {
        Span<double> mix = stackalloc double[samples.Length];
        mix.Clear();
        lock (voices)
        {
            if (paused || voices.Count == 0) return false;
            for (int n = voices.Count - 1; n >= 0; n--)
            {
                var voice = voices[n];
                var clip = voice.Clip;
                int length = clip.Samples.Length / clip.Channels;
                double step = (double)clip.Rate / Rate;
                for (int i = 0; i < samples.Length; i += 2)
                {
                    int index = (int)voice.Cursor * clip.Channels;
                    mix[i] += clip.Samples[index] * voice.Left;
                    mix[i + 1] += clip.Samples[index + clip.Channels - 1] * voice.Right;
                    voice.Cursor += step;
                    if (voice.Cursor < length) continue;
                    if (voice.Loop) voice.Cursor %= length;
                    else { voices.RemoveAt(n); break; }
                }
            }
        }
        double master = Muted ? 0 : Volume * short.MaxValue;
        for (int i = 0; i < samples.Length; i++)
            samples[i] = (short)Math.Clamp(mix[i] * master, short.MinValue, short.MaxValue);
        return true;
    }

    private unsafe void Pump()
    {
        // A pilha da thread retém os buffers até o driver devolver todos os
        // cabeçalhos. WHDR_INQUEUE impede a reescrita de um bloco em uso.
        const int blocks = 3, size = 1024;
        Header* headers = stackalloc Header[blocks];
        short* data = stackalloc short[blocks * size];
        uint bytes = (uint)sizeof(Header);
        int prepared = 0;
        try
        {
            for (; prepared < blocks; prepared++)
            {
                headers[prepared] = new Header { Samples = data + size * prepared, Size = size * 2 };
                if (waveOutPrepareHeader(device, headers + prepared, bytes) != 0)
                    throw new IOException("Falha ao preparar a saída de áudio.");
            }
            int n = 0;
            while (!closing)
            {
                if ((headers[n].Flags & 16) != 0 || !Mix(new Span<short>(headers[n].Samples, size)))
                {
                    available.WaitOne();
                    continue;
                }
                if (waveOutWrite(device, headers + n, bytes) != 0)
                    throw new IOException("Falha ao enviar o áudio.");
                n = (n + 1) % blocks;
            }
        }
        catch (IOException ex) { failure = ex.Message; }
        finally
        {
            waveOutReset(device);
            for (int i = 0; i < prepared; i++) waveOutUnprepareHeader(device, headers + i, bytes);
            waveOutClose(device);
        }
    }

    public void Dispose()
    {
        closing = true;
        available.Set();
        output?.Join();
        available.Dispose();
    }

    // Os quatro efeitos curtos definidos em engine/audio.ts.
    private static Clip Effect(string tone)
    {
        var (start, end, seconds) = tone switch
        {
            "chime" => (1150d, 1780d, 0.33),
            "tap" => (220d, 48d, 0.09),
            "error" => (180d, 65d, 0.24),
            "jump" => (280d, 770d, 0.17),
            _ => throw new InvalidDataException("Efeito desconhecido.")
        };
        var result = new float[(int)(seconds * Rate)];
        double phase = 0;
        for (int i = 0; i < result.Length; i++)
        {
            double t = (double)i / Rate;
            double ramp = t < 0.009 ? t / 0.009 : (seconds - t) / (seconds - 0.009);
            double sample = Math.Sin(phase);
            if (tone == "error") sample = 2 * Math.Asin(sample) / Math.PI;
            result[i] = (float)(sample * 0.0001 * Math.Pow(4500, ramp));
            phase += Math.Tau * start * Math.Pow(end / start, t / seconds) / Rate;
        }
        return new Clip(result, 1, Rate);
    }

    private static Clip Wave(string data)
    {
        ReadOnlySpan<byte> file = Convert.FromBase64String(data[(data.IndexOf(',') + 1)..]);
        if (file.Length < 12 || !file[..4].SequenceEqual("RIFF"u8) || !file[8..12].SequenceEqual("WAVE"u8))
            throw new InvalidDataException("Use um arquivo WAV PCM para o áudio do Windows.");
        int format = 0, channels = 0, rate = 0, bits = 0;
        ReadOnlySpan<byte> pcm = [];
        for (int i = 12; i <= file.Length - 8;)
        {
            int count = ReadInt32LittleEndian(file[(i + 4)..]);
            if (count < 0 || count > file.Length - i - 8) throw new InvalidDataException("WAV truncado.");
            var id = file.Slice(i, 4);
            var chunk = file.Slice(i + 8, count);
            if (id.SequenceEqual("fmt "u8) && count >= 16)
            {
                format = ReadUInt16LittleEndian(chunk);
                channels = ReadUInt16LittleEndian(chunk[2..]);
                rate = ReadInt32LittleEndian(chunk[4..]);
                bits = ReadUInt16LittleEndian(chunk[14..]);
            }
            if (id.SequenceEqual("data"u8)) pcm = chunk;
            i += count + 8 + (count & 1);
        }
        if (format != 1 || channels is < 1 or > 2 || rate is < 8000 or > 192000 ||
            bits is not (8 or 16 or 24 or 32) || pcm.IsEmpty || pcm.Length % (bits / 8 * channels) != 0)
            throw new InvalidDataException("WAV inválido. Use PCM mono ou estéreo.");
        var samples = new float[pcm.Length / (bits / 8)];
        for (int i = 0; i < samples.Length; i++, pcm = pcm[(bits / 8)..])
            samples[i] = bits switch
            {
                8 => (pcm[0] - 128) / 128f,
                16 => ReadInt16LittleEndian(pcm) / 32768f,
                24 => (pcm[2] << 24 | pcm[1] << 16 | pcm[0] << 8) / 2147483648f,
                _ => ReadInt32LittleEndian(pcm) / 2147483648f
            };
        return new Clip(samples, channels, rate);
    }

    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    private struct Format()
    {
        public ushort Type = 1, Channels = 2;
        public uint Samples = Rate, Bytes = Rate * 4;
        public ushort Align = 4, Bits = 16, Extra = 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct Header
    {
        public short* Samples;
        public uint Size, Recorded;
        public nint User;
        public volatile uint Flags;
        public uint Loops;
        public nint Next, Reserved;
    }

    [DllImport("winmm.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int waveOutOpen(out nint device, uint index, ref Format format, nint evt, nint data, uint flags);
    [DllImport("winmm.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern unsafe int waveOutPrepareHeader(nint device, Header* header, uint size);
    [DllImport("winmm.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern unsafe int waveOutUnprepareHeader(nint device, Header* header, uint size);
    [DllImport("winmm.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern unsafe int waveOutWrite(nint device, Header* header, uint size);
    [DllImport("winmm.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int waveOutReset(nint device);
    [DllImport("winmm.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int waveOutClose(nint device);
}
