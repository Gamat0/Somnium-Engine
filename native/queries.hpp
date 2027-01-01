// SPDX-License-Identifier: MIT
#pragma once
#include <algorithm>
#include <array>
#include <cmath>
#include <limits>
#include <numbers>

// As consultas são síncronas. Cada instância do módulo tem seu próprio estado
// de busca, sem tocar no buffer de física (que só é atualizado no passo).
namespace somnium::queries {
using Vec = std::array<double, 3>;
enum Mode { Area, Ray, Aim, CapsuleArea, Sweep, ContactSweep, CapsuleSweep };
struct BoxProbe {
    Vec half;
    std::array<Vec, 3> axes;
};
struct Result {
    double distance;
    Vec point, normal;
};
static_assert(sizeof(Result) == 7 * sizeof(double));

inline double length(const Vec &v) {
    return std::hypot(std::hypot(v[0], v[1]), v[2]);
}

// Caixa arredondada = caixa de semieixos h dilatada pelo raio r.
// A distância quadrática até a caixa tem uma expressão diferente ao
// atravessar cada plano de face. Em cada trecho, projetamos a trajetória
// sobre os eixos externos e calculamos a primeira raiz nessa região.
// h = 0 em todos os eixos dá o caso esfera/esfera. O teste dos cantos e
// arestas evita os falsos contatos de uma simples expansão retangular.
inline bool rounded(int d, const double p[], const double v[], const double h[], double r, double begin,
             double end, double &time, double *normal) {
    double stops[8]{begin, end};
    int n = 2;
    for (int k = 0; k < d; ++k) {
        if (v[k] == 0 || h[k] == 0) continue;
        for (double edge : {-h[k], h[k]}) {
            const double t = (edge - p[k]) / v[k];
            if (t <= begin || t >= end) continue;
            int j = n++;
            while (stops[j - 1] > t) {
                stops[j] = stops[j - 1];
                --j;
            }
            stops[j] = t;
        }
    }
    for (int i = 1; i < n; ++i) {
        const double lo = stops[i - 1], hi = stops[i], mid = .5 * (lo + hi);
        double speed2 = 0, dot = 0, x[3]{}, w[3]{};
        for (int k = 0; k < d; ++k) {
            const double q = p[k] + mid * v[k];
            if (h[k] && std::abs(q) <= h[k]) continue;
            x[k] = p[k] - std::copysign(h[k], q);
            w[k] = v[k];
            speed2 += w[k] * w[k];
            dot += x[k] * w[k];
        }
        if (speed2 == 0) continue;
        const double center = -dot / speed2;
        double chord2 = r * r;
        for (int k = 0; k < d; ++k) {
            const double delta = x[k] + center * w[k];
            chord2 -= delta * delta;
        }
        if (chord2 < -1e-12 * r * r) continue;
        const double entry = center - std::sqrt(std::max(0., chord2) / speed2);
        if (entry < lo - 1e-12 || entry > hi + 1e-12) continue;
        time = std::clamp(entry, lo, hi);
        if (normal)
            for (int k = 0; k < d; ++k)
                normal[k] = (x[k] + time * w[k]) / r;
        return true;
    }
    return false;
}

struct Query {
    int dimensions, mode;
    Vec origin, direction;
    Result best;
    bool found;
    double probeRadius;
    Vec segment{};
    bool orientedBox = false;
    BoxProbe boxProbe{};
    bool initial = false;
    bool contactMargin = false;
    bool skipInitial = false;
    bool skipInterior = false;
    bool noSurfacePoint = false;

    bool hit(double distance, const Vec &normal) {
        // No empate, o Raycast de scripts escolhe o primeiro e a mira mantém
        // o último objeto, como nas cenas anteriores à versão em C++.
        if (!std::isfinite(distance) || distance > best.distance || (skipInitial && distance <= 0) ||
            (found && mode != Aim && distance == best.distance))
            return false;
        found = true;
        noSurfacePoint = false;
        best.distance = distance;
        best.normal = normal;
        for (int i = 0; i < 3; ++i)
            best.point[i] = origin[i] + direction[i] * distance - normal[i] * probeRadius;
        return true;
    }

    bool inside(bool omitPoint = false) {
        if (skipInterior || !hit(0, {-direction[0], -direction[1], -direction[2]})) return false;
        if (omitPoint) {
            best.point = {};
            noSurfacePoint = true;
        }
        return true;
    }

    // CircleCast nos scripts convertidos. Avanço conservativo no plano XY
    // até a distância de contato, com as margens medidas por ApiSurvey.cs.
    // half descreve o núcleo da forma (retângulo, ponto ou segmento).
    bool contact2D(const Vec &local, const Vec &half, double combined) {
        constexpr double slop = .005;
        const double target = std::max(slop, combined - 3 * slop);
        double t = 0;
        for (int step = 0; step < 20 && t <= best.distance; ++step) {
            Vec n{};
            for (int k = 0; k < 2; ++k) {
                const double p = local[k] + t * direction[k];
                n[k] = p - std::clamp(p, -half[k], half[k]);
            }
            double d = length(n);
            if (d > 0) {
                n[0] /= d;
                n[1] /= d;
            } else if (half[0] && half[1]) {
                // O centro já está na caixa. A superfície de saída mais
                // próxima define o sinal da distância mesmo em repouso.
                const double x = half[0] - std::abs(local[0]);
                const double y = half[1] - std::abs(local[1]);
                const int axis = x <= y ? 0 : 1;
                n[axis] = local[axis] < 0 ? -1. : 1.;
                d = -std::min(x, y);
            } else {
                // Centros coincidentes: a normal é indeterminada.
                n = {-1, 0, 0};
            }
            if (d <= target + slop * .25) {
                if (!hit(t, n)) return false;
                // O ponto informado fica a meio caminho entre as superfícies.
                for (int k = 0; k < 2; ++k)
                    best.point[k] += .5 * n[k] * (combined - d);
                return true;
            }
            const double closing = -(n[0] * direction[0] + n[1] * direction[1]);
            if (!(closing > 0)) return false;
            t += (d - target) / closing;
        }
        return false;
    }

    // Em uma sobreposição de cápsula, a trajetória liga os centros das
    // pontas, com t em [0, 1]. Na varredura, t é a distância do centro.
    // Aumentamos apenas o raio, conservando as faces, arestas e pontas.
    bool volume(const Vec &local, Vec half, int shape) {
        const bool overlap = mode == CapsuleArea;
        double radius = overlap ? best.distance : probeRadius;
        if (shape == 1) {
            radius += *std::min_element(half.begin(), half.begin() + dimensions);
            half = {};
        } else if (shape >= 2 && shape <= 4) {
            const int axis = shape - 2 < dimensions ? shape - 2 : 1;
            const double r = capsuleRadius(half, axis);
            const double extent = std::max(0., half[axis] - r);
            half = {};
            half[axis] = extent;
            radius += r;
        }
        if (mode == ContactSweep) return contact2D(local, half, radius + (shape == 0 ? .01 : 0.));
        Vec normal{};
        for (int k = 0; k < dimensions; ++k)
            normal[k] = local[k] - std::clamp(local[k], -half[k], half[k]);
        const double distance = length(normal);
        if (overlap && distance <= radius) return true;
        if (!overlap && distance <= radius) {
            // Uma sonda já penetrando um alvo não bloqueia a busca por
            // outros objetos. Uma superfície tangente é um contato em t=0.
            if (distance < radius) return false;
            for (double &v : normal) v /= distance;
            return hit(0, normal);
        }
        double begin = 0, end = overlap ? 1. : best.distance;
        for (int i = 0; i < dimensions; ++i) {
            const double w = half[i] + radius;
            if (direction[i] == 0) {
                if (std::abs(local[i]) > w) return false;
                continue;
            }
            const double a = (-w - local[i]) / direction[i], b = (w - local[i]) / direction[i];
            begin = std::max(begin, std::min(a, b));
            end = std::min(end, std::max(a, b));
            if (end < begin) return false;
        }
        // Um segmento sem espessura contra uma caixa já foi testado acima.
        if (radius == 0) return true;
        double t;
        if (!rounded(dimensions, local.data(), direction.data(), half.data(), radius, begin, end, t,
                     overlap ? nullptr : normal.data()))
            return false;
        return overlap || hit(t, normal);
    }

    bool box(const Vec &local, const Vec &half) {
        if (mode == Area) {
            Vec gap{};
            for (int i = 0; i < dimensions; ++i)
                gap[i] = std::max(0., std::abs(local[i]) - half[i]);
            return length(gap) <= best.distance;
        }
        // Interseção dos intervalos de cada eixo. A face de entrada fornece
        // a normal sem depender dos arredondamentos do ponto de interseção.
        double nearT = -std::numeric_limits<double>::infinity(), farT = best.distance;
        int face = 0, boundary = -1;
        for (int i = 0; i < dimensions; ++i) {
            const double p = local[i], h = half[i], d = direction[i];
            if (std::abs(p) == h && boundary < 0)
                boundary = i;
            if (d == 0 || (mode == Aim && std::abs(d) < 1e-9)) {
                if (std::abs(p) > h)
                    return false;
                continue;
            }
            const double a = (-h - p) / d, b = (h - p) / d;
            if (std::min(a, b) > nearT) {
                nearT = std::min(a, b);
                face = i;
            }
            farT = std::min(farT, std::max(a, b));
            if (nearT > farT)
                return false;
        }
        if (farT < 0)
            return false;
        if (nearT < 0 && boundary < 0)
            return inside();
        Vec normal{};
        if (nearT < 0)
            normal[boundary] = std::copysign(1., local[boundary]);
        else
            normal[face] = -std::copysign(1., direction[face]);
        return hit(std::max(0., nearT), normal);
    }

    double capsuleRadius(const Vec &half, int axis) const {
        return dimensions == 2 ? half[1 - axis]
            : std::min(half[(axis + 1) % 3], half[(axis + 2) % 3]);
    }
    bool capsule(const Vec &local, const Vec &half, int axis) {
        const double radius = capsuleRadius(half, axis);
        const double extent = half[axis] - radius;
        if (extent <= 0) return sphere(local, radius);
        Vec gap = local;
        gap[axis] -= std::clamp(local[axis], -extent, extent);
        const double dist = length(gap);
        if (mode == Area) return dist <= best.distance + radius;
        if (dist < radius) return inside();
        if (dist == radius) {
            for (double &v : gap) v /= radius;
            return hit(0, gap);
        }
        // União do cilindro finito com as duas esferas das pontas. Partindo
        // de fora, o menor instante da união fica na superfície exterior.
        Vec tip = local;
        tip[axis] -= extent;
        bool accepted = sphere(tip, radius);
        tip[axis] = local[axis] + extent;
        accepted |= sphere(tip, radius);
        Vec delta = local, unit = direction;
        delta[axis] = unit[axis] = 0;
        const double speed = length(unit);
        if (speed == 0) return accepted;
        double projection = 0;
        for (int k = 0; k < dimensions; ++k) {
            unit[k] /= speed;
            projection -= delta[k] * unit[k];
        }
        for (int k = 0; k < dimensions; ++k) delta[k] += projection * unit[k];
        const double perpendicular = length(delta);
        if (perpendicular > radius) return accepted;
        const double chord = std::sqrt((radius - perpendicular) * (radius + perpendicular));
        const double t = (projection - chord) / speed;
        if (t < 0 || std::abs(local[axis] + t * direction[axis]) > extent) return accepted;
        for (int k = 0; k < dimensions; ++k) delta[k] = (delta[k] - chord * unit[k]) / radius;
        return hit(t, delta) || accepted;
    }

    bool sphere(const Vec &local, double radius) {
        const double distance = length(local);
        if (mode == Area)
            return distance <= radius + best.distance;
        if (distance < radius)
            return inside();
        if (distance == radius)
            return hit(0, {local[0] / radius, local[1] / radius, local[2] / radius});
        // Projeção na reta, evitando a diferença entre quadrados enormes
        // para esferas pequenas muito longe da origem.
        double projection = 0;
        for (int i = 0; i < dimensions; ++i)
            projection -= local[i] * direction[i];
        if (projection < 0)
            return false;
        Vec delta{};
        for (int i = 0; i < dimensions; ++i)
            delta[i] = local[i] + direction[i] * projection;
        const double perpendicular = length(delta);
        if (perpendicular > radius)
            return false;
        const double chord = std::sqrt((radius - perpendicular) * (radius + perpendicular));
        for (int i = 0; i < dimensions; ++i)
            delta[i] -= direction[i] * chord;
        const double size = length(delta);
        for (int i = 0; i < dimensions; ++i)
            delta[i] /= size;
        return hit(std::max(0., projection - chord), delta);
    }
};
inline Query current{};
} // namespace somnium::queries

#include "capsule-queries.hpp"
#include "box-queries.hpp"

namespace somnium::queries {
// A rotação do alvo vale para um único query_test. A sonda e o acerto
// mais próximo continuam em coordenadas mundiais entre candidatos.
inline oriented::Axes targetAxes{};
inline bool rotateTarget = false;

inline bool testShape(Query &q, const Vec &local, const Vec &half, int shape) {
    if (q.orientedBox) return boxQuery(q, local, half, shape);
    if (q.mode == CapsuleSweep) return capsuleQuery(q, local, half, shape);
    if (q.mode == CapsuleArea || q.mode == Sweep || q.mode == ContactSweep)
        return q.volume(local, half, shape);
    if (shape >= 2 && shape <= 4) {
        const int axis = shape - 2;
        return q.capsule(local, half, axis < q.dimensions ? axis : 1);
    }
    if (shape == 1)
        return q.sphere(local, *std::min_element(half.begin(), half.begin() + q.dimensions));
    return q.box(local, half);
}
} // namespace somnium::queries

extern "C" {
void *query_buffer() {
    return &somnium::queries::current.best;
}

int query_begin(int dimensions, int mode, double limit, double x, double y, double z, double dx, double dy,
                double dz) {
    using namespace somnium::queries;
    current = {};
    rotateTarget = false;
    // Raios 3D convertidos descartam o interior estrito, preservando a superfície.
    const bool skipInterior = dimensions == 3 && mode == (Ray | 0x200);
    if (skipInterior) mode = Ray;
    // Physics2D.queriesStartInColliders. Descartar a origem antes de
    // atualizar o melhor acerto permite encontrar o alvo seguinte.
    const bool skipInitial = dimensions == 2 && (mode & 0x100);
    if (skipInitial) {
        mode &= ~0x100;
        if (mode != Ray && mode != Sweep && mode != ContactSweep && mode != CapsuleSweep) return 0;
    }
    const bool overlap = mode == Area || mode == CapsuleArea;
    if ((dimensions != 2 && dimensions != 3) || mode < Area || mode > CapsuleSweep ||
        (mode == ContactSweep && dimensions != 2) || !(limit >= 0) ||
        (overlap && !std::isfinite(limit)) || !std::isfinite(x) || !std::isfinite(y) || !std::isfinite(z))
        return 0;
    Vec direction{dx, dy, dimensions == 3 ? dz : 0};
    double radius = 0;
    if (!overlap) {
        const double magnitude = length(direction);
        if (!std::isfinite(magnitude) || magnitude <= (mode == Aim ? 1e-9 : 0.))
            return 0;
        // A ponte envia o vetor do centro à frente da sonda. Seu módulo
        // é o raio, e o limite continua em unidades de distância do centro.
        if (mode == Sweep || mode == ContactSweep) radius = magnitude;
        for (double &v : direction)
            v /= magnitude;
    } else if (mode == CapsuleArea && !std::isfinite(length(direction)))
        return 0;
    current = {dimensions, mode, {x, y, z}, direction, {limit, {}, {}}, false, radius};
    current.skipInitial = skipInitial;
    current.skipInterior = skipInterior;
    return 1;
}

int query_capsule(double dx, double dy, double dz, double radius, int initial) {
    using namespace somnium::queries;
    const Vec segment{dx, dy, current.dimensions == 2 ? 0. : dz};
    if (!current.dimensions || current.mode != CapsuleSweep || !(radius > 0) ||
        !std::isfinite(radius) || !std::isfinite(length(segment)) ||
        initial < 0 || initial > 2 || (initial == 2 && current.dimensions != 2))
        return 0;
    current.segment = segment;
    current.probeRadius = radius;
    current.initial = initial != 0;
    current.contactMargin = initial == 2;
    return 1;
}

int query_rotation(double x, double y, double z, double w) {
    using namespace somnium::queries;
    rotateTarget = false;
    if (!current.dimensions || (current.dimensions == 2 && (x != 0 || y != 0)) ||
        !std::isfinite(x * x + y * y + z * z + w * w))
        return 0;
    targetAxes = oriented::rotation(x, y, z, w);
    rotateTarget = targetAxes != oriented::basis;
    return 1;
}

// Os valores chegam em double da cena ativa, inclusive se o script moveu
// o objeto durante o próprio passo. Z não participa das consultas em XY.
int query_test(int shape, double x, double y, double z, double ox, double oy, double oz, double sx,
               double sy, double sz, double w, double h, double d) {
    using namespace somnium::queries;
    if (!current.dimensions)
        return 0;
    const bool rotated = rotateTarget;
    rotateTarget = false;
    const Vec position{x, y, z}, scale{sx, sy, sz}, size{w, h, d};
    Vec offset{ox, oy, oz};
    if (rotated) offset = oriented::toWorld(targetAxes, offset);
    Vec local{}, half{};
    for (int i = 0; i < current.dimensions; ++i) {
        local[i] = current.origin[i] - (position[i] + offset[i]);
        half[i] = std::max(.001, std::abs(scale[i] * size[i]) * .5);
    }
    if (!rotated || shape == 1) return testShape(current, local, half, shape);
    Query probe = current;
    probe.origin = oriented::toLocal(targetAxes, local);
    probe.direction = oriented::toLocal(targetAxes, current.direction);
    if (probe.mode == CapsuleSweep)
        probe.segment = oriented::toLocal(targetAxes, current.segment);
    if (probe.orientedBox)
        for (Vec &axis : probe.boxProbe.axes)
            axis = oriented::cleanAxis(oriented::toLocal(targetAxes, axis));
    if (!testShape(probe, probe.origin, half, shape)) return 0;
    if (probe.mode == Area || probe.mode == CapsuleArea) return 1;
    current.found = true;
    current.best = probe.best;
    current.best.normal = oriented::toWorld(targetAxes, probe.best.normal);
    // Alguns casts devolvem o ponto nulo na penetração inicial. Ele é um
    // marcador, e transladá-lo até o centro do alvo produziria um falso ponto.
    if (!probe.noSurfacePoint) {
        current.best.point = oriented::toWorld(targetAxes, probe.best.point);
        for (int i = 0; i < current.dimensions; ++i)
            current.best.point[i] += position[i] + offset[i];
        if (current.dimensions == 2) current.best.point[2] = current.origin[2];
    }
    return 1;
}

// YXZ em graus. A câmera olha para -Z com rotação zero.
double *query_forward(double pitch, double yaw) {
    static double direction[3];
    pitch *= std::numbers::pi / 180;
    yaw *= std::numbers::pi / 180;
    direction[0] = -std::sin(yaw) * std::cos(pitch);
    direction[1] = std::sin(pitch);
    direction[2] = -std::cos(yaw) * std::cos(pitch);
    return direction;
}
}
