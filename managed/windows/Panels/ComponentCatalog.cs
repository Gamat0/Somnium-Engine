// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    // A busca rápida e a paleta compartilham as mesmas ações e restrições.
    sealed record ComponentOption(string Id, string Group, string Title, string Alias, string Icon,
        string Keywords, Action Run, string? Block = null, int Order = 0)
    {
        internal string FullName => Group + "   /   " + Title + (Alias == "" ? "" : "   ·   " + Alias);
        internal bool AllowsFavorite => Id != "paste";
        internal bool Matches(string query) => SearchMatch(FullName + " " + Keywords,
            query.Replace("UnityEngine.", "", StringComparison.OrdinalIgnoreCase));
    }

    static string ComponentSymbol(string key) => key switch
    {
        "rules" or "logic" => "link",
        "controller" => "game",
        "tiles" or "terrain" => "grid",
        "agent" => "target",
        "stateMachine" => "animation",
        "lodGroup" => "layers",
        "rigidbody" => "cube",
        "components" => "script",
        _ => key
    };
    static string ColliderSymbol(string shape) => shape switch
    {
        "sphere" => "collider-sphere",
        "capsule" => "collider-capsule",
        _ => "collider"
    };
    static void DrawComponentSymbol(Sheet sheet, string icon, int x, int y, int size, Color? tint = null)
    {
        if (icon is not ("collider-sphere" or "collider-capsule")) { sheet.Icon(icon, x, y, size, tint); return; }
        var g = sheet.G;
        var state = g.Save();
        try
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(x, y); g.ScaleTransform(size / 16f, size / 16f);
            var paint = tint == Chrome.Quiet ? Chrome.Quiet : Color.FromArgb(140, 213, 142);
            using var pen = new Pen(paint, 1.1f);
            using var brush = new SolidBrush(paint);
            if (icon == "collider-sphere") g.DrawEllipse(pen, 2, 2, 12, 12);
            else
            {
                g.DrawArc(pen, 3.5f, 1.5f, 9, 9, 180, 180);
                g.DrawArc(pen, 3.5f, 5.5f, 9, 9, 0, 180);
                g.DrawLine(pen, 3.5f, 6, 3.5f, 10); g.DrawLine(pen, 12.5f, 6, 12.5f, 10);
            }
            float radius = icon == "collider-sphere" ? 6 : 4.5f;
            foreach (int sign in new[] { -1, 1 }) g.FillEllipse(brush, 6.5f + sign * radius, 6.5f, 3, 3);
        }
        finally { g.Restore(state); }
    }
    static string ComponentGroup(string key, bool flat) => key switch
    {
        "agent" => "Navegação",
        "collider" or "controller" or "rigidbody" => flat ? "Física 2D" : "Física 3D",
        "light" or "camera" or "mesh" or "lodGroup" => "Renderização",
        "animator" or "stateMachine" => "Animação",
        "particles" => "Efeitos",
        "terrain" or "tiles" => "Cenário",
        "ui" => "Interface",
        "sound" => "Áudio",
        "components" => "C#",
        _ => "Lógica"
    };
    static string ComponentKeywords(string key) => key switch
    {
        "mesh" => "rendering render graphics mesh filter malha geometria",
        "camera" => "rendering projeção vista",
        "light" => "rendering iluminação luz",
        "collider" => "physics colisor colisão gatilho trigger sensor",
        "rigidbody" => "physics corpo rígido gravidade massa dinâmica velocidade",
        "controller" => "physics controle movimento personagem jogador",
        "agent" => "navigation inteligência artificial IA caminho",
        "animator" or "stateMachine" => "animation clipe estado",
        "particles" => "effects efeito emissor",
        "tiles" => "blocos mapa tiles grid",
        "terrain" => "landscape terreno",
        "ui" => "ui canvas HUD interface",
        "sound" => "audio som volume mixer",
        "rules" or "logic" => "eventos lógica",
        "components" => "scripts código programação comportamento",
        _ => ""
    };

    List<ComponentOption> AvailableComponents(JsonObject entity)
    {
        var list = new List<ComponentOption>();
        var targets = SelectedObjects.ToArray();
        bool flat = scene.S("mode") == "2D";
        bool rootOnly = targets.Any(t => t.S("parent") != "");
        bool Missing(string kind) => targets.Any(t => !t.ContainsKey(kind));
        void Add(string id, string key, string title, string alias, Action action, string terms = "",
            string? icon = null, string? block = null)
        {
            if (rootOnly && key is "collider" or "controller" or "rigidbody" or "agent")
                block = "A física exige objetos na raiz da cena.";
            list.Add(new(id, ComponentGroup(key, flat), title, alias, icon ?? ComponentSymbol(key),
                ComponentKeywords(key) + " " + terms, action, block));
        }

        if (componentData != null)
            list.Add(new("paste", "Área de transferência", "Colar " + componentData.Label, "", "duplicate", "paste", () => RequestPaste(entity)));
        if (Missing("mesh"))
            Add("sprite", "mesh", "Sprite", "SpriteRenderer", () => AddComponent("mesh", "sprite"), "imagem 2d", "image");
        if (targets.Any(o => o["collider"].S("type") != "dynamic"))
            Add("rigidbody", "rigidbody", "Corpo dinâmico", flat ? "Rigidbody2D" : "Rigidbody", MakeDynamic,
                block: targets.Any(e => e["collider"]?["triangleMesh"] != null) ? PhysicsMesh.StaticOnly : null);
        if (Missing("collider"))
        {
            if (!flat)
            {
                var owners = targets.Where(e => e["collider"] == null).ToArray();
                Add("collider-mesh", "collider", "Malha estática", "MeshCollider", () => BakeColliders(owners),
                    "modelo GLB triângulos", "mesh", owners.All(PhysicsMesh.Available) ? null :
                    "Escolha uma forma 3D ou modelo GLB na raiz e sem terreno sólido.");
            }
            foreach (string shape in new[] { "box", "capsule", "sphere" })
            {
                string title = shape == "box" ? "Caixa" : shape == "capsule" ? "Cápsula" : flat ? "Círculo" : "Esfera";
                Add("collider-" + shape, "collider", title, ColliderName(flat, shape), () => AddComponent("collider", shape), icon: ColliderSymbol(shape));
            }
        }
        // Os tipos abaixo configuram o componente original em uma só etapa de desfazer.
        if (Missing("ui"))
        {
            foreach (var (value, title, alias) in new[] { ("button", "Botão", "Button"), ("image", "Imagem", "Image"),
                ("bar", "Barra", "Progress bar"), ("label", "Texto", "Text") })
                Add("ui-" + value, "ui", title, alias, () => AddComponent("ui", variant: value), icon: value == "image" ? "image" : "ui");
        }
        if (Missing("light"))
        {
            foreach (var (value, title, alias) in new[] { ("sun", "Luz direcional", "Directional Light"),
                ("spot", "Refletor", "Spot Light"), ("ambient", "Luz ambiente", "Ambient Light") })
                Add("light-" + value, "light", title, alias, () => AddComponent("light", variant: value));
        }
        foreach (var (key, _) in Catalog["defaults"]!.AsObject())
        {
            if (key is "script" or "behavior" or "collider" || !Missing(key)) continue;
            var title = key switch { "light" => "Luz pontual", "controller" => "Controle de personagem", _ => TitleOf(key) };
            Add(key, key, title, key == "light" ? "Point Light" : ComponentAlias(key), () => AddComponent(key));
        }
        if (scene.Objects("entities").Any(child => child.S("parent") == entity.S("id")))
            Add("lodGroup", "lodGroup", TitleOf("lodGroup") + "…", "LODGroup", OpenLevels);
        if (entity["stateMachine"] == null)
            Add("stateMachine", "stateMachine", TitleOf("stateMachine") + "…", ComponentAlias("stateMachine"), OpenStateMachine);
        if (entity["logic"] == null) Add("logic", "logic", TitleOf("logic") + "…", ComponentAlias("logic"), OpenLogic);
        Add("new-script", "components", "Novo script…", "New script", NewScript, icon: "plus");
        Add("templates", "components", "Modelos de componente…", "", OpenComponentTemplates, "templates");
        bool full = targets.Any(o => o.A("components").Count >= 64);
        foreach (var file in project.Objects("scripts"))
        {
            string id = file.S("id");
            var info = scriptTypes.GetValueOrDefault(id)?["component"];
            string group = "C#", title = file.S("name"), alias = "";
            if (info?["menu"] != null)
            {
                var path = info.S("menu").Split('/', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
                if (path.Length == 0) continue;
                if (path.Length > 1) group = string.Join(" / ", path[..^1]);
                if (group == "Scripts C#") group = "C#";
                title = path[^1]; alias = file.S("name");
            }
            string? reason = full ? "O limite é de 64 scripts por objeto." :
                targets.Any(o => ViolatesUnique(o, id)) ? "Este componente já existe na seleção." : null;
            list.Add(new("script/" + project.S("id") + "/" + id, group, title, alias, "script",
                "C# " + ComponentKeywords("components") + " " + info.S("menu"), () => AttachScript(file), reason, (int)info.N("order")));
        }
        return list;
    }
    List<(string name, Action run)> ComponentChoices(JsonObject e) =>
        AvailableComponents(e).Where(c => c.Block == null).Select(c => (c.FullName, c.Run)).ToList();

    void ComponentMenu()
    {
        if (!CanEdit) return;
        if (ActiveEntity is not JsonObject target) { Log("Selecione um objeto na hierarquia."); return; }
        var chooser = new ComponentPalette(this, target);
        chooser.FormClosed += (_, _) =>
        {
            if (chooser.Choice is not ComponentOption command || IsDisposed || !CanEdit || ActiveEntity != target) return;
            BeginInvoke(() =>
            {
                if (!CanEdit || ActiveEntity != target || IsDisposed) return;
                try { command.Run(); }
                catch (Exception ex) { Failure(ex); }
            });
        };
        chooser.Show(this);
    }
}
