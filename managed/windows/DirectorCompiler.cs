// SPDX-License-Identifier: MIT
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

namespace Somnium.Windows;

// Os registros da direção são instantâneos imutáveis. Cada bloco guarda uma
// cópia do clipe, de modo que a edição de uma tomada não muda as demais.
internal sealed record DirectorBlock(string Id, string Name, double Start, double Duration, int Repeats,
    bool Reverse, JsonObject Clip)
{
    [JsonIgnore] public double End => Start + Duration;
    [JsonIgnore] public int Passes => Repeats * (Clip.B("pingpong") ? 2 : 1);
    [JsonIgnore] public double NaturalDuration => Passes * Clip.N("duration", 1);
}

internal sealed record DirectorTrack(string Id, string Target, string Label, bool Enabled,
    JsonObject? Original, string Hash, DirectorBlock[] Blocks);

internal sealed record DirectorShot(string Id, string Name, string Source, double Time, string Ease,
    double Blend, double[] Position, double[] Rotation)
{
    public static DirectorShot Capture(JsonObject scene, JsonObject camera, double time)
    {
        double[] position, rotation;
        // Para câmeras na raiz mantenha a precisão decimal dos ângulos de autoria.
        if (camera.S("parent") == "")
        {
            position = Enumerable.Range(0, 3).Select(k => AnimationClip.Read(camera, k)).ToArray();
            rotation = Enumerable.Range(3, 3).Select(k => AnimationClip.Read(camera, k)).ToArray();
        }
        else
        {
            var (eye, turn) = SceneData.CameraPose(scene, camera, requireParent: true);
            var angles = SceneData.CameraAngles(turn);
            position = [eye.X, eye.Y, eye.Z];
            rotation = [angles.X, angles.Y, angles.Z];
        }
        return new(Id: Ui.Id(), camera.S("name", "Vista do editor"), camera.S("id"), time, "step", 0, position, rotation);
    }
}

internal sealed record DirectorCamera(string Target, string Label, bool Enabled, JsonObject? Original,
    string Hash, string Previous, DirectorShot[] Shots);

internal sealed record DirectorSequence(int Version, double Duration, bool Loop, DirectorTrack[] Tracks,
    DirectorCamera? Camera)
{
    static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public static DirectorSequence Read(JsonObject scene) =>
        scene["director"]?.Deserialize<DirectorSequence>(Options) ?? new(1, 6, false, [], null);
    public JsonObject Write() => JsonSerializer.SerializeToNode(this, Options)!.AsObject();
}

internal static class DirectorCompiler
{
    public const double Epsilon = 1e-8;
    public const double Minimum = .01;
    public const double Maximum = 3600;
    const int Limit = 10000;

    // O hash representa o conteúdo do clipe, independentemente da formatação
    // do arquivo. Assim a reabertura detecta alterações feitas em Animação.
    public static string Fingerprint(JsonObject obj, JsonObject? animator)
    {
        string json = animator == null ? "null" : new AnimationClip(obj, animator).Document().ToJsonString();
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
    }

    static void CheckTime(double value, double min, double max, string reason)
    {
        if (!double.IsFinite(value) || value < min || value > max)
            throw new InvalidDataException(reason);
    }
    public static void Validate(DirectorSequence data)
    {
        if (data.Version != 1) throw new InvalidDataException("Versão de direção não reconhecida.");
        CheckTime(data.Duration, Minimum, Maximum, "Use uma duração entre 0,01 e 3.600 segundos.");
        if (data.Tracks.Length > 256) throw new InvalidDataException("A sequência comporta até 256 faixas de objetos.");
        HashSet<string> targets = [], identifiers = [];
        foreach (var track in data.Tracks)
        {
            if (!targets.Add(track.Target) || !identifiers.Add(track.Id))
                throw new InvalidDataException("Um objeto só pode receber uma faixa da sequência.");
            if (track.Blocks.Length > 512) throw new InvalidDataException("Limite de 512 blocos por faixa.");
            double previous = 0;
            foreach (var block in track.Blocks)
            {
                if (!identifiers.Add(block.Id)) throw new InvalidDataException("Identificador de bloco repetido.");
                CheckTime(block.Start, 0, Maximum, "O bloco precisa começar dentro da sequência.");
                CheckTime(block.Duration, Minimum, Maximum, "Cada bloco precisa de pelo menos 0,01 segundo.");
                if (block.Start < previous - Epsilon)
                    throw new InvalidDataException($"Os blocos de “{track.Label}” não podem se sobrepor.");
                if (block.End > data.Duration + Epsilon)
                    throw new InvalidDataException($"O bloco “{block.Name}” ultrapassaria o fim da sequência.");
                if (block.Repeats is < 1 or > 128)
                    throw new InvalidDataException("Escolha de 1 a 128 ciclos por bloco.");
                previous = block.End;
            }
        }
        if (data.Camera is not { } camera) return;
        if (!targets.Add(camera.Target)) throw new InvalidDataException("A câmera de saída já tem uma faixa de objeto.");
        if (camera.Shots.Length > 800) throw new InvalidDataException("Limite de 800 tomadas por sequência.");
        double time = -1;
        foreach (var shot in camera.Shots)
        {
            if (!identifiers.Add(shot.Id)) throw new InvalidDataException("Identificador de tomada repetido.");
            CheckTime(shot.Time, 0, data.Duration, "A tomada ultrapassaria o fim da sequência.");
            if (time >= 0 && shot.Time - time < Epsilon)
                throw new InvalidDataException("Já existe uma tomada neste instante. Mova o cursor ou recapture a tomada.");
            if (shot.Position.Length != 3 || shot.Rotation.Length != 3 ||
                shot.Position.Concat(shot.Rotation).Any(v => !double.IsFinite(v) || Math.Abs(v) > 1e6))
                throw new InvalidDataException("A pose da câmera excede o intervalo permitido.");
            if (!AnimationClip.Curves.Contains(shot.Ease)) throw new InvalidDataException("Transição desconhecida.");
            CheckTime(shot.Blend, 0, Maximum, "A transição deve durar entre 0 e 3.600 segundos.");
            time = shot.Time;
        }
    }

    readonly record struct ValueAt(double Time, double Value, int Ease, bool Before = false);
    sealed class Builder
    {
        readonly List<ValueAt>[] lanes = AnimationClip.Tracks.Select(_ => new List<ValueAt>()).ToArray();
        int total;
        public void Put(int track, double time, double value, int ease)
        {
            if (total >= Limit)
                throw new InvalidDataException("A faixa ultrapassaria 10.000 chaves. Reduza a repetição ou a quantidade de blocos.");
            if (!double.IsFinite(value) || Math.Abs(value) > 1e6) throw new InvalidDataException("Valor de chave fora dos limites do clipe.");
            lanes[track].Add(new(time, value, ease));
            total++;
        }
        public void Start(int track, double time, JsonObject obj)
        {
            var lane = lanes[track];
            if (lane.Count == 0)
            {
                if (time > 0) Put(track, 0, AnimationClip.Read(obj, track), 2);
                return;
            }
            // Na fronteira entre blocos, o novo bloco deve vencer no instante
            // exato. O fim anterior permanece até o double imediatamente antes.
            for (int i = lane.Count - 1; i >= 0 && lane[i].Time >= time; --i)
                lane[i] = lane[i] with { Time = Math.Max(0, Math.BitDecrement(time)) };
        }
        public JsonObject? Finish(DirectorSequence data)
        {
            if (total == 0) return null;
            JsonArray keys = [];
            for (int i = 0; i < lanes.Length; i++)
                foreach (var key in lanes[i])
                    keys.Add(new JsonObject
                    {
                        ["track"] = AnimationClip.Tracks[i],
                        ["time"] = Math.Clamp(key.Time, 0, data.Duration),
                        ["value"] = key.Value,
                        ["ease"] = AnimationClip.Curves[key.Ease]
                    });
            return new JsonObject
            {
                ["duration"] = data.Duration,
                ["loop"] = data.Loop,
                ["pingpong"] = false,
                ["auto"] = true,
                ["keys"] = keys
            };
        }
    }

    // Cada curva mantém sua interpolação. As extremidades adicionais mantêm a
    // pose nos espaços vazios. No sentido inverso um degrau muda logo depois
    // da amostra exata, conforme a ordenação estável de native/animation.cpp.
    static List<ValueAt> Segment(AnimationClip clip, int track, bool reverse)
    {
        var source = clip.Lane(track).Select(i => clip.Keys[i]).ToList();
        var points = source.Where(k => k.Time >= 0 && k.Time <= clip.Duration)
            .Select(k => new ValueAt(k.Time, k.Value, k.Ease)).ToList();
        if (points.Count == 0 || points[0].Time > 0)
        {
            var prior = source.FindLastIndex(k => k.Time < 0);
            points.Insert(0, new(0, clip.Sample(track, 0), prior >= 0 ? source[prior].Ease : 2));
        }
        if (points[^1].Time < clip.Duration)
            points.Add(new(clip.Duration, clip.Sample(track, clip.Duration), 2));
        // Uma redução de duração no editor de clipes pode deixar uma chave
        // fora da régua. Ao recortar uma cúbica no meio, seu extremo já não
        // tem derivada nula. Reconstruir outro smoothstep mudaria a curva.
        // Subdivida só essas bordas. O restante mantém as chaves originais.
        bool leftCut = source[0].Time < 0 && !source.Any(k => k.Time == 0);
        bool rightCut = source[^1].Time > clip.Duration && !source.Any(k => k.Time == clip.Duration);
        if (leftCut || rightCut)
        {
            List<ValueAt> bounded = [];
            for (int i = 0; i < points.Count; ++i)
            {
                var a = points[i];
                bool clipped = i == 0 && leftCut || i == points.Count - 2 && rightCut;
                if (!clipped || a.Ease != 1 || i + 1 >= points.Count || a.Value == points[i + 1].Value)
                {
                    bounded.Add(a);
                    continue;
                }
                for (int k = 0; k < 128; ++k)
                {
                    double t = a.Time + (points[i + 1].Time - a.Time) * k / 128;
                    bounded.Add(new(t, clip.Sample(track, t), 0));
                }
            }
            points = bounded;
        }
        if (!reverse)
        {
            points[^1] = points[^1] with { Ease = 2 };
            return points;
        }
        List<ValueAt> reversed = [];
        for (int i = points.Count - 1; i >= 0;)
        {
            int first = i;
            while (first > 0 && points[first - 1].Time == points[i].Time) first--;
            var key = points[first];
            double t = clip.Duration - key.Time;
            if (i != first && t > 0)
                reversed.Add(new(t, points[i].Value, 2, Before: true));
            int ease = first > 0 ? points[first - 1].Ease : 2;
            reversed.Add(new(t, key.Value, ease));
            if (first > 0 && ease == 2 && points[first - 1].Value != key.Value)
                reversed.Add(new(t, points[first - 1].Value, 2));
            i = first - 1;
        }
        return reversed;
    }

    public static JsonObject? ObjectClip(DirectorSequence data, DirectorTrack track, JsonObject entity)
    {
        var output = new Builder();
        foreach (var block in track.Blocks)
        {
            var source = new AnimationClip(entity, block.Clip);
            int passes = block.Passes;
            for (int channel = 0; channel < AnimationClip.Tracks.Length; ++channel)
            {
                if (source.Lane(channel).Length == 0) continue;
                var forward = Segment(source, channel, false);
                List<ValueAt>? backward = null;
                for (int pass = 0; pass < passes; pass++)
                {
                    bool reverse = block.Reverse ^ (source.PingPong && (pass & 1) == 1);
                    var points = reverse ? backward ??= Segment(source, channel, true) : forward;
                    double start = block.Start + block.Duration * pass / passes;
                    double end = block.Start + block.Duration * (pass + 1) / passes;
                    output.Start(channel, start, entity);
                    foreach (var sample in points)
                    {
                        double time = sample.Time == source.Duration ? end :
                            start + (end - start) * (sample.Time / source.Duration);
                        // Só desloque a amostra depois da mudança de escala e
                        // origem. Fazer isso antes pode fundir chaves distintas.
                        if (sample.Before && time > start) time = Math.BitDecrement(time);
                        output.Put(channel, time, sample.Value, sample.Ease);
                    }
                }
            }
        }
        return output.Finish(data);
    }

    public static JsonObject? CameraClip(DirectorSequence data, DirectorCamera camera, JsonObject entity)
    {
        if (camera.Shots.Length == 0) return null;
        var output = new Builder();
        for (int channel = 0; channel < 6; channel++)
        {
            double value = AnimationClip.Read(entity, channel);
            double last = 0;
            foreach (var shot in camera.Shots)
            {
                double next = channel < 3 ? shot.Position[channel] : shot.Rotation[channel - 3];
                int ease = Array.IndexOf(AnimationClip.Curves, shot.Ease);
                double blend = ease == 2 ? 0 : Math.Min(shot.Time - last, shot.Blend);
                if (shot.Time > last)
                {
                    double begin = shot.Time - blend;
                    if (begin > last) output.Put(channel, last, value, 2);
                    if (blend > 0)
                    {
                        if (channel >= 3) next = value + Math.IEEERemainder(next - value, 360);
                        output.Put(channel, begin, value, ease);
                    }
                }
                value = next;
                last = shot.Time;
            }
            output.Put(channel, last, value, 2);
        }
        return output.Finish(data);
    }
}
