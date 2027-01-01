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
    static bool IsClosedMesh(ModelingMesh mesh)
    {
        if (mesh.Incidence.Values.Any(list => list.Count != 2)) return false;
        var sides = mesh.Faces.SelectMany(f => f.Sides()).ToHashSet();
        return mesh.Edges.All(e => sides.Contains((e.A, e.B)) && sides.Contains((e.B, e.A)));
    }
    void Reject(Action operation, string reason)
    {
        try { operation(); }
        catch (InvalidDataException) { checks++; return; }
        throw new InvalidOperationException("Aceitou " + reason);
    }

    static ModelingState Tower()
    {
        var column = ModelingShapes.Make("column", new Vector3(1.8f, 2.3f, 1.8f), 8, 0x65879a);
        var state = ModelingState.Start(column);
        return state.Paint(0xdbc399).Inset(.12f, .09f).Extrude(.29f).Paint(0xd0814f)
            .Inset(.08f, .08f).Extrude(.13f).Paint(0x4f6f82).Inset(.93f, .88f)
            .Paint(0xf5c667).Extrude(.24f).Center(true);
    }

    void GeometryChecks()
    {
        foreach (var (shape, _) in ModelingShapes.Shapes)
            foreach (int step in new[] { 3, 11, 24, 64 })
            {
                var mesh = ModelingShapes.Make(shape, One, step, 0x4499aa);
                Check(mesh.Triangles.Length == mesh.Corners - mesh.Faces.Length * 2, shape + " triangulação");
                if (shape is not ("plane" or "floor" or "circle"))
                {
                    Check(IsClosedMesh(mesh), shape + " aberta ou com faces invertidas");
                    var volume = mesh.Triangles.Sum(t =>
                        Dot(mesh.Points[t.A], Cross(mesh.Points[t.B], mesh.Points[t.C]))) / 6;
                    Check(volume > 0, shape + " orientação");
                }
                var encoded = ModelingFiles.Encode(mesh);
                var glb = JsonNode.Parse(encoded.AsSpan(20, BitConverter.ToInt32(encoded, 12)))!;
                Check(glb["materials"]![0]!["doubleSided"]!.GetValue<bool>() == (shape is "plane" or "floor" or "circle"),
                    shape + " faces exportadas");
                var restored = ModelingFiles.Decode(encoded)!;
                Check(mesh.Points.SequenceEqual(restored.Points) && mesh.Triangles.SequenceEqual(restored.Triangles) &&
                    mesh.Smooth == restored.Smooth && mesh.Faces[0].Rgb == restored.Faces[0].Rgb, shape + " roundtrip");
                Check(restored.MakeGeometry().Vertices.All(v => Math.Abs(v.Normal.Length() - 1) < .0001f), shape + " normais");
            }

        var box = ModelingShapes.Make("box", One, 12, 0x557799);
        var state = ModelingState.Start(box);
        Check(state.Normal() == UnitY, "Topo do cubo");
        Check(IsClosedMesh(state.Extrude(.23f).Mesh), "Extrusão");
        var pair = state.Pick(0, true);
        var region = pair.Extrude(.16f);
        Check(IsClosedMesh(region.Mesh) && region.Mesh.Faces.Length == 12 && region.Mesh.Points.Length == 14,
            "Extrusão regional sem paredes internas");
        Check(IsClosedMesh(pair.Inset(.24f, .12f).Mesh), "Recuo com altura");
        Check(IsClosedMesh(pair.Divide().Mesh), "Subdivisão sem junções em T");
        var cut = state.Switch(ModelingMode.Edge).Pick(0, false).Divide(true);
        Check(IsClosedMesh(cut.Mesh) && cut.Selected.Count == 4 && cut.Mesh.Faces.Length == 10, "Corte em anel");
        var split = state.Switch(ModelingMode.Edge).Pick(0, false).Divide();
        Check(IsClosedMesh(split.Mesh) && split.Selected.Count == 1 && split.Mesh.Points.Length == 9, "Divisão de aresta");
        var merged = state.Triangulate().Merge();
        Check(IsClosedMesh(merged.Mesh) && merged.Mesh.Faces.Length == 6, "Triangular e unir");
        var opened = state.Remove();
        int rim = Array.FindIndex(opened.Mesh.Edges, edge => opened.Mesh.Incidence[edge].Count == 1);
        Check(IsClosedMesh(opened.Switch(ModelingMode.Edge).Pick(rim, false).Cap(0x88aa99).Mesh), "Fechar abertura");
        Check(IsClosedMesh(state.Switch(ModelingMode.Vertex).Pick(0, false).Pick(1, true).Weld().Mesh), "Soldar aresta");
        Check(state.Grow(false).Selected.Count == 5 && state.Grow(false).Grow(true).Selected.SetEquals(state.Selected), "Expandir seleção");
        Check(state.Connected(0, false, false).Selected.Count == 6, "Conectadas");
        Check(state.Triangulate().Connected(state.Triangulate().Selected.First(), true, false).Selected.Count == 2, "Coplanar");
        Check(state.Duplicate().Mesh.Faces.Length == 7, "Duplicar");
        Check(IsClosedMesh(state.Append(box).Mesh), "Adicionar forma");
        Check(state.Flip().Normal() == -UnitY, "Inverter normais");
        Check(state.Smooth().Mesh.Smooth, "Suavização");
        var whole = ModelingState.Whole(box);
        var rounded = whole.Refine();
        Check(IsClosedMesh(rounded.Mesh) && rounded.Mesh.Points.Length == 26 && rounded.Mesh.Faces.Length == 24 &&
            Math.Abs(rounded.Mesh.Points[0].X + 5f / 18) < 1e-5, "Catmull–Clark");
        var beveled = whole.Chamfer(.13f);
        Check(IsClosedMesh(beveled.Mesh) && beveled.Mesh.Faces.Length == 26 && beveled.Mesh.Points.Length == 24, "Chanfro de objeto");
        var vertex = state.Switch(ModelingMode.Vertex).Pick(0, false).Chamfer(.13f);
        Check(IsClosedMesh(vertex.Mesh) && vertex.Mesh.Faces.Length == 7 && vertex.Mesh.Points.Length == 10, "Chanfro de vértice");
        var edge = state.Switch(ModelingMode.Edge).Pick(0, false).Chamfer(.2f);
        Check(IsClosedMesh(edge.Mesh) && edge.Mesh.Faces.Length == 7 && edge.Mesh.Points.Length == 10, "Chanfro de aresta");
        var mirrored = whole.Mirror(0);
        Check(IsClosedMesh(mirrored.Mesh) && mirrored.Mesh.Normals[0] == UnitZ, "Espelhar mantendo normais");
        var two = (state with { Selected = [2, 3, 4, 5] }).Remove().Switch(ModelingMode.Edge);
        var ends = two.Pick(0, false).Pick(Array.FindIndex(two.Mesh.Edges, e => e.A == 4 && e.B == 5), true);
        Check(ends.Bridge(0x6699cc, false).Mesh.Faces.Length == 3, "Ponte entre arestas");
        Check(IsClosedMesh(ends.Bridge(0x6699cc, true).Mesh), "Ponte entre contornos");
        Reject(() => state.Switch(ModelingMode.Edge).Pick(0, false).Pick(1, true).Chamfer(.12f), "chanfro com arestas adjacentes");
        Reject(() => state.Connected(0, false, false).Extrude(1), "extrusão sem contorno");
        Reject(() => state.Connected(0, false, false).Remove(), "remoção da última face");
        Reject(() => state.Move(-UnitY), "colapso de arestas");
        var doc = new ModelingDocument(state);
        doc.Begin();
        for (int k = 1; k <= 10; k++) doc.Preview(s => s.Move(UnitY * (.01f * k)));
        doc.End();
        Check(Math.Abs(doc.Current.Bounds().Pivot.Y - .6f) < 1e-6f, "Arraste sem deriva");
        doc.Undo();
        Check(doc.CanRedo && !doc.CanUndo && !doc.Changed, "Desfazer em uma etapa");
        doc.Undo(true);
        var before = doc.Current;
        doc.Begin(); doc.Preview(s => s.Scale(new(2))); doc.End(true);
        Check(doc.Current == before, "Cancelar gesto");
        Check(!doc.Apply(s => s.Inset(1)) && doc.Current == before && doc.Notice != "", "Edição inválida atômica");
        File.WriteAllText("perfil.obj", "v 0 0 0\nv 2 0 0\nv 2 1 0\nv 1 .5 0\nv 0 1 0\nf -5 -4 -3 -2 -1\n");
        var profile = ModelingFiles.Open("perfil.obj", 0x445566);
        Check(profile.Faces.Length == 1 && profile.Triangles.Length == 3 && profile.Faces[0].Loop.Length == 5, "OBJ côncavo");
        var bytes = ModelingFiles.Encode(box);
        bytes[^1] = 255;
        Reject(() => ModelingFiles.Decode(bytes), "índice corrompido");
    }

    void ProjectChecks(ModelingMesh mesh)
    {
        var raw = ModelingFiles.Encode(mesh);
        File.WriteAllBytes("torre.glb", raw);
        var external = (byte[])raw.Clone();
        int mark = external.AsSpan().IndexOf("Somnium Modeler"u8);
        "Another Modeler"u8.CopyTo(external.AsSpan(mark));
        File.WriteAllBytes("externa.glb", external);
        var copy = ModelingFiles.Open("externa.glb", 0, out bool editable);
        Check(!editable && copy.Faces.Length == mesh.Triangles.Length && IsClosedMesh(copy) && copy.Faces[0].Rgb == mesh.Faces[0].Rgb,
            "Importação de cópia estática com cor e costuras soldadas");
        Check(ModelingFiles.Decode(external) == null, "Não atualizar recurso externo");
        Check(IsClosedMesh(mesh) && ModelingFiles.Open("torre.glb", 0).Faces.Length == mesh.Faces.Length, "Arquivo editável");
        var geo = mesh.MakeGeometry();
        File.WriteAllText("triangulos.json", JsonSerializer.Serialize(new
        {
            positions = geo.Vertices.Select(v => new[] { v.Position.X, v.Position.Y, v.Position.Z }),
            normals = geo.Vertices.Select(v => new[] { v.Normal.X, v.Normal.Y, v.Normal.Z }),
            colors = geo.Vertices.Select(v => new[] { v.Color.X, v.Color.Y, v.Color.Z, v.Color.W }),
            uv = geo.Vertices.Select(v => new[] { v.UV.X, v.UV.Y }),
            indices = geo.Indices
        }));
        string original = project.ToJsonString();
        var create = new ModelingSave(mesh, "Torre", ModelingTarget.Create, scene.S("id"), Id(), "");
        var change = create.Build(project, Catalog);
        Check(project.ToJsonString() == original, "Rascunho sem efeitos colaterais");
        Run("criar", () => UpdateAssets(() => change));
        WaitForImport();
        PickEntity(create.ObjectId);
        Check(saved == 1 && folder == "models" && ActiveEntity!["mesh"].S("asset") == change.Selected, "Criar recurso e objeto");
        var src = ModelingSource.Read(project, ActiveEntity, "");
        Check(src.Resource == change.Selected && src.References == 1, "Reabrir pela seleção");
        var update = create with { Target = ModelingTarget.Update, Name = "Vigia", Original = src.Resource };
        Run("alterar", () => UpdateAssets(() => update.Build(project, Catalog)));
        WaitForImport();
        Check(saved == 2 && project.Item("assets", src.Resource).S("name") == "Vigia.glb", "Atualizar preservando ID");
        int objects = scene.A("entities").Count;
        var assign = create with { Target = ModelingTarget.Assign };
        Run("atribuir", () => UpdateAssets(() => assign.Build(project, Catalog)));
        WaitForImport();
        Check(saved == 3 && scene.A("entities").Count == objects && ActiveEntity!["mesh"].S("asset") != src.Resource, "Atribuir cópia");
        ActiveEntity!["locked"] = true;
        Reject(() => assign.Build(project, Catalog), "troca em objeto bloqueado");
        ActiveEntity["locked"] = false;
        Run("biblioteca", () => UpdateAssets(() => (create with { Target = ModelingTarget.Library }).Build(project, Catalog)));
        WaitForImport();
        Check(saved == 4 && scene.A("entities").Count == objects &&
            project.Item("assets", selectedAsset).S("name") == "Torre (2).glb", "Só biblioteca");
    }

    void Tests()
    {
        string library = Path.GetFullPath("../d3d12/Library");
        Catalog = Read(Path.Combine(library, "catalog.json"));
        project = Read(Path.Combine(library, "flat.somnium"));
        scene = project.Objects("scenes").First();
        Directory.SetCurrentDirectory(Directory.CreateDirectory(warp ? "warp" : "gpu").FullName);
        GeometryChecks();
        var tower = Tower().Mesh;
        ProjectChecks(tower);
        VisualChecks(tower);
        Console.WriteLine($"Modelagem   ·   {(warp ? "WARP" : "GPU")}   ·   {checks} verificações");
    }
}
