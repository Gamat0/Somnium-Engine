// SPDX-License-Identifier: MIT
using System.Text.Json;

namespace Somnium.Editor;

// A ponte recebe somente dados de autoria. Não carrega a DLL do jogo e
// devolve as mudanças em lote para uma única transação de desfazer/refazer.
public static class SceneTools
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private sealed record Target(string Id, string Parent, string Tag, bool Controller);
    private sealed record AddRequest(string Key, string Mode, string Camera, Target[] Targets);
    private sealed record Pivot(string Id, string Parent, bool Locked, double[] Position);
    private sealed record Selection(int Axis, Pivot[] Objects);

    public static string Run(string command, string json)
    {
        object result = command switch
        {
            "catalog" => Templates(JsonSerializer.Deserialize<string[]>(json, Json)!),
            "component" => Add(JsonSerializer.Deserialize<AddRequest>(json, Json)!),
            "align" or "distribute" => Arrange(command, JsonSerializer.Deserialize<Selection>(json, Json)!),
            _ => throw new ArgumentException("Ferramenta de cena desconhecida.")
        };
        return JsonSerializer.Serialize(result, Json);
    }

    private static object Templates(string[] shapes) => new Dictionary<string, object>
    {
        ["2D"] = Catalog.For(true, shapes),
        ["3D"] = Catalog.For(false, shapes)
    };

    private static object Add(AddRequest request)
    {
        var key = request.Key;
        var camera = request.Camera;
        var changes = new List<object>();
        foreach (var target in request.Targets)
        {
            if (target.Parent.Length > 0 && key is "controller" or "collider" or "agent")
                throw new ArgumentException("Corpos físicos precisam ficar na raiz da cena.");
            // O objeto vazio pede os padrões do componente. Alterações em
            // componentes já presentes conservam os outros campos do usuário.
            var patch = new Dictionary<string, object> { [key] = new { } };
            if (key is "controller" or "agent")
            {
                bool hasController = key == "controller" || target.Controller;
                patch["collider"] = request.Mode == "3D"
                    ? new { type = "dynamic", gravity = 1 } : new { type = "dynamic" };
                if (hasController && request.Mode == "3D") patch["controller"] = new { mode = "walk" };
                if (hasController && target.Tag.Length == 0) patch["tag"] = "player";
            }
            if (key == "camera")
            {
                patch[key] = Catalog.NewCamera(request.Mode == "2D");
                if (camera.Length == 0) camera = target.Id;
            }
            if (key == "terrain") patch["mesh"] = new { shape = "terrain" };
            changes.Add(new { target.Id, patch });
        }
        return new { camera, changes };
    }

    private static object Arrange(string command, Selection selection)
    {
        var (axis, objects) = selection;
        bool align = command == "align";
        if (axis is < 0 or > 2 || objects.Length < (align ? 2 : 3))
            throw new ArgumentException("Seleção insuficiente para organizar neste eixo.");
        if (objects.Any(o => o.Locked || o.Parent != objects[0].Parent))
            throw new ArgumentException("Selecione objetos desbloqueados com o mesmo pai.");

        // No alinhamento a referência é a última seleção. Na distribuição a
        // ordem é estável, inclusive quando dois pivôs ocupam a mesma posição.
        var sorted = objects.OrderBy(o => o.Position[axis]).ToArray();
        var first = sorted[0].Position[axis];
        var last = sorted[^1].Position[axis];
        var reference = objects[^1].Position[axis];
        var changes = new List<object>();
        for (int i = 0; i < sorted.Length; ++i)
        {
            if (!align && (i == 0 || i == sorted.Length - 1)) continue;
            var item = sorted[i];
            double value = align ? reference : first + (last - first) * i / (sorted.Length - 1);
            if (item.Position[axis] == value) continue;
            item.Position[axis] = value;
            changes.Add(new { item.Id, patch = new { item.Position } });
        }
        return new { changes };
    }
}
