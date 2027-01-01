// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    void TerrainWindowChecks()
    {
        LoadModel("space");
        var obj = AddBox("Serra", Vector3.Zero, scale: new(12, 3, 12));
        obj["mesh"]!["shape"] = "terrain";
        obj["mesh"]!["color"] = "#387c50";
        obj["terrain"] = new JsonObject { ["seed"] = 17, ["detail"] = 48, ["height"] = 1, ["color"] = "#dfe8ee" };
        string before = obj.ToJsonString();
        using var editor = new LandscapeEditor(obj, true, warp);
        var data = editor.Document;
        using (var cancel = new LandscapeGenerationWindow(data, warp))
        {
            cancel.SelectPreset("flat", 128);
            Check(cancel.Model.Elevation.Length == 16641 && cancel.Model.Elevation.All(h => h == 0), "Prévia plana em 129");
        }
        Check(!data.Changed && before == obj.ToJsonString(), "Cancelar a geração deixa o terreno intacto");
        using (var generator = new LandscapeGenerationWindow(data, warp))
        {
            generator.StartPosition = FormStartPosition.Manual;
            generator.Location = new Point(-16000, -16000);
            generator.Show(); Application.DoEvents();
            foreach (string preset in new[] { "hills", "dunes", "island", "mountains" })
            {
                generator.SelectPreset(preset, 64);
                Application.DoEvents();
                using var gpuImage = generator.Preview.Snapshot();
                gpuImage.Save("terreno-" + preset + ".png", ImageFormat.Png);
                Check(generator.Model.Elevation.Max() > .1f, "Prévia do gerador para " + preset);
                if (preset != "mountains") continue;
                using var shot = new Bitmap(generator.Width, generator.Height);
                generator.DrawToBitmap(shot, new Rectangle(Point.Empty, generator.Size));
                using var g = Graphics.FromImage(shot);
                var corner = generator.Preview.PointToScreen(Point.Empty);
                g.DrawImageUnscaled(gpuImage, corner.X - generator.Left, corner.Y - generator.Top);
                shot.Save("gerador.png", ImageFormat.Png);
            }
            generator.ApplyToOriginal(); generator.Hide();
        }
        Check(data.Recipe?.Preset == "mountains" && data.Detail == 64 && data.Solid && data.Changed, "Gerar montanhas sólidas");
        data.History(false);
        Check(data.Recipe == null && !data.Changed && data.Detail == 48, "Desfazer geração restaura os parâmetros antigos");
        data.History(true);
        Check(data.Detail == 64 && data.Solid && data.Elevation.Length == 4225, "Refazer geração restaura a grade");
        data.Strength = 1; data.Radius = 2;
        Stroke(data, LandscapeTool.Layer, new(12, 18));
        Stroke(data, LandscapeTool.Hole, new(30, 29));
        int gap = 30 + 29 * data.Detail;
        Check(data.Surface.Holes.Contains(gap), "Abrir passagem entre os vértices");
        int count = data.Surface.Holes.Count;
        data.History(false);
        Check(!data.Surface.Holes.Any() && data.Surface.Paint != null, "Desfazer recorte preserva a pintura");
        data.History(true);
        editor.Commit(obj);
        var reload = new LandscapeData(obj, true);
        Check(reload.Surface.Holes.Contains(gap) && reload.Surface.Paint![(12 + 18 * data.Side) * 4] == 255,
            "Reabrir o mapa de pesos e os recortes");
        var geo = Geometry.Terrain(64, data.Seed, data.Height, Vector3.Zero, Vector3.One, data.Elevation, data.Surface);
        Check(geo.Indices.Length == 6 * (64 * 64 - count), "Não enviar os triângulos dos furos");
        var tint = geo.Vertices[12 + (64 - 18) * data.Side].Color;
        Check(Vector3.Distance(new(tint.X, tint.Y, tint.Z), SceneData.Rgb(data.Surface.Layers[0])) < .001f,
            "A camada pinta exatamente o vértice escolhido");
        var neighbor = TerrainNeighbors.Create(scene, obj, 1, 0, "leste");
        obj["terrain"]!["group"] = "leste";
        scene["entities"]!.AsArray().Add(neighbor);
        var east = new LandscapeData(neighbor, true);
        Check(east.Recipe!.OffsetX == 1 && Enumerable.Range(0, 65).All(i => east.At(0, i) == data.At(64, i)),
            "Conectar todos os pontos da borda de um vizinho");
        Check(east.Surface.Paint == null && east.Surface.Holes.Count == 0, "Não duplicar a pintura e os furos na expansão");
        Stroke(data, LandscapeTool.Raise, new(64, 31)); editor.Commit(obj);
        TerrainNeighbors.Align(scene, obj);
        Check(new LandscapeData(neighbor, true).At(0, 31) == data.At(64, 31), "Escultura contínua entre vizinhos");
        bool blocked = false;
        try { TerrainNeighbors.Create(scene, obj, 1, 0, "repetido"); } catch (InvalidOperationException) { blocked = true; }
        Check(blocked, "Recusar sobreposição na grade");
        var north = TerrainNeighbors.Create(scene, obj, 0, 1, "norte");
        scene["entities"]!.AsArray().Add(north);
        var diagonal = TerrainNeighbors.Create(scene, neighbor, 0, 1, "diagonal");
        scene["entities"]!.AsArray().Add(diagonal);
        var junctionHeights = obj["terrain"]!["heights"]!.AsArray();
        float previous = junctionHeights[^1]!.GetValue<float>();
        junctionHeights[^1] = .8192f;
        TerrainNeighbors.Align(scene, obj);
        Check(new LandscapeData(diagonal, true).At(0, 0) == .8192f &&
            new LandscapeData(north, true).At(64, 0) == .8192f &&
            new LandscapeData(neighbor, true).At(0, 64) == .8192f, "Sincronizar o vértice comum de quatro terrenos");
        diagonal["locked"] = true;
        junctionHeights[^1] = previous;
        TerrainNeighbors.Align(scene, obj);
        Check(new LandscapeData(diagonal, true).At(0, 0) == .8192f, "Respeitar o bloqueio na junção dos terrenos");
        File.WriteAllText("terreno-gerado.json", obj["terrain"]!.ToJsonString());
        editor.Choose(LandscapeTool.Raise);
        data.PaintElevation();
        Check(data.Surface.Paint!.Where((weight, i) => i % 4 == 2).Any(v => v > 0), "Distribuição de cores por altitude");
        Photograph(editor, "terreno-pintura");
        editor.Show(); Application.DoEvents();
        var view3d = editor.Sculpt!;
        editor.Canvas.Visible = false;
        view3d.Visible = true;
        view3d.Render();
        var center = new Point(view3d.Width / 2, view3d.Height / 2);
        var cell = view3d.FindCell(center);
        Check(cell != null, "Localizar o triângulo sob o pincel da vista 3D");
        float[] initial = (float[])data.Elevation.Clone();
        void Mouse(string method, MouseButtons buttons) =>
            typeof(LandscapePreview).GetMethod(method, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                .Invoke(view3d, [new MouseEventArgs(buttons, 1, center.X, center.Y, 0)]);
        Mouse("OnMouseDown", MouseButtons.Left);
        Mouse("OnMouseUp", MouseButtons.Left);
        Check(!data.InStroke && !data.Elevation.SequenceEqual(initial), "Esculpir diretamente sobre a prévia 3D");
        using var three = view3d.Snapshot();
        three.Save("pincel-3d.png", ImageFormat.Png);
        data.History(false);
        Check(data.Elevation.SequenceEqual(initial), "Desfazer um gesto 3D");
        editor.Hide();
    }
}
