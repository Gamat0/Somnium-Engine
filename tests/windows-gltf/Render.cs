// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

public sealed partial class SceneRenderer
{
    internal (Geometry Geometry, DrawData Draw) InspectImported(string id)
    {
        var draw = pickable.Single(item => item.Id == id).Draw;
        return (geometries[draw.Mesh], draw);
    }
}

internal sealed partial class Studio
{
    void Render(string resource)
    {
        using var panel = new Panel { Size = new(768, 420) };
        using var renderer = new SceneRenderer(panel.Handle, panel.Width, panel.Height,
            Path.Combine(AppContext.BaseDirectory, "Shaders"), warp);
        renderer.ShowSky = false;
        renderer.ShowGrid = false;
        var warnings = new List<string>();
        renderer.Warning += warnings.Add;
        JsonObject Banner(string clip, float x) => new()
        {
            ["id"] = clip, ["active"] = true, ["position"] = new JsonArray(x, 0, 0),
            ["mesh"] = new JsonObject { ["shape"] = "model", ["asset"] = resource, ["clip"] = clip }
        };
        var sample = new JsonObject
        {
            ["camera"] = "visor", ["ambient"] = "#bed9ff", ["background"] = "#192331", ["power"] = 1.2f,
            ["entities"] = new JsonArray(
                new JsonObject { ["id"] = "visor", ["position"] = new JsonArray(0,0,10),
                    ["camera"] = new JsonObject { ["projection"] = "orthographic", ["size"] = 3.8 } },
                new JsonObject { ["id"] = "luz", ["position"] = new JsonArray(-1, 2, 3),
                    ["light"] = new JsonObject { ["type"] = "sun", ["color"] = "#fff3de", ["power"] = 3.4f } },
                Banner("Vento", -1.6f), Banner("Retorno", 1.6f))
        };
        void Frame(float t, string filename)
        {
            renderer.Render(project, sample, t, null);
            Check(warnings.Count == 0, string.Join(Environment.NewLine, warnings));
            using var image = renderer.Capture();
            image.Save(filename, ImageFormat.Png);
            if (!warp || !File.Exists("../gpu/" + filename)) return;
            using var reference = new Bitmap("../gpu/" + filename);
            long sum = 0;
            for (int y = 0; y < image.Height; ++y)
                for (int x = 0; x < image.Width; ++x)
                {
                    var a = image.GetPixel(x, y);
                    var b = reference.GetPixel(x, y);
                    sum += Math.Abs(a.R-b.R) + Math.Abs(a.G-b.G) + Math.Abs(a.B-b.B);
                }
            double mean = sum / (3d * image.Width * image.Height);
            Check(mean < 2, "Divergência em " + filename);
            Console.WriteLine($"GPU × WARP   ·   {filename}   ·   erro médio RGB {mean:F4} / 255");
        }

        Frame(.36f, "vento.png");
        var (cloth, draw) = renderer.InspectImported("Vento");
        var ids = draw.VelocityGravity;
        Check((draw.Flags & DrawFlags.DetailMaps) != 0 && draw.Texture > 0, "Material com mapas de detalhes");
        var maps = new float[] { draw.Texture, ids.X, ids.Y, ids.Z, ids.W };
        Check(maps.All(n => n > 0) && maps.Distinct().Count() == 5, "Cinco mapas enviados à GPU");
        Check(draw.EndColor.X == .65f && draw.EndColor.Y == .45f, "Escala da normal e intensidade de oclusão");
        Check(cloth.Vertices.Length == 5917 && cloth.Vertices[2958].UV == new Vector2(.5f, .5f), "UVs preservadas");
        foreach (var clip in new[] { "Vento", "Retorno" })
        {
            var points = renderer.InspectImported(clip).Geometry.Vertices;
            File.WriteAllText(clip + ".json", JsonSerializer.Serialize(points.Select(v =>
                new[] { v.Position.X, v.Position.Y, v.Position.Z })));
        }
        var end = cloth.Vertices[^1].Position;
        Frame(1.12f, "movimento.png");
        Check(Vector3.Distance(end, renderer.InspectImported("Vento").Geometry.Vertices[^1].Position) > .1f,
            "Movimento do tecido convertido");
    }
}
