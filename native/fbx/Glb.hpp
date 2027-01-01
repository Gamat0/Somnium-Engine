// SPDX-License-Identifier: MIT
#pragma once
#include "../vendor/ufbx/ufbx.h"
#include <algorithm>
#include <array>
#include <charconv>
#include <cmath>
#include <cstdint>
#include <cstring>
#include <initializer_list>
#include <limits>
#include <memory>
#include <stdexcept>
#include <string>
#include <string_view>
#include <unordered_map>
#include <utility>
#include <vector>

// Conversor de memória para memória. Um único buffer GLB contém toda a cena.
// Não são interpretados caminhos, scripts, URLs ou código fornecido pelo modelo.
namespace somnium::fbx {
using std::string;
using std::to_string;
using std::vector;
using Bytes = vector<uint8_t>;
constexpr size_t MiB = 1024 * 1024;
constexpr size_t Limit = 32 * MiB;

inline void require(bool ok, const char *reason = "O FBX contém dados inconsistentes.") {
    if (!ok) throw std::runtime_error(reason);
}
inline float scalar(double x) {
    require(std::isfinite(x) && std::abs(x) < 1e30, "O FBX contém um número fora do intervalo.");
    return static_cast<float>(x);
}
inline string number(double x) {
    char buf[48];
    auto result = std::to_chars(buf, buf + sizeof(buf), scalar(x));
    require(result.ec == std::errc{});
    return string(buf, result.ptr);
}
inline string name(ufbx_string src, string fallback) {
    if (!src.length || src.length > 1024) return "\"" + fallback + "\"";
    string result = "\"";
    for (unsigned char c : std::string_view(src.data, src.length)) {
        if (c == '"' || c == '\\') result += '\\';
        result += c < 32 ? ' ' : static_cast<char>(c);
    }
    return result + "\"";
}
inline string triple(double x, double y, double z) {
    return "[" + number(x) + "," + number(y) + "," + number(z) + "]";
}
inline string vec(ufbx_vec3 v) { return triple(v.x, v.y, v.z); }
inline string quat(ufbx_quat q) {
    return "[" + number(q.x) + "," + number(q.y) + "," + number(q.z) + "," + number(q.w) + "]";
}

struct Array {
    string entries;
    size_t count = 0;
    string push(const string &value) {
        require(entries.size() + value.size() < 12 * MiB && count < 100000, "Muitos elementos no modelo.");
        if (count) entries += ',';
        entries += value;
        return to_string(count++);
    }
    string json() const { return "[" + entries + "]"; }
    string field(const char *key) const { return count ? ",\"" + string(key) + "\":" + json() : ""; }
};

struct Document {
    Array nodes, meshes, skins, materials, animations, accessors, views, textures, images;
    Bytes bin;
    std::unordered_map<const void*, string> textureCache;

    string view(const void *data, size_t size, unsigned stride = 0, unsigned target = 0) {
        require(data && size && size <= Limit && bin.size() + size <= Limit,
                "O GLB ultrapassou 32 MiB. Reduza malhas, imagens ou clipes.");
        const size_t offset = bin.size();
        auto start = static_cast<const uint8_t*>(data);
        bin.insert(bin.end(), start, start + size);
        while (bin.size() & 3) bin.push_back(0);
        return views.push("{\"buffer\":0,\"byteOffset\":" + to_string(offset) +
            ",\"byteLength\":" + to_string(size) + (stride ? ",\"byteStride\":" + to_string(stride) : "") +
            (target ? ",\"target\":" + to_string(target) : "") + "}");
    }
    string access(string buffer, size_t count, const char *type, unsigned offset = 0,
                  unsigned format = 5126, string extra = {}) {
        return accessors.push("{\"bufferView\":" + buffer + ",\"componentType\":" + to_string(format)
            + ",\"byteOffset\":" + to_string(offset) + ",\"count\":" + to_string(count)
            + ",\"type\":\"" + type + "\"" + extra + "}");
    }

    string image(const ufbx_material_map &map, const char *field) {
        auto tex = map.texture;
        if (!tex || !map.texture_enabled || !tex->content.data || tex->content.size < 8) return {};
        const void *data = tex->content.data;
        auto &index = textureCache[data];
        if (index.empty()) {
            string mime;
            if (!std::memcmp(data, "\x89PNG\r\n\x1a\n", 8)) mime = "image/png";
            else if (!std::memcmp(data, "\xff\xd8\xff", 3)) mime = "image/jpeg";
            else return {};
            string buffer = view(data, tex->content.size);
            string source = images.push("{\"bufferView\":" + buffer + ",\"mimeType\":\"" + mime + "\"}");
            index = textures.push("{\"source\":" + source + "}");
        }
        return ",\"" + string(field) + "\":{\"index\":" + index + "}";
    }

    void material(const ufbx_material &m) {
        auto &p = m.pbr;
        auto strength = [](const ufbx_material_map &map, double fallback) {
            return map.has_value ? std::clamp(double(map.value_real), 0.0, 1.0) : fallback;
        };
        auto c = p.base_color.has_value ? p.base_color.value_vec3 : ufbx_vec3{.8,.8,.8};
        auto e = p.emission_color.value_vec3;
        const double f = strength(p.base_factor, 1), a = strength(p.opacity, 1),
                     emission = strength(p.emission_factor, 1);
        auto channel = [](double x) { return number(std::clamp(x, 0., 1.)); };
        string color = "[" + channel(c.x*f) + "," + channel(c.y*f) + "," + channel(c.z*f) + "," + number(a) + "]";
        string emissionColor = "[" + channel(e.x*emission) + "," + channel(e.y*emission) + "," + channel(e.z*emission) + "]";
        string base = image(p.base_color, "baseColorTexture");
        string normal = image(p.normal_map, "normalTexture"), lit = image(p.emission_color, "emissiveTexture");
        // O ufbx interpreta o modelo de material do exportador. Os materiais FBX
        // simples também podem declarar o atributo diretamente em Properties70.
        const auto &sides = m.features.double_sided;
        const bool doubleSided = sides.is_explicit ? sides.enabled :
            ufbx_find_int(&m.props, "DoubleSided", ufbx_find_int(&m.props, "TwoSided", 0)) != 0;
        materials.push("{\"name\":" + name(m.name,"Material") + ",\"doubleSided\":" + (doubleSided ? "true" : "false")
            + ",\"pbrMetallicRoughness\":{"
            "\"baseColorFactor\":" + color + ",\"metallicFactor\":" + number(strength(p.metalness,0))
            + ",\"roughnessFactor\":" + number(strength(p.roughness,.7)) + base + "},\"emissiveFactor\":"
            + emissionColor + normal + lit + (a < .999 ? ",\"alphaMode\":\"BLEND\"" : "") + "}");
    }

    Bytes pack(uint32_t root) {
        require(meshes.count != 0, "O arquivo FBX não tem malhas trianguláveis.");
        string json = "{\"asset\":{\"version\":\"2.0\",\"generator\":\"Somnium FBX\"},\"scene\":0,"
            "\"scenes\":[{\"nodes\":[" + to_string(root) + "]}],\"buffers\":[{\"byteLength\":"
            + to_string(bin.size()) + "}]" + nodes.field("nodes") + meshes.field("meshes")
            + materials.field("materials") + images.field("images") + textures.field("textures")
            + views.field("bufferViews") + accessors.field("accessors") + skins.field("skins")
            + animations.field("animations") + "}";
        while (json.size() & 3) json += ' ';
        const size_t size = 28 + json.size() + bin.size();
        require(size <= Limit,"O modelo convertido para GLB ultrapassa 32 MiB.");
        Bytes result;
        result.reserve(size);
        auto word = [&](uint32_t v) {
            for (int i = 0; i < 4; ++i) result.push_back(uint8_t(v >> (8*i)));
        };
        word(0x46546c67); word(2); word(uint32_t(size));
        word(uint32_t(json.size())); word(0x4e4f534a);
        result.insert(result.end(), json.begin(), json.end());
        word(uint32_t(bin.size())); word(0x004e4942);
        result.insert(result.end(), bin.begin(), bin.end());
        return result;
    }
};
}
