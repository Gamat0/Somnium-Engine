// SPDX-License-Identifier: MIT
#pragma once

// Incluído por queries.hpp depois de Query e sweepSegment. A orientação da
// sonda é expressa nos eixos locais do alvo antes de testar as geometrias.
namespace somnium::queries {
namespace oriented {
constexpr std::array<Vec, 3> basis{Vec{1, 0, 0}, Vec{0, 1, 0}, Vec{0, 0, 1}};
constexpr double eps = 64 * std::numeric_limits<double>::epsilon();

inline double dot(const Vec &a, const Vec &b) {
    return a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
}

inline Vec addScaled(Vec a, const Vec &b, double s) {
    for (int i = 0; i < 3; ++i)
        a[i] += s * b[i];
    return a;
}

using Axes = std::array<Vec, 3>;

// Evita inclinações residuais em quartos de volta e ao compor a mesma
// orientação com a sua inversa. Preserva o meio de contatos paralelos.
inline Vec cleanAxis(Vec axis) {
    for (auto &v : axis) {
        if (std::abs(v) < eps) v = 0;
        else if (std::abs(std::abs(v) - 1.) < eps) v = std::copysign(1., v);
    }
    return axis;
}

inline Axes rotation(double x, double y, double z, double w) {
    // default(Quaternion) produz identidade, como em Quaternion.normalized.
    const double n = x * x + y * y + z * z + w * w;
    if (!n || !std::isfinite(n)) return basis;
    const double s = 2 / n;
    Axes axes{
        Vec{1 - s * (y * y + z * z), s * (x * y + z * w), s * (x * z - y * w)},
        Vec{s * (x * y - z * w), 1 - s * (x * x + z * z), s * (y * z + x * w)},
        Vec{s * (x * z + y * w), s * (y * z - x * w), 1 - s * (x * x + y * y)}};
    for (auto &axis : axes) axis = cleanAxis(axis);
    return axes;
}

inline Vec toLocal(const Axes &axes, const Vec &v) {
    return {dot(axes[0], v), dot(axes[1], v), dot(axes[2], v)};
}

inline Vec toWorld(const Axes &axes, const Vec &v) {
    Vec result{};
    for (int i = 0; i < 3; ++i) result = addScaled(result, axes[i], v[i]);
    return result;
}

inline bool inside(Query &q) {
    return q.initial && q.inside(true);
}

// No instante do impacto a interseção é um ponto, um segmento ou uma
// região plana convexa. Recortamos as arestas de cada caixa contra as faces
// da outra e retornamos a média dos trechos que pertencem a ambas. Assim
// até o caso aresta/aresta fornece um ponto real de contato na superfície.
inline Vec contact(int d, const BoxProbe &a, const BoxProbe &b, const Vec &offset, double tolerance) {
    Vec sum{};
    int count = 0;
    auto clip = [&](const BoxProbe &edges, const Vec &center, const BoxProbe &other, const Vec &origin) {
        for (int i = 0; i < d; ++i) {
            const Vec &axis = edges.axes[i];
            for (int mask = 0; mask < (1 << (d - 1)); ++mask) {
                Vec mid = center;
                for (int j = 1; j < d; ++j) {
                    const int k = (i + j) % d;
                    mid = addScaled(mid, edges.axes[k], (mask & (1 << (j - 1))) ? edges.half[k] : -edges.half[k]);
                }
                const Vec delta = addScaled(mid, origin, -1);
                double lo = -edges.half[i], hi = edges.half[i];
                for (int j = 0; j < d; ++j) {
                    const double p = dot(delta, other.axes[j]), v = dot(axis, other.axes[j]);
                    // A folga está em unidades de espaço. Aplicá-la somente
                    // após a divisão por v amplifica o erro em arestas
                    // quase paralelas e pode descartar todos os contatos.
                    const double h = other.half[j] + tolerance;
                    if (std::abs(v) <= eps) {
                        if (std::abs(p) > h) {
                            lo = 1;
                            hi = -1;
                            break;
                        }
                        continue;
                    }
                    const double u = (-h - p) / v, w = (h - p) / v;
                    lo = std::max(lo, std::min(u, w));
                    hi = std::min(hi, std::max(u, w));
                }
                if (lo <= hi + tolerance) {
                    sum = addScaled(sum, addScaled(mid, axis, .5 * (lo + hi)), 1);
                    ++count;
                }
            }
        }
    };
    clip(a, offset, b, {});
    clip(b, {}, a, offset);
    for (int i = 0; i < d; ++i)
        sum[i] = std::clamp(count ? sum[i] / count : offset[i], -b.half[i], b.half[i]);
    return sum;
}

// Teorema dos eixos separadores com intervalos de tempo. As normais das
// faces bastam em 2D. Em 3D, cada par de arestas também pode separar as caixas.
inline bool boxes(Query &q, const Vec &local, const Vec &half) {
    const auto &probe = q.boxProbe;
    const int d = q.dimensions;
    const bool overlap = q.mode == Area;
    // A margem das consultas 3D convertidas vale para caixa contra caixa.
    // O ponto de superfície continua na face real, enquanto o deslocamento
    // informado termina na margem. Em ângulo, usamos a velocidade projetada.
    const double margin = q.contactMargin && d == 3 ?
        .005 * std::min({half[0], half[1], half[2], probe.half[0], probe.half[1], probe.half[2]}) : 0.;
    double enter = 0, reported = 0;
    double exit = margin ? std::numeric_limits<double>::infinity() : q.best.distance;
    Vec normal{}, tangent{};
    bool separated = false, boundary = false;
    auto test = [&](const Vec &axis) {
        double r = 0;
        for (int i = 0; i < d; ++i)
            r += half[i] * std::abs(axis[i]) + probe.half[i] * std::abs(dot(axis, probe.axes[i]));
        const double p = dot(local, axis), gap = std::abs(p) - r;
        const double tol = eps * std::max(1., r);
        if (overlap)
            return gap <= tol;
        if (gap > tol)
            separated = true;
        else if (gap >= -tol && !boundary) {
            tangent = addScaled({}, axis, std::copysign(1., p));
            boundary = true;
        }
        const double speed = dot(q.direction, axis);
        if (speed == 0)
            return gap <= tol;
        const double t0 = (-r - p) / speed, t1 = (r - p) / speed;
        if (margin) reported = std::max(reported, std::min(t0, t1) - margin / std::abs(speed));
        if (std::min(t0, t1) > enter) {
            enter = std::min(t0, t1);
            normal = addScaled({}, axis, -std::copysign(1., speed));
        }
        exit = std::min(exit, std::max(t0, t1));
        return enter <= exit + eps * std::max(1., enter);
    };
    for (int i = 0; i < d; ++i)
        if (!test(basis[i]) || !test(probe.axes[i]))
            return false;
    if (d == 3)
        for (const auto &edge : probe.axes)
            for (int i = 0; i < 3; ++i) {
                const int j = (i + 1) % 3, k = (i + 2) % 3;
                const double n = std::hypot(edge[j], edge[k]);
                if (n <= eps)
                    continue;
                Vec axis{};
                axis[j] = -edge[k] / n;
                axis[k] = edge[j] / n;
                if (!test(axis))
                    return false;
            }
    if (overlap)
        return true;
    if (!separated) {
        if (!boundary)
            return inside(q);
        enter = 0;
        normal = tangent;
    }
    if (!margin) enter = std::min(enter, q.best.distance);
    if (!q.hit(margin ? reported : enter, normal))
        return false;
    const Vec center = addScaled(local, q.direction, enter);
    const double tolerance = eps * std::max({1., enter, length(half), length(probe.half)});
    const Vec point = contact(d, probe, {half, basis}, center, tolerance);
    for (int i = 0; i < d; ++i)
        q.best.point[i] = q.origin[i] - local[i] + point[i];
    return true;
}

// O BoxCast 2D de scripts Unity inclui a pele dos retângulos. Representamos
// o núcleo do alvo por uma caixa, um segmento ou um ponto e calculamos a
// separação assinada antes de aplicar os raios das duas superfícies.
inline double separation2D(const BoxProbe &probe, const Vec &center, const Vec &half, Vec &normal) {
    double gap = -std::numeric_limits<double>::infinity();
    for (const auto &axis : {basis[0], basis[1], probe.axes[0], probe.axes[1]}) {
        const double p = dot(center, axis);
        double delta = std::abs(p);
        for (int i = 0; i < 2; ++i)
            delta -= half[i] * std::abs(axis[i]) + probe.half[i] * std::abs(dot(axis, probe.axes[i]));
        if (delta > gap) {
            gap = delta;
            normal = addScaled({}, axis, p > 0 ? 1. : -1.);
        }
    }
    if (gap <= 0)
        return gap;

    // Fora dos volumes o mínimo também pode ocorrer entre dois vértices.
    segmentTest::Closest pair;
    for (int i = 0; i < 2; ++i) {
        const Vec segment = addScaled({}, probe.axes[i], 2 * probe.half[i]);
        for (double sign : {-1., 1.}) {
            const Vec mid = addScaled(center, probe.axes[1 - i], sign * probe.half[1 - i]);
            const auto p = segmentTest::nearest(2, addScaled(mid, segment, -.5), segment, half);
            if (p.squared < pair.squared)
                pair = p;
        }
    }
    const double distance = std::sqrt(pair.squared);
    if (distance > 0)
        normal = addScaled({}, pair.delta, 1 / distance);
    return distance;
}

inline bool contact2D(Query &q, const Vec &local, Vec half, int shape) {
    constexpr double skin = .01, slop = .005;
    double radius = skin;
    if (shape == 1) {
        radius = std::min(half[0], half[1]);
        half = {};
    } else if (shape >= 2) {
        const int axis = shape == 2 ? 0 : 1;
        radius = half[1 - axis];
        half[axis] = std::max(0., half[axis] - radius);
        half[1 - axis] = 0;
    }
    const double target = std::max(slop, radius + skin - 3 * slop);
    double t = 0;
    for (int i = 0; i < 20 && t <= q.best.distance; ++i) {
        const Vec center = addScaled(local, q.direction, t);
        Vec normal{};
        const double gap = separation2D(q.boxProbe, center, half, normal);
        if (gap <= target + .25 * slop) {
            if (!q.hit(t, normal))
                return false;
            const double tol = eps * std::max({1., t, length(half), length(q.boxProbe.half)});
            const Vec point = contact(2, q.boxProbe, {half, basis}, addScaled(center, normal, -gap), tol);
            for (int j = 0; j < 2; ++j)
                q.best.point[j] = q.origin[j] - local[j] + point[j] + .5 * (gap + radius - skin) * normal[j];
            return true;
        }
        const double closing = -dot(normal, q.direction);
        if (!(closing > 0))
            return false;
        t += (gap - target) / closing;
    }
    return false;
}
} // namespace oriented

inline bool boxQuery(Query &q, const Vec &local, const Vec &half, int shape) {
    if (q.contactMargin && q.dimensions == 2)
        return oriented::contact2D(q, local, half, shape);
    if (shape == 0)
        return oriented::boxes(q, local, half);

    // No referencial da sonda, a caixa fica parada e a cápsula (ou esfera)
    // percorre o caminho inverso. O mesmo cálculo cobre pontas e corpo.
    const int d = q.dimensions;
    const auto &probe = q.boxProbe;
    const bool overlap = q.mode == Area;
    const int axis = shape >= 2 && shape < 2 + d ? shape - 2 : 1;
    const double radius = shape == 1 ? *std::min_element(half.begin(), half.begin() + d)
                                     : q.capsuleRadius(half, axis);
    const double extent = shape == 1 ? 0 : std::max(0., half[axis] - radius);
    Vec start{}, segment{}, velocity{};
    for (int i = 0; i < d; ++i) {
        segment[i] = 2 * extent * probe.axes[i][axis];
        start[i] = -oriented::dot(probe.axes[i], local) - .5 * segment[i];
        velocity[i] = -oriented::dot(probe.axes[i], q.direction);
    }
    Result result{};
    if (!sweepSegment(d, start, segment, velocity, probe.half, radius, q.best.distance, result, overlap,
                      q.initial))
        return false;
    if (overlap)
        return true;
    if (result.distance == 0 && result.normal == Vec{})
        return oriented::inside(q);
    Vec normal{};
    for (int i = 0; i < d; ++i)
        normal = oriented::addScaled(normal, probe.axes[i], -result.normal[i]);
    if (!q.hit(result.distance, normal))
        return false;
    for (int i = 0; i < d; ++i)
        q.best.point = oriented::addScaled(q.best.point, probe.axes[i], result.point[i]);
    return true;
}
} // namespace somnium::queries

extern "C" int query_box(double hx, double hy, double hz, double x, double y, double z, double w,
                         int initial) {
    using namespace somnium::queries;
    auto &q = current;
    if (!q.dimensions || (q.mode != Area && q.mode != Ray) || (q.dimensions == 2 && (x != 0 || y != 0)) ||
        initial < 0 || initial > 4 || (initial >= 2 && q.mode != Ray) ||
        (initial == 2 && q.dimensions != 2) || (initial >= 3 && q.dimensions != 3))
        return 0;
    const Vec half{hx, hy, q.dimensions == 2 ? 0. : hz};
    for (double size : half)
        if (size < 0 || !std::isfinite(size))
            return 0;
    const double n = x * x + y * y + z * z + w * w;
    if (!std::isfinite(n))
        return 0;
    q.boxProbe.half = half;
    q.boxProbe.axes = oriented::rotation(x, y, z, w);
    q.initial = initial == 1 || initial == 2 || initial == 4;
    q.contactMargin = initial >= 2;
    q.orientedBox = true;
    return 1;
}
