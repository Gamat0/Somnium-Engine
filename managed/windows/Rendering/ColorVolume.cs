// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using static Somnium.Windows.SceneData;
namespace Somnium.Windows;

[StructLayout(LayoutKind.Sequential)]
internal readonly record struct ColorVolume(Vector4 Grade, Vector4 Lens, Vector4 Film, Vector4 Glare,
    Vector4 EdgeColor, Vector4 Balance, Vector4 MixRed, Vector4 MixGreen, Vector4 MixBlue,
    Vector4 SplitShadows, Vector4 SplitHighlights, Vector4 Radial, Vector4 BloomTint, Vector4 GrainSettings,
    Vector4 LiftGrade, Vector4 GammaGrade, Vector4 GainGrade)
{
    internal static JsonObject Neutral(string name) => new()
    {
        ["name"] = name, ["enabled"] = true, ["weight"] = 1, ["local"] = false,
        ["center"] = new JsonArray(0, 0, 0), ["radius"] = 5, ["falloff"] = 4,
        ["exposure"] = 0, ["contrast"] = 0, ["saturation"] = 0, ["temperature"] = 0,
        ["filmic"] = 0, ["tint"] = "#ffffff", ["vignette"] = 0, ["distortion"] = 0,
        ["fringe"] = 0, ["grain"] = 0, ["bloom"] = 0, ["threshold"] = 1.05, ["spread"] = 1.15
    };

    internal readonly record struct Owner(Matrix4x4 World, bool Active, int Layer);
    internal readonly record struct Layer(JsonObject Profile, string Prefix, Vector3 Offset, float Priority);

    // A prévia usa as referências do documento. O prefixo resolve o dono na
    // cena correta sem gravar IDs de instância ou deslocamentos no projeto.
    internal static void Collect(List<Layer> layers, JsonObject scene, string prefix, Vector3 offset)
    {
        if (scene["volumes"] is not JsonArray profiles || layers.Count + profiles.Count > 16) return;
        foreach (var p in profiles.OfType<JsonObject>())
        {
            float priority = Number(p["priority"]);
            int i = layers.Count;
            while (i > 0 && layers[i - 1].Priority > priority) --i;
            layers.Insert(i, new(p, prefix, offset, priority));
        }
    }

    // Os centros e tamanhos são gravados em coordenadas de autoria. A transformação
    // relativa é compartilhada por todas as formas, inclusive no rascunho do editor.
    internal readonly record struct Space(Vector3 Origin, Vector3 Translation, Vector3 Ratio,
        Quaternion Inverse, Quaternion Pose, Quaternion Turn, float RadiusScale)
    {
        public Vector3 Center(JsonObject shape) => Translation +
            Vector3.Transform(Vector3.Transform(Vec(shape["center"]) - Origin, Inverse) * Ratio, Pose);

        public Quaternion Rotation(JsonObject shape)
        {
            var angles = Vec(shape["boxRotation"]) * (MathF.PI / 180);
            return Turn * Quaternion.CreateFromYawPitchRoll(angles.Y, angles.X, angles.Z);
        }

        public float Distance(JsonObject shape, Vector3 eye)
        {
            var delta = eye - Center(shape);
            if (shape["boxSize"] == null) return delta.Length() - Number(shape["radius"]) * RadiusScale;
            var local = Vector3.Abs(Vector3.Transform(delta, Quaternion.Conjugate(Rotation(shape))));
            return Vector3.Max(Vector3.Zero, local - Vec(shape["boxSize"]) * Ratio * .5f).Length();
        }
    }

    internal static bool TrySpace(JsonObject p, Owner? owner, out Space space)
    {
        if (owner is not { } node)
        {
            space = new(default, default, Vector3.One, Quaternion.Identity, Quaternion.Identity, Quaternion.Identity, 1);
            return true;
        }
        space = default;
        if (!Matrix4x4.Decompose(node.World, out var size, out var pose, out var translation)) return false;
        var authored = Vector3.Max(Vector3.Abs(Vec(p["ownerScale"], Vector3.One)), new(.000001f));
        size = Vector3.Abs(size);
        var initial = Vec(p["ownerRotation"]) * (MathF.PI / 180);
        var inverse = Quaternion.Conjugate(Quaternion.CreateFromYawPitchRoll(initial.Y, initial.X, initial.Z));
        static float Largest(Vector3 v) => Math.Max(v.X, Math.Max(v.Y, v.Z));
        space = new(Vec(p["ownerOrigin"]), translation, size / authored, inverse, pose, pose * inverse,
            Largest(size) / Largest(authored));
        return true;
    }

    public static float Weight(JsonObject p, Vector3 eye, int mask = 65535, Func<string, Owner?>? find = null,
        string prefix = "", Vector3 offset = default)
    {
        if (mask == 0 || !Flag(p["enabled"], true)) return 0;
        int layer = (int)Number(p["layer"]);
        string id = Text(p["owner"]);
        Owner? owner = null;
        if (id.Length > 0 && find != null)
        {
            owner = find(prefix + id);
            if (owner is not { Active: true } present) return 0;
            layer = present.Layer;
        }
        if ((mask & (1 << Math.Clamp(layer, 0, 15))) == 0) return 0;
        float weight = Number(p["weight"], 1);
        if (!Flag(p["local"])) return weight;
        if (!TrySpace(p, owner, out var space)) return 0;
        if (id.Length == 0) eye -= offset;
        float distance = space.Distance(p, eye);
        if (distance > 0 && p["additionalShapes"] is JsonArray extras)
        {
            foreach (var item in extras)
            {
                if (item is not JsonObject shape) continue;
                distance = Math.Min(distance, space.Distance(shape, eye));
                if (distance <= 0) break;
            }
        }
        if (distance <= 0) return weight;
        float falloff = Number(p["falloff"]);
        if (falloff <= 0 || distance >= falloff) return 0;
        float t = distance / falloff;
        return weight * (1 - t * t * (Flag(p["quadraticFalloff"]) ? 1 : 3 - 2 * t));
    }
    // O controle de tonalidade é centrado em cinza médio e não representa uma fonte de luz.
    static Vector3 Tone(JsonNode? value)
    {
        string s = Text(value);
        if (s.Length != 7 || s[0] != '#' || !int.TryParse(s.AsSpan(1), System.Globalization.NumberStyles.HexNumber,
            System.Globalization.CultureInfo.InvariantCulture, out int rgb)) return Vector3.Zero;
        static float Shift(int c) => (c - 128) / (c > 128 ? 127f : 128f);
        return new(Shift(rgb >> 16), Shift((rgb >> 8) & 255), Shift(rgb & 255));
    }

    public static ColorVolume Blend(JsonObject scene, Vector3 eye, int mask = 65535, Func<string, Owner?>? find = null, bool fxaa = false)
    {
        var layers = new List<Layer>();
        Collect(layers, scene, "", Vector3.Zero);
        return BlendLayers(layers, eye, mask, find, fxaa);
    }

    internal static ColorVolume BlendLayers(List<Layer> layers, Vector3 eye, int mask, Func<string, Owner?>? find, bool fxaa)
    {
        if (!fxaa && layers.Count == 0) return default;
        var grade = Vector4.Zero; var lens = Vector4.Zero;
        var red = Vector4.UnitX; var green = Vector4.UnitY; var blue = Vector4.UnitZ;
        Vector4 shadows = default, highlights = default;
        var radial = new Vector4(.5f, .5f, 1, 1);
        var bloomTint = Vector4.One;
        var grainSettings = Vector4.Zero;
        var neutral = new Vector4(1, 1, 1, 0);
        Vector4 liftGrade = neutral, gammaGrade = neutral, gainGrade = neutral;
        var edge = new Vector4(0, 0, 0, .44f); var balance = Vector4.Zero;
        var film = new Vector4(1, 1, 1, 0); var glare = new Vector4(0, 1, 1, 0);
        foreach (var layer in layers)
        {
            var p = layer.Profile;
            float t = Weight(p, eye, mask, find, layer.Prefix, layer.Offset);
            if (t <= 0 || p["overrides"] is JsonArray { Count: 0 }) continue;
            bool Use(string key) => p["overrides"] is not JsonArray channels || channels.Any(c => Text(c) == key);
            float Read(string key, float current) => Use(key) ? Number(p[key]) : current;
            grade = Vector4.Lerp(grade, new(Read("exposure", grade.X), Read("contrast", grade.Y),
                Read("saturation", grade.Z), Read("temperature", grade.W)), t);
            lens = Vector4.Lerp(lens, new(Read("vignette", lens.X), Read("distortion", lens.Y),
                Read("fringe", lens.Z), Read("grain", lens.W)), t);
            var tint = Use("tint") ? Rgb(p["tint"], Vector3.One) : new Vector3(film.X, film.Y, film.Z);
            film = Vector4.Lerp(film, new(tint, Read("filmic", film.W)), t);
            glare = Vector4.Lerp(glare, new(Read("bloom", glare.X), Read("threshold", glare.Y), Read("spread", glare.Z), 1), t);
            var edgeColor = Use("vignetteColor") ? Rgb(p["vignetteColor"]) : new Vector3(edge.X, edge.Y, edge.Z);
            var softness = Use("vignetteSmoothness") ? Number(p["vignetteSmoothness"], .44f) : edge.W;
            edge = Vector4.Lerp(edge, new(edgeColor, Math.Max(.01f, softness)), t);
            float Center(string key, float current) => Use(key) ? Number(p[key], .5f) - .5f : current;
            balance = Vector4.Lerp(balance, new(Read("whiteTint", balance.X), Read("hue", balance.Y),
                Center("vignetteX", balance.Z), Center("vignetteY", balance.W)), t);
            float Coefficient(string key, float current, float identity = 0) => Use(key) ? Number(p[key], identity) : current;
            float Unit(string key, float current, float fallback) => Math.Clamp(Coefficient(key, current, fallback), 0, 1);
            radial = Vector4.Lerp(radial, new(Unit("lensX", radial.X, .5f), Unit("lensY", radial.Y, .5f),
                Unit("lensAxisX", radial.Z, 1), Unit("lensAxisY", radial.W, 1)), t);
            var glow = Use("bloomTint") ? Rgb(p["bloomTint"], Vector3.One) : new Vector3(bloomTint.X, bloomTint.Y, bloomTint.Z);
            bloomTint = Vector4.Lerp(bloomTint, new(glow, Math.Clamp(Coefficient("lensScale", bloomTint.W, 1), .01f, 5)), t);
            float Wheel(string key, float current, bool offset = false) =>
                p[key] != null && Use(key) ? Math.Clamp(Number(p[key], current), offset ? -1 : 0, offset ? 1 : 2) : current;
            liftGrade = Vector4.Lerp(liftGrade, new(Wheel("liftR", liftGrade.X), Wheel("liftG", liftGrade.Y),
                Wheel("liftB", liftGrade.Z), Wheel("liftW", liftGrade.W, true)), t);
            gammaGrade = Vector4.Lerp(gammaGrade, new(Wheel("gammaR", gammaGrade.X), Wheel("gammaG", gammaGrade.Y),
                Wheel("gammaB", gammaGrade.Z), Wheel("gammaW", gammaGrade.W, true)), t);
            gainGrade = Vector4.Lerp(gainGrade, new(Wheel("gainR", gainGrade.X), Wheel("gainG", gainGrade.Y),
                Wheel("gainB", gainGrade.Z), Wheel("gainW", gainGrade.W, true)), t);
            grainSettings.X += t * (Unit("grainResponse", grainSettings.X, 0) - grainSettings.X);
            red = Vector4.Lerp(red, new(Coefficient("mixRR", red.X, 1), Coefficient("mixRG", red.Y), Coefficient("mixRB", red.Z), 0), t);
            green = Vector4.Lerp(green, new(Coefficient("mixGR", green.X), Coefficient("mixGG", green.Y, 1), Coefficient("mixGB", green.Z), 0), t);
            blue = Vector4.Lerp(blue, new(Coefficient("mixBR", blue.X), Coefficient("mixBG", blue.Y), Coefficient("mixBB", blue.Z, 1), 0), t);
            Vector3 Tint(string key, Vector4 v) => Use(key) ? Tone(p[key]) : new(v.X, v.Y, v.Z);
            shadows = Vector4.Lerp(shadows, new(Tint("splitShadows", shadows), Read("splitBalance", shadows.W)), t);
            highlights = Vector4.Lerp(highlights, new(Tint("splitHighlights", highlights), 0), t);
            glare.W = 1;
        }
        // glare.w 0 ignora os efeitos, 1 compõe os volumes e 2 inclui FXAA.
        if (fxaa) glare.W = 2;
        if (glare.W == 0) return default;
        if (red != Vector4.UnitX || green != Vector4.UnitY || blue != Vector4.UnitZ) red.W = 1;
        if (shadows.X != 0 || shadows.Y != 0 || shadows.Z != 0 || highlights != Vector4.Zero) highlights.W = 1;
        if (liftGrade != neutral || gammaGrade != neutral || gainGrade != neutral) grainSettings.Y = 1;
        return new(grade, lens, film, glare, edge, balance, red, green, blue, shadows, highlights, radial, bloomTint,
            grainSettings, liftGrade, gammaGrade, gainGrade);
    }
}
public sealed partial class SceneRenderer
{
    internal ColorVolume ColorEffects { get; private set; }
    ColorVolume.Owner? VolumeOwner(string id) => byId.TryGetValue(id, out var node)
        ? new(node.World, node.Active, (int)Number(node.Entity["renderLayer"])) : null;
    internal float VolumeInfluence(JsonObject p) => ColorVolume.Weight(p, volumeOrigin, volumeMask, VolumeOwner);
    public int PostProcessPasses => ColorEffects.Glare.X > 0 ? 4 : 1;
}
