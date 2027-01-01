// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal static partial class AuthoringChecks
{
    static async Task CheckSurfacePreview(string runtime, JsonObject project)
    {
        var scene = Copy(First(project));
        scene["entities"] = new JsonArray();
        scene["gravity"] = -10;
        var camera = Entity(scene, "Câmera");
        camera["camera"] = Default("camera");
        scene["camera"] = camera.S("id");
        var terrain = Entity(scene, "Terreno");
        terrain["position"] = new JsonArray(-8, 0, 0);
        terrain["scale"] = new JsonArray(12, 1, 12);
        terrain["collider"] = Default("collider");
        terrain["terrain"] = new JsonObject
        {
            ["solid"] = true, ["detail"] = 2, ["height"] = 2, ["seed"] = 4, ["color"] = "#acdcac",
            ["heights"] = new JsonArray(.5, .5, .5, .5, .5, .5, .5, .5, .5), ["holes"] = new JsonArray(0),
            ["paint"] = new string('A', 48), ["layers"] = new JsonArray("#aaccaa", "#ffffff", "#808080", "#000000")
        };
        var plane = Entity(scene, "Chapa");
        plane["position"] = new JsonArray(8, 0, 0);
        plane["scale"] = new JsonArray(-10, 10, 1);
        plane["rotation"] = new JsonArray(-90, 0, 0);
        plane["mesh"]!["shape"] = "plane";
        plane["collider"] = Default("collider");
        plane["collider"]!["offset"] = new JsonArray(0, 0, .25);
        plane["collider"]!["triangleMesh"] = PhysicsMesh.Bake(plane, project);
        string Drop(int x)
        {
            var sphere = Entity(scene, "Esfera");
            sphere["position"] = new JsonArray(x, 4, -3);
            var body = Default("collider");
            body["type"] = "dynamic";
            body["shape"] = "sphere";
            body["gravity"] = 1;
            body["continuous"] = true;
            sphere["collider"] = body;
            return sphere.S("id");
        }
        string fall = Drop(-11), solid = Drop(-5), mesh = Drop(8);
        var payload = First(PhysicsPreview.Payload(project, scene, mesh));
        var fieldBounds = PhysicsBounds.Read(terrain, false);
        Verify(fieldBounds.Terrain && fieldBounds.Mesh?.Triangles == 6 && fieldBounds.Focus == new Vector3(-8, 1, 0),
            "O contorno do terreno respeita a altura e os dois triângulos removidos");
        var field = Get(payload, terrain.S("id"))["terrain"]!;
        Verify(field["paint"] == null && field["layers"] == null && field.A("holes").Count == 1 &&
            field.A("heights").Count == 9, "A prévia usa a superfície física do terreno sem pintura");
        Verify(Get(payload, plane.S("id"))["mesh"] == null && Get(payload, plane.S("id"))["collider"]?["triangleMesh"] != null,
            "A geometria física independe dos modelos gráficos na prévia");
        var before = scene.ToJsonString();
        using var preview = new PhysicsPreview(scene, mesh, runtime);
        await preview.StartAsync(project);
        await preview.StepAsync(120);
        double Y(string id) => SceneData.Vec(Get(preview.Scene, id)["position"]).Y;
        Verify(Y(fall) < -5, "Abertura do terreno sem caixa fantasma");
        Near(Y(solid), 1.5, "Altura do terreno na prévia", .002);
        Near(Y(mesh), .75, "Apoio na malha girada e espelhada", .002);
        Verify(preview.Contacts == 1 && scene.ToJsonString() == before, "A cópia de simulação preserva a cena de edição");
        Console.WriteLine("OK prévia em 120 passos, superfície, buraco e malha estática espelhada");
    }

    static void CheckMeshData(PhysicsModel source)
    {
        var scene = Copy(source.Scene);
        var entity = Get(scene, source.Selected);
        entity["position"] = new JsonArray(2, 3, -4);
        entity["rotation"] = new JsonArray(24, 63, -11);
        entity["scale"] = new JsonArray(-3, .5, 2);
        entity["mesh"] = Default("mesh");
        entity["mesh"]!["shape"] = "box";
        entity["collider"] = Default("collider");
        var old = entity["collider"]!.AsObject();
        old["shape"] = "sphere";
        old["offset"] = new JsonArray(.25, -.5, .75);
        old["size"] = new JsonArray(4, 6, 8);
        old["sensor"] = true;
        var model = new PhysicsModel(scene, Catalog, source.Selected);
        model.BakeMesh(null);
        var body = model.Collider!;
        var target = model.Target!;
        var data = body["triangleMesh"]!.AsObject();
        Verify(data.A("vertices").Count == 8 && data.A("indices").Count == 36, "Cubo sem duplicação de vértices por normal e UV");
        Verify(model.Modified && model.CanUndo && old["triangleMesh"] == null, "Geração isolada no editor");
        Verify(ScriptEvents.HasNative(target, scene, "$MeshCollider") &&
            !ScriptEvents.HasNative(target, scene, "$TerrainCollider"), "Componente nativo da malha");
        var bounds = PhysicsBounds.Read(target, false);
        Verify(bounds.Mesh != null && bounds.Sensor && !bounds.Round && bounds.CapsuleAxis == -1, "Forma da malha substitui primitiva");
        Verify(bounds.Half == new Vector3(1.5f, .25f, 1), "Dimensões reais com escala negativa");
        var lines = new List<Vector3>();
        PhysicsOverlay.Wire(Pens.Red, bounds, false, (_, a, b) => { lines.Add(a); lines.Add(b); });
        Verify(lines.Count == 24, "Doze arestas externas do cubo sem as diagonais internas");
        var matrix = SceneData.Transform(target);
        var offset = Vector3.Transform(SceneData.Vec(body["offset"]), SceneData.Rotation(target));
        foreach (var p in data.A("vertices"))
        {
            var expected = Vector3.Transform(SceneData.Vec(p), matrix) + offset;
            Verify(lines.Count(x => Vector3.Distance(expected, x) < 1e-5) == 3, "Vértice da malha com centro físico sem escala");
        }
        Reject(() => model.Set(body, "type", "dynamic"), "malha dinâmica");
        Reject(() => model.Set(body, "type", "kinematic"), "malha cinemática");
        Reject(() => model.Set(body, "shape", "capsule"), "troca de forma com malha ativa");
        Reject(() => model.Axis("size", 0, 2), "troca de tamanho com malha ativa");
        Reject(model.AddAgent, "agente em malha estática");
        model.Drag(1, Vector3.Zero, bounds.Half, Vector3.UnitX, false);
        Verify(JsonNode.DeepEquals(body["size"], old["size"]), "Sem alça falsa de tamanho");
        model.Drag(0, SceneData.Vec(body["offset"]), bounds.Half, Vector3.UnitX, false);
        Near(Vector3.Distance(PhysicsBounds.Read(target, false).Focus, bounds.Focus + Vector3.UnitX), 0, "Mover malha em XY", 1e-4);
        model.History(false);
        model.BakeMesh(null);
        model.History(false);
        Verify(JsonNode.DeepEquals(model.Collider, old) && !model.CanUndo, "Regerar sem mudança não cria histórico");
        model.History(true);
        Verify(JsonNode.DeepEquals(model.Collider!["triangleMesh"], data), "Refazer malha completa");
        var reopened = JsonNode.Parse(model.Scene.ToJsonString())!.AsObject();
        Verify(JsonNode.DeepEquals(Get(reopened, source.Selected)["collider"]?["triangleMesh"], data), "Malha preservada ao reabrir");
        model.RemoveMesh();
        Verify(JsonNode.DeepEquals(model.Collider, old), "A forma original conserva centro, dimensões e sensor");
        model.History(false);
        Verify(JsonNode.DeepEquals(model.Collider!["triangleMesh"], data), "Desfazer remoção da malha");
        target["mesh"]!["shape"] = "torus";
        model.BakeMesh(null);
        Verify(model.Collider!["triangleMesh"].A("indices").Count == 48 * 10 * 6, "Atualizar com a geometria real do toro");
        model.History(false);
        Verify(JsonNode.DeepEquals(model.Collider!["triangleMesh"], data), "Desfazer atualização restaura a versão anterior");
        target["mesh"]!["shape"] = "model";
        Reject(() => model.BakeMesh(null), "origem GLB ausente");
        Reject(() => PhysicsMesh.BakeGlb([0, 1, 2]), "GLB incompleto");
        Verify(JsonNode.DeepEquals(model.Collider!["triangleMesh"], data) && model.CanRedo, "Falha preserva malha e histórico");
        foreach (var shape in new[] { "box", "sphere", "cylinder", "cone", "torus", "capsule", "crystal", "plane", "circle" })
        {
            target["mesh"]!["shape"] = shape;
            var baked = PhysicsMesh.Bake(target, null);
            var rendered = Geometry.Shape(shape);
            var vertices = baked.A("vertices"); var indices = baked.A("indices");
            Verify(indices.Count == rendered.Indices.Length && indices.Select((n, i) =>
                SceneData.Vec(vertices[(int)SceneData.Number(n)]) == rendered.Vertices[rendered.Indices[i]].Position).All(ok => ok),
                $"Vértices físicos idênticos ao renderizador para {shape}");
        }
        entity.Remove("collider");
        var empty = new PhysicsModel(scene, Catalog, source.Selected);
        empty.BakeMesh(null);
        Verify(empty.Collider?["triangleMesh"] != null, "Anexar à raiz sem colisor anterior");
        empty.History(false);
        Verify(empty.Collider == null && !empty.CanUndo, "Desfazer em uma ação quando não havia colisor");
        scene["mode"] = "2D";
        Reject(() => new PhysicsModel(scene, Catalog, source.Selected).BakeMesh(null), "malha 3D na cena 2D");
        scene["mode"] = "3D";
        entity["terrain"] = new JsonObject { ["solid"] = true };
        Reject(() => new PhysicsModel(scene, Catalog, source.Selected).BakeMesh(null), "malha e terreno simultâneos");
        Verify(!ScriptEvents.HasNative(entity, scene, "$TerrainCollider"), "Terreno girado não produz colisor de relevo");
        entity["rotation"] = new JsonArray(0, 0, 0);
        Verify(ScriptEvents.HasNative(entity, scene, "$TerrainCollider"), "Terreno sólido em 3D");
        Console.WriteLine("OK malhas estáticas, contorno, deslocamento, histórico, 9 geometrias, persistência e diagnóstico");
    }
}
