// SPDX-License-Identifier: MIT
using System.Numerics;
namespace Somnium.Windows;

internal sealed partial class Studio
{
    void CheckCanvas()
    {
        int start = assertions;
        LoadModel("flat");
        string unchanged = project.ToJsonString();
        var model = new CanvasDocument(project, scene, Catalog, "");
        Check(!model.Changed && model.Items.Count == 0, "Canvas vazio");
        model.Create("label");
        var first = model.Current;
        Check(model.Active!.Data.S("type") == "label" && model.Active.Added, "Criar texto");
        model.Field("text", "U", true);
        model.Field("text", "UI", true);
        model.Field("text", "UI de teste", true);
        model.History(false);
        Check(model.Active!.Data.S("text") == "Texto", "Desfazer digitação agrupada");
        model.History(true);
        Check(model.Active!.Data.S("text") == "UI de teste", "Refazer digitação");
        var bounds = model.Bounds(model.Active!);
        Check(Math.Abs(bounds.Left + bounds.Width / 2 - 640) < .01f, "Centro em porcentagem");
        model.Begin(Point.Empty);
        model.Drag(100, 49, 2, true, false);
        model.Finish(true);
        Check(model.Bounds(model.Active!) == bounds, "Cancelar deslocamento");
        model.Snap = true;
        model.Begin(Point.Empty);
        model.Drag(24, -7, 2, false, false);
        model.Finish();
        bounds = model.Bounds(model.Active!);
        Check(Math.Abs(bounds.Left / 8 - Math.Round(bounds.Left / 8)) < .001 &&
            Math.Abs(bounds.Top / 8 - Math.Round(bounds.Top / 8)) < .001, "Encaixe na grade do projeto");
        model.Begin(new(1, 1));
        model.Drag(42, 20, 2, true, true);
        model.Finish();
        var after = model.Bounds(model.Active!);
        Check(Math.Abs(after.Left - bounds.Left) < .01f && Math.Abs(after.Top - bounds.Top) < .01f, "Canto fixo");
        Check(Math.Abs(after.Width / after.Height - bounds.Width / bounds.Height) < .001, "Preservar proporção");
        model.Snap = false;
        model.Align(false, -1); model.Align(true, -1);
        Check(Math.Abs(model.Bounds(model.Active!).X) < .001f && Math.Abs(model.Bounds(model.Active!).Y) < .001f,
            "Alinhar ao canto da tela");
        model.Duplicate();
        var second = model.Current;
        Check(model.Items.Count == 2 && first != second && model.Active!.Data.S("text") == "UI de teste", "Duplicar");
        model.Create("bar");
        var bar = model.Current;
        Check(model.Active!.Data.S("text") == "75", "Barra inicial");
        model.Align(false, 1);
        model.SelectAll();
        model.Distribute(false);
        var xs = model.Items.Select(item => item.Data.N("x")).OrderBy(x => x).ToArray();
        Check(Math.Abs(xs[1] - (xs[0] + xs[2]) / 2) < .001, "Distribuição horizontal");
        model.Align(true, 0);
        var ys = model.Items.Select(item => item.Data.N("y")).ToArray();
        Check(Math.Abs(ys[1] - ys[2]) < .001, "Centros alinhados");
        var previous = model.Items.Select(model.Bounds).ToArray();
        model.Begin(Point.Empty); model.Drag(34, 18, 4, true, false); model.Finish();
        Check(model.Items.Select(model.Bounds).Zip(previous, (a, b) => Math.Abs(a.X - b.X - 34) < .01f &&
            Math.Abs(a.Y - b.Y - 18) < .01f).All(x => x), "Arraste do grupo");
        model.Select(second); model.Order(-1, true);
        Check(model.Items[0].Id == second, "Camada para o fundo");
        model.Select(bar);
        model.SetType("button");
        Check(model.Active!.Data.S("type") == "button", "Trocar tipo");
        model.History(false);
        Check(model.Active!.Data.S("type") == "bar", "Desfazer tipo");
        model.Create("image");
        Check(model.Active!.Data.S("asset") == "", "Imagem ainda não importada");
        model.Create("button");
        Check(model.Active!.Data.S("text") == "Jogar", "Botão inicial");
        Check(project.ToJsonString() == unchanged, "Canvas mantém o projeto intacto até Aplicar");
        var nonUi = scene.Objects("entities").ToArray();
        model.Commit(scene);
        Check(scene.Objects("entities").Take(nonUi.Length).SequenceEqual(nonUi), "Preservar os objetos sem UI");
        Check(model.Items.Select(item => item.Id).SequenceEqual(scene.Objects("entities").Where(e => e["ui"] != null)
            .Select(e => e.S("id"))), "Salvar ordem de camadas");
        File.WriteAllText("canvas.json", project.ToJsonString());
        var existing = scene.Item("entities", first)!;
        existing["tag"] = "persistir";
        var fresh = new CanvasDocument(project, scene, Catalog, first);
        fresh.Remove();
        fresh.Commit(scene);
        Check(scene.Item("entities", first) is { } clean && clean.S("tag") == "persistir" && clean["ui"] == null,
            "Retirar só o componente preservando a entidade");
        var locked = scene.Item("entities", second)!;
        locked["locked"] = true;
        var saved = locked.ToJsonString();
        var guard = new CanvasDocument(project, scene, Catalog, second);
        guard.Nudge(8, 8); guard.Remove(); guard.Field("size", 48); guard.Commit(scene);
        Check(locked.ToJsonString() == saved, "Respeitar bloqueio");
        CheckCanvasGames();
        Console.WriteLine($"{assertions - start} verificações de Canvas");
    }

    void CheckCanvasGames()
    {
        foreach (string key in new[] { "archipelago", "boreal", "doors", "orbit", "stars" })
        {
            LoadModel(key);
            string before = project.ToJsonString();
            int index = 0;
            foreach (var screen in project.Objects("scenes"))
            {
                using var editor = new CanvasEditor(project, screen, Catalog, "", warp);
                var document = editor.Document;
                Check(document.Items.Count == screen.Objects("entities").Count(e => e["ui"] != null), "Camadas de " + key);
                if (document.Items.Count == 0) document.Create("button");
                editor.StartPosition = FormStartPosition.Manual;
                editor.Location = new(-16000, -16000);
                editor.Show();
                Application.DoEvents();
                editor.Refresh();
                Check(editor.Surface.SceneVisible && editor.Surface.HasBackground, "Fundo Direct3D 12 de " + key);
                if (key == "orbit" && index == 0) CheckCanvasDrag(editor);
                if (key == "doors")
                {
                    document.Create("image");
                    Check(document.Active!.Data.S("asset") != "", "Imagem inicial disponível");
                    document.Field("x", 25);
                    editor.Surface.Cancel();
                }
                Check(document.Resolution.Width == project.N("width") && document.Resolution.Height == project.N("height"),
                    "Resolução de " + key);
                using var hud = new Bitmap(document.Resolution.Width, document.Resolution.Height);
                using (var g = Graphics.FromImage(hud)) editor.Surface.PaintInterface(g);
                int visible = 0;
                for (int y = 0; y < hud.Height; y += 5)
                    for (int x = 0; x < hud.Width; x += 5)
                        if (hud.GetPixel(x, y).A > 0) visible++;
                Check(visible > 0, "HUD renderizado em " + key);
                using var image = new Bitmap(editor.Width, editor.Height);
                editor.DrawToBitmap(image, new Rectangle(Point.Empty, image.Size));
                image.Save($"canvas-{key}-{++index}.png", ImageFormat.Png);
                editor.Hide();
            }
            Check(project.ToJsonString() == before, "Prévia de " + key + " preserva a cena");
        }
    }

    void CheckCanvasDrag(CanvasEditor editor)
    {
        var document = editor.Document;
        var surface = editor.Surface;
        var current = document.Items.First(item => item.Data.S("type") == "button");
        document.Select(current.Id);
        editor.Surface.Cancel();
        var origin = document.Bounds(current);
        var box = surface.ToScreen(origin);
        Point start = Mid(box);
        void Mouse(string name, Point p)
        {
            var method = typeof(CanvasSurface).GetMethod(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            method.Invoke(surface, [new MouseEventArgs(MouseButtons.Left, 1, p.X, p.Y, 0)]);
        }
        Mouse("OnMouseDown", start);
        Mouse("OnMouseMove", new(start.X + 36, start.Y + 18));
        Mouse("OnMouseUp", new(start.X + 36, start.Y + 18));
        Check(document.Bounds(current).X > origin.X && document.Bounds(current).Y > origin.Y, "Mover botão no Canvas");
        document.History(false);
        Check(document.Bounds(document.Active!) == origin, "Desfazer arraste de botão");
        var corner = Point.Round(new PointF(box.Right, box.Bottom));
        Mouse("OnMouseDown", corner);
        Mouse("OnMouseMove", new(corner.X + 26, corner.Y + 18));
        Mouse("OnMouseUp", new(corner.X + 26, corner.Y + 18));
        Check(document.Bounds(document.Active!).Width > origin.Width, "Redimensionar botão no Canvas");
        document.History(false);
        editor.Surface.Cancel();
    }
}
