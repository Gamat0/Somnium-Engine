// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed class MachineInputs
{
    public readonly double[] Velocity;
    public bool Grounded;
    public double Score;
    public double Health;
    public readonly Dictionary<string, double> Variables = new(StringComparer.Ordinal);
    public MachineInputs(JsonObject scene, JsonObject actor)
    {
        var v = SceneData.Vec(actor["collider"]?["velocity"]);
        Velocity = [v.X, v.Y, v.Z];
        Health = scene.Objects("entities").FirstOrDefault(e => e["controller"] != null && e.B("active"))?["controller"].N("health", 3) ?? 3;
    }
    public double Speed => Math.Sqrt(Velocity.Sum(v => v * v));
}

// A prévia usa passos fixos e a mesma ordem de avaliação de
// engine/state-machine.ts. Os clipes são amostrados pelo núcleo C++.
// Não há execução de scripts, colisões ou regras da cena de origem.
internal sealed class StateMachinePreview
{
    public const double Epsilon = 1e-7;
    sealed class ClipData
    {
        public readonly AnimationClip Clip;
        public readonly int[] Keys;
        public ClipData(JsonObject actor, MachineState state)
        {
            Clip = new AnimationClip(actor, state.Clip);
            Keys = Clip.Keys.Select(k => k.Track).Distinct().ToArray();
        }
    }
    readonly Dictionary<string, ClipData> clips;
    readonly MachineGraph graph;
    readonly JsonObject scratch;
    readonly double[] origin = new double[AnimationClip.Tracks.Length];
    MachineTransition[] outgoing = [];
    public JsonObject Scene { get; }
    public JsonObject Target { get; }
    public MachineInputs Inputs { get; }
    public MachineState? Active { get; private set; }
    public MachineTransition? LastTransition { get; private set; }
    public int Frame { get; private set; }
    public int Changes { get; private set; }
    int since;
    public double Time => Frame / 60.0;
    public double Elapsed => (Frame - since) / 60.0;
    public double Cycles => Active == null ? 0 : Elapsed / Active.Cycle;
    public double Progress => Active == null ? 0 : Active.Clip.B("loop") ? Cycles % 1 : Math.Min(Cycles, 1);
    public double BlendProgress => LastTransition is { Blend: > 0 } edge ? Math.Clamp(Elapsed / edge.Blend, 0, 1) : 1;
    public bool Blending => LastTransition != null && Elapsed + Epsilon < LastTransition.Blend;
    public StateMachinePreview(StateMachineModel model, MachineInputs inputs, string? force = null)
    {
        graph = model.Graph;
        Scene = model.Scene.DeepClone().AsObject();
        Target = Scene.Item("entities", model.Actor.S("id")) ?? throw new InvalidDataException("O objeto não está na cena.");
        scratch = Target.DeepClone().AsObject();
        Inputs = inputs;
        clips = graph.States.ToDictionary(s => s.Id, s => new ClipData(Target, s));
        if (graph.State(force ?? graph.Initial) is { } state) Enter(state, null);
    }
    void Enter(MachineState state, MachineTransition? edge)
    {
        Active = state;
        since = Frame;
        LastTransition = edge;
        if (edge != null) Changes++;
        outgoing = graph.Transitions.Where(t => (t.From == StateMachineModel.Any || t.From == state.Id) && t.To != state.Id).ToArray();
        if (edge is { Blend: > 0 })
            foreach (int channel in clips[state.Id].Keys) origin[channel] = AnimationClip.Read(Target, channel);
        Sample(state);
    }
    void Sample(MachineState state)
    {
        var data = clips[state.Id];
        data.Clip.Preview(scratch, Elapsed, true);
        double f = BlendProgress;
        double weight = f * f * (3 - 2 * f);
        foreach (int channel in data.Keys)
        {
            double value = AnimationClip.Read(scratch, channel);
            if (Blending)
            {
                double delta = value - origin[channel];
                if (channel is >= 3 and < 6) delta = (delta % 360 + 540) % 360 - 180;
                value = origin[channel] + delta * weight;
            }
            if (channel < 9) Target[channel < 3 ? "position" : channel < 6 ? "rotation" : "scale"]![channel % 3] = value;
            else if (channel == 9 && Target["mesh"] is JsonObject mesh) mesh["opacity"] = Math.Clamp(value, 0, 1);
            else if (channel == 10 && Target["light"] is JsonObject light) light["power"] = Math.Max(0, value);
        }
    }
    public double Value(MachineCondition condition) => condition.Source switch
    {
        "speed" => Inputs.Speed,
        "vx" => Inputs.Velocity[0],
        "vy" => Inputs.Velocity[1],
        "vz" => Inputs.Velocity[2],
        "grounded" => Inputs.Grounded ? 1 : 0,
        "time" => Elapsed,
        "cycles" => Cycles,
        "score" => Inputs.Score,
        "health" => Inputs.Health,
        "variable" => Inputs.Variables.GetValueOrDefault(condition.Variable),
        _ => 0
    };
    public bool Matches(MachineCondition condition)
    {
        double delta = Value(condition) - condition.Value;
        return condition.Op switch
        {
            "gt" => delta > Epsilon,
            "gte" => delta >= -Epsilon,
            "lt" => delta < -Epsilon,
            "lte" => delta <= Epsilon,
            "eq" => Math.Abs(delta) <= Epsilon,
            "neq" => Math.Abs(delta) > Epsilon,
            _ => false
        };
    }
    public bool Ready(MachineTransition edge) => Active != null && !Blending && edge.To != Active.Id &&
        (edge.From == "*" || edge.From == Active.Id) && Elapsed + Epsilon >= edge.Exit && edge.Conditions.All(Matches);
    public void Step()
    {
        if (Active is not { } current) return;
        Frame++;
        Sample(current);
        if (Blending) return;
        foreach (var edge in outgoing)
        {
            if (!Ready(edge)) continue;
            Enter(graph.State(edge.To)!, edge);
            return;
        }
    }
}
