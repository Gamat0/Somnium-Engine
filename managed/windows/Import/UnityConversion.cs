// SPDX-License-Identifier: MIT
using System.Numerics;
namespace Somnium.Windows;

internal sealed partial class Studio
{
    // Cada documento tem seu próprio espaço de IDs. Os IDs no projeto de
    // destino são novos, inclusive quando o mesmo prefab é usado duas vezes.
    internal sealed partial class UnityConversion
    {
        readonly JsonObject catalog, empty;
        readonly Dictionary<string, UnityDocument> sources = [];
        readonly Dictionary<string, JsonObject> prefabs = [], materials = [];
        readonly Dictionary<string, string> assets = [];
        readonly Dictionary<string, Vector2> dimensions = [];
        readonly Dictionary<string, string> backgrounds = [];
        readonly HashSet<string> physics2d = [];
        readonly HashSet<string> lights2d = [];
        readonly Dictionary<string, int> notes = new(StringComparer.Ordinal);
        readonly UnityDocument[] input;
        int blocksRead;
        internal JsonObject Draft { get; }
        internal List<JsonObject> Scenes { get; } = [];
        internal List<JsonObject> Prefabs { get; } = [];
        internal List<JsonObject> Materials { get; } = [];
        internal List<JsonObject> Standalone { get; } = [];
        internal IReadOnlyDictionary<string, int> Notes => notes;
        internal UnityRenderSettings? RenderSettings => input.FirstOrDefault(d => d.RenderSettings != null)?.RenderSettings;
        internal int Instances { get; private set; }
        internal int LinkedMedia => Reused ? Standalone.Count : assets.Values.Concat(baked.Values).Distinct(StringComparer.Ordinal).Count();
        internal int Objects => Scenes.Concat(Prefabs).Sum(s => s.A("entities").Count);
        internal UnityConversion(JsonObject original, JsonObject catalog, JsonObject emptyScene, UnityDocument[] input, PortPlan? port = null, bool explicitCopy = false)
        {
            this.catalog = catalog; empty = emptyScene; this.input = input;
            Draft = original.DeepClone().AsObject();
            string fingerprint = BatchKey(original, input);
            if (!explicitCopy && FindBatch(fingerprint))
            {
                if (input.Any(d => d.GravitySource != null))
                    Note("A gravidade das cenas existentes e os limites 2D foram mantidos. " +
                        "Importe uma cópia para usar os ajustes atuais da origem.");
                return;
            }
            foreach (var warning in input.SelectMany(doc => doc.ImportNotes)) Note(warning);
            if (port != null)
            {
                eventMethods = port.NativeMethods;
                foreach (var warning in port.Warnings) Note(warning);
                foreach (var link in port.Existing) byScriptGuid.Add(link.File.Guid, link);
                foreach (var file in port.Files)
                {
                    var source = file.Source.ToJson(); Draft.A("scripts").Add(source); Scripts.Add(source);
                    if (file.File.Guid != "") byScriptGuid.Add(file.File.Guid, file);
                    else Note("Script sem .meta. Anexe o componente no Inspetor.");
                }
                if (Scripts.Count > 0) Note("C# compilado. Revise entrada, eixos e comportamento antes de jogar.");
            }
            foreach (var source in input) if (source.Guid != "") sources.Add(source.Guid, source);
            foreach (var file in input.Where(d => d.Extension == ".mat")) ReadMaterial(file);
            foreach (var graph in input.Where(d => d.Extension == ".shadergraph" && !usedGraphs.Contains(d.Guid))) ReadMaterial(graph);
            foreach (var sub in input.Where(d => d.Extension == ".shadersubgraph" && !usedGraphs.Contains(d.Guid)))
                Note(sub.Title + ".shadersubgraph sem ligação. Inclua o .shadergraph que usa o subgrafo e os arquivos .meta.");
            foreach (var file in input.Where(d => d.Extension == ".prefab")) ReadPrefab(file);
            foreach (var file in input.Where(d => d.Extension == ".unity")) ReadScene(file);
            foreach (var file in input.Where(d => UnityDocument.PhysicsExtension(d.Extension) ||
                d.Extension == ".asset" && d.Blocks.Any(UnityDocument.PhysicsBlock)))
                if (!usedContactMaterials.Contains(file))
                    Note(file.Title + file.Extension + " sem colisor vinculado. Inclua uma cena ou prefab e o .meta do material físico.");
            foreach (var profile in input.Where(d => d.Extension == ".asset" && !d.Blocks.Any(UnityDocument.PhysicsBlock) &&
                !usedProfiles.Contains(d.Guid)))
                Note(profile.Title + ".asset sem Volume vinculado. Inclua a cena .unity e os arquivos .meta.");
            foreach (var media in input.Where(d => d.Resource != null && d.Resource.Kind != "script" && !assets.ContainsKey(d.Guid)))
            {
                if (media.PackagePath == null)
                {
                    if (!usedCollisionModels.Contains(media.Guid))
                        Note("Recurso sem vínculo deixado de fora. Confira os arquivos .meta.");
                    continue;
                }
                int before = Draft.A("assets").Count;
                string key = MediaId(media.Guid, media.Resource!.Kind);
                if (before == Draft.A("assets").Count) Note("Recurso idêntico reutilizado. " + media.PackagePath);
                else if (Draft.Item("assets", key) is JsonObject file) Standalone.Add(file);
            }
            if (Scenes.Count + Prefabs.Count + Materials.Count + Scripts.Count + Standalone.Count == 0)
                throw new InvalidDataException(notes.Keys.FirstOrDefault() ?? "Inclua uma cena, um prefab, material ou script C#.");
            RecordBatch(fingerprint, explicitCopy);
            if (System.Text.Encoding.UTF8.GetByteCount(Draft.ToJsonString()) > 96L * 1024 * 1024)
                throw new InvalidDataException("O projeto resultante excede o limite de 96 MiB.");
        }
        string MediaId(string guid, string kind)
        {
            if (guid == "" || !sources.TryGetValue(guid, out var doc) || doc.Resource is not AssetPayload payload || payload.Kind != kind) return "";
            if (assets.TryGetValue(guid, out var known)) return known;
            var resource = Draft.Objects("assets").FirstOrDefault(x => x.S("data") == payload.Content);
            if (resource == null)
            {
                resource = payload.Object(Id(), Unique("assets", payload.Name)); Draft.A("assets").Add(resource);
            }
            string key = resource.S("id");
            assets.Add(guid, key);
            return key;
        }
        void Note(string text) => notes[text] = notes.GetValueOrDefault(text) + 1;
        static string Short(string name, string fallback)
        {
            name = name.Trim().Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
            if (name.Length == 0) return fallback;
            if (name.Length > 230) name = name[..(char.IsHighSurrogate(name[229]) ? 229 : 230)];
            return name;
        }
        string Unique(string kind, string name)
        {
            string stem = Short(name, "Importado"), title = stem;
            var names = Draft.Objects(kind).Select(x => x.S("name")).ToHashSet(StringComparer.OrdinalIgnoreCase);
            for (int i = 2; names.Contains(title); i++) title = $"{stem} ({i})";
            return title;
        }
        JsonObject Component(string key) => catalog["defaults"]![key]!.DeepClone().AsObject();
        JsonObject Node(string name)
        {
            var obj = catalog["entity"]!.DeepClone().AsObject();
            obj["id"] = Id(); obj["name"] = Short(name, "Objeto"); return obj;
        }
        void ReadMaterial(UnityDocument doc)
        {
            var m = doc.GraphText != null ? new UnityBlock("Material", 0) :
                doc.Blocks.FirstOrDefault(o => o.Kind == "Material") ?? throw new InvalidDataException(doc.Title + " sem Material.");
            JsonObject result = new() { ["name"] = Unique("materials", m.Name("m_Name", doc.Title)), ["id"] = Id() };
            CopySurface(result, Component("mesh"));
            var graph = doc.GraphText != null ? doc : sources.GetValueOrDefault(m.GuidOf("m_Shader"));
            if (graph?.Extension == ".shadersubgraph")
            {
                Note(doc.Title + " · Um subgrafo não pode ser usado como shader de um material."); return;
            }
            if (graph?.GraphText != null)
            {
                if (!ReadGraph(result, graph, m)) return;
            }
            else
            {
                if (m.Ref("m_Shader") == -6465566751694194690)
                {
                    Note(doc.Title + " · Material omitido. Inclua também o .shadergraph com seu .meta para resolver as ligações.");
                    return;
                }
                ConvertSurface(result, m);
            }
            Draft.A("materials").Add(result); Materials.Add(result);
            if (doc.GraphText != null) Note("Material criado a partir dos valores padrão do Shader Graph.");
            else if (doc.Guid != "") materials.Add(doc.Guid, result);
            else Note("Material sem .meta associado. Aplique-o manualmente.");
        }
        void ReadPrefab(UnityDocument doc)
        {
            var list = Build(doc, new HashSet<UnityDocument>(), null);
            var roots = list.Where(o => o.S("parent") == "").ToList();
            if (roots.Count != 1) throw new InvalidDataException("O prefab " + doc.Title + " precisa de uma única raiz.");
            list.Remove(roots[0]); list.Insert(0, roots[0]);
            JsonObject model = new()
            {
                ["id"] = Id(),
                ["name"] = Unique("prefabs", doc.Title),
                ["entities"] = new JsonArray(list.ToArray())
            };
            if (list.Count > 4096) throw new InvalidDataException("O prefab ultrapassa 4.096 objetos.");
            Draft.A("prefabs").Add(model); Prefabs.Add(model);
            if (doc.Guid != "") prefabs.Add(doc.Guid, model);
        }
        void ReadScene(UnityDocument doc)
        {
            var suns = new Dictionary<long, JsonObject>();
            var list = Build(doc, new HashSet<UnityDocument>(), null, suns: suns);
            // Um relatório anexado à mão a uma cena avulsa não identifica sua origem.
            if (doc.GravitySource != null && RenderSettings?.CommonLdr32 == true)
                foreach (var item in list)
                    if (item["camera"] is JsonObject view && view.S("pipelineData") == "urp")
                    {
                        view["colorGradingMode"] = "ldr";
                        view["colorGradingLutSize"] = 32;
                    }
            var scene = empty.DeepClone().AsObject();
            var fallback = scene.Objects("entities").First(o => o["camera"] != null).DeepClone().AsObject();
            scene["id"] = Id(); scene["name"] = Unique("scenes", doc.Title);
            scene.Remove("editorView");
            scene.Remove("sun");
            scene.Remove("skyImage");
            scene["sky"] = "clear";
            var byId = list.ToDictionary(o => o.S("id"));
            bool Active(JsonObject o)
            {
                int n = 0;
                while (o.B("active", true))
                {
                    if (o.S("parent") == "") return true;
                    if (++n > 64 || !byId.TryGetValue(o.S("parent"), out var parent)) return false;
                    o = parent;
                }
                return false;
            }
            var camera = list.Where(o => o["camera"] is JsonObject c && c.B("enabled", true) &&
                c.S("renderType") != "overlay" && Active(o)).OrderByDescending(o => o.S("tag") == "MainCamera").FirstOrDefault();
            bool has2d = list.Any(e => physics2d.Contains(e.S("id")) || e["mesh"].S("shape") == "sprite");
            // O modelo 2D do URP começa sem sprites nem colisores. Use Light2D como
            // indício adicional apenas se não houver câmera em perspectiva, luz ou física 3D.
            if (!has2d && list.Any(e => lights2d.Contains(e.S("id")) && Active(e)))
                has2d = (camera == null || camera["camera"].S("projection") == "orthographic")
                    && !list.Any(e => (Has3DLight(e) || e["collider"] != null) && Active(e));
            CheckLightLayers(list.Where(e => e["light"].S("type") is "global2d" or "spot2d" &&
                e["light"].B("enabled", true) && Active(e)));
            bool bodies3d = list.Any(e => e["collider"] != null && !physics2d.Contains(e.S("id")));
            bool bodies2d = list.Any(e => e["collider"] != null && physics2d.Contains(e.S("id")));
            bool flat = has2d && !bodies3d && (bodies2d || !list.Any(e => e["mesh"] != null && e["mesh"].S("shape") != "sprite"));
            if (bodies2d && bodies3d)
            {
                foreach (var e in list.Where(o => physics2d.Contains(o.S("id"))))
                    if (e["collider"]?["joint"] is JsonObject joint && joint.S("kind") == "hinge")
                        e["collider"]!.AsObject().Remove("joint");
                Note("Há corpos 2D e 3D na mesma cena. A simulação usará 3D. A gravidade 3D vale para a cena toda, sem o limite 2D. " +
                    "Separe os objetos 2D para importar as dobradiças deles.");
            }
            scene["mode"] = flat ? "2D" : "3D";
            UnitySceneGravity.Apply(doc, flat, scene, Note);
            if (camera == null)
            {
                fallback["id"] = Id(); fallback["name"] = "Câmera da Somnium";
                if (flat)
                {
                    fallback["position"] = new JsonArray(0, 0, 10);
                    fallback["rotation"] = new JsonArray(0, 0, 0);
                    fallback["camera"]!["projection"] = "orthographic";
                }
                camera = fallback; list.Add(fallback); Note("Adicionada câmera de jogo. Ajuste o enquadramento.");
            }
            if (!flat && !list.Any(o => Has3DLight(o) && Active(o))) Note("Cena sem luz ativa. Foi mantida a luz ambiente.");
            scene["camera"] = camera.S("id");
            if (backgrounds.TryGetValue(camera.S("id"), out var color)) scene["background"] = color;
            var settings = doc.Blocks.FirstOrDefault(o => o.Kind == "RenderSettings");
            if (settings != null)
            {
                scene["fog"] = 0;
                if (settings.Ref("m_Sun") is long sourceId && sourceId != 0)
                {
                    if (suns.TryGetValue(sourceId, out var sun)) scene["sun"] = sun.S("id");
                    else Note("Sol ausente ou incompatível. Seleção automática da luz direcional.");
                }
                {
                    bool on = settings.Num("m_Fog") != 0;
                    string mode = settings.Num("m_FogMode", 3) switch { 1 => "linear", 2 => "exp", _ => "exp2" };
                    scene["fogMode"] = mode;
                    scene["fogColor"] = settings.ColorOf("m_FogColor", scene.S("background"));
                    float density = Math.Clamp(settings.Num("m_FogDensity", .01f), 0, 1);
                    scene["fog"] = !on ? 0 : mode == "linear" ? 1 : density;
                    if (!on || mode == "linear") scene["fogDensity"] = density;
                    float start = Math.Clamp(settings.Num("m_LinearFogStart"), 0, 999999);
                    scene["fogStart"] = start;
                    scene["fogEnd"] = Math.Clamp(settings.Num("m_LinearFogEnd", 300), start + .1f, 1e6f);
                }
                scene["ambient"] = settings.ColorOf("m_AmbientSkyColor", scene.S("ambient"));
                scene["ambientGround"] = settings.Num("m_AmbientMode") == 3 ? scene.S("ambient")
                    : settings.ColorOf("m_AmbientGroundColor", scene.S("ambient"));
                if (settings.Num("m_AmbientMode") == 1)
                    Note("Gradiente ambiente aproximado por céu e chão, sem a faixa intermediária.");
                if (settings.Ref("m_SkyboxMaterial") != 0 && !backgrounds.ContainsKey(camera.S("id")))
                {
                    scene["sky"] = "skybox";
                    Note("Material de céu aproximado pelo Skybox procedural da Somnium.");
                }
                if (settings.Ref("m_CustomReflection") != 0)
                    Note("Reflexos de cubemap substituídos pela iluminação ambiente.");
                scene["power"] = Math.Clamp(settings.Num("m_AmbientIntensity", 1), 0, 100);
            }
            if (list.Count > 8192) throw new InvalidDataException("A cena ultrapassa 8.192 objetos.");
            ImportVolumes(scene, byId);
            scene["entities"] = new JsonArray(list.ToArray());
            Draft.A("scenes").Add(scene); Scenes.Add(scene);
        }

        List<JsonObject> Build(UnityDocument doc, HashSet<UnityDocument> stack, UnityBlock? instance,
            Dictionary<long, JsonObject>? cameras = null, Dictionary<long, JsonObject>? suns = null,
            EventScope? eventScope = null, EventScope? parentScope = null)
        {
            var links = eventScope ?? new EventScope(doc.Guid, []);
            if (stack.Count >= 12 || !stack.Add(doc)) throw new InvalidDataException("Recursão de prefabs inválida em " + doc.Title + ".");
            if ((blocksRead += doc.Blocks.Length) > 220000) throw new InvalidDataException("A composição dos prefabs excede o limite de importação.");
            foreach (var block in doc.Blocks)
                if (block.Persistent != null) ReserveEvents(block.Persistent.Values.Sum(rows => rows.Count));
            var overrides = instance?.Changes.ToLookup(c => c.Target);
            var entries = doc.Blocks.Select(b => overrides?.Contains(b.FileId) == true ? b.WithChanges(overrides[b.FileId]) : b).ToList();
            // Um emissor ou receptor removido da instância não deve voltar
            // a executar nem ser substituído por outro script do mesmo tipo.
            if (instance?.RemovedComponents is { } removed)
                entries.RemoveAll(b => (b.Kind is "MonoBehaviour" or "HingeJoint" or "HingeJoint2D" or "Rigidbody" or "Rigidbody2D"
                    or "MeshCollider" or "SphereCollider" or "BoxCollider" or "CapsuleCollider" or "CapsuleCollider2D"
                    or "CircleCollider2D" or "BoxCollider2D") && !b.Stripped &&
                    (removed.Contains((b.FileId, doc.Guid)) || removed.Contains((b.FileId, ""))));
            var components = entries.Where(c => !c.Stripped).ToLookup(c => c.Ref("m_GameObject"));
            var result = new List<JsonObject>();
            var byTransform = new Dictionary<long, JsonObject>();
            cameras ??= [];
            var pendingStacks = new List<(JsonObject Camera, List<long> References)>();
            var sunAliases = entries.Where(b => b.Stripped && b.Kind == "Light").ToLookup(b => b.Ref("m_PrefabInstance"));
            var cameraAliases = entries.Where(b => b.Stripped && b.Kind == "Camera").ToLookup(b => b.Ref("m_PrefabInstance"));
            var hierarchy = new List<(JsonObject Node, long Parent)>();
            var aliases = entries.Where(b => b.Stripped && b.Kind is "Transform" or "RectTransform").ToLookup(b => b.Ref("m_PrefabInstance"));
            var gameObjects = entries.Where(b => b.Kind == "GameObject" && !b.Stripped).ToList();
            var instances = new Dictionary<long, JsonObject>();
            var owners = gameObjects.ToDictionary(x => x.FileId, _ => Id());
            // O Inspetor guarda o ID do dono. A VM resolve Transform, script ou componente
            // nativo pelo tipo declarado após ligar os componentes de toda a cena.
            foreach (var game in gameObjects)
                foreach (var component in components[game.FileId])
                    owners.TryAdd(component.FileId, owners[game.FileId]);
            foreach (var game in gameObjects)
            {
                var fields = components[game.FileId].ToList();
                var t = fields.FirstOrDefault(o => o.Kind is "Transform" or "RectTransform");
                var e = Node(game.Name("m_Name", "Objeto"));
                e["id"] = owners[game.FileId];
                result.Add(e);
                e["active"] = game.Num("m_IsActive", 1) != 0;
                var tag = Short(game.Name("m_TagString"), "");
                e["tag"] = tag == "Untagged" ? "" : tag;
                int layer = (int)game.Num("m_Layer");
                if (layer is < 0 or > 15) { layer = 0; Note("Camada acima de 15 convertida para a camada inicial."); }
                e["renderLayer"] = layer;
                if (t != null)
                {
                    byTransform.Add(t.FileId, e);
                    hierarchy.Add((e, t.Ref("m_Father")));
                    ApplyTransform(e, t);
                    if (t.Kind == "RectTransform") Note("RectTransform convertido em transformação simples. Revise a interface.");
                }
                else Note("Objeto sem Transform. Foi usada a origem.");
                ApplyComponents(e, fields, result, doc);
                foreach (var hinge in fields.Where(IsHinge))
                {
                    // Referências substituídas pela instância pertencem ao arquivo externo ao prefab.
                    bool external = overrides?[hinge.FileId].Any(c => IsConnectedBody(c.Key)) == true;
                    hinges.Add((e, hinge, external ? parentScope ?? links : links));
                }
                if (suns != null && e["light"].S("type") == "sun")
                    suns[fields.First(b => b.Kind == "Light" && b.Num("m_Enabled", 1) != 0).FileId] = e;
                ApplyCameraData(e, fields, owners, cameras, pendingStacks);
                CollectVolumes(e, fields);
                AttachScripts(e, fields, owners, instances);
            }
            links.Register(entries, owners, instances, result);
            var stripped = entries.Where(b => b.Stripped).ToLookup(b => b.Ref("m_PrefabInstance"));
            foreach (var item in entries.Where(b => b.Kind == "PrefabInstance" && !b.Stripped))
            {
                var guid = item.GuidOf("m_SourcePrefab");
                long parent = item.Ref("m_TransformParent");
                JsonObject root;
                if (guid != "" && sources.TryGetValue(guid, out var source) && source.Extension == ".prefab")
                {
                    var prefabCameras = new Dictionary<long, JsonObject>();
                    var prefabSuns = suns == null ? null : new Dictionary<long, JsonObject>();
                    var childScope = new EventScope(source.Guid, links.Emitters);
                    var nodes = Build(source, stack, item, prefabCameras, prefabSuns, childScope, links);
                    LinkInstance(links, childScope, item, stripped[item.FileId]);
                    if (prefabSuns != null)
                        foreach (var alias in sunAliases[item.FileId])
                        {
                            const string field = "m_CorrespondingSourceObject";
                            if (alias.GuidOf(field) == guid && prefabSuns.TryGetValue(alias.Ref(field), out var sun))
                                suns![alias.FileId] = sun;
                        }
                    foreach (var alias in cameraAliases[item.FileId])
                    {
                        const string field = "m_CorrespondingSourceObject";
                        if (alias.GuidOf(field) == guid && prefabCameras.TryGetValue(alias.Ref(field), out var camera))
                            cameras.Add(alias.FileId, camera);
                    }
                    var roots = nodes.Where(n => n.S("parent") == "").ToList();
                    if (roots.Count != 1) throw new InvalidDataException("Prefabricado com raiz inválida em " + source.Title);
                    root = roots[0]; nodes.Remove(root); nodes.Insert(0, root);
                    if (doc.Extension == ".unity" && prefabs.TryGetValue(guid, out var prefab))
                    {
                        var models = prefab.Objects("entities").ToArray();
                        if (nodes.Count == models.Length)
                        {
                            root["prefab"] = prefab.S("id");
                            for (int i = 0; i < nodes.Count; i++) nodes[i]["prefabLink"] = new JsonObject
                            {
                                ["root"] = root.S("id"),
                                ["source"] = models[i].S("id")
                            };
                        }
                        else Note("Instância com componentes alterados importada sem vínculo.");
                    }
                    else Note("Prefab aninhado incorporado à hierarquia do pai.");
                    result.AddRange(nodes); Instances++;
                    if (item["removed"] != "") Note("A instância altera a lista de componentes. Confira os objetos removidos.");
                    HashSet<long>? lightIds = null;
                    foreach (var change in item.Changes)
                    {
                        if (KnownChange(change.Key)) continue;
                        if (HingeOverride(change.Key) && childScope.Objects.TryGetValue(change.Target, out var target) &&
                            target.Source.Kind is "HingeJoint" or "HingeJoint2D") continue;
                        if (LightOverride(change.Key) && (lightIds ??= source.Blocks.Where(IsLight2D).Select(b => b.FileId).ToHashSet()).Contains(change.Target))
                            continue;
                        Note("Substituição de prefab não traduzida. Revise os dados."); break;
                    }
                }
                else
                {
                    root = Node("Prefab não localizado");
                    var values = new UnityBlock("Transform", 0);
                    foreach (var (_, key, val) in item.Changes) values.Fields[key] = val;
                    ApplyTransform(root, values);
                    root["name"] = Short(values.Name("m_Name"), root.S("name")); result.Add(root);
                    Note("Prefab externo ausente. Selecione também o .prefab com seu .meta.");
                }
                hierarchy.Add((root, parent));
                foreach (var alias in aliases[item.FileId])
                {
                    byTransform[alias.FileId] = root;
                    Note("Referência de Transform externo conectada à raiz da instância.");
                }
                if (result.Count > 8192) throw new InvalidDataException("Muitas instâncias na cena.");
            }
            // Scripts acrescentados só à instância têm o fileID da cena e
            // pertencem a um GameObject abreviado (stripped) do prefab.
            var additions = new List<UnityBlock>();
            foreach (var alias in entries.Where(b => b.Stripped && b.Kind == "GameObject"))
            {
                if (!links.Objects.TryGetValue(alias.FileId, out var endpoint)) continue;
                owners[alias.FileId] = endpoint.Owner.S("id");
                foreach (var hinge in components[alias.FileId].Where(IsHinge))
                {
                    owners[hinge.FileId] = owners[alias.FileId];
                    hinges.Add((endpoint.Owner, hinge, links));
                    additions.Add(hinge);
                }
                foreach (var extra in components[alias.FileId].Where(b => b.Kind == "MonoBehaviour"))
                {
                    owners[extra.FileId] = owners[alias.FileId];
                    additions.Add(extra);
                }
            }
            if (additions.Count != 0)
            {
                foreach (var group in additions.GroupBy(b => b.Ref("m_GameObject")))
                    AttachScripts(links.Objects[group.Key].Owner, group.Where(b => b.Kind == "MonoBehaviour").ToList(), owners, instances);
                links.Register(additions, owners, instances, result);
            }
            ResolveCameraStacks(cameras, pendingStacks);
            foreach (var (child, parent) in hierarchy)
            {
                if (parent == 0) continue;
                if (byTransform.TryGetValue(parent, out var target)) child["parent"] = target.S("id");
                else Note("Pai não localizado. O objeto ficou na raiz.");
            }
            foreach (var child in result) if (child.S("parent") != "" && child.Remove("collider"))
                Note("Colisor filho omitido. Mova a física para uma raiz.");
            // Só agora todos os corpos e aliases estão resolvidos e as raízes são conhecidas.
            if (eventScope == null)
            {
                foreach (var (owner, hinge, scope) in hinges) ApplyHinge(owner, hinge, scope);
                hinges.Clear();
                LinkEvents(links.Emitters);
            }
            if (result.Count == 0 && doc.Extension == ".prefab") throw new InvalidDataException(doc.Title + " não contém uma hierarquia.");
            stack.Remove(doc);
            return result;
        }
        static bool KnownChange(string key) => key.StartsWith("m_Local", StringComparison.Ordinal)
            || key is "m_Name" or "m_TagString" or "m_Layer" or "m_IsActive" or "m_Enabled" or "m_RootOrder" or "m_Materials.Array.data[0]";
        static Vector3 Position(Vector3 v) => new(v.X, v.Y, -v.Z);
        static void ApplyTransform(JsonObject obj, UnityBlock t)
        {
            obj["position"] = Coordinates(Position(t.Vector("m_LocalPosition")));
            obj["scale"] = Coordinates(t.Vector("m_LocalScale", 1));
            obj["rotation"] = ConvertedRotation(t, "m_LocalRotation");
        }
        // Refletir Z muda os sinais de X e Y do quatérnio. A base local de
        // inércia e a transformação precisam usar a mesma convenção de eixos.
        static JsonArray ConvertedRotation(UnityBlock t, string key)
        {
            Quaternion q = new(-t.Read(key, "x"), -t.Read(key, "y"), t.Read(key, "z"), t.Read(key, "w", 1));
            if (!float.IsFinite(q.LengthSquared()) || q.LengthSquared() < 1e-10f) q = Quaternion.Identity;
            return Coordinates(Euler(Matrix4x4.CreateFromQuaternion(Quaternion.Normalize(q))));
        }
    }
}
