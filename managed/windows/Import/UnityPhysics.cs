// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    internal sealed partial class UnityConversion
    {
        readonly HashSet<UnityDocument> usedContactMaterials = [];
        readonly HashSet<string> usedCollisionModels = new(StringComparer.Ordinal);
        readonly Dictionary<UnityDocument, Dictionary<long, UnityBlock>> contactMaterials = [];
        readonly Dictionary<(string Guid, long Mesh), (JsonObject Data, int Bytes)> cookedColliders = [];
        long colliderBytes;

        void ApplyContactMaterial(JsonObject entity, UnityBlock shape, UnityBlock? body, UnityDocument local, bool flat)
        {
            // Em 2D o material do corpo vale quando o colisor não tem um próprio.
            var owner = flat && shape.Ref("m_Material") == 0 && body != null ? body : shape;
            long id = owner.Ref("m_Material");
            if (id == 0) return;
            string guid = owner.GuidOf("m_Material");
            var document = guid == "" ? local : sources.GetValueOrDefault(guid);
            UnityBlock? mat = null;
            if (document != null)
            {
                if (!contactMaterials.TryGetValue(document, out var index))
                    contactMaterials[document] = index = document.Blocks.Where(UnityDocument.PhysicsBlock).ToDictionary(b => b.FileId);
                mat = index.GetValueOrDefault(id);
            }
            if (mat == null || flat != (mat.Kind == "PhysicsMaterial2D"))
            {
                Note("Material físico ausente ou incompatível. Inclua o recurso correto com o arquivo .meta.");
                return;
            }
            usedContactMaterials.Add(document!);
            var col = entity["collider"]!.AsObject();
            float Coefficient(string field, float fallback, float max)
            {
                float raw = mat.Num(field, fallback);
                if (raw < 0 || raw > max) Note("Coeficiente do material físico limitado ao intervalo da Somnium.");
                return Math.Clamp(raw, 0, max);
            }
            col["friction"] = flat ? Coefficient("friction", .4f, 4) : Coefficient("m_DynamicFriction", .6f, 4);
            if (!flat) col["staticFriction"] = Coefficient("m_StaticFriction", .6f, 4);
            col["bounce"] = Coefficient(flat ? "bounciness" : "m_Bounciness", 0, 1);
            // Os números do YAML de PhysicsMaterialCombine e PhysicsMaterialCombine2D diferem.
            string Rule(string field, int fallback)
            {
                float mode = mat.Num(field, fallback);
                string? result = (flat, mode) switch
                {
                    (_, 0) => "average", (true, 1) => "mean",
                    (false, 1) or (true, 2) => "multiply",
                    (false, 2) or (true, 3) => "minimum",
                    (false, 3) or (true, 4) => "maximum",
                    _ => null
                };
                if (result != null) return result;
                Note("Regra de material físico desconhecida. Usada a combinação padrão da Somnium.");
                return "default";
            }
            col["frictionCombine"] = Rule("m_FrictionCombine", flat ? 1 : 0);
            col["bounceCombine"] = Rule("m_BounceCombine", flat ? 4 : 0);
        }

        bool ApplyMeshCollider(JsonObject entity, UnityBlock collider, UnityBlock? body)
        {
            if (body != null || collider.Num("m_Convex") != 0)
            {
                Note("MeshCollider omitido. A Somnium usa malha estática 3D sem Rigidbody e sem geração de casco convexo.");
                return false;
            }
            string guid = collider.GuidOf("m_Mesh");
            long id = collider.Ref("m_Mesh");
            if (!cookedColliders.TryGetValue((guid, id), out var cooked))
            {
                JsonObject data;
                try
                {
                    if (BuiltinShape(collider) is string shape)
                    {
                        data = PhysicsMesh.Bake(new JsonObject { ["mesh"] = new JsonObject { ["shape"] = shape } }, null);
                        // A correção do filho visual em ApplyMesh deve entrar nos
                        // vértices, nunca na transformação do corpo ou dos irmãos.
                        if (id == 10209 || shape is "cylinder" or "capsule")
                        {
                            var points = data.A("vertices");
                            for (int i = 0; i < points.Count; i++)
                            {
                                var p = SceneData.Vec(points[i]);
                                points[i] = id == 10209 ? new JsonArray(p.X * 10, 0, -p.Y * 10) :
                                    new JsonArray(p.X, p.Y * 2, p.Z);
                            }
                        }
                    }
                    else if (id != 0 && sources.GetValueOrDefault(guid)?.Resource is { Kind: "model" } source)
                    {
                        data = PhysicsMesh.BakeGlb(source.Bytes());
                        usedCollisionModels.Add(guid);
                        Note("MeshCollider gerado com o modelo externo completo na pose inicial. Confira submalhas e escala.");
                    }
                    else
                    {
                        Note("MeshCollider sem malha reconhecida. Inclua o modelo e o .meta usados pelo colisor.");
                        return false;
                    }
                }
                catch (InvalidDataException ex)
                {
                    Note("MeshCollider omitido. " + Short(ex.Message, "Não foi possível ler a geometria."));
                    return false;
                }
                cookedColliders[(guid, id)] = cooked = (data, System.Text.Encoding.UTF8.GetByteCount(data.ToJsonString()));
            }
            // Prefabs podem referenciar o mesmo modelo inúmeras vezes. Imponha o
            // limite do projeto durante a expansão, antes de duplicar cada cópia.
            if ((colliderBytes += cooked.Bytes) > 96L * 1024 * 1024)
                throw new InvalidDataException("As malhas físicas do lote ultrapassam 96 MiB. Simplifique os modelos ou reduza o lote.");
            var col = Component("collider");
            col["type"] = "static";
            col["triangleMesh"] = cooked.Data.DeepClone();
            col["layer"] = 1 << (int)entity.N("renderLayer");
            col["sensor"] = collider.Num("m_IsTrigger") != 0;
            entity["collider"] = col;
            return true;
        }
    }
}
