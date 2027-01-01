// SPDX-License-Identifier: MIT
using static System.Numerics.Vector3;
namespace Somnium.Windows;

internal sealed partial class Studio
{
    void Visual(ScatterDocument doc)
    {
        string original = project.ToJsonString();
        using (var cancelled = new ScatterEditor(project, new(project,scene,Catalog,selected), warp,
            _ => throw new Exception("A prévia não deve ser aplicada ao cancelar.")))
        {
            cancelled.StartPosition = FormStartPosition.Manual;
            cancelled.Location = new(-16000,-16000);
            cancelled.Show();
            using (cancelled.View.Snapshot()) { }
            var brush = cancelled.Document.Default with { VisibleOnly = false };
            var point = cancelled.Document.World.Trace(new(new(5,12,5),-UnitY),"hill");
            cancelled.Document.Begin(brush,false,point);
            cancelled.Document.End();
            Check(cancelled.Document.Count > 0, "Prévia antes de cancelar");
            cancelled.CancelEdit();
            Check(cancelled.DialogResult == DialogResult.Cancel && project.ToJsonString() == original && saved == 0,
                "Cancelar sem alteração ou histórico");
        }
        using var editor = new ScatterEditor(project, doc, warp, name => ApplyScatter(doc, name));
        editor.StartPosition = FormStartPosition.Manual;
        editor.Location = new(-16000,-16000);
        editor.ClientSize = new(1250,770);
        editor.Show();
        Application.DoEvents();
        var view = editor.View;
        using (view.Snapshot()) { }
        void Shot(string title)
        {
            editor.Refresh(); Application.DoEvents();
            using var bitmap = new Bitmap(editor.Width, editor.Height);
            editor.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
            using var shot = view.Snapshot();
            using var thumb = editor.Thumbnail.Snapshot();
            shot.Save("vista-" + title + ".png", ImageFormat.Png);
            if (warp && File.Exists("../gpu/vista-" + title + ".png"))
            {
                using var reference = new Bitmap("../gpu/vista-" + title + ".png");
                long total = 0;
                for (int y = 0; y < shot.Height; y++)
                    for (int x = 0; x < shot.Width; x++)
                    {
                        var a = shot.GetPixel(x,y); var b = reference.GetPixel(x,y);
                        total += Math.Abs(a.R-b.R) + Math.Abs(a.G-b.G) + Math.Abs(a.B-b.B);
                    }
                double mean = total / (3d * shot.Width * shot.Height);
                Check(mean < 2, "Quadros divergentes em " + title);
                Console.WriteLine($"GPU × WARP   ·   {title}   ·   erro médio RGB {mean:F4} / 255");
            }
            using var g = Graphics.FromImage(bitmap);
            var offset = view.PointToScreen(Point.Empty);
            var preview = editor.Thumbnail.PointToScreen(Point.Empty);
            g.DrawImageUnscaled(shot, offset.X-editor.Left, offset.Y-editor.Top);
            g.DrawImageUnscaled(thumb, preview.X-editor.Left, preview.Y-editor.Top);
            bitmap.Save(title + ".png", ImageFormat.Png);
        }
        Check(view.Ready, "Prévia   " + view.Status);
        var center = new Point(view.Width/2, view.Height/2);
        Point At(float x, float z, string target = "hill")
        {
            var point = doc.World.Trace(new(new(x,20,z),-UnitY),target)!.Value.Point;
            return Point.Round(view.Project(point) ?? throw new InvalidDataException("Ponto fora do enquadramento."));
        }
        void Drag(Point a, Point b, Keys keys = Keys.None, MouseButtons button = MouseButtons.Left, bool cancel = false)
        {
            view.Begin(a,button,keys);
            view.Motion(b,keys);
            view.Finish(b,keys,cancel);
        }
        int Choice(string id) => Array.FindIndex(doc.Library.Sources,s => s.Id == id);
        int Target(string id) => Array.FindIndex(doc.Library.Targets,t => t.Id == id);
        Check(view.Brush.Source == Choice("cedar") && view.Brush.Target == "hill", "Origem e alvo da vista");
        editor.Sources.PerformClick();
        editor.Selector.Search.Text = "CRISTAL";
        Check(editor.Selector.Opened && editor.Selector.Results == 1, "Pesquisa por forma");
        editor.Selector.Key(Keys.Enter);
        Check(view.Brush.Source == Choice("rock") && !editor.Selector.Opened, "Confirmar o resultado");
        editor.Sources.PerformClick();
        editor.Selector.Search.Text = "cedro";
        editor.Selector.Key(Keys.Enter);
        editor.Targets.PerformClick();
        editor.Selector.Search.Text = "nao listado";
        Check(editor.Selector.Results == 0,"Busca sem resultados");
        editor.Selector.Key(Keys.Escape);
        Check(!editor.Selector.Opened && view.Brush.Target == "hill","Cancelar busca");
        var ground = At(6,4);
        var hit = view.Hit(ground);
        Check(hit is { Surface: "hill" } h && Math.Abs(h.Point.X - 6) < .065f && Math.Abs(h.Point.Z - 4) < .065f,
            "Projeção e interseção em perspectiva");
        var rockAt = Point.Round(view.Project(new(2.9f,1.4f,4.4f))!.Value);
        var cedarAt = Point.Round(view.Project(new(-6.3f,1.5f,-4.5f))!.Value);
        editor.Shortcut(Keys.I);
        view.Motion(rockAt,Keys.None);
        Drag(rockAt,rockAt);
        Check(view.Brush.Source == Choice("rock") && !view.Sampling,"Conta-gotas da origem");
        editor.Shortcut(Keys.T);
        view.Motion(rockAt,Keys.None);
        Drag(rockAt,rockAt);
        Check(view.Brush.Target == "rock" && !view.Sampling,"Conta-gotas da superfície");
        Drag(ground,ground,Keys.Shift|Keys.Control);
        Drag(cedarAt,cedarAt,Keys.Control);
        Check(view.Brush.Target == "hill" && view.Brush.Source == Choice("cedar") && doc.Count == 0,
            "Amostragem rápida de uma origem GLB e um terreno");
        var before = view.Project(Zero)!.Value;
        Drag(center,new(center.X+81,center.Y-14), button: MouseButtons.Middle);
        var after = view.Project(Zero)!.Value;
        Check(Math.Abs(after.X-before.X)>38, "Mover a câmera");
        editor.Shortcut(Keys.F);
        Drag(center,new(center.X-95,center.Y+40), Keys.Alt);
        Check(doc.Count==0 && At(6,4) != ground, "Orbitar sem pintar");
        view.Perspective();
        view.Wheel(center,120,Keys.None);
        Check(At(6,4) != ground, "Zoom pelo cursor");
        editor.Shortcut(Keys.F);
        var radius = view.Brush.Radius;
        view.Wheel(center,120,Keys.Control);
        Check(view.Brush.Radius > radius, "Aumentar raio com Ctrl e roda");
        editor.Shortcut(Keys.OemOpenBrackets);
        Check(Math.Abs(view.Brush.Radius-radius) <= .011f, "Atalho para o raio");
        editor.Shortcut(Keys.Q);
        Drag(center,ground);
        Check(doc.Count == 0, "Modo de navegação");
        editor.Shortcut(Keys.B); editor.Shortcut(Keys.F);
        var a = At(-4,5);
        var b = At(3,4);
        Drag(a,b,cancel:true);
        Check(doc.Count==0 && !doc.CanUndo, "Cancelar o traço ativo");
        Drag(a,b);
        var marks = doc.Marks.Select(m => m.Pose).ToArray();
        Check(doc.Count > 9 && doc.CanUndo, "Arraste preenchido");
        editor.Shortcut(Keys.Control | Keys.Z);
        Check(doc.Count == 0, "Desfazer no painel");
        editor.Shortcut(Keys.Control | Keys.Y);
        Check(doc.Marks.Select(m => m.Pose).SequenceEqual(marks), "Refazer no painel");
        Drag(At(-7,-4), At(4,-5));
        Drag(At(6,2.8f), At(8,4));
        Check(doc.Marks.All(m => m.Anchor.Point.Y > -.0201f), "Evitar a malha de água");
        Check(doc.Marks.All(m => m.Entity["mesh"].S("asset") == "tree" && m.Entity["behavior"] == null),
            "Pintura só com GLB estático");
        view.Motion(At(6.6f,-4.55f), Keys.None);
        Shot("editor");
        Check(view.Batches < doc.Count,"Instâncias em lote");
        editor.Sources.SelectedIndex = Choice("rock");
        var stamp = doc.Marks[0];
        var sample = Point.Round(view.Project(stamp.Pose.Position + stamp.Pose.Scale.Y * .8f * stamp.Anchor.Normal)!.Value);
        Drag(sample,sample,Keys.Control);
        Check(view.Brush.Source==Choice("cedar"), "Recuperar a origem de uma cópia pintada");
        editor.Shortcut(Keys.E);
        view.Motion(a,Keys.None);
        Shot("borracha");
        int count = doc.Count;
        Drag(a,b);
        Check(doc.Count < count && doc.Preview.Item("entities","cedar") != null,"Apagar sem alterar a origem");
        editor.Shortcut(Keys.Control|Keys.Z);
        editor.Shortcut(Keys.B);
        Drag(a,b,Keys.Shift);
        Check(doc.Count < count, "Borracha temporária");
        editor.Shortcut(Keys.Control|Keys.Z);
        Check(doc.Count == count, "Restaurar dois traços de borracha");
        editor.Sources.SelectedIndex = Choice("rock");
        editor.ScaleFrom.Value = .60m; editor.ScaleTo.Value = 1.20m;
        editor.Gap.Value = .49m; editor.Amount.Value = 4; editor.Radius.Value = 1.06m;
        editor.TurnFrom.Value = -60; editor.TurnTo.Value = 60;
        editor.HeightOffset.Value = -.18m; editor.Seed.Value = 620;
        editor.AlignSlope.PerformClick();
        editor.ReadSettings();
        Check(view.Brush is { Amount: 4, Seed: 620, Align: false, TurnFrom: -60 }, "Controles de variação");
        Drag(At(5,-3.9f), At(7.5f,-4.5f));
        Check(doc.Count > count && doc.Marks.Any(m => m.Source == Choice("rock")), "Misturar duas origens");
        count = doc.Count;
        editor.EraseType.PerformClick();
        Drag(a,b,Keys.Shift);
        Check(doc.Count == count && view.Brush.EraseType,"Filtrar a borracha na vista");
        editor.Ground.PerformClick(); editor.AlignSlope.PerformClick();
        Check(view.Brush is { Align: true, Ground: false }, "Alternar alinhamento e apoio");
        editor.Ground.PerformClick(); editor.EraseType.PerformClick();
        editor.Shortcut(Keys.NumPad7); editor.Shortcut(Keys.F);
        Check(view.Orthographic && view.Hit(At(6,4))?.Surface=="hill", "Interseção ortográfica");
        editor.Sources.SelectedIndex = doc.Library.Sources.Length - 1;
        editor.HeightOffset.Value = -.16m;
        editor.ScaleFrom.Value = .33m; editor.ScaleTo.Value = .81m;
        editor.Amount.Value = 6; editor.Gap.Value = .62m;
        editor.ReadSettings();
        Drag(At(-8,3.5f),At(-5,5));
        Drag(At(0,-3.6f),At(-2,-3.3f));
        view.Motion(At(6.8f,-3.9f),Keys.None);
        Shot("topo");
        editor.Targets.SelectedIndex = Target("rock");
        using (view.Snapshot()) { }
        Check(view.Hit(center)?.Surface == "rock", "Superfície de uma malha primitiva");
        editor.Targets.SelectedIndex = Target("cedar");
        using (view.Snapshot()) { }
        Check(view.Hit(center)?.Surface == "cedar", "Interseção real do modelo GLB");
        editor.Amount.Value = 1; editor.Slope.Value = 180; editor.ReadSettings();
        Drag(center,center);
        Check(doc.Marks[^1].Anchor.Surface == "cedar","Pintar diretamente no GLB");
        editor.Shortcut(Keys.Control|Keys.Z);
        editor.Targets.SelectedIndex = Target("hill");
        view.Perspective();
        editor.Shortcut(Keys.G);
        Check(view.Grid,"Atalho da grade");
        editor.Shortcut(Keys.P);
        Shot("limpa");
        Check(view.Clean,"Conferir cena sem sobreposições");
        editor.Shortcut(Keys.P); editor.Shortcut(Keys.G);
        editor.ClientSize = new(967,576);
        Shot("compacta");
        Check(project.ToJsonString() == original && saved == 0,"Nenhuma alteração antes de aplicar");
        var draft = doc.Build(project,"Ensaio");
        using (var service = new NativeSession())
        {
            Run("validar", async () => { await service.ValidateAsync(draft.Draft); });
            WaitForImport();
        }
        Run("aplicar",editor.Confirm);
        WaitForImport();
        Check(saved == 1 && selected == doc.GroupId && editor.DialogResult == DialogResult.OK,"Aplicar com um único histórico");
        Check(scene.A("entities").Count == doc.Preview.A("entities").Count+1,"Quantidade de entidades e grupo");
        var parent = scene.Item("entities",doc.GroupId)!;
        var world = SceneData.Transform(parent);
        var expected = new List<object>();
        foreach (var mark in doc.Marks)
        {
            var item = scene.Item("entities",mark.Entity.S("id"))!;
            var basis = SceneData.Transform(item) * world;
            Check(item.S("parent") == doc.GroupId && Distance(basis.Translation,mark.Pose.Position)<.00002f,
                "Posição relativa ao grupo");
            Check(item["collider"] == null && item["behavior"] == null && item["animator"] == null &&
                item["controller"] == null && item["components"] == null && item["sound"] == null &&
                !item.B("locked") && item.B("active") && item.S("tag") == "", "Apenas componentes visuais");
            expected.Add(new { name = item.S("name"), shape = item["mesh"].S("shape"), matrix = new[]
            {
                basis.M11,basis.M12,basis.M13,basis.M14, basis.M21,basis.M22,basis.M23,basis.M24,
                basis.M31,basis.M32,basis.M33,basis.M34, basis.M41,basis.M42,basis.M43,basis.M44
            }});
        }
        Check(scene.Item("entities","cedar")!["behavior"] != null &&
            scene.Item("entities","cedar")!["collider"] != null, "Origem intacta no projeto final");
        File.WriteAllText("pintura.somnium",project.ToJsonString());
        File.WriteAllText("resultado.json",JsonSerializer.Serialize(new { group = doc.GroupId, marks = expected }));
        using var game = new NativeSession { SaveDirectory = null };
        Run("comprovar em jogo", async () =>
        {
            await game.StartAsync(Read("pintura.somnium"), doc.SceneId);
            await game.TickAsync(12, new GameInput());
        });
        WaitForImport();
        var played = game.Scene.Objects("entities").Where(e => e.S("parent") == doc.GroupId).ToArray();
        Check(played.Length == doc.Count,"Objetos do grupo presentes na simulação após reabrir o projeto");
        Check(played.All(e => Distance(SceneData.Vec(e["rotation"]), SceneData.Vec(
            scene.Item("entities",e.S("id"))!["rotation"])) < .0001f), "A rotação do script de origem não dirige as cópias");
        using var host = new Panel { Size = new(870,530) };
        using var renderer = new SceneRenderer(host.Handle,host.Width,host.Height,Path.Combine(Root,"Shaders"),warp);
        List<string> warnings = [];
        renderer.Warning += message => warnings.Add(message);
        renderer.Render(project,game.Scene,game.State.N("time"));
        Check(warnings.Count == 0 && renderer.TriangleCount > 9000 && renderer.ColorBatches < doc.Count,
            "Desenho do jogo com malhas compartilhadas   " + string.Join(" ", warnings));
        using var frame = renderer.Capture();
        frame.Save("jogo.png",ImageFormat.Png);
    }
}
