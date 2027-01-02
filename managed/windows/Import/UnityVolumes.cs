// SPDX-License-Identifier: MIT
using System.Numerics;
namespace Somnium.Windows;

internal sealed partial class Studio
{
    internal sealed partial class UnityConversion
    {
        const string VolumeScript = "172515602e62fb746b5d573b38a5fe58";
        readonly HashSet<string> usedProfiles = [];
        readonly Dictionary<string, List<(UnityBlock Volume, UnityBlock[] Shapes)>> volumes = [];
        readonly Dictionary<(string Guid, long FileId), JsonObject> profiles = [];

        void CollectVolumes(JsonObject owner, List<UnityBlock> fields)
        {
            // O Volume é um MonoBehaviour no YAML, mas não depende de código do autor.
            if (!fields.Any(c => c.Kind == "MonoBehaviour" && c.GuidOf("m_Script") == VolumeScript)) return;
            var shapes = fields.Where(c => c.Kind is "SphereCollider" or "BoxCollider" && c.Num("m_Enabled", 1) != 0).ToArray();
            fields.RemoveAll(block =>
            {
                if (block.Kind != "MonoBehaviour" || block.GuidOf("m_Script") != VolumeScript) return false;
                var id = owner.S("id");
                if (!volumes.TryGetValue(id, out var list)) volumes[id] = list = [];
                list.Add((block, shapes));
                return true;
            });
        }

        void ImportVolumes(JsonObject scene, Dictionary<string, JsonObject> owners)
        {
            var ordered = owners.Where(p => volumes.ContainsKey(p.Key))
                .SelectMany(p => volumes[p.Key].Select(v => (Owner: p.Value, v.Volume, v.Shapes)))
                .OrderBy(v => v.Volume.Num("priority"));
            var layers = new JsonArray();
            foreach (var (obj, volume, shapes) in ordered)
            {
                if (layers.Count == 16) { Note("Limite de 16 volumes por cena. Revise a prioridade dos demais."); break; }
                string name = obj.S("name");
                var guid = volume.GuidOf("sharedProfile");
                long fileId = volume.Ref("sharedProfile");
                if (!sources.TryGetValue(guid, out var source) || source.Extension != ".asset")
                {
                    Note(name + " · Perfil ausente. Selecione o arquivo .asset com o .meta.");
                    continue;
                }
                if (!profiles.TryGetValue((guid, fileId), out var template))
                {
                    var profile = source.Blocks.FirstOrDefault(b => b.FileId == fileId && b.GuidOf("m_Script") == UnityDocument.VolumeProfileId);
                    if (profile == null) { Note(name + " · Referência ao VolumeProfile inválida."); continue; }
                    template = Profile(source, profile);
                    profiles[(guid, fileId)] = template;
                }
                usedProfiles.Add(guid);
                var layer = template.DeepClone().AsObject();
                layer["name"] = name;
                layer["layer"] = (int)obj.N("renderLayer");
                layer["owner"] = obj.S("id");
                layer["priority"] = volume.Num("priority");
                layer["enabled"] = volume.Num("m_Enabled", 1) != 0;
                layer["weight"] = Math.Clamp(volume.Num("weight", 1), 0, 1);
                if (volume.Num("m_IsGlobal", volume.Num("isGlobal", 1)) == 0)
                {
                    if (shapes.Length == 0) { Note(name + " · Volume local omitido. É necessário um BoxCollider ou SphereCollider ativo."); continue; }
                    var world = SceneData.Transform(obj);
                    var parent = obj.S("parent");
                    for (int depth = 0; depth < 64 && owners.TryGetValue(parent, out var ancestor); depth++)
                    {
                        world *= SceneData.Transform(ancestor);
                        parent = ancestor.S("parent");
                    }
                    if (!Matrix4x4.Decompose(world, out var scale, out var rotation, out _))
                    {
                        Note(name + " · Transformação com cisalhamento. Volume local omitido.");
                        continue;
                    }
                    scale = Vector3.Abs(scale);
                    layer["ownerOrigin"] = Coordinates(world.Translation);
                    layer["ownerScale"] = Coordinates(scale);
                    layer["ownerRotation"] = Coordinates(Euler(Matrix4x4.CreateFromQuaternion(rotation)));
                    layer["local"] = true;
                    layer["falloff"] = Math.Clamp(volume.Num("blendDistance"), 0, 1e5f);
                    layer["quadraticFalloff"] = true;
                    // A primeira forma permanece nos campos originais do perfil.
                    var extras = shapes.Length > 1 ? new JsonArray() : null;
                    for (int i = 0; i < shapes.Length; i++)
                    {
                        var collider = shapes[i];
                        var shape = i == 0 ? layer : new JsonObject();
                        shape["center"] = Coordinates(Vector3.Transform(Position(collider.Vector("m_Center")), world));
                        if (collider.Kind == "BoxCollider")
                        {
                            shape["boxSize"] = Coordinates(Vector3.Clamp(Vector3.Abs(collider.Vector("m_Size", 1)) * scale, new(.01f), new(1e5f)));
                            shape["boxRotation"] = layer["ownerRotation"]!.DeepClone();
                        }
                        else shape["radius"] = Math.Clamp(collider.Num("m_Radius", .5f) * Math.Max(scale.X, Math.Max(scale.Y, scale.Z)), .01f, 1e5f);
                        if (i > 0) extras!.Add(shape);
                    }
                    if (extras != null) layer["additionalShapes"] = extras;
                    Note("O volume local acompanha o objeto original e usa a união das caixas e esferas ativas na importação.");
                }
                layers.Add(layer);
            }
            if (layers.Count == 0) return;
            scene["volumes"] = layers;
            Note("Volumes ordenados por prioridade. Revise os efeitos na janela Volumes e pós-processamento.");
        }

        static string Effect(string guid) => guid switch
        {
            "0b2db86121404754db890f4c8dfe81b2" or "24f077503be6ae942a1e1245dbd53ea9" => "Bloom",
            "899c54efeace73346a0a16faa3afe726" or "2c1be1b6c95cd2e41b27903b9270817f" => "Vignette",
            "66f335fb1ffd8684294ad653bf1c7564" or "4b8bcdf71d7fafa419fca1ed162f5fc9" => "ColorAdjustments",
            "97c23e3b12dc18c42a140437e53d3951" or "f086a068d4c5889438831b3ae9afc11c" => "Tonemapping",
            "221518ef91623a7438a71fef23660601" or "b51a78e223a2e504bb88a059b55229ea" => "WhiteBalance",
            "81180773991d8724ab7f2d216912b564" or "598e2d32e2c7b0c418e030c3236d663a" => "ChromaticAberration",
            "29fa0085f50d5e54f8144f766051a691" or "5a6b00fcf518bb94a90b408492e07b44" => "FilmGrain",
            "c5e1dc532bcb41949b58bc4f2abfbb7e" or "9c1bfcd0f0fa7b8468f281d6bbbaf320" => "LensDistortion",
            "cdfbdbb87d3286943a057f7791b43141" or "a7649d9368d3a5c4ab8ad01a63e04962" => "ChannelMixer",
            "70afe9e12c7a7ed47911bb608a23a8ff" or "0775cbb206825d541bf6c0297ee524ca" => "SplitToning",
            "5485954d14dfb9a4c8ead8edb0ded5b1" or "da5ab44aadfb1804db5fd470983ac1b8" => "LiftGammaGain",
            _ => ""
        };

        JsonObject Profile(UnityDocument source, UnityBlock root)
        {
            var layer = ColorVolume.Neutral(source.Title);
            var blocks = source.Blocks.ToDictionary(b => b.FileId);
            JsonArray channels = [];
            layer["overrides"] = channels;
            JsonArray effects = [];
            layer["effects"] = effects;
            void Set(string key, JsonNode value)
            {
                if (!channels.Any(item => item!.ToString() == key)) channels.Add(key);
                layer[key] = value;
            }
            foreach (long id in root.ProfileComponents.Distinct())
            {
                if (!blocks.TryGetValue(id, out var block)) { Note(source.Title + " · Efeito externo ausente."); continue; }
                if (block.Num("active", 1) == 0 || block.Num("m_Enabled", 1) == 0) continue;
                string type = Effect(block.GuidOf("m_Script"));
                if (type == "") { Note(source.Title + " · Efeito sem conversão. " + Short(block.Name("m_Name"), "Desconhecido")); continue; }
                if (!effects.Any(e => e!.ToString() == type)) effects.Add(type);
                if (type == "LiftGammaGain")
                {
                    // Cada roda possui uma única máscara para o vetor inteiro.
                    foreach (string wheel in new[] { "lift", "gamma", "gain" })
                    {
                        bool enabled = block.Num(wheel + ".m_OverrideState") != 0;
                        for (int i = 0; i < 4; i++)
                        {
                            string channel = wheel + "RGBW"[i];
                            float neutral = i == 3 ? 0 : 1;
                            if (!enabled)
                            {
                                layer[channel] ??= neutral;
                                continue;
                            }
                            float component = block.Read(wheel + ".m_Value", "xyzw"[i].ToString(), neutral);
                            Set(channel, i == 3 ? Math.Clamp(component, -1, 1) : Math.Clamp(component, 0, 2));
                        }
                    }
                    continue;
                }
                const string suffix = ".m_OverrideState";
                foreach (var key in block.Fields.Keys.Where(k => k.EndsWith(suffix, StringComparison.Ordinal) && block.Num(k) != 0))
                {
                    string property = key[..^suffix.Length], field = property + ".m_Value";
                    float v = block.Num(field);
                    float Clamp(float min = 0, float max = 1, float scale = 1) => Math.Clamp(v * scale, min, max);
                    switch (type, property)
                    {

                        case ("ChannelMixer", "redOutRedIn"): Set("mixRR", Clamp(-2, 2, .01f)); break;
                        case ("ChannelMixer", "redOutGreenIn"): Set("mixRG", Clamp(-2, 2, .01f)); break;
                        case ("ChannelMixer", "redOutBlueIn"): Set("mixRB", Clamp(-2, 2, .01f)); break;
                        case ("ChannelMixer", "greenOutRedIn"): Set("mixGR", Clamp(-2, 2, .01f)); break;
                        case ("ChannelMixer", "greenOutGreenIn"): Set("mixGG", Clamp(-2, 2, .01f)); break;
                        case ("ChannelMixer", "greenOutBlueIn"): Set("mixGB", Clamp(-2, 2, .01f)); break;
                        case ("ChannelMixer", "blueOutRedIn"): Set("mixBR", Clamp(-2, 2, .01f)); break;
                        case ("ChannelMixer", "blueOutGreenIn"): Set("mixBG", Clamp(-2, 2, .01f)); break;
                        case ("ChannelMixer", "blueOutBlueIn"): Set("mixBB", Clamp(-2, 2, .01f)); break;
                        case ("SplitToning", "shadows"): Set("splitShadows", block.ColorOf(field, "#808080")); break;
                        case ("SplitToning", "highlights"): Set("splitHighlights", block.ColorOf(field, "#808080")); break;
                        case ("SplitToning", "balance"): Set("splitBalance", Clamp(-1, 1, .01f)); break;
                        case ("Bloom", "intensity"): Set("bloom", Clamp(0, 4)); break;
                        case ("Bloom", "threshold"):
                            // A interface da Unity expressa o limiar em gama. O passe FP16 compara luz linear.
                            Set("threshold", Math.Clamp(v <= .04045f ? v / 12.92f : MathF.Pow((v + .055f) / 1.055f, 2.4f), 0, 8)); break;
                        case ("Bloom", "scatter"): Set("spread", .25f + 3.75f * Clamp()); break;
                        case ("Bloom", "tint"): Set("bloomTint", block.ColorOf(field, "#ffffff")); break;
                        case ("Vignette", "intensity"): Set("vignette", Clamp()); break;
                        case ("Vignette", "smoothness"): Set("vignetteSmoothness", Clamp(.01f)); break;
                        case ("Vignette", "color"): Set("vignetteColor", block.ColorOf(field, "#000000")); break;
                        case ("Vignette", "center"):
                            Set("vignetteX", Math.Clamp(block.Read(field, "x", .5f), 0, 1));
                            Set("vignetteY", 1 - Math.Clamp(block.Read(field, "y", .5f), 0, 1)); break;
                        case ("ColorAdjustments", "postExposure"): Set("exposure", Clamp(-6, 6)); break;
                        case ("ColorAdjustments", "contrast"): Set("contrast", Clamp(-1, 1, .01f)); break;
                        case ("ColorAdjustments", "saturation"): Set("saturation", Clamp(-1, 1, .01f)); break;
                        case ("ColorAdjustments", "colorFilter"): Set("tint", block.ColorOf(field)); break;
                        case ("ColorAdjustments", "hueShift"): Set("hue", Clamp(-1, 1, 1f / 180)); break;
                        case ("WhiteBalance", "temperature"): Set("temperature", Clamp(-1, 1, .01f)); break;
                        case ("WhiteBalance", "tint"): Set("whiteTint", Clamp(-1, 1, .01f)); break;
                        case ("Tonemapping", "mode") when v is 0 or 1 or 2:
                            Set("filmic", v switch { 1 => .5f, 2 => 1, _ => 0 });
                            if (v != 0) Note("Tonemapping aproximado pela curva fílmica da Somnium.");
                            break;
                        case ("ChromaticAberration", "intensity"): Set("fringe", Clamp()); break;
                        case ("FilmGrain", "intensity"): Set("grain", Clamp()); break;
                        case ("FilmGrain", "response"): Set("grainResponse", Clamp()); break;
                        case ("LensDistortion", "intensity"): Set("distortion", Clamp(-1)); break;
                        case ("LensDistortion", "center"):
                            Set("lensX", Math.Clamp(block.Read(field, "x", .5f), 0, 1));
                            Set("lensY", 1 - Math.Clamp(block.Read(field, "y", .5f), 0, 1)); break;
                        case ("LensDistortion", "xMultiplier"): Set("lensAxisX", Clamp()); break;
                        case ("LensDistortion", "yMultiplier"): Set("lensAxisY", Clamp()); break;
                        case ("LensDistortion", "scale"): Set("lensScale", Clamp(.01f, 5)); break;
                        default: Note(source.Title + " · Propriedade sem conversão. " + type + "." + property); break;
                    }
                }
            }
            if (channels.Count == 0) Note(source.Title + " · Perfil sem ajustes ativos compatíveis.");
            return layer;
        }
    }
}
