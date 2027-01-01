// SPDX-License-Identifier: MIT
#pragma once
#include "Glb.hpp"
#include <cstddef>
#include <set>

namespace somnium::fbx {
struct MeshWriter {
    Document &doc;
    size_t triangleBudget = 1200000, primitiveBudget = 8192;
    struct Vertex {
        float position[3], normal[3], uv[2];
        uint16_t joints[4];
        float weights[4];
    };
    static_assert(sizeof(Vertex) == 56 && offsetof(Vertex, joints) == 32);

    static void bind(Vertex &v, const ufbx_skin_deformer &skin, size_t index) {
        require(index < skin.vertices.count, "Índice de pele inválido.");
        const auto &src = skin.vertices.data[index];
        require(size_t(src.weight_begin) + src.num_weights <= skin.weights.count);
        double total = 0;
        // Os pesos fornecidos por ufbx vêm em ordem decrescente.
        for (size_t j = 0; j < std::min(size_t(src.num_weights), size_t(4)); ++j) {
            const auto &w = skin.weights.data[src.weight_begin + j];
            require(w.cluster_index < skin.clusters.count && w.cluster_index < 65536);
            v.joints[j] = uint16_t(w.cluster_index);
            v.weights[j] = std::max(0.f, scalar(w.weight));
            total += v.weights[j];
        }
        if (total <= 1e-15) {
            v.weights[0] = 1;
            v.weights[1] = v.weights[2] = v.weights[3] = 0;
        } else {
            for (auto &w : v.weights) w = float(w / total);
        }
    }

    string skin(const ufbx_skin_deformer &s) {
        require(s.clusters.count && s.clusters.count <= 4096, "Limite de 4.096 juntas por pele.");
        Array joints;
        vector<float> inverse;
        std::set<uint32_t> seen;
        for (auto cluster : s.clusters) {
            require(cluster->bone_node && seen.insert(cluster->bone_node->typed_id).second,
                "O FBX tem uma junta duplicada ou sem osso correspondente.");
            joints.push(to_string(cluster->bone_node->typed_id));
            for (int column = 0; column < 4; ++column) {
                const auto c = cluster->geometry_to_bone.cols[column];
                inverse.insert(inverse.end(), {scalar(c.x), scalar(c.y), scalar(c.z), column == 3 ? 1.f : 0.f});
            }
        }
        auto buffer = doc.view(inverse.data(), inverse.size()*sizeof(float));
        auto ref = doc.access(buffer, s.clusters.count, "MAT4");
        return doc.skins.push("{\"joints\":" + joints.json() + ",\"inverseBindMatrices\":" + ref + "}");
    }

    string primitive(const ufbx_node &node, const ufbx_mesh_part &part, const ufbx_skin_deformer *deform) {
        const auto &m = *node.mesh;
        require(primitiveBudget > 0 && part.num_triangles <= triangleBudget && part.num_triangles <= 800000,
                "Malha muito grande. Divida o FBX em modelos menores.");
        --primitiveBudget;
        triangleBudget -= part.num_triangles;
        vector<Vertex> vertices;
        vertices.reserve(3 * part.num_triangles);
        require(m.max_face_triangles <= 16384, "Face com mais de 16.386 vértices.");
        vector<uint32_t> face(3 * m.max_face_triangles);
        float lo[3] = {1e30f,1e30f,1e30f}, hi[3] = {-1e30f,-1e30f,-1e30f};
        for (auto fi : part.face_indices) {
            require(fi < m.faces.count);
            const auto f = m.faces.data[fi];
            if (f.num_indices < 3) continue;
            size_t n = size_t(ufbx_triangulate_face(face.data(), face.size(), &m, f)) * 3;
            require(n <= face.size() && vertices.size() + n <= 3 * part.num_triangles);
            for (size_t k = 0; k < n; ++k) {
                const uint32_t i = face[k];
                require(i < m.num_indices && i < m.vertex_position.indices.count && i < m.vertex_normal.indices.count);
                auto p = ufbx_get_vertex_vec3(&m.vertex_position, i);
                auto normal = ufbx_get_vertex_vec3(&m.vertex_normal, i);
                auto uv = m.vertex_uv.exists && i < m.vertex_uv.indices.count
                    ? ufbx_get_vertex_vec2(&m.vertex_uv, i) : ufbx_vec2{};
                Vertex v{};
                v.position[0] = scalar(p.x); v.position[1] = scalar(p.y); v.position[2] = scalar(p.z);
                v.normal[0] = scalar(normal.x); v.normal[1] = scalar(normal.y); v.normal[2] = scalar(normal.z);
                v.uv[0] = scalar(uv.x); v.uv[1] = scalar(1 - uv.y);
                if (deform) {
                    require(i < m.vertex_indices.count);
                    bind(v, *deform, m.vertex_indices.data[i]);
                }
                for (int axis = 0; axis < 3; ++axis) {
                    lo[axis] = std::min(lo[axis], v.position[axis]);
                    hi[axis] = std::max(hi[axis], v.position[axis]);
                }
                vertices.push_back(v);
            }
        }
        require(!vertices.empty());
        vector<uint32_t> indices(vertices.size());
        ufbx_vertex_stream stream{vertices.data(), vertices.size(), sizeof(Vertex)};
        ufbx_allocator_opts memory{};
        memory.memory_limit = 100 * MiB;
        size_t count = ufbx_generate_indices(&stream, 1, indices.data(), indices.size(), &memory, nullptr);
        require(count && count <= vertices.size(), "Falha ao indexar a malha FBX.");
        size_t stride = deform ? sizeof(Vertex) : offsetof(Vertex, joints);
        // Compacta a malha estática sem os canais de pele, mantendo o alinhamento GLB.
        auto bytes = reinterpret_cast<uint8_t*>(vertices.data());
        if (!deform)
            for (size_t k = 1; k < count; ++k)
                std::memmove(bytes + k*stride, bytes + k*sizeof(Vertex), stride);
        auto attr = doc.view(bytes, count*stride, unsigned(stride), 34962);
        auto element = doc.view(indices.data(), indices.size()*sizeof(uint32_t), 0, 34963);
        string bounds = ",\"min\":" + triple(lo[0],lo[1],lo[2]) + ",\"max\":" + triple(hi[0],hi[1],hi[2]);
        string result = "{\"attributes\":{\"POSITION\":" + doc.access(attr, count, "VEC3", 0, 5126, bounds);
        result += ",\"NORMAL\":" + doc.access(attr, count, "VEC3", 12);
        if (m.vertex_uv.exists) result += ",\"TEXCOORD_0\":" + doc.access(attr, count, "VEC2", 24);
        if (deform) {
            result += ",\"JOINTS_0\":" + doc.access(attr, count, "VEC4", 32, 5123);
            result += ",\"WEIGHTS_0\":" + doc.access(attr, count, "VEC4", 40);
        }
        result += "},\"indices\":" + doc.access(element, indices.size(), "SCALAR", 0, 5125);
        if (part.index < node.materials.count && node.materials.data[part.index]) {
            auto id = node.materials.data[part.index]->typed_id;
            require(id < doc.materials.count);
            result += ",\"material\":" + to_string(id);
        }
        return result + "}";
    }

    string mesh(const ufbx_node &node) {
        const auto &m = *node.mesh;
        if (!m.num_triangles) return {};
        require(m.skin_deformers.count <= 1, "Use um único esqueleto por malha FBX.");
        const auto *deform = m.skin_deformers.count ? m.skin_deformers.data[0] : nullptr;
        Array primitives;
        for (const auto &part : m.material_parts)
            if (part.num_triangles) primitives.push(primitive(node, part, deform));
        require(primitives.count > 0, "A malha FBX não contém superfícies trianguláveis.");
        string index = doc.meshes.push("{\"name\":" + name(m.name,"Malha") + ",\"primitives\":" + primitives.json() + "}");
        return ",\"mesh\":" + index + (deform ? ",\"skin\":" + skin(*deform) : "");
    }

    void node(const ufbx_node &src) {
        require(src.typed_id == doc.nodes.count);
        auto &t = src.local_transform;
        string result = "{\"name\":" + name(src.name, "Objeto " + to_string(src.typed_id)) +
            ",\"translation\":" + vec(t.translation) + ",\"rotation\":" + quat(t.rotation) +
            ",\"scale\":" + vec(t.scale);
        Array children;
        for (auto child : src.children) children.push(to_string(child->typed_id));
        result += children.field("children");
        if (src.mesh && src.visible) result += mesh(src);
        doc.nodes.push(result + "}");
    }
};
}
