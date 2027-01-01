// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    static void Stroke(LandscapeData model, LandscapeTool tool, Point start, Point? end = null)
    {
        model.Begin(tool, start);
        model.End(end ?? start);
    }

    void LandscapeChecks()
    {
        TerrainGeneratorChecks();
        TerrainWindowChecks();
        int offset = assertions;
        LoadModel("flat");
        var map = AddBox("Mapa", Vector3.Zero);
        map.Remove("mesh");
        map["tiles"] = new JsonObject { ["cell"] = 1, ["solid"] = false, ["data"] = new JsonObject() };
        string original = map.ToJsonString();
        using (var editor = new LandscapeEditor(map, false, warp))
        {
            var data = editor.Document;
            Stroke(data, LandscapeTool.Line, new(-3, -3), new(3, -3));
            Check(data.Tiles.Count == 7 && data.Tiles.ContainsKey(new(-3, -3)), "Linha com coordenadas negativas");
            Stroke(data, LandscapeTool.Fill, Point.Empty);
            Check(data.Tiles.Count == 7 && data.Notice != "", "Recusar inundação sem contorno");
            Stroke(data, LandscapeTool.Brush, new(3, -3), new(3, 3));
            Stroke(data, LandscapeTool.Brush, new(-3, -3), new(-3, 3));
            Stroke(data, LandscapeTool.Line, new(-3, 3), new(3, 3));
            data.BrushColor = "#7cc5ab";
            Stroke(data, LandscapeTool.Fill, Point.Empty);
            Check(data.Tiles.Count == 49 && data.Tiles[Point.Empty] == data.BrushColor, "Preencher dentro do contorno");
            data.BrushColor = "#dba372";
            Stroke(data, LandscapeTool.Fill, Point.Empty);
            Check(data.Tiles.Values.Count(c => c == data.BrushColor) == 25, "Cores contíguas");
            Stroke(data, LandscapeTool.Erase, Point.Empty);
            Check(!data.Tiles.ContainsKey(Point.Empty), "Borracha");
            data.History(false);
            Check(data.Tiles.Count == 49, "Desfazer");
            data.History(true);
            Check(data.Tiles.Count == 48, "Refazer");
            Stroke(data, LandscapeTool.Sample, new(3, 3));
            Check(data.BrushColor == "#6594d5", "Amostra de cor");
            Stroke(data, LandscapeTool.Rectangle, new(4, -3), new(8, 3));
            Check(data.Tiles.Count == 83, "Retângulo de blocos");
            data.Begin(LandscapeTool.Erase, new(5, 0));
            data.Continue(new(6, 0));
            data.Cancel();
            Check(data.Tiles.Count == 83 && data.Tiles.ContainsKey(new(5, 0)), "Cancelar traço");
            Stroke(data, LandscapeTool.Rectangle, new(1, 1), new(280, 140));
            Check(data.Tiles.Count == 83 && data.Notice != "", "Limite de blocos");
            Check(!data.Valid(new(100000, 0)) && data.Valid(new(-99999, 0)), "Limites de coordenadas");
            data.Configure(.6f, true, data.Height, data.Bottom, data.Top);
            Check(data.Solid && data.Cell == .6f, "Escala e colisão");
            Check(map.ToJsonString() == original, "Documento isolado");
            editor.Choose(LandscapeTool.Brush);
            Photograph(editor, "mapa");
            editor.Commit(map);
            Check(new LandscapeData(map, false).Tiles.Count == 83, "Reabrir tiles.data");
            Check(map["tiles"]!["data"]!["-3,-3"] != null, "Chave no formato do projeto");
            SaveShot("mapa-cena");
            Check(gpu!.Pick(view.Width / 2 + 34, view.Height / 2, true) == "Mapa", "Picking de bloco");
            File.WriteAllText("mapa.json", map["tiles"]!.ToJsonString());
        }
        map["rotation"] = Coordinates(new(0, 0, 90));
        Check(!new LandscapeData(map, false).CanCollide, "Restringir colisão rotacionada");
        map["rotation"] = Coordinates(Vector3.Zero);
        map["parent"] = "Pai";
        Check(!new LandscapeData(map, false).CanCollide, "Restringir colisão no filho");
        LoadModel("space");
        var obj = AddBox("Morro", Vector3.Zero, scale: new(12, 3, 12));
        obj["mesh"]!["shape"] = "terrain";
        obj["mesh"]!["color"] = "#6ca36b";
        obj["mesh"]!["unlit"] = false;
        obj["terrain"] = new JsonObject { ["seed"] = 4, ["detail"] = 48, ["height"] = 1, ["color"] = "#efdbaf" };
        original = obj.ToJsonString();
        using (var editor = new LandscapeEditor(obj, true, warp))
        {
            var data = editor.Document;
            var p = new Point(24, 24);
            var old = data.At(24, 24);
            data.Strength = 1;
            Stroke(data, LandscapeTool.Raise, p);
            Check(Math.Abs(data.At(24, 24) - old - .1f) < .0001f, "Elevar");
            Check(data.Elevation.Length == 2401 && data.At(0, 0) == Geometry.TerrainSample(-.5f, -.5f, data.Seed, null), "Resolução e limites do pincel");
            data.History(false);
            Check(data.At(24, 24) == old && !data.Changed, "Voltar ao relevo original");
            data.History(true);
            Check(data.At(24, 24) > old && data.Changed, "Refazer escultura");
            Stroke(data, LandscapeTool.Lower, p);
            Check(Math.Abs(data.At(24, 24) - old) < .0001f, "Rebaixar");
            Stroke(data, LandscapeTool.Level, new(15, 16));
            Check(data.Level == data.At(15, 16), "Amostra de altura");
            Stroke(data, LandscapeTool.Flatten, p);
            Check(Math.Abs(data.At(24, 24) - data.Level) < 1e-6f, "Nivelamento");
            float previous = data.At(24, 24);
            Stroke(data, LandscapeTool.Smooth, p);
            Check(data.At(24, 24) != previous, "Suavização");
            Stroke(data, LandscapeTool.Restore, p);
            Check(Math.Abs(data.At(24, 24) - old) < 1e-6f, "Restaurar pelo seed");
            data.Clear(true);
            Check(data.Elevation.All(f => f == 0), "Plano");
            data.Clear();
            Check(data.Result()["heights"] == null, "Regeneração volta a usar a semente");
            data.Radius = 6;
            data.Strength = .65f;
            Stroke(data, LandscapeTool.Raise, new(12, 12), new(35, 17));
            Stroke(data, LandscapeTool.Lower, new(22, 27), new(32, 33));
            data.Configure(data.Cell, false, 1.2f, "#579464", "#efdbaf");
            Check(obj.ToJsonString() == original, "Relevo isolado");
            Photograph(editor, "terreno");
            editor.Commit(obj);
            var loaded = new LandscapeData(obj, true);
            Check(loaded.Elevation.Zip(data.Elevation, (a, b) => Math.Abs(a - b)).Max() < 1e-5f, "Reabrir terreno");
            Check(loaded.Height == 1.2f && loaded.Bottom == "#579464", "Salvar cor e altura");
            var lowerDetail = obj.DeepClone().AsObject();
            lowerDetail["terrain"]!["detail"] = 8;
            var changedColor = new LandscapeData(lowerDetail, true);
            changedColor.Configure(changedColor.Cell, false, 2, "#222222", "#bbbbbb");
            Check(changedColor.Result()["heights"]!.AsArray().Count == 2401, "Não descartar amostras ao alterar cor ou altura");
            var samples = Geometry.TerrainSamples(obj["terrain"]!["heights"]);
            var mesh = Geometry.Terrain(data.Detail, data.Seed, data.Height, Vector3.Zero, Vector3.One, samples);
            Check(mesh.Vertices.Length == data.Side * data.Side, "Malha esculpida");
            Check(mesh.Vertices.All(v => Math.Abs(v.Normal.Length() - 1) < .001f), "Normais unitárias");
            Check(Math.Abs(mesh.Vertices[12 + (data.Detail - 12) * data.Side].Position.Y - data.At(12, 12) * data.Height) < .0001f, "Ordem dos eixos X e Z");
            var coarse = Geometry.Terrain(8, data.Seed, data.Height, Vector3.Zero, Vector3.One, samples);
            Check(Math.Abs(coarse.Vertices[2 + 6 * 9].Position.Y - data.At(12, 12) * data.Height) < .0001f, "Mudar detalhe da malha");
            Check(Geometry.TerrainSamples(new JsonArray(1, 2, 3)) == null, "Mapa pequeno inválido");
            Check(Geometry.TerrainSamples(new JsonArray(1, 2, 3, 4, 5, 6, 7, 8, 9, 10)) == null, "Mapa não quadrado");
            File.WriteAllText("terreno.json", obj["terrain"]!.ToJsonString());
            File.WriteAllText("vertices.json", JsonSerializer.Serialize(mesh.Vertices.Select(v =>
                new[] { v.Position.X, v.Position.Y, v.Position.Z })));
            PickFromViewport("Morro", false);
            FocusSelection();
            SaveShot("terreno-cena");
            using var before = gpu!.Capture();
            var heights = obj["terrain"]!["heights"]!.AsArray();
            for (int i = 0; i < heights.Count; i++) heights[i] = 0;
            DrawFrame();
            using var after = gpu.Capture();
            int different = 0;
            for (int y = 0; y < view.Height; y += 8)
                for (int x = 0; x < view.Width; x += 8)
                    if (before.GetPixel(x, y) != after.GetPixel(x, y)) different++;
            Check(different > 10, "Atualizar cache ao alterar valores de altura");
        }
        Console.WriteLine($"{assertions - offset} verificações de pintura e escultura");
    }

    void Photograph(LandscapeEditor editor, string name)
    {
        editor.StartPosition = FormStartPosition.Manual;
        editor.Location = new Point(-16000, -16000);
        editor.Show();
        Application.DoEvents();
        editor.Canvas.Fit();
        var sample = new Point(2, 2);
        Check(editor.Canvas.CellAt(Point.Round(editor.Canvas.ScreenAt(sample.X, sample.Y))) == sample, "Projeção de célula");
        var p = Point.Round(editor.Canvas.ScreenAt(sample.X, sample.Y));
        var q = Point.Round(editor.Canvas.ScreenAt(sample.X + 1, sample.Y + 1));
        void Pointer(string name, Point at)
        {
            var method = typeof(LandscapeCanvas).GetMethod(name,
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            method.Invoke(editor.Canvas, [new MouseEventArgs(MouseButtons.Right, 1, at.X, at.Y, 0)]);
        }
        var original = editor.Document.Result().ToJsonString();
        Pointer("OnMouseDown", p);
        Pointer("OnMouseMove", q);
        Pointer("OnMouseUp", q);
        Check(!editor.Document.InStroke && editor.Document.Result().ToJsonString() != original, "Pincel da janela");
        editor.Document.History(false);
        Check(editor.Document.Result().ToJsonString() == original, "Desfazer o gesto da janela");
        editor.Canvas.CancelStroke();
        editor.Refresh();
        using var image = new Bitmap(editor.Width, editor.Height);
        editor.DrawToBitmap(image, new Rectangle(Point.Empty, image.Size));
        if (editor.Preview is { } preview)
        {
            using var shot = preview.Snapshot();
            shot.Save(name + "-3d.png", ImageFormat.Png);
            // DrawToBitmap não captura a swap chain. Inclua a leitura real da GPU.
            using var g = Graphics.FromImage(image);
            var origin = preview.PointToScreen(Point.Empty);
            g.DrawImageUnscaled(shot, origin.X - editor.Left, origin.Y - editor.Top);
        }
        image.Save(name + ".png", ImageFormat.Png);
        editor.Hide();
    }
}
