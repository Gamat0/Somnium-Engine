// SPDX-License-Identifier: MIT
namespace Somnium.Editor;

// O build do editor gera os dois catálogos com a própria VM. Cada entrada
// define apenas diferenças sobre os valores padrão do formato .somnium.
internal static class Catalog
{
    // Altera apenas novas câmeras. Os arquivos antigos continuam usando os planos gravados.
    public static object NewCamera(bool flat) => new
    {
        projection = flat ? "orthographic" : "perspective", fov = 60, size = 10, nearClip = 0.3, farClip = 1000
    };

    public static Dictionary<string, object> For(bool flat, string[] shapes)
    {
        var catalog = new Dictionary<string, object>
        {
            ["empty"] = new { },
            ["ground"] = new
            {
                position = new[] { 0, -0.25, 0 }, scale = new[] { 12, 0.5, 12 },
                mesh = new { shape = "box", color = "#8497aa" }, collider = new { }
            },
            ["camera"] = new
            {
                camera = NewCamera(flat),
                position = flat ? new[] { 0, 0, 20 } : new[] { 0, 7, 12 },
                rotation = new[] { flat ? 0 : -30, 0, 0 }
            },
            ["light"] = new { light = new { }, position = flat ? new[] { 0, 0, 3 } : new[] { 0, 4, 0 } },
            ["global2d"] = new { light = new { type = "global2d", color = "#ffffff", power = 1, range = 0, shadows = false } },
            ["spot2d"] = new { light = new { type = "spot2d", color = "#ffffff", power = 1, range = 5, innerRadius = 0, outerAngle2D = 360, innerAngle2D = 360, falloff2D = 0.5, shadows = false } },
            ["particles"] = new { particles = new { } },
            ["tiles"] = new { tiles = new { } },
            ["sound"] = new { sound = new { } },
            ["player"] = new
            {
                tag = "player",
                position = flat ? new[] { 0, 0, 1 } : new[] { 0, 1, 0 },
                scale = new[] { 1, flat ? 1 : 1.7, 1 },
                mesh = new { shape = flat ? "circle" : "capsule", color = "#ffc079" },
                controller = new { mode = flat ? "top" : "walk" },
                collider = new { type = "dynamic", shape = flat ? "sphere" : "box", gravity = flat ? 0 : 1 }
            }
        };
        foreach (var shape in shapes)
        {
            var color = shape switch
            {
                "sprite" or "model" => "#ffffff",
                "terrain" => "#79b48e",
                _ => flat ? "#60c3f9" : "#719def"
            };
            var mesh = new { shape, color, unlit = flat };
            catalog[shape] = shape switch
            {
                "text" => new { mesh, scale = new[] { 4, 1, 1 } },
                "terrain" => new { mesh, scale = new[] { 12, 3, 12 }, terrain = new { } },
                _ => new { mesh }
            };
        }
        foreach (var type in new[] { "button", "bar", "label", "image" })
        {
            var text = type switch { "bar" => "75", "button" => "Jogar", _ => "Pontos  {score}" };
            var ui = new { type, text, x = 50, y = 50 };
            var click = new { when = "click", action = "message", value = "Olá!", once = false, test = "", target = "" };
            catalog[type] = type == "button" ? new { ui, rules = new[] { click } } : new { ui };
        }
        return catalog;
    }
}
