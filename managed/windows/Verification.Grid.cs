// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    void VerifyGrid(Action<bool, string> check)
    {
        if (test == null) throw new InvalidOperationException("Use um perfil de verificação isolado.");
        var priorKeys = shortcuts;
        try
        {
            LoadProject(Read(Library("flat.somnium")));
            ViewTab(false);
            shortcuts = new ShortcutMap { Unity = true };
            string Add(Vector3 point, string parent = "", bool locked = false)
            {
                string id = Id();
                var node = Catalog["entity"]!.DeepClone().AsObject();
                node["id"] = id; node["name"] = "Grade"; node["position"] = Coordinates(point);
                node["parent"] = parent; node["locked"] = locked; node["active"] = true;
                scene.A("entities").Add(node);
                return id;
            }
            JsonObject Item(string id) => scene.Item("entities", id)!;
            Vector3 World(string id) => (SceneData.Transform(Item(id)) * ParentWorld(Item(id))).Translation;
            bool Key(Keys keys) => EditorKeys(new KeyEventArgs(keys));
            static bool Near(Vector3 a, Vector3 b) => Vector3.Distance(a, b) < 1e-4f;
            var root = Add(new(.3f, -.6f, .7f));
            Item(root)["rotation"] = Coordinates(new(0, 0, 90));
            Item(root)["scale"] = Coordinates(new(2, 3, 1));
            var child = Add(new(.3f, .24f, -.2f), root);
            var second = Add(new(-1.5f, 2.25f, 1.7f));
            var locked = Add(new(.3f, .4f, .5f), locked: true);
            RefreshEditor(); PickEntity(child);
            var original = project.ToJsonString();
            var before = World(child);
            int count = undo.Count;
            AlignToGrid(GridAxes.X | GridAxes.Z);
            check(Near(World(child), new(0, before.Y, 1)) && undo.Count == count + 1 &&
                Near(World(root), new(.3f, -.6f, .7f)), "Grade XZ em espaço mundial sob pai girado e não uniforme");
            var aligned = project.ToJsonString();
            AlignToGrid(GridAxes.X | GridAxes.Z);
            check(project.ToJsonString() == aligned && undo.Count == count + 1, "Realinhar não acumula resíduos nem histórico");
            History(false);
            check(project.ToJsonString() == original && selected == child, "Desfazer restaura a pose local e a seleção");
            History(true);
            check(project.ToJsonString() == aligned, "Refazer recupera a posição alinhada");
            History(false);
            PickManyFromViewport([child, root, second, locked], false);
            var local = Item(child)["position"]!.ToJsonString();
            count = undo.Count;
            check(Key(Keys.Control | Keys.Oem5) && Near(World(root), new(0, -1, 1)) &&
                Near(World(second), new(-2, 2, 2)) && Near(World(locked), new(.3f, .4f, .5f)) &&
                Item(child)["position"]!.ToJsonString() == local && Near(World(child) - before, new(-.3f, -.4f, .3f)) &&
                undo.Count == count + 1, "Ctrl+barra invertida alinha as raízes uma vez e ignora o bloqueio");
            History(false);
            check(project.ToJsonString() == original && selection.SequenceEqual([child, root, second, locked]),
                "Uma ação de desfazer restaura todos os membros e a ordem da seleção");
            centerMode = false;
            var gap = World(second) - World(root);
            AlignToGrid(GridAxes.Y, true);
            check(Near(World(second) - World(root), gap) && Near(World(root), new(.3f, -.425f, .7f)),
                "Grupo mantém distâncias e não usa o objeto bloqueado como pivô");
            History(false);
            centerMode = true;
            PickEntity(locked);
            count = undo.Count;
            AlignToGrid(GridAxes.All);
            check(undo.Count == count && project.ToJsonString() == original, "Seleção bloqueada não cria histórico");
            PickEntity(root); DrawFrame();
            using (var dialog = new GridDialog(this))
            {
                dialog.StartPosition = FormStartPosition.Manual;
                dialog.Location = new Point(-16000, -16000);
                dialog.Show(this);
                using var image = new Bitmap(dialog.Width, dialog.Height);
                dialog.DrawToBitmap(image, new Rectangle(Point.Empty, dialog.Size));
                image.Save(Path.Combine(test, "editor-grade.png"), ImageFormat.Png);
                foreach (var box in dialog.Controls.OfType<CheckBox>()) box.Checked = box.Text == "X";
                dialog.Controls.OfType<ComboBox>().Single().SelectedIndex = 2;
                dialog.Controls.OfType<Button>().Single(x => x.Text == "Alinhar seleção").PerformClick();
                dialog.Apply(this);
                check(snapEnabled && absoluteSnap && Near(World(root), new(0, -.6f, .7f)),
                    "Painel aplica a grade absoluta e alinha somente X");
            }
            History(false);
            view.Focus(); DrawFrame();
            snapUnit = 1;
            dragStart = new(view.Width / 2, view.Height / 2);
            BeginTransform(DragKind.Move, 0, Vector2.UnitX);
            unitsPerPixel = .01f; dragScreenDirection = Vector2.UnitX;
            dragPoint = new(dragStart.X + 130, dragStart.Y);
            count = undo.Count;
            TransformSelection(dragPoint, Keys.None);
            check(Near(World(root), new(2, -.6f, .7f)), "I07 • 0,3 + 1,3 resulta em 2 na grade absoluta");
            Key(Keys.Control | Keys.ControlKey);
            check(Near(World(root), new(1.6f, -.6f, .7f)), "Ctrl suspende o encaixe sem mover o ponteiro");
            check(Key(Keys.Escape) && project.ToJsonString() == original && undo.Count == count,
                "Esc cancela o arraste sem arredondar o documento");
            check(Key(Keys.Oem5) && !snapEnabled, "Atalho Unity alterna o encaixe");
            BeginTransform(DragKind.Move, 0, Vector2.UnitX);
            unitsPerPixel = .01f; dragScreenDirection = Vector2.UnitX;
            TransformSelection(dragPoint, Keys.Control);
            EndEditDrag();
            check(Near(World(root), new(1.3f, -.6f, .7f)) && undo.Count == count + 1,
                "I07 • Ctrl temporário soma 1 à posição inicial");
            History(false);
            localAxes = snapEnabled = absoluteSnap = true;
            DrawFrame();
            BeginTransform(DragKind.Move, 0, Vector2.UnitX);
            unitsPerPixel = .01f; dragScreenDirection = Vector2.UnitX;
            TransformSelection(dragPoint, Keys.None);
            EndEditDrag();
            check(Near(World(root), new(.3f, .4f, .7f)), "I07 • eixo local girado usa incremento e mantém o desvio inicial");
            History(false);
            search.Focus();
            check(!Key(Keys.Control | Keys.Oem5) && project.ToJsonString() == original, "Digitar na busca não alinha a seleção");
            view.Focus();
            ResetViewport();
            var a = Add(new(-1.5f, 0, 0));
            var b = Add(new(1.5f, 0, 0));
            foreach (var id in new[] { a, b })
                Item(id)["mesh"] = new JsonObject { ["shape"] = "plane", ["color"] = "#ffffff", ["opacity"] = 1 };
            RefreshEditor(); PickEntity(a); DrawFrame();
            Point Pixel(Vector3 point) => Point.Round(gpu!.ScreenPoint(point)!.Value);
            dragStart = Pixel(new(-1, .5f, 0));
            var destination = Pixel(new(1, .5f, 0));
            original = project.ToJsonString();
            count = undo.Count;
            check(Key(Keys.V) && UsingVertices, "I08 • V ativa o encaixe temporário");
            BeginVertexDrag(dragStart, false);
            TransformSelection(destination, Keys.None);
            check(vertexTo != null && Near(World(a), new(.5f, 0, 0)), "I08 • vértice a vértice sem colisor");
            TransformSelection(new(-250, -250), Keys.None);
            EndEditDrag();
            ViewportKeyUp(Keys.V);
            check(!UsingVertices && project.ToJsonString() == original && count == undo.Count,
                "I08 • sair do destino não salta para a origem nem cria histórico");
            check(Key(Keys.Shift | Keys.V) && UsingVertices, "I08 • Shift+V mantém o modo");
            BeginVertexDrag(dragStart, true);
            TransformSelection(destination, Keys.Shift);
            EndEditDrag();
            check(Near(World(a), new(1, .5f, 0)) && undo.Count == count + 1, "I08 • Shift posiciona o pivô no vértice");
            History(false);
            check(Key(Keys.Shift | Keys.V) && !UsingVertices && project.ToJsonString() == original,
                "I08 • desfazer e sair do encaixe de vértices");
            view.Focus(); DrawFrame();
            BeginTransform(DragKind.Move, 0, Vector2.UnitX);
            view.Capture = true;
            TransformSelection(new(dragStart.X + 42, dragStart.Y), Keys.None);
            check(transformed && view.Capture, "Arraste capturado inicia uma prévia");
            view.Capture = false;
            check(viewportDrag == DragKind.None && project.ToJsonString() == original && undo.Count == count,
                "Perda de captura cancela a prévia sem gravar alterações");
            var tinyParent = Add(new(.6f, 0, 0));
            Item(tinyParent)["scale"] = Coordinates(new(.01f, 1, 1));
            var far = Add(new(999999, 0, 0), tinyParent);
            RefreshEditor(); PickManyFromViewport([a, far], false);
            count = undo.Count;
            original = project.ToJsonString();
            AlignToGrid(GridAxes.X);
            check(undo.Count == count && project.ToJsonString() == original,
                "Um destino local inválido impede a alteração parcial do grupo");
            view.Focus(); ViewTab(true);
            check(Key(Keys.Control | Keys.Oem5) && project.ToJsonString() == original, "Prévia do jogo preserva a cena");
        }
        finally { shortcuts = priorKeys; EndEditDrag(true); ViewTab(false); ResetViewport(); }
    }
}
