// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json.Nodes;
using static Somnium.Windows.SceneData;

namespace Somnium.Windows;

public sealed partial class SceneRenderer
{
    const int MaxLightsPerSpriteLayer = 8;
    readonly List<(SpriteLight Source, JsonArray? Layers)> spriteCandidates = [];
    readonly Dictionary<int, (int First, int Count)> spriteRanges = [];
    readonly List<SpriteLight> spriteUpload = [];

    void ResetSpriteLights()
    {
        spriteLights.Clear();
        allSpriteLayers = Vector3.Zero;
        spriteCandidates.Clear();
        spriteRanges.Clear();
        spriteUpload.Clear();
    }

    void AddLocalSpriteLight(Node node, JsonObject light)
    {
        if (LocalSpriteLight(node, light, false) is { } source)
            spriteCandidates.Add((source, light["spriteLayers"] as JsonArray));
    }

    // A vista Cena usa os mesmos eixos e limites do shader. A intensidade
    // pode estar zerada enquanto o autor posiciona a fonte.
    internal SpriteLight? SpriteGuide(string id) =>
        byId.TryGetValue(id, out var node) && node.Entity["light"] is JsonObject light && Text(light["type"]) == "spot2d"
            ? LocalSpriteLight(node, light, true) : null;

    SpriteLight? LocalSpriteLight(Node node, JsonObject light, bool guide)
    {
        float radius = Number(light["range"], 5);
        float outer = Math.Clamp(Number(light["outerAngle2D"], 360), 0, 360);
        float power = Number(light["power"]);
        if (radius <= 0 || outer <= 0 || !guide && (power <= 0 || light["spriteLayers"] is JsonArray { Count: 0 })) return null;
        Vector3 energy = Rgb(light["color"], Vector3.One) * power;
        if (!guide && energy == Vector3.Zero) return null;
        float inner = Math.Clamp(Number(light["innerAngle2D"], 360), 0, outer);
        float falloff = Math.Clamp(Number(light["falloff2D"], .5f), 0, 1);
        var center = node.World.Translation;
        var axis = RotateLight(node, Vector3.UnitY);
        var direction = new Vector2(axis.X, axis.Y);
        direction = direction.LengthSquared() > 1e-10f ? Vector2.Normalize(direction) : Vector2.UnitY;
        return new SpriteLight
        {
            CenterRadii = new(center.X, center.Y, Math.Clamp(Number(light["innerRadius"]), 0, radius), radius),
            ColorExponent = new(energy, MathF.Pow(2, 1 - 2 * falloff)),
            DirectionAngles = new(direction, inner * (MathF.PI / 360), outer * (MathF.PI / 360))
        };
    }

    static bool Illuminates(JsonArray? layers, int layer)
    {
        if (layers == null) return true;
        for (int i = 0; i < layers.Count; i++)
            if (SpriteLayerId(layers[i]) == layer) return true;
        return false;
    }

    void ApplySpriteLights(ref DrawData draw, int layer)
    {
        var ambient = allSpriteLayers + spriteLights.GetValueOrDefault(layer);
        if (spriteCandidates.Count > 0)
        {
            // Resolva uma vez por camada realmente desenhada. Fontes irrestritas
            // e específicas concorrem pelas oito vagas na ordem original da cena.
            if (!spriteRanges.TryGetValue(layer, out var range))
            {
                int first = spriteUpload.Count;
                foreach (var (source, layers) in spriteCandidates)
                {
                    if (!Illuminates(layers, layer)) continue;
                    var entry = source;
                    if (spriteUpload.Count == first) entry.Ambient = new(ambient, 0);
                    spriteUpload.Add(entry);
                    if (spriteUpload.Count - first == MaxLightsPerSpriteLayer) break;
                }
                spriteRanges[layer] = range = (first, spriteUpload.Count - first);
            }
            if (range.Count > 0)
            {
                // Sprites não usam relevo nem oclusão do material PBR.
                draw.Flags |= DrawFlags.SpriteLit;
                draw.Surface.Z = range.First;
                draw.Surface.W = range.Count;
                return;
            }
        }
        draw.Color *= new Vector4(ambient, 1);
    }
}
