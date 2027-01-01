// SPDX-License-Identifier: MIT
#pragma once
// Contato discreto entre caixa dinâmica e superfície rígida sem atrito.
// A velocidade que corrige a penetração move a pose durante um intervalo.
// Só o impulso da etapa sem correção passa ao intervalo seguinte.
namespace support {
using namespace impact;

bool pair(const Body &body, const Body &base) {
    return body.positionIterations && body.velocityIterations && body.spin.limit > 0 &&
           body.inverseMass > 0 && !base.inverseMass && !base.v[0] && !base.v[1] && !base.v[2] &&
           !body.continuous && !base.continuous && !body.sensor && !base.sensor &&
           !body.shape && !base.shape && !body.joint && !base.joint && !body.locks &&
           !body.friction && !base.friction && !body.grip() && !base.grip() && !body.bounce && !base.bounce &&
           (body.invInertia[0] || body.invInertia[1] || body.invInertia[2]);
}

bool onFace(const Body &base, const Vec &n) {
    const auto axes = orientedPair::axes(base, 3);
    const Vec tilt = cross(axes[patch::face(axes, n, 3)], n);
    return dot(tilt, tilt) <= 1e-12;
}

struct Constraint {
    Vec r, point;
    double mass, bias, impulse;
};

void solve(int i, int j, Hit hit, double dt) {
    auto &body = bodies[i], &base = bodies[j];
    const Vec n = read(hit.normal);
    const Vec delta = addScaled(read(body.p), read(base.p), -1);
    patch::Polygon polygon{};
    if (!patch::footprint(base, body, n, delta, 3, polygon)) return;
    const auto axes = orientedPair::axes(base, 3);
    const double height = base.half[patch::face(axes, n, 3)];
    Constraint sites[12]{};
    int count = 0;
    // Ordem cíclica da face, começando pelo canto positivo. Não depende
    // da ordem dos objetos no lote nem da ordenação da fase ampla.
    for (int k = 0; k < polygon.count; ++k) {
        const Vec p = polygon.points[(k+2) % polygon.count];
        const double distance = dot(p, n) - height;
        if (distance > 2 * contactOffset + 1e-6) continue;
        const Vec r = addScaled(addScaled(read(body.lever), p, 1), delta, -1);
        const double mass = mobility(body, r, n, 3);
        if (mass <= 1e-9) continue;
        sites[count++] = {r, addScaled(p, n, -distance), mass, -.8 * distance / dt, 0};
    }
    if (!count) return;
    const int id = addPair(i, j);
    if (n[1] > .65 && hit.depth >= -.00001) body.ground = 1;
    auto pass = [&](bool position) {
        for (int k = 0; k < count; ++k) {
            auto &s = sites[k];
            const double target = position ? s.bias : std::min(0., s.bias);
            const double change = std::max(-s.impulse, (target - dot(velocity(body, s.r), n)) / s.mass);
            s.impulse += change;
            apply(body, s.r, addScaled({}, n, change), 3);
        }
    };
    const Vec incoming = read(body.v);
    for (int it = 0; it < body.positionIterations; ++it) pass(true);
    Body correction = body;
    for (int it = 0; it < body.velocityIterations; ++it) pass(false);
    // A integração regular ainda avançará a componente física, inclusive
    // se outro objeto da cena usar CCD. Aplique apenas a diferença aqui.
    for (int k = 0; k < 3; ++k) {
        correction.v[k] -= body.v[k];
        correction.spin.velocity[k] -= body.spin.velocity[k];
    }
    moveBody(correction, 3, dt);
    std::copy_n(correction.p, 3, body.p);
    std::copy_n(correction.lever, 3, body.lever);
    std::copy_n(correction.rotation, 4, body.rotation);
    std::copy_n(correction.spin.rotation, 3, body.spin.rotation);
    if (id < 0) return;
    auto &out = contactData[id];
    double total = 0;
    Vec point{};
    for (int k = 0; k < count; ++k) {
        total += sites[k].impulse;
        point = addScaled(point, sites[k].point, sites[k].impulse);
    }
    if (!out.valid) {
        for (int k = 0; k < 3; ++k) {
            out.normal[k] = float(n[k]);
            out.relative[k] = float(incoming[k]);
            out.point[k] = float(base.p[k] + (total > 0 ? point[k]/total : sites[0].point[k]));
        }
        out.separation = -hit.depth;
        out.valid = 1;
    }
    out.normalImpulse += float(total);
    for (int k = 0; k < 3; ++k) out.impulse[k] += float(n[k] * total);
}
} // namespace support
