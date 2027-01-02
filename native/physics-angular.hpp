// SPDX-License-Identifier: MIT
#pragma once
#include <algorithm>
#include <cmath>
#include <numbers>

// A integração livre e o solver de contatos compartilham a mesma convenção YXZ.
namespace somnium::angular {
constexpr int capacity = 128;
constexpr double radians = std::numbers::pi / 180.;

struct Spin {
    double rotation[3]; // Euler YXZ em graus, como a cena
    double velocity[3]; // rad/s nos eixos do mundo
    double damping, limit, locks;
    double delta[3]; // soma das variações de velocidade deste passo
};
static_assert(sizeof(Spin) == 12 * sizeof(double));
inline Spin batch[capacity];

inline bool valid(const Spin &b, bool automaticLimit = false) {
    if (!(b.locks >= 0 && b.locks <= 7) || b.locks != std::trunc(b.locks) ||
        (!(b.limit >= 0) && !(automaticLimit && b.limit == -1)) ||
        !std::isfinite(b.limit) || !(b.damping >= 0) || !std::isfinite(b.damping))
        return false;
    for (int k = 0; k < 3; ++k)
        if (!std::isfinite(b.rotation[k]) || !std::isfinite(b.velocity[k]) || !std::isfinite(b.delta[k]))
            return false;
    return true;
}

struct Quaternion {
    double x, y, z, w;
    Quaternion operator*(const Quaternion &b) const {
        return {w * b.x + x * b.w + y * b.z - z * b.y,
                w * b.y + y * b.w + z * b.x - x * b.z,
                w * b.z + z * b.w + x * b.y - y * b.x,
                w * b.w - x * b.x - y * b.y - z * b.z};
    }
};

inline Quaternion fromEuler(const double *r) {
    const double x = r[0] * radians * .5, y = r[1] * radians * .5, z = r[2] * radians * .5;
    const double sx = std::sin(x), sy = std::sin(y), sz = std::sin(z);
    const double cx = std::cos(x), cy = std::cos(y), cz = std::cos(z);
    return {cy * sx * cz + sy * cx * sz, sy * cx * cz - cy * sx * sz,
            cy * cx * sz - sy * sx * cz, cy * cx * cz + sy * sx * sz};
}

inline void toEuler(const Quaternion &q, double *r) {
    const auto [x, y, z, w] = q;
    const double norm = x * x + y * y + z * z + w * w;
    const double sinX = 2 * (x * w - y * z);
    const double m02 = 2 * (x * z + y * w), m22 = norm - 2 * (x * x + y * y);
    const double cosX = std::hypot(m02, m22);
    if (cosX < 1e-12 * norm) {
        // No polo só se conhece Y - sinal(X) * Z. Preservar Z evita um salto
        // artificial de dois eixos ao atingir exatamente X = ±90°.
        const double sign = std::copysign(1., sinX);
        const double combined = std::atan2(2 * (y * w - x * z), norm - 2 * (y * y + z * z)) / radians;
        r[0] += std::remainder(sign * 90 - r[0], 360.);
        r[1] += std::remainder(combined + sign * r[2] - r[1], 360.);
        return;
    }
    // As duas representações descrevem a mesma orientação. Escolha o ramo
    // mais próximo da pose anterior, inclusive na passagem por ±180°.
    const double pitch = std::atan2(sinX, cosX) / radians;
    const double yaw = std::atan2(m02, m22) / radians;
    const double roll = std::atan2(2 * (x * y + z * w), norm - 2 * (x * x + z * z)) / radians;
    const double a[] = {pitch, yaw, roll}, b[] = {180 - pitch, yaw + 180, roll + 180};
    double da[3], db[3], cost = 0;
    for (int i = 0; i < 3; ++i) {
        da[i] = std::remainder(a[i] - r[i], 360.);
        db[i] = std::remainder(b[i] - r[i], 360.);
        cost += da[i] * da[i] - db[i] * db[i];
    }
    for (int i = 0; i < 3; ++i)
        r[i] += cost <= 0 ? da[i] : db[i];
}

inline double prepare(Spin &body, int dimensions, double dt, bool single2D = false) {
    const bool flat = dimensions == 2;
    const int locks = static_cast<int>(body.locks) | (flat ? 3 : 0);
    double *v = body.velocity;
    // O limite de velocidade angular atua depois do torque
    // e do amortecimento, inclusive para o impulso recebido neste passo.
    const double drag = flat ? 1 / (1 + dt * body.damping) : std::max(0., 1 - dt * body.damping);
    for (int k = 0; k < 3; ++k) {
        if ((locks & (1 << k)) || !body.limit) v[k] = 0.;
        else if (single2D && std::isfinite(float(v[k] + body.delta[k])) && std::isfinite(float(body.damping))) {
            const float factor = 1.f / (1.f + float(dt) * float(body.damping));
            v[k] = float(v[k] + body.delta[k]) * factor;
        } else v[k] = (v[k] + body.delta[k]) * drag;
    }
    if (flat) {
        v[2] = std::clamp(v[2], -body.limit, body.limit);
        return std::abs(v[2]);
    }
    double length = std::hypot(std::hypot(v[0], v[1]), v[2]);
    if (length > body.limit) {
        const double scale = body.limit / length;
        for (double &component : body.velocity)
            component *= scale;
        length = body.limit;
    }
    return length;
}

inline void advance(Spin &body, int dimensions, double dt) {
    const double length = prepare(body, dimensions, dt);
    const double *v = body.velocity;
    if (dimensions == 2) {
        body.rotation[2] += v[2] * dt / radians;
        return;
    }
    if (length == 0)
        return;
    const double angle = .5 * length * dt, factor = std::sin(angle) / length;
    const Quaternion delta{v[0] * factor, v[1] * factor, v[2] * factor, std::cos(angle)};
    // ω está no mundo. A rotação incremental atua à esquerda da pose atual.
    toEuler(delta * fromEuler(body.rotation), body.rotation);
}
} // namespace somnium::angular

extern "C" {
void *angular_buffer() { return somnium::angular::batch; }
int angular_capacity() { return somnium::angular::capacity; }
int angular_stride() { return sizeof(somnium::angular::Spin) / sizeof(double); }
int angular_integrate(int count, int dimensions, double dt) {
    using namespace somnium::angular;
    if (count < 0 || count > capacity || (dimensions != 2 && dimensions != 3) ||
        !(dt >= 0 && dt <= .1))
        return 0;
    for (int i = 0; i < count; ++i) {
        Spin &b = batch[i];
        if (!valid(b)) return 0;
        if (dt > 0) {
            advance(b, dimensions, dt);
            for (int k = 0; k < 3; ++k)
                if (!std::isfinite(b.rotation[k]) || !std::isfinite(b.velocity[k]))
                    return 0;
        }
    }
    return 1;
}
}
