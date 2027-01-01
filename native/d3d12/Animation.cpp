// SPDX-License-Identifier: MIT
// A prévia usada pelo editor compila o mesmo avaliador de clipes do núcleo.
// O buffer global de WebAssembly não é exposto ao processo C#.
#include "Renderer.h"
#include <cstring>
#include <mutex>
#include "../animation.cpp"

SG_API int sg_sample_clip(const double *keys, int count, double time, double duration, int loop,
                          int pingpong, double *result) {
    if (count < 0 || count > animation::Capacity || (count && !keys) || !result || !std::isfinite(time) ||
        !std::isfinite(duration) || duration <= 0)
        return -1;
    static std::mutex mutex;
    const std::lock_guard<std::mutex> lock(mutex);
    if (count)
        std::memcpy(animation::keys, keys, count * sizeof(animation::Key));
    const int mask = animation::animation_sample(0, count, time, duration, loop, pingpong);
    if (mask >= 0)
        std::memcpy(result, &animation::result, sizeof(animation::Sample));
    return mask;
}
