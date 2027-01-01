// SPDX-License-Identifier: MIT
#pragma once

// Incluído por physics.cpp. Resolva o pivô, a inclinação e o giro no mesmo
// sistema para o motor sentir a inércia em torno do apoio, inclusive fora do CM.
namespace hinge {
using impact::addScaled;
using impact::cross;
using impact::dot;
using impact::read;
using impact::Vec;
using somnium::angular::Quaternion;
namespace ob = somnium::queries::oriented;
constexpr double pi = std::numbers::pi;

inline Vec unit(Vec v, Vec fallback) {
    const double length = std::sqrt(dot(v, v));
    return length > 1e-12 ? addScaled({}, v, 1 / length) : fallback;
}

inline Quaternion rotation(const float *r) {
    const double n = double(r[0]) * r[0] + double(r[1]) * r[1] + double(r[2]) * r[2] + double(r[3]) * r[3];
    if (!(n > 0))
        return {0, 0, 0, 1};
    const double s = 1 / std::sqrt(n);
    return {s * r[0], s * r[1], s * r[2], s * r[3]};
}

inline Quaternion pose(const Body &b, int d) {
    if (!b.inverseMass)
        return rotation(b.rotation);
    if (d == 3)
        return somnium::angular::fromEuler(b.spin.rotation);
    const double z = b.spin.rotation[2] * somnium::angular::radians * .5;
    return {0, 0, std::sin(z), std::cos(z)};
}

inline Vec rotate(const Quaternion &q, Vec v) {
    return ob::toWorld(ob::rotation(q.x, q.y, q.z, q.w), v);
}

// O passo linear usa a tangente no início do arco. Na correção das posições,
// o braço já girou. A diferença das tangentes não é um novo impacto.
inline Vec tangentChange(Vec arm, Vec speed, double h) {
    const double length = std::sqrt(dot(speed, speed));
    if (!length || !dot(arm, arm))
        return {};
    const double half = length * h * .5, s = std::sin(half) / length;
    const Quaternion turn{speed[0] * s, speed[1] * s, speed[2] * s, std::cos(half)};
    return cross(speed, addScaled(rotate(turn, arm), arm, -1));
}

// Um impulso linear comum e os dois momentos correspondentes. O sinal da
// reação de B é aplicado na saída e na leitura da velocidade relativa.
struct Impulse {
    Vec linear{}, a{}, b{};
    void add(const Impulse &other, double scale) {
        linear = addScaled(linear, other.linear, scale);
        a = addScaled(a, other.a, scale);
        b = addScaled(b, other.b, scale);
    }
    double product(const Impulse &other) const {
        return dot(linear, other.linear) + dot(a, other.a) + dot(b, other.b);
    }
};

struct Row {
    Impulse impulse{}, response{};
    double error{}, mobility{};

    void init(const Body &a, const Body &b, int d, Impulse j, double correction) {
        impulse = j;
        error = correction;
        for (int k = 0; k < d; k++)
            response.linear[k] = (a.mobility(k) + b.mobility(k)) * j.linear[k];
        if (a.spin.limit > 0)
            response.a = impact::inverse(a, j.a, d);
        if (b.spin.limit > 0)
            response.b = impact::inverse(b, j.b, d);
        mobility = impulse.product(response);
    }

    // Ortogonalização na métrica de massa inversa: depois de retirar uma
    // linha, atuar nesta direção não desfaz as restrições anteriores.
    void project(const Row &prior) {
        const double scale = -impulse.product(prior.response) / prior.mobility;
        impulse.add(prior.impulse, scale);
        response.add(prior.response, scale);
        error += prior.error * scale;
        mobility = impulse.product(response);
    }
};

inline Vec delta(const Body &body, const Vec &torque, int dimensions) {
    return body.spin.limit > 0 ? impact::inverse(body, torque, dimensions) : Vec{};
}

// Restrinja o impulso do motor antes de mover também o braço. Saturar apenas
// a velocidade angular deixaria o pivô correr na direção tangente.
inline double bounded(const Body &b, Vec speed, Vec response, double impulse) {
    if (!b.inverseMass || !impulse)
        return impulse;
    const double square = dot(response, response);
    if (!(square > 0))
        return impulse;
    const double along = dot(speed, response);
    const double room = std::max(0., b.spin.limit * b.spin.limit - dot(speed, speed));
    const double extent = std::sqrt(along * along + square * room);
    return std::clamp(impulse, (-along - extent) / square, (-along + extent) / square);
}

inline void apply(Body &body, int d, const Quaternion &q, const Vec &force, Vec speed, const Vec &position,
                  Vec turn, double sign, double scale) {
    if (!body.inverseMass)
        return;
    const double angular = std::sqrt(dot(speed, speed));
    const double limit = angular > body.spin.limit ? body.spin.limit / angular : 1.;
    for (int k = 0; k < d; ++k) {
        body.v[k] = float(body.v[k] + sign * body.mobility(k) * force[k]);
        body.p[k] = float(body.p[k] + sign * body.mobility(k) * position[k] * scale);
    }
    for (int k = 0; k < 3; ++k)
        body.spin.velocity[k] = speed[k] * limit;
    const double length = std::sqrt(dot(turn, turn));
    if (length < 1e-13)
        return;
    // Projete a orientação sem gerar velocidade. O volume acompanha o CM ao
    // girar, mesmo quando o eixo de translação correspondente está travado.
    const double angle = .5 * length * sign * scale;
    const double s = std::sin(angle) / length;
    const Quaternion change{turn[0] * s, turn[1] * s, turn[2] * s, std::cos(angle)};
    const Quaternion updated = change * q;
    if (d == 2)
        body.spin.rotation[2] += turn[2] * sign * scale / somnium::angular::radians;
    else
        somnium::angular::toEuler(updated, body.spin.rotation);
    const Vec arm = rotate(change, read(body.lever));
    for (int k = 0; k < d; ++k) {
        body.p[k] = float(body.p[k] + (arm[k] - body.lever[k]));
        body.lever[k] = arm[k];
    }
    body.rotation[0] = float(updated.x);
    body.rotation[1] = float(updated.y);
    body.rotation[2] = float(updated.z);
    body.rotation[3] = float(updated.w);
}

inline void solve(Body &a, Body &b, int d, float h, bool drive) {
    if (!(h > 0) || !a.inverseMass || &a == &b)
        return;
    float *j = a.hinge;
    const Quaternion qa = pose(a, d), qb = pose(b, d);
    const Quaternion rest = qb * rotation(j + 9);
    // Em 2D o ângulo da junta mede alvo menos dono, como no ensaio HingeTwo17.
    const Vec local = d == 2 ? Vec{0, 0, -1} : unit(read(j + 6), ob::basis[2]);
    const Vec axis = d == 2 ? local : rotate(rest, local);
    Vec pa = rotate(qa, read(j)), pb = rotate(qb, read(j + 3));
    if (d == 2)
        pa[2] = pb[2] = 0;
    const Vec ra = addScaled(pa, read(a.lever), 1), rb = addScaled(pb, read(b.lever), 1);
    const Vec gap = addScaled(addScaled(read(b.p), pb, 1), addScaled(read(a.p), pa, 1), -1);
    Impulse motion{addScaled(read(a.v), read(b.v), -1), read(a.spin.velocity),
                   addScaled({}, read(b.spin.velocity), -1)};
    if (!drive)
        motion.linear = addScaled(motion.linear, read(j + 21), -1);
    Row rows[6]{};
    // Em 2D é possível acionar um motor sem prender a translação. O bit 19
    // representa esta opção em 2D e o giro livre do motor em 3D.
    const int linearCount = d == 2 && j[19] ? 0 : d;
    for (int i = 0; i < linearCount; ++i) {
        const Vec dir = ob::basis[i];
        rows[i].init(a, b, d, {dir, cross(ra, dir), cross(rb, dir)}, drive ? 0 : gap[i]);
    }
    const int count = d == 2 ? linearCount : 5;
    if (d == 3) {
        const Vec side = unit(cross(axis, ob::basis[std::abs(axis[0]) < .7 ? 0 : 1]), ob::basis[0]);
        const Vec top = cross(axis, side);
        const Vec current = rotate(qa, local);
        const Vec swing = cross(current, axis);
        const double len = std::sqrt(dot(swing, swing));
        const double angle = drive ? 0 : std::atan2(len, dot(current, axis));
        const Vec correction = addScaled({}, unit(swing, side), angle);
        rows[3].init(a, b, d, {{}, side, side}, dot(correction, side));
        rows[4].init(a, b, d, {{}, top, top}, dot(correction, top));
    }
    const bool limits = j[13] != 0;
    const bool motor = drive && j[16] != 0 && j[18] > 0;
    // Os dois modos podem permanecer habilitados. Um motor ligado tem
    // precedência inclusive com torque zero e durante o giro livre.
    const bool spring = drive && d == 3 && !j[16] && a.anchor[0] != 0 && (a.stiffness > 0 || a.damper > 0);
    const bool axialActive = limits || motor || spring;
    // O giro é relativo à montagem e ao eixo do alvo. As rotações de +180°
    // e -180° são indistinguíveis só pela pose. Escolha a volta a partir do
    // último ângulo e use a velocidade prevista nas passagens de alta rotação.
    const Quaternion relative = qa * Quaternion{-rest.x, -rest.y, -rest.z, rest.w};
    const double raw = 2 * std::atan2(dot({relative.x, relative.y, relative.z}, axis), relative.w);
    // Ligar limites após voltas livres deve preservar, por exemplo, 350°
    // como -10°. Mantenha os dois sinais de π representados no buffer float.
    double previous = j[20];
    if (drive && limits && std::abs(previous) > float(pi))
        previous = std::remainder(previous, 2 * pi);
    const double angle = previous + std::remainder(raw - previous, 2 * pi);
    Row &axial = rows[count];
    if (axialActive)
        axial.init(a, b, d, {{}, axis, axis}, 0);
    const double spinScale =
        d == 2 ? axial.mobility : std::max({rows[3].mobility, rows[4].mobility, axial.mobility});
    Impulse impulse, correction;
    double scale = 0;
    // Comece pela maior diagonal de cada grupo. Uma trava pode
    // tornar duas linhas dependentes, mesmo quando nenhuma é nula.
    for (int i = 0; i < count; ++i) {
        for (int k = i + 1; k < (i < d ? d : count); ++k)
            if (rows[k].mobility > rows[i].mobility)
                std::swap(rows[i], rows[k]);
        const Row &r = rows[i];
        if (!i)
            scale = r.mobility;
        if (!(r.mobility > (i < d ? scale : spinScale) * 1e-12))
            continue;
        impulse.add(r.impulse, -r.impulse.product(motion) / r.mobility);
        correction.add(r.impulse, r.error / r.mobility);
        for (int k = i + 1; k < count + int(axialActive); ++k)
            rows[k].project(r);
    }
    const auto speedA = [&] { return addScaled(read(a.spin.velocity), delta(a, impulse.a, d), 1); };
    const auto speedB = [&] { return addScaled(read(b.spin.velocity), delta(b, impulse.b, d), -1); };
    if (axialActive && axial.mobility > spinScale * 1e-12) {
        const double freeSpeed = axial.impulse.product(motion);
        double wanted = freeSpeed;
        const bool coasting =
            d == 3 && j[19] && (j[17] == 0 || (j[17] > 0 ? freeSpeed >= j[17] : freeSpeed <= j[17]));
        if (motor && !coasting) {
            const double budget = double(h) * j[18];
            double torque = std::clamp((j[17] - freeSpeed) / axial.mobility, -budget, budget);
            // No batente, uma velocidade de motor apontando para fora é
            // inalcançável. O motor 2D esgota seu orçamento e o limite
            // aplica a reação contrária na mesma linha angular.
            if (d == 2 && limits) {
                if (j[17] > 0 && angle >= j[15] - 1e-7) torque = budget;
                if (j[17] < 0 && angle <= j[14] + 1e-7) torque = -budget;
            }
            torque = bounded(a, speedA(), axial.response.a, torque);
            torque = -bounded(b, speedB(), axial.response.b, -torque);
            // Na dobradiça o campo comum distance fica livre. Ele acumula o
            // impulso do motor dos subpassos antes da reação dos batentes.
            a.distance += float(torque);
            wanted += axial.mobility * torque;
        } else if (spring) {
            // Ajuste implícito aos ensaios Spring17. A mobilidade projetada
            // inclui os dois corpos e os braços. No modo aceleração, a massa
            // efetiva ainda reparte o impulso, mas não muda a resposta pedida.
            const double inertia = a.anchor[2] ? 1. : 1. / axial.mobility;
            const double k = a.stiffness, damping = a.damper;
            const double target = std::clamp(double(a.anchor[1]), -pi, pi);
            // Sem batentes o retorno toma o caminho mais curto. Com batentes,
            // a mola deve poder voltar de um extremo ao outro pelo arco permitido.
            const double error = limits ? target - angle : std::remainder(target - angle, 2 * pi);
            const double next = (inertia * freeSpeed + 2 * h * k * std::sin(.5 * error)) /
                                (inertia + h * (damping + h * k));
            double torque = bounded(a, speedA(), axial.response.a, (next - freeSpeed) / axial.mobility);
            torque = -bounded(b, speedB(), axial.response.b, -torque);
            wanted += axial.mobility * torque;
        }
        if (limits) {
            const double low = std::clamp(double(std::min(j[14], j[15])), -pi, pi);
            const double high = std::clamp(double(std::max(j[14], j[15])), -pi, pi);
            if (drive) {
                wanted = std::clamp(wanted, std::min(0., low - angle) / h, std::max(0., high - angle) / h);
            } else {
                const double predicted = angle - axial.error;
                const double push = std::clamp(predicted, low, high) - predicted;
                correction.add(axial.impulse, push / axial.mobility);
                // Ao chegar exatamente ao batente, conserve a velocidade do
                // trecho percorrido. O próximo subpasso já parte do limite.
                if (predicted < low - 1e-7)
                    wanted = std::max(0., wanted);
                if (predicted > high + 1e-7)
                    wanted = std::min(0., wanted);
            }
        }
        impulse.add(axial.impulse, (wanted - freeSpeed) / axial.mobility);
    }
    const auto turnA = delta(a, correction.a, d), turnB = delta(b, correction.b, d);
    // Passos de Newton maiores que um radiano exigem nova linearização.
    const double fraction = 1 / std::sqrt(std::max({1., dot(turnA, turnA), dot(turnB, turnB)}));
    apply(a, d, qa, impulse.linear, speedA(), correction.linear, turnA, 1, fraction);
    apply(b, d, qb, impulse.linear, speedB(), correction.linear, turnB, -1, fraction);
    j[20] = float(angle +
                  (drive ? h * dot(axis, addScaled(read(a.spin.velocity), read(b.spin.velocity), -1)) : 0.));
    if (drive) {
        const Vec drift = addScaled(tangentChange(ra, read(a.spin.velocity), h),
                                    tangentChange(rb, read(b.spin.velocity), h), -1);
        for (int k = 0; k < 3; ++k)
            j[21 + k] = float(drift[k]);
    }
}
} // namespace hinge
