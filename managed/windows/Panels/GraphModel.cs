// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed class GraphModel
{
    public JsonObject Data { get; private set; }
    public IEnumerable<JsonObject> Nodes => Data.Objects("nodes");
    public string Output => Data.S("output");
    public string Active { get; set; }
    public JsonObject? Selected => Find(Active);
    public JsonObject? Find(string id) => Data.Item("nodes", id);
    readonly List<string> undo = [], redo = [];
    public bool HasUndo => undo.Count > 0;
    public bool HasRedo => redo.Count > 0;
    public GraphModel(JsonObject? data)
    {
        Data = data?.DeepClone().AsObject() ?? Preset("base"); Active = Output;
    }
    public void Save()
    {
        undo.Add(Data.ToJsonString());
        if (undo.Count > 80) undo.RemoveAt(0);
        redo.Clear();
    }
    public void Undo(bool forward)
    {
        var from = forward ? redo : undo; var to = forward ? undo : redo;
        if (from.Count == 0) return;
        to.Add(Data.ToJsonString()); Data = JsonNode.Parse(from[^1])!.AsObject(); from.RemoveAt(from.Count - 1);
        if (Selected == null) Active = Output;
    }
    static double StartValue(string op) => op switch { "mix" or "threshold" => .5, "checker" or "bands" => 8, "sine" => 6.28318, _ => 1 };
    static JsonObject Node(string id, string op, int x, int y, string? a = null, string? b = null, string color = "#79ceff", double? value = null)
    {
        var n = new JsonObject { ["id"] = id, ["op"] = op, ["x"] = x, ["y"] = y, ["value"] = value ?? StartValue(op), ["color"] = color };
        if (a != null) n["a"] = a; if (b != null) n["b"] = b; return n;
    }
    public static JsonObject Preset(string mode)
    {
        JsonArray nodes = mode switch
        {
            "checker" => new JsonArray(Node("uv", "uv", 26, 52), Node("tiles", "checker", 232, 52, "uv"),
                Node("base", "base", 232, 190), Node("out", "multiply", 438, 119, "tiles", "base")),
            "stripes" => new JsonArray(Node("uv", "uv", 26, 63), Node("lines", "bands", 232, 63, "uv"),
                Node("base", "color", 232, 208, color: "#fb8554"), Node("out", "mix", 438, 107, "lines", "base")),
            "pulse" => new JsonArray(Node("clock", "time", 26, 43), Node("pulse", "sine", 232, 43, "clock", value: 2.2),
                Node("base", "base", 232, 190), Node("out", "multiply", 438, 101, "base", "pulse")),
            "gradient" => new JsonArray(Node("uv", "uv", 22, 40), Node("height", "y", 216, 40, "uv"),
                Node("tone", "color", 216, 195, color: "#77ccdd"), Node("out", "multiply", 414, 116, "tone", "height")),
            "gray" => new JsonArray(Node("base", "base", 45, 110), Node("out", "gray", 277, 110, "base")),
            "normal" => new JsonArray(Node("out", "normal", 193, 106)),
            _ => new JsonArray(Node("out", "base", 193, 106))
        };
        return new JsonObject { ["nodes"] = nodes, ["output"] = "out" };
    }
    public void Load(string mode) { Save(); Data = Preset(mode); Active = Output; }
    public void Insert(string op, int x, int y)
    {
        if (Nodes.Count() >= MaterialProgram.Limit) throw new InvalidDataException("O grafo permite 64 nós.");
        var info = MaterialProgram.Info(op);
        Save();
        string id = Id();
        var node = Node(id, op, Math.Clamp(x, -9900, 9900), Math.Clamp(y, -9900, 9900), info.inputs >= 1 ? Active : null, info.inputs == 2 ? Output : null);
        Data.A("nodes").Add(node);
        Active = id;
        if (info.inputs > 0) Data["output"] = id;
    }
    public void Connect(string from, string to, string slot)
    {
        if (slot is not ("a" or "b") || Find(from) == null || Find(to) is not JsonObject target) throw new InvalidDataException("Porta inválida.");
        if (MaterialProgram.Info(target.S("op")).inputs < (slot == "a" ? 1 : 2)) throw new InvalidDataException("Entrada ausente.");
        if (target.S(slot) == from) return;
        var prior = target.S(slot);
        target[slot] = from;
        try { MaterialProgram.Generate(Data); }
        finally { target[slot] = prior; }
        Save(); target[slot] = from; Active = to;
    }
    public void SetOutput()
    {
        if (Output == Active) return;
        Save(); Data["output"] = Active;
    }
    public void Remove()
    {
        if (Selected is not JsonObject node || Nodes.Count() == 1) return;
        if (Nodes.Any(n => n.S("a") == Active || n.S("b") == Active))
            throw new InvalidDataException("Mude as conexões que usam este nó antes de removê-lo.");
        Save(); Data.A("nodes").Remove(node);
        if (Active == Output) Data["output"] = Nodes.Last().S("id");
        Active = Output;
    }
    public void Edit(string name, JsonNode value)
    {
        if (Selected is not JsonObject node || JsonNode.DeepEquals(node[name], value)) return;
        Save(); node[name] = value;
    }
}
