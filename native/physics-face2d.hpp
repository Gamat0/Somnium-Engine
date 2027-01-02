// SPDX-License-Identifier: MIT
// Par isolado em 2D. Somente o disco sem giro contra uma face imóvel,
// com movimento normal por alvo ou em repouso. Demais impactos continuam
// nos subpassos, inclusive quando há mais de um possível obstáculo.
#pragma once
namespace face2D {
// Kernel.pack usa ground como entrada temporária. O laço de physics
// elimina os marcadores antes de devolver apoio e contatos ao hospedeiro.
constexpr float moveInput = -1, fixedInput = -2;
int neighbor[Capacity];
bool active;
bool handled(int i, int j) {
    return active && (neighbor[i] == j || neighbor[j] == i);
}

// Se todos os corpos móveis já foram resolvidos, não repita a fase ampla
// apenas por causa da velocidade temporária consumida pelo alvo.
bool settled(int count) {
    if (!active) return false;
    for (int i = 0; i < count; ++i) {
        const auto &b = bodies[i];
        if (neighbor[i] < 0 && (b.inverseMass || b.sensor || b.v[0] || b.v[1] || angularSpeed(b))) return false;
    }
    return true;
}

constexpr int swept = -4, crowded = -3, excluded = -2, alone = -1;
constexpr float slop = .005f, gain = .2f, maximum = .2f;
constexpr int passes = 3;

float corrected(float position, float face, float normal, float reach) {
    for (int pass = 0; pass < passes; ++pass) {
        const float depth = reach - normal * (position - face);
        position += normal * std::clamp(gain * (depth - slop), 0.f, maximum);
        if (depth <= 3 * slop) break;
    }
    return position;
}

// Os arredondamentos das duas faces em coordenadas mundiais decidem
// qual delas está mais próxima. No empate, a face positiva prevalece.
bool solve(int disk, int box, float dt) {
    auto &a = bodies[disk];
    const auto &b = bodies[box];
    const float reach = a.radius() + contactOffset;
    for (int axis = 0; axis < 2; ++axis) {
        const int tangent = 1 - axis;
        if (a.v[tangent] || std::abs(a.p[tangent] - b.p[tangent]) + reach >= b.half[tangent]) continue;
        const float low = b.p[axis] - b.half[axis], high = b.p[axis] + b.half[axis];
        if (!(low < high)) continue;
        const float start = a.p[axis], end = start + dt * a.v[axis];
        const float normal = high - end <= end - low ? 1.f : -1.f;
        const float face = normal > 0 ? high : low;
        const float depth = reach - normal * (end - face);
        if (!(depth >= 0) || depth >= reach + b.half[tangent] - std::abs(a.p[tangent] - b.p[tangent])) continue;
        if (a.v[axis]) {
            // Adie apenas a primeira entrada. O centro precisa ficar na
            // metade de chegada e escolher a mesma face no passo seguinte.
            if (normal * (start - face) <= reach + contactTolerance ||
                normal * (end - b.p[axis]) <= contactTolerance || a.v[axis] * normal >= 0) return false;
            a.p[axis] = end;
            a.v[axis] = 0; // a velocidade persistente volta em finishMoves2D
            return true;
        }
        // O contato pertence à pose anterior. A correção não injeta impulso
        // e o total de iterações é independente dos subpassos de outros pares.
        Hit hit{};
        hit.oriented = true;
        hit.depth = depth;
        hit.normal[axis] = normal;
        hit.point[axis] = start - normal * (a.radius() - depth * .5f);
        hit.point[tangent] = a.p[tangent];
        const int pair = addPair(disk, box);
        if (pair >= 0) firstContact(contactData[pair], a, b, 2, hit, 0, 0);
        // Tal como em solveContact, a margem externa sozinha não é piso.
        if (axis == 1 && depth - contactOffset >= -contactTolerance)
            (normal > 0 ? a : bodies[box]).ground = 1;
        a.p[axis] = corrected(start, face, normal, reach);
        return true;
    }
    return false;
}

// Um avanço maior que a distância da entrada ao centro pode pular
// a face ou trocar seu lado entre duas amostras. Faça uma varredura real
// desse movimento mesmo quando houver outros obstáculos no caminho.
bool needsSweep(const Body &a, const Body &b, float dt, int steps) {
    if (a.ground != moveInput || (!a.v[0] && !a.v[1])) return false;
    // Cruze os intervalos de tempo dos dois eixos. O disco pode começar
    // fora da largura da parede e alcançar a face durante o avanço.
    double entry = 0, exit = 1;
    bool risk = false;
    for (int k = 0; k < 2; ++k) {
        const double travel = double(dt) * a.v[k];
        const double center = double(b.p[k]) - a.p[k];
        const double reach = double(a.radius()) + b.half[k];
        if (!travel) {
            if (std::abs(center) > reach) return false;
            continue;
        }
        risk |= std::abs(travel) > reach * steps && travel * center > 0 &&
                std::abs(travel) >= std::abs(center);
        const double t0 = (center - reach) / travel;
        const double t1 = (center + reach) / travel;
        entry = std::max(entry, std::min(t0, t1));
        exit = std::min(exit, std::max(t0, t1));
        if (entry > exit) return false;
    }
    return risk;
}
void restore(int count) {
    for (int i = 0; i < count; ++i)
        if (neighbor[i] == swept) bodies[i].continuous = 0;
}

bool begin(int count, float dt, int steps) {
    bool candidate = false, hasWall = false;
    for (int i = 0; i < count; ++i) {
        const auto &a = bodies[i];
        const bool moving = a.v[0] || a.v[1];
        const bool possible = a.shape == 1 && a.inverseMass > 0 && !a.sensor && !a.continuous &&
            !a.bounce && !a.locks && !a.joint && !angularSpeed(a) && !a.lever[0] && !a.lever[1] &&
            (!moving || a.ground == moveInput);
        neighbor[i] = possible ? alone : excluded;
        candidate |= possible;
        hasWall |= a.ground == fixedInput && !a.shape && !a.sensor && !a.continuous && !a.rotated(2);
    }
    if (!candidate || !hasWall) return false;

    // Reutilize os volumes varridos antes do início do CCD. Verifique também
    // o trajeto máximo da correção e as duas pontas de cada junta.
    int cuts[2]{};
    for (int i = 0; i < count; ++i) {
        auto &m = ccd::paths[i];
        const auto &a = bodies[i];
        const bool turning = a.rotated(2) || angularSpeed(a);
        if (turning) {
            m.start = 0;
            ccd::bounds(i, 2, dt);
        }
        if (a.joint && a.target >= 1 && a.target <= count && std::trunc(a.target) == a.target)
            neighbor[int(a.target) - 1] = excluded;
        const float extra = neighbor[i] == alone && !a.v[0] && !a.v[1] ? passes * maximum : 0;
        for (int k = 0; k < 2; ++k) {
            if (!turning) {
                const double start = a.p[k], end = start + double(dt) * a.v[k];
                m.low[k] = std::min(start, end) - a.half[k];
                m.high[k] = std::max(start, end) + a.half[k];
            }
            m.low[k] -= contactOffset + extra;
            m.high[k] += contactOffset + extra;
            if (!std::isfinite(m.low[k]) || !std::isfinite(m.high[k])) return false;
            if (i && (ccd::paths[i - 1].high[k] < m.low[k] || m.high[k] < ccd::paths[i - 1].low[k]))
                ++cuts[k];
        }
    }
    const int axis = cuts[1] > cuts[0] ? 1 : 0;
    const auto earlier = [axis](int i, int j) { return ccd::paths[i].low[axis] < ccd::paths[j].low[axis]; };
    if (!std::is_sorted(order, order + count, earlier)) std::sort(order, order + count, earlier);
    bool sweep = false;
    const auto check = [&](int i, int j) {
        if (neighbor[i] == excluded || neighbor[i] == swept) return;
        auto &a = bodies[i];
        const auto &b = bodies[j];
        const bool wall = b.ground == fixedInput && !b.inverseMass && !b.v[0] && !b.v[1] &&
                          !angularSpeed(b) && !b.rotated(2) && discreteRoundBox(a, b);
        if (wall && needsSweep(a, b, dt, steps)) {
            a.continuous = 1;
            neighbor[i] = swept;
            sweep = true;
        } else {
            // A correção por face continua exclusiva do movimento normal.
            const bool axial = !a.v[0] || !a.v[1];
            neighbor[i] = axial && neighbor[i] == alone && wall ? j : crowded;
        }
    };
    for (int i = 0; i < count; ++i) {
        const int x = order[i];
        for (int j = i + 1; j < count; ++j) {
            const int y = order[j];
            if (ccd::paths[y].low[axis] > ccd::paths[x].high[axis]) break;
            if ((neighbor[x] == excluded && neighbor[y] == excluded) ||
                ccd::separated(x, y, 2) || !allowed(x, y)) continue;
            check(x, y);
            check(y, x);
        }
    }
    for (int i = 0; i < count; ++i) {
        order[i] = i;
        if (neighbor[i] < 0) continue;
        if (solve(i, neighbor[i], dt)) active = true;
        else neighbor[i] = excluded;
    }
    return sweep;
}
} // namespace face2D
