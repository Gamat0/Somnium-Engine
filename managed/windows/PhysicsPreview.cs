// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

// Use uma lista positiva de campos. O processo da simulação recebe posições,
// física, agentes e câmeras, sem Lua, C#, extensões, recursos ou regras do projeto.
internal sealed class PhysicsPreview : IDisposable
{
    readonly NativeSession runtime;
    readonly GameInput input = new();
    readonly string selected;
    readonly List<(JsonObject Simulated, JsonObject Visual)> moving = [];
    readonly List<Vector3> points = [];
    readonly JsonObject? track;
    public JsonObject Scene { get; }
    public JsonArray? BodyMotion => runtime.BodyMotion;
    public IReadOnlyList<Vector3> Trail => points;
    public int Contacts => Math.Max(0, (int)runtime.State.N("score"));
    public int Frame => (int)runtime.State.N("frame");
    public double Time => runtime.State.N("time");
    public GameInput Controls => input;
    public bool Ready { get; private set; }

    public PhysicsPreview(JsonObject scene, string id, string? runtimeDir = null)
    {
        selected = id;
        Scene = scene.DeepClone().AsObject();
        track = Scene.Item("entities", id);
        runtime = new NativeSession(runtimeDir) { Muted = true, TrackAngularVelocity = true };
    }
    public static JsonObject Payload(JsonObject project, JsonObject scene, string selected)
    {
        static JsonObject Include(JsonObject obj, params string[] keys)
        {
            var copy = new JsonObject();
            foreach (var key in keys)
                if (obj[key] is { } v) copy[key] = v.DeepClone();
            return copy;
        }
        var payload = Include(project, "format", "name", "id", "updated", "template", "translations", "input",
            "volume", "shadows", "width", "height", "goal", "author", "version");
        var world = Include(scene, "id", "name", "mode", "background", "ambient", "power", "fog", "camera", "deferredMoves2D", "initialTriggers3D");
        // Como no Player, a prévia conserva o modo do passo sem enviar o histórico de importações.
        if (project.Objects("unityImports").Any(batch =>
            batch.A("scenes").Any(id => id?.ToString() == scene.S("id"))))
            world[scene.S("mode") == "2D" ? "deferredMoves2D" : "initialTriggers3D"] = true;
        foreach (var key in PhysicsScene.Fields)
            if (scene[key] is { } value) world[key] = value.DeepClone();
        var entities = new JsonArray();
        foreach (var source in scene.Objects("entities"))
        {
            var entity = Include(source, "id", "name", "tag", "active", "locked", "parent", "position", "rotation",
                "scale", "camera", "collider", "agent", "controller", "tiles");
            // Sem o relevo o simulador enxergava apenas a primitiva auxiliar,
            // inclusive sobre buracos. A cor é obrigatória no esquema do terreno.
            if (source["terrain"] is JsonObject terrain && terrain.B("solid") && scene.S("mode") == "3D")
                entity["terrain"] = Include(terrain, "solid", "seed", "height", "detail", "color", "holes", "heights");
            entity["prefab"] = "";
            // O contador reflete os pares reais registrados em native/physics.cpp.
            if (source.S("id") == selected)
                entity["rules"] = new JsonArray(
                    new RuleEntry("enter", "", "add", "", "1", false).Write(),
                    new RuleEntry("exit", "", "add", "", "-1", false).Write());
            entities.Add(entity);
        }
        world["entities"] = entities;
        payload["scenes"] = new JsonArray(world);
        payload["start"] = scene.S("id");
        payload["cover"] = "";
        foreach (string key in new[] { "assets", "scripts", "materials", "prefabs" }) payload[key] = new JsonArray();
        return payload;
    }
    public async Task StartAsync(JsonObject project)
    {
        var payload = Payload(project, Scene, selected);
        await runtime.StartAsync(payload, Scene.S("id"));
        var objects = runtime.Scene.Objects("entities").ToDictionary(o => o.S("id"));
        foreach (var obj in Scene.Objects("entities"))
        {
            if (obj["agent"] == null && obj["camera"] == null && obj["controller"] == null &&
                (obj["collider"] == null || obj["collider"].S("type") == "static")) continue;
            moving.Add((objects[obj.S("id")], obj));
        }
        Capture();
        Ready = true;
    }
    public async Task StepAsync(int steps)
    {
        if (!Ready || steps is < 1 or > 600) throw new InvalidOperationException("Inicie a simulação antes de avançar.");
        await runtime.TickAsync(steps, input);
        Capture();
    }
    void Capture()
    {
        var angular = runtime.State["angularVelocity"] as JsonObject;
        foreach (var (source, target) in moving)
        {
            void Copy(string field)
            {
                if (SceneData.Vec(target[field]) != SceneData.Vec(source[field]))
                    target[field] = source[field]!.DeepClone();
            }
            Copy("position");
            Copy("rotation");
            Copy("scale");
            // Só a cópia visual recebe o vetor físico do último passo do lote.
            if (angular != null && target["collider"] is JsonObject body &&
                angular.Remove(source.S("id"), out var velocity))
                body["angularVelocity"] = velocity;
        }
        if (track == null) return;
        var location = SceneData.Vec(track["position"]);
        if (points.Count > 0 && Vector3.DistanceSquared(points[^1], location) < 1e-8f) return;
        points.Add(location);
        if (points.Count > 4096) points.RemoveRange(0, 512);
    }
    public void Dispose()
    {
        Ready = false;
        runtime.Dispose();
    }
}
