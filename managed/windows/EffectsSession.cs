// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

// Esta sessão mantém recursos e referências das malhas no documento de
// trabalho. O histórico armazena apenas os campos alterados, nunca as imagens.
internal sealed class EffectsSession
{
    public static readonly Dictionary<string, string> LightTypes = new()
    {
        ["point"] = "Pontual",
        ["spot"] = "Refletor",
        ["sun"] = "Direcional",
        ["ambient"] = "Ambiente",
        ["global2d"] = "Global 2D",
        ["spot2d"] = "Local 2D"
    };
    internal const string SourceRadiusLabel = "Raio HDRP (m)";
    internal const string SourceRadiusTip = "Raio da fonte em metros no perfil HDRP. O padrão é 0,025 m.";
    internal const double DefaultSourceRadius = .025, MaxSourceRadius = 1000;
    internal static bool CanEditSourceRadius(JsonObject scene, JsonObject light) =>
        scene.S("mode", "3D") == "3D" && light.S("type") is "point" or "spot";

    static bool ValidSourceRadius(JsonNode value)
    {
        if (value is not JsonValue number || number.GetValueKind() != JsonValueKind.Number) return false;
        // Leia os tipos de ponto flutuante antes de serializar um possível NaN.
        double radius = number.TryGetValue<double>(out var d) ? d
            : number.TryGetValue<float>(out var f) ? f
            : double.Parse(number.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture);
        return double.IsFinite(radius) && radius is >= 0 and <= MaxSourceRadius;
    }

    internal static readonly (string Key, string Label, double Default, double Max, double Slider, decimal Step)[] Local2DFields =
    [
        ("range", "Raio externo", 5, 1e6, 60, .1m),
        ("innerRadius", "Raio interno", 0, 1e6, 60, .1m),
        ("outerAngle2D", "Ângulo ext. (°)", 360, 360, 360, 1m),
        ("innerAngle2D", "Ângulo int. (°)", 360, 360, 360, 1m),
        ("falloff2D", "Atenuação", .5, 1, 1, .01m)
    ];

    static JsonObject LightTypeFields(JsonObject light, string type)
    {
        if (!LightTypes.ContainsKey(type)) throw new InvalidDataException("Tipo de luz desconhecido.");
        var fields = new JsonObject { ["type"] = type };
        if (type is "global2d" or "spot2d")
        {
            fields["shadows"] = false;
            if (type == "global2d") fields["range"] = 0;
            else
                foreach (var field in Local2DFields)
                    if (light[field.Key] == null || field.Key == "range" && light.S("type") != type)
                        fields[field.Key] = field.Default;
        }
        return fields;
    }

    public static void ApplyLightType(JsonObject light, string type)
    {
        foreach (var pair in LightTypeFields(light, type)) light[pair.Key] = pair.Value!.DeepClone();
    }

    internal static string LayerIds(JsonObject light) => light["spriteLayers"] is JsonArray layers
        ? string.Join(", ", layers.Select(value => value?.ToString())) : "*";
    internal static string LayerLabel(JsonObject light) => light["spriteLayers"] is JsonArray layers
        ? layers.Count == 0 ? "Nenhuma" : layers.Count > 3 ? $"{layers.Count} camadas" : LayerIds(light) : "Todas";

    internal static JsonArray? ParseLayerIds(string input)
    {
        if (input.Trim() == "*") return null;
        var values = new JsonArray();
        if (string.IsNullOrWhiteSpace(input)) return values;
        var used = new HashSet<int>();
        foreach (string item in input.Split(',', StringSplitOptions.TrimEntries))
        {
            if (!int.TryParse(item, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
                throw new InvalidDataException("Informe IDs inteiros de 32 bits separados por vírgula.");
            if (!used.Add(id)) continue;
            if (used.Count > 256) throw new InvalidDataException("Escolha até 256 camadas por luz.");
            values.Add(id);
        }
        return values;
    }

    internal static string? AskLayerIds(Form owner, JsonObject light) =>
        Ask(owner, "IDs por vírgula, * para todas, vazio para nenhuma", LayerIds(light));

    public void SetLayers(JsonObject light, string input)
    {
        if (light.Root != Project || light.S("type") is not ("global2d" or "spot2d"))
            throw new InvalidDataException("Selecione uma luz 2D no documento de trabalho.");
        Patch(light, new JsonObject { ["spriteLayers"] = ParseLayerIds(input) });
    }
    public static readonly (string Name, int X, int Y)[] SunPositions =
        [("Manhã", -16, -158), ("Meio-dia", -78, -180), ("Entardecer", -3, 159), ("Noite", 24, 159)];
    public static readonly string[] Worlds = ["Dia aberto", "Crepúsculo", "Noite azul", "Névoa"];
    public static readonly string[] Emitters = ["Faíscas", "Brasa", "Neve", "Poeira luminosa"];

    public readonly JsonObject Project, Scene;
    readonly JsonObject catalog;
    readonly Dictionary<string, JsonObject> objects;
    public string Selected { get; private set; }
    public JsonObject? Target => objects.GetValueOrDefault(Selected);
    public bool Modified => undo.Count > 0;
    public bool CanRedo => redo.Count > 0;
    public int GeometryVersion { get; private set; }
    public int LightCount => objects.Values.Count(o => o["light"] != null && Enabled(o));
    public int EmitterCount => objects.Values.Count(o => o["particles"] != null && Enabled(o));
    public int LocalLights => LocalSources().Count();
    public JsonObject? Sun => objects.Values.Where(o => o["light"].S("type") == "sun" &&
        o["light"].B("enabled", true) && Enabled(o))
        .OrderByDescending(o => o.S("id") == Scene.S("sun")).ThenByDescending(o => o["light"].N("power")).FirstOrDefault();

    sealed record Entry(string Token, string Previous, string Next, Action Before, Action After);
    readonly List<Entry> undo = [], redo = [];
    bool group;

    public EffectsSession(JsonObject project, JsonObject scene, JsonObject catalog, string? selection)
    {
        this.catalog = catalog;
        Project = project.DeepClone().AsObject();
        Scene = Project.Item("scenes", scene.S("id")) ?? throw new InvalidDataException("A cena não está disponível.");
        objects = Scene.Objects("entities").ToDictionary(o => o.S("id"));
        Selected = selection != null && objects.ContainsKey(selection) ? selection : "";
    }
    public void Select(string id)
    {
        Selected = objects.ContainsKey(id) ? id : "";
        group = false;
    }
    public void EndEdit() => group = false;

    void Record(Action before, Action after, string token = "", string? next = null)
    {
        string future = next ?? Selected;
        var entry = new Entry(token, Selected, future, before, after);
        after();
        if (group && token.Length > 0 && undo.Count > 0 && undo[^1].Token == token && undo[^1].Next == Selected)
            undo[^1] = undo[^1] with { After = after };
        else undo.Add(entry);
        Selected = future;
        group = token.Length > 0;
        redo.Clear();
    }
    public void History(bool forward)
    {
        group = false;
        var from = forward ? redo : undo;
        if (from.Count == 0) return;
        var entry = from[^1];
        (forward ? entry.After : entry.Before)();
        Selected = forward ? entry.Next : entry.Previous;
        from.RemoveAt(from.Count - 1);
        (forward ? undo : redo).Add(entry);
    }

    void Patch(JsonObject parent, JsonObject values, string token = "")
    {
        var changes = values.Where(p => !JsonNode.DeepEquals(parent[p.Key], p.Value))
            .Select(p => (p.Key, Old: parent[p.Key]?.DeepClone(), New: p.Value?.DeepClone())).ToArray();
        if (changes.Length == 0) return;
        void Set(bool forward)
        {
            foreach (var item in changes)
            {
                var value = forward ? item.New : item.Old;
                if (value == null) parent.Remove(item.Key);
                else parent[item.Key] = value.DeepClone();
                if (item.Key is "count" or "spread") GeometryVersion++;
            }
        }
        Record(() => Set(false), () => Set(true), token);
    }
    public void AssignSun(string id)
    {
        if (id != "" && objects.GetValueOrDefault(id)?["light"].S("type") != "sun")
            throw new InvalidDataException("Escolha uma luz direcional.");
        Patch(Scene, new JsonObject { ["sky"] = "skybox", ["sun"] = id == "" ? null : id });
    }
    public void Field(JsonObject parent, string name, JsonNode value, bool merge = false)
    {
        if (!ReferenceEquals(parent.Root, Project))
            throw new InvalidDataException("O campo não pertence ao documento de trabalho.");
        if (name == "active" && value.GetValue<bool>() == false && AffectsCamera(parent))
            throw new InvalidDataException("A câmera principal deve permanecer ativa.");
        if (parent["material"] != null && name is not "cast")
            throw new InvalidDataException("Desvincule o material para editar a aparência local.");
        if (name is "color" or "emission" or "end" or "background" or "ambient" or "skyTint")
        {
            string raw = value.ToString();
            if (raw.Length != 7 || raw[0] != '#' || !raw.AsSpan(1).ToString().All(Uri.IsHexDigit))
                throw new InvalidDataException("Informe uma cor hexadecimal no formato #RRGGBB.");
        }
        if (name == "sourceRadius" && (!CanEditSourceRadius(Scene, parent) ||
            parent.Parent is not JsonObject lightOwner || lightOwner["light"] != parent || !ValidSourceRadius(value)))
            throw new InvalidDataException("Informe o raio em metros para uma luz pontual ou um refletor 3D.");
        if (name is "count" or "lifetime" or "power" or "fog" or "range" or "spread" or "size" or "gravity" or "opacity" or "spotAngle" or "penumbra"
            or "sunSize" or "skyClouds" or "skyHaze" or "skyExposure" or "skyRotation"
            or "innerRadius" or "outerAngle2D" or "innerAngle2D" or "falloff2D")
        {
            double n = double.Parse(value.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture);
            bool valid = name switch
            {
                "count" => n >= 1 && n <= 2000 && Math.Truncate(n) == n,
                "lifetime" => n >= .05 && n <= 100,
                "power" => n >= 0 && n <= (parent == Scene ? 100 : 100000),
                "range" when parent.S("type") == "spot2d" => n is >= 0 and <= 1e6,
                "innerRadius" => n is >= 0 and <= 1e6,
                "outerAngle2D" or "innerAngle2D" => n is >= 0 and <= 360,
                "falloff2D" => n is >= 0 and <= 1,
                "sunSize" => n is >= 0 and <= 20,
                "skyExposure" => n is >= -4 and <= 4,
                "skyRotation" => n is >= -360 and <= 360,
                "fog" or "opacity" or "penumbra" or "skyClouds" or "skyHaze" => n is >= 0 and <= 1,
                "spotAngle" => n is >= 1 and <= 178,
                _ => Math.Abs(n) <= 1e6
            };
            if (!valid) throw new InvalidDataException("Valor fora dos limites do formato da Somnium.");
        }
        if (name == "type" && parent.Parent is JsonObject owner && owner["light"] == parent)
        {
            Patch(parent, LightTypeFields(parent, value.ToString()));
            return;
        }
        string token = merge ? parent.GetPath() + "/" + name : "";
        Patch(parent, new JsonObject { [name] = value.DeepClone() }, token);
    }
    public void Axis(JsonObject parent, string key, int axis, double value)
    {
        if ((uint)axis > 2 || !double.IsFinite(value) || Math.Abs(value) > 1e6) throw new ArgumentOutOfRangeException(nameof(value));
        var vector = parent.A(key).DeepClone().AsArray();
        vector[axis] = value;
        Field(parent, key, vector, true);
    }
    public void Unlink()
    {
        if (Target?["mesh"] is JsonObject mesh && mesh["material"] != null)
            Patch(mesh, new JsonObject { ["material"] = null });
    }

    public bool Enabled(JsonObject obj)
    {
        for (int i = 0; i <= 64; ++i)
        {
            if (!obj.B("active", true)) return false;
            if (obj.S("parent") == "") return true;
            if (!objects.TryGetValue(obj.S("parent"), out var parent)) return false;
            obj = parent;
        }
        return false;
    }
    public bool AffectsCamera(JsonObject candidate)
    {
        var obj = objects.GetValueOrDefault(Scene.S("camera"));
        for (int i = 0; obj != null && i <= 64; ++i)
        {
            if (obj == candidate) return true;
            obj = objects.GetValueOrDefault(obj.S("parent"));
        }
        return false;
    }
    IEnumerable<JsonObject> LocalSources() => Scene.Objects("entities").Where(o =>
        o["light"].S("type") is "point" or "spot" && o["light"].N("power") > 0 && Enabled(o));
    public string? LightWarning()
    {
        if (Target is not { } obj || obj["light"] == null || !Enabled(obj)) return null;
        var light = obj["light"]!;
        if (light.N("power") == 0) return "A intensidade está em zero.";
        if (light.S("type") is "global2d" or "spot2d" && light["spriteLayers"] is JsonArray { Count: 0 })
            return "Nenhuma camada de sprites recebe esta luz.";
        if (light.S("type") == "spot2d" && (light.N("range", 5) == 0 || light.N("outerAngle2D", 360) == 0))
            return "O raio ou o ângulo externo é zero.";
        if (light.S("type") == "sun")
        {
            if (obj != Sun) return "Outra direcional ilumina a cena. Use esta como sol do Skybox para dar prioridade a ela.";
            if (light.B("shadows") && !Project.B("shadows")) return "Ative Sombras do projeto em Ambiente para usar esta sombra.";
        }
        if (light.S("type") is "point" or "spot" && !LocalSources().Take(256).Contains(obj))
            return "O renderizador utiliza as primeiras 256 luzes locais ativas. Desative outra para ver esta.";
        return null;
    }

    public Matrix4x4 World(JsonObject? obj)
    {
        var world = Matrix4x4.Identity;
        for (int i = 0; i <= 64 && obj != null; ++i)
        {
            world *= SceneData.Transform(obj);
            obj = objects.GetValueOrDefault(obj.S("parent"));
        }
        return world;
    }
    public void Create(string component, string type = "point", bool attach = false)
    {
        if (component is not ("light" or "particles")) throw new ArgumentException("Componente desconhecido.");
        if (!LightTypes.ContainsKey(type)) throw new ArgumentException("Tipo de luz desconhecido.");
        var data = catalog["defaults"]![component]!.DeepClone().AsObject();
        if (component == "light")
        {
            ApplyLightType(data, type);
            if (type is "global2d" or "spot2d") data["color"] = "#ffffff";
            data["power"] = type switch { "sun" => 3.0, "ambient" => .6, "spot" => 70.0, "global2d" or "spot2d" => 1.0, _ => 25.0 };
            data["shadows"] = type == "sun";
        }
        if (attach)
        {
            if (Target is not { } obj || obj[component] != null)
                throw new InvalidDataException("Selecione um objeto que ainda não tenha esse componente.");
            Record(() => obj.Remove(component), () => obj[component] = data);
            return;
        }
        if (objects.Count >= 8192) throw new InvalidDataException("A cena já possui 8.192 objetos.");
        var entity = catalog["entity"]!.DeepClone().AsObject();
        string id = Id();
        string title = component == "particles" ? "Emissor de partículas" : "Luz " + LightTypes[type].ToLowerInvariant();
        string name = title;
        var names = objects.Values.Select(o => o.S("name")).ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (int n = 2; names.Contains(name); ++n) name = title + " " + n;
        entity["name"] = name;
        entity["id"] = id;
        entity[component] = data;
        Vector3 at = Target?["mesh"] != null ? World(Target).Translation : Vector3.Zero;
        if (component == "light")
        {
            at = type switch
            {
                "sun" => new Vector3(4, 8, 4),
                "ambient" or "global2d" => Vector3.Zero,
                "spot2d" => at,
                "spot" => at + new Vector3(0, 3, 3),
                _ => at + new Vector3(1, 2, 2)
            };
            if (type == "spot") entity["rotation"] = new JsonArray(-45, 0, 0);
            if (type == "sun") entity["rotation"] = new JsonArray(-10, -159, 0);
        }
        else at.Y += .5f;
        if (!float.IsFinite(at.LengthSquared()) || Math.Max(Math.Abs(at.X), Math.Max(Math.Abs(at.Y), Math.Abs(at.Z))) > 1e6)
            throw new InvalidDataException("A posição do novo objeto excede os limites da cena.");
        entity["position"] = new JsonArray(at.X, at.Y, at.Z);
        Record(() =>
        {
            Scene.A("entities").Remove(entity);
            objects.Remove(id);
        }, () =>
        {
            Scene.A("entities").Add(entity);
            objects.Add(id, entity);
        }, next: id);
    }
    public void Remove(string component)
    {
        if (component is not ("light" or "particles") || Target is not { } obj || obj[component] is not JsonObject data) return;
        Record(() => obj[component] = data, () => obj.Remove(component));
    }
    public void EnvironmentPreset(int index)
    {
        var (sky, bg, ambient, power, fog) = index switch
        {
            0 => ("lagoon", "#9cc6ed", "#e3f1ff", 1.7, .003),
            1 => ("clear", "#b57777", "#ffd1ac", 1.05, .022),
            2 => ("clear", "#19283e", "#8db8ec", .5, .016),
            3 => ("clear", "#8295a7", "#d1e2ee", 1.3, .073),
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };
        Patch(Scene, new JsonObject
        {
            ["sky"] = sky,
            ["background"] = bg,
            ["ambient"] = ambient,
            ["power"] = power,
            ["fog"] = fog
        });
    }
    public void EmitterPreset(int index)
    {
        if (Target?["particles"] is not JsonObject emitter) return;
        var (color, end, count, size, life, spread, velocity, gravity) = index switch
        {
            0 => ("#fff3aa", "#f45b15", 128, .15, 1.55, 1.2, new JsonArray(0, 3.5, 0), -4.0),
            1 => ("#fa8e34", "#761c2b", 180, .22, 2.1, .9, new JsonArray(0, 1.0, 0), .15),
            2 => ("#ecf6ff", "#b0d6ff", 640, .11, 5.0, 7.0, new JsonArray(.2, -1, 0), -.12),
            3 => ("#6bbfff", "#bc85ff", 135, .13, 4.0, 2.9, new JsonArray(0, .2, 0), .03),
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };
        Patch(emitter, new JsonObject
        {
            ["color"] = color,
            ["end"] = end,
            ["count"] = count,
            ["size"] = size,
            ["lifetime"] = life,
            ["spread"] = spread,
            ["velocity"] = velocity,
            ["gravity"] = gravity
        });
    }
}
