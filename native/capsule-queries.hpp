// SPDX-License-Identifier: MIT
#pragma once

// Incluído por queries.hpp. A caixa pode se reduzir a uma aresta ou a um
// ponto. A dilatação pelo raio recupera a cápsula ou a esfera do alvo.
namespace somnium::queries {
namespace segmentTest {
struct Closest {
    Vec point{}, delta{};
    double squared = std::numeric_limits<double>::infinity();
};

// Em cada trecho entre planos de faces a distância quadrática é uma
// parábola. Resolver o mínimo de cada trecho também cobre o meio do corpo,
// mesmo quando ambas as pontas passam longe do obstáculo.
inline Closest nearest(int d, const Vec &p, const Vec &segment, const Vec &half) {
    double cuts[8]{0, 1};
    int count = 2;
    for (int k = 0; k < d; ++k) {
        if (!segment[k] || !half[k]) continue;
        for (double edge : {-half[k], half[k]}) {
            const double u = (edge - p[k]) / segment[k];
            if (u <= 0 || u >= 1) continue;
            int j = count++;
            while (cuts[j - 1] > u) {
                cuts[j] = cuts[j - 1];
                --j;
            }
            cuts[j] = u;
        }
    }
    Closest best;
    bool flat = false;
    for (int i = 1; i < count; ++i) {
        const double lo = cuts[i - 1], hi = cuts[i], mid = .5 * (lo + hi);
        if (lo == hi) continue;
        double a = 0, b = 0;
        for (int k = 0; k < d; ++k) {
            const double x = p[k] + mid * segment[k];
            if (half[k] && std::abs(x) <= half[k]) continue;
            a += segment[k] * segment[k];
            b += segment[k] * (p[k] - std::copysign(half[k], x));
        }
        const double u = a ? std::clamp(-b / a, lo, hi) : mid;
        Closest test;
        test.squared = 0;
        for (int k = 0; k < d; ++k) {
            const double x = p[k] + u * segment[k];
            test.point[k] = std::clamp(x, -half[k], half[k]);
            test.delta[k] = x - test.point[k];
            test.squared += test.delta[k] * test.delta[k];
        }
        if (test.squared < best.squared || (test.squared == best.squared && !flat && !a)) {
            flat = !a;
            best = test;
        }
    }
    return best;
}
} // namespace segmentTest

// Avanço conservativo. O plano que separa os pontos mais próximos fornece
// um limite inferior para o próximo instante possível de contato. Não há
// amostragem do caminho nem subpassos dependentes da velocidade do objeto.
inline bool sweepSegment(int dimensions, const Vec &start, const Vec &segment, const Vec &velocity,
                         const Vec &half, double radius, double limit, Result &result,
                         bool overlap = false, bool initial = false) {
    double begin = 0, end = overlap ? 0 : limit;
    constexpr double eps = 64 * std::numeric_limits<double>::epsilon();
    const double tolerance = eps * std::max({1., length(half), length(segment), radius});
    for (int k = 0; k < dimensions; ++k) {
        const double extent = half[k] + radius + tolerance;
        const double lo = -extent - std::max(0., segment[k]) - start[k];
        const double hi = extent - std::min(0., segment[k]) - start[k];
        if (!velocity[k]) {
            if (lo > 0 || hi < 0) return false;
        } else {
            const double a = lo / velocity[k], b = hi / velocity[k];
            begin = std::max(begin, std::min(a, b));
            end = std::min(end, std::max(a, b));
            if (begin > end) return false;
        }
    }
    double t = begin;
    for (int iteration = 0; iteration < 64; ++iteration) {
        Vec p{};
        for (int k = 0; k < dimensions; ++k) p[k] = start[k] + t * velocity[k];
        const auto pair = segmentTest::nearest(dimensions, p, segment, half);
        const double distance = std::sqrt(pair.squared);
        const double tol = tolerance + eps * t;
        if (overlap) return distance <= radius + tol;
        if (distance <= radius + tol) {
            if (t == 0 && distance < radius - tol) {
                result = {};
                return initial;
            }
            if (!(distance > 0)) return false;
            result = {t, pair.point, pair.delta};
            for (double &v : result.normal) v /= distance;
            return true;
        }
        double closing = 0;
        for (int k = 0; k < dimensions; ++k) closing -= velocity[k] * pair.delta[k];
        if (!(closing > 0)) return false;
        const double next = t + (distance - radius) * distance / closing;
        if (next > end + tol || next <= t || t == end) return false;
        t = std::min(next, end);
    }
    return false;
}

inline bool capsuleQuery(Query &q, const Vec &local, Vec half, int shape) {
    if (!(q.probeRadius > 0)) return false;
    double target = 0;
    if (shape == 1) {
        target = *std::min_element(half.begin(), half.begin() + q.dimensions);
        half = {};
    } else if (shape >= 2 && shape <= 4) {
        const int axis = shape - 2 < q.dimensions ? shape - 2 : 1;
        target = q.capsuleRadius(half, axis);
        const double extent = std::max(0., half[axis] - target);
        half = {};
        half[axis] = extent;
    }
    // Mesma margem de contato do CircleCast convertido. A sonda nativa
    // mede até a superfície geométrica e não inclui penetrações iniciais.
    if (q.contactMargin && shape == 0) target += .01;
    const double combined = target + q.probeRadius;
    const double radius = q.contactMargin ? std::max(.005, combined - .015) : combined;
    Result hit{};
    if (!sweepSegment(q.dimensions, local, q.segment, q.direction, half, radius, q.best.distance,
                      hit, false, q.initial))
        return false;
    double separation = radius;
    if (hit.normal == Vec{}) {
        if (!q.contactMargin) return q.inside(true);
        const auto pair = segmentTest::nearest(q.dimensions, local, q.segment, half);
        separation = std::sqrt(pair.squared);
        hit.point = pair.point;
        hit.normal = {1, 0, 0};
        if (separation > 0)
            for (int k = 0; k < q.dimensions; ++k) hit.normal[k] = pair.delta[k] / separation;
    }
    if (!q.hit(hit.distance, hit.normal)) return false;
    const double offset = target + .5 * (separation - combined);
    for (int k = 0; k < q.dimensions; ++k)
        q.best.point[k] = q.origin[k] - local[k] + hit.point[k] + hit.normal[k] * offset;
    return true;
}
} // namespace somnium::queries
