// SPDX-License-Identifier: MIT
// Incluído por physics.cpp. Os eixos ficam fixos durante o passo linear.
// Trabalhar no referencial de B permite compartilhar a geometria das consultas.
#pragma once
namespace orientedPair {
using somnium::queries::BoxProbe;
using somnium::queries::Vec;
namespace ob = somnium::queries::oriented;
using ob::addScaled;
using ob::dot;

Vec center(const Body &b, int d) {
    return {b.p[0], b.p[1], d == 3 ? b.p[2] : 0.f};
}
auto axes(const Body &b, int d) {
    const auto &q = b.rotation;
    return b.rotated(d) ? ob::rotation(d == 3 ? q[0] : 0, d == 3 ? q[1] : 0, q[2], q[3]) : ob::basis;
}
float extentX(const Body &b, int d) {
    if (!b.rotated(d)) return b.half[0];
    const auto frame = axes(b, d);
    double extent = b.radius();
    for (int i = 0; i < d; ++i) extent += std::abs(frame[i][0]) * b.coreHalf(i);
    // Arredondar para fora evita perder um toque na varredura contínua.
    const float x = float(extent);
    return x < extent ? std::nextafter(x, std::numeric_limits<float>::infinity()) : x;
}

// Intervalos projetados nas normais das faces e nos produtos vetoriais
// das arestas. A interseção no tempo dá a primeira colisão por translação.
// Com núcleos já sobrepostos, escolhemos a menor translação de saída.
bool boxes(int d, const BoxProbe &a, const Vec &half, const Vec &p, const Vec &v,
           double margin, double limit, double &time, double &depth, Vec &normal) {
    double enter = 0, exit = limit;
    depth = std::numeric_limits<double>::infinity();
    Vec entering{};
    auto axis = [&](const Vec &n) {
        double extent = 0;
        for (int k = 0; k < d; ++k)
            extent += half[k] * std::abs(n[k]) + a.half[k] * std::abs(dot(a.axes[k], n));
        const double pos = dot(p, n), overlap = extent - std::abs(pos);
        if (overlap < depth) {
            depth = overlap;
            normal = addScaled({}, n, std::copysign(1., pos));
        }
        const double tol = ob::eps * std::max(1., extent);
        if (limit == 0) return overlap >= -margin - tol;
        const double speed = dot(v, n);
        if (!speed) return overlap >= -tol;
        const double t0 = (-extent - pos) / speed, t1 = (extent - pos) / speed;
        if (std::min(t0, t1) > enter) {
            enter = std::min(t0, t1);
            entering = addScaled({}, n, -std::copysign(1., speed));
        }
        exit = std::min(exit, std::max(t0, t1));
        return enter <= exit + ob::eps;
    };
    for (int i = 0; i < d; ++i)
        if (!axis(ob::basis[i]) || !axis(a.axes[i])) return false;
    if (d == 3)
        for (const auto &edge : a.axes)
            for (int i = 0; i < 3; ++i) {
                const int j = (i + 1) % 3, k = (i + 2) % 3;
                const double n = std::hypot(edge[j], edge[k]);
                if (n <= ob::eps) continue;
                Vec cross{};
                cross[j] = -edge[k] / n;
                cross[k] = edge[j] / n;
                if (!axis(cross)) return false;
            }
    if (enter > 0) {
        time = std::min(enter, limit);
        normal = entering;
        depth = 0;
    }
    return true;
}

bool test(const Body &first, const Body &second, int d, Hit &hit, double margin,
          const Vec &firstPos, const Vec &secondPos, double limit = 0, double *impact = nullptr) {
    // Para volumes arredondados, A será o segmento (ou ponto) móvel e
    // o núcleo de B pode ser uma caixa, outro segmento ou um ponto.
    const bool flip = first.shape == 0 && second.shape != 0;
    const Body &a = flip ? second : first, &b = flip ? first : second;
    const Vec &pa = flip ? secondPos : firstPos, &pb = flip ? firstPos : secondPos;
    const auto frame = axes(b, d);
    BoxProbe probe{{}, axes(a, d)};
    Vec half{}, speed{};
    for (int i = 0; i < d; ++i) {
        half[i] = b.coreHalf(i);
        probe.half[i] = a.coreHalf(i);
        probe.axes[i] = ob::toLocal(frame, probe.axes[i]);
        if (impact) speed[i] = double(a.v[i]) - b.v[i];
    }
    const Vec p = ob::toLocal(frame, addScaled(pa, pb, -1)), v = ob::toLocal(frame, speed);
    const double radius = double(a.radius()) + b.radius();
    double time = 0, depth = 0;
    Vec normal{}, point{};
    if (a.shape == 0) {
        if (!boxes(d, probe, half, p, v, margin, limit, time, depth, normal)) return false;
        // Recortar as arestas na pose de toque. Voltar metade da correção
        // coloca o ponto entre as superfícies reais em penetração.
        const Vec touch = addScaled(addScaled(p, v, time), normal, depth);
        const double eps = 1e-10 * std::max({1., somnium::queries::length(half), somnium::queries::length(probe.half)});
        point = addScaled(ob::contact(d, probe, {half, ob::basis}, touch, eps), normal, -.5 * depth);
    } else {
        Vec segment{};
        for (int k = 0; k < d; ++k) segment = addScaled(segment, probe.axes[k], 2 * probe.half[k]);
        const Vec start = addScaled(p, segment, -.5);
        if (impact) {
            somnium::queries::Result result{};
            if (!somnium::queries::sweepSegment(d, start, segment, v, half, radius, limit, result, false, true))
                return false;
            time = result.distance;
        }
        auto pair = somnium::queries::segmentTest::nearest(d, addScaled(start, v, time), segment, half);
        const double distance = std::sqrt(pair.squared);
        depth = radius - distance;
        if (!impact && depth < -margin) return false;
        if (distance > 1e-12) {
            normal = addScaled({}, pair.delta, 1 / distance);
        } else {
            // Um núcleo cruza o outro. A distância nula não fornece uma
            // normal, então procuramos o eixo de escape antes de dilatar.
            if (!boxes(d, probe, half, p, {}, 1e-12, 0, time, depth, normal)) return false;
            pair = somnium::queries::segmentTest::nearest(d, addScaled(start, normal, depth), segment, half);
            depth += radius;
        }
        point = addScaled(pair.point, normal, b.radius() - .5 * depth);
    }
    const Vec worldNormal = ob::toWorld(frame, normal), worldPoint = ob::toWorld(frame, point);
    hit.oriented = true;
    hit.depth = float(depth);
    for (int k = 0; k < d; ++k) {
        hit.point[k] = float(pb[k] + time * b.v[k] + worldPoint[k]);
        hit.normal[k] = float(flip ? -worldNormal[k] : worldNormal[k]);
    }
    if (impact) *impact = time;
    return true;
}
} // namespace orientedPair
