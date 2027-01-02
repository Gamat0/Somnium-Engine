// SPDX-License-Identifier: MIT
// Somnium • Núcleo de simulação, também compilado em WebAssembly.
// Sem alocação durante o passo. O layout também é verificado em Kernel.pack.
#include <cmath>
#include <algorithm>
#include <cstdint>
#include "queries.hpp"
#include "physics-angular.hpp"

namespace {
constexpr int Capacity = 8192;
constexpr int MaxPairs = 32768;
struct Body {
    float p[3], half[3], v[3];
    float inverseMass, bounce, gravity, sensor, layer, mask;
    float ground, shape;
    float friction = 0, drag = 0, locks = 0;
    // joint: 0 livre, 1 fixa, 2 distância, 3 corda, 4 mola, 5 dobradiça. target zero indica o mundo.
    float joint = 0, target = 0, anchor[3]{}, distance = 0, stiffness = 0, damper = 0, connected = 0;
    float continuous = 0, frictionCombine = 0, bounceCombine = 0;
    // Quaternion mundial XYZW. O valor todo zero também representa identidade.
    float rotation[4]{};
    // Parte dupla, compartilhada com Kernel.pack. O braço vai do centro
    // de massa à origem do volume e acompanha a orientação durante o passo.
    somnium::angular::Spin spin{};
    double invInertia[3]{}, principal[4]{}, lever[3]{}, positionIterations{}, velocityIterations{};
    float hinge[24]{};
    // Valor negativo somente para corpos construídos diretamente pelo hospedeiro antigo.
    double staticFriction = -1;
    double grip() const { return staticFriction < 0 ? friction : staticFriction; }
    bool rotated(int d) const {
        return shape != 1 && (rotation[2] != 0 || (d == 3 && (rotation[0] != 0 || rotation[1] != 0)));
    }
    // 0 caixa, 1 esfera, 2..4 cápsula X/Y/Z. A tabela armazena os
    // semieixos exteriores. Cada volume é uma caixa dilatada por um raio.
    float radius() const { return shape == 0 ? 0.f : half[shape == 2 ? 1 : 0]; }
    float coreHalf(int k) const {
        if (shape == 0) return half[k];
        return shape == k + 2 ? std::max(0.f, half[k] - radius()) : 0.f;
    }
    bool frozen(int k) const { return locks > 0 && locks <= 7 && (int(locks) & (1 << k)) != 0; }
    float mobility(int k) const { return frozen(k) ? 0.f : inverseMass; }
};
static_assert(sizeof(Body) == 110 * sizeof(float));
Body bodies[Capacity];
int order[Capacity];
int pairs[MaxPairs][2];
int pairCount;
bool overflow;
struct Hit {
    float depth;
    float normal[3];
    float point[3]{};
    bool oriented = false;
};
#include "physics-oriented.hpp"
#include "physics-impact.hpp"
#include "physics-hinge.hpp"

float extentsX[Capacity];
float extentX(int i) {
    return extentsX[i];
}
float left(int i) {
    return bodies[i].p[0] - extentX(i);
}

void sortOnX(int count) {
    // O vetor costuma já estar quase ordenado entre iterações do mesmo passo.
    for (int i = 1; i < count; ++i) {
        int current = order[i], j = i;
        while (j > 0 && left(current) < left(order[j - 1])) {
            order[j] = order[j - 1];
            --j;
        }
        order[j] = current;
    }
}

constexpr float contactTolerance = .00001f;

// Entre esferas, cada termo é uma parcela não negativa da distância
// quadrada de contact. Use a mesma margem, inclusive na igualdade.
bool separatedYZ(float dy, float dz, float radius, int d) {
    const float limit = radius + contactTolerance;
    return radius > 0 && ((d == 3 && dz * dz > limit * limit) || dy * dy > limit * limit);
}

// Após ordenar em X, pule apenas grupos inteiros sem nenhum par possível.
// O intervalo dos centros e o maior raio superestimam o alcance do grupo.
// Na primeira dúvida, recomece do início dele usando as poses correntes.
int firstCandidate(int count, int d) {
    int start = 0;
    while (start + 1 < count) {
        const auto &a = bodies[order[start]];
        float right = a.p[0] + extentX(order[start]) + contactTolerance;
        int j = start + 1;
        if (left(order[j]) > right) {
            ++start;
            continue;
        }
        if (a.shape != 1 || !(a.half[0] > 0)) return start;
        float y0 = a.p[1], y1 = y0, z0 = a.p[2], z1 = z0, radius = a.half[0];
        do {
            const auto &b = bodies[order[j]];
            const float y = b.p[1], z = b.p[2];
            if (b.shape != 1 || !(b.half[0] > 0) ||
                !separatedYZ(y - std::clamp(y, y0, y1), z - std::clamp(z, z0, z1), radius + b.half[0], d))
                return start;
            y0 = std::min(y0, y);
            y1 = std::max(y1, y);
            z0 = std::min(z0, z);
            z1 = std::max(z1, z);
            radius = std::max(radius, b.half[0]);
            right = std::max(right, b.p[0] + extentX(order[j]) + contactTolerance);
        } while (++j < count && left(order[j]) <= right);
        start = j;
    }
    return start;
}

bool contact(const Body &a, const Body &b, int d, Hit &hit, float tolerance = contactTolerance) {
    if (a.rotated(d) || b.rotated(d))
        return orientedPair::test(a, b, d, hit, tolerance, orientedPair::center(a, d), orientedPair::center(b, d));
    hit.oriented = false;
    const float radius = a.radius() + b.radius();
    if (radius > 0) {
        // Distância entre os núcleos (ponto, segmento ou caixa). A soma dos
        // semieixos também cobre cápsulas em eixos perpendiculares.
        float sq = 0;
        for (int k = 0; k < d; k++) {
            const float delta = a.p[k] - b.p[k];
            const float limit = a.coreHalf(k) + b.coreHalf(k);
            const float v = delta - std::clamp(delta, -limit, limit);
            hit.normal[k] = v;
            sq += v * v;
        }
        if (sq > (radius + tolerance) * (radius + tolerance))
            return false;
        if (sq > 1e-12f) {
            const float length = std::sqrt(sq);
            hit.depth = radius - length;
            // Divisão direta mantém ±1 no impacto axial. O produto pelo
            // recíproco arredondado podia suprimir o quique no limiar exato.
            for (int k = 0; k < d; k++)
                hit.normal[k] /= length;
            return true;
        }
        // Núcleos sobrepostos. Sai pelo eixo de menor penetração.
    }
    hit.depth = 1e30f;
    int axis = 0;
    for (int k = 0; k < d; k++) {
        float overlap = a.half[k] + b.half[k] - std::abs(a.p[k] - b.p[k]);
        if (overlap < -tolerance)
            return false;
        if (overlap < hit.depth) {
            axis = k;
            hit.depth = overlap;
        }
        hit.normal[k] = 0;
    }
    hit.normal[axis] = a.p[axis] < b.p[axis] ? -1.f : 1.f;
    return true;
}
// As juntas atuam no centro dos volumes. Os impulsos são iguais e opostos
// quando os dois corpos têm mobilidade. Âncoras no mundo têm massa infinita.
void solveJoint(Body &a, Body &b, int d, float h, bool springPass) {
    if (a.joint == 5) {
        if (h > 0) hinge::solve(a, b, d, h, springPass);
        return;
    }
    float n[3]{}, square = 0;
    for (int k = 0; k < d; ++k) {
        n[k] = a.p[k] - b.p[k] - a.anchor[k];
        square += n[k] * n[k];
    }
    if (a.joint == 1 || (a.joint == 2 && a.distance == 0)) {
        for (int k = 0; k < d; ++k) {
            float x = a.mobility(k), y = b.mobility(k), sum = x + y;
            if (sum <= 0) continue;
            float velocity = (a.v[k] - b.v[k]) / sum;
            a.p[k] -= n[k] * x / sum;
            b.p[k] += n[k] * y / sum;
            a.v[k] -= velocity * x;
            b.v[k] += velocity * y;
        }
        return;
    }
    float length = std::sqrt(square);
    float error = length - a.distance;
    if (a.joint == 3 && error < 0) return;
    if (length > 1e-7f) {
        for (int k = 0; k < d; ++k) n[k] /= length;
    } else {
        // Centros coincidentes. Escolher primeiro um eixo móvel e nunca normalizar zero.
        std::fill_n(n, 3, 0.f);
        for (int k = 0; k < d; ++k)
            if (a.mobility(k) + b.mobility(k) > 0) { n[k] = 1; break; }
    }
    float sum = 0, speed = 0;
    for (int k = 0; k < d; ++k) {
        sum += n[k] * n[k] * (a.mobility(k) + b.mobility(k));
        speed += n[k] * (a.v[k] - b.v[k]);
    }
    if (sum <= 1e-10f) return;
    float correction = 0, impulse = 0;
    if (springPass) {
        // Euler implícito para a mola amortecida, estável também com massas pequenas.
        float c = h * (a.damper + h * a.stiffness);
        impulse = -(h * a.stiffness * error + c * speed) / (1 + c * sum);
    } else {
        // Limitar a correção evita deslocamentos enormes com um eixo quase paralelo travado.
        float maximum = std::max(.001f, 2 * std::abs(error));
        correction = std::clamp(-error / sum, -maximum / (a.inverseMass + b.inverseMass),
                                maximum / (a.inverseMass + b.inverseMass));
        if (a.joint != 3 || speed > 0) impulse = -speed / sum;
    }
    for (int k = 0; k < d; ++k) {
        float x = n[k] * a.mobility(k), y = n[k] * b.mobility(k);
        a.p[k] += correction * x;
        b.p[k] -= correction * y;
        a.v[k] += impulse * x;
        b.v[k] -= impulse * y;
    }
}
// Bloco opcional por passo. Linhas da matriz em bits proibidos, donos dos
// corpos (todas as linhas de um mapa usam o mesmo dono) e chaves ordenadas.
// Fica fora da tabela de corpos e da memória reservada aos contatos.
namespace filters {
constexpr int Layers = 16, Header = 1 + Layers;
uint32_t input[Header + Capacity + MaxPairs];
bool useLayers;
int pairStart, pairEnd;

bool begin(int count) {
    const uint32_t words = input[0];
    input[0] = 0; // A configuração vale para uma única chamada de physics.
    pairStart = pairEnd = 0;
    useLayers = false;
    if (!words) return true;
    if (words != Header && (words <= uint32_t(Header + count) || words > uint32_t(Header + count + MaxPairs)))
        return false;
    for (int k = 1; k <= Layers; ++k)
        useLayers |= input[k] != 0;
    if (words != Header) {
        pairStart = Header + count;
        pairEnd = int(words);
    }
    return true;
}

bool layersAllow(uint32_t a, uint32_t b) {
    // As camadas da Somnium podem incluir mais de um bit. Basta uma
    // combinação que passe pelas duas máscaras locais e pela matriz.
    for (int row = 1; a && row <= Layers; ++row, a >>= 1)
        if ((a & 1u) && (b & ~input[row])) return true;
    return false;
}

bool ignored(int ia, int ib) {
    const auto a = input[Header + ia], b = input[Header + ib];
    if (!a || !b || a == b) return false;
    const uint32_t key = ((std::min(a, b) - 1) << 13) | (std::max(a, b) - 1);
    return std::binary_search(input + pairStart, input + pairEnd, key);
}
} // namespace filters

bool allowed(int ia, int ib) {
    const Body &a = bodies[ia], &b = bodies[ib];
    const auto bound = [](const Body &body, int target) {
        return body.joint && body.inverseMass > 0 && !body.connected && body.target == target + 1;
    };
    const int la = int(a.layer) & int(b.mask), lb = int(b.layer) & int(a.mask);
    return la && lb && !bound(a, ib) && !bound(b, ia) &&
           (a.inverseMass + b.inverseMass > 0 || a.sensor || b.sensor) &&
           (!filters::useLayers || filters::layersAllow(la, lb)) &&
           (!filters::pairEnd || !filters::ignored(ia, ib));
}

// Uma linha por par no passo inteiro. A normal aponta de pairs[i][1] para
// pairs[i][0]. Velocidade relativa e impulso também usam o primeiro corpo.
struct ContactData {
    float point[3], normal[3], relative[3], impulse[3];
    float separation, normalImpulse, tangentImpulse, valid;
};
static_assert(sizeof(ContactData) == 16 * sizeof(float));
ContactData contactData[MaxPairs];
// Entrada de um único passo, na ordem enviada por Kernel.pack.
// Sem substituição explícita, Y vem do argumento original de physics.
struct PhysicsSettings {
    float threshold, gravityX, gravityZ, gravityY, overrideY;
    float maxTranslation2D = 0; // Zero usa a integração anterior. +Infinito indica um passo sem teto.
};
static_assert(sizeof(PhysicsSettings) == 6 * sizeof(float));
PhysicsSettings physicsInput;
float bounceThreshold;
#include "physics-patch.hpp"
constexpr float contactOffset = .01f;

// Os subpassos resolvem impactos. Na ausência deles, o centro de massa
// deve avançar com a velocidade semi-implícita do passo inteiro, sem somar
// arredondamentos por causa do tamanho ou da velocidade de outro corpo.
constexpr float initialTrigger = 2;
namespace flight {
struct Path {
    float low[3], high[3], velocity[3];
    bool spinning, fixedTrigger;
    uint16_t trigger; // 0 sem registro, índice + 1 ou múltiplos sensores
    double destination[3];

    void observe(int index) {
        // Havendo duas regiões distintas, a ordem dos pares não pode
        // favorecer a última. Preserve a verificação geométrica de ambas.
        trigger = uint16_t(trigger && trigger != index + 1 ? Capacity + 1 : index + 1);
    }

    void sample(const Body &b) {
        spinning |= b.spin.velocity[0] || b.spin.velocity[1] || b.spin.velocity[2];
        for (int k = 0; k < 3; ++k) {
            low[k] = std::min(low[k], b.p[k]);
            high[k] = std::max(high[k], b.p[k]);
        }
    }
};
Path paths[Capacity];
bool active, clear[Capacity];

bool begin(int count, int d, const bool *prepared, double dt) {
    bool any = false;
    for (int i = 0; i < count; ++i) {
        const auto &b = bodies[i];
        auto &path = paths[i];
        path.spinning = angularSpeed(b) != 0;
        path.trigger = 0;
        path.fixedTrigger = d == 3 && b.sensor && !b.inverseMass && !b.shape &&
                            !path.spinning && !b.v[0] && !b.v[1] && !b.v[2] && !b.joint;
        // A velocidade já preparada inclui o arrasto e o limite. Também com
        // gravidade nula, subdividir a translação acumula arredondamentos.
        if (d == 2) std::copy_n(b.v, 2, path.velocity);
        const bool moving = b.v[0] || b.v[1] || (d == 3 && b.v[2]);
        clear[i] = b.inverseMass > 0 && ((!path.spinning && moving) || (!prepared[i] && b.gravity != 0));
        any |= clear[i];
        for (int k = 0; k < d; ++k) {
            path.low[k] = path.high[k] = b.p[k];
            if (clear[i])
                path.destination[k] = path.spinning ? b.p[k] + dt * path.velocity[k] - b.lever[k]
                                                    : b.p[k] + float(dt) * path.velocity[k];
        }
    }
    return any;
}

void touch(int i) {
    clear[i] = false;
    paths[i].sample(bodies[i]);
}

// Uma caixa sensora fixa não transmite impulso. Ao contrário de um
// contato sólido, o evento só depende de o percurso tocar a região.
bool unchangedTrigger(int sensor, int other) {
    const auto &box = paths[sensor];
    if (!box.fixedTrigger || !clear[other]) return false;
    const auto &path = paths[other];
    const auto &zone = bodies[sensor], &body = bodies[other];
    // A área de pose inicial já foi amostrada. A caixa está imóvel e não
    // transmite impulso. A forma que a atravessa pode usar o passo inteiro
    // se nenhum contato sólido ou junta tiver comprometido a trajetória.
    if (zone.sensor == initialTrigger && !body.sensor && !path.spinning) return true;
    const bool rotated = zone.rotated(3);
    const bool sphere = body.shape == 1 && !body.sensor && !path.spinning;
    // O registro pertence à trajetória que já ocorreu e permanece no par.
    // Um contato sólido ou uma junta também retiraria a esfera de clear.
    if (sphere && path.trigger == sensor + 1) return true;
    if (rotated && !sphere) return false;
    bool inside = !rotated;
    somnium::queries::Vec center{}, half{};
    for (int k = 0; k < 3; ++k) {
        // O sensor não usa a margem de antecipação dos contatos sólidos.
        // Preserve o caso ambíguo nas bordas, inclusive em coordenadas grandes.
        const float scale = std::max({1.f, std::abs(box.low[k]), std::abs(box.high[k]),
                                      std::abs(path.low[k]), std::abs(path.high[k])});
        const float guard = 4 * contactTolerance + 8 * std::numeric_limits<float>::epsilon() * scale;
        if (path.low[k] > box.high[k] + guard || path.high[k] < box.low[k] - guard) return true;
        inside &= path.low[k] > box.low[k] + guard && path.high[k] < box.high[k] - guard;
        if (rotated) {
            // Remova o raio antes de projetar o intervalo dos centros.
            const double low = path.low[k], high = path.high[k];
            center[k] = .5 * (low + high) - zone.p[k];
            half[k] = std::max(0., .5 * (high - low) - body.radius()) + guard;
        }
    }
    if (rotated) {
        // Sem evento, uma face separadora deve excluir todo o percurso,
        // inclusive o destino corrigido. Na dúvida, conserve os subpassos.
        const auto axes = orientedPair::axes(zone, 3);
        for (int i = 0; i < 3; ++i) {
            double extent = double(zone.half[i]) + body.radius();
            for (int k = 0; k < 3; ++k) extent += std::abs(axes[i][k]) * half[k];
            if (std::abs(orientedPair::dot(axes[i], center)) > extent) return true;
        }
    }
    return inside;
}

void finish(int count, int d) {
    active = false;
    if (std::none_of(clear, clear + count, [](bool value) { return value; })) return;
    constexpr float margin = 2 * contactOffset;
    const auto apart = [](const Path &a, const Path &b, int k) {
        return a.low[k] > b.high[k] + margin || b.low[k] > a.high[k] + margin;
    };
    int separations[3]{};
    // Considere o caminho percorrido e o proposto. Uma barreira fina pode
    // estar no trecho adicional, mesmo sem nenhum contato no trajeto antigo.
    for (int i = 0; i < count; ++i) {
        auto &path = paths[i];
        const auto &b = bodies[i];
        const auto axes = orientedPair::axes(b, d);
        const double radius = path.spinning ? std::hypot(b.half[0], b.half[1], b.half[2]) +
                                              2 * std::hypot(b.lever[0], b.lever[1], b.lever[2]) : 0;
        for (int k = 0; k < d; ++k) {
            if (clear[i]) {
                if (path.spinning) path.destination[k] += b.lever[k];
                const float endpoint = float(path.destination[k]);
                if (!std::isfinite(endpoint)) return;
                path.low[k] = std::min(path.low[k], endpoint);
                path.high[k] = std::max(path.high[k], endpoint);
            }
            double extent = b.radius();
            for (int j = 0; j < d; ++j) extent += std::abs(axes[j][k]) * b.coreHalf(j);
            extent = std::max(extent, radius);
            path.low[k] = float(path.low[k] - extent);
            path.high[k] = float(path.high[k] + extent);
            if (!std::isfinite(path.low[k]) || !std::isfinite(path.high[k])) return;
            if (i && apart(paths[i - 1], path, k)) ++separations[k];
        }
    }
    // A distribuição dos vizinhos só escolhe a ordem da varredura. Filas
    // no mesmo X podem ser separadas em Y ou Z sem testar todos os pares.
    const int axis = int(std::max_element(separations, separations + d) - separations);
    std::sort(order, order + count, [axis](int i, int j) {
        return paths[i].low[axis] < paths[j].low[axis];
    });
    for (int i = 0; i < count; ++i) {
        const int ia = order[i];
        const auto &a = paths[ia];
        for (int j = i + 1; j < count; ++j) {
            const int ib = order[j];
            const auto &b = paths[ib];
            if (b.low[axis] > a.high[axis] + margin) break;
            if ((!clear[ia] && !clear[ib]) || apart(a, b, 0) || apart(a, b, 1) ||
                (d == 3 && apart(a, b, 2)) || !allowed(ia, ib)) continue;
            if (unchangedTrigger(ia, ib) || unchangedTrigger(ib, ia)) continue;
            clear[ia] = clear[ib] = false;
        }
    }
    for (int i = 0; i < count; ++i) {
        if (!clear[i]) continue;
        auto &b = bodies[i];
        for (int k = 0; k < d; ++k) {
            b.v[k] = paths[i].velocity[k];
            b.p[k] = float(paths[i].destination[k]);
        }
    }
}
} // namespace flight

void constrain(int i, int count, int d, float h, bool springPass) {
    auto &a = bodies[i];
    if (a.inverseMass <= 0 || a.joint == 0 || (a.joint != 5 && (a.joint == 4) != springPass) ||
        !(a.target >= 0 && a.target <= count && int(a.target) == a.target))
        return;
    const int other = int(a.target) - 1;
    if (i == other) return;
    Body world{};
    Body &b = other < 0 ? world : bodies[other];
    // As duas pontas podem receber impulso ou correção de pose. Inclua
    // também os extremos intermediários de cada iteração no volume varrido.
    const auto sample = [&] {
        if (!flight::active) return;
        flight::touch(i);
        if (other >= 0) flight::touch(other);
    };
    sample();
    solveJoint(a, b, d, h, springPass);
    sample();
    // Uma dobradiça pode projetar a orientação mesmo com giro final nulo.
    if (flight::active && a.joint == 5) {
        flight::paths[i].spinning = true;
        if (other >= 0 && b.inverseMass > 0) flight::paths[other].spinning = true;
    }
}

// A ordem da varredura pode se inverter entre dois impactos. A chave é
// simétrica e a tabela guarda o índice da primeira ocorrência mais um.
uint16_t pairIds[MaxPairs * 2];
int addPair(int ia, int ib, bool record = true) {
    // Também protege impulsos de iterações posteriores e pares sem vaga.
    // Adie a decisão de uma caixa sensora imóvel até comparar os dois
    // trajetos em finish. O registro do evento continua neste instante.
    if (flight::active) {
        auto &a = flight::paths[ia], &b = flight::paths[ib];
        if (!a.fixedTrigger && !b.fixedTrigger) {
            flight::touch(ia);
            flight::touch(ib);
        } else if (record && pairCount < MaxPairs) {
            // Só o sensor observado libera a travessia. Outro gatilho
            // sem registro continua protegido pela varredura de finish.
            if (a.fixedTrigger) b.observe(ia);
            if (b.fixedTrigger) a.observe(ib);
        }
    }
    const uint32_t key = (uint32_t(std::min(ia, ib)) << 13) | uint32_t(std::max(ia, ib));
    auto i = (key * 2654435761u) >> 16;
    while (pairIds[i]) {
        const int index = pairIds[i] - 1;
        const auto &pair = pairs[index];
        if ((pair[0] == ia && pair[1] == ib) || (pair[0] == ib && pair[1] == ia)) return index;
        i = (i + 1) & (MaxPairs * 2 - 1);
    }
    if (!record) return -1;
    if (pairCount == MaxPairs) {
        overflow = true;
        return -1;
    }
    pairIds[i] = uint16_t(pairCount + 1);
    pairs[pairCount][0] = ia;
    pairs[pairCount][1] = ib;
    contactData[pairCount] = {};
    return pairCount++;
}

// O código 2 no campo sensor pede os eventos da pose inicial do passo.
// Calcule os pares na pose original, preservando filtros, camadas e juntas.
// Os subpassos e o CCD continuam observando o percurso para o solver.
int captureInitialTriggers(int count) {
    sortOnX(count);
    for (int i = 0; i < count; ++i) {
        const int x = order[i];
        const auto &a = bodies[x];
        const float right = a.p[0] + extentX(x) + contactTolerance;
        for (int j = i + 1; j < count; ++j) {
            const int y = order[j];
            if (left(y) > right) break;
            const auto &b = bodies[y];
            if (a.sensor != initialTrigger && b.sensor != initialTrigger) continue;
            Hit hit{};
            if (allowed(x, y) && contact(a, b, 3, hit, 0.f)) addPair(x, y);
        }
    }
    return pairCount;
}

// Compacte só depois de fechar o movimento. A ordem dos contatos sólidos
// e os índices usados pelas iterações anteriores ficam intactos.
void finishInitialTriggers(int initial) {
    int out = initial;
    for (int i = initial; i < pairCount; ++i) {
        const int x = pairs[i][0], y = pairs[i][1];
        if (bodies[x].sensor == initialTrigger || bodies[y].sensor == initialTrigger) continue;
        if (out != i) {
            pairs[out][0] = x;
            pairs[out][1] = y;
            contactData[out] = contactData[i];
        }
        ++out;
    }
    // Um passo sem pares normalmente não precisa limpar a tabela no próximo início.
    if (!out && pairCount) std::fill_n(pairIds, MaxPairs * 2, uint16_t(0));
    pairCount = out;
}

void firstContact(ContactData &out, const Body &a, const Body &b, int dimensions,
                  const Hit &hit, double advanceA, double advanceB) {
    // Ponto médio das superfícies opostas, inclusive em penetração.
    // Em eixos tangenciais, usar o centro da região comum dos núcleos.
    for (int k = 0; k < dimensions; ++k) {
        const double x = a.p[k] + advanceA * a.v[k], y = b.p[k] + advanceB * b.v[k];
        const double u = a.coreHalf(k), v = b.coreHalf(k);
        const float n = hit.normal[k];
        if (hit.oriented) out.point[k] = hit.point[k];
        else if (n == 0)
            out.point[k] = float(.5 * (std::max(x - u, y - v) + std::min(x + u, y + v)));
        else {
            const double faceA = x - std::copysign(u, n) - a.radius() * n;
            const double faceB = y + std::copysign(v, n) + b.radius() * n;
            out.point[k] = float(.5 * (faceA + faceB));
        }
        out.normal[k] = n;
        out.relative[k] = a.v[k] - b.v[k];
    }
    out.separation = -hit.depth;
    out.valid = 1;
}

// Os códigos são estáveis na API, mas a ordem de mínimo e produto muda em 2D.
float materialMode(float a, float b, int dimensions) {
    if (a == b) return a;
    if (a == 4 || b == 4) return 4;
    if ((a == 2 && b == 3) || (a == 3 && b == 2)) return dimensions == 2 ? 2 : 3;
    if (a == 2 || b == 2) return 2;
    if (a == 3 || b == 3) return 3;
    return std::max(a, b);
}
// A regra explícita com maior prioridade vence. Sem regra, o máximo
// reproduz o comportamento das versões anteriores da Somnium.
float combine(float a, float b, float policy) {
    if (policy == 1) return .5f * (a + b);
    if (policy == 2) return std::min(a, b);
    if (policy == 3) return a * b;
    if (policy == 5) return std::sqrt(a * b);
    return std::max(a, b);
}
float normalMobility(const Body &a, const Body &b, int d, const Hit &hit) {
    using namespace impact;
    const Vec n = read(hit.normal);
    return float(mobility(a, arm(a, hit, d), n, d) + mobility(b, arm(b, hit, d), n, d));
}
void solveContact(Body &a, Body &b, int dimensions, const Hit &hit, ContactData *out,
                  float sign, double advanceA, double advanceB, float closingAllowance, float skin,
                  bool singlePoint = false) {
    using namespace impact;
    Hit witness = hit;
    if (!hit.oriented || (out && !out->valid)) {
        ContactData current{};
        firstContact(current, a, b, dimensions, hit, advanceA, advanceB);
        if (!hit.oriented) std::copy_n(current.point, 3, witness.point);
        if (out && !out->valid) {
            *out = current;
            out->separation -= skin;
        }
    }
    const Vec n = read(hit.normal);
    const Vec ra = arm(a, witness, dimensions, advanceA), rb = arm(b, witness, dimensions, advanceB);
    const Vec correction = platformCorrection(a, b, ra, rb, n, dimensions);
    auto relative = [&] { return relativeVelocity(a, b, ra, rb, correction); };
    auto effective = [&](const Vec &axis) {
        return mobility(a, ra, axis, dimensions) + mobility(b, rb, axis, dimensions);
    };
    auto push = [&](const Vec &axis, double amount) {
        const Vec impulse = addScaled({}, axis, amount);
        apply(a, ra, impulse, dimensions);
        apply(b, rb, addScaled({}, impulse, -1), dimensions);
        if (out) for (int k = 0; k < dimensions; ++k) out->impulse[k] += float(sign * impulse[k]);
    };
    const double mass = effective(n);
    if (mass <= 1e-9) return;
    // Separe a correção geométrica do impulso. Uma sobreposição inicial
    // sem velocidade não deve injetar energia no corpo.
    double linear = 0;
    for (int k = 0; k < dimensions; ++k)
        linear += (a.mobility(k) + b.mobility(k)) * n[k] * n[k];
    if (hit.depth > 0 && linear > 1e-9) {
        // Divida a separação de cada eixo entre os corpos que podem ceder
        // nele. Renormalizar a normal após as travas faria uma penetração
        // mínima num piso quase horizontal virar um salto lateral enorme.
        for (int k = 0; k < dimensions; ++k) {
            const double ma = a.mobility(k), mb = b.mobility(k);
            if (ma + mb == 0) continue;
            const double move = n[k] * hit.depth / (a.locks || b.locks ? ma + mb : linear);
            a.p[k] += float(move * ma);
            b.p[k] -= float(move * mb);
        }
    }
    const Vec incident = relative();
    const double approach = dot(incident, n);
    if (hit.depth >= -.00001f || approach < -closingAllowance) {
        if (n[1] > .65) a.ground = 1;
        if (n[1] < -.65) b.ground = 1;
    }
    const float frictionMode = materialMode(a.frictionCombine, b.frictionCombine, dimensions);
    const double mu = combine(a.friction, b.friction, frictionMode);
    const double grip = combine(float(a.grip()), float(b.grip()), frictionMode);
    const double bounce = combine(a.bounce, b.bounce, materialMode(a.bounceCombine, b.bounceCombine, dimensions));
    // Quando o impulso pelo centro não gera torque livre, a solução
    // simétrica em um ponto evita introduzir giro por erro iterativo.
    const bool central = mass - linear <= 1e-14 * mass && !angularSpeed(a) && !angularSpeed(b) &&
        ((!mu && !grip) || dot(incident, incident) - approach * approach < 1e-14);
    if (!singlePoint && !central && patch::solve(a, b, n, dimensions, advanceA, advanceB, bounce, mu, grip, out, sign)) return;
    if (approach >= -closingAllowance) return;
    const double restitution = -approach < bounceThreshold
        ? 0. : bounce;
    const double impulse = (-approach * (1. + restitution) - closingAllowance) / mass;
    if (out) out->normalImpulse += float(impulse);
    push(n, impulse);

    // O atrito se opõe ao deslizamento no ponto, inclusive durante rolamento.
    if (mu <= 0 && grip <= 0) return;
    const auto v = relative();
    Vec tangent = addScaled(v, n, -dot(v, n));
    if (dimensions == 2) tangent[2] = 0;
    const double slip = std::sqrt(dot(tangent, tangent));
    if (slip <= 1e-7) return;
    tangent = addScaled({}, tangent, 1 / slip);
    const double dragMass = effective(tangent);
    if (dragMass <= 1e-9) return;
    const double stop = slip / dragMass;
    const double amount = stop <= grip * impulse ? stop : std::min(stop, mu * impulse);
    if (out && dimensions == 2)
        out->tangentImpulse += float(amount * (n[1] * tangent[0] - n[0] * tangent[1]));
    push(tangent, -amount);
}

void resolve(int ia, int ib, int dimensions, const Hit &hit, bool record,
             double advanceA = 0, double advanceB = 0, float closingAllowance = 0,
             float skin = 0) {
    Body &a = bodies[ia], &b = bodies[ib];
    const int index = addPair(ia, ib, record);
    if (a.sensor || b.sensor) return;
    ContactData *out = index >= 0 ? &contactData[index] : nullptr;
    const float sign = out && pairs[index][0] != ia ? -1.f : 1.f;
    solveContact(a, b, dimensions, hit, out, sign, advanceA, advanceB, closingAllowance, skin);
}
#include "physics-support.hpp"
#include "physics-adhesion.hpp"
// Contato discreto esfera/caixa. A distância e as testemunhas pertencem à
// pose no começo do subpasso. Sensores, CCD e materiais com restituição
// usam o instante de impacto para não antecipar um evento ou quique.
namespace face2D { bool handled(int i, int j); }
bool discreteRoundBox(const Body &a, const Body &b) {
    return !a.continuous && !b.continuous && !a.sensor && !b.sensor && !a.bounce && !b.bounce &&
           ((a.shape == 1 && b.shape == 0) || (a.shape == 0 && b.shape == 1));
}
void predictContacts(int count, int d, float h, const somnium::queries::Vec &gravity, adhesion::Supports *supports) {
    const float margin = d == 2 ? contactOffset : 2 * contactOffset;
    sortOnX(count);
    for (int i = 0; i < count; ++i) {
        const int ia = order[i];
        const Body &a = bodies[ia];
        for (int j = i + 1; j < count; ++j) {
            const int ib = order[j];
            const Body &b = bodies[ib];
            if (left(ib) > a.p[0] + extentX(ia) + margin) break;
            if (supports && !a.shape && !b.shape && (a.spin.locks == 7 || b.spin.locks == 7))
                adhesion::predict(ia, ib, gravity, h, margin, *supports);
            Hit hit{};
            if (d == 3 && (support::pair(a,b) || support::pair(b,a))) {
                const int moving = a.inverseMass ? ia : ib;
                const int base = a.inverseMass ? ib : ia;
                if (allowed(moving, base) && contact(bodies[moving], bodies[base], 3, hit, margin))
                    support::solve(moving, base, hit, h);
                continue;
            }
            if (d == 2 && face2D::handled(ia, ib)) continue;
            if (!discreteRoundBox(a, b) || !allowed(ia, ib) || !contact(a, b, d, hit, margin)) continue;
            const Body &sphere = a.shape == 1 ? a : b;
            const float gap = -hit.depth;
            const float separation = d == 2 ? gap - contactOffset : gap;
            const float arm = sphere.radius() + (d == 2 ? separation * .5f : gap);
            hit.oriented = true;
            for (int k = 0; k < d; ++k)
                hit.point[k] = sphere.p[k] - (a.shape == 1 ? arm : -arm) * hit.normal[k];
            if (supports && sphere.inverseMass > 0 && sphere.spin.locks == 7 &&
                adhesion::predict(ia, ib, gravity, h, margin, *supports, &hit)) continue;
            // Em 3D apenas a fração da velocidade que consumiria mais de
            // 80% da folga neste passo precisa ser contida (varredura de dt).
            const float allowance = d == 3 && gap > 0 ? .8f * gap / h : 0;
            resolve(ia, ib, d, hit, true, 0, 0, allowance, d == 2 ? contactOffset : 0);
        }
    }
}
void collide(int ia, int ib, int dimensions, bool record, float h, const adhesion::Supports *supports) {
    Hit hit{};
    if (dimensions == 2 && face2D::handled(ia, ib)) return;
    if (!allowed(ia, ib) || !contact(bodies[ia], bodies[ib], dimensions, hit)) return;
    // A sustentação já foi aplicada. Sem penetração, o arredondamento
    // do impulso normal não deve disparar uma segunda reação. Uma batida
    // posterior de outro corpo ainda pode exigir uma nova resposta.
    if (supports && hit.depth <= 0 && supports->held(ia, ib)) {
        if (hit.depth < 0) return;
        double vn = 0;
        for (int k = 0; k < 3; ++k) vn += (bodies[ia].v[k] - bodies[ib].v[k]) * hit.normal[k];
        if (std::abs(vn) <= std::numeric_limits<float>::epsilon()) return;
    }
    const auto &a = bodies[ia], &b = bodies[ib];
    if (dimensions == 3 && h > 0 && (support::pair(a,b) || support::pair(b,a))) {
        const Body &base = a.inverseMass ? b : a;
        const Body &moving = a.inverseMass ? a : b;
        if (support::onFace(base, impact::read(hit.normal)) &&
            hit.depth < *std::min_element(moving.half, moving.half + 3)) return;
    }
    // A esfera discreta já recebeu o impulso na pose inicial. Repeti-lo na
    // face que o próprio impacto acabou de girar aplica torque duas vezes.
    // Preserve a via de segurança para travessias rápidas e para juntas.
    if (h > 0 && !a.joint && !b.joint && discreteRoundBox(a, b)) {
        float speed2 = 0;
        for (int k = 0; k < dimensions; ++k) {
            const float dv = a.v[k] - b.v[k];
            speed2 += dv * dv;
        }
        const float radius = a.radius() + b.radius();
        if (speed2 * h * h < radius * radius) return;
    }
    resolve(ia, ib, dimensions, hit, record);
}

#include "physics-continuous.hpp"
#include "physics-face2d.hpp"
// A malha de terreno seleciona seu plano de apoio no World após a integração.
// Responda na mesma pose, sem aplicar novamente a gravidade ou o amortecimento.
int lastSpatialCount;
// Pose interpolada no primeiro toque do terreno. A resposta sobrescreve
// somente as duas velocidades, sem alterar as outras linhas do lote.
// [17] componente vertical da normal e [18] atrito estático combinado.
double surfaceMotion[19];
} // namespace

// Navegação em grade, quatro vizinhos. O chamador infla obstáculos pelo raio do agente.
namespace {
constexpr int MaxCells = 256 * 256;
uint8_t blocked[MaxCells];
int parent[MaxCells], pending[MaxCells];
} // namespace

extern "C" {
void *surface_buffer() {
    return surfaceMotion;
}
int surface_impact(int index, double nx, double nz, double bounce, double friction, double threshold) {
    using namespace impact;
    if (index < 0 || index >= lastSpatialCount || !std::isfinite(nx) || !std::isfinite(nz) ||
        !(bounce >= 0 && bounce <= 1) || !(friction >= 0 && friction <= 16) ||
        !(threshold >= 0) || !std::isfinite(threshold)) return 0;
    Body body = bodies[index], plane{};
    if (!body.inverseMass || body.sensor) return 0;
    for (double x : surfaceMotion) if (!std::isfinite(x)) return 0;
    const bool atEdge = surfaceMotion[16] != 0;
    for (int k = 0; k < 3; ++k) {
        body.v[k] = float(surfaceMotion[k]);
        body.spin.velocity[k] = surfaceMotion[3+k];
        body.lever[k] = surfaceMotion[10+k];
    }
    for (int k = 0; k < 4; ++k) body.rotation[k] = float(surfaceMotion[6+k]);
    const double ny = surfaceMotion[17];
    const double length = std::hypot(nx, ny, nz);
    if (!(length > 0) || !std::isfinite(length) || surfaceMotion[18] < 0 || surfaceMotion[18] > 16) return 0;
    const Vec n{nx / length, ny / length, nz / length};
    const auto frame = orientedPair::axes(body, 3);
    Vec radius = addScaled({}, n, body.radius());
    for (int k = 0; k < 3; ++k) {
        const double v = dot(frame[k], n);
        if (std::abs(v) > 1e-12)
            radius = addScaled(radius, frame[k], std::copysign(body.coreHalf(k), v));
    }
    // A face superior do apoio cobre toda a projeção do volume. O eixo Y
    // da face vira a normal do triângulo, no referencial local do impacto.
    const double span = std::hypot(body.half[0], body.half[1], body.half[2]);
    Hit hit{};
    hit.oriented = true;
    for (int k = 0; k < 3; ++k) {
        body.p[k] = 0;
        plane.half[k] = float(span);
        plane.p[k] = float(-n[k] * (dot(radius, n) + span));
        hit.normal[k] = float(n[k]);
        hit.point[k] = float(atEdge ? surfaceMotion[13+k] : -radius[k]);
    }
    // Rotação +Y → normal. No teto o eixo do arco curto é indeterminado.
    const double len = std::hypot(n[2], n[0], 1 + n[1]);
    if (len < 1e-12) plane.rotation[0] = 1;
    else {
        plane.rotation[0] = float(n[2] / len);
        plane.rotation[2] = float(-n[0] / len);
        plane.rotation[3] = float((1 + n[1]) / len);
    }
    body.bounce = plane.bounce = float(bounce);
    body.friction = plane.friction = float(friction);
    body.staticFriction = plane.staticFriction = surfaceMotion[18];
    body.bounceCombine = body.frictionCombine = 0;
    const float previous = bounceThreshold;
    bounceThreshold = float(threshold);
    solveContact(body, plane, 3, hit, nullptr, 1, 0, 0, 0, 0, atEdge);
    bounceThreshold = previous;
    std::copy_n(body.v, 3, surfaceMotion);
    std::copy_n(body.spin.velocity, 3, surfaceMotion + 3);
    return 1;
}
int body_stride() {
    return sizeof(Body) / sizeof(float);
}
void *body_buffer() {
    return bodies;
}
void *filter_buffer() {
    return filters::input;
}
int filter_capacity() {
    return sizeof(filters::input) / sizeof(uint32_t);
}
void *pair_buffer() {
    return pairs;
}
void *contact_buffer() {
    return contactData;
}
void *physics_settings_buffer() {
    return &physicsInput;
}
int physics_settings_size() {
    return sizeof(PhysicsSettings) / sizeof(float);
}
void *grid_buffer() {
    return blocked;
}
int pair_overflow() {
    return overflow;
}
// O incremento das forças já faz parte de v. Em 3D, gravidade, arrasto e
// limite vetorial pertencem ao passo inteiro, antes da divisão em contatos.
static bool prepareLinear3D(Body &b, float dt, float gx, float gy, float gz, float (&velocity)[3]) {
    if (b.inverseMass <= 0) return false;
    const float g[] = {gx, gy, gz};
    const float damping = std::max(0.f, 1.f - dt * b.drag);
    double square = 0;
    for (int k = 0; k < 3; ++k) {
        // O freio total produz +0 mesmo ao parar um eixo de velocidade negativa.
        velocity[k] = b.frozen(k) || damping == 0 ? 0.f : (b.v[k] + dt * g[k] * b.gravity) * damping;
        square += double(velocity[k]) * velocity[k];
    }
    // Kernel.pack reutiliza a saída de apoio como entrada negativa. +0 e
    // 1 são saídas antigas, sem limite informado. -0 representa limite nulo.
    const double limit = std::signbit(b.ground) ? -b.ground : std::numeric_limits<double>::infinity();
    const bool capped = square > limit * limit;
    // Preserve a integração por subpasso dos contatos sem arrasto nem corte.
    if (!capped && b.drag <= 0) return false;
    if (capped) {
        const double ratio = limit / std::sqrt(square);
        for (auto &v : velocity) v = float(v * ratio);
    }
    std::copy_n(velocity, 3, b.v);
    return true;
}

// Na integração por alvo, integre uma vez por passo externo, mesmo ao voltar
// para baixo do limite. Subpassos de contato só subdividem o deslocamento.
static bool prepareLinear2D(Body &b, double dt, float gx, float gy, float limit) {
    if (!(dt > 0 && limit > 0)) return false;
    const float h = float(dt);
    const float scale = b.inverseMass > 0 ? b.gravity : 0.f;
    // Aceleração escalada e fator de amortecimento são arredondados separadamente.
    const float damping = b.inverseMass > 0 && b.drag > 0 ? 1.f / (1.f + h * b.drag) : 1.f;
    const double x = b.frozen(0) ? 0 : (b.v[0] + h * (gx * scale)) * damping;
    const double y = b.frozen(1) ? 0 : (b.v[1] + h * (gy * scale)) * damping;
    // O teto é uma distância. Calcule o comprimento da translação já arredondada.
    const float dx = h * float(x), dy = h * float(y);
    const float distance2 = dx * dx + dy * dy;
    double ratio = 1.;
    // A API 2D fornece um passo float. Preserve a precisão extra de um passo nativo double.
    if (dt == h && std::isfinite(distance2)) {
        if (distance2 > limit * limit) ratio = limit / std::sqrt(distance2);
    } else {
        // O quadrado de uma translação finita pode exceder o intervalo de float.
        const double square = (x * x + y * y) * dt * dt;
        if (square > double(limit) * limit) ratio = limit / std::sqrt(square);
    }
    b.v[0] = float(x * ratio);
    b.v[1] = float(y * ratio);
    return true;
}

int physics(int count, int dimensions, double dt, float gravity) {
    lastSpatialCount = 0;
    const auto settings = physicsInput;
    physicsInput = {};
    if (count < 0 || count > Capacity || dimensions < 2 || dimensions > 3 || !(dt >= 0 && dt <= 0.1f))
        return -1;
    if (!filters::begin(count)) return -1;
    bounceThreshold = std::isfinite(settings.threshold) && settings.threshold > 0 ? settings.threshold : 0.f;
    const float gx = std::isfinite(settings.gravityX) ? settings.gravityX : 0.f;
    const float gz = dimensions == 3 && std::isfinite(settings.gravityZ) ? settings.gravityZ : 0.f;
    if (settings.overrideY == 1 && std::isfinite(settings.gravityY)) gravity = settings.gravityY;
    if (pairCount) std::fill_n(pairIds, MaxPairs * 2, uint16_t(0));
    pairCount = 0;
    overflow = false;
    bool continuousStep = false, hasSphere = false, hasBox = false, sequential = false;
    bool initialTriggers = false;
    float speed = 0, width = 1.f;
    bool joints = false, hinges = false;
    bool prepared[Capacity];
    const bool planar = dimensions == 2 && settings.maxTranslation2D > 0 && dt > 0;
    face2D::active = false;
    for (int i = 0; i < count; i++) {
        order[i] = i;
        auto &b = bodies[i];
        if (!(b.staticFriction >= -1 && b.staticFriction <= 4)) return -1;
        if (b.joint == 5) {
            for (float x : b.hinge) if (!std::isfinite(x)) return -1;
            hinges = true;
        }
        if (!somnium::angular::valid(b.spin, dimensions == 2)) return -1;
        for (int k = 0; k < 3; ++k)
            if (!std::isfinite(b.lever[k]) || !std::isfinite(b.invInertia[k]) || b.invInertia[k] < 0)
                return -1;
        for (double q : b.principal) if (!std::isfinite(q)) return -1;
        for (double passes : {b.positionIterations, b.velocityIterations})
            if (!(passes >= 0 && passes <= 32) || passes != std::trunc(passes)) return -1;
        if (dt > 0) {
            if (b.spin.limit == -1 && dimensions == 2) b.spin.limit = 2 * std::numbers::pi / dt;
            somnium::angular::prepare(b.spin, dimensions, dt, planar && dt == float(dt));
            std::fill_n(b.spin.delta, 3, 0.);
        }
        extentsX[i] = orientedPair::extentX(b, dimensions);
        if (dimensions == 3) adhesion::Supports::remember(i);
        prepared[i] = dimensions == 3
            ? prepareLinear3D(b, float(dt), gx, gravity, gz, flight::paths[i].velocity)
            : prepareLinear2D(b, dt, gx, gravity, settings.maxTranslation2D);
        if (!planar || (b.ground != face2D::moveInput && b.ground != face2D::fixedInput)) b.ground = 0;
        initialTriggers |= dimensions == 3 && b.sensor == initialTrigger;
        continuousStep |= b.continuous != 0;
        hasSphere |= b.shape == 1;
        hasBox |= b.shape == 0;
        sequential |= b.positionIterations > 0;
        joints |= b.joint != 0;
        for (int k = 0; k < dimensions; k++) {
            width = std::min(width, b.half[k]);
            speed = std::max(speed, std::abs(b.v[k]));
        }
    }
    const int initialCount = initialTriggers ? captureInitialTriggers(count) : 0;
    // Um corpo 2D livre já recebeu a velocidade do passo completo. Sem par
    // ou junta, dividir a translação só acumularia arredondamentos na posição.
    const bool single2D = dimensions == 2 && count == 1 && !joints && !continuousStep && prepared[0];
    int steps = 1;
    while (!single2D && steps < 12 && speed * dt > std::max(.02f, width) * steps)
        ++steps;
    if (steps > 1 && dimensions == 3 && sequential && !continuousStep && !joints &&
        adhesion::settled(count, dt, gx, gravity, gz)) steps = 1;
    bool swept2D = false;
    if (planar) {
        if (hasSphere && hasBox) swept2D = face2D::begin(count, float(dt), steps);
        continuousStep |= swept2D;
        if (steps > 1 && !continuousStep && !joints && face2D::settled(count)) steps = 1;
        for (int i = 0; i < count; ++i)
            if (bodies[i].ground < 0) bodies[i].ground = 0;
    }
    // O CCD segue todos os subpassos. Impactos e sensores passam por
    // addPair, e cada junta protege seus dois corpos em constrain.
    const bool linear = dt > 0 && (dimensions == 3 || settings.maxTranslation2D > 0);
    const bool wholeStep = linear && steps == 1 && !continuousStep && !joints;
    flight::active = linear && !wholeStep && flight::begin(count, dimensions, prepared, dt);
    const double interval = dt / steps;
    patch::interval = interval;
    const float h = float(interval);
    adhesion::Supports contacts;
    auto *supports = dimensions == 3 && sequential && hasBox && h > 0 ? &contacts : nullptr;
    if (supports) supports->whole = wholeStep;
    for (int s = 0; s < steps; s++) {
        for (int i = 0; i < count; i++) {
            auto &b = bodies[i];
            if (s && supports) supports->remember(i);
            if (!prepared[i] && b.inverseMass > 0) {
                // A quantidade de subpassos depende também de corpos distantes.
                // Integre o arrasto 2D uma vez, sem reaplicá-lo aos impulsos.
                const bool damped = dimensions == 2 && b.drag > 0;
                const float duration = damped ? float(dt) : h;
                if (gx != 0) b.v[0] += duration * gx * b.gravity;
                b.v[1] += duration * gravity * b.gravity;
                if (gz != 0) b.v[2] += duration * gz * b.gravity;
                if (damped) {
                    const float divisor = 1 + duration * b.drag;
                    b.v[0] /= divisor;
                    b.v[1] /= divisor;
                    prepared[i] = true;
                }
            }
            for (int k = 0; k < dimensions; k++)
                if (b.frozen(k)) b.v[k] = 0;
        }
        if (joints)
            for (int i = 0; i < count; ++i) constrain(i, count, dimensions, h, true);
        if (supports) supports->begin(count, joints);
        if ((hasSphere || sequential) && hasBox && h > 0)
            predictContacts(count, dimensions, h, {gx, gravity, gz}, supports);
        if (continuousStep && h > 0)
            ccd::integrate(count, dimensions, interval);
        else
            for (int i = 0; i < count; ++i) {
                if (supports && supports->translate(i, h)) continue;
                moveBody(bodies[i], dimensions, interval, wholeStep);
            }
        for (int i = 0; i < count; ++i)
            extentsX[i] = orientedPair::extentX(bodies[i], dimensions);
        for (int iteration = 0; iteration < (joints ? 6 : 3); iteration++) {
            if (joints)
                for (int i = 0; i < count; ++i) constrain(i, count, dimensions, h, false);
            if (hinges)
                for (int i = 0; i < count; ++i) extentsX[i] = orientedPair::extentX(bodies[i], dimensions);
            sortOnX(count);
            const int start = hasSphere ? firstCandidate(count, dimensions) : 0;
            for (int i = start; i < count; i++) {
                auto &a = bodies[order[i]];
                for (int j = i + 1; j < count; j++) {
                    if (left(order[j]) > a.p[0] + extentX(order[i]) + contactTolerance)
                        break;
                    const auto &b = bodies[order[j]];
                    if (a.shape == 1 && b.shape == 1 &&
                        separatedYZ(a.p[1] - b.p[1], a.p[2] - b.p[2], a.half[0] + b.half[0], dimensions))
                        continue;
                    collide(order[i], order[j], dimensions, iteration == 0, h, supports);
                }
            }
        }
        if (flight::active)
            for (int i = 0; i < count; ++i) flight::paths[i].sample(bodies[i]);
    }
    if (swept2D) face2D::restore(count);
    if (flight::active) flight::finish(count, dimensions);
    if (initialTriggers) finishInitialTriggers(initialCount);
    bounceThreshold = 0;
    if (dimensions == 3) lastSpatialCount = count;
    return pairCount;
}

int route(int w, int h, int from, int to) {
    if (w < 1 || h < 1 || w > 256 || h > 256 || from < 0 || to < 0 || from >= w * h || to >= w * h)
        return -1;
    if (from == to)
        return from;
    std::fill_n(parent, w * h, -1);
    parent[from] = from;
    int end = 1;
    pending[0] = from;
    for (int i = 0; i < end; i++) {
        int cell = pending[i], x = cell % w;
        int next[] = {cell - w, x + 1 < w ? cell + 1 : -1, cell + w, x ? cell - 1 : -1};
        for (int dest : next) {
            if (dest < 0 || dest >= w * h || blocked[dest] || parent[dest] != -1)
                continue;
            parent[dest] = cell;
            if (dest == to) {
                while (parent[dest] != from)
                    dest = parent[dest];
                return dest;
            }
            pending[end++] = dest;
        }
    }
    return -1;
}
}
