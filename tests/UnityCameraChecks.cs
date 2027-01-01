// SPDX-License-Identifier: MIT
using System.Drawing.Imaging;
namespace Somnium.Windows;

internal sealed partial class Studio
{
    // Mesmo percurso em entradas sintéticas e pacotes de CameraVolumeProbe.Build.
    static void CameraVolumes(string root)
    {
        CameraStacks(root);
        foreach (string mode in new[] { "URP", "HDRP" })
        {
            bool hd = mode == "HDRP";
            var scene = Path.Combine("fixtures", "Camera-" + mode + ".unity");
            var profile = Path.Combine("fixtures", "Tons-" + mode + ".asset");
            File.WriteAllText(profile + ".meta", "guid: " + GuidOf(89));
            File.WriteAllText(profile, """
                --- !u!114 &11400000
                MonoBehaviour:
                  m_Script: {fileID: 11500000, guid: d7fd9488000d3734a9e00ee676215985, type: 3}
                  components:
                  - {fileID: 200}
                  - {fileID: 201}
                --- !u!114 &200
                MonoBehaviour:
                  m_Script: {fileID: 11500000, guid: MIXER, type: 3}
                  redOutRedIn:
                    m_OverrideState: 1
                    m_Value: 0
                  blueOutRedIn:
                    m_OverrideState: 1
                    m_Value: 100
                  greenOutRedIn:
                    m_OverrideState: 0
                    m_Value: 100
                --- !u!114 &201
                MonoBehaviour:
                  m_Script: {fileID: 11500000, guid: SPLIT, type: 3}
                  shadows:
                    m_OverrideState: 1
                    m_Value: {r: 0.25, g: 0.5, b: 1, a: 1}
                  highlights:
                    m_OverrideState: 1
                    m_Value: {r: 1, g: 0.5, b: 0.25, a: 1}
                  balance:
                    m_OverrideState: 1
                    m_Value: -25
                """.Replace("MIXER", hd ? "a7649d9368d3a5c4ab8ad01a63e04962" : "cdfbdbb87d3286943a057f7791b43141")
                .Replace("SPLIT", hd ? "0775cbb206825d541bf6c0297ee524ca" : "70afe9e12c7a7ed47911bb608a23a8ff"));
            File.WriteAllText(scene, """
                --- !u!1 &1
                GameObject:
                  m_Name: Lente
                  m_TagString: MainCamera
                --- !u!4 &2
                Transform:
                  m_GameObject: {fileID: 1}
                  m_LocalPosition: {x: 0, y: 0, z: -3}
                --- !u!20 &3
                Camera:
                  m_GameObject: {fileID: 1}
                  near clip plane: 0.375
                  far clip plane: 123
                  m_ClearFlags: 2
                  m_BackGroundColor: {r: 1, g: 0, b: 0, a: 1}
                  m_CullingMask:
                    m_Bits: 1
                --- !u!114 &4
                MonoBehaviour:
                  m_GameObject: {fileID: 1}
                  m_Script: {fileID: 11500000, guid: CAMERA, type: 3}
                  LAYERS:
                    m_Bits: 8
                  TARGET: {fileID: 12}
                  AAKEY: 1
                  m_RenderPostProcessing: 1
                  m_RenderShadows: 0
                --- !u!1 &11
                GameObject:
                  m_Name: Centro
                --- !u!4 &12
                Transform:
                  m_GameObject: {fileID: 11}
                --- !u!1 &21
                GameObject:
                  m_Name: Zona
                  m_Layer: 3
                --- !u!4 &22
                Transform:
                  m_GameObject: {fileID: 21}
                --- !u!65 &23
                BoxCollider:
                  m_GameObject: {fileID: 21}
                  m_Size: {x: 2, y: 2, z: 2}
                  m_IsTrigger: 1
                --- !u!114 &24
                MonoBehaviour:
                  m_GameObject: {fileID: 21}
                  m_Script: {fileID: 11500000, guid: 172515602e62fb746b5d573b38a5fe58, type: 3}
                  m_IsGlobal: 0
                  blendDistance: 0.25
                  weight: 1
                  sharedProfile: {fileID: 11400000, guid: PROFILE, type: 2}
                """.Replace("PROFILE", GuidOf(89)).Replace("CAMERA", hd ? "23c1ce4fb46143f46bc5cb5224c934f6" : "a79441f348de89743a2939f4d699eac1")
                .Replace("AAKEY", hd ? "antialiasing" : "m_Antialiasing")
                .Replace("LAYERS", hd ? "volumeLayerMask" : "m_VolumeLayerMask").Replace("TARGET", hd ? "volumeAnchorOverride" : "m_VolumeTrigger"));
            var (plan, valid) = Task.Run(() => ConvertPackage(root, [scene, profile])).GetAwaiter().GetResult();
            Check(!plan.Notes.Keys.Any(n => n.Contains("script omitido")), "Perfil de câmera classificado como script.");
            VerifyCameraVolume(valid, "Camera-" + mode, false);
        }
    }

    static void VerifyCameraVolume(JsonObject valid, string name, bool fromEditor)
    {
        bool hd = name.EndsWith("HDRP", StringComparison.Ordinal);
        var world = valid.Objects("scenes").Single(s => s.S("name") == name);
        var lens = world.Item("entities", world.S("camera"))!["camera"]!.AsObject();
        var center = world.Objects("entities").Single(n => n.S("name") == "Centro");
        var v = world.Objects("volumes").Single();
        Check(lens.S("pipelineData") == (hd ? "hdrp" : "urp") && lens.N("cullingMask") == 1 &&
            lens.N("volumeMask") == 8 && lens.S("volumeAnchor") == center.S("id"), "Separar as máscaras e resolver a âncora em " + name);
        Check(Near(lens.N("nearClip"), .375) && Near(lens.N("farClip"), 123), "Preservar recorte " + name);
        Check(hd || lens.B("postProcessing") && !lens.B("renderShadows", true), "Chaves URP de sombras e pós.");
        Check(v.N("layer") == 3 && v.B("local") && v.A("overrides").Count == 5 &&
            v.N("mixRR") == 0 && v.N("mixBR") == 1 && Near(v.N("splitBalance"), -.25) &&
            v.S("splitShadows") == "#4080ff" && v.S("splitHighlights") == "#ff8040", "Misturador e tons " + v);
        Check(lens.B("fxaa"), "Converter suavização de bordas em " + name);
        if (fromEditor)
        {
            var mesh = world.Objects("entities").Single(n => n.S("name") == "Malha desligada")["mesh"];
            Check(mesh != null && !mesh.B("enabled", true) && !mesh.B("receive", true) && !mesh.B("cast", true),
                "Conservar malha desativada e opções de sombra.");
        }
        var original = world.DeepClone().AsObject();
        using var view = new DirectView { Visible = false, Size = new(192, 128) };
        foreach (bool warp in fromEditor ? new[] { false, true } : new[] { true })
        {
            using var gpu = new SceneRenderer(view.Handle, 192, 128, Path.Combine(Root, "Shaders"), warp);
            string suffix = (warp ? "-WARP" : "-GPU") + (fromEditor ? "-Unity" : "");
            Color Capture(string key)
            {
                gpu.Render(valid, world, 0);
                using var frame = gpu.Capture();
                frame.Save(name + suffix + "-" + key + ".png", ImageFormat.Png);
                return frame.GetPixel(96,64);
            }
            var color = Capture("mixer");
            Check(color.B > 245 && color.R < 8 && color.G < 8, "Trocar R por B no HLSL. " + color);
            lens["volumeMask"] = 1;
            var red = Capture("mask");
            Check(red.R > 245 && red.B < 8 && gpu.ColorEffects.Glare.W == 2, "Filtrar por camada sem afetar FXAA. " + red);
            lens["volumeMask"] = 8; lens["postProcessing"] = false;
            Check(Capture("disabled") == red && gpu.ColorEffects == default, "Desativar pós e FXAA por câmera.");
            lens["postProcessing"] = true;
            center["position"] = new JsonArray(4,0,0);
            Check(Capture("outside") == red, "O ponto de amostragem acompanha o objeto em movimento.");
            center["position"] = new JsonArray(0,0,0);
            Check(Capture("inside") == color, "Restaurar volume.");
            var zone = world.Objects("entities").Single(n => n.S("name") == "Zona");
            Check(v.S("owner") == zone.S("id"), "Vincular o volume ao objeto de origem.");
            zone["position"] = new JsonArray(3,0,0);
            Check(Capture("owner-moved") == red, "Acompanhar a posição da zona.");
            zone["scale"] = new JsonArray(4,1,1);
            Check(Capture("owner-scaled") == color, "Acompanhar a escala da zona.");
            zone["rotation"] = new JsonArray(0,90,0);
            Check(Capture("owner-rotated") == red, "Girar o eixo mais longo da caixa.");
            zone["rotation"] = new JsonArray(0,0,0);
            zone["renderLayer"] = 0;
            Check(Capture("owner-layer") == red, "A camada atual do objeto prevalece.");
            zone["renderLayer"] = 3; zone["active"] = false;
            Check(Capture("owner-off") == red, "Ignorar volumes de objetos desativados.");
            zone["active"] = true;
            Check(Capture("owner-on") == color, "Reativar volumes com o objeto.");
            zone["position"] = new JsonArray(0,0,0);
            zone["scale"] = new JsonArray(1,1,1);
            lens["backgroundColor"] = "#505050";
            v["mixRR"] = 1; v["mixBR"] = 0;
            var dark = Capture("shadows");
            lens["backgroundColor"] = "#bbbbbb";
            var biased = Capture("balance");
            v["splitBalance"] = 0;
            var light = Capture("highlights");
            Check(light.R > biased.R && light.B < biased.B, "O balanço negativo deve ampliar a faixa das sombras.");
            Check(dark.B > dark.R + 8 && light.R > light.B + 8, $"Sombras azuis, realces vermelhos. {dark} {light}");
            lens["backgroundColor"] = "#000000"; lens["postProcessing"] = false;
            if (fromEditor)
            {
                var mesh = world.Objects("entities").Single(n => n.S("name") == "Malha desligada")["mesh"]!;
                mesh["enabled"] = true; mesh["unlit"] = true; mesh["color"] = "#ffff00";
                Check(Capture("mesh-enabled").G > 245, "Reativar a malha importada.");
                mesh["forceRenderingOff"] = true;
                Check(Capture("mesh-hidden").G < 5, "Ocultar malha ativa.");
                mesh["forceRenderingOff"] = false; mesh["enabled"] = false;
            }
            var quad = new JsonObject { ["id"] = Id(), ["scale"] = new JsonArray(2,2,2),
                ["mesh"] = new JsonObject { ["shape"] = "plane", ["color"] = "#00ff00", ["unlit"] = true, ["opacity"] = 1 } };
            world.A("entities").Add(quad);
            var visible = Capture("visible");
            Check(visible.G > 240, "Plano a três unidades. " + visible);
            lens["nearClip"] = 4;
            Check(Capture("near").G < 8, "Recorte próximo em perspectiva.");
            lens["nearClip"] = .375; lens["farClip"] = 2;
            Check(Capture("far").G < 8, "Recorte distante em perspectiva.");
            lens["projection"] = "orthographic"; lens["size"] = 3;
            Check(Capture("ortho-far").G < 8, "Recorte distante em ortográfica.");
            lens["farClip"] = 123;
            Check(Capture("ortho-visible").G > 240, "Plano visível em ortográfica.");
            // Borda inclinada em fundo preto. Contar pixels intermediários e
            // rejeitar qualquer alteração no centro ou no fundo uniforme.
            quad["rotation"] = new JsonArray(0,0,19);
            lens["volumeMask"] = 0;
            lens["postProcessing"] = true;
            int Edges(bool enabled)
            {
                lens["fxaa"] = enabled;
                var middle = Capture(enabled ? "fxaa" : "raw");
                using var image = gpu.Capture();
                Check(middle.G > 250 && image.GetPixel(2,2).G < 5, "Preservar áreas uniformes");
                int samples = 0;
                for (int y = 0; y < image.Height; y++)
                    for (int x = 0; x < image.Width; x++)
                        if (image.GetPixel(x,y).G is > 5 and < 250) samples++;
                return samples;
            }
            int raw = Edges(false), smooth = Edges(true);
            Check(smooth > raw + 40 && smooth < 2000, $"Suavização localizada nas bordas. {raw} → {smooth}");
            Console.WriteLine($"{name}{suffix} • pixels de transição na diagonal com FXAA desligado e ligado, {raw} e {smooth}.");
            world = original.DeepClone().AsObject();
            lens = world.Item("entities", world.S("camera"))!["camera"]!.AsObject();
            center = world.Objects("entities").Single(n => n.S("name") == "Centro");
            v = world.Objects("volumes").Single();
            Console.WriteLine(name + suffix + " • máscaras, âncora, recortes, mix RGB e tonalização por pixel em " + gpu.Adapter);
        }
    }
}
