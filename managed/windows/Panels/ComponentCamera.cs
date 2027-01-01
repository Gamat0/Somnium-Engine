// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    // Eixo e grupos recolhidos pertencem ao Inspetor, nunca ao projeto ou ao histórico.
    bool horizontalFov;
    readonly HashSet<string> closedCameraGroups = [];
    double CameraAspect => project.N("width", 1280) / Math.Max(1, project.N("height", 720));
    static double ConvertFov(double degrees, double ratio) =>
        360 / Math.PI * Math.Atan(Math.Tan(degrees * Math.PI / 360) * ratio);

    JsonObject CameraDefaults(JsonObject obj)
    {
        // A criação e a restauração usam o mesmo catálogo 2D ou 3D.
        var reset = Catalog["defaults"]!["camera"]!.DeepClone().AsObject();
        foreach (var (key, value) in CatalogObjects()["camera"]!["camera"]!.AsObject())
            reset[key] = value?.DeepClone();
        foreach (string key in new[] { "renderType", "cameraStack" })
            if (obj["camera"]?[key] is { } saved) reset[key] = saved.DeepClone();
        return reset;
    }

    bool CameraGroup(Rows ui, string name, string value = "")
    {
        bool open = !closedCameraGroups.Contains(name);
        var s = ui.Surface;
        var bar = new Rectangle(ui.Indent - 4, ui.Y + 3, ui.End - ui.Indent + 4, 21);
        ui.Y += 26;
        s.Fill(bar, s.Hot(bar) ? Chrome.Button : Chrome.Row, 2);
        s.Icon(open ? "drop" : "right", bar.X + 1, bar.Y + 3, 15);
        int split = Math.Max(ui.Split, bar.X + 129);
        s.Label(name, new(bar.X + 18, bar.Y, split - bar.X - 18, 21), Chrome.Light, 12.5f, true);
        s.Label(value, new(split, bar.Y, bar.Right - split - 6, 21), Chrome.Quiet, 11.5f, align: 2);
        s.Area(bar, (open ? "Recolher " : "Expandir ") + name, () =>
        {
            if (!closedCameraGroups.Remove(name)) closedCameraGroups.Add(name);
            details.Invalidate();
        });
        return open;
    }

    void CameraRows(Rows ui, JsonObject obj, JsonObject camera, bool current)
    {
        bool overlay = CameraStackEdit.Overlay(obj), main = obj.S("id") == scene.S("camera");
        bool post = camera.B("postProcessing", true);
        void Edit(string key, JsonNode value)
        {
            if (CanEdit && camera.Root == project && !JsonNode.DeepEquals(camera[key], value))
                Change(() => camera[key] = value);
        }
        // As caixas de marcação deixam espaço para o nome completo em painéis estreitos.
        void Toggle(string title, bool value, Action action, string tip = "")
        {
            int left = Math.Min(ui.End - 20, Math.Max(ui.Split, ui.Indent + 146));
            var label = new Rectangle(ui.Indent, ui.Y, left - ui.Indent - 3, ui.RowHeight);
            ui.Surface.Label(title, label);
            ui.Surface.Area(label, tip == "" ? title : tip, null);
            ui.ToggleAt(new(left, ui.Y + 1, 20, ui.RowHeight - 3), value, title, action);
            ui.Y += ui.RowHeight;
        }
        CameraTypeRow(ui, obj, camera);
        if (current) CameraTools(ui, obj);
        if (!overlay && !main)
            ui.Button("Usar como câmera principal", () => Change(() => scene["camera"] = obj.S("id")), "camera");
        if (!camera.B("enabled", true)) ui.Notice("Componente de câmera desativado.", false);
        else if (!CameraBranchActive(obj)) ui.Notice("Objeto ou pai inativo na Hierarquia.", false);

        if (CameraGroup(ui, "Projeção", OptionName(camera.S("projection"))))
            CameraProjection(ui, obj, camera, Edit);
        int mask = (int)camera.N("cullingMask", 65535);
        if (CameraGroup(ui, "Renderização", MaskLabel(mask)))
        {
            ui.Choice("Camadas visíveis", MaskLabel(mask), () => LayerCameraMenu(obj));
            if (mask == 0) ui.Notice("Escolha as camadas a desenhar.", false);
            Toggle("Sombras", camera.B("renderShadows", true), () => Edit("renderShadows", !camera.B("renderShadows", true)),
                "Requer sombras no projeto e na luz direcional");
            if (overlay)
            {
                Toggle("Limpar profundidade", camera.B("clearDepth", true),
                    () => Edit("clearDepth", !camera.B("clearDepth", true)),
                    "Desmarque para testar a profundidade dos objetos já desenhados.");
                CameraOwners(ui, obj);
            }
            else
            {
                Toggle("Pós-processamento", post, () => Edit("postProcessing", !post));
                if (post) Toggle("Suavizar bordas (FXAA)", camera.B("fxaa"), () => Edit("fxaa", !camera.B("fxaa")));
                else ui.Notice("FXAA, volumes e passes em pausa.", false);
            }
        }
        if (overlay) return;

        if (CameraGroup(ui, "Pilha de câmeras", $"{camera.A("cameraStack").Count} / {CameraStackEdit.Limit}"))
            CameraStackRows(ui, obj, camera);
        if (CameraGroup(ui, "Ambiente", camera["backgroundColor"] == null ? "Fundo da cena" : "Cor própria"))
        {
            ui.Swatch(ui.CaptionRow("Cor de fundo"), "Cor de fundo", camera.S("backgroundColor", scene.S("background")),
                color => Edit("backgroundColor", color));
            if (camera["backgroundColor"] != null)
                ui.Button("Usar o fundo da cena", () => Change(() => camera.Remove("backgroundColor")), "undo");
            if (scene.S("sky") is "skybox" or "lagoon")
                ui.Button("Editar o céu da cena…", () => OpenSettings("graphics"), "sun");
            if (post)
            {
                ui.Choice(ui.Split < 150 ? "Volumes" : "Camadas de volume", MaskLabel((int)camera.N("volumeMask", 65535)), () => LayerCameraMenu(obj, "volumeMask"),
                    "Filtra os volumes de cor sem alterar os objetos visíveis");
                string anchor = camera.S("volumeAnchor");
                ui.Reference(ui.CaptionRow(ui.Split < 150 ? "Origem" : "Origem dos volumes"), scene.Item("entities", anchor).S("name", "Câmera"), "target",
                    "A distância aos volumes locais é medida a partir deste objeto ou da câmera",
                    () => ObjectReference(anchor, id => WriteValidated(camera, "volumeAnchor", id), "Câmera"));
                ui.Button("Volumes e pós-processamento", OpenVolumes, "material");
            }
        }
        if (post && CameraGroup(ui, "Passes de tela", $"{camera.A("screenPasses").Count} / {CameraStackEdit.PassLimit}"))
            ScreenPassRows(ui, obj, camera);
        if (CameraGroup(ui, "Saída", main ? "Câmera principal" : "Base"))
        {
            int w = (int)project.N("width", 1280), h = (int)project.N("height", 720);
            ui.Cell(ui.CaptionRow("Resolução"), $"{w} × {h}   ·   {SettingsDialog.Ratio(w, h)}",
                "Editar a resolução do projeto", () => OpenSettings("resolution"), true);
            ui.Button("Salvar imagem da câmera…", () => SaveCameraStill(obj), "image");
            if (main) ui.Button("Ver composição no Jogo", () => ViewTab(true), "game");
        }
        string target = camera.S("follow");
        if (CameraGroup(ui, "Acompanhamento", scene.Item("entities", target).S("name", target == "$player" ? "Jogador" : "Nenhum")))
        {
            PropertyRow(ui, obj, camera, "camera", "follow");
            if (target != "")
            {
                PropertyRow(ui, obj, camera, "camera", "offset");
                PropertyRow(ui, obj, camera, "camera", "smoothing");
            }
        }
    }

    void CameraTools(Rows ui, JsonObject obj)
    {
        bool pinned = cameraVisible && pinnedCamera == obj.S("id");
        var s = ui.Surface;
        int x = ui.Indent, right = ui.End - 48;
        int w = obj.B("locked") ? right - x : (right - x - 3) / 2;
        s.Button("Olhar", new(x, ui.Y + 1, w, 21), "Olhar pela câmera",
            ui.Enabled ? () => LookThrough(obj) : null, symbol: "camera");
        if (!obj.B("locked"))
            s.Button("Alinhar", new(x + w + 3, ui.Y + 1, w, 21), "Alinhar câmera à vista",
                ui.Enabled ? () => AlignSceneCamera(obj) : null, symbol: "target");
        s.IconButton(pinned ? "lock" : "unlock", new(right + 3, ui.Y + 1, 21, 21),
            pinned ? "Soltar prévia" : "Fixar prévia",
            ui.Enabled ? () =>
            {
                ViewTab(false);
                if (!cameraVisible && pinnedCamera == obj.S("id")) TogglePreviewCamera();
                else PinCamera(obj);
            } : null, pinned, true);
        s.IconButton("eye", new(right + 27, ui.Y + 1, 21, 21),
            cameraVisible ? "Ocultar prévia da câmera" : "Mostrar prévia da câmera",
            ui.Enabled ? () => { if (!cameraVisible) ViewTab(false); TogglePreviewCamera(); } : null, cameraVisible, true);
        ui.Y += 24;
    }

    void CameraProjection(Rows ui, JsonObject obj, JsonObject camera, Action<string, JsonNode> edit)
    {
        PropertyRow(ui, obj, camera, "camera", "projection");
        if (camera.S("projection") == "orthographic")
        {
            // O documento e o renderizador usam a altura inteira. O C# expõe a metade.
            ui.NumberAt(ui.CaptionRow("Tamanho", "Metade da altura visível em unidades do mundo · Camera.orthographicSize"),
                "Tamanho ortográfico", camera.N("size", 10) / 2, n => EditSharedField(obj, camera, "camera", "size", n * 2), .05, 5000);
        }
        else
        {
            var axes = ui.CaptionRow("Eixo do FOV", "O eixo horizontal usa a proporção do projeto. A câmera guarda o ângulo vertical.");
            int half = (axes.Width - 2) / 2;
            void Axis(bool horizontal, string label, string shortLabel)
            {
                var r = new Rectangle(axes.X + (horizontal ? half + 2 : 0), axes.Y, half, axes.Height);
                ui.Surface.Button(half >= 68 ? label : shortLabel, r, "FOV " + label.ToLowerInvariant(),
                    () => { horizontalFov = horizontal; details.Invalidate(); }, horizontalFov == horizontal);
            }
            Axis(false, "Vertical", "Vert.");
            Axis(true, "Horizontal", "Horiz.");
            double ratio = horizontalFov ? CameraAspect : 1;
            double Angle(double v) => horizontalFov ? ConvertFov(v, ratio) : v;
            ui.ScaleAt(ui.CaptionRow(ui.Split < 150 ? "FOV (°)" : "Campo de visão (°)", "Campo de visão em graus"),
                "Campo de visão", Angle(camera.N("fov", 48)),
                Angle(5), Angle(165), degrees =>
                {
                    double vertical = ratio == 1 ? degrees : ConvertFov(degrees, 1 / ratio);
                    EditSharedField(obj, camera, "camera", "fov", Math.Clamp(Math.Round(vertical, 6), 5, 165));
                });
        }
        double near = camera.N("nearClip", .01), far = camera.N("farClip", 5000);
        double lower = Math.Max(.01, near + Math.Max(.001, near * 1e-6));
        double upper = Math.Min(999999, Math.Min(far - .001, far / 1.000001));
        ui.NumberAt(ui.CaptionRow("Corte próximo"), "Corte próximo", near, value => edit("nearClip", value), .001, upper);
        ui.NumberAt(ui.CaptionRow("Corte distante"), "Corte distante", far, value => edit("farClip", value), lower, 1e6);
        if (far < lower) ui.Notice("O corte distante precisa ser maior.");
        if (near != .3 || far != 1000)
            ui.Button("Restaurar planos de corte", () => Change(() =>
            {
                camera["nearClip"] = .3;
                camera["farClip"] = 1000;
            }), "undo");
    }
}
