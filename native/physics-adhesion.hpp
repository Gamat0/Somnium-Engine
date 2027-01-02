// SPDX-License-Identifier: MIT
#pragma once
// Apoio sobre uma face plana com a rotação travada. A resposta tangencial
// deve atuar antes do deslocamento, inclusive quando a carga é oblíqua.
namespace adhesion {
using namespace impact;

// Uma região menor que a distância de correlação só oferece um apoio.
// Meça o recorte efetivo em metros, não a diagonal da caixa inteira.
int anchors(const patch::Polygon &face) {
    constexpr float spacing = .025f;
    for (int i = 1; i < face.count; ++i)
        for (int j = 0; j < i; ++j) {
            const Vec delta = addScaled(face.points[i], face.points[j], -1);
            // A diferença é local. Compare-a na precisão dos volumes.
            const float x = float(delta[0]), y = float(delta[1]), z = float(delta[2]);
            if (x * x + y * y + z * z > spacing * spacing) return 2;
        }
    return 1;
}

// Os pontos de uma peça sem giro compartilham a velocidade de correção.
// Cada ponto acumula impulso em duas direções do plano. Preserve a velocidade
// livre até o fim de cada passagem para evitar a perda de precisão no repouso.
struct Tangent {
    float axis[3]{}, response[3]{}, impulse[2]{}, drive{};
    float project(const Vec &v) const {
        return axis[0] * float(v[0]) + axis[1] * float(v[1]) + axis[2] * float(v[2]);
    }
};

bool hold(const Body &body, const Vec &normal, const Vec &incoming, int count, float load,
          float grip, float friction, Vec &speed, Vec &travel) {
    const int position = std::min(3, int(body.positionIterations));
    const int passes = position + int(body.velocityIterations);
    const float limit = load * grip, slidingLimit = load * friction;
    const float gain = .8f * (1.f / body.inverseMass);
    Tangent axes[2]{};
    const float x = float(incoming[0]), y = float(incoming[1]), z = float(incoming[2]);
    const float length = std::sqrt(x*x + y*y + z*z);
    if (!(length > 0)) return true;
    const Vec along{x / length, y / length, z / length};
    const Vec across = cross(normal, along);
    for (int k = 0; k < 3; ++k) {
        axes[0].axis[k] = float(along[k]);
        axes[1].axis[k] = float(across[k]);
        for (auto &a : axes) a.response[k] = a.axis[k] * body.inverseMass;
    }
    for (auto &a : axes) a.drive = gain * a.project(incoming);
    Vec correction{};
    bool sliding = false;
    for (int pass = 0; pass < passes; ++pass) {
        sliding = false;
        for (int i = 0; i < count; ++i) {
            for (auto &a : axes) {
                float next = (a.impulse[i] + a.drive) + gain * a.project(correction);
                if (std::abs(next) > limit) {
                    next = next < 0 ? -slidingLimit : slidingLimit;
                    sliding = true;
                }
                const float delta = a.impulse[i] - next;
                for (int k = 0; k < 3; ++k)
                    correction[k] = float(correction[k]) + delta * a.response[k];
                a.impulse[i] = next;
            }
        }
        if (pass + 1 == position) travel = addScaled(incoming, correction, 1);
    }
    speed = addScaled(incoming, correction, 1);
    return !sliding;
}

struct Supports {
    // Zero indica corpo livre. Um índice positivo identifica o apoio
    // deste subpasso. A outra ponta de uma junta também fica excluída.
    int16_t base[Capacity];
    int size;
    // A lista já está ordenada em X. Para várias caixas deslizantes,
    // descarte blocos inteiros cujo percurso não chega à caixa em exame.
    static constexpr int block = 32;
    struct Span { double low, high; };
    Span bounds[(Capacity + block - 1) / block];
    bool indexed, whole = false;
    void begin(int count, bool joints) {
        size = count;
        indexed = false;
        std::fill_n(base, count, 0);
        if (!joints) return;
        for (int i = 0; i < count; ++i) {
            const auto &b = bodies[i];
            if (b.joint && b.target >= 1 && b.target <= count && b.target == int(b.target))
                base[int(b.target) - 1] = -1;
        }
    }
    void index(double dt) {
        for (int k = 0; k < size; ++k) {
            const int i = order[k];
            const auto &b = bodies[i];
            const bool turning = b.spin.velocity[0] || b.spin.velocity[1] || b.spin.velocity[2];
            const Vec v = read(b.v);
            const double reach = turning || (b.inverseMass && (b.shape || b.spin.locks != 7))
                ? std::numeric_limits<double>::infinity() : extentX(i) + dt * std::sqrt(dot(v, v));
            const Span path{b.p[0] - reach, b.p[0] + reach};
            auto &span = bounds[k / block];
            if (k % block == 0) span = path;
            else {
                span.low = std::min(span.low, path.low);
                span.high = std::max(span.high, path.high);
            }
        }
        indexed = true;
    }
    // Só os pontos com base ativa gravam e consomem a correção.
    // Arredonde uma única translação, mesmo se as passagens de velocidade
    // modificarem o impulso depois de obter a velocidade da posição.
    // Antes do preparo, registre a velocidade sem gravidade, corte e
    // amortecimento. Só depois de aceitar o par a linha passa a guardar
    // a diferença entre a velocidade de posição e a velocidade final.
    inline static float motion[Capacity][3];
    static void remember(int index) {
        const Body &b = bodies[index];
        if (b.inverseMass && b.spin.locks == 7 && b.positionIterations && b.velocityIterations)
            std::copy_n(b.v, 3, motion[index]);
    }
    static bool resting(int index, const Vec &n, double dt) {
        return std::abs(dot(read(motion[index]), n)) * dt <= contactTolerance;
    }
    bool translate(int i, float dt) const {
        if (!whole || base[i] <= 0) return false;
        auto &body = bodies[i];
        for (int k = 0; k < 3; ++k) body.p[k] += dt * (body.v[k] + motion[i][k]);
        return true;
    }
    bool held(int a, int b) const { return base[a] == b + 1 || base[b] == a + 1; }
};

// Para uma esfera, é o ponto projetado na face que deve permanecer nela.
bool overFace(const Body &base, const Vec &n, const Vec &offset) {
    const auto axes = orientedPair::axes(base, 3);
    const int side = patch::face(axes, n, 3);
    for (int d = 0; d < 3; ++d)
        if (d != side && std::abs(dot(axes[d], offset)) > base.half[d]) return false;
    return true;
}

// Outra superfície pode redistribuir a reação normal ou introduzir
// torque. Deixe esse conjunto para as iterações globais.
bool isolated(int moving, int fixed, Supports &supports, double dt, float margin) {
    const Body &body = bodies[moving];
    if (supports.size > Supports::block && !supports.indexed) supports.index(dt);
    const double width = extentX(moving) + margin + dt * std::abs(body.v[0]);
    for (int k = 0; k < supports.size; ++k) {
        if (supports.indexed && k % Supports::block == 0) {
            const auto &span = supports.bounds[k / Supports::block];
            if (body.p[0] + width < span.low || body.p[0] - width > span.high) {
                k += Supports::block - 1;
                continue;
            }
        }
        const int i = order[k];
        if (i == moving || i == fixed || bodies[i].sensor) continue;
        const Body &other = bodies[i];
        const double reach = dt * std::abs(body.v[0] - other.v[0]);
        const bool turning = other.spin.velocity[0] || other.spin.velocity[1] || other.spin.velocity[2];
        if (!turning && std::abs(body.p[0] - other.p[0]) > extentX(moving) + extentX(i) + margin + reach)
            continue;
        if (!allowed(moving, i)) continue;
        const Vec relative = addScaled(read(body.v), read(other.v), -1);
        double distance = margin + dt * std::sqrt(dot(relative, relative));
        if (turning) {
            const Vec half = read(other.half), lever = read(other.lever);
            const double radius = std::sqrt(dot(half, half)) + std::sqrt(dot(lever, lever));
            distance += std::min(2., dt * angularSpeed(other)) * radius;
        }
        Hit nearby{};
        if (contact(body, other, 3, nearby, float(distance))) return false;
    }
    return true;
}

// A espessura transversal de uma peça fina não limita o deslizamento
// ao longo de um piso. Só use o passo inteiro se os volumes varridos
// permanecerem sobre uma única base e longe de qualquer outro par.
bool settled(int count, double dt, float gx, float gy, float gz) {
    if (!(gy < 0)) return false;
    for (int i = 0; i < count; ++i) {
        const Body &b = bodies[i];
        if (b.sensor || b.shape || b.rotated(3) || angularSpeed(b) || b.bounce) return false;
        if (b.inverseMass) {
            if (b.spin.locks != 7 || b.locks || b.gravity <= 0 ||
                std::abs(b.v[1]) > std::numeric_limits<float>::epsilon() || b.v[1] + dt * gy * b.gravity >= 0 ||
                !b.positionIterations || !b.velocityIterations) return false;
        } else if (b.v[0] || b.v[1] || b.v[2]) return false;
    }
    const auto reach = [&](const Body &b, int axis) {
        if (!b.inverseMass) return double(b.half[axis]);
        const double g = axis == 0 ? gx : axis == 2 ? gz : gy;
        return b.half[axis] + dt * (std::abs(b.v[axis]) + dt * std::abs(g) * b.gravity);
    };
    int budget = Supports::block * count;
    for (int i = 0; i < count; ++i) {
        const Body &b = bodies[i];
        if (!b.inverseMass) continue;
        bool resting = false;
        for (int j = 0; j < count; ++j) {
            if (--budget < 0) return false;
            if (i == j || !allowed(i, j)) continue;
            const Body &base = bodies[j];
            const Vec delta = addScaled(read(b.p), read(base.p), -1);
            bool far = false;
            for (int k = 0; k < 3; ++k)
                far |= std::abs(delta[k]) > reach(b, k) + reach(base, k) + 2 * contactOffset;
            if (far) continue;
            if (resting || base.inverseMass || delta[1] != double(b.half[1]) + base.half[1] ||
                std::abs(delta[0]) + reach(b, 0) >= base.half[0] ||
                std::abs(delta[2]) + reach(b, 2) >= base.half[2]) return false;
            // Uma aproximação livre que possa inverter a normal ainda
            // precisa dos subpassos caso o par use a resposta comum.
            const double depth = std::min({delta[1], 2. * b.half[0], 2. * b.half[2]});
            if (reach(b, 1) - b.half[1] + contactTolerance >= depth) return false;
            resting = true;
        }
        if (!resting) return false;
    }
    return true;
}

// Distância entre planos em coordenadas relativas. Somar as extensões
// depois de arredondar a subtração dos centros pode mudar o lado do
// limite de aderência, mesmo para uma folga de um milímetro.
bool boxPlane(const Body &body, const Body &base, const Vec &n, const Vec &offset,
              float &depth, double &top, bool &edge) {
    const auto floor = orientedPair::axes(base, 3);
    top = base.half[patch::face(floor, n, 3)];
    const auto axes = orientedPair::axes(body, 3);
    double radius = 0;
    int tangents = 0;
    for (int k = 0; k < 3; ++k) {
        const double projection = std::abs(dot(axes[k], n));
        radius += body.half[k] * projection;
        if (projection <= 1e-6) ++tangents;
    }
    if (!tangents) return false;
    edge = tangents == 1;
    const double measured = top + radius - dot(offset, n);
    if (std::abs(measured - depth) <= contactTolerance) depth = float(measured);
    return depth <= contactTolerance;
}

bool predict(int ia, int ib, const Vec &gravity, double dt, float margin, Supports &supports,
             const Hit *sphereContact = nullptr) {
    const int moving = bodies[ia].inverseMass ? ia : ib;
    const int fixed = moving == ia ? ib : ia;
    Body &body = bodies[moving];
    const Body &base = bodies[fixed];
    if (supports.base[moving] || !body.positionIterations || !body.velocityIterations || body.spin.locks != 7 ||
        body.inverseMass <= 1e-9 || base.inverseMass || body.locks || body.sensor || base.sensor ||
        body.continuous || base.continuous || body.joint || base.joint || body.bounce || base.bounce ||
        body.invInertia[0] || body.invInertia[1] || body.invInertia[2] ||
        base.v[0] || base.v[1] || base.v[2] || angularSpeed(base)) return false;
    if (!sphereContact && !allowed(ia, ib)) return false;

    const float mode = materialMode(body.frictionCombine, base.frictionCombine, 3);
    const double grip = combine(float(body.grip()), float(base.grip()), mode);
    const double mu = combine(body.friction, base.friction, mode);
    if (grip <= 0 || mu > grip) return false;

    Hit hit{};
    if (sphereContact) hit = *sphereContact;
    else if (!contact(bodies[ia], bodies[ib], 3, hit, margin)) return false;
    if (hit.depth > contactTolerance) return false;
    const Vec normal = read(hit.normal);
    const double length = std::sqrt(dot(normal, normal));
    if (!(length > 0)) return false;
    const Vec n = addScaled({}, normal, (moving == ia ? 1 : -1) / length);
    if (body.gravity * dot(gravity, n) >= 0 || !support::onFace(base, n)) return false;
    const Vec offset = addScaled(read(body.p), read(base.p), -1);
    bool edge = false;
    double top = 0;
    if (!sphereContact && !boxPlane(body, base, n, offset, hit.depth, top, edge)) return false;
    if (edge && (!supports.resting(moving, n, dt) || std::abs(hit.depth) > contactTolerance ||
                 !isolated(moving, fixed, supports, dt, margin))) return false;
    const Vec incoming = read(body.v);
    const double vn = dot(incoming, n);
    // A parcela da aproximação que apenas consome a folga não gera atrito.
    const double target = .8 * std::min(0.f, hit.depth) / dt;
    const double load = target - vn;
    if (!(load > 0)) return false;
    const Vec tangent = addScaled(incoming, n, -vn);
    const double slip = std::sqrt(dot(tangent, tangent));
    const bool separated = hit.depth < 0;
    // Mesmo sem movimento lateral, uma película apoiada não pode cair
    // além do centro do piso antes da verificação de contato.
    if (!(slip > 0) && (sphereContact || (!separated && !supports.resting(moving, n, dt)))) return false;
    int count = 1;
    if (!sphereContact) {
        patch::Polygon face{};
        if (!patch::footprint(base, body, n, offset, 3, face)) return false;
        if (edge) {
            face.trim(n, top + contactTolerance);
            if (face.count < 2) return false;
        }
        count = anchors(face);
    }
    const float impulse = float(load) * (1.f / body.inverseMass);
    const double finalNormal = separated ? target : float(vn) + impulse * body.inverseMass;
    Vec speed = tangent, travel = tangent;
    if (!hold(body, n, tangent, count, impulse, float(grip), float(mu), speed, travel) &&
        (!sphereContact || .8 * slip > grip * load)) {
        // Se a caixa ainda está separada, o solver de interpenetração pode
        // nem receber o par. Aplique a reação prevista também ao deslizar.
        if (!separated && !supports.resting(moving, n, dt)) return false;
        // Se a peça sair da borda neste avanço, não a suspenda no ar.
        const Vec end = addScaled(offset, separated ? travel : tangent, dt);
        if (sphereContact) {
            if (separated || !overFace(base, n, end)) return false;
        } else {
            patch::Polygon remaining{};
            if (!patch::footprint(base, body, n, end, 3, remaining)) return false;
            if (edge) remaining.trim(n, top + contactTolerance);
            if (remaining.count < 2 || anchors(remaining) < count) return false;
        }
        if (!edge && !separated && !isolated(moving, fixed, supports, dt, margin)) return false;
    }

    supports.base[moving] = int16_t(fixed + 1);
    const int id = addPair(ia, ib);
    ContactData *out = id < 0 ? nullptr : &contactData[id];
    if (out && !out->valid) firstContact(*out, bodies[ia], bodies[ib], 3, hit, 0, 0);
    if (n[1] > .65) body.ground = 1;
    if (out) out->normalImpulse += impulse;
    // Preserve os tempos fracionários do caminho de impacto contínuo.
    for (int k = 0; k < 3; ++k) {
        const double difference = travel[k] - speed[k];
        if (supports.whole) supports.motion[moving][k] = float(difference);
        else body.p[k] = float(body.p[k] + dt * difference);
        body.v[k] = float(n[k] * finalNormal + speed[k]);
        if (out) {
            const double change = body.v[k] - incoming[k];
            out->impulse[k] += float((pairs[id][0] == moving ? change : -change) / body.inverseMass);
        }
    }
    return true;
}
} // namespace adhesion
