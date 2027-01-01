// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    internal sealed partial class UnityConversion
    {
        internal Dictionary<string, string> MaterialOrigins { get; } = [];
        static string? Shader(UnityBlock m) => m.GuidOf("m_Shader") switch
        {
            "0000000000000000f000000000000000" when m.Ref("m_Shader") == 46 => "Built-in / Standard",
            "933532a4fcc9baf4fa0491de14d08ed7" => "URP / Lit",
            "8d2bb70cbf9db8d4da26e15b26e74248" => "URP / Simple Lit",
            "650dd9526735d5b46b79224bc6e94025" => "URP / Unlit",
            "6e4ae4064600d784cac1e41a9e6f2e59" => "HDRP / Lit",
            "c4edd00ff2db5b24391a4fcb1762e459" => "HDRP / Unlit",
            _ => null
        };

        void ConvertSurface(JsonObject surface, UnityBlock m, string? graphModel = null, bool sampleAlpha = true)
        {
            string name = surface.S("name");
            void Warn(string message) => Note(name + " · " + message);
            var shader = graphModel ?? Shader(m);
            bool hd = shader?.StartsWith("HDRP") ?? (m.Fields.ContainsKey("_BaseColorMap") || m.Fields.ContainsKey("_UnlitColorMap") || m.Fields.ContainsKey("_MaskMap"));
            bool standard = shader == "Built-in / Standard" || (shader == null && !hd && m["_BaseColor"] == "" && m["_Mode"] != "");
            bool simple = shader == "URP / Simple Lit";
            bool unlit = shader is "URP / Unlit" or "HDRP / Unlit" or "Shader Graph / Unlit" || (shader == null && m["_UnlitColor"] != "");
            string origin = shader ?? "Shader desconhecido";
            MaterialOrigins[surface.S("id")] = origin;
            if (shader == null) Warn("Shader ausente ou desconhecido. Apenas propriedades compatíveis foram aproximadas.");
            if (m.Ref("m_Parent") != 0) Warn("Variante sem herança de propriedades do material pai.");
            if (simple) Warn("Simple Lit convertido para PBR dielétrico. O brilho especular pode mudar.");
            if (hd && (m.Num("_MaterialID", 1) != 1 || m.Num("_CoatMask") > 0 || m.Num("_RefractionModel") != 0))
                Warn("Recursos especiais do HDRP, como revestimento ou refração, não foram traduzidos.");
            if (hd && (m.Num("_UVBase") != 0 || m.Num("_UVEmissive") != 0 && m.GuidOf("_EmissiveColorMap.m_Texture") != ""))
                Warn("Mapeamento especial substituído por UV0 do mapa base.");
            if (m.Num("m_CustomRenderQueue", -1) >= 0) Warn("A ordem usa o tipo de superfície e a profundidade da Somnium.");

            var used = new HashSet<string>(StringComparer.Ordinal);
            string Texture(string key)
            {
                used.Add(key);
                string guid = m.GuidOf(key + ".m_Texture");
                if (guid == "") return "";
                string id = MediaId(guid, "image");
                if (id == "") Warn("Textura ausente em " + key + ". Inclua a imagem e o .meta.");
                return id;
            }
            float Unit(string property, float fallback = 0) => Math.Clamp(m.Num(property, fallback), 0, 1);
            Range01 Range(string key) => new(Unit(key + "RemapMin"), Unit(key + "RemapMax", 1));
            bool Keyword(string key) => m.Keywords.Contains(key);
            string tint = hd && unlit ? "_UnlitColor" : standard || m["_BaseColor"] == "" ? "_Color" : "_BaseColor";
            string main = hd ? unlit ? "_UnlitColorMap" : "_BaseColorMap" : standard ? "_MainTex" : "_BaseMap";
            if (shader == null && m.GuidOf(main + ".m_Texture") == "" && m.GuidOf("_MainTex.m_Texture") != "") main = "_MainTex";
            string image = Texture(main);
            surface["color"] = m.ColorOf(tint);
            surface["unlit"] = unlit;
            surface["receive"] = m.Num("_ReceiveShadows", 1) != 0 && !Keyword("_RECEIVE_SHADOWS_OFF");
            float alpha = Math.Clamp(m.Read(tint, "a", 1), 0, 1);
            float mode = m.Num("_Mode");
            bool transparent = standard ? mode is 2 or 3 : m.Num(hd ? "_SurfaceType" : "_Surface") != 0;
            transparent |= Keyword("_SURFACE_TYPE_TRANSPARENT") || Keyword("_ALPHABLEND_ON") || Keyword("_ALPHAPREMULTIPLY_ON");
            bool cut = (standard ? mode == 1 : m.Num(hd ? "_AlphaCutoffEnable" : "_AlphaClip") != 0) || Keyword("_ALPHATEST_ON");
            bool automatic = shader == null && !standard && !hd && m["_Surface"] == "" && !cut && !transparent;
            float blend = m.Num(hd ? "_BlendMode" : "_Blend");
            bool additive = transparent && !standard && blend == (hd ? 1 : 2);
            if (transparent && !additive && ((standard ? mode == 3 : blend != 0) || Keyword("_ALPHAPREMULTIPLY_ON")))
                Warn("Mistura especial aproximada por transparência alfa.");
            if (hd || shader != null || standard || m["_Cull"] != "")
            {
                float cull = hd ? m.Num("_DoubleSidedEnable") != 0 ? 0 :
                    m.Num(transparent ? "_TransparentCullMode" : "_CullMode", 2) : m.Num("_Cull", 2);
                surface["cullFace"] = cull switch { 1 => "front", 2 => "back", _ => "none" };
            }
            if (!automatic) surface["alphaMode"] = transparent ? additive ? "additive" : "blend" : "opaque";
            surface["alphaCut"] = cut ? Unit(hd ? "_AlphaCutoff" : "_Cutoff", .5f) : 0;
            surface["opacity"] = transparent || cut || automatic ? alpha : 1;

            float Tile(string axis)
            {
                float original = m.Read(main + ".m_Scale", axis, 1);
                if (original is < .01f or > 256) Warn("Repetição de textura limitada à faixa de 0,01 a 256.");
                return Math.Clamp(original, .01f, 256);
            }
            float tileY = Tile("y");
            var offset = m.Vector(main + ".m_Offset");
            surface["tile"] = Tile("x");
            surface["tileY"] = tileY;
            // A origem das UVs da Somnium no Windows é o canto superior esquerdo.
            surface["offsetUV"] = new JsonArray(Math.Clamp(offset.X, -1e6f, 1e6f), Math.Clamp(1 - tileY - offset.Y, -1e6f, 1e6f));

            bool albedoSmooth = !unlit && !hd && (simple ? !transparent && m.Num("_SmoothnessSource") == 1 :
                m.Num("_SmoothnessTextureChannel") == 1 || Keyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A"));
            Range01 remap = hd ? Range("_Alpha") : Range01.Full;
            if ((!automatic && !transparent && !cut) || albedoSmooth || !sampleAlpha) remap = new(1, 1);
            surface["asset"] = image != "" && remap != Range01.Full
                ? Bake(new(image, "", "", "", remap, default, default, default), name) : image;

            if (!unlit)
            {
                string bump = hd ? "_NormalMap" : "_BumpMap";
                string normal = Texture(bump);
                if (normal != "")
                {
                    var doc = sources[m.GuidOf(bump + ".m_Texture")];
                    float scale = m.Num(hd ? "_NormalScale" : "_BumpScale", 1);
                    if (doc.HeightAsNormal) Warn("Normal gerada por altura omitida. Use o gerador de mapas de superfície.");
                    else
                    {
                        if (scale is < 0 or > 4) Warn("Escala da normal limitada à faixa de 0 a 4.");
                        surface["normalScale"] = Math.Clamp(scale, 0, 4);
                        surface["normalMap"] = normal;
                        surface["normalYUp"] = !doc.FlipGreen;
                    }
                }

                bool specular = simple || (!standard && !hd && m.Num("_WorkflowMode", 1) == 0);
                if (!simple && specular) Warn("Fluxo especular aproximado por dielétrico, sem refletância RGB personalizada.");
                string gloss = Texture(hd ? "_MaskMap" : specular ? "_SpecGlossMap" : "_MetallicGlossMap");
                string metal = specular ? "" : gloss;
                string smooth = albedoSmooth ? image : gloss;
                string ao = hd ? gloss : simple ? "" : Texture("_OcclusionMap");
                float smoothness = standard ? Unit("_Glossiness", .5f) : Unit("_Smoothness", Unit("_Glossiness", .5f));
                float scaleSmooth = standard ? Unit("_GlossMapScale", 1) : smoothness;
                if (simple)
                {
                    scaleSmooth = Math.Clamp(m.Read(albedoSmooth ? "_BaseColor" : "_SpecColor", "a", smoothness), 0, 1);
                    smoothness = scaleSmooth;
                }
                surface["metalness"] = metal != "" ? 1 : specular ? 0 : Unit("_Metallic");
                surface["roughness"] = smooth != "" ? 1 : 1 - smoothness;
                if (metal != "" || smooth != "" || ao != "")
                {
                    var orm = Bake(new("", metal, smooth, ao, default,
                        hd ? Range("_Metallic") : Range01.Full, hd ? Range("_Smoothness") : new(0, scaleSmooth),
                        hd ? Range("_AO") : Range01.Full), name);
                    if (metal != "" || smooth != "") surface["metalRoughMap"] = orm;
                    if (ao != "")
                    {
                        surface["occlusionMap"] = orm;
                        surface["occlusionStrength"] = hd ? 1 : Unit("_OcclusionStrength", 1);
                    }
                }
            }

            string emission = hd ? "_EmissiveColor" : "_EmissionColor";
            string emissionMap = hd ? "_EmissiveColorMap" : "_EmissionMap";
            bool hasEmission = m[emission] != "" || m.GuidOf(emissionMap + ".m_Texture") != "";
            if (hasEmission && (hd || !unlit || graphModel != null))
            {
                // A cor HDR já contém a intensidade aplicada pela interface do HDRP.
                // Separe a potência e codifique o matiz em sRGB para SceneData.Rgb.
                float r = m.Read(emission, "r"), g = m.Read(emission, "g"), b = m.Read(emission, "b");
                float peak = Math.Max(r, Math.Max(g, b));
                if (peak > 0 && !hd && shader != null && (m.Fields.ContainsKey("m_ValidKeywords") || m.Fields.ContainsKey("m_ShaderKeywords")) && !Keyword("_EMISSION"))
                    Warn("Emissão inativa nas palavras-chave do shader.");
                else if (peak > 0)
                {
                    int Encode(float value)
                    {
                        float linear = Math.Clamp(value / peak, 0, 1);
                        return (int)MathF.Round(255 * (linear <= .0031308f ? 12.92f * linear : 1.055f * MathF.Pow(linear, 1f / 2.4f) - .055f));
                    }
                    surface["emission"] = $"#{Encode(r):x2}{Encode(g):x2}{Encode(b):x2}";
                    surface["emissionIntensity"] = Math.Min(65504, peak);
                    string map = Texture(emissionMap);
                    if (map != "") surface["emissionMap"] = map;
                    if (hd && m.Num("_AlbedoAffectEmissive") != 0) Warn("A emissão não usa a cor do albedo como multiplicador.");
                }
            }
            foreach (string key in m.Fields.Keys.Where(k => k.EndsWith(".m_Texture", StringComparison.Ordinal) && m.GuidOf(k) != ""))
            {
                string property = key[..^10];
                if (used.Contains(property) || (property == "_MainTex" && m.GuidOf(key) == m.GuidOf(main + ".m_Texture"))) continue;
                Warn("Mapa sem aplicação em " + property + ".");
            }
            Note(origin + (unlit ? " convertido para superfície sem iluminação." : " convertido para a iluminação PBR da Somnium."));
        }
    }
}
