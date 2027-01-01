// SPDX-License-Identifier: MIT
using static System.Numerics.Vector3;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    static Matrix4x4 Basis(Vector3 scale, Vector3 position) =>
        Matrix4x4.CreateScale(scale) * Matrix4x4.CreateTranslation(position);
    void GeometryChecks()
    {
        var world = new ScatterWorld();
        var surface = Basis(new(12,2,6),Zero) * Matrix4x4.CreateFromYawPitchRoll(.4f,-.12f,.21f) *
            Matrix4x4.CreateTranslation(8,-2,6);
        float HeightAt(float x, float z) => .35f*x - .14f*z + .14f;
        var samples = new float[81];
        for (int j = 0; j < 9; ++j)
            for (int i = 0; i < 9; ++i) samples[i+j*9] = HeightAt(i/8f-.5f,j/8f-.5f);
        world.Add("h", surface, Geometry.Terrain(128,1,1,One,One,samples), surface);
        Matrix4x4.Invert(surface,out var inverse);
        var up = Normalize(TransformNormal(new(-.35f,1,.14f), Matrix4x4.Transpose(inverse)));
        for (int k = 0; k < 95; ++k)
        {
            float x = (k * 53 % 101)/102f - .49f, z = (k * 43 % 97)/99f - .49f;
            var expected = Transform(new Vector3(x,HeightAt(x,z),z),surface);
            var hit = world.Trace(new(expected + 4*up, -up), "h");
            Check(hit is not null && Distance(hit.Value.Point, expected) < .0001f &&
                Dot(hit.Value.Normal,up) > .99998f, "Terreno inclinado e escalado " + k);
            var seek = world.Project("h", expected - .21f*up, up, .25f);
            Check(seek is { } result && Distance(result.Point,expected) < .0001f && Dot(result.Normal, up) > .99998f,
                "Projeção do disco em duas direções " + k);
        }
        var box = Geometry.Shape("box");
        var flat = new ScatterWorld();
        foreach (var (id, y) in new[] { ("baixo", -.5f), ("alto", 2.5f) })
        {
            var t = Basis(new(4,1,4),UnitY*y);
            flat.Add(id,t,box,t);
        }
        flat.Add("vazio", Matrix4x4.Identity, box, Matrix4x4.CreateScale(0));
        Check(flat.Count == 2 && !flat.Contains("vazio"), "Escala singular descartada");
        var ray = new ScatterRay(5 * UnitY, -UnitY);
        Check(flat.Trace(ray,"") is { Surface: "alto" } nearest && Distance(nearest.Point,3*UnitY) < 1e-5f,
            "Face mais próxima em todas as malhas");
        Check(flat.Trace(ray,"baixo") is { } floor && floor.Point.Length() < 1e-5f,
            "Alvo explícito atrás da outra malha");
        Check(flat.Trace(ray, "alto", 1) == null && flat.Trace(new(5*UnitY,UnitY), "") == null &&
            flat.Trace(new(new(3,5,0),-UnitY),"") == null, "Limite, direção e borda");
        var eye = new ScatterEye(5*UnitY, UnitY, false);
        Check(!flat.Visible(flat.Trace(ray,"baixo")!.Value,eye) && flat.Visible(flat.Trace(ray,"alto")!.Value,eye),
            "Oclusão em perspectiva");
        Check(!flat.Visible(flat.Trace(ray,"baixo")!.Value,eye with { Orthographic = true }), "Oclusão ortográfica");
        var forest = new ScatterWorld();
        using (var choices = new ScatterChoice(165, Enumerable.Range(0,6400).Select(i => "Árvore " + i).ToArray()))
            Check(choices.Matches("arvore 6234").Single().Index == 6234, "Pesquisar 6.400 itens sem acentos");
        for (int i = 0; i < 6400; ++i)
        {
            var basis = Basis(new(.7f, 1+(i%4), .7f), new(i%80,0,i/80));
            forest.Add("item" + i, basis, box, basis);
        }
        var watch = Stopwatch.StartNew();
        float maxDelta = 0;
        for (int i = 0; i < 6400; ++i)
        {
            var probe = forest.Trace(new(new(i%80,6,i/80), -UnitY),"");
            if (probe?.Surface != "item" + i) throw new InvalidOperationException("Instância diferente " + i);
            maxDelta = Math.Max(maxDelta,Math.Abs(probe.Value.Point.Y - .5f*(1+i%4)));
        }
        Check(maxDelta < .00001f,"6.400 interseções em caixas com geometria compartilhada");
        Console.WriteLine($"Pincel   ·   6.400 instâncias consultadas em {watch.Elapsed.TotalMilliseconds:F1} ms");
        var higher = Basis(One,new(0,3,0));
        forest.Add("novo",higher,box,higher);
        Check(forest.Trace(new(new(0,7,0),-UnitY),"")?.Surface == "novo","Invalidar as caixas após nova instância");
        var q = Quaternion.CreateFromYawPitchRoll(.28f,-.59f,.4f);
        var source = new ScatterSource("x","A",new JsonObject(),0,One);
        var origin = new ScatterTemplate(source,q,new(1.5f,2.1f,.7f),-.25f, new(-One, One));
        var brush = new ScatterBrush(0,"",Height:.12f);
        foreach (var n in new[] { UnitX, -UnitX, UnitZ, -UnitZ, UnitY, -UnitY, Normalize(new(1,4,3)) })
            foreach (float yaw in new[] { -180f, -90, 0, 39, 90, 180 })
            {
                var h = new ScatterHit("",new(7,2,-4),n);
                var pose = origin.Pose(h,brush,1.6f,yaw);
                var r = pose.Rotation * (MathF.PI / 180);
                var restored = Quaternion.CreateFromYawPitchRoll(r.Y,r.X,r.Z);
                bool correct = new[] { UnitX, UnitY, UnitZ }.All(v =>
                    Distance(Transform(v,restored), Transform(Transform(v,q),pose.Variation)/1.6f) < .0001f);
                Check(correct && Distance(pose.Position, h.Point+n*.52f) < .0001f &&
                    Distance(pose.Scale, origin.Scale*1.6f) < .0001f, "Conversão YXZ e apoio na face");
            }
        var wall = new ScatterHit("", new(3,5,1), UnitZ);
        var pivot = origin.Pose(wall,brush with { Align = false, Ground = false },2,0);
        Check(Distance(pivot.Position, wall.Point + UnitY*.12f) < 1e-5f, "Desativar apoio e alinhamento");
    }

    void BrushChecks()
    {
        string original = project.ToJsonString();
        var library = new ScatterLibrary(project,scene,Catalog,"cedar",["water"],1);
        Check(!library.Originals.Contains("water") && !library.Originals.Contains("cedar"), "Ocultos e filtro de camadas");
        var onlyTerrain = new ScatterLibrary(project,scene,Catalog,"hill",["water","rock","cedar"],65535);
        Check(onlyTerrain.Sources.Length == 3 && onlyTerrain.Sources.All(s => s.Id == ""), "Formas de uma cena só com terreno");
        Refuse(() => new ScatterLibrary(project, scene, Catalog, "", null, 0), "vista sem superfícies");
        var world = new ScatterWorld();
        var t = Basis(new(30,1,30),new(0,-.5f,0));
        world.Add("hill", t, Geometry.Shape("box"),t);
        var tree = Basis(new(2,2,2),new(18,3,2));
        world.Add("cedar", tree, Geometry.Shape("cone"),tree);
        var doc = new ScatterDocument(project,scene,Catalog,"cedar");
        doc.Attach(world);
        var brush = doc.Default with { Gap = .58f, Radius = 1.32f, Amount = 6, Seed = 723 };
        ScatterHit At(float x, float z = 0) => new("hill",new(x,0,z),UnitY);
        void Stroke(ScatterBrush settings, int steps = 1)
        {
            doc.Begin(settings,false,At(-5));
            for (int k = 1; k <= steps; ++k) doc.Trace(At(-5 + 10f*k/steps));
            doc.End();
        }
        Stroke(brush);
        var first = doc.Marks.Select(m => m.Pose).ToArray();
        string[] ids = doc.Marks.Select(m => m.Entity.S("id")).ToArray();
        Check(first.Length > 32 && ids.Distinct().Count() == ids.Length, "Distribuição com identificadores próprios");
        Check(doc.Marks.All(m => Math.Abs(m.Pose.Position.Y - m.Pose.Scale.Y/2) < 1e-5f &&
            m.Pose.Scale.X >= brush.ScaleFrom*2 && m.Pose.Scale.X <= brush.ScaleTo*2), "Base e escala herdada");
        for (int i = 0; i < doc.Count; ++i)
        {
            var a = doc.Marks[i].Anchor.Point;
            Check(doc.Marks.Skip(i+1).All(m => Distance(m.Anchor.Point,a) >= brush.Gap - 1e-5f),
                "Separação mínima " + i);
        }
        doc.History(false);
        Check(doc.Count == 0 && doc.CanRedo, "Um traço inteiro por operação");
        doc.History(true);
        Check(ids.SequenceEqual(doc.Marks.Select(m => m.Entity.S("id"))), "Refazer sem gerar novos identificadores");
        doc.History(false);
        Stroke(brush);
        Check(first.SequenceEqual(doc.Marks.Select(m => m.Pose)), "Desfazer e repetir com a mesma semente");
        doc.Clear(); Stroke(brush,10);
        Check(first.Length == doc.Count && first.Zip(doc.Marks,(a,b) => Distance(a.Position,b.Pose.Position)).Max() < 1e-4f,
            "Densidade independente da frequência do mouse");
        doc.Clear(); Stroke(brush with { Seed = 724 });
        Check(!first.SequenceEqual(doc.Marks.Select(m => m.Pose)), "Troca de semente");
        var previous = doc.Count;
        doc.Begin(brush,true,At(0)); doc.Trace(At(4)); doc.End(true);
        Check(doc.Count == previous, "Cancelar borracha");
        doc.Begin(brush,false,At(0,6)); doc.End(true);
        Check(doc.Count == previous, "Cancelar pintura");
        doc.Clear();
        Check(doc.Count == 0 && doc.Preview.A("entities").Count == scene.A("entities").Count, "Limpar somente acréscimos");
        doc.History(false);
        Check(doc.Count == previous, "Desfazer limpeza");
        doc.Clear();
        Refuse(() => doc.Build(project, "vazio"), "aplicar sem objetos");
        Refuse(() => doc.Begin(brush with { ScaleFrom = 2, ScaleTo = 1 }, false, At(0)), "intervalo de escala inválido");
        Refuse(() => doc.Begin(brush with { Gap = 0 }, false, At(0)), "espaçamento zero");
        var one = brush with { Amount=1, ScaleFrom = 1, ScaleTo = 1, TurnFrom = 0, TurnTo = 0 };
        doc.Begin(one,false,new("hill",Zero,UnitZ)); doc.End();
        Check(doc.Count == 0 && doc.Notice.Contains("Inclinação"), "Rejeitar parede");
        doc.Begin(one with { Slope = 90 }, false,new("hill",Zero,UnitZ)); doc.End();
        Check(doc.Count == 1, "Aceitar parede quando solicitado");
        doc.Clear();
        doc.Begin(one,false, At(-5));
        doc.Trace(null);
        doc.Trace(At(5));
        doc.End();
        Check(doc.Count == 2, "Traço descontínuo ao sair da superfície");
        doc.Clear();
        doc.Begin(one with { Gap = .01f },false,At(-10)); doc.Trace(At(10)); doc.End();
        Check(doc.Marks[^1].Anchor.Point.X > 9.8f,"Movimento rápido cobre o trecho inteiro");
        doc.Clear();
        var cover = Basis(new(1,1,1),new(0,2,0));
        world.Add("water", cover, Geometry.Shape("box"),cover);
        doc.Observer = new(UnitY*5,UnitY,true);
        doc.Begin(one,false,At(0)); doc.End();
        Check(doc.Count == 0, "Evitar pintar por trás do objeto");
        one = one with { VisibleOnly = false };
        doc.Begin(one,false, At(0)); doc.End();
        doc.Begin(one with { Source=doc.Library.Sources.Length-1 },false,At(.8f)); doc.End();
        doc.Begin(one with { EraseType = true },true,At(0)); doc.End();
        Check(doc.Count == 1 && doc.Marks[0].Source != one.Source, "Borracha filtrada pela origem");
        doc.History(false);
        Check(doc.Count == 2 && doc.Preview.A("entities").Count == scene.A("entities").Count+2, "Restaurar a prévia");
        Refuse(() => doc.Build(project, "   "), "grupo sem nome");
        var change = doc.Build(project, "Trilha");
        var level = change.Draft.Item("scenes",doc.SceneId)!;
        var copies = level.Objects("entities").Where(e => e.S("parent") == doc.GroupId).ToArray();
        Check(copies.Length == 2 && copies[0]["mesh"].S("asset") == "tree" && copies[0].N("renderLayer") == 2,
            "Preservar recurso e camada");
        Check(copies.All(c => c.S("tag") == "" && !c.B("locked") && c.S("prefab") == "" &&
            c["components"] == null && c["behavior"] == null && c["collider"] == null), "Não copiar lógica ou física");
        Check(project.ToJsonString() == original, "Todos os rascunhos mantêm o original");
        doc.Clear();
        var limit = scene.DeepClone().AsObject();
        var list = limit.A("entities");
        while (list.Count < 8190)
            list.Add(new JsonObject { ["id"] = "ocupado" + list.Count });
        var full = new ScatterDocument(project, limit, Catalog, "cedar");
        full.Attach(world);
        full.Begin(brush, false, At(-4)); full.Trace(At(4)); full.End();
        Check(full.Count == 1 && full.Capacity == 1, "Reservar uma vaga para o grupo na cena cheia");
        list.Add(new JsonObject { ["id"] = "ultimo" });
        Refuse(() => new ScatterDocument(project,limit,Catalog,"cedar"), "cena sem espaço para o grupo");
    }
}
