// SPDX-License-Identifier: MIT
#include "Mesh.hpp"
#include <cstdlib>
#include <type_traits>

namespace somnium::fbx {
struct ClipWriter {
    Document &doc;
    Array samplers, channels;

    template<class List>
    void track(uint32_t node, const char *path, const List &keys) {
        if (!keys.count) return;
        constexpr bool rotate = std::is_same_v<decltype(keys.data[0].value), ufbx_quat>;
        constexpr size_t width = rotate ? 4 : 3;
        require(keys.count <= 300000, "Muitas chaves em uma trilha FBX.");
        vector<float> times, values;
        float last[4]{};
        for (const auto &key : keys) {
            float time = std::max(scalar(key.time), 0.f);
            if (!times.empty() && time <= times.back()) {
                if (time < times.back()) continue;
                times.pop_back();
                values.resize(values.size() - width);
            }
            auto v = key.value;
            if constexpr (rotate) {
                // Evita que um clipe interpole quaternions equivalentes por caminhos opostos.
                double dot = v.x*last[0] + v.y*last[1] + v.z*last[2] + v.w*last[3];
                double norm = std::sqrt(v.x*v.x + v.y*v.y + v.z*v.z + v.w*v.w);
                require(norm > 1e-12 && std::isfinite(norm), "Rotação inválida no clipe FBX.");
                double factor = (dot < 0 ? -1 : 1) / norm;
                last[0] = scalar(v.x*factor); last[1] = scalar(v.y*factor);
                last[2] = scalar(v.z*factor); last[3] = scalar(v.w*factor);
                values.insert(values.end(), last, last+4);
            } else {
                values.insert(values.end(), {scalar(v.x),scalar(v.y),scalar(v.z)});
            }
            times.push_back(time);
        }
        const auto input = doc.view(times.data(), times.size()*sizeof(float));
        const auto output = doc.view(values.data(), values.size()*sizeof(float));
        string bounds = ",\"min\":[" + number(times.front()) + "],\"max\":[" + number(times.back()) + "]";
        string a = doc.access(input, times.size(), "SCALAR", 0, 5126, bounds);
        string b = doc.access(output, times.size(), rotate ? "VEC4" : "VEC3");
        string sampler = samplers.push("{\"input\":" + a + ",\"output\":" + b + ",\"interpolation\":\"LINEAR\"}");
        channels.push("{\"sampler\":" + sampler + ",\"target\":{\"node\":" + to_string(node) +
            ",\"path\":\"" + path + "\"}}");
    }

    void clip(const ufbx_scene &scene, const ufbx_anim_stack &stack) {
        require(std::isfinite(stack.time_end - stack.time_begin) && stack.time_end - stack.time_begin <= 3600.,
                "Cada clipe FBX pode ter até uma hora.");
        ufbx_bake_opts opts{};
        opts.temp_allocator.memory_limit = 96 * MiB;
        opts.result_allocator.memory_limit = 96 * MiB;
        opts.trim_start_time = true;
        opts.resample_rate = 60;
        opts.maximum_sample_rate = 120;
        opts.key_reduction_enabled = true;
        opts.key_reduction_rotation = true;
        opts.max_keyframe_segments = 65536;
        ufbx_error error{};
        auto baked = std::unique_ptr<ufbx_baked_anim,decltype(&ufbx_free_baked_anim)>(
            ufbx_bake_anim(&scene, stack.anim, &opts, &error), &ufbx_free_baked_anim);
        require(bool(baked), "Não foi possível amostrar o clipe FBX no limite de memória.");
        for (const auto &node : baked->nodes) {
            require(node.typed_id < scene.nodes.count);
            track(node.typed_id, "translation", node.translation_keys);
            track(node.typed_id, "rotation", node.rotation_keys);
            track(node.typed_id, "scale", node.scale_keys);
        }
        if (channels.count)
            doc.animations.push("{\"name\":" + name(stack.name, "Clipe " + to_string(stack.typed_id+1)) +
                samplers.field("samplers") + channels.field("channels") + "}");
    }
};

static Bytes convert(const void *data, size_t size) {
    require(data && size >= 16 && size <= Limit, "O FBX deve ter entre 16 bytes e 32 MiB.");
    ufbx_load_opts opts{};
    opts.file_format = UFBX_FILE_FORMAT_FBX;
    opts.temp_allocator.memory_limit = 192 * MiB;
    opts.result_allocator.memory_limit = 256 * MiB;
    opts.load_external_files = false;
    opts.index_error_handling = UFBX_INDEX_ERROR_HANDLING_ABORT_LOADING;
    opts.node_depth_limit = 100;
    opts.generate_missing_normals = true;
    opts.normalize_normals = true;
    opts.clean_skin_weights = true;
    opts.use_blender_pbr_material = true;
    opts.target_axes = ufbx_axes_right_handed_y_up;
    opts.target_unit_meters = 1.0;
    opts.space_conversion = UFBX_SPACE_CONVERSION_ADJUST_TRANSFORMS;
    opts.geometry_transform_handling = UFBX_GEOMETRY_TRANSFORM_HANDLING_HELPER_NODES;
    opts.inherit_mode_handling = UFBX_INHERIT_MODE_HANDLING_HELPER_NODES;
    ufbx_error error{};
    auto scene = std::unique_ptr<ufbx_scene, decltype(&ufbx_free_scene)>(
        ufbx_load_memory(data, size, &opts, &error), &ufbx_free_scene);
    if (!scene) throw std::runtime_error("Falha ao ler FBX. " +
        string(error.description.data ? error.description.data : "", error.description.length));
    require(scene->root_node && scene->nodes.count <= 8192 && scene->materials.count <= 4096 &&
        scene->anim_stacks.count <= 64, "O FBX excede 8.192 nós, 4.096 materiais ou 64 clipes.");
    Document doc;
    MeshWriter writer{doc};
    for (auto m : scene->materials) doc.material(*m);
    for (auto node : scene->nodes) writer.node(*node);
    for (auto anim : scene->anim_stacks) ClipWriter{doc,{}, {}}.clip(*scene, *anim);
    return doc.pack(scene->root_node->typed_id);
}
}

// A memória de saída pertence à DLL até sn_fbx_free. Nenhuma exceção atravessa a ABI.
extern "C" __declspec(dllexport) int sn_fbx_convert(const void *source, uint32_t size, void **output,
                                                    char *error, uint32_t capacity) noexcept {
    if (!output || !error || !capacity) return 0;
    *output = nullptr;
    error[0] = 0;
    auto fail = [&](const char *message) {
        size_t n = std::min(size_t(capacity-1), std::strlen(message));
        std::memcpy(error, message, n);
        error[n] = 0;
        return 0;
    };
    try {
        auto glb = somnium::fbx::convert(source, size);
        *output = std::malloc(glb.size());
        if (!*output) return fail("Memória insuficiente para o GLB.");
        std::memcpy(*output, glb.data(), glb.size());
        return int(glb.size());
    } catch (const std::exception &e) {
        return fail(e.what());
    } catch (...) {
        return fail("Não foi possível converter o FBX.");
    }
}
extern "C" __declspec(dllexport) void sn_fbx_free(void *buffer) noexcept {
    std::free(buffer);
}
