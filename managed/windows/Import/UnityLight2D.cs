// SPDX-License-Identifier: MIT
using System.Buffers.Binary;
using System.Globalization;
namespace Somnium.Windows;

internal sealed partial class Studio
{
    internal sealed partial class UnityConversion
    {
        // URP 17.7. Os GUIDs de importação vêm dos arquivos .meta de
        // Runtime/2D/Lights/Light2D, Runtime/Materials e Shaders/2D.
        const string Light2DScript = "073797afb82c5a1438f328866b10b3f0";
        const string LitMaterial = "a97c105638bdf8b4a8650670310a4cd3", UnlitMaterial = "9dfc825aed78fcd4ba02077103263b40";
        const string LitShader = "e260cfa7296ee7642b167f1eb5be5023", UnlitShader = "13c02b14c4d048fa9653293d54f6e0e1";
        const int MaxSpriteLayers = 256;
        static bool Has3DLight(JsonObject obj) => obj["light"] is JsonObject lamp &&
            lamp.S("type") is not ("global2d" or "spot2d") && lamp.B("enabled", true);

        static bool IsLight2D(UnityBlock field) =>
            field.Kind == "MonoBehaviour" && field.GuidOf("m_Script") == Light2DScript;

        static bool LightOverride(string key) => key is "m_LightType" or "m_BlendStyleIndex" or "m_Intensity"
            or "m_Color.r" or "m_Color.g" or "m_Color.b" or "m_PointLightInnerRadius" or "m_PointLightOuterRadius"
            or "m_PointLightInnerAngle" or "m_PointLightOuterAngle" or "m_FalloffIntensity";

        // O YAML pode expor o mesmo padrão de 32 bits como inteiro sem sinal.
        // Não usar float, pois IDs grandes precisam de todos os bits.
        static bool LayerId(string text, out int id)
        {
            bool valid = long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out long value)
                && value is >= int.MinValue and <= uint.MaxValue;
            id = valid ? unchecked((int)value) : 0;
            return valid;
        }

        static bool ReadLayerMask(string raw, out JsonArray result)
        {
            result = [];
            if (raw is "" or "[]") return true;
            var unique = new HashSet<int>();
            if (raw.StartsWith('[') && raw.EndsWith(']'))
            {
                foreach (var text in raw[1..^1].Split(','))
                {
                    if (!LayerId(text, out int id)) return false;
                    if (unique.Add(id)) result.Add(id);
                    if (result.Count > MaxSpriteLayers) return false;
                }
                return true;
            }
            // Aceite hexadecimal puro ou o sufixo "i" dos vetores de inteiros
            // serializados com o byte menos significativo primeiro.
            if (raw.EndsWith('i')) raw = raw[..^1];
            if (raw.Length % 8 != 0 || raw.Length > MaxSpriteLayers * 8 || !raw.All(Uri.IsHexDigit)) return false;
            byte[] bytes = Convert.FromHexString(raw);
            for (int n = 0; n < bytes.Length; n += 4)
            {
                int id = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(n, 4));
                if (unique.Add(id)) result.Add(id);
            }
            return true;
        }

        bool ReadLight2D(JsonObject obj, UnityBlock field, bool has3DLight)
        {
            if (!IsLight2D(field)) return false;
            bool enabled = field.Num("m_Enabled", 1) != 0;
            if (enabled) lights2d.Add(obj.S("id"));
            // Em Light2D.LightType, Point (3) representa tanto o disco quanto
            // o cone Spot. O tipo 2 é uma forma de sprite, não um ponto.
            float type = field.Num("m_LightType", -1);
            if (type is not (3 or 4))
            {
                string shape = type switch { 0 => "Parametric", 1 => "Freeform", 2 => "Sprite", 5 => "Provider", _ => "desconhecida" };
                Note($"Light2D {shape} sem conversão automática. Somente Global e Spot (Point) são compatíveis.");
                return true;
            }
            bool local = type == 3;
            string label = local ? "Light2D local" : "Light2D global";
            if (field.Fields.TryGetValue("m_BlendStyleIndex", out var style) && style != "0")
            {
                Note($"{label} ignorada. Apenas o Blend Style 0 multiplicativo é compatível.");
                return true;
            }
            if (has3DLight || obj["light"] != null)
            {
                Note($"{label} ignorada. O mesmo objeto já possui outra luz.");
                return true;
            }
            var lamp = Component("light");
            lamp["type"] = local ? "spot2d" : "global2d";
            lamp["color"] = field.ColorOf("m_Color");
            lamp["power"] = LightValue(field, "m_Intensity", 1, 65504);
            if (local) ReadPointLight(field, lamp);
            else lamp["range"] = 0;
            lamp["shadows"] = false;
            if (!enabled) lamp["enabled"] = false;
            if (new[] { "r", "g", "b" }.Any(c => field.Read("m_Color", c, 1) is < 0 or > 1))
                Note("Light2D com cor fora da faixa. Os canais foram limitados a 0–1.");
            if (field.Fields.TryGetValue("m_ApplyToSortingLayers", out var raw))
            {
                if (ReadLayerMask(raw, out var ids)) lamp["spriteLayers"] = ids;
                else
                {
                    lamp["spriteLayers"] = new JsonArray();
                    Note("Light2D com lista de camadas inválida ou acima do limite de 256. Nenhuma camada foi iluminada.");
                }
            }
            obj["light"] = lamp;
            Note($"{label} convertida por aproximação. O estilo 0 é tratado como multiplicação sem máscara em sprites iluminados.");
            return true;
        }

        float LightValue(UnityBlock field, string key, float fallback, float max)
        {
            if (!field.Fields.TryGetValue(key, out string? text)) return Math.Min(fallback, max);
            float value = UnityBlock.Scalar(text, float.NaN);
            if (!float.IsFinite(value))
            {
                Note($"Light2D com {key} inválido. Aplicado o valor padrão.");
                return Math.Min(fallback, max);
            }
            if (value < 0 || value > max) Note($"Light2D com {key} fora dos limites. Valor ajustado.");
            return Math.Clamp(value, 0, max);
        }

        void ReadPointLight(UnityBlock field, JsonObject lamp)
        {
            float radius = LightValue(field, "m_PointLightOuterRadius", 5, 1e6f);
            float angle = LightValue(field, "m_PointLightOuterAngle", 360, 360);
            lamp["range"] = radius;
            lamp["innerRadius"] = LightValue(field, "m_PointLightInnerRadius", 0, radius);
            lamp["outerAngle2D"] = angle;
            lamp["innerAngle2D"] = LightValue(field, "m_PointLightInnerAngle", 360, angle);
            lamp["falloff2D"] = LightValue(field, "m_FalloffIntensity", .5f, 1);
            if (field.Num("m_OverlapOperation") != 0 || field.Num("m_AlphaBlendOnOverlap") != 0 || field.Num("m_LightOrder") != 0)
                Note("Light2D local com ordem ou mistura própria. A Somnium soma as luzes na ordem da cena.");
            if (field.Ref("m_LightCookieSprite") != 0 || field.Ref("m_DeprecatedPointLightCookieSprite") != 0 || field.Ref("m_Material") != 0)
                Note("Light2D local com textura de projeção ou material próprio. A prévia usa iluminação radial simples.");
            if (field.Num("m_ShadowsEnabled", field.Num("m_ShadowIntensityEnabled")) != 0 ||
                field.Num("m_LightVolumeEnabled", field.Num("m_LightVolumeIntensityEnabled")) != 0 ||
                field.Num("m_ShadowVolumeIntensityEnabled") != 0 || field.Num("m_UseNormalMap") != 0 ||
                field.Num("m_NormalMapQuality", field.Num("m_PointLightQuality", 2)) != 2)
                Note("Light2D local importada sem sombras, volume ou mapas de normais.");
        }

        void CheckLightLayers(IEnumerable<JsonObject> lights)
        {
            var covered = new HashSet<int>();
            bool all = false;
            int unrestricted = 0, most = 0;
            var localCounts = new Dictionary<int, int>();
            foreach (var obj in lights)
            {
                var lamp = obj["light"]!;
                var layers = lamp["spriteLayers"] as JsonArray;
                if (layers?.Count == 0) continue;
                if (lamp.S("type") == "spot2d")
                {
                    if (lamp.N("range") <= 0 || lamp.N("power") <= 0 || lamp.N("outerAngle2D", 360) <= 0 ||
                        lamp.S("color") == "#000000") continue;
                    if (layers == null) unrestricted++;
                    else foreach (var layer in layers)
                    {
                        int id = layer!.GetValue<int>();
                        int count = localCounts[id] = localCounts.GetValueOrDefault(id) + 1;
                        most = Math.Max(most, count);
                    }
                    continue;
                }
                bool overlap = all || (layers == null && covered.Count != 0);
                if (layers == null) all = true;
                else foreach (var id in layers) overlap |= !covered.Add(id!.GetValue<int>());
                if (overlap) Note("Há mais de uma Light2D global ativa na mesma camada de ordenação. A Somnium soma essas luzes. Revise a intensidade.");
            }
            if (most + unrestricted > 8)
                Note("Mais de 8 luzes locais 2D podem atingir a mesma camada. A renderização considera as 8 primeiras luzes relevantes na ordem da cena.");
        }

        void ReadSpriteLighting(UnityBlock sprite, JsonObject mesh)
        {
            if (sprite.Fields.TryGetValue("m_SortingLayerID", out var raw))
            {
                if (!LayerId(raw, out int id))
                {
                    Note("Sprite com camada de ordenação inválida. A iluminação 2D deste sprite foi desativada.");
                    return;
                }
                if (id != 0) mesh["spriteLayer"] = id;
            }
            if (sprite.Fields.ContainsKey("extraMaterials")) Note("A iluminação 2D do sprite usa apenas o primeiro material.");
            string guid = sprite.GuidOf("m_Materials");
            if (guid == "") return;
            long fileId = sprite.Ref("m_Materials");
            if (guid == UnlitMaterial && fileId == 2100000) return;
            if (guid == LitMaterial && fileId == 2100000) { mesh["spriteLit"] = true; return; }
            if (sources.TryGetValue(guid, out var material) && material.Extension == ".mat" &&
                material.Blocks.FirstOrDefault(b => b.Kind == "Material" && b.FileId == fileId) is { } block &&
                block.Ref("m_Shader") == 4800000)
            {
                if (block.GuidOf("m_Shader") == LitShader) { mesh["spriteLit"] = true; return; }
                if (block.GuidOf("m_Shader") == UnlitShader) return;
            }
            Note("Material do sprite sem iluminação 2D reconhecida. Inclua o .mat ou use Sprite-Lit-Default para receber luz 2D.");
        }
    }
}
