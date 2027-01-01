// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json.Nodes;
using static Somnium.Windows.SceneData;

namespace Somnium.Windows;

public sealed partial class SceneRenderer
{
    internal readonly record struct DiagnosticLight(string Id, JsonObject Entity, bool Linked, string Kind,
        float Strength, string Exclusion, int AtlasSlot);

    // A pilha de câmeras já restaurou a Base. Cone.Y guarda a força enviada ao dispositivo.
    // Apenas os IDs devolvidos após a renderização confirmam a presença no atlas local.
    internal IEnumerable<DiagnosticLight> DiagnosticLights(JsonObject project, JsonObject scene, JsonObject? cameraOverride)
    {
        var settings = (cameraOverride ?? MainCamera(scene)?.Entity)?["camera"];
        int local = 0;
        foreach (var n in nodes)
        {
            if (n.Entity["light"] is not JsonObject light) continue;
            string kind = Text(light["type"]);
            if (kind is "ambient" or "global2d" or "spot2d") continue;
            bool sun = kind == "sun";
            float strength = Math.Clamp(Number(light["shadowStrength"], 1), 0, 1);
            string reason = !n.Active ? "Inativa ou oculta"
                : !n.DetailVisible ? "Oculta por LOD"
                : !Flag(light["enabled"], true) ? "Luz desligada"
                : RenderedCameras == 0 ? "Sem câmera ativa"
                : !VisibleLayer(n) ? "Camada excluída"
                : Number(light["power"]) <= 0 ? "Sem potência" : "";
            if (!sun && reason == "")
            {
                if (local >= localSourceIds.Count || localSourceIds[local] != n.Id) reason = "Limite de luzes locais";
                else
                {
                    var source = localSources[local++];
                    kind = source.Direction == default ? "point" : "spot";
                    strength = source.Cone.Y;
                }
            }
            if (reason == "")
                reason = !Flag(light["shadows"]) ? "Sombras desligadas"
                    : !Flag(project["shadows"]) ? "Projeto sem sombras"
                    : !Lighting ? "Iluminação desligada"
                    : !Flag(settings?["renderShadows"], true) ? "Câmera sem sombras"
                    : sun && n.Id != SunId ? "Outra direcional na base"
                    : Rgb(light["color"], Vector3.One) == Vector3.Zero ? "Cor preta"
                    : strength <= 0 ? "Força zero" : "";
            int slot = sun ? -1 : Array.IndexOf(shadowSourceIds, n.Id);
            yield return new(n.Id, n.Entity, n.Linked, kind, strength, reason, slot);
        }
    }
}
