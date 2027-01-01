// SPDX-License-Identifier: MIT
#include <algorithm>
#include <cmath>

namespace animation {
// Ordem de engine/model.ts. Os vetores compartilhados usam somente doubles
// para manter a precisão dos tempos e valores de autoria.
constexpr int Tracks = 11;
constexpr int Capacity = 16384; // comporta um clipe inteiro de até 10 mil chaves
constexpr double Linear = 0, Smooth = 1, Step = 2;
struct Key {
    double time, value, track, ease;
};
struct Sample {
    double time, reverse, ended;
    double values[Tracks];
};
static_assert(sizeof(Key) == sizeof(double) * 4);
static_assert(sizeof(Sample) == sizeof(double) * (3 + Tracks));
Key keys[Capacity];
Sample result;

double interpolate(const Key *a, const Key *b, double t) {
    if (!a)
        return b->value;
    if (!b)
        return a->value;
    double f = (t - a->time) / (b->time - a->time);
    if (a->ease == Smooth)
        f = f * f * (3 - 2 * f);
    if (a->ease == Step && f < 1)
        f = 0;
    return a->value + (b->value - a->value) * f;
}

extern "C" {
void *animation_keys() {
    return keys;
}
int animation_capacity() {
    return Capacity;
}
void *animation_result() {
    return &result;
}

// O editor e o jogo usam exatamente o mesmo relógio, inclusive no último
// instante da volta e na troca entre repetições.
void animation_cursor(double elapsed, double duration, int loop, int pingpong) {
    const double cycle = duration * (pingpong ? 2 : 1);
    const double t = loop ? std::fmod(elapsed, cycle) : std::min(elapsed, cycle);
    result.reverse = t > duration;
    result.time = result.reverse ? cycle - t : t;
    result.ended = !loop && elapsed >= cycle;
}

// Um bit por trilha indica quais propriedades podem ser gravadas. Uma única
// varredura encontra os dois vizinhos de cada trilha, sem alocar nem ordenar.
int animation_sample(int start, int count, double elapsed, double duration, int loop, int pingpong) {
    if (start < 0 || count < 0 || count > Capacity || start > Capacity - count || !(duration > 0))
        return -1;
    animation_cursor(elapsed, duration, loop, pingpong);
    const double t = std::clamp(result.time, 0., duration);
    const Key *left[Tracks]{}, *right[Tracks]{};
    int mask = 0;
    for (int i = start; i < start + count; ++i) {
        const Key &key = keys[i];
        if (!(key.track >= 0 && key.track < Tracks))
            return -1;
        const int track = static_cast<int>(key.track);
        mask |= 1 << track;
        // Para tempos duplicados, a primeira chave vence no instante exato
        // e a última inicia o trecho seguinte, como numa ordenação estável.
        if (key.time < t) {
            if (!left[track] || key.time >= left[track]->time)
                left[track] = &key;
        } else if (!right[track] || key.time < right[track]->time) {
            right[track] = &key;
        }
    }
    for (int i = 0; i < Tracks; ++i)
        if (mask & (1 << i))
            result.values[i] = interpolate(left[i], right[i], t);
    return mask;
}
}
} // namespace animation
