// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text;
namespace Somnium.Windows;

public sealed partial class SceneRenderer
{
    // Lê as posições calculadas pelo próprio renderizador, depois de aplicar
    // hierarquia e pele. O segundo leitor é o GLTFLoader usado no player Web.
    internal float[][] ImportedPositions() => pickable.Where(item => item.Id == "model")
        .SelectMany(item => geometries[item.Draw.Mesh].Vertices.Select(v => {
            var p = Vector3.Transform(v.Position, item.Draw.World);
            return new[] { p.X, p.Y, p.Z };
        })).ToArray();
}

internal sealed partial class Studio : Form
{
    public Studio(string[] args) { }
    public int ExitCode => 0;
    static void Check(bool ok, string why)
    {
        if (!ok) throw new InvalidDataException(why);
    }

    const string Plate = """
        ; FBX 7.4.0 project file
        FBXHeaderExtension:  {
            FBXHeaderVersion: 1003
            FBXVersion: 7400
        }
        GlobalSettings:  {
            Version: 1000
            Properties70:  {
                P: "UpAxis", "int", "Integer", "",1
                P: "UpAxisSign", "int", "Integer", "",1
                P: "FrontAxis", "int", "Integer", "",2
                P: "FrontAxisSign", "int", "Integer", "",1
                P: "CoordAxis", "int", "Integer", "",0
                P: "CoordAxisSign", "int", "Integer", "",1
                P: "UnitScaleFactor", "double", "Number", "",100
            }
        }
        Objects: {
            Geometry: 101, "Geometry::Praça", "Mesh" {
                Vertices: *12 { a: -1,-1,0,1,-1,0,1,1,0,-1,1,0 }
                PolygonVertexIndex: *4 { a: 0,1,2,-4 }
                LayerElementUV: 0 {
                    Version: 101
                    Name: "UV"
                    MappingInformationType: "ByPolygonVertex"
                    ReferenceInformationType: "Direct"
                    UV: *8 { a: 0,0,1,0,1,1,0,1 }
                }
            }
            Model: 102, "Model::Placa", "Mesh" {
                Version: 232
                Properties70:  {
                    P: "Lcl Translation", "Lcl Translation", "", "A",1,2,0
                }
            }
        }
        Connections:  {
            C: "OO",101,102
            C: "OO",102,0
        }
        """;

    static JsonObject Header(byte[] file) => JsonNode.Parse(file.AsSpan(20, BitConverter.ToInt32(file,12)))!.AsObject();
    static void FaceMaterials()
    {
        // IDs do material glTF do 3ds Max que o ufbx reconhece no FBX.
        const string maxGltf = """
            P: "3dsMax|ClassIDa", "int", "Integer", "",943849874
            P: "3dsMax|ClassIDb", "int", "Integer", "",1174294043
            """;
        static bool TwoFaces(string properties)
        {
            string material = $$"""
                Material: 103, "Material::Folha", "" {
                    Version: 102
                    Properties70: {
                        {{properties}}
                    }
                }
                """;
            var source = Plate.Replace("Model: 102,", material + "\nModel: 102,")
                .Replace("C: \"OO\",101,102", "C: \"OO\",101,102\nC: \"OO\",103,102");
            var doc = Header(AssetPayload.ReadBytes("Folha.fbx", Encoding.UTF8.GetBytes(source)).Bytes());
            int slot = doc["meshes"]![0]!["primitives"]![0]!["material"]!.GetValue<int>();
            return doc["materials"]![slot]!["doubleSided"]!.GetValue<bool>();
        }
        const string simple = "P: \"DoubleSided\", \"bool\", \"\", \"\",1";
        const string mapped = maxGltf + "\nP: \"3dsMax|main|DoubleSided\", \"bool\", \"\", \"\",";
        Check(!TwoFaces(""), "Material FBX sem indicação usa somente a frente");
        Check(TwoFaces(simple) && TwoFaces(simple.Replace("DoubleSided", "TwoSided")), "Duas faces em propriedade FBX");
        Check(TwoFaces(mapped + "1") && !TwoFaces(mapped + "0\n" + simple), "A opção explícita do material prevalece");
    }
    static void Basic()
    {
        FaceMaterials();
        var payload = AssetPayload.ReadBytes("Placa.FBX", Encoding.UTF8.GetBytes(Plate));
        var glb = payload.Bytes();
        var info = ModelInfo.Inspect(glb);
        Check(info.Triangles == 2 && info.Vertices == 4 && info.Clips == 0, $"Quadro ASCII {info}");
        Check(Vector3.Distance(info.Center, new(1,2,0)) < .00001f && Math.Abs(info.Radius - MathF.Sqrt(2)) < .00001f,
            $"Unidade e deslocamento {info}");
        var geometry = Header(glb)["meshes"]![0]!["primitives"]![0]!["attributes"]!;
        Check(geometry["POSITION"] != null && geometry["TEXCOORD_0"] != null && geometry["NORMAL"] != null,
              "UV e normais da placa");
        Check(payload.Name == "Placa.glb" && payload.Kind == "model", "Nome e tipo de recurso");
        static void Reject(byte[] data)
        {
            try { AssetPayload.ReadBytes("Rejeitar.fbx", data); }
            catch (InvalidDataException) { return; }
            throw new InvalidDataException("Um FBX inválido foi aceito.");
        }
        Reject([]);
        Reject(Encoding.UTF8.GetBytes("Este documento não contém uma malha."));
        Reject(Encoding.UTF8.GetBytes(Plate.Replace("0,1,2,-4","0,1,2,-45")));
        Reject(new byte[AssetPayload.FileLimit + 1]);
        File.WriteAllBytes("Placa.glb", glb);
        Console.WriteLine("FBX ASCII, triângulos, normais, UV, unidade em metros e validação de entrada OK");
    }

    static void Draw(string assetName, AssetPayload payload, ModelInfo info, bool warp)
    {
        const int width=1000, height=750;
        string backend=warp ? "warp" : "gpu";
        using var view = new DirectView { Size = new(width,height), Visible = false };
        using var gpu = new SceneRenderer(view.Handle,width,height,Path.Combine(AppContext.BaseDirectory,"Shaders"),warp);
        List<string> warnings = [];
        gpu.Warning += warnings.Add;
        gpu.ShowGrid = false;
        gpu.ShowSky = false;
        var project = new JsonObject { ["assets"] = new JsonArray(payload.Object("guide",payload.Name)) };
        var model = new JsonObject
        {
            ["id"]="model", ["active"]=true,
            ["mesh"]=new JsonObject { ["shape"]="model", ["asset"]="guide", ["cast"]=true }
        };
        var c = info.Center;
        var camera = new JsonObject
        {
            ["id"]="camera", ["position"]=new JsonArray(c.X,c.Y,c.Z+info.Radius*4),
            ["camera"]=new JsonObject { ["projection"]="orthographic", ["size"]=info.Radius*(assetName=="Braco"?2.6f:1.85f) }
        };
        var light = new JsonObject
        {
            ["id"]="sun", ["position"]=new JsonArray(-3,6,4), ["active"]=true,
            ["light"]=new JsonObject { ["type"]="sun", ["color"]="#fff6eb", ["power"]=2.5, ["shadows"]=true }
        };
        var scene = new JsonObject
        {
            ["camera"]="camera",["ambient"]="#d8e5ff",["power"]=1.8,["background"]="#263853",
            ["entities"]=new JsonArray(camera,light,model)
        };
        float[][] Frame(double time,string label)
        {
            gpu.Render(project,scene,time);
            Check(warnings.Count==0 && gpu.DrawCount>0,"Não desenhou "+assetName+" "+string.Join(" ",warnings));
            using var frame=gpu.Capture();
            frame.Save($"{backend}-{assetName}-{label}.png",ImageFormat.Png);
            return gpu.ImportedPositions();
        }
        var start=Frame(0,"inicio");
        var later=Frame(.37,"movimento");
        Check(later.Length==info.Vertices && later.Length==start.Length,"Quantidade de vértices renderizados");
        Check(later.Where((v,i)=>v.Zip(start[i]).Any(pair=>Math.Abs(pair.First-pair.Second)>.001f)).Any(),
            "O clipe não moveu os vértices de "+assetName);
        if(!warp) File.WriteAllText(assetName+".json",JsonSerializer.Serialize(later));
        if (info.Clips>1)
        {
            model["modelMotion"]=new JsonObject
            {
                ["index"]=1, ["origin"]=0, ["start"]=.25, ["duration"]=.24,
                ["previous"]=0, ["previousOrigin"]=0
            };
            var transition=Frame(.37,"transicao");
            var wave=Frame(1.2,"aceno");
            if (!warp) File.WriteAllText(assetName+"-blend.json",JsonSerializer.Serialize(transition));
            Check(wave.Length==start.Length && transition.Length==start.Length,"Vértices na troca de clipe");
        }
    }

    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            ApplicationConfiguration.Initialize();
            Basic();
            foreach(var path in args)
            {
                string id=Path.GetFileNameWithoutExtension(path);
                var original=File.ReadAllBytes(path);
                var payload=AssetPayload.ReadFile(path);
                var bytes=payload.Bytes();
                var info=ModelInfo.Inspect(bytes);
                Console.WriteLine(id+" "+info);
                Check(original.AsSpan().SequenceEqual(File.ReadAllBytes(path)),"O original mudou");
                Check(FbxConverter.Convert(original).AsSpan().SequenceEqual(bytes),"Conversão inconsistente");
                Check(info.Radius > .15 && info.Radius < 10 && info.Clips>0,"Escala ou clipes de "+id);
                var header=Header(bytes);
                Check(header.A("materials").Count>0,"Materiais de "+id);
                Check(header.Objects("images").All(o=>o["uri"]==null),"Textura externa");
                if (id=="Braco") Check(header.A("skins").Count>0 && header["skins"]![0]!["joints"]!.AsArray().Count>=2,"Pele");
                File.WriteAllBytes(id+".glb",bytes);
                Draw(id,payload,info,false);
                Draw(id,payload,info,true);
            }
            return 0;
        }
        catch(Exception error){ Console.Error.WriteLine(error); return 1; }
    }
}
