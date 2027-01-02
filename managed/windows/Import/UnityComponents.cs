// SPDX-License-Identifier: MIT
using System.Numerics;
namespace Somnium.Windows;

internal sealed partial class Studio
{
    internal sealed partial class UnityConversion
    {
        void ApplyCameraData(JsonObject obj, List<UnityBlock> components, IReadOnlyDictionary<long, string> owners,
            Dictionary<long, JsonObject> cameras, List<(JsonObject Camera, List<long> References)> pendingStacks)
        {
            if (obj["camera"] is not JsonObject camera) return;
            var source = CameraComponent(components);
            if (source != null) cameras.Add(source.FileId, obj);
            const string urp = "a79441f348de89743a2939f4d699eac1", hdrp = "23c1ce4fb46143f46bc5cb5224c934f6";
            var extra = components.Where(b => b.Kind == "MonoBehaviour" && b.GuidOf("m_Script") is urp or hdrp).ToArray();
            if (extra.Length == 0) return;
            components.RemoveAll(extra.Contains);
            var data = extra.FirstOrDefault(b => b.Num("m_Enabled", 1) != 0);
            if (data == null) return;
            if (extra.Length > 1) Note("Há mais de um perfil de câmera. Foi usado o primeiro ativo.");
            bool universal = data.GuidOf("m_Script") == urp;
            camera["pipelineData"] = universal ? "urp" : "hdrp";
            int antialiasing = (int)data.Num(universal ? "m_Antialiasing" : "antialiasing");
            if (antialiasing == 1) camera["fxaa"] = true;
            else if (antialiasing != 0) Note("Suavização de bordas sem conversão. Escolha FXAA no Inspetor da câmera.");
            string mask = universal ? "m_VolumeLayerMask" : "volumeLayerMask";
            string raw = data["volumeBits"];
            if (raw == "") raw = UnityBlock.Part(data[mask], "m_Bits");
            if (raw == "") raw = data[mask];
            if (long.TryParse(raw, out long bits))
            {
                camera["volumeMask"] = (int)(bits & 65535);
                if ((bits & ~65535L) != 0 && bits is not (-1 or 4294967295))
                    Note("Máscara de volumes limitada às primeiras 16 camadas.");
            }
            else camera["volumeMask"] = 1;
            if (universal)
            {
                camera["postProcessing"] = data.Num("m_RenderPostProcessing") != 0;
                camera["renderShadows"] = data.Num("m_RenderShadows", 1) != 0;
                float role = data.Num("m_CameraType");
                if (role is not (0 or 1)) Note("Tipo de câmera URP desconhecido. Usada câmera Base.");
                camera["renderType"] = role == 1 ? "overlay" : "base";
                camera["clearDepth"] = data.Num("m_ClearDepth", 1) != 0;
                if (data.CameraEntries is { Count: > 0 } stack)
                {
                    if (role == 1) Note("Pilha ignorada em câmera Overlay. Use uma câmera Base para compor a cena.");
                    else pendingStacks.Add((camera, stack));
                }
            }
            string anchor = universal ? "m_VolumeTrigger" : "volumeAnchorOverride";
            if (data.Ref(anchor) == 0) return;
            if (data.GuidOf(anchor) == "" && owners.TryGetValue(data.Ref(anchor), out var target))
                camera["volumeAnchor"] = target;
            else Note("Referência externa da âncora dos volumes omitida. A câmera será usada.");
        }

        static UnityBlock? CameraComponent(List<UnityBlock> components) =>
            components.FirstOrDefault(c => c.Kind == "Camera" && c.Num("m_Enabled", 1) != 0) ??
            components.FirstOrDefault(c => c.Kind == "Camera");

        // m_Cameras guarda IDs de componentes Camera, não de GameObject ou Transform.
        // Vincule somente depois de ler também câmeras posteriores e instâncias de prefabs.
        void ResolveCameraStacks(Dictionary<long, JsonObject> cameras, List<(JsonObject Camera, List<long> References)> stacks)
        {
            foreach (var (camera, references) in stacks)
            {
                var ids = new HashSet<string>();
                var result = new JsonArray();
                foreach (long key in references)
                {
                    if (!cameras.TryGetValue(key, out var node))
                    {
                        Note("Pilha URP com referência ausente, externa ou sem componente Camera. Entrada omitida.");
                        continue;
                    }
                    if (node["camera"].S("renderType") != "overlay")
                    {
                        Note("A pilha URP só aceita câmeras Overlay. Câmera Base omitida.");
                        continue;
                    }
                    string id = node.S("id");
                    if (!ids.Add(id)) { Note("Câmera Overlay repetida na pilha URP. Preservada a primeira ocorrência."); continue; }
                    if (result.Count == 8) { Note("A pilha URP foi limitada às oito primeiras câmeras Overlay distintas."); break; }
                    result.Add(id);
                }
                if (result.Count != 0) camera["cameraStack"] = result;
            }
        }

        void ApplyComponents(JsonObject obj, List<UnityBlock> components, List<JsonObject> result, UnityDocument document)
        {
            UnityBlock? One(string kind) => components.FirstOrDefault(f => f.Kind == kind && f.Num("m_Enabled", 1) != 0);
            bool has3DLight = One("Light") != null;
            components.RemoveAll(field => ReadLight2D(obj, field, has3DLight));
            foreach (var field in components)
            {
                switch (field.Kind)
                {
                    case "SpriteRenderer" or "MeshRenderer" or "Camera": break;
                    case "Transform" or "RectTransform" or "BoxCollider" or "SphereCollider" or "Rigidbody"
                         or "CapsuleCollider" or "CapsuleCollider2D"
                         or "BoxCollider2D" or "CircleCollider2D" or "Rigidbody2D"
                         or "Light" or "MeshFilter" or "MeshCollider" or "HingeJoint" or "HingeJoint2D":
                        if (field.Num("m_Enabled", 1) == 0) Note("Componente desativado deixado de fora."); break;
                    case "MonoBehaviour": break;
                    case "AudioListener": break;
                    default: Note(field.Kind + " sem conversão automática."); break;
                }
            }
            if (CameraComponent(components) is UnityBlock cam)
            {
                var camera = Component("camera");
                if (cam.Num("m_Enabled", 1) == 0) camera["enabled"] = false;
                camera["projection"] = cam.Num("orthographic") != 0 ? "orthographic" : "perspective";
                camera["size"] = Math.Clamp(2 * cam.Num("orthographic size", 5), .1f, 10000);
                camera["fov"] = Math.Clamp(cam.Num("field of view", 60), 5, 165);
                float near = Math.Clamp(cam.Num("near clip plane", .01f), .001f, 999999);
                camera["nearClip"] = near;
                camera["farClip"] = Math.Clamp(cam.Num("far clip plane", 5000), Math.Max(.01f, near + Math.Max(.001f, near * 1e-6f)), 1e6f);
                if (cam.Num("near clip plane", .01f) < .001f) Note("Plano de corte próximo limitado a 0,001 na Somnium.");
                if (cam.Num("m_ClearFlags") == 2)
                {
                    var color = cam.ColorOf("m_BackGroundColor", "#1d2430");
                    backgrounds[obj.S("id")] = color;
                    camera["backgroundColor"] = color;
                }
                if (long.TryParse(cam["cullingBits"], out long bits)) camera["cullingMask"] = (int)(bits & 65535);
                obj["camera"] = camera;
            }
            if (One("Light") is UnityBlock light)
            {
                string kind = light.Num("m_Type") switch { 0 => "spot", 1 => "sun", _ => "point" };
                var lamp = Component("light");
                lamp["type"] = kind;
                lamp["color"] = light.ColorOf("m_Color");
                lamp["power"] = Math.Clamp(light.Num("m_Intensity", 1), 0, 1e5f);
                lamp["range"] = Math.Clamp(light.Num("m_Range", 10), .01f, 1e6f);
                // O raio da fonte local pode ser zero. A ausência do campo
                // mantém o padrão do perfil e não muda luzes direcionais.
                float radius = light.Num("m_ShapeRadius", -1);
                if (light.Num("m_Type", -1) is 0 or 2 && radius is >= 0 and <= 1000)
                    lamp["sourceRadius"] = radius;
                lamp["shadows"] = light.Num("shadowType") > 0;
                if (light.Num("shadowType") == 1) lamp["hardShadows"] = true;
                if (light.Fields.ContainsKey("shadowStrength"))
                    lamp["shadowStrength"] = Math.Clamp(light.Num("shadowStrength", 1), 0, 1);
                if (kind == "sun") lamp["aimFromRotation"] = true;
                if (kind == "spot")
                {
                    var angle = Math.Clamp(light.Num("m_SpotAngle", 30), 1, 178);
                    var inner = light.Num("m_InnerSpotAngle", float.NaN);
                    lamp["spotAngle"] = angle;
                    // Sem ângulo interno declarado, mantenha a aproximação das importações antigas.
                    if (inner >= 0) lamp["quadraticSpot"] = true;
                    lamp["penumbra"] = 1 - Math.Clamp((float.IsFinite(inner) ? inner : angle * .8f) / angle, 0, 1);
                }
                if (light.Num("m_Type") > 2) Note("Luz de área convertida em fonte pontual.");
                obj["light"] = lamp;
            }
            if (One("MeshFilter") is UnityBlock filter && components.FirstOrDefault(c => c.Kind == "MeshRenderer") is UnityBlock renderer)
                ApplyMesh(obj, filter, renderer, result);
            if (components.FirstOrDefault(c => c.Kind == "SpriteRenderer") is UnityBlock sprite) ApplySprite(obj, sprite, result);
            var shapes = components.Where(c => (c.Kind is "BoxCollider" or "SphereCollider" or "BoxCollider2D"
                or "CircleCollider2D" or "CapsuleCollider" or "CapsuleCollider2D" or "MeshCollider") && c.Num("m_Enabled", 1) != 0).ToArray();
            if (shapes.Length > 1) Note("Somente o primeiro colisor compatível foi convertido.");
            foreach (var shape in shapes)
            {
                bool flat = shape.Kind.EndsWith("2D", StringComparison.Ordinal);
                var body = One(flat ? "Rigidbody2D" : "Rigidbody");
                if (shape.Kind == "MeshCollider")
                {
                    if (!ApplyMeshCollider(obj, shape, body)) continue;
                }
                else ApplyCollider(obj, shape, body);
                ApplyContactMaterial(obj, shape, body, document, flat);
                if (One(flat ? "Rigidbody" : "Rigidbody2D") != null)
                    Note("Rigidbody de dimensão diferente do colisor foi omitido.");
                break;
            }
            if (obj["collider"] == null && (One("Rigidbody") ?? One("Rigidbody2D")) != null)
                Note("Rigidbody sem um colisor compatível deixou de ser simulado.");
        }

        void ApplySprite(JsonObject obj, UnityBlock sprite, List<JsonObject> result)
        {
            string guid = sprite.GuidOf("m_Sprite");
            string texture = MediaId(guid, "image");
            if (texture == "") { Note("Sprite sem imagem. Inclua o arquivo de imagem e mantenha o .meta ao lado."); return; }
            var doc = sources[guid];
            if (doc.Multiple) Note("Folha de sprites convertida em uma imagem. Ajuste os recortes com o editor de sprites.");
            if (sprite.Num("m_SortingOrder") != 0 || sprite.Num("m_SortingLayerID") != 0)
                Note("Confira a ordem de sobreposição dos sprites pelo eixo Z.");
            if (!dimensions.TryGetValue(guid, out var size))
            {
                using var image = TextureDecoder.Decode(doc.Resource!.Bytes());
                size = new Vector2(image.Width, image.Height) / doc.PixelsPerUnit;
                dimensions[guid] = size;
            }
            if (sprite.Num("m_DrawMode") != 0)
            {
                size = new(sprite.Read("m_Size", "x", size.X), sprite.Read("m_Size", "y", size.Y));
                Note("Sprite repetido ou fatiado estendido até o tamanho selecionado.");
            }
            var visual = obj;
            if (obj["mesh"] != null)
            {
                visual = Node("Sprite · " + obj.S("name"));
                visual["parent"] = obj.S("id");
                visual["renderLayer"] = obj["renderLayer"]!.DeepClone();
                result.Add(visual);
                Note("Este objeto já tinha uma malha. O sprite foi criado em um objeto filho.");
            }
            var mesh = Component("mesh"); mesh["shape"] = "sprite"; mesh["asset"] = texture; mesh["unlit"] = true;
            ReadSpriteLighting(sprite, mesh);
            mesh["spriteSize"] = new JsonArray(Math.Clamp(Math.Abs(size.X), .00001f, 1000000), Math.Clamp(Math.Abs(size.Y), .00001f, 1000000));
            mesh["spriteFlip"] = (sprite.Num("m_FlipX") != 0 ? 1 : 0) | (sprite.Num("m_FlipY") != 0 ? 2 : 0);
            mesh["color"] = sprite.ColorOf("m_Color"); mesh["opacity"] = Math.Clamp(sprite.Read("m_Color", "a", 1), 0, 1); mesh["cast"] = false;
            if (sprite.Num("m_Enabled", 1) == 0) mesh["enabled"] = false;
            visual["mesh"] = mesh;
        }

        static string? BuiltinShape(UnityBlock filter) =>
            filter.GuidOf("m_Mesh") is "0000000000000000e000000000000000" or "" ? filter.Ref("m_Mesh") switch
            {
                10202 => "box",
                10206 => "cylinder",
                10207 => "sphere",
                10208 => "capsule",
                10209 or 10210 => "plane",
                _ => null
            } : null;

        void ApplyMesh(JsonObject obj, UnityBlock filter, UnityBlock renderer, List<JsonObject> result)
        {
            string? shape = BuiltinShape(filter);
            if (shape == null)
            {
                var file = MediaId(filter.GuidOf("m_Mesh"), "model");
                if (file == "") { Note("Malha externa ausente. Importe o modelo GLB, glTF ou OBJ à parte."); return; }
                var model = Component("mesh");
                model["shape"] = "model"; model["asset"] = file; model["cast"] = renderer.Num("m_CastShadows", 1) != 0;
                if (renderer.Num("m_CastShadows", 1) is 2 or 3)
                    model["shadowMode"] = renderer.Num("m_CastShadows") == 2 ? "twoSided" : "only";
                if (renderer.Num("m_Enabled", 1) == 0) model["enabled"] = false;
                obj["mesh"] = model;
                Note("Modelo completo vinculado. Confira submalhas, escala e orientação.");
                if (renderer.Ref("m_Materials") != 0) Note("O modelo externo usa os materiais internos. O .mat fica na biblioteca.");
                return;
            }
            var mesh = Component("mesh");
            mesh["shape"] = shape; mesh["color"] = "#cccccc";
            if (renderer.Num("m_Enabled", 1) == 0) mesh["enabled"] = false;
            mesh["cast"] = renderer.Num("m_CastShadows", 1) != 0;
            if (renderer.Num("m_CastShadows", 1) is 2 or 3)
                mesh["shadowMode"] = renderer.Num("m_CastShadows") == 2 ? "twoSided" : "only";
            mesh["receive"] = renderer.Num("m_ReceiveShadows", 1) != 0;
            string guid = renderer.GuidOf("m_Materials");
            if (guid != "" && materials.TryGetValue(guid, out var coating))
            {
                BindSurface(mesh, coating);
                if (renderer.Num("m_ReceiveShadows", 1) == 0 && mesh.B("receive", true))
                {
                    mesh.Remove("material"); mesh["receive"] = false;
                    Note("Receber sombras desativado neste objeto. A aparência foi copiada sem vínculo.");
                }
            }
            else if (guid != "" && !guid.StartsWith("0000000000000000", StringComparison.Ordinal))
                Note("Material não localizado. Selecione o .mat junto com a cena e mantenha o .meta ao lado.");
            if (renderer["extraMaterials"] != "") Note("Somente o primeiro material da malha foi aplicado.");
            bool flat = filter.Ref("m_Mesh") == 10209;
            if (flat || shape is "cylinder" or "capsule")
            {
                // A escala da geometria original difere da primitiva unitaria.
                // Isole a correção visual para manter filhos e colisor na escala de autoria.
                var visual = Node("Geometria · " + obj.S("name"));
                visual["parent"] = obj.S("id");
                visual["renderLayer"] = obj["renderLayer"]!.DeepClone();
                visual["scale"] = flat ? new JsonArray(10, 10, 1) : new JsonArray(1, 2, 1);
                if (flat) visual["rotation"] = new JsonArray(-90, 0, 0);
                result.Add(visual);
                obj = visual;
            }
            obj["mesh"] = mesh;
        }
        void ApplyCollider(JsonObject obj, UnityBlock shape, UnityBlock? body)
        {
            var col = Component("collider");
            bool ball = shape.Kind is "SphereCollider" or "CircleCollider2D";
            bool capsule = shape.Kind is "CapsuleCollider" or "CapsuleCollider2D";
            bool flat = shape.Kind.EndsWith("2D", StringComparison.Ordinal);
            if (flat)
            {
                physics2d.Add(obj.S("id"));
                col["density"] = Math.Clamp(shape.Num("m_Density", 1), 0, 1e6f);
                if (body?.Kind == "Rigidbody2D")
                {
                    col["simulated"] = body.Num("m_Simulated", 1) != 0;
                    col["useAutoMass"] = body.Num("m_UseAutoMass") != 0;
                }
            }
            col["shape"] = capsule ? "capsule" : ball ? "sphere" : "box";
            col["sensor"] = shape.Num("m_IsTrigger") != 0;
            var scale = SceneData.Vec(obj["scale"], Vector3.One);
            // O núcleo gira centro, caixa e eixo da cápsula com o Transform.
            // Só o deslocamento é armazenado em unidades físicas já escaladas.
            var offset = Position(shape.Vector(flat ? "m_Offset" : "m_Center")) * scale;
            if (flat) offset.Z = 0;
            col["offset"] = Coordinates(offset);
            var size = Vector3.Abs(shape.Vector("m_Size", 1));
            var scaleAbs = Vector3.Max(Vector3.Abs(scale), new Vector3(.00001f));
            if (ball)
            {
                var radius = Math.Abs(shape.Num("m_Radius", .5f));
                size = new Vector3(2 * radius * MathF.Max(scaleAbs.X, MathF.Max(scaleAbs.Y, flat ? 0 : scaleAbs.Z))) / scaleAbs;
            }
            else if (capsule)
            {
                int source = flat ? shape.Num("m_Direction") == 1 ? 0 : 1
                    : Math.Clamp((int)shape.Num("m_Direction", 1), 0, 2);
                float radius = flat ? .5f * size[1 - source] * scaleAbs[1 - source]
                    : Math.Abs(shape.Num("m_Radius", .5f)) * Math.Max(scaleAbs[(source + 1) % 3], scaleAbs[(source + 2) % 3]);
                float height = flat ? size[source] : Math.Abs(shape.Num("m_Height", 2));
                float extent = Math.Max(0, .5f * height * scaleAbs[source] - radius);
                size = new Vector3(2 * radius);
                size[source] += 2 * extent;
                size /= scaleAbs;
                if (flat) size.Z = 1;
                col["capsuleAxis"] = "xyz"[source].ToString();
            }
            col["size"] = Coordinates(size);
            col["layer"] = 1 << (int)obj.N("renderLayer");
            if (body != null)
            {
                col["type"] = flat ? body.Num("m_BodyType") switch { 2 => "static", 1 => "kinematic", _ => "dynamic" }
                    : body.Num("m_IsKinematic") != 0 ? "kinematic" : "dynamic";
                col["gravity"] = flat ? body.Num("m_GravityScale", 1) : body.Num("m_UseGravity", 1) == 0 ? 0 : 1;
                col["mass"] = Math.Clamp(body.Num("m_Mass", 1), .001f, 100000);
                col["drag"] = Math.Clamp(body.Num("m_LinearDamping", body.Num("m_Drag")), 0, 1000);
                float detection = body.Num("m_CollisionDetection", body.Num("m_CollisionDetectionMode"));
                col["continuous"] = detection > 0;
                if (!flat && col.S("type") == "dynamic" && col.S("shape") == "box")
                {
                    col["solverIterations"] = Math.Clamp((int)body.Num("m_SolverIterations", 6), 1, 32);
                    col["solverVelocityIterations"] = Math.Clamp((int)body.Num("m_SolverVelocityIterations", 1), 1, 32);
                }
                if (!flat && detection == 3) col["speculative"] = true;
                else if (detection > 1) Note("Modo avançado de detecção convertido no CCD linear e angular da Somnium.");
                // Em 2D, X, Y e giro usam os bits 0, 1 e 2. No Rigidbody 3D,
                // a translação ocupa 1 a 3 e as travas de rotação ocupam 4 a 6.
                int constraints = (int)body.Num("m_Constraints");
                col["locks"] = flat ? constraints & 3 : (constraints >> 1) & 7;
                col["rotationLocks"] = flat ? constraints & 4 : (constraints >> 4) & 7;
                col["angularDamping"] = Math.Clamp(body.Num("m_AngularDamping", body.Num("m_AngularDrag", .05f)), 0, 1000);
                col["interpolation"] = body.Num("m_Interpolate") switch
                {
                    1 => "interpolate", 2 => "extrapolate", _ => "none"
                };
                if (!flat)
                {
                    if (body.Num("m_ImplicitCom", 1) == 0)
                        col["centerOfMass"] = Coordinates(Vector3.Clamp(Position(body.Vector("m_CenterOfMass")),
                            new Vector3(-1e6f), new Vector3(1e6f)));
                    if (body.Num("m_ImplicitTensor", 1) == 0)
                    {
                        col["inertiaTensor"] = Coordinates(Vector3.Clamp(body.Vector("m_InertiaTensor", 1),
                            Vector3.Zero, new Vector3(1e12f)));
                        col["inertiaTensorRotation"] = ConvertedRotation(body, "m_InertiaRotation");
                    }
                }
                Note("Corpo convertido com rotação. Revise a matriz de colisão e os volumes locais.");
            }
            obj["collider"] = col;
        }
    }
}
