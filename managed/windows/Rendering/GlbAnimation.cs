// SPDX-License-Identifier: MIT
using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json.Nodes;
using static Somnium.Windows.SceneData;

namespace Somnium.Windows;

public sealed partial class SceneRenderer
{
    sealed partial class GlbAsset
    {
        sealed record Clip(string Name, Track[] Tracks, float Duration);

        void ReadClips(JsonObject doc, Buffers buffers, HashSet<int> visited)
        {
            if (doc["animations"] is not JsonArray animations) return;
            foreach (var animation in animations.OfType<JsonObject>())
            {
                List<Track> tracks = [];
                float duration = 0;
                foreach (var channel in animation["channels"]?.AsArray() ?? throw Invalid())
                {
                    var target = channel?["target"] ?? throw Invalid();
                    int node = Int(target["node"]);
                    if (!visited.Contains(node)) continue;
                    string path = Text(target["path"]);
                    if (path is not ("rotation" or "translation" or "scale" or "weights")) continue;
                    var sampler = Entry(animation["samplers"], Int(channel?["sampler"]));
                    var keys = buffers.Values(sampler["input"]);
                    var samples = buffers.Values(sampler["output"]);
                    string mode = Text(sampler["interpolation"], "LINEAR");
                    if (mode is not ("LINEAR" or "STEP" or "CUBICSPLINE")) throw Invalid();
                    int outputs = path == "weights" ? morphWeights[node].Length : 1;
                    int channels = path switch { "rotation" => 4, "weights" => 1, _ => 3 };
                    if (keys.Channels != 1 || keys.Component != 5126 || outputs == 0 ||
                        (long)keys.Count * outputs * (mode == "CUBICSPLINE" ? 3 : 1) != samples.Count ||
                        samples.Channels != channels) throw Invalid();
                    float previous = -1;
                    for (int i = 0; i < keys.Count; i++)
                    {
                        float current = keys[i].X;
                        if (current < 0 || current <= previous) throw Invalid();
                        previous = current;
                    }
                    tracks.Add(new(node, path, mode, keys, samples, outputs));
                    duration = MathF.Max(duration, previous);
                }
                clips.Add(new(Text(animation["name"]), tracks.ToArray(), duration));
            }
        }

        sealed record Track(int Index, string Path, string Mode, Accessor Keys, Accessor Values, int Outputs)
        {
            public void Sample(Pose[] poses, float[][] weights, float time)
            {
                int a = 0, b = Keys.Count - 1;
                while (b - a > 1)
                {
                    int middle = (a + b) / 2;
                    if (Keys[middle].X <= time) a = middle;
                    else b = middle;
                }
                float span = Keys[b].X - Keys[a].X;
                float t = span > 0 ? Math.Clamp((time - Keys[a].X) / span, 0, 1) : 0;
                if (Path == "weights")
                {
                    for (int i = 0; i < Outputs; i++)
                        weights[Index][i] = SampleValue(a, b, t, span, i).X;
                    return;
                }
                if (Path == "rotation" && Mode == "LINEAR")
                {
                    poses[Index] = poses[Index] with { R = Quaternion.Slerp(Rotation(Values[a]), Rotation(Values[b]), t) };
                    return;
                }
                var value = SampleValue(a, b, t, span, 0);
                var xyz = new Vector3(value.X, value.Y, value.Z);
                poses[Index] = Path switch
                {
                    "rotation" => poses[Index] with { R = Rotation(value) },
                    "translation" => poses[Index] with { T = xyz },
                    "scale" => poses[Index] with { S = xyz },
                    _ => poses[Index]
                };
            }

            Vector4 SampleValue(int a, int b, float t, float span, int offset)
            {
                // Em um clipe de pesos, cada quadro contém um escalar por alvo. O
                // formato cúbico agrupa os vetores de entrada, valor e saída por chave.
                if (Mode == "CUBICSPLINE")
                {
                    float tt = t * t, ttt = tt * t;
                    int p = (3 * a + 1) * Outputs + offset, q = (3 * b + 1) * Outputs + offset;
                    return Values[p] * (2 * ttt - 3 * tt + 1) + Values[q] * (3 * tt - 2 * ttt) +
                        span * (Values[p + Outputs] * (ttt - 2 * tt + t) + Values[q - Outputs] * (ttt - tt));
                }
                if (Mode == "STEP") return Values[(t >= 1 ? b : a) * Outputs + offset];
                return Vector4.Lerp(Values[a * Outputs + offset], Values[b * Outputs + offset], t);
            }
        }
    }
}
