// SPDX-License-Identifier: MIT
#pragma once
// Superfície de apoio. Uma caixa pode encostar numa quina, numa aresta
// ou numa face inteira. Resolver sempre o ponto mais baixo faz a reação
// alternar entre quinas, mesmo quando o objeto já deveria estar em repouso.
namespace patch {
using namespace impact;
double interval;
struct Site {
    Vec a, b, friction;
    double mass, target, impulse;
};
struct Polygon {
    Vec points[12]{};
    int count = 0;
    void trim(Vec axis, double bound) {
        if (count == 0) return;
        Vec result[12];
        int size = 0;
        Vec last = points[count - 1];
        double previous = dot(axis, last) - bound;
        for (int i = 0; i < count; ++i) {
            const Vec p = points[i];
            const double next = dot(axis, p) - bound;
            if ((previous > 0) != (next > 0)) {
                const double u = previous / (previous - next);
                result[size++] = addScaled(last, addScaled(p, last, -1), u);
            }
            if (next <= 0) result[size++] = p;
            last = p;
            previous = next;
        }
        count = size;
        std::copy_n(result, count, points);
    }
};
int face(const ob::Axes &axes, const Vec &n, int d) {
    int index = 0;
    for (int k = 1; k < d; ++k)
        if (std::abs(dot(axes[k], n)) > std::abs(dot(axes[index], n))) index = k;
    return index;
}
// Recorte a face incidente nas laterais da face de referência. As posições
// ficam relativas à caixa de referência para preservar a precisão à distância.
bool footprint(const Body &base, const Body &other, const Vec &normal, const Vec &offset,
               int d, Polygon &polygon) {
    if (base.shape != 0 || other.shape == 1) return false;
    const auto ref = orientedPair::axes(base, d), local = orientedPair::axes(other, d);
    const int side = face(ref, normal, d);
    // O cosseno perde a diferença entre faces quase paralelas. Confira o
    // seno para não tomar a face inclinada por referência e anular seu giro.
    const auto tilt = cross(ref[side], normal);
    if (dot(tilt, tilt) > 1e-12) return false;
    if (other.shape == 0) {
        const int k = face(local, normal, d);
        const Vec mid = addScaled(offset, local[k], -std::copysign(other.half[k], dot(local[k], normal)));
        const int i = (k + 1) % d, j = (k + 2) % d;
        for (int corner = 0; corner < (d == 2 ? 2 : 4); ++corner) {
            Vec p = addScaled(mid, local[i], corner == 0 || corner == 3 ? -other.half[i] : other.half[i]);
            if (d == 3) p = addScaled(p, local[j], corner < 2 ? -other.half[j] : other.half[j]);
            polygon.points[polygon.count++] = p;
        }
    } else {
        const int axis = int(other.shape) - 2;
        if (axis >= d || !other.coreHalf(axis)) return false;
        const Vec mid = addScaled(offset, normal, -other.radius());
        for (int sign : {-1, 1})
            polygon.points[polygon.count++] = addScaled(mid, local[axis], sign * other.coreHalf(axis));
    }
    for (int k = 0; k < d; ++k) if (k != side) {
        polygon.trim(ref[k], base.half[k]);
        polygon.trim(addScaled({}, ref[k], -1), base.half[k]);
    }
    return polygon.count > 1;
}

bool solve(Body &a, Body &b, const Vec &n, int d, double advanceA, double advanceB,
           double restitution, double mu, double grip, ContactData *out, float sign) {
    if (interval <= 0 || a.shape == 1 || b.shape == 1 || (a.shape && b.shape)) return false;
    Vec delta{};
    for (int i = 0; i < d; ++i) delta[i] = double(a.p[i]) - b.p[i] + advanceA * a.v[i] - advanceB * b.v[i];
    Polygon polygon{};
    bool reverse = false;
    if (!footprint(b, a, n, delta, d, polygon)) {
        polygon.count = 0;
        if (!footprint(a, b, addScaled({}, n, -1), addScaled({}, delta, -1), d, polygon)) return false;
        reverse = true;
    }
    const Vec axis = reverse ? addScaled({}, n, -1) : n;
    const Vec correction = platformCorrection(a, b, addScaled(read(a.lever), delta, -1), read(b.lever), n, d);
    double low = dot(axis, polygon.points[0]);
    for (int i = 1; i < polygon.count; ++i) low = std::min(low, dot(axis, polygon.points[i]));
    Site sites[12]{};
    int count = 0;
    for (int i = 0; i < polygon.count; ++i) {
        const auto p = polygon.points[i];
        Vec ra = addScaled(read(a.lever), p, 1), rb = addScaled(read(b.lever), p, 1);
        if (reverse) rb = addScaled(rb, delta, 1);
        else ra = addScaled(ra, delta, -1);
        const double gap = std::max(0., dot(axis, p) - low);
        const double v = dot(relativeVelocity(a, b, ra, rb, correction), n);
        // Ao redor de uma aresta, permita o giro que fecha a folga da próxima
        // quina durante este intervalo. Ela não pode atravessar o apoio.
        const double allowed = gap / interval;
        const double bounce = -v >= bounceThreshold && gap < 1e-5 ? -v * restitution : 0;
        const double mass = mobility(a, ra, n, d) + mobility(b, rb, n, d);
        if (mass > 1e-9) sites[count++] = {ra, rb, {}, mass, std::max(0., bounce) - allowed, 0};
    }
    if (count < 2) return false;
    for (int iteration = 0; iteration < 32; ++iteration) {
        double error = 0;
        for (int i = 0; i < count; ++i) {
            auto &s = sites[i];
            auto relative = [&] { return relativeVelocity(a, b, s.a, s.b, correction); };
            auto push = [&](const Vec &p) {
                apply(a, s.a, p, d);
                apply(b, s.b, addScaled({}, p, -1), d);
            };
            const double change = std::max(-s.impulse, (s.target - dot(relative(), n)) / s.mass);
            if (change != 0) {
                s.impulse += change;
                push(addScaled({}, n, change));
                error = std::max(error, std::abs(change) * s.mass);
            }
            if (mu <= 0 && grip <= 0) continue;
            const Vec v = relative();
            Vec t = addScaled(v, n, -dot(v, n));
            if (d == 2) t[2] = 0;
            const double speed = std::sqrt(dot(t, t));
            Vec next = s.friction;
            if (speed > 1e-9) {
                t = addScaled({}, t, 1 / speed);
                const double mass = mobility(a, s.a, t, d) + mobility(b, s.b, t, d);
                if (mass > 1e-9) next = addScaled(next, t, -speed / mass);
            }
            const double length = std::sqrt(dot(next, next));
            if (length > grip * s.impulse && length > mu * s.impulse)
                next = addScaled({}, next, mu * s.impulse / length);
            const auto difference = addScaled(next, s.friction, -1);
            const double size = dot(difference, difference);
            if (size > 0) {
                push(difference);
                s.friction = next;
                error = std::max(error, std::sqrt(size) * s.mass);
            }
        }
        if (error < 1e-7) break;
    }
    if (out) for (int i = 0; i < count; ++i) {
        const auto &s = sites[i];
        out->normalImpulse += float(s.impulse);
        if (d == 2) out->tangentImpulse += float(n[0]*s.friction[1] - n[1]*s.friction[0]);
        for (int k = 0; k < d; ++k)
            out->impulse[k] += float(sign * (n[k] * s.impulse + s.friction[k]));
    }
    return true;
}
} // namespace patch
