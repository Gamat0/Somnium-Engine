// SPDX-License-Identifier: MIT
using System.Numerics;
using static System.Numerics.Vector3;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    int checks;
    JsonObject Catalog = new();
    JsonObject? ActiveEntity => scene.Item("entities", selected);
    void PickEntity(string id) => selected = id;
    void FocusSelection() { }
    void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException(reason);
        checks++;
    }
    void Reject(Action action, string reason)
    {
        try { action(); }
        catch (InvalidDataException) { checks++; return; }
        throw new InvalidOperationException("Aceitou " + reason);
    }
    void Near(Vector3 a, Vector3 b, string reason, float tolerance = .0001f) =>
        Check(Distance(a, b) < tolerance, reason + $" {a} ≠ {b}");
    void Curves()
    {
        for (int k = 0; k < 6; k++)
        {
            var curve = SplineCurve.Preset(k);
            var samples = new SplineSamples(curve);
            Check(samples.Length > 0, "Comprimento");
            var frames = samples.Frames;
            Check(frames.All(f => Math.Abs(f.Up.Length() - 1) < 1e-5 && Math.Abs(f.Right.Length() - 1) < 1e-5
                && Math.Abs(Dot(f.Right, f.Up)) < 1e-5 && Distance(Cross(f.Right, f.Up), f.Forward) < 1e-5), "Base ortonormal");
            for (int i = 0; i < curve.Knots.Length; i++)
                Near(samples.Knot(i).Point, curve.Knots[i].Point, "Interpolar ponto");
            var rows = samples.Distribute(21, true).ToArray();
            double step = samples.Length / (curve.Closed ? 21 : 20);
            Check(rows.Select((f, i) => Math.Abs(f.Distance - i * step)).Max() < .00001, "Espaçamento uniforme");
            foreach (bool reverse in new[] { false, true })
            {
                foreach (var row in new[] { frames[0], frames[frames.Length / 3], frames[^1] })
                {
                    var angles = row.Euler(reverse) * (MathF.PI / 180);
                    var rotation = Quaternion.CreateFromYawPitchRoll(angles.Y, angles.X, angles.Z);
                    Near(Transform(UnitZ, rotation), reverse ? -row.Forward : row.Forward, "Orientação ao longo da curva");
                    Near(Transform(UnitY, rotation), row.Up, "Inclinação de objeto");
                }
            }
            if (curve.Closed)
            {
                Near(frames[0].Point, frames[^1].Point, "Costura fechada");
                Near(frames[0].Right, frames[^1].Right, "Torção corrigida");
                Near(frames[0].Up, frames[^1].Up, "Normal fechada");
            }

            int last = curve.Segments - 1;
            var split = new SplineSamples(curve.Split(last, .37f));
            for (int i = 0; i <= 10; i++)
            {
                float t = i / 10f;
                var p = t <= .37f ? split.Cubics[last].Point(t / .37f) : split.Cubics[last + 1].Point((t - .37f) / .63f);
                Near(p, samples.Cubics[last].Point(t), "Divisão exata de Bézier");
            }

            foreach (var shape in Enum.GetValues<SplineShape>())
                foreach (bool caps in new[] { true, false })
                {
                    var model = curve with { Shape = shape, Caps = caps };
                    var mesh = new SplineMesh(model).Geometry;
                    Check(mesh.Indices.All(i => i >= 0 && i < mesh.Vertices.Length), "Índices");
                    Check(mesh.Vertices.All(v => Math.Abs(v.Normal.Length() - 1) < 1e-5f &&
                        float.IsFinite(v.UV.LengthSquared()) && float.IsFinite(v.Position.LengthSquared())), "Normais e UV");
                    int stride = shape == SplineShape.Tube ? model.Sides + 1 : shape == SplineShape.Ribbon ? 2 : 16;
                    int end = (frames.Length - 1) * stride;
                    Check(Math.Abs(mesh.Vertices[end].UV.Y - samples.Length / model.Repeat) < .0001, "UV longitudinal");
                    if (shape == SplineShape.Tube)
                    {
                        Near(mesh.Vertices[0].Position, mesh.Vertices[model.Sides].Position, "Costura do tubo");
                        Check(mesh.Vertices[0].UV.X == 0 && mesh.Vertices[model.Sides].UV.X == 1, "U do tubo");
                    }
                    if (model.Closed) Near(mesh.Vertices[0].Position, mesh.Vertices[end].Position, "Costura do modelo circular");
                    if (k == 1)
                    {
                        bool winding = true;
                        for (int i = 0; i < mesh.Indices.Length; i += 3)
                        {
                            var a = mesh.Vertices[mesh.Indices[i]];
                            var b = mesh.Vertices[mesh.Indices[i + 1]];
                            var c = mesh.Vertices[mesh.Indices[i + 2]];
                            winding &= Dot(Cross(b.Position - a.Position, c.Position - a.Position), a.Normal) > 0;
                        }
                        Check(winding, "Ordem externa dos triângulos " + shape);
                    }
                    var encoded = SplineFile.Encode(model);
                    var glb = JsonNode.Parse(encoded.AsSpan(20, BitConverter.ToInt32(encoded, 12)))!;
                    bool solid = shape != SplineShape.Ribbon && (curve.Closed || caps);
                    Check(glb["materials"]![0]!["doubleSided"]!.GetValue<bool>() == !solid, "Faces da curva " + shape);
                    var restored = SplineFile.Decode(encoded)!;
                    Check(restored.Knots.SequenceEqual(model.Knots) && (restored with { Knots = model.Knots }) == model,
                        "Parâmetros reabertos pelo GLB");
                }
        }

        var line = SplineCurve.Preset(1);
        var document = new SplineDocument(line);
        Reject(() => new SplineMesh(line with { Closed = true }), "fechar só dois pontos");
        Reject(() => new SplineMesh(line with { Width = float.NaN }), "dimensão inválida");
        Reject(() => new SplineMesh(line with { Knots = [line.Knots[0], line.Knots[0]] }), "pontos coincidentes");
        document.Select(0, SplinePart.Outgoing);
        document.Apply(s => s.Mode(SplineMode.Mirrored));
        document.Begin();
        for (int i = 0; i <= 12; ++i)
            document.Preview(s => s.Move(s.Position + i * UnitY / 10));
        document.End();
        Near(document.Current.Knot.Out, new(10f / 3, 1.2f, 0), "Arraste absoluto sem acúmulo");
        Near(document.Current.Knot.In, -document.Current.Knot.Out, "Tangentes espelhadas");
        document.History(false);
        Check(document.Current.Knot.Out.Y == 0 && document.CanRedo, "Histórico por gesto");
        document.History(true);
        var old = document.Current;
        document.Begin(); document.Preview(s => s.Move(Zero)); document.End(true);
        Check(document.Current == old, "Cancelar gesto");
        document.Apply(s => s.Mode(SplineMode.Aligned));
        float length = document.Current.Knot.In.Length();
        document.Apply(s => s.Move(s.Knot.Point + UnitZ * 4));
        Near(document.Current.Knot.In, -UnitZ * length, "Conservar comprimento da alça oposta");
        document.Apply(s => s.Mode(SplineMode.Free));
        var incoming = document.Current.Knot.In;
        document.Apply(s => s.Move(s.Knot.Point + UnitX));
        Near(document.Current.Knot.In, incoming, "Alças livres");
        document.Apply(s => s.Mode(SplineMode.Linear));
        Near(document.Current.Knot.Out, UnitX * (10f / 3), "Modo linear");
        Check(!document.Apply(s => s.Remove()) && document.Current.Path.Knots.Length == 2, "Recusa atômica");
        document.Apply(s => s.Append());
        Check(document.Path.Knots.Length == 3, "Adicionar ponto");
        var back = document.Path.Knots[^1].Point;
        document.Apply(s => s.Reverse());
        Near(document.Path.Knots[0].Point, back, "Reverter orientação");
    }

    SplineCurve Export()
    {
        var curve = SplineCurve.Preset(3);
        SplineFile.Export(curve, "estrada.glb");
        var restored = SplineFile.Open("estrada.glb");
        Check(restored.Knots.SequenceEqual(curve.Knots), "Reabrir arquivo");
        var mesh = new SplineMesh(curve).Geometry;
        File.WriteAllText("triangulos.json", JsonSerializer.Serialize(new
        {
            positions = mesh.Vertices.Select(v => new[] { v.Position.X, v.Position.Y, v.Position.Z }),
            normals = mesh.Vertices.Select(v => new[] { v.Normal.X, v.Normal.Y, v.Normal.Z }),
            colors = mesh.Vertices.Select(v => new[] { v.Color.X, v.Color.Y, v.Color.Z, v.Color.W }),
            uv = mesh.Vertices.Select(v => new[] { v.UV.X, v.UV.Y }),
            indices = mesh.Indices
        }));
        using var texture = new Bitmap(64, 64);
        using (var g = Graphics.FromImage(texture))
        {
            g.Clear(Color.LightGray);
            g.FillRectangle(Brushes.Black, 0, 0, 64, 12);
        }
        texture.Save("faixa.png", ImageFormat.Png);
        var image = AssetPayload.ReadFile("faixa.png").Object(Id(), "faixa.png");
        project.A("assets").Add(image);
        var material = SplineFile.ImageAsset(image);
        var textured = curve with { Texture = material };
        SplineFile.Export(textured, "textura.glb");
        Check(SplineFile.Open("textura.glb").Texture!.Png.SequenceEqual(material.Png), "PNG incorporado");
        Check(SplineFile.Decode(ModelingFiles.Encode(ModelingShapes.Make("box", One, 12, 0xffffff))) == null,
            "Distinguir GLB de modelagem");
        return textured;
    }

    void ProjectChecks(SplineCurve path)
    {
        var create = new SplineSave(path, "Pista", SplineOutput.Scene, scene.S("id"), Id(), "", new(""));
        string before = project.ToJsonString();
        var first = create.Build(project, Catalog);
        Check(before == project.ToJsonString(), "Rascunho não altera o original");
        Run("curva", () => UpdateAssets(() => first)); WaitForImport();
        PickEntity(create.ObjectId);
        Check(saved == 1 && folder == "models" && ActiveEntity!["mesh"].S("asset") == first.Selected, "Inserir modelo na cena");
        var source = SplineSource.Read(project, ActiveEntity, "");
        Check(source.Curve.Knots.SequenceEqual(path.Knots) && source.Resource == first.Selected && source.References == 1, "Reabrir pela cena");
        var changed = path with { Height = .3f };
        var update = create with { Target = SplineOutput.Update, Original = source.Resource, Curve = changed };
        Run("editar", () => UpdateAssets(() => update.Build(project, Catalog))); WaitForImport();
        Check(saved == 2 && SplineSource.Read(project, ActiveEntity, "").Curve.Height == .3f, "Atualizar a curva compartilhada");
        var piece = Catalog["entity"]!.DeepClone().AsObject();
        string item = Id();
        piece["id"] = item; piece["name"] = "Marco";
        piece["mesh"] = Catalog["defaults"]!["mesh"]!.DeepClone();
        piece["position"] = new JsonArray(2, 1, 3);
        piece["animator"] = JsonNode.Parse("""
            {"duration":2,"auto":true,"loop":true,"pingpong":false,"keys":[
                {"time":2,"track":"sx","value":2,"ease":"linear"},{"time":0,"track":"x","value":5,"ease":"linear"}]}
            """);
        scene.A("entities").Add(piece);
        var settings = new SplinePlacement(item, 18, true, SplineFacing.Forward, true, 8);
        var scatter = update with { Target = SplineOutput.Scatter, Placement = settings, ObjectId = Id() };
        var displaced = settings with { Lateral = 1.2f, Lift = .5f, Anchor = false };
        var dry = (scatter with { Placement = displaced }).Build(project, Catalog);
        var copy = dry.Draft.Item("scenes", scene.S("id")).Objects("entities").First(e => e.S("parent") == scatter.ObjectId);
        var entry = new SplineSamples(changed).Frames[0];
        Near(SceneData.Vec(copy["position"]), entry.Point + entry.Right * 1.2f + entry.Up * .5f, "Deslocamento transversal e vertical");
        var proxy = new SplineObject(project, piece);
        var draw = proxy.Draw(entry, displaced, false);
        Near(draw.World.Translation, SceneData.Vec(copy["position"]), "Prévia e distribuição no mesmo local");
        Near(Normalize(TransformNormal(UnitZ, draw.World)), entry.Forward, "Direção da cópia de prévia");
        int count = scene.A("entities").Count;
        int resources = project.A("assets").Count;
        Run("cópias", () => UpdateAssets(() => scatter.Build(project, Catalog))); WaitForImport();
        Check(scene.A("entities").Count == count + 19 && project.A("assets").Count == resources, "Criar grupo e reutilizar recurso");
        var children = scene.Objects("entities").Where(e => e.S("parent") == scatter.ObjectId).ToArray();
        Check(children.Length == 18 && children.All(e => e["mesh"] != null && e["animator"] == null), "Cópias visuais");
        var group = scene.Item("entities", scatter.ObjectId)!;
        Near(SceneData.Vec(group["position"]) + SceneData.Vec(children[0]["position"]), new(2, 1, 3), "Alinhar origem à seleção");
        var animate = scatter with { Target = SplineOutput.Animate };
        Run("animação", () => UpdateAssets(() => animate.Build(project, Catalog))); WaitForImport();
        var moved = scene.Item("entities", item)!;
        var clip = new AnimationClip(moved, moved["animator"]!.AsObject());
        Check(clip.Duration == 8 && clip.Loop && clip.Auto && clip.Keys.Count < 10000, "Clipe nativo");
        Check(clip.Keys.Count(k => k.Track == 6 && k.Time == 8) == 1, "Conservar e reescalonar trilha de escala");
        var table = new SplineSamples(changed);
        var posed = moved.DeepClone().AsObject();
        var snapshots = new JsonArray();
        for (int i = 0; i <= 96; i++)
        {
            double t = i * 8.0 / 96;
            clip.Preview(posed, t);
            snapshots.Add(new JsonObject
            {
                ["time"] = t, ["position"] = posed["position"]!.DeepClone(), ["rotation"] = posed["rotation"]!.DeepClone(),
                ["scale"] = posed["scale"]!.DeepClone()
            });
        }
        File.WriteAllText("trajetoria.json", new JsonObject { ["entity"] = moved.DeepClone(), ["samples"] = snapshots }.ToJsonString());
        for (int k = 0; k < changed.Knots.Length; k++)
        {
            var sample = table.Knot(k);
            clip.Preview(posed, 8 * sample.Distance / table.Length);
            Near(SceneData.Vec(posed["position"]), sample.Point - table.Frames[0].Point + new Vector3(2, 1, 3),
                "Chave exata no ponto de controle");
        }
        for (int i = 0; i <= 24; i++)
        {
            double f = i / 24.0;
            var expected = table.Fraction(f).Point - table.Frames[0].Point + new Vector3(2, 1, 3);
            Near(new((float)clip.Sample(0, f * 8), (float)clip.Sample(1, f * 8), (float)clip.Sample(2, f * 8)),
                expected, "Posição da trilha", .004f);
            clip.Preview(posed, f * 8);
            Near(SceneData.Vec(posed["position"]), expected, "Amostragem do clipe em C++", .004f);
            Near(Normalize(Vector3.TransformNormal(UnitZ, SceneData.Transform(posed))), table.Fraction(f).Forward, "Orientação do clipe nativo", .005f);
        }
        moved["locked"] = true;
        Reject(() => animate.Build(project, Catalog), "animar objeto bloqueado");
        moved["locked"] = false;
        var library = create with { Target = SplineOutput.Library };
        Run("recurso", () => UpdateAssets(() => library.Build(project, Catalog))); WaitForImport();
        Check(saved == 5 && project.A("assets").Count == resources + 1, "Aplicar à biblioteca");
    }

    void Tests()
    {
        string library = Path.GetFullPath("../d3d12/Library");
        Catalog = Read(Path.Combine(library, "catalog.json"));
        project = Read(Path.Combine(library, "flat.somnium"));
        scene = project.Objects("scenes").First();
        Directory.SetCurrentDirectory(Directory.CreateDirectory(warp ? "warp" : "gpu").FullName);
        Curves();
        var curve = Export();
        ProjectChecks(curve);
        VisualChecks(curve);
        Console.WriteLine($"Curvas   ·   {(warp ? "WARP" : "GPU")}   ·   {checks} verificações");
    }
}
