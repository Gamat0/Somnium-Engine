// SPDX-License-Identifier: MIT
#pragma once
// Incluído por physics.cpp. A velocidade linear descreve o centro de massa.
// Cada impulso atua no ponto de contato, em coordenadas mundiais.
namespace impact {
using somnium::queries::Vec;
namespace ob = somnium::queries::oriented;
using ob::addScaled;
using ob::dot;
Vec cross(const Vec &a, const Vec &b) {
    return {a[1]*b[2] - a[2]*b[1], a[2]*b[0] - a[0]*b[2], a[0]*b[1] - a[1]*b[0]};
}
template<class T> Vec read(const T *v) {
    return {v[0], v[1], v[2]};
}
Vec arm(const Body &b, const Hit &hit, int d, double advance = 0) {
    Vec r{};
    for (int k = 0; k < d; ++k)
        r[k] = double(hit.point[k]) - b.p[k] + b.lever[k] - advance * b.v[k];
    return r;
}
Vec velocity(const Body &b, const Vec &r) {
    return addScaled(read(b.v), cross(read(b.spin.velocity), r), 1);
}
Vec inverse(const Body &b, const Vec &torque, int d) {
    // A velocidade angular limitada a zero não absorve parte do impulso.
    // Aplique a mesma restrição ao calcular a massa e ao atualizar o giro.
    if (!b.inverseMass || !b.spin.limit) return {};
    if (d == 2) return {0, 0, torque[2] * b.invInertia[2]};
    using somnium::angular::Quaternion;
    const auto &r = b.rotation;
    const auto &p = b.principal;
    Quaternion q{r[0], r[1], r[2], r[3]};
    if (!q.x && !q.y && !q.z && !q.w) q.w = 1;
    if (p[0] || p[1] || p[2]) q = q * Quaternion{p[0], p[1], p[2], p[3]};
    auto axes = ob::rotation(q.x, q.y, q.z, q.w);
    Vec local = ob::toLocal(axes, torque);
    for (int k = 0; k < 3; ++k) local[k] *= b.invInertia[k];
    return ob::toWorld(axes, local);
}
double mobility(const Body &b, const Vec &arm, const Vec &axis, int d) {
    const Vec moment = cross(arm, axis);
    double m = dot(moment, inverse(b, moment, d));
    for (int k = 0; k < d; ++k) m += b.mobility(k) * axis[k] * axis[k];
    return m;
}
// Braço da região de apoio mais próxima do centro de massa. A dilatação
// por um raio não cria torque na direção da normal.
Vec supportArm(const Body &box, const Vec &center, int d) {
    const auto axes = orientedPair::axes(box, d);
    Vec arm{};
    for (int k = 0; k < d; ++k) {
        const double p = dot(axes[k], center), h = box.coreHalf(k);
        arm = addScaled(arm, axes[k], std::clamp(p, -h, h) - p);
    }
    return arm;
}
// Uma plataforma cinemática não cede ao impulso. No eixo travado, limite
// sua contribuição à fração que o corpo pode absorver sem ser ejetado
// pelo eixo livre. Os braços referem-se ao mesmo instante e ponto.
Vec platformCorrection(const Body &a, const Body &b, const Vec &ra, const Vec &rb, const Vec &n, int d) {
    if (a.inverseMass && b.inverseMass) return {};
    const Body &body = a.inverseMass ? a : b, &base = a.inverseMass ? b : a;
    if (!body.inverseMass || !body.locks) return {};
    const Vec delta = a.inverseMass ? addScaled(rb, ra, -1) : addScaled(ra, rb, -1);
    Vec imposed = velocity(base, delta);
    bool blocked = false;
    for (int k = 0; k < d; ++k) {
        if (!body.frozen(k)) imposed[k] = 0;
        else if (n[k] && imposed[k]) blocked = true;
    }
    if (!blocked) return {};
    // Em apoio central os cantos não podem girar juntos na direção da
    // plataforma. Fora do apoio, a distância à borda permite transferir
    // torque. Use a mesma mobilidade em toda a região de contato.
    const Vec center = addScaled(delta, read(base.lever), -1);
    double mass = mobility(body, supportArm(base, center, d), n, d);
    const Vec pivot = read(body.lever);
    if (dot(pivot, pivot)) mass = std::max(mass, mobility(body, supportArm(body, pivot, d), n, d));
    const double share = std::min(1., mass / body.inverseMass);
    return addScaled({}, imposed, a.inverseMass ? 1 - share : share - 1);
}
Vec relativeVelocity(const Body &a, const Body &b, const Vec &ra, const Vec &rb, const Vec &correction) {
    return addScaled(addScaled(velocity(a, ra), velocity(b, rb), -1), correction, 1);
}
Vec relativeVelocity(const Body &a, const Body &b, const Vec &ra, const Vec &rb, const Vec &n, int d) {
    return relativeVelocity(a, b, ra, rb, platformCorrection(a, b, ra, rb, n, d));
}
void apply(Body &b, const Vec &r, const Vec &impulse, int d) {
    if (!b.inverseMass) return;
    Vec delta = inverse(b, cross(r, impulse), d);
    for (int k = 0; k < d; ++k)
        b.v[k] = float(b.v[k] + impulse[k] * b.mobility(k));
    double *w = b.spin.velocity;
    for (int k = 0; k < 3; ++k) w[k] += delta[k];
    const double square = dot(read(w), read(w));
    if (square > b.spin.limit * b.spin.limit) {
        const double scale = b.spin.limit / std::sqrt(square);
        for (int k = 0; k < 3; ++k) w[k] *= scale;
    }
}
} // namespace impact

double angularSpeed(const Body &b) {
    const auto w = impact::read(b.spin.velocity);
    return std::sqrt(impact::dot(w, w));
}

double closingSpeed(const Body &a, const Body &b, const Hit &hit, int d) {
    using namespace impact;
    const auto n = read(hit.normal);
    return dot(relativeVelocity(a, b, arm(a, hit, d), arm(b, hit, d), n, d), n);
}

void moveBody(Body &b, int d, double dt, bool wholeStep = false) {
    if (dt <= 0) return;
    using namespace somnium::angular;
    const double speed = angularSpeed(b);
    if (!speed) {
        // No passo linear inteiro, arredonde a translação antes de somá-la.
        // Mantenha a precisão dos tempos fracionários de impacto e das juntas.
        if (wholeStep && (d == 2 || b.inverseMass > 0)) {
            for (int k = 0; k < d; ++k) b.p[k] += float(dt) * b.v[k];
        } else {
            for (int k = 0; k < d; ++k) b.p[k] = float(b.p[k] + dt * b.v[k]);
        }
        return;
    }
    const double angle = .5 * speed * dt, s = std::sin(angle) / speed;
    const auto &w = b.spin.velocity;
    Quaternion turn{w[0]*s, w[1]*s, w[2]*s, std::cos(angle)};
    Quaternion q = turn * fromEuler(b.spin.rotation);
    if (d == 2) {
        if (wholeStep && dt == float(dt) && std::isfinite(float(b.spin.rotation[2])) && std::isfinite(float(w[2]))) {
            // A física soma em radianos float. Guarde o produto em graus sem
            // arredondar novamente a pose da qual partirá o próximo passo.
            const float previous = float(b.spin.rotation[2] * float(radians));
            const float next = previous + float(w[2]) * float(dt);
            b.spin.rotation[2] = double(next) * float(1. / radians);
        } else b.spin.rotation[2] += w[2] * dt / radians;
        const double z = .5 * b.spin.rotation[2] * radians;
        q = {0, 0, std::sin(z), std::cos(z)};
    } else toEuler(q, b.spin.rotation);
    b.rotation[0] = float(q.x);
    b.rotation[1] = float(q.y);
    b.rotation[2] = float(q.z);
    b.rotation[3] = float(q.w);
    // Sem braço, o giro não altera a translação do centro de massa.
    if (wholeStep && d == 2 && !b.lever[0] && !b.lever[1]) {
        for (int k = 0; k < d; ++k) b.p[k] += float(dt) * b.v[k];
        return;
    }
    const auto basis = impact::ob::rotation(turn.x, turn.y, turn.z, turn.w);
    const auto newLever = impact::ob::toWorld(basis, impact::read(b.lever));
    for (int k = 0; k < d; ++k) {
        b.p[k] = float(b.p[k] + dt * b.v[k] + (newLever[k] - b.lever[k]));
        b.lever[k] = newLever[k];
    }
}
