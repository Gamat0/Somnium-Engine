// SPDX-License-Identifier: MIT
// Parte de physics.cpp. Cada intervalo entre impulsos é um segmento de
// velocidade constante. Os instantes são em segundos desde o início do subpasso.
#pragma once
namespace ccd {
constexpr int MaxImpacts = 16;
struct Event {
    double time;
    int other = -1;
    Hit hit;
};
struct Motion {
    double start, low[3], high[3], arcSpeed;
    Event next;
    int impacts;
    float savedMass, savedVelocity[3];
    double savedSpin[3], savedInertia[3];
};
Motion paths[Capacity];
int sensors[Capacity], sensorCount;

double at(int i, int k, double t) {
    return bodies[i].p[k] + (t - paths[i].start) * bodies[i].v[k];
}
double orbitRadius(const Body &b, int d) {
    // A dilatação esférica é invariante por rotação. Só o núcleo e o
    // deslocamento até o centro de massa ampliam o arco varrido.
    double core = 0, offset = 0;
    for (int k = 0; k < d; ++k) {
        const double h = b.coreHalf(k);
        core += h * h;
        offset += b.lever[k] * b.lever[k];
    }
    return std::sqrt(core) + std::sqrt(offset);
}
void bounds(int i, int d, double end) {
    auto &m = paths[i];
    const auto &b = bodies[i];
    const double omega = angularSpeed(b);
    m.arcSpeed = 0;
    double arc = 0;
    if (omega > 0) {
        const double radius = orbitRadius(b, d);
        m.arcSpeed = omega * radius;
        arc = std::min(2 * radius, m.arcSpeed * (end - m.start));
    }
    const auto axes = orientedPair::axes(b, d);
    for (int k = 0; k < d; ++k) {
        const double start = b.p[k], finish = at(i, k, end);
        double width = b.radius() + arc;
        for (int j = 0; j < d; ++j) width += std::abs(axes[j][k]) * b.coreHalf(j);
        const double margin = somnium::queries::oriented::eps * std::max(1., width);
        m.low[k] = std::min(start, finish) - width - margin;
        m.high[k] = std::max(start, finish) + width + margin;
    }
}
bool separated(int i, int j, int d) {
    for (int k = 0; k < d; ++k)
        if (paths[i].low[k] > paths[j].high[k] || paths[j].low[k] > paths[i].high[k]) return true;
    return false;
}
void advance(int i, int d, double until) {
    if (until > paths[i].start) moveBody(bodies[i], d, until - paths[i].start);
    paths[i].start = until;
}

// No referencial que gira com uma lâmina comprida, um alvo junto do pivô
// pode se mover muito mais devagar que a ponta. A velocidade relativa dos
// centros é v - ω × r. Seu módulo máximo ocorre num dos extremos do trecho
// porque r varia linearmente. Soma-se o giro relativo do outro núcleo.
double rotatingBound(int ia, int ib, int d, double start, double end) {
    using namespace impact;
    const Body &a = bodies[ia], &b = bodies[ib];
    Vec r{}, v{};
    for (int k = 0; k < d; ++k) {
        r[k] = (at(ia, k, start) - a.lever[k]) - (at(ib, k, start) - b.lever[k]);
        v[k] = double(a.v[k]) - b.v[k];
    }
    const Vec last = addScaled(r, v, end - start);
    const Vec wa = read(a.spin.velocity), wb = read(b.spin.velocity);
    const Vec delta = addScaled(wa, wb, -1);
    const double spin = std::sqrt(dot(delta, delta));
    auto inFrame = [&](const Vec &w, const Body &other) {
        const Vec before = addScaled(v, cross(w, r), -1), after = addScaled(v, cross(w, last), -1);
        return std::sqrt(std::max(dot(before, before), dot(after, after))) + spin * orbitRadius(other, d);
    };
    return std::min(inFrame(wa, b), inFrame(wb, a));
}

// A separação no eixo atual é um limite inferior da distância. Enquanto
// esse plano separa os volumes não há contato, mesmo se a normal mudar.
// Cada avaliação parte da pose inicial do segmento, sem acumular erros.
bool angularSweep(int ia, int ib, int d, double start, double end, Event &event) {
    const auto &ma = paths[ia], &mb = paths[ib];
    const double arc = ma.arcSpeed + mb.arcSpeed;
    const double local = rotatingBound(ia, ib, d, start, end);
    constexpr double tolerance = 2e-6;
    double time = start;
    bool touching = false;
    for (int i = 0; i < 128 && time <= end; ++i) {
        Body a = bodies[ia], b = bodies[ib];
        if (time > ma.start) moveBody(a, d, time - ma.start);
        if (time > mb.start) moveBody(b, d, time - mb.start);
        Hit hit{};
        if (!orientedPair::test(a, b, d, hit, std::numeric_limits<double>::infinity(),
                                orientedPair::center(a, d), orientedPair::center(b, d))) return false;
        const double gap = -double(hit.depth);
        double step;
        if (gap <= tolerance) {
            // Um apoio já resolvido pode voltar a se aproximar por uma
            // fração da tolerância. Não consumir impactos com esse resíduo.
            const double speed = closingSpeed(a, b, hit, d);
            const bool approaching = touching ? speed * (end - time) < -tolerance : speed * end < -1e-7;
            if (a.sensor || b.sensor || (approaching && normalMobility(a, b, d, hit) > 1e-9f)) {
                event = {time, ib, hit};
                return true;
            }
            // Após um ricochete, sair da faixa de contato sem descartar
            // outra passagem da mesma lâmina no restante do intervalo.
            if (!(local * (end - time) > tolerance)) return false;
            touching = true;
            step = std::max(4 * tolerance, -gap) / local;
        } else {
            touching = false;
            double bound = arc;
            for (int k = 0; k < d; ++k)
                bound -= (double(a.v[k]) - b.v[k]) * hit.normal[k];
            bound = std::min(bound, local);
            if (!(bound > 0)) return false;
            step = (gap - .25 * tolerance) / bound;
        }
        if (time >= end || !(time + step > time)) return false;
        time = std::min(time + step, end);
    }
    return false;
}

// Mesmo sem giro inicial, um corpo com a translação travada pode girar
// ao receber um impacto fora do pivô. O braço precisa da pose no encontro.
bool movableAt(int ia, int ib, int d, double time, double end, Hit hit) {
    const Body &a = bodies[ia], &b = bodies[ib];
    if (!a.locks && !b.locks && a.inverseMass + b.inverseMass > 1e-9f) return true;
    const double da = time - paths[ia].start, db = time - paths[ib].start;
    if (!hit.oriented) {
        ContactData contact{};
        firstContact(contact, a, b, d, hit, da, db);
        std::copy_n(contact.point, 3, hit.point);
    }
    const auto n = impact::read(hit.normal);
    const auto ra = impact::arm(a, hit, d, da), rb = impact::arm(b, hit, d, db);
    // Se a plataforma ainda se aproxima no eixo bloqueado, a resposta já
    // resolvida não deve consumir repetidamente o orçamento de impactos.
    if ((!a.inverseMass || !b.inverseMass) &&
        impact::dot(impact::relativeVelocity(a, b, ra, rb, n, d), n) * end >= -1e-7) return false;
    return impact::mobility(a, ra, n, d) + impact::mobility(b, rb, n, d) > 1e-9;
}

bool sweep(int ia, int ib, int d, double end, Event &event) {
    const Body &a = bodies[ia], &b = bodies[ib];
    const double start = std::max(paths[ia].start, paths[ib].start);
    if (start > end) return false;
    if (paths[ia].arcSpeed || paths[ib].arcSpeed) return angularSweep(ia, ib, d, start, end, event);
    const double radius = double(a.radius()) + b.radius();
    const bool sensor = a.sensor || b.sensor;
    if (a.rotated(d) || b.rotated(d)) {
        somnium::queries::Vec pa{}, pb{};
        for (int k = 0; k < d; ++k) {
            pa[k] = at(ia, k, start);
            pb[k] = at(ib, k, start);
        }
        Hit hit{};
        double time = 0;
        if (!orientedPair::test(a, b, d, hit, 0, pa, pb, end - start, &time)) return false;
        if (!sensor) {
            double speed = 0;
            for (int k = 0; k < d; ++k) speed += (double(a.v[k]) - b.v[k]) * hit.normal[k];
            if (speed * end >= -1e-7 || !movableAt(ia, ib, d, start + time, end, hit)) return false;
        }
        event = {std::min(end, start + time), ib, hit};
        return true;
    }
    double p[3]{}, v[3]{}, h[3]{};
    double entry = -std::numeric_limits<double>::infinity(), exit = end - start;
    int axis = 0;
    // Interseção dos intervalos de cada eixo, em movimento relativo.
    for (int k = 0; k < d; ++k) {
        p[k] = at(ia, k, start) - at(ib, k, start);
        v[k] = double(a.v[k]) - b.v[k];
        h[k] = double(a.coreHalf(k)) + b.coreHalf(k);
        const double width = h[k] + radius;
        if (v[k] == 0) {
            if (std::abs(p[k]) > width) return false;
            continue;
        }
        const double near = (-std::copysign(width, v[k]) - p[k]) / v[k];
        const double far = (std::copysign(width, v[k]) - p[k]) / v[k];
        if (near > entry) {
            entry = near;
            axis = k;
        }
        exit = std::min(exit, far);
        if (entry > exit || exit < 0) return false;
    }
    Hit hit{};
    bool inside = false;
    if (entry <= 0) {
        // Contato inicial. Reutiliza a normal de menor penetração do solver.
        Body local = a, origin = b;
        for (int k = 0; k < d; ++k) {
            local.p[k] = float(p[k]);
            origin.p[k] = 0;
        }
        inside = contact(local, origin, d, hit) && hit.depth >= 0;
    }
    double time = 0;
    if (!inside) {
        hit = {};
        if (radius > 0) {
            double normal[3]{};
            if (!somnium::queries::rounded(d, p, v, h, radius, std::max(0., entry), exit, time, normal))
                return false;
            for (int k = 0; k < d; ++k) hit.normal[k] = float(normal[k]);
        } else {
            if (entry < 0) return false;
            time = entry;
            hit.normal[axis] = v[axis] < 0 ? 1.f : -1.f;
        }
    }
    if (!sensor) {
        double speed = 0;
        for (int k = 0; k < d; ++k) speed += v[k] * hit.normal[k];
        // A resolução discreta cobre movimentos residuais abaixo da tolerância.
        if (speed * end >= -1e-7 || !movableAt(ia, ib, d, start + time, end, hit)) return false;
    }
    event = {std::min(end, start + time), ib, hit};
    return true;
}

// O modo de varredura tem prioridade se um dos dois volumes exigir o
// instante geométrico do toque. Gatilhos continuam usando o arco completo.
bool speculative(const Body &a, const Body &b, int d) {
    return d == 3 && (a.continuous == 3 || b.continuous == 3) &&
           a.continuous != 1 && b.continuous != 1;
}
void anticipate(int i, int j, int d, double end) {
    using namespace impact;
    Body &a = bodies[i], &b = bodies[j];
    if (!speculative(a, b, d) || a.sensor || b.sensor || separated(i, j, d) || !allowed(i, j)) return;
    Hit hit{};
    if (!orientedPair::test(a, b, d, hit, std::numeric_limits<double>::infinity(),
                            orientedPair::center(a, d), orientedPair::center(b, d))) return;
    const Vec n = read(hit.normal);
    const double gap = std::max(0., -double(hit.depth));
    // A testemunha do algoritmo de distância fica no meio da folga.
    // A referência de esfera contra caixa usa o ponto da face plana.
    if (a.shape == 0 || b.shape == 0)
        for (int k = 0; k < d; ++k)
            hit.point[k] += float(n[k] * (a.shape == 0 ? .5 : -.5) * gap);
    const Vec ra = arm(a, hit, d), rb = arm(b, hit, d);
    const double approach = -dot(relativeVelocity(a, b, ra, rb, n, d), n);
    if (approach <= 0 || approach * end + 2 * contactOffset < gap) return;
    const double allowedSpeed = .8 * gap / end;
    if (gap <= 1e-6) {
        resolve(i, j, d, hit, true);
        return;
    }
    // Na antecipação a massa efetiva inclui a translação livre. As travas
    // projetam o resultado depois do cálculo do impulso no ponto da superfície.
    const Vec ma = cross(ra, n), mb = cross(rb, n);
    const double mass = a.inverseMass + b.inverseMass + dot(ma, inverse(a, ma, d)) +
                        dot(mb, inverse(b, mb, d));
    if (mass <= 1e-9 || approach <= allowedSpeed || normalMobility(a, b, d, hit) <= 1e-9) return;
    const double change = (approach - allowedSpeed) / mass;
    const Vec impulse = addScaled({}, n, change);
    const int index = addPair(i, j);
    if (index >= 0) {
        auto &out = contactData[index];
        if (!out.valid) firstContact(out, a, b, d, hit, 0, 0);
        out.normalImpulse += float(change);
        for (int k = 0; k < d; ++k) out.impulse[k] += float((pairs[index][0] == i ? 1 : -1) * impulse[k]);
    }
    apply(a, ra, impulse, d);
    apply(b, rb, addScaled({}, impulse, -1), d);
}

// Cada par tem um único responsável. Uma mudança de velocidade invalida
// os candidatos que dependiam daquele corpo, inclusive quando ele era o alvo.
void candidate(int i, int j, int d, double end) {
    const auto &a = bodies[i], &b = bodies[j];
    if (i == j || !a.continuous || a.sensor || b.sensor || (b.continuous && i > j) ||
        speculative(a, b, d) || separated(i, j, d) || !allowed(i, j)) return;
    auto &best = paths[i].next;
    Event hit{};
    if (sweep(i, j, d, end, hit) && (best.other < 0 || hit.time < best.time ||
                                   (hit.time == best.time && j < best.other)))
        best = hit;
}

// Sensores só consultam o segmento realmente percorrido. Nada é disparado
// atrás de uma parede que desviou o corpo antes do fim do intervalo.
void trigger(int i, int j, int d, double end) {
    if ((!bodies[i].continuous && !bodies[j].continuous) || separated(i, j, d) || !allowed(i, j)) return;
    Event hit{};
    if (sweep(i, j, d, end, hit)) addPair(i, j);
}
void scan(int count, int d, double end, bool triggers, bool predict = false) {
    for (int i = 1; i < count; ++i) {
        int current = order[i], j = i;
        while (j > 0 && paths[current].low[0] < paths[order[j - 1]].low[0]) {
            order[j] = order[j - 1];
            --j;
        }
        order[j] = current;
    }
    for (int a = 0; a < count; ++a) {
        int i = order[a];
        for (int b = a + 1; b < count; ++b) {
            int j = order[b];
            if (paths[j].low[0] > paths[i].high[0]) break;
            if (predict) anticipate(i, j, d, end);
            else if (triggers) {
                if (bodies[i].sensor || bodies[j].sensor) trigger(i, j, d, end);
            } else if (bodies[i].continuous && (!bodies[j].continuous || i < j))
                candidate(i, j, d, end);
            else if (bodies[j].continuous)
                candidate(j, i, d, end);
        }
    }
}
void integrate(int count, int d, double end) {
    sensorCount = 0;
    bool predict = false;
    for (int i = 0; i < count; ++i) {
        paths[i] = {};
        bounds(i, d, end);
        if (bodies[i].sensor) sensors[sensorCount++] = i;
        predict |= bodies[i].continuous == 3;
    }
    if (predict) {
        scan(count, d, end, false, true);
        for (int i = 0; i < count; ++i) bounds(i, d, end);
    }
    scan(count, d, end, false);
    for (;;) {
        int a = -1;
        for (int i = 0; i < count; ++i)
            if (paths[i].next.other >= 0 && (a < 0 || paths[i].next.time < paths[a].next.time)) a = i;
        if (a < 0) break;
        const Event event = paths[a].next;
        int b = event.other;
        const bool changedA = bodies[a].inverseMass > 0, changedB = bodies[b].inverseMass > 0;
        for (int i : {a, b}) {
            if (bodies[i].inverseMass == 0) continue;
            for (int k = 0; k < sensorCount; ++k)
                trigger(i, sensors[k], d, event.time);
            advance(i, d, event.time);
        }
        // A pose girada é necessária para o braço do impulso, mas os
        // sensores ainda precisam consultar a trajetória cinemática inteira.
        const int fixed = !changedA ? a : (!changedB ? b : -1);
        if (fixed >= 0 && paths[fixed].arcSpeed) {
            const Body saved = bodies[fixed];
            moveBody(bodies[fixed], d, event.time - paths[fixed].start);
            resolve(a, b, d, event.hit, true);
            const float ground = bodies[fixed].ground;
            bodies[fixed] = saved;
            bodies[fixed].ground = ground;
        } else {
            resolve(a, b, d, event.hit, true, event.time - paths[a].start, event.time - paths[b].start);
        }
        for (int i : {a, b}) {
            auto &m = paths[i];
            auto &body = bodies[i];
            // Em um aprisionamento ou ricochete extremo, conservar a última
            // posição segura só deste corpo até o próximo subpasso.
            if (body.inverseMass > 0 && ++m.impacts == MaxImpacts) {
                m.savedMass = body.inverseMass;
                body.inverseMass = 0;
                std::copy_n(body.v, 3, m.savedVelocity);
                std::fill_n(body.v, 3, 0.f);
                std::copy_n(body.spin.velocity, 3, m.savedSpin);
                std::copy_n(body.invInertia, 3, m.savedInertia);
                std::fill_n(body.spin.velocity, 3, 0.);
                std::fill_n(body.invInertia, 3, 0.);
            }
            bounds(i, d, end);
        }
        for (int i = 0; i < count; ++i) {
            if (!bodies[i].continuous || bodies[i].sensor) continue;
            auto &next = paths[i].next;
            if ((changedA && (i == a || next.other == a)) || (changedB && (i == b || next.other == b))) {
                next = {};
                for (int j = 0; j < count; ++j) candidate(i, j, d, end);
            } else {
                if (changedA) candidate(i, a, d, end);
                if (changedB) candidate(i, b, d, end);
            }
        }
    }
    if (sensorCount) scan(count, d, end, true);
    for (int i = 0; i < count; ++i) {
        advance(i, d, end);
        if (paths[i].savedMass) {
            bodies[i].inverseMass = paths[i].savedMass;
            std::copy_n(paths[i].savedVelocity, 3, bodies[i].v);
            std::copy_n(paths[i].savedSpin, 3, bodies[i].spin.velocity);
            std::copy_n(paths[i].savedInertia, 3, bodies[i].invInertia);
        }
    }
}
} // namespace ccd
