// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;

namespace Somnium.Windows;

// A cena vem tanto do documento JSON como do editor, que atribui valores CLR
// aos nós. A leitura não altera os objetos de autoria nem a simulação.
internal static class SceneData
{
    public static float Number(JsonNode? n, float fallback = 0)
    {
        if (n is not JsonValue v) return fallback;
        if (v.TryGetValue<float>(out var f)) return float.IsFinite(f) ? f : fallback;
        if (v.TryGetValue<double>(out var d)) return float.IsFinite((float)d) ? (float)d : fallback;
        if (v.TryGetValue<int>(out var i)) return i;
        if (v.TryGetValue<decimal>(out var m)) return (float)m;
        if (v.TryGetValue<long>(out var l)) return l;
        return fallback;
    }

    public static string Text(JsonNode? n, string fallback = "") =>
        n is JsonValue v && v.TryGetValue<string>(out var s) ? s : fallback;

    public static bool Flag(JsonNode? n, bool fallback = false) =>
        n is JsonValue v && v.TryGetValue<bool>(out var b) ? b : fallback;

    public static Vector3 Vec(JsonNode? n, Vector3 fallback = default) =>
        n is JsonArray { Count: >= 3 } a
            ? new(Number(a[0], fallback.X), Number(a[1], fallback.Y), Number(a[2], fallback.Z))
            : fallback;

    public static Vector4 Vec4(JsonNode? n, Vector4 fallback) =>
        n is JsonArray { Count: >= 4 } a ? new(Vec(a), Number(a[3], fallback.W)) : fallback;

    static readonly float[] Linear = Enumerable.Range(0, 256).Select(i =>
    {
        float c = i / 255f;
        return c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);
    }).ToArray();

    public static Vector3 Rgb(JsonNode? n, Vector3 fallback = default)
    {
        var s = Text(n);
        if (s.Length != 7 || s[0] != '#' ||
            !int.TryParse(s.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int c))
            return fallback;
        return new(Linear[c >> 16], Linear[(c >> 8) & 255], Linear[c & 255]);
    }

    internal static Quaternion Rotation(JsonObject e)
    {
        var r = Vec(e["rotation"]) * (MathF.PI / 180);
        // A ordem YXZ de Three.js corresponde a yaw, pitch e roll no System.Numerics.
        return Quaternion.CreateFromYawPitchRoll(r.Y, r.X, r.Z);
    }

    public static Matrix4x4 Transform(JsonObject e)
    {
        var scale = Vec(e["scale"], Vector3.One);
        return Matrix4x4.CreateScale(scale) * Matrix4x4.CreateFromQuaternion(Rotation(e)) *
               Matrix4x4.CreateTranslation(Vec(e["position"]));
    }

    // O deslocamento herda a escala dos pais. A orientação da lente herda
    // apenas rotações: a matriz afim pode conter cisalhamento ou reflexão.
    internal static (Vector3 Eye, Quaternion Turn) CameraPose(JsonObject scene, JsonObject camera, bool requireParent = false,
        IReadOnlyDictionary<JsonObject, JsonObject>? drafts = null)
    {
        Vector3 eye = Vec(camera["position"]);
        var turn = Rotation(camera);
        for (int i = 0; i < 64 && Text(camera["parent"]) is { Length: > 0 } id; ++i)
        {
            if ((scene["entities"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(e => Text(e["id"]) == id) is not { } parent)
            {
                if (requireParent) throw new InvalidDataException("A câmera perdeu o objeto pai.");
                break;
            }
            parent = drafts?.GetValueOrDefault(parent) ?? parent;
            eye = Vector3.Transform(eye, Transform(parent));
            turn = Rotation(parent) * turn;
            camera = parent;
        }
        return (eye, Quaternion.Normalize(turn));
    }

    // A miniatura e as tomadas armazenam ângulos YXZ. Mantenha precisão na
    // volta a Euler perto de ±90°, inclusive quando há yaw e roll simultâneos.
    internal static Vector3 CameraAngles(Quaternion q)
    {
        double x = q.X, y = q.Y, z = q.Z, w = q.W;
        double sx = 2 * (w * x - y * z);
        double sy = 2 * (x * z + w * y), cy = w * w - x * x - y * y + z * z;
        double sz = 2 * (x * y + w * z), cz = w * w - x * x + y * y - z * z;
        double cx = Math.Sqrt(sy * sy + cy * cy);
        double yaw = cx > 1e-7 ? Math.Atan2(sy, cy) : 2 * Math.Atan2(y, w);
        double roll = cx > 1e-7 ? Math.Atan2(sz, cz) : 0;
        return new Vector3((float)Math.Atan2(sx, cx), (float)yaw, (float)roll) * (180 / MathF.PI);
    }

    public static byte[] Decode(string data)
    {
        int comma = data.IndexOf(',');
        if (comma < 0 || !data.StartsWith("data:", StringComparison.OrdinalIgnoreCase) ||
            !data.AsSpan(0, comma).EndsWith(";base64", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("O recurso precisa estar incorporado ao projeto em base64.");
        return Convert.FromBase64String(data[(comma + 1)..]);
    }

    public static Vector4 TextureRegion(JsonObject mesh, double time)
    {
        float tile = Number(mesh["tile"], 1);
        int frames = Math.Clamp((int)Number(mesh["frames"], 1), 1, 512);
        double tick = Math.Floor(Math.Max(0, time) * Number(mesh["fps"]) + 1e-9);
        if (Text(mesh["shape"]) != "sprite" || mesh["sheet"] is not JsonObject sheet)
        {
            var offset = mesh["offsetUV"] as JsonArray;
            return new(tile / frames, Number(mesh["tileY"], tile),
                (float)(tick % frames / frames) + Number(offset?[0]), Number(offset?[1]));
        }
        int columns = Math.Clamp((int)Number(sheet["columns"]), 1, 512);
        int rows = Math.Clamp((int)Number(sheet["rows"]), 1, 512);
        int index = (int)Number(sheet["start"]);
        int distance = (int)Number(sheet["end"]) - index;
        if (sheet["fixed"] != null) index = (int)Number(sheet["fixed"]);
        else if (distance > 0)
        {
            bool ping = Flag(sheet["pingpong"]);
            int length = ping ? 2 * distance : distance + 1;
            int step = Flag(sheet["loop"]) ? (int)(tick % length) : (int)Math.Min(tick, ping ? length : distance);
            index += step > distance ? length - step : step;
        }
        return new(1f / columns, 1f / rows, (index % columns) / (float)columns, (index / columns) / (float)rows);
    }
}
