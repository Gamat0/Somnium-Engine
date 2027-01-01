// SPDX-License-Identifier: MIT
using System.Text.Json;
using Somnium;

namespace Somnium.ApiTests;

internal static partial class Program
{
    private static void VolumeProfiles()
    {
        static JsonElement Fields(VolumeProfile profile)
        {
            using var data = JsonDocument.Parse(profile.Encode());
            return data.RootElement.GetProperty("fields").Clone();
        }

        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        var lens = profile.Add<LensDistortion>();
        var edge = profile.Add<Vignette>();
        var bloom = profile.Add<Bloom>();
        var grain = profile.Add<FilmGrain>();
        Equal(lens.center.value, new Vector2(.5f, .5f));
        Equal(lens.xMultiplier.value, 1f);
        Equal(lens.yMultiplier.value, 1f);
        Equal(lens.scale.value, 1f);
        Equal(grain.response.value, .8f);
        Equal(bloom.tint.value, Color.white);
        lens.intensity.value = -.6f;
        lens.xMultiplier.value = -1;
        lens.yMultiplier.value = 0;
        Equal(lens.IsActive(), false);
        lens.yMultiplier.value = 1;
        Equal(lens.IsActive(), true);
        Equal(Fields(profile).EnumerateObject().Count(), 0);

        lens.center.Override(new Vector2(.25f, .875f));
        edge.center.Override(new Vector2(.75f, .375f));
        lens.scale.Override(1.25f);
        lens.xMultiplier.Override(.4f);
        lens.yMultiplier.Override(.7f);
        bloom.tint.Override(new Color(.25f, .5f, 1));
        grain.response.Override(.375f);
        var fields = Fields(profile);
        Equal(fields.GetProperty("lensY").GetSingle(), .125f);
        Equal(fields.GetProperty("vignetteY").GetSingle(), .625f);
        Equal(fields.GetProperty("bloomTint").GetString(), "#4080ff");
        Equal(fields.GetProperty("lensAxisX").GetSingle(), .4f);
        Equal(fields.GetProperty("lensAxisY").GetSingle(), .7f);
        Equal(fields.GetProperty("lensScale").GetSingle(), 1.25f);
        Equal(fields.GetProperty("grainResponse").GetSingle(), .375f);

        // O host guarda os campos no nível do volume e lista os canais ativos em overrides.
        var row = fields.EnumerateObject().ToDictionary(p => p.Name, p => (object)p.Value);
        row["overrides"] = row.Keys.ToArray();
        var copy = VolumeProfile.Read(JsonSerializer.Serialize(row)).Duplicate();
        Equal(JsonElement.DeepEquals(Fields(copy), fields), true);
        Equal(copy.TryGet(out LensDistortion? other), true);
        Equal(other!.center.value, lens.center.value);
        other.center.overrideState = false;
        Equal(Fields(copy).TryGetProperty("lensX", out _), false);
        Equal(Fields(copy).TryGetProperty("lensY", out _), false);
        Equal(Fields(copy).GetProperty("vignetteY").GetSingle(), .625f);
        foreach (var item in copy.components) item.SetAllOverridesTo(false);
        Equal(Fields(copy).EnumerateObject().Count(), 0);
        Equal(lens.center.overrideState, true);

        // Override grava o valor original na Unity. O setter e o renderizador aplicam os limites.
        lens.xMultiplier.Override(-.25f);
        lens.yMultiplier.Override(1.25f);
        lens.scale.Override(6);
        grain.response.Override(-1);
        Equal(lens.xMultiplier.value, -.25f);
        Equal(lens.yMultiplier.value, 1.25f);
        Equal(lens.scale.value, 6f);
        Equal(grain.response.value, -1f);
        var limited = Fields(profile);
        Equal(limited.GetProperty("lensAxisX").GetSingle(), 0f);
        Equal(limited.GetProperty("lensAxisY").GetSingle(), 1f);
        Equal(limited.GetProperty("lensScale").GetSingle(), 5f);
        Equal(limited.GetProperty("grainResponse").GetSingle(), 0f);
        lens.scale.value = 0;
        grain.response.value = 2;
        Equal(lens.scale.value, .01f);
        Equal(grain.response.value, 1f);
        try { lens.scale.Override(float.NaN); throw new Exception("Escala não finita aceita."); }
        catch (ArgumentOutOfRangeException) { Equal(lens.scale.value, .01f); }

        var legacy = VolumeProfile.Read("""{"distortion":0.1,"grain":0.5,"bloom":1}""");
        Equal(legacy.Has<LiftGammaGain>(), false);
        var old = Fields(legacy);
        foreach (var key in new[] { "lensX", "lensY", "lensAxisX", "lensAxisY", "lensScale", "bloomTint", "grainResponse" })
            Equal(old.TryGetProperty(key, out _), false);
        Equal(old.GetProperty("grain").GetSingle(), .5f);
        var partial = VolumeProfile.Read("""{"lensY":0.75,"overrides":["lensY"]}""");
        Equal(partial.TryGet(out LensDistortion? vertical), true);
        Equal(vertical!.center.value, new Vector2(.5f, .25f));
        Equal(vertical.center.overrideState, true);

        var grading = ScriptableObject.CreateInstance<VolumeProfile>();
        var wheels = grading.Add<LiftGammaGain>();
        var neutral = new Vector4(1, 1, 1, 0);
        Equal(wheels.parameters.Count, 3);
        Equal(wheels.lift.value, neutral);
        Equal(wheels.gamma.value, neutral);
        Equal(wheels.gain.value, neutral);
        Equal(wheels.AnyPropertiesIsOverridden(), false);
        Equal(wheels.IsActive(), false);
        wheels.lift.Override(new Vector4(.875f, .625f, 1, -.125f));
        Equal(wheels.lift.overrideState, true);
        Equal(wheels.IsActive(), true);
        Equal(Fields(grading).EnumerateObject().Count(), 4);
        Equal(Fields(grading).GetProperty("liftW").GetSingle(), -.125f);
        wheels.gamma.Override(new Vector4(1, .5f, .25f, .375f));
        wheels.gain.Override(new Vector4(.75f, .875f, 1, .125f));
        var local = grading.Duplicate();
        Equal(local.TryGet(out LiftGammaGain? own), true);
        Equal(own!.gamma.value.z, .25f);
        Equal(own.gain.value.x, .75f);
        own.lift.value = neutral;
        Equal(wheels.lift.value.x, .875f);
        Equal(own.lift.value.x, 1f);
        own.SetAllOverridesTo(false);
        Equal(own.AnyPropertiesIsOverridden(), false);
        Equal(Fields(local).EnumerateObject().Count(), 0);
        local.Remove<LiftGammaGain>();
        Equal(local.Has<LiftGammaGain>(), false);

        var rgbw = Fields(grading);
        Equal(rgbw.EnumerateObject().Count(), 12);
        var settings = rgbw.EnumerateObject().ToDictionary(p => p.Name, p => (object)p.Value);
        settings["overrides"] = new[] { "liftW", "gammaG", "gainB" };
        var loaded = VolumeProfile.Read(JsonSerializer.Serialize(settings));
        Equal(JsonElement.DeepEquals(Fields(loaded), rgbw), true);
        var mask = VolumeProfile.Read("""{"liftG":0.5,"gammaW":0.75,"overrides":["liftG"]}""");
        Equal(mask.TryGet(out LiftGammaGain? selected), true);
        Equal(selected!.lift.value, new Vector4(1, .5f, 1, 0));
        Equal(selected.gamma.value.w, .75f);
        Equal(selected.gamma.overrideState, false);
        Equal(Fields(mask).EnumerateObject().Count(), 4);
        var unmarked = VolumeProfile.Read("""{"gainB":0.25,"overrides":[]}""");
        Equal(unmarked.Has<LiftGammaGain>(), false);

        wheels.lift.Override(new Vector4(-1, 3, .125f, -2));
        wheels.gamma.value = new Vector4(4, -1, 3, 2);
        var bounded = Fields(grading);
        Equal(bounded.GetProperty("liftR").GetSingle(), 0f);
        Equal(bounded.GetProperty("liftG").GetSingle(), 2f);
        Equal(bounded.GetProperty("liftB").GetSingle(), .125f);
        Equal(bounded.GetProperty("liftW").GetSingle(), -1f);
        Equal(bounded.GetProperty("gammaW").GetSingle(), 1f);
        Equal(wheels.lift.value, new Vector4(-1, 3, .125f, -2));
        Equal(wheels.gamma.value, new Vector4(4, -1, 3, 2));
        try { wheels.gamma.Override(new Vector4(0, 0, 0, float.NaN)); throw new Exception("Gama inválida aceita."); }
        catch (ArgumentOutOfRangeException) { Equal(wheels.gamma.value.w, 2f); }
        wheels.active = false;
        Equal(Fields(grading).EnumerateObject().Count(), 0);
    }
}
