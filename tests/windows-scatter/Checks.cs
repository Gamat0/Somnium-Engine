// SPDX-License-Identifier: MIT
using static System.Numerics.Vector3;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    int checks;
    JsonObject Catalog = new();
    JsonObject? ActiveEntity => scene.Item("entities", selected);
    void PickEntity(string id) => selected = id;
    void FocusSelection() { }
    void Check(bool ok, string title)
    {
        if (!ok) throw new InvalidOperationException(title);
        checks++;
    }
    void Refuse(Action test, string label)
    {
        try { test(); }
        catch (InvalidDataException) { checks++; return; }
        throw new InvalidOperationException("Aceitou " + label);
    }

    static JsonArray V(Vector3 p) => new(p.X,p.Y,p.Z);
    static byte[] Tree()
    {
        List<Vector3> points = [];
        List<ModelingFace> faces = [];
        void Add(string shape, float width, float height, float baseY, int color, float twist)
        {
            var piece = ModelingShapes.Make(shape, new(width, height, width), 8, color);
            int start = points.Count;
            var rotation = Matrix4x4.CreateRotationY(twist);
            points.AddRange(piece.Points.Select(p => Transform(p,rotation) + UnitY * (baseY + .5f * height)));
            foreach (var face in piece.Faces)
                faces.Add(new(face.Loop.Select(i => i + start).ToArray(), face.Rgb));
        }
        Add("cylinder", .13f, .75f, -.1f, 0x936144, .3f);
        Add("cone", .92f,.89f, .36f, 0x225647, 0);
        Add("cone", .73f,.79f, .76f, 0x337860, .3f);
        Add("cone", .53f,.70f, 1.08f, 0x50a477, .5f);
        return ModelingFiles.Encode(new(points.ToArray(), faces.ToArray()));
    }

    void Sample()
    {
        scene["mode"] = "3D"; scene["ambient"] = "#d2e2fa"; scene["power"] = 1.23f;
        scene["background"] = "#253846";
        var camera = scene.Item("entities", scene.S("camera"))!;
        camera["position"] = V(new(13,18,22));
        camera["rotation"] = V(new(-35,30,0));
        camera["camera"]!["projection"] = "perspective";
        JsonObject Item(string id, string title, Vector3 position)
        {
            var entity = Catalog["entity"]!.DeepClone().AsObject();
            entity["id"] = id; entity["name"] = title;
            entity["position"] = V(position);
            scene.A("entities").Add(entity);
            return entity;
        }
        JsonObject Part(string id) => Catalog["defaults"]![id]!.DeepClone().AsObject();
        JsonObject Mesh(string id, string title, Vector3 point, string shape, Vector3 scale, string color)
        {
            var entity = Item(id,title,point);
            entity["scale"] = V(scale);
            var mesh = Part("mesh");
            mesh["shape"] = shape;
            mesh["color"] = color;
            entity["mesh"] = mesh;
            return entity;
        }
        var sun = Item("sun", "Sol", new(6,8,-2));
        var light = Part("light"); light["type"] = "sun";
        light["power"] = 2.8f; light["shadows"] = true;
        sun["light"] = light;
        var floor = Mesh("hill", "Vale do Sol", Zero, "terrain", new(20,1,15), "#447357");
        var terrain = Part("terrain");
        terrain["height"] = 1.45f; terrain["detail"] = 64; terrain["color"] = "#cfb678";
        var heights = new JsonArray();
        for (int j = 0; j <= 32; ++j)
            for (int i = 0; i <= 32; ++i)
            {
                float x = i / 32f, z = j / 32f;
                float bed = z - .51f - .1f * MathF.Sin(x*7);
                heights.Add(.21f + .13f*MathF.Cos(x*8+z*10) + .06f*MathF.Sin(x*17-z*2) +
                    .48f*(x*x+z*z) - 1.32f*MathF.Exp(-bed*bed*145));
            }
        terrain["heights"] = heights;
        floor["terrain"] = terrain;
        var lake = Mesh("water", "Rio", new(0,-.08f,0), "box", new(19.96f,.12f,14.96f), "#2f96ad");
        lake["mesh"]!["roughness"] = .18f;
        var rock = Mesh("rock", "Pedra", new(2.9f,1.4f,4.4f), "crystal", new(.8f,1.55f,.8f), "#c78a60");
        rock["rotation"] = new JsonArray(0,28,0);
        var sceneTree = Mesh("cedar", "Cedro", new(-6.3f,.68f,-4.5f), "model", One, "#ffffff");
        void AddFile(string id, byte[] bytes)
        {
            project.A("assets").Add(new AssetPayload("model",id+".glb","data:model/gltf-binary;base64,"+
                Convert.ToBase64String(bytes)).Object(id,id+".glb"));
        }
        AddFile("tree", Tree());
        AddFile("animated", new GlbFixture().Strip().Bytes());
        sceneTree["mesh"]!["asset"] = "tree";
        sceneTree["collider"] = Part("collider"); sceneTree["tag"] = "jogador";
        sceneTree["behavior"] = Part("behavior"); sceneTree["locked"] = true; sceneTree["renderLayer"] = 2;
        var animated = Mesh("animated", "Faixa animada", new(34,0,-40), "model", One, "#ffffff");
        animated["mesh"]!["asset"] = "animated";
        var hidden = Mesh("hidden", "Oculto", Zero, "box", new(150,150,150), "#ff0000");
        hidden["active"] = false;
        selected = "cedar";
    }

    void Tests()
    {
        string path = Path.GetFullPath("../d3d12/Library");
        Catalog = Read(Path.Combine(path, "catalog.json"));
        project = Read(Path.Combine(path, "flat.somnium"));
        scene = project.Objects("scenes").First();
        Directory.SetCurrentDirectory(Directory.CreateDirectory(warp ? "warp" : "gpu").FullName);
        Sample();
        GeometryChecks();
        BrushChecks();
        var doc = new ScatterDocument(project, scene, Catalog, selected);
        Check(doc.Library.Sources[doc.Default.Source].Id == "cedar" && doc.Default.Target == "hill", "Escolhas iniciais");
        Check(doc.Library.Originals.SetEquals(["hill", "water", "rock", "cedar"]), "Objetos estáticos visíveis");
        Visual(doc);
        Console.WriteLine($"Pincel   ·   {(warp ? "WARP" : "GPU")}   ·   {checks} verificações");
    }
}
