// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal static partial class GltfConverter
{
    // Uma view fora de um buffer poderia passar a apontar para o buffer
    // vizinho ao juntá-los. Também verificamos os accessors antes de criar
    // views para as imagens, para que elas nunca validem um índice antigo.
    static void ValidateData(JsonObject doc, JsonArray views)
    {
        var accessors = List(doc, "accessors", true);
        JsonObject Access(JsonNode? reference) => accessors[Index(reference, accessors.Count)]!.AsObject();
        void Range(JsonObject item, int size, int count, int unit, bool tight)
        {
            var view = views[Index(item["bufferView"], views.Count)]!.AsObject();
            if (tight && view["byteStride"] != null) throw Invalid("Os dados esparsos precisam ser contíguos.");
            int stride = view["byteStride"] == null ? size : Index(view["byteStride"]);
            int start = Offset(item);
            if (stride < size || start % unit != 0 || (start + (long)Offset(view)) % unit != 0 ||
                start + (count - 1L) * stride + size > Length(view))
                throw Invalid("Atributo desalinhado ou maior que a bufferView.");
        }

        long expansion = 0;
        foreach (var a in accessors.Cast<JsonObject>())
        {
            int component = Index(a["componentType"]);
            int unit = component switch
            {
                5120 or 5121 => 1,
                5122 or 5123 => 2,
                5125 or 5126 => 4,
                _ => throw Invalid("Componente de accessor desconhecido.")
            };
            int size = a.S("type") switch
            {
                "SCALAR" => unit,
                "VEC2" => unit * 2,
                "VEC3" => unit * 3,
                "VEC4" => unit * 4,
                "MAT2" => Align(unit * 2) * 2,
                "MAT3" => Align(unit * 3) * 3,
                "MAT4" => unit * 16,
                _ => throw Invalid("Tipo de accessor desconhecido.")
            };
            int count = Index(a["count"]);
            if (count is < 1 or > 6_000_000 || a["normalized"]?.GetValue<bool>() == true && component is 5125 or 5126)
                throw Invalid("Contagem ou normalização inválida no accessor.");
            if (a["bufferView"] != null) Range(a, size, count, unit, false);
            else if (Offset(a) != 0) throw Invalid("Deslocamento sem bufferView.");
            if (a["sparse"] == null && a["bufferView"] != null) continue;
            expansion += size * (long)count;
            if (expansion > 128L * 1024 * 1024) throw Invalid("Atributos esparsos excedem 128 MiB.");
            if (a["sparse"] == null) continue;
            if (a["sparse"] is not JsonObject sparse || sparse["indices"] is not JsonObject indices ||
                sparse["values"] is not JsonObject values) throw Invalid("Atributo esparso incompleto.");
            int changed = Index(sparse["count"], count + 1);
            if (changed == 0) throw Invalid("Atributo esparso vazio.");
            int width = Index(indices["componentType"]) switch
            {
                5121 => 1,
                5123 => 2,
                5125 => 4,
                _ => throw Invalid("Índices esparsos inválidos.")
            };
            Range(indices, width, changed, width, true);
            Range(values, size, changed, unit, true);
        }

        var materials = List(doc, "materials");
        int indexBudget = 24_000_000;
        foreach (var mesh in List(doc, "meshes", true).Cast<JsonObject>())
            foreach (var p in List(mesh, "primitives", true).Cast<JsonObject>())
            {
                if (p["extensions"]?["KHR_draco_mesh_compression"] != null)
                    throw Invalid("Exporte a malha sem compressão Draco.");
                if (p["attributes"] is not JsonObject fields || p["mode"] != null && Index(p["mode"]) != 4)
                    throw Invalid("Use malhas trianguladas.");
                var position = Access(fields["POSITION"]);
                if (position.S("type") != "VEC3" || Index(position["componentType"]) != 5126 ||
                    position["sparse"] != null || position["bufferView"] == null)
                    throw Invalid("Use posições VEC3 de ponto flutuante, sem compressão ou dados esparsos.");
                int vertices = Index(position["count"]);
                void Compare(JsonObject attributes, bool morph = false)
                {
                    foreach (var (key, id) in attributes)
                    {
                        var attribute = Access(id);
                        if (Index(attribute["count"]) != vertices)
                            throw Invalid("A contagem de vértices não coincide entre os atributos.");
                        string type = attribute.S("type");
                        if (key == "NORMAL" && type != "VEC3" || key == "TEXCOORD_0" && type != "VEC2" ||
                            key == "COLOR_0" && type is not ("VEC3" or "VEC4") ||
                            morph && key is "POSITION" or "NORMAL" && (type != "VEC3" || Index(attribute["componentType"]) != 5126))
                            throw Invalid("Formato incompatível para o atributo " + key + ".");
                    }
                }
                Compare(fields);
                var targets = List(p, "targets");
                if (targets.Count > 256 || (long)targets.Count * vertices > 32_000_000)
                    throw Invalid("A malha tem alvos de deformação demais.");
                foreach (var target in targets.Cast<JsonObject>()) Compare(target, true);
                int length = p["indices"] == null ? vertices : Index(Access(p["indices"])["count"]);
                if (length % 3 != 0 || (indexBudget -= length) < 0)
                    throw Invalid("Quantidade de índices fora do limite para triângulos.");
                if (p["material"] != null) Index(p["material"], materials.Count);
            }
    }

    static void ValidateScene(JsonObject doc)
    {
        var nodes = List(doc, "nodes", true);
        if (nodes.Count > 262144) throw Invalid("Quantidade de nós acima do limite.");
        var meshes = doc.A("meshes");
        var accessors = doc.A("accessors");
        var skins = List(doc, "skins");
        var parent = Enumerable.Repeat(-1, nodes.Count).ToArray();
        var weights = new int[nodes.Count];
        JsonObject Access(JsonNode? id) => accessors[Index(id, accessors.Count)]!.AsObject();
        void CheckWeights(JsonNode? entry, int count)
        {
            if (entry?["weights"] != null && entry.A("weights").Count != count)
                throw Invalid("A quantidade de pesos difere do número de alvos de deformação.");
        }
        var targets = new int[meshes.Count];
        for (int i = 0; i < meshes.Count; ++i)
        {
            var primitives = meshes[i].A("primitives");
            targets[i] = primitives[0].A("targets").Count;
            if (primitives.Any(p => p.A("targets").Count != targets[i])) throw Invalid("Alvos de deformação incompatíveis.");
            CheckWeights(meshes[i], targets[i]);
        }
        for (int i = 0; i < nodes.Count; ++i)
        {
            var node = nodes[i]!;
            foreach (var id in node.A("children"))
            {
                int child = Index(id, nodes.Count);
                if (parent[child] >= 0) throw Invalid("Um nó pertence a mais de um pai.");
                parent[child] = i;
            }
            if (node["mesh"] != null) weights[i] = targets[Index(node["mesh"], meshes.Count)];
            CheckWeights(node, weights[i]);
            if (node["skin"] != null) Index(node["skin"], skins.Count);
        }
        for (int i = 0; i < parent.Length; ++i)
            for (int at = i, depth = 0; at >= 0; at = parent[at])
                if (++depth > 129) throw Invalid("Hierarquia circular ou profunda demais.");
        if (doc["scenes"] == null)
        {
            if (doc["scene"] != null) throw Invalid("A cena indicada não existe.");
            // Um exportador pode emitir somente uma árvore de nós.
            JsonArray roots = [];
            for (int i = 0; i < parent.Length; ++i) if (parent[i] < 0) roots.Add(i);
            doc["scenes"] = new JsonArray(new JsonObject { ["nodes"] = roots });
            doc["scene"] = 0;
        }
        var scenes = List(doc, "scenes", true);
        if (doc["scene"] != null) Index(doc["scene"], scenes.Count);
        foreach (var scene in scenes)
            foreach (var root in scene.A("nodes"))
                if (parent[Index(root, nodes.Count)] >= 0) throw Invalid("A raiz de uma cena não pode ser filha de outro nó.");
        foreach (var skin in skins)
        {
            var joints = skin.A("joints");
            if (joints.Count is < 1 or > 65536 || joints.Select(id => Index(id, nodes.Count)).Distinct().Count() != joints.Count)
                throw Invalid("A lista de articulações está vazia, é grande demais ou contém repetições.");
            if (skin!["skeleton"] != null) Index(skin["skeleton"], nodes.Count);
            if (skin["inverseBindMatrices"] != null)
            {
                var bind = Access(skin["inverseBindMatrices"]);
                if (bind.S("type") != "MAT4" || Index(bind["componentType"]) != 5126 || Index(bind["count"]) < joints.Count)
                    throw Invalid("Matrizes de ligação incompatíveis com o esqueleto.");
            }
        }
        foreach (var clip in List(doc, "animations").Cast<JsonObject>())
        {
            var samplers = List(clip, "samplers", true);
            foreach (var channel in List(clip, "channels", true).Cast<JsonObject>())
            {
                var sampler = samplers[Index(channel["sampler"], samplers.Count)]!;
                var keys = Access(sampler["input"]);
                var values = Access(sampler["output"]);
                string mode = sampler.S("interpolation", "LINEAR");
                if (keys.S("type") != "SCALAR" || Index(keys["componentType"]) != 5126 ||
                    mode is not ("LINEAR" or "STEP" or "CUBICSPLINE")) throw Invalid("Amostragem de animação inválida.");
                if (channel["target"] is not JsonObject target) throw Invalid("Canal de animação incompleto.");
                if (target["node"] == null) continue;
                int index = Index(target["node"], nodes.Count);
                string path = target.S("path");
                string expected = path switch
                {
                    "rotation" => "VEC4",
                    "translation" or "scale" => "VEC3",
                    "weights" => "SCALAR",
                    _ => throw Invalid("Canal de animação não suportado.")
                };
                long samples = (long)Index(keys["count"]) * (mode == "CUBICSPLINE" ? 3 : 1);
                if (path == "weights") samples *= weights[index];
                if (samples != Index(values["count"]) || values.S("type") != expected)
                    throw Invalid("Amostras incompatíveis com o canal de animação.");
            }
        }
    }

    static void ValidateTextures(JsonObject doc, JsonArray images)
    {
        var textures = List(doc, "textures");
        var samplers = List(doc, "samplers");
        foreach (var texture in textures.Cast<JsonObject>())
        {
            if (texture["extensions"]?["EXT_texture_webp"] is JsonObject webp)
            {
                int index = Index(webp["source"], images.Count);
                if (images[index].S("mimeType") != "image/webp") throw Invalid("Confira a imagem WebP.");
                texture["source"] ??= index;
            }
            Index(texture["source"], images.Count);
            if (texture["sampler"] != null) Index(texture["sampler"], samplers.Count);
        }
        void Texture(JsonNode? info)
        {
            if (info == null) return;
            Index(info["index"], textures.Count);
            if (info["texCoord"] != null) Index(info["texCoord"]);
        }
        foreach (var material in doc.Objects("materials"))
        {
            var pbr = material["pbrMetallicRoughness"];
            Texture(pbr?["baseColorTexture"]);
            Texture(pbr?["metallicRoughnessTexture"]);
            Texture(material["normalTexture"]);
            Texture(material["occlusionTexture"]);
            Texture(material["emissiveTexture"]);
        }
    }
}
