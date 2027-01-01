// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    void VerifyVisibleFaces(Action<bool, string> check)
    {
        var sections = expanded.ToArray();
        try
        {
            LoadProject(Read(Library("prism.somnium")));
            string material = CurrentMaterial!.S("id");
            JsonObject Surface() => project.Item("materials", material)!;
            bool HasControl()
            {
                details.Offset = 0;
                using var bmp = new Bitmap(details.Width, details.Height);
                details.DrawToBitmap(bmp, details.ClientRectangle);
                return details.Targets.Count(t => t.Tip == FaceChoiceTip && t.Click != null) == 1;
            }
            expanded.Add("surface");
            check(HasControl(), "O Inspetor do material oferece uma única escolha de faces");
            var ids = scene.Objects("entities").Where(o => !o.B("locked") && SupportsMaterial(o["mesh"]))
                .Take(2).Select(o => o.S("id")).ToArray();
            JsonObject[] Objects() => ids.Select(key => scene.Item("entities", key)!).ToArray();
            bool Faces(string? mode) => Objects().All(o => mode == null
                ? !o["mesh"]!.AsObject().ContainsKey("cullFace")
                : o["mesh"].S("cullFace") == mode);
            foreach (var o in Objects())
            {
                var mesh = o["mesh"]!.AsObject();
                mesh.Remove("material"); mesh.Remove("cullFace");
            }
            expanded.Add("mesh");
            PickManyFromViewport(ids, false);
            check(ids.Length == 2 && HasControl(), "A malha local oferece Faces visíveis mesmo em projetos anteriores");
            int history = undo.Count;
            SetMeshFaces(Objects(), "none");
            SetMeshFaces(Objects(), "none");
            check(undo.Count == history + 1 && Faces("none"), "Um único passo para mostrar os dois lados em várias malhas");
            History(false);
            check(Faces(null) && SelectedIds.SequenceEqual(ids), "Desfazer recupera o modo automático e a seleção múltipla");
            History(true);
            check(Faces("none"), "Refazer recupera ambas as faces");
            SetMeshFaces(Objects(), null);
            check(Faces(null), "Automáticas remove a opção local em vez de gravar null");
            ApplyMaterial(material);
            SetSurface(Surface(), "cullFace", "front");
            SetMeshFaces(Objects(), "none");
            check(Faces("front") && !HasControl(), "Um material compartilhado controla as faces de todas as malhas vinculadas");
            SetSurface(Surface(), "cullFace", null);
            check(Faces(null) && !Surface().ContainsKey("cullFace"), "Restaurar Automáticas atualiza os vínculos");
            History(false);
            check(Faces("front") && Surface().S("cullFace") == "front", "Desfazer restaura o modo do material e das instâncias");

            // O Piso do menu é um cubo achatado. Exercitar a vista Cena com o
            // objeto selecionado também verifica o passe da máscara de seleção.
            LoadProject(Read(Library("space.somnium")));
            ViewTab(false);
            PickEntity("");
            CreateEntity("ground");
            var floor = scene.Item("entities", selected)!;
            expanded.Add("mesh");
            check(floor["mesh"].S("shape") == "box" && floor["mesh"]!["cullFace"] == null && HasControl(),
                "Piso novo da Cena 3D oferece Faces visíveis em Automáticas");
            lens = new JsonObject
            {
                ["camera"] = new JsonObject { ["projection"] = "perspective", ["fov"] = 60, ["nearClip"] = .03 },
                ["position"] = floor["position"]!.DeepClone(), ["rotation"] = Coordinates(new(0, 14, 0))
            };
            var renderer = gpu!;
            bool CountsAsHit() => renderer.Pick(renderer.Width / 2, renderer.Height / 2, true) == floor.S("id");
            DrawFrame();
            using var inside = renderer.Capture();
            check(renderer.SelectedId == floor.S("id") && !CountsAsHit(),
                "O interior do Piso selecionado não intercepta o raio da vista Cena");
            WindowShot("editor-piso-interior");
            SetMeshFaces([floor], "none");
            DrawFrame();
            using var both = renderer.Capture();
            int x = inside.Width / 3, y = inside.Height * 2 / 3;
            check(CountsAsHit() && inside.GetPixel(x, y) != both.GetPixel(x, y),
                "Ambas revela a parede interna do Piso e permite selecioná-la");
            SetMeshFaces([floor], null);
            DrawFrame();
            using var restored = renderer.Capture();
            check(!CountsAsHit() && restored.GetPixel(x, y) == inside.GetPixel(x, y),
                "Automáticas oculta novamente o verso sem reabrir a cena");
            lens["position"] = Coordinates(new(0, 4, 4));
            lens["rotation"] = Coordinates(new(-45, 0, 0));
            DrawFrame();
            check(CountsAsHit(), "A face superior do Piso continua selecionável por fora");
            WindowShot("editor-piso-exterior");
        }
        finally { expanded.Clear(); expanded.UnionWith(sections); }
    }
}
