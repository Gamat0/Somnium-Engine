// SPDX-License-Identifier: MIT
#pragma once
#include "device.hpp"
#include <cmath>

namespace somnium::graphics {
// A média em sRGB escureceria as linhas finas. Filtramos em luz linear,
// ponderando pelo alfa para os texels transparentes não criarem bordas.
struct SrgbTables {
    std::array<UINT, 256> linear{};
    std::array<uint8_t, 4096> srgb{};

    SrgbTables() {
        for (UINT i = 0; i < linear.size(); ++i) {
            const auto x = i / 255.0;
            const auto y = x <= 0.04045 ? x / 12.92 : std::pow((x + 0.055) / 1.055, 2.4);
            linear[i] = UINT(y * 4095 + 0.5);
        }
        for (UINT i = 0; i < srgb.size(); ++i) {
            const auto x = i / 4095.0;
            const auto y = x <= 0.0031308 ? x * 12.92 : 1.055 * std::pow(x, 1 / 2.4) - 0.055;
            srgb[i] = uint8_t(y * 255 + 0.5);
        }
    }
};

inline void downsample(uint8_t *bytes, D3D12_PLACED_SUBRESOURCE_FOOTPRINT src,
                       D3D12_PLACED_SUBRESOURCE_FOOTPRINT dest, bool data = false) {
    static const SrgbTables table;
    const auto &in = src.Footprint, &out = dest.Footprint;
    for (UINT y = 0; y < out.Height; ++y) {
        auto *row = bytes + dest.Offset + y * out.RowPitch;
        const UINT lastY = y + 1 == out.Height ? in.Height : 2 * (y + 1);
        for (UINT x = 0; x < out.Width; ++x) {
            const UINT lastX = x + 1 == out.Width ? in.Width : 2 * (x + 1);
            UINT sum[3]{}, alpha = 0;
            for (UINT j = 2 * y; j < lastY; ++j) {
                auto *pixels = bytes + src.Offset + j * in.RowPitch;
                for (UINT i = 2 * x; i < lastX; ++i) {
                    const auto *p = pixels + i * 4;
                    alpha += p[3];
                    for (int c = 0; c < 3; ++c)
                        sum[c] += data ? p[c] : table.linear[p[c]] * p[3];
                }
            }
            const UINT count = (lastX - 2 * x) * (lastY - 2 * y);
            for (int c = 0; c < 3; ++c)
                row[4 * x + c] = data ? uint8_t((sum[c]+count/2)/count)
                    : (alpha ? table.srgb[(sum[c] + alpha / 2) / alpha] : 0);
            row[4 * x + 3] = uint8_t((alpha + count / 2) / count);
        }
    }
}
} // namespace somnium::graphics
