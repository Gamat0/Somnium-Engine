// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    void VerifyCameraInspector(Action<bool, string> check, Action<string> press)
    {
        LoadProject(Read(Library("space.somnium")));
        var main = scene.S("camera");
        PickEntity(main);
        expanded.Add("camera");
        var obj = ActiveEntity!;
        var camera = obj["camera"]!.AsObject();
        // Simular também um arquivo antigo, mesmo que os modelos passem a gravar os cortes.
        camera.Remove("nearClip");
        camera.Remove("farClip");
        int original = undo.Count;
        void Number(string label, string text)
        {
            press(label);
            Expect(activeField != null, "Campo de câmera ausente · " + label);
            activeField!.Text = text;
            details.Focus();
            if (activeField != null) view.Focus();
            Expect(activeField == null, "O campo da câmera não terminou a edição · " + label);
        }
        HashSet<string> Tips()
        {
            using var shot = new Bitmap(details.Width, details.Height);
            var names = new HashSet<string>();
            details.Offset = 0;
            for (int i = 0; i < 12; i++)
            {
                int start = details.Offset;
                details.DrawToBitmap(shot, details.ClientRectangle);
                names.UnionWith(details.Targets.Where(t => t.Click != null).Select(t => t.Tip));
                if (details.Offset != start) break;
                details.Offset += Math.Max(24, details.Height / 2);
            }
            details.Offset = 0;
            return names;
        }
        var items = Tips();
        check(items.Contains("Campo de visão") && !items.Contains("Tamanho ortográfico") &&
            items.Contains("Editar a resolução do projeto") && items.Contains("Salvar imagem da câmera…"),
            "Mostrar apenas a lente de perspectiva e os controles de saída da Base");
        press("Fixar prévia");
        press("Ocultar prévia da câmera");
        press("Fixar prévia");
        check(cameraVisible && pinnedCamera == main, "Reexibir uma prévia oculta sem perder a câmera fixada");
        press("Soltar prévia");
        press("Recolher Projeção");
        check(!Tips().Contains("Campo de visão"), "Recolher projeção sem fechar o componente");
        press("Expandir Projeção");
        press("FOV horizontal");
        check(horizontalFov && undo.Count == original && camera.N("fov") == 60,
            "Trocar a unidade de edição do FOV preserva o documento e o histórico");
        Number("Campo de visão", "90");
        double expected = 360 / Math.PI * Math.Atan(1 / CameraAspect);
        check(Math.Abs(camera.N("fov") - expected) < .00001 && undo.Count == original + 1,
            "Converter o campo horizontal em ângulo vertical pela proporção do projeto");
        press("FOV vertical");
        Number("Campo de visão", "166");
        Number("Campo de visão", "NaN");
        Number("Corte próximo", "5000");
        Number("Corte distante", "0,01");
        check(undo.Count == original + 1 && camera["nearClip"] == null && camera["farClip"] == null,
            "Recusar FOV excessivo, entrada não finita e cortes invertidos sem etapas de desfazer");
        Number("Corte próximo", "0,125");
        Number("Corte distante", "80");
        check(camera.N("nearClip") == .125 && camera.N("farClip") == 80,
            "Editar ambos os planos de corte com números em português");
        press("Restaurar planos de corte");
        check(camera.N("nearClip") == .3 && camera.N("farClip") == 1000 && undo.Count == original + 4,
            "Restaurar 0,3 e 1.000 em uma etapa sem alterar os demais valores da câmera");
        EditSharedField(obj, camera, "camera", "projection", "orthographic");
        items = Tips();
        check(items.Contains("Tamanho ortográfico") && !items.Contains("Campo de visão") && !items.Contains("FOV horizontal"),
            "Substituir campo de visão e eixo pelo tamanho ortográfico");
        Number("Tamanho ortográfico", "3,25");
        check(camera.N("size") == 6.5 && Math.Abs(camera.N("fov") - expected) < .00001,
            "Gravar o dobro da meia altura de Camera.orthographicSize e manter a lente de perspectiva");
        press("Pós-processamento");
        items = Tips();
        check(!items.Contains("Suavizar bordas (FXAA)") && !items.Contains("Recolher Passes de tela"),
            "Ocultar efeitos suspensos quando o pós-processamento está desligado");
        press("Pós-processamento");
        press("Nova sobreposição");
        items = Tips();
        check(items.Contains("Limpar profundidade") && !items.Contains("Recolher Saída") &&
            !items.Contains("Recolher Pilha de câmeras") && !items.Contains("Pós-processamento"),
            "Reservar pilha, saída e efeitos à Base e profundidade à sobreposição");
        SetCameraStack(obj, []);
        check(Tips().Contains("Adicionar à pilha de uma Base…"), "Oferecer vínculo direto da sobreposição a uma Base disponível");
        SetCameraStack(obj, [selected]);
        var reset = CameraDefaults(obj);
        check(reset.S("projection") == "perspective" && reset.N("fov") == 60 && reset.N("size") == 10 &&
            reset.N("nearClip") == .3 && reset.N("farClip") == 1000 && CameraStackEdit.Ids(reset).SequenceEqual([selected]) &&
            CameraDefaults(ActiveEntity!).S("renderType") == "overlay",
            "Restaurar a lente 3D conforme o catálogo sem perder o tipo ou a ordem da pilha");
        PickEntity(main);
        Duplicate();
        var other = ActiveEntity!;
        project["width"] = 480;
        project["height"] = 270;
        scene["sky"] = "clear";
        other["camera"]!["cullingMask"] = 0;
        other["camera"]!["backgroundColor"] = "#FF0000";
        // Só a sobreposição enxerga o cubo verde. A Base contribui com o fundo.
        var topId = CameraStackEdit.Ids(other["camera"]).Single();
        scene.Item("entities", topId)!["camera"]!["cullingMask"] = 2;
        var block = Catalog["entity"]!.DeepClone().AsObject();
        block["id"] = Id();
        block["parent"] = other.S("id");
        block["renderLayer"] = 1;
        block["position"] = new JsonArray(0, 0, -4);
        block["mesh"] = Catalog["defaults"]!["mesh"]!.DeepClone();
        block["mesh"]!["unlit"] = true;
        block["mesh"]!["color"] = "#00FF00";
        scene.A("entities").Add(block);
        var state = project.ToJsonString();
        int before = undo.Count;
        using var stream = new MemoryStream();
        using (var frame = RenderCameraStill(other)) frame.Save(stream, ImageFormat.Png);
        stream.Position = 0;
        using var image = new Bitmap(stream);
        Color pixel = image.GetPixel(5, 5);
        Color center = image.GetPixel(image.Width / 2, image.Height / 2);
        check(center.G > center.R + 100 && center.G > center.B + 100,
            "Incluir a máscara e a sobreposição no PNG da câmera selecionada");
        check(image.Size == new Size(480, 270) && pixel.R > pixel.G + 100 && pixel.R > pixel.B + 100 &&
            scene.S("camera") == main && selected != main && before == undo.Count && project.ToJsonString() == state,
            "Capturar outra Base com fundo e resolução próprios preservando a principal, a seleção e o histórico");
        LoadProject(Read(Library("flat.somnium")));
        CreateEntity("camera");
        var flat = ActiveEntity!;
        var defaults = CameraDefaults(flat);
        CreateEntity("empty");
        AddComponent("camera");
        check(defaults.S("projection") == "orthographic" && defaults.N("size") == 10 && defaults.N("fov") == 60 &&
            defaults.N("nearClip") == .3 && defaults.N("farClip") == 1000 &&
            JsonNode.DeepEquals(flat["camera"], defaults) && JsonNode.DeepEquals(ActiveEntity!["camera"], defaults),
            "Usar a mesma lente ao criar, adicionar e restaurar câmeras ortográficas em 2D");
        details.Offset = 0;
    }
}
