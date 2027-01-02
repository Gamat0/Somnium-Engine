#include <bit>
#include <cassert>
#include <cmath>
#include <cstdio>
#include <limits>
#include <vector>
#include "physics.cpp"
#include "simulation.cpp"
#include "animation.cpp"

namespace sim = simulation;
static std::vector<int> phases;
static double currentFrame;
extern "C" int simulation_phase(int phase, double frame, double time, int contacts) {
    phases.push_back(phase);
    currentFrame = frame;
    assert(time == frame * sim::Step);
    if (phase == sim::Pack) {
        bodies[0] = Body{{}, {.5, .5, .5}, {6, 0, 0}, 1, 0, 0, 0, 1, 1, 0, 0};
        bodies[1] = Body{{}, {.5, .5, .5}, {}, 0, 0, 0, 1, 1, 1, 0, 0};
        return 2;
    }
    if (phase == sim::Contacts) {
        assert(contacts == 1);
        assert(std::abs(bodies[0].p[0] - .1f) < 1e-6f);
    }
    return 0;
}

static void testSimulation() {
    assert(sim::step_seconds() == 1.0 / 60);
    assert(sim::clock_advance(.001, std::numeric_limits<double>::quiet_NaN()) == 0);
    assert(sim::clock_remainder() == .001);
    assert(sim::clock_advance(0, -1) == 0);
    assert(sim::clock_advance(0, sim::Step / 2) == 0);
    assert(sim::clock_advance(sim::clock_remainder(), sim::Step / 2) == 1);
    assert(sim::clock_advance(0, 10.5 * sim::Step) == 8);
    assert(sim::clock_dropped() == 2);
    assert(std::abs(sim::clock_remainder() - sim::Step / 2) < 1e-12);

    sim::simulate(0, 1, 20, 2, 0);
    assert(phases.empty());
    sim::simulate(1, 1, 20, 2, 0);
    assert(phases == std::vector<int>{sim::Transition} && currentFrame == 20);
    phases.clear();
    sim::simulate(1, 0, 20, 2, 0);
    const std::vector<int> expected = {
        sim::Begin, sim::Input, sim::Controllers, sim::Scripts, sim::Update, sim::Navigation, sim::Pack,
        sim::Contacts, sim::Score, sim::Late, sim::Cleanup, sim::Camera, sim::Transition};
    assert(phases == expected && currentFrame == 21);

    auto &m = sim::motion;
    m = {};
    sim::control(sim::Top, 1, 0, 1, 6, 9, 1, 1, 0, 0);
    assert(std::abs(std::hypot(m.position[0], m.position[1]) - .1) < 1e-12);
    assert(std::abs(m.rotation[2] + 45) < 1e-12);
    m = {};
    m.velocity[1] = -2;
    sim::control(sim::Platform, 1, 1, 0, 6, 9, 1, 1, 0, 0);
    assert(m.velocity[0] == 6 && m.velocity[1] == -2 && m.position[0] == 0);
    sim::control(sim::Platform, 1, 1, 0, 6, 9, 0, 1, 0, 1);
    assert(m.velocity[1] == 9);
    sim::control(sim::Fly, 2, 1, 0, 6, 9, 0, 1, -1, 1);
    assert(m.velocity[1] == -6 && m.velocity[2] == -6);
    m = {};
    sim::camera_look(90, -130, 1, 0, 0);
    assert(m.rotation[0] == 88 && m.rotation[1] == -90);
    sim::control(sim::First, 2, 1, 1, 6, 9, 0, 1, 0, 0);
    assert(std::abs(m.velocity[0] - 6) < 1e-12);
    sim::camera_first(1.5);
    assert(m.position[1] == 1.5 && m.rotation[2] == 0);
    sim::camera_follow(0, 1, 2, 3, 1, -1, 1);
    assert(m.position[0] == 2 && m.position[1] == 1 && m.position[2] == 4);
    sim::camera_follow(10, 0, 0, 0, 0, 0, 0);
    assert(std::abs(m.position[1] - std::exp(-10 * sim::Step)) < 1e-12);

    assert(sim::agent_plan(1, 0, 2, 10, 1) == 1);
    assert(sim::agent_plan(7, 1, 2, 10, 1) == 0);
    assert(sim::agent_plan(8, 1, 11, 10, 1) == -1);
    assert(sim::agent_plan(8, 1, 1, 10, 1) == -1);
    m = {};
    sim::agent_steer(2, 1, 7, 1, 5, 3, 4);
    assert(m.velocity[0] == 3 && m.velocity[2] == 4);
    sim::agent_steer(2, 1, .5, 1, 5, 3, 4);
    assert(m.velocity[0] == 0 && m.velocity[2] == 0);
}

static void testAnimation() {
    using namespace animation;
    keys[0] = {1, 4, 0, Linear};
    keys[1] = {0, 0, 0, Smooth};
    keys[2] = {0, 1, 1, Step};
    keys[3] = {1, 2, 1, Linear};
    assert(animation_sample(0, 4, .25, 1, 0, 1) == 3);
    assert(result.values[0] == .625 && result.values[1] == 1);
    assert(animation_sample(0, 4, 1., 1, 0, 1) == 3);
    assert(!result.ended && result.values[0] == 4 && result.values[1] == 2);
    assert(animation_sample(0, 4, 2., 1, 0, 1) == 3);
    assert(result.ended && result.time == 0 && result.values[0] == 0);
    assert(animation_sample(0, 4, 3.75, 1, 1, 1) == 3);
    assert(result.reverse && !result.ended && result.values[0] == .625);
    assert(animation_sample(1, animation::Capacity, .25, 1, 0, 0) == -1);
    assert(animation_sample(-1, 0, .25, 1, 0, 0) == -1);
    assert(animation_sample(0, 0, 1., 1, 0, 0) == 0 && result.ended);
}

static void testDampedMotion2D() {
    constexpr float dt = .025f;
    for (int count : {1, 2}) {
        auto &a = bodies[0];
        auto &b = bodies[1];
        a = Body{{0,0,0}, {.5f,.5f,.5f}, {5,-2,0}, 1,0,1.5f,0,1,1,0,0};
        b = Body{{50,50,0}, {.05f,.05f,.05f}, {120,-160,0}, 1,0,0,0,1,1,0,0};
        a.drag = 8;
        b.drag = 40;
        physicsInput.gravityX = 4;
        const int contacts = physics(count, 2, dt, -10);
        assert(contacts == 0);
        const float vx = (5 + dt * 4 * a.gravity) / (1 + dt * a.drag);
        const float vy = (-2 - dt * 10 * a.gravity) / (1 + dt * a.drag);
        assert(std::abs(a.v[0] - vx) < 1e-5f && std::abs(a.v[1] - vy) < 1e-5f);
        assert(std::abs(a.p[0] - dt * vx) < 1e-6f && std::abs(a.p[1] - dt * vy) < 1e-6f);
        if (count == 2) {
            assert(std::abs(b.v[0] - 60) < 1e-5f && std::abs(b.v[1] + 80) < 1e-5f);
            assert(std::abs(b.p[0] - 51.5f) < 5e-5f && std::abs(b.p[1] - 48) < 5e-5f);
        }
    }
}

static void testDynamics() {
    testDampedMotion2D();
    assert(body_stride() == 110);
    constexpr float h = 1.f/60.f;
    auto &a = bodies[0];
    auto &b = bodies[1];
    auto clear = [&]() {
        a = Body{{0,2,0}, {.5,.5,.5}, {0,0,0}, 1,0,1,0,1,1,0,0};
        b = Body{{0,0,0}, {.5,.5,.5}, {0,0,0}, 1,0,1,0,1,1,0,0};
    };
    for(int d : {2,3}) {
        clear();
        a.v[0] = 7;
        a.locks = 1;
        for(int i=0;i<120;++i) physics(1,d,h,-10);
        assert(a.p[0]==0 && a.v[0]==0 && a.v[1]<-19);
        clear();
        a.drag = 30;
        a.v[0] = 12;
        physics(1,d,h,0);
        assert(std::abs(a.v[0] - (d == 2 ? 8.f : 6.f)) < 1e-5f);
        assert(std::abs(a.p[0] - a.v[0] * h) < 1e-6f);
        clear();
        a.drag = 120;
        a.v[1] = 9;
        physics(1, d, h, -60);
        assert(std::abs(a.v[1] - (d == 2 ? 8.f / 3 : 0.f)) < 1e-5f);
        clear();
        a.p[1] = 1;
        a.v[0] = 3;
        a.friction = .65f;
        b.inverseMass = 0;
        b.half[0] = 20;
        for(int i=0;i<60;++i) physics(2,d,h,-10);
        assert(a.ground && std::abs(a.v[0])<1e-5 && a.p[0]>.6 && a.p[0]<.8);
        clear();
        a.joint=1;
        a.anchor[0] = -3;
        a.anchor[1] = 6;
        physics(1,d,h,-10);
        assert(a.p[0]==-3 && a.p[1]==6 && a.v[1]==0);
        clear();
        a.joint=2;
        a.distance=2;
        a.v[0]=2;
        for(int i=0;i<600;++i){
            physics(1,d,h,-10);
            assert(std::abs(std::hypot(a.p[0],a.p[1])-2)<1e-5);
        }
        clear();
        a.joint=3;
        a.distance=3;
        physics(1,d,h,0);
        assert(a.p[1]==2);
        for(int i=0;i<90;++i) physics(1,d,h,-10);
        assert(std::abs(a.p[1]+3)<1e-5 && std::abs(a.v[1])<1e-5);
        clear();
        a.joint=4;
        a.distance=.75f;
        a.stiffness=200;
        a.damper=30;
        for(int i=0;i<180;++i) physics(1,d,h,0);
        assert(std::abs(a.p[1]-.75f)<1e-4 && std::abs(a.v[1])<1e-4);
        clear();
        a.joint=2;
        a.target=2;
        a.distance=.25f;
        a.v[1]=-1;
        b.v[1]=3;
        b.inverseMass=.5f;
        assert(!physics(2,d,h,0));
        assert(std::abs(a.p[1]-b.p[1]-.25f)<1e-5);
        assert(std::abs(a.v[1]-b.v[1])<1e-5 && std::abs(a.v[1]+2*b.v[1]-5)<1e-5);
        a.connected=1;
        b.sensor=1;
        assert(physics(2,d,h,0)>0);
        clear();
        a.joint=2;
        a.target=999;
        physics(2,d,h,0);
        assert(a.p[1]==2);
    }
}

static void testContactBuffer() {
    auto &a = bodies[0], &b = bodies[1];
    auto *data = static_cast<float *>(contact_buffer());
    auto near = [](float x, float y) { assert(std::abs(x - y) < 1e-5f); };
    for (int d : {2, 3}) {
        // A é o piso. Centro da região comum em X e meio da penetração em Y.
        a = Body{{}, {3, .5f, 1}, {}, 0, 0, 0, 0, 1, 1, 0, 0};
        b = Body{{2.8f, .9f, 0}, {.5f, .5f, .5f}, {3, -4, 0}, 1, 0, 0, 0, 1, 1, 0, 0};
        b.friction = .25f;
        assert(physics(2, d, 0, 0) == 1 && pairs[0][0] == 0 && pairs[0][1] == 1);
        const float expected[16] = {2.65f, .45f, 0, 0, -1, 0, -3, 4, 0, 1, -4, 0, -.1f, 4, d == 2 ? 1.f : 0.f, 1};
        for (int k = 0; k < 16; ++k) near(data[k], expected[k]);
        b.sensor = 1;
        assert(physics(2, d, 0, 0) == 1);
        for (int k = 0; k < 16; ++k) assert(data[k] == 0);

        // Impacto no meio do segundo subpasso contra uma caixa cinemática.
        a = Body{{-1.6f, 0, 0}, {.5f, .5f, .5f}, {6, 0, 0}, 1, 1, 0, 0, 1, 1, 0, 0};
        b = Body{{}, {.5f, .5f, .5f}, {-2, 0, 0}, 0, 0, 0, 0, 1, 1, 0, 0};
        a.continuous = 1;
        assert(physics(2, d, .1f, 0) == 1);
        near(data[0], -.65f);
        near(data[3], -1);
        near(data[6], 8);
        near(data[9], -16);
        near(data[12], 0);
        near(data[13], 16);

        // Dez ricochetes. Velocidade do primeiro encontro e soma de cinco
        // impulsos em cada parede, na ordem da primeira visita.
        a = Body{{}, {.1f, .1f, .1f}, {100, 0, 0}, 1, 1, 0, 0, 1, 1, 0, 0};
        a.continuous = 1;
        b = Body{{.7f, 0, 0}, {.1f, 1, 1}, {}, 0, 0, 0, 0, 1, 1, 0, 0};
        bodies[2] = b;
        bodies[2].p[0] = -.7f;
        assert(physics(3, d, .1f, 0) == 2 && pairs[0][1] == 1 && pairs[1][1] == 2);
        near(data[6], 100);
        near(data[16 + 6], -100);
        near(data[9], -1000);
        near(data[16 + 9], 1000);
        near(data[13], 1000);
        near(data[16 + 13], 1000);
    }

    // Atravessar o centro do piso inverte a varredura em X no segundo
    // subpasso. Os impulsos devem continuar referidos ao primeiro corpo.
    a = Body{{-.15f, .2f, 0}, {1, .1f, 1}, {4, -1, 0}, 1, 0, 1, 0, 1, 1, 0, 0};
    b = Body{{}, {1, .1f, 1}, {}, 0, 0, 0, 0, 1, 1, 0, 0};
    a.friction = .2f;
    assert(physics(2, 2, .1f, -10) == 1 && a.p[0] > 0 && pairs[0][0] == 0);
    near(data[4], 1);
    near(data[7], -1.25f);
    near(data[9], -.4f);
    near(data[10], 2);
    near(data[12], -.03125f);
    near(data[13], 2);
    near(data[14], .4f);

    // Esfera contra a lateral de uma cápsula vertical deslocada em Z.
    a = Body{{}, {.5f, .5f, .5f}, {}, 1, 0, 0, 0, 1, 1, 0, 1};
    b = Body{{.45f, 0, .6f}, {.5f, 2, .5f}, {}, 0, 0, 0, 0, 1, 1, 0, 3};
    assert(physics(2, 3, 0, 0) == 1);
    near(data[0], .225f);
    near(data[2], .3f);
    near(data[3], -.6f);
    near(data[5], -.8f);
    near(data[12], -.25f);
    near(data[13], 0);
    near(data[15], 1);
}

static void testBounceThreshold() {
    auto &a = bodies[0], &b = bodies[1];
    auto &threshold = static_cast<PhysicsSettings *>(physics_settings_buffer())->threshold;
    for (int d : {2, 3}) {
        auto drop = [&](float speed, float expected) {
            a = Body{{0, 1, 0}, {.5f, .5f, .5f}, {20, -speed, 0}, 1, 1, 0, 0, 1, 1, 0, 0};
            b = Body{{}, {2, .5f, 1}, {}, 0, 0, 0, 0, 1, 1, 0, 0};
            a.friction = .25f;
            assert(physics(2, d, 0, 0) == 1 && threshold == 0);
            assert(a.v[1] == expected && a.ground);
            assert(contactData[0].normalImpulse == speed + expected);
            assert(a.v[0] == 20 - .25f * (speed + expected));
        };
        threshold = 2;
        drop(1, 0); // A velocidade tangencial alta não deve produzir quique.
        drop(1, 1); // Sem nova configuração, volta ao comportamento legado.
        threshold = 2;
        drop(2, 2);
        threshold = 2;
        drop(3, 3);
        threshold = 2;
        assert(physics(-1, d, 0, 0) == -1 && threshold == 0);
        threshold = std::numeric_limits<float>::infinity();
        drop(1, 1);
        for (double *field : {&a.spin.velocity[2], &a.spin.limit, &a.spin.damping,
                              &a.invInertia[2], &a.principal[3], &a.lever[0]}) {
            *field = std::numeric_limits<double>::quiet_NaN();
            assert(physics(1, d, .01, 0) == -1);
            *field = 0;
        }
        a.spin.locks = 1.5;
        assert(physics(1, d, .01, 0) == -1);

        // O limiar continua ativo no impacto contínuo em outro subpasso.
        a = Body{{}, {.1f, .1f, .1f}, {5, 0, 0}, 1, 1, 0, 0, 1, 1, 0, 0};
        a.continuous = 1;
        b = Body{{.45f, 0, 0}, {.1f, 1, 1}, {}, 0, 0, 0, 0, 1, 1, 0, 0};
        threshold = 6;
        assert(physics(2, d, .1f, 0) == 1 && a.v[0] == 0);
        assert(contactData[0].normalImpulse == 5);
    }
}

static void testGravitySettings() {
    assert(physics_settings_size() == 6);
    auto &input = *static_cast<PhysicsSettings *>(physics_settings_buffer());
    auto &a = bodies[0];
    const Body dynamic{{}, {1, 1, 1}, {}, 1, 0, .5f, 0, 1, 1, 0, 0};
    for (int d : {2, 3}) {
        a = dynamic;
        input = {0, 8, -12, 4, 1};
        assert(physics(1, d, .0625f, -8) == 0);
        assert(a.v[0] == .25f && a.v[1] == .125f && a.v[2] == (d == 3 ? -.375f : 0.f));
        a = dynamic; // O próximo passo usa o argumento Y e mais nenhum eixo.
        assert(physics(1, d, .0625f, -8) == 0);
        assert(a.v[0] == 0 && a.v[1] == -.25f && a.v[2] == 0);
        a = dynamic;
        a.locks = 5;
        input = {0, 8, -12, 0, 1};
        assert(physics(1, d, .0625f, -8) == 0);
        assert(a.v[0] == 0 && a.v[1] == 0 && a.v[2] == 0);
        a = dynamic;
        a.inverseMass = 0;
        input = {0, 8, -12, 4, 1};
        assert(physics(1, d, .0625f, -8) == 0);
        assert(a.v[0] == 0 && a.v[1] == 0 && a.v[2] == 0);
    }
}

static void testFreeFlight3D() {
    // Um corpo pequeno ou veloz pode subdividir o passo do lote. A trajetória
    // em voo livre segue a integração semi-implícita do passo externo.
    constexpr double dt = 1. / 60;
    constexpr float g[] = {2, -9.81f, 3};
    auto &a = bodies[0], &b = bodies[1];
    for (float radius : {.1f, .5f})
        for (float speed : {-1.f, 0.f, 6.f, 45.f, 90.f}) {
            a = Body{{}, {radius, radius, radius}, {}, 1, 0, 1, 0, 1, 1, 0, 1};
            b = Body{{500, 0, 0}, {.05f, .05f, .05f}, {speed, 0, 0}, 1, 0, 0, 0, 1, 1, 0, 1};
            float p[3]{}, v[3]{};
            for (int step = 0; step < 120; ++step) {
                physicsInput = {0, g[0], g[2], 0, 0};
                assert(physics(speed < 0 ? 1 : 2, 3, dt, g[1]) == 0);
                for (int k = 0; k < 3; ++k) {
                    v[k] += float(dt) * g[k];
                    p[k] += float(dt) * v[k];
                    assert(a.v[k] == v[k] && a.p[k] == p[k]);
                }
            }
        }

    // A separação pode existir apenas em Y ou Z. Inclui velocidade inicial,
    // gravidade invertida, travas e permutação da ordem dos corpos.
    for (int axis : {1, 2}) {
        a = Body{{}, {.02f, .02f, .02f}, {60, 0, 0}, 1, 0, 0, 0, 1, 1, 0, 1};
        a.p[axis] = -50;
        b = Body{{1, 2, 3}, {.25f, .25f, .25f}, {4, 8, 2}, 1, 0, -2, 0, 1, 1, 0, 0};
        b.locks = 1;
        physicsInput = {0, 8, -4, 0, 0};
        assert(physics(2, 3, .0625, -8) == 0);
        assert(b.v[0] == 0 && b.v[1] == 9 && b.v[2] == 2.5f);
        assert(b.p[0] == 1 && b.p[1] == 2.5625f && b.p[2] == 3.15625f);
    }

    // O percurso semi-implícito atravessaria um piso que os subpassos
    // ainda não alcançaram. Não teletransportar o objeto para além dele.
    const Body falling{{}, {.05f, .05f, .05f}, {20, 0, 0}, 1, 0, 1, 0, 1, 1, 0, 0};
    a = falling;
    b = Body{{0, -.8f, 0}, {4, .01f, 4}, {}, 0, 0, 0, 0, 1, 1, 0, 0};
    assert(physics(2, 3, .1, -100) == 0);
    assert(std::abs(a.p[1] + 13.f / 24) < 1e-6f && a.v[1] < -9.99f);
    a = falling;
    b.mask = 0; // Piso filtrado não impede o voo.
    assert(physics(2, 3, .1, -100) == 0 && a.p[1] == -1 && a.v[1] == -10);

    // Um contato real continua resolvido, sem interferir num terceiro
    // corpo livre. A posição e a velocidade de apoio não podem ser repostas.
    a = falling;
    b.mask = 1;
    b.p[1] = -.06f;
    auto &c = bodies[2];
    c = falling;
    c.p[2] = 50;
    assert(physics(3, 3, .1, -100) == 1);
    assert(a.ground == 1 && std::abs(a.v[1]) < 1e-6 && std::abs(a.p[1]) < 1e-5);
    assert(c.p[1] == -1 && c.v[1] == -10);

    // Só o centro de massa segue a parábola. O volume também descreve
    // o arco do braço enquanto o corpo gira 90 graus.
    a = falling;
    a.p[0] = 1;
    a.lever[0] = 1;
    a.spin.limit = 20;
    a.spin.velocity[2] = 5 * std::numbers::pi;
    assert(physics(1, 3, .1, -100) == 0);
    assert(std::abs(a.lever[0]) < 1e-12 && std::abs(a.lever[1] - 1) < 1e-12);
    assert(std::abs(a.p[0] - 2) < 1e-6 && std::abs(a.p[1]) < 1e-6);

    // Não sobrepor um corte vetorial, amortecimento ou restrição de junta.
    for (bool capped : {false, true}) {
        a = falling;
        a.v[0] = 6;
        if (capped) a.ground = -5;
        else a.drag = 5;
        assert(physics(1, 3, .1, -80) == 0);
        assert(a.v[0] == 3 && a.v[1] == -4);
        assert(std::abs(a.p[0] - .3f) < 1e-6 && std::abs(a.p[1] + .4f) < 1e-6);
    }
    a = falling;
    a.joint = 1;
    a.anchor[1] = 2;
    assert(physics(1, 3, .1, -100) == 0 && a.p[1] == 2 && a.v[1] == 0);
}

static void testFlightIsolation3D() {
    constexpr double dt = 1. / 60;
    constexpr float g[] = {2, -9.81f, 3};
    auto &a = bodies[0], &b = bodies[1], &c = bodies[2];
    // CCD no alvo (também sozinho), no vizinho ou junta ao mundo.
    for (float radius : {.1f, .5f})
        for (int mode = 0; mode < 6; ++mode) {
            const bool joint = mode == 2 || mode == 3;
            const float x = mode == 3 ? 20.f : 500.f;
            a = Body{{}, {radius, radius, radius}, {}, 1, 0, 1, 0, 1, 1, 0, 1};
            b = Body{{x, 0, 0}, {.05f, .05f, .05f}, {}, 1, 0, 0, 0, 1, 1, 0, 1};
            b.continuous = mode < 2;
            a.continuous = mode >= 4;
            if (mode == 0 || mode == 4) b.v[0] = 45;
            if (joint) {
                b.joint = 1;
                b.anchor[0] = x;
            }
            float p[3]{}, v[3]{};
            for (int step = 0; step < 120; ++step) {
                physicsInput = {0, g[0], g[2], 0, 0};
                assert(physics(mode == 5 ? 1 : 2, 3, dt, g[1]) == 0);
                for (int k = 0; k < 3; ++k) {
                    v[k] += float(dt) * g[k];
                    p[k] += float(dt) * v[k];
                    assert(a.v[k] == v[k] && a.p[k] == p[k]);
                    if (joint) assert(b.v[k] == 0 && b.p[k] == b.anchor[k]);
                }
            }
        }

    // Um sensor que contém a trajetória inteira ou passa ao lado dela
    // não altera a queda. Trocar a ordem e o CCD preserva os eventos.
    for (int sensor : {0, 1})
        for (int ccd : {0, 1, 3})
            for (bool inside : {false, true}) {
                auto &zone = bodies[sensor], &ball = bodies[1 - sensor];
                ball = Body{{}, {.2f, .2f, .2f}, {}, 1, 0, 1, 0, 1, 1, 0, 1};
                ball.continuous = float(ccd);
                zone = Body{{}, {2, 20, 2}, {}, 0, 0, 0, 1, 1, 1, 0, 0};
                if (!inside) zone.p[0] = 2.215f;
                c = Body{{500, 0, 0}, {.05f, .05f, .05f}, {45, 0, 0}, 1, 0, 0, 0, 1, 1, 0, 1};
                float y = 0, vy = 0;
                for (int step = 0; step < 60; ++step) {
                    assert(physics(3, 3, dt, g[1]) == int(inside));
                    if (inside) assert(pairs[0][0] + pairs[0][1] == 1 && !contactData[0].valid);
                    vy += float(dt) * g[1];
                    y += float(dt) * vy;
                    assert(ball.p[1] == y && ball.v[1] == vy && !ball.ground);
                }
            }

    // Na pose inicial, enter e stay podem ocorrer juntos. A caixa não
    // fragmenta o voo livre. Uma passagem entre amostras não cria o par.
    for (int shape : {0, 1, 3})
        for (int mode : {0, 1, 3})
            for (bool fast : {false, true}) {
                float x = fast ? -1.f : 0.f;
                const float vx = fast ? 120.f : 7.f;
                a = Body{{x, 0, 0}, {.125f, .125f, .125f}, {vx, 0, 0}, 1, 0, 0, 0, 1, 1, 0, float(shape)};
                if (shape == 3) a.half[1] = .225f;
                a.continuous = float(mode);
                b = Body{{}, {.05f, 4, 4}, {}, 0, 0, 0, initialTrigger, 1, 1, 0, 0};
                for (int step = 0; step < 4; ++step) {
                    assert(physics(2, 3, dt, 0) == (!fast && step < 2 ? 1 : 0));
                    x += float(dt) * vx;
                    assert(a.p[0] == x && a.v[0] == vx);
                }
            }

    // Uma caixa sensora atravessada não muda a trajetória da esfera.
    // O sensor móvel é reposicionado entre passos, como no MovePosition 3D.
    for (int sensor : {0, 1})
        for (int ccd : {0, 1, 3})
            for (int scenario : {0, 1, 2}) {
                auto &zone = bodies[sensor], &ball = bodies[1 - sensor];
                ball = Body{{}, {.2f, .2f, .2f}, {}, 1, 0, 1, 0, 1, 1, 0, 1};
                ball.continuous = float(ccd);
                zone = Body{{0, -2.5f, 0}, {2, .05f, 2}, {}, 0, 0, 0, 1, 1, 1, 0, 0};
                if (scenario == 1) {
                    zone.rotation[2] = .258819045f;
                    zone.rotation[3] = .965925826f;
                }
                float y = 0, vy = 0;
                for (int step = 1; step <= 60; ++step) {
                    if (scenario == 2) zone.p[1] = -2.5f + .005f * step;
                    const bool active = step >= 41 - scenario && step <= (scenario == 2 ? 43 : 45);
                    assert(physics(2, 3, dt, g[1]) == int(active));
                    if (active) assert(pairs[0][0] + pairs[0][1] == 1 && !contactData[0].valid);
                    vy += float(dt) * g[1];
                    y += float(dt) * vy;
                    assert(ball.p[1] == y && ball.v[1] == vy && !ball.ground);
                }
            }

    // Os dois extremos de uma junta recebem o impulso, inclusive o alvo
    // sem junta própria. A ordem das linhas não pode mudar essa proteção.
    const Body falling{{}, {.05f, .05f, .05f}, {20, 0, 0}, 1, 0, 1, 0, 1, 1, 0, 1};
    for (int owner : {0, 1}) {
        auto &left = bodies[owner], &right = bodies[1 - owner];
        left = right = falling;
        left.gravity = .5f;
        left.joint = 1;
        left.target = float(2 - owner);
        left.anchor[0] = -2;
        right.p[0] = 2;
        c = falling;
        c.p[2] = 50;
        assert(physics(3, 3, .1, -100) == 0);
        assert(std::abs(right.p[0] - left.p[0] - 2) < 1e-5f);
        assert(std::abs(left.p[1] - right.p[1]) < 1e-6f);
        assert(std::abs(left.v[1] + 7.5f) < 1e-5f && left.v[1] == right.v[1]);
        assert(c.p[1] == -1 && c.v[1] == -10);
    }

    // Em um subpasso o projétil alcançaria os dois sensores e a parede.
    // Deve disparar só o primeiro e conservar o impulso da parede fina.
    a = falling;
    a.v[0] = 200;
    a.continuous = 1;
    b = Body{{.4f, 0, 0}, {.005f, 2, 2}, {}, 0, 0, 0, 1, 1, 1, 0, 0};
    c = b;
    c.sensor = 0;
    c.p[0] = .85f;
    bodies[3] = b;
    bodies[3].p[0] = 1.2f;
    bodies[4] = falling;
    bodies[4].p[2] = 50;
    assert(physics(5, 3, .1, -100) == 2);
    const int solid = contactData[0].valid ? 0 : 1;
    assert(pairs[solid][0] + pairs[solid][1] == 2 && contactData[solid].normalImpulse > 199);
    assert(pairs[1 - solid][0] + pairs[1 - solid][1] == 1 && !contactData[1 - solid].valid);
    assert(std::abs(a.p[0] - .795f) < 1e-5f && std::abs(a.v[0]) < 1e-5f);
    assert(bodies[4].p[1] == -1 && bodies[4].v[1] == -10);

    // Um sensor atravessado não libera outro que ainda não foi atingido.
    // Trocar a ordem deve preservar o único par e a posição segura.
    for (int first : {1, 2}) {
        a = falling;
        a.continuous = 1;
        bodies[first] = Body{{0, -.3f, 0}, {4, .01f, 4}, {}, 0, 0, 0, 1, 1, 1, 0, 0};
        bodies[3 - first] = bodies[first];
        bodies[3 - first].p[1] = -.8f;
        assert(physics(3, 3, .1, -100) == 1);
        assert(pairs[0][0] + pairs[0][1] == first && !contactData[0].valid);
        assert(std::abs(a.p[1] + 13.f / 24) < 1e-6f);
    }

    // O destino corrigido cruzaria uma barreira ainda não alcançada
    // pela varredura real. Nem um gatilho pode ser atravessado sem evento.
    for (int sensor : {0, 1}) {
        a = falling;
        a.continuous = 1;
        b = Body{{0, -.8f, 0}, {4, .01f, 4}, {}, 0, 0, 0, float(sensor), 1, 1, 0, 0};
        assert(physics(2, 3, .1, -100) == 0);
        assert(std::abs(a.p[1] + 13.f / 24) < 1e-6f);
        assert(physics(2, 3, .1, -100) == 1);
        assert(contactData[0].valid == 1 - sensor);
        if (!sensor) assert(a.p[1] > -.75f && a.v[1] == 0);
    }
}

static void testFlightFloat32() {
    // Último estado após três segundos de voo livre a 60 Hz.
    // O vizinho remoto muda a quantidade de subpassos, sem interação física.
    for (double dt : {1. / 60, double(1.f / 60)})
        for (int d : {2, 3})
            for (int remote : {0, 1, 2}) {
                auto &a = bodies[0], &b = bodies[1];
                a = Body{{1.23f, 4.625f, -.107f}, {.04f, .04f, .04f}, {-2.4f, 7.634f, 1.21f},
                         1.f / 2.71f, 0, d == 2 ? .379f : 1.f, 0, 1, 1, 0, 1};
                a.drag = .367f;
                b = Body{{500, 0, 0}, {.05f, .05f, .05f}, {45, 0, 0}, 1, 0, 0, 0, 1, 1, 0, 1};
                b.continuous = remote == 2;
                for (int step = 0; step < 180; ++step) {
                    physicsInput = {0, 2.375f, 3.121f, 0, 0, 100};
                    assert(physics(remote ? 2 : 1, d, dt, -9.807f) == 0);
                }
                auto bits = [](float x) { return std::bit_cast<uint32_t>(x); };
                if (d == 2) {
                    assert(bits(a.p[0]) == 0xbe641fb7 && bits(a.p[1]) == 0x40cfb6ac);
                    assert(bits(a.v[0]) == 0x3f5562e3 && bits(a.v[1]) == 0xc08671c9);
                } else {
                    assert(bits(a.p[0]) == 0x40911a35 && bits(a.p[1]) == 0xc15242d6 && bits(a.p[2]) == 0x41422fa5);
                    assert(bits(a.v[0]) == 0x40604ec2 && bits(a.v[1]) == 0xc173a052 && bits(a.v[2]) == 0x40c1a967);
                    a.drag = 80;
                    assert(physics(1, 3, dt, -9.807f) == 0);
                    for (float v : a.v) assert(bits(v) == 0);
                }
            }
}

static void testBoxAdhesion() {
    // Carga oblíqua sobre uma face plana. A resultante tangencial supera
    // a capacidade de um ponto, mas pode ser sustentada pela face.
    auto setup = [](Body &box, Body &floor) {
        box = Body{{0, .5f, 0}, {.5f, .5f, .5f}, {}, .4f, 0, 1, 0, 1, 1, 0, 0};
        floor = Body{{0, -.5f, 0}, {10, .5f, 10}, {}, 0, 0, 0, 0, 1, 1, 0, 0};
        box.friction = floor.friction = .2f;
        box.staticFriction = floor.staticFriction = .6f;
        box.positionIterations = 6;
        box.velocityIterations = 1;
        box.spin.locks = 7;
        box.spin.limit = 50;
    };
    for (int i : {0, 1}) for (int rate : {50, 60, 90}) {
        auto &box = bodies[i], &floor = bodies[1-i];
        setup(box, floor);
        box.inverseMass = i ? 2.f : .4f;
        box.rotation[1] = .25881905f;
        box.rotation[3] = .96592583f;
        const double dt = 1. / rate;
        for (int tick = 0; tick < rate; ++tick) {
            const float gx = i ? -6.f : 6.f;
            physicsInput = {0, gx, 3.5f, 0, 0};
            assert(physics(2, 3, dt, -10) == 1);
            // O impulso de 2,5 kg a 90 Hz alterna um passo de precisão
            // simples e zero, sem acumular nenhum movimento vertical.
            const float residual = !i && rate == 90 && !(tick % 2) ? 0x1p-27f : 0.f;
            assert(box.ground && box.p[1] == .5f && box.v[1] == residual);
            assert(angularSpeed(box) == 0 && std::hypot(box.v[0], box.v[2]) < 1e-6);
            const auto &contact = contactData[0];
            assert(contact.valid && std::abs(contact.normalImpulse * box.inverseMass - 10 * dt) < 1e-6);
            const double sign = pairs[0][0] == i ? 1 : -1;
            assert(std::abs(sign * contact.impulse[0] * box.inverseMass + gx * dt) < 1e-6);
            assert(std::abs(sign * contact.impulse[2] * box.inverseMass + 3.5 * dt) < 1e-6);
        }
        assert(std::hypot(box.p[0], box.p[2]) < 2e-5);
    }
    auto &box = bodies[0], &floor = bodies[1];
    constexpr double dt = 1. / 60;
    // Uma carga que faz a peça deslizar no primeiro contato pode ser
    // sustentada depois que a normal deixa de consumir a folga inicial.
    for (int rate : {50, 75, 90}) for (float sign : {-1.f, 1.f}) {
        const double h = 1. / rate;
        setup(box, floor);
        box.inverseMass = sign < 0 ? .25f : 2.f;
        box.p[1] += float(5 * h * h);
        physicsInput.gravityX = sign * 6.8f;
        assert(physics(2, 3, h, -10) == 1);
        const double load = contactData[0].normalImpulse * box.inverseMass;
        assert(std::abs(load - 6 * h) < 1e-5);
        assert(std::abs(sign * box.v[0] - (6.8 * h - 2 * .2 * load)) < 1e-6);
        assert(std::abs(box.p[0] - h * box.v[0]) < 1e-7);
        const float start = box.p[0];
        for (int tick = 1; tick < rate; ++tick) {
            physicsInput.gravityX = sign * 6.8f;
            assert(physics(2, 3, h, -10) == 1);
            assert(std::abs(box.v[0]) < 1e-5);
        }
        assert(std::abs(box.p[0] - start) < 2e-5 && box.ground);

        // Na esfera, o único ponto pode ceder durante a integração da
        // posição e voltar a aderir antes de entregar a velocidade final.
        setup(box, floor);
        box.shape = 1;
        box.v[2] = float(sign * 2.7 * h);
        physicsInput.gravityZ = sign * 3.4f;
        assert(physics(2, 3, h, -10) == 1);
        assert(std::abs(box.p[2] - sign * 4.1 * h * h) < 1e-7);
        assert(std::abs(box.v[2] - sign * .82 * h) < 1e-6);
        assert(std::abs(contactData[0].normalImpulse * box.inverseMass - 10 * h) < 1e-6);
        const double impulse = (pairs[0][0] == 0 ? 1 : -1) * contactData[0].impulse[2];
        assert(std::abs(impulse * box.inverseMass - (box.v[2] - sign * 6.1 * h)) < 1e-6);
    }

    // No limite estático, as passagens de velocidade devem conservar o
    // pequeno resíduo do ponto sem transformá-lo em deslizamento.
    setup(box, floor);
    box.shape = 1;
    box.inverseMass = 1;
    box.staticFriction = floor.staticFriction = .5f;
    box.positionIterations = 1;
    box.velocityIterations = 8;
    for (int tick = 0; tick < 30; ++tick) {
        physicsInput.gravityX = 5;
        assert(physics(2, 3, dt, -10) == 1);
        assert(std::abs(box.v[0]) < 1e-6 && box.ground);
    }
    assert(std::abs(box.p[0] - 30 * dt * dt) < 1e-6);

    // A projeção do deslocamento já ultrapassa a borda do piso.
    setup(box, floor);
    box.p[0] = .96f;
    box.p[1] += .001f;
    box.v[0] = 6;
    floor.half[0] = .5f;
    assert(physics(2, 3, dt, -10) == 0);
    assert(box.v[0] == 6 && box.v[1] < 0 && !box.ground);

    // A carga mantém o deslizamento. Aplique a reação tangencial dos
    // dois apoios antes do avanço e informe o mesmo impulso ao contato.
    for (int i : {0, 1}) for (int rate : {45, 90}) for (float initial : {.35f, 8.f}) {
        auto &slider = bodies[i], &base = bodies[1-i];
        setup(slider, base);
        const double h = 1. / rate;
        const float sign = i ? -1.f : 1.f;
        slider.v[0] = sign * initial;
        slider.rotation[1] = .25881905f;
        slider.rotation[3] = .96592583f;
        physicsInput.gravityX = sign * 6.8f;
        assert(physics(2, 3, h, -10) == 1);
        const double vx = sign * (initial + (6.8 - 2 * .2 * 10) * h);
        assert(std::abs(slider.v[0] - vx) < 1e-6);
        assert(std::abs(slider.p[0] - h * vx) < 1e-7);
        const float expectedY = rate == 45 ? 0x1p-26f : 0x1p-27f;
        assert(slider.ground && slider.p[1] == .5f && slider.v[1] == expectedY && angularSpeed(slider) == 0);
        const double impulse = (pairs[0][0] == i ? 1 : -1) * contactData[0].impulse[0];
        assert(std::abs(impulse * slider.inverseMass + sign * 4 * h) < 1e-6);
    }

    // Ao abandonar o apoio em um passo, conserve a queda livre.
    setup(box, floor);
    box.p[0] = .96f;
    box.v[0] = 3;
    floor.half[0] = .5f;
    physicsInput.gravityX = 6;
    assert(physics(2, 3, dt, -10) == 0);
    assert(!box.ground && box.p[1] < .5f && std::abs(box.v[0] - 3.1) < 1e-6);

    // Uma emenda entre pisos, uma rotação livre e um impacto normal
    // precisam produzir a mesma resposta do solver de contatos comuns.
    for (int mode = 0; mode < 3; ++mode) {
        Body reference{};
        for (bool sequential : {false, true}) {
            setup(box, floor);
            if (!sequential) box.positionIterations = box.velocityIterations = 0;
            box.v[0] = .4f;
            if (mode == 0) {
                floor.half[0] = 5;
                floor.p[0] = -5;
                bodies[2] = floor;
                bodies[2].p[0] = 5;
            } else if (mode == 1) {
                box.spin.locks = 0;
                std::fill_n(box.invInertia, 3, 2.4);
            } else {
                box.v[1] = -.05f;
            }
            physicsInput.gravityX = 6.8f;
            assert(physics(mode == 0 ? 3 : 2, 3, dt, -10) == (mode == 0 ? 2 : 1));
            if (!sequential) reference = box;
            for (int k = 0; k < 3; ++k) {
                assert(box.p[k] == reference.p[k] && box.v[k] == reference.v[k]);
                assert(box.spin.velocity[k] == reference.spin.velocity[k]);
            }
        }
    }

    // As duas regiões de apoio de uma caixa larga participam da
    // frenagem e da partida. Uma base estreita ou uma esfera têm uma só.
    for (int form : {0, 1, 2, 3}) for (float sign : {-1.f, 1.f}) {
        auto prepare = [&] {
            setup(box, floor);
            if (form == 1) box.shape = 1;
            if (form >= 2) box.half[2] = .005f;
            if (form == 2) box.half[0] = .005f;
        };
        const double loss = form == 1 || form == 2 ? 2 : 4;
        prepare();
        box.v[0] = sign * 3;
        assert(physics(2, 3, dt, -10) == 1);
        assert(std::abs(box.v[0] - sign * (3 - loss * dt)) < 1e-6);
        assert(std::abs(box.p[0] - box.v[0] * dt) < 1e-6);

        prepare();
        physicsInput.gravityX = sign * 11;
        assert(physics(2, 3, dt, -10) == 1);
        assert(std::abs(box.v[0] - sign * (11 - loss) * dt) < 1e-6);
        assert(std::abs(box.p[0] - box.v[0] * dt) < 1e-6);
        assert(std::abs(std::abs(contactData[0].impulse[0]) * box.inverseMass - loss * dt) < 1e-6);
    }

    // Uma pequena folga ainda positiva ao fim do passo não deve
    // cancelar a aproximação recebendo um segundo impulso.
    setup(box, floor);
    box.p[1] += .00003f;
    const double gap = double(box.p[1]) - floor.p[1] - box.half[1] - floor.half[1];
    physicsInput.gravityX = 4;
    assert(physics(2, 3, dt, -10) == 1);
    assert(box.p[1] > .5f && box.p[1] < .5f + contactTolerance);
    assert(std::abs(box.v[1] + .8 * gap / dt) < 1e-6);
    assert(std::abs(contactData[0].normalImpulse * box.inverseMass - (10 * dt + box.v[1])) < 1e-6);

    auto sliding = [&](int count = 2) {
        physicsInput.gravityX = 7;
        assert(physics(count, 3, dt, -10) == 1);
        assert(std::abs(box.v[0] - 5 * dt) < 1e-6);
    };
    // Preserve o caminho comum sem iterações explícitas e nas duas pontas das juntas.
    setup(box, floor);
    box.positionIterations = box.velocityIterations = 0;
    sliding();
    setup(box, floor);
    auto &linked = bodies[2];
    linked = Body{{0, 3, 0}, {.5f, .5f, .5f}, {}, 1, 0, 0, 0, 1, 1, 0, 0};
    linked.joint = 3;
    linked.target = 1;
    linked.distance = 5;
    sliding(3);

    // A combinação pelo menor coeficiente reduz a aderência. Os dois
    // apoios ainda participam do deslizamento desde o primeiro passo.
    setup(box, floor);
    floor.staticFriction = .3f;
    floor.frictionCombine = 2;
    physicsInput.gravityX = 7;
    assert(physics(2, 3, dt, -10) == 1);
    assert(std::abs(box.v[0] - 3 * dt) < 1e-6);
    assert(std::abs(box.p[0] - 3 * dt * dt) < 1e-6);

    // A peça fina pode deslizar em um passo no piso livre. Uma barreira
    // ou um sensor dentro do trajeto deve conservar os subpassos.
    for (int kind : {0, 1, 2}) {
        setup(box, floor);
        box.half[0] = box.half[2] = .005f;
        box.v[0] = 4;
        auto &wall = bodies[2];
        wall = Body{{.04f, .5f, 0}, {.01f, .2f, .5f}, {}, 0, 0, 0, 0, 1, 1, 0, 0};
        wall.sensor = kind == 2;
        assert(physics(kind ? 3 : 2, 3, dt, -10) == (kind ? 2 : 1));
        if (kind == 1) {
            assert(box.p[0] < wall.p[0] && std::abs(box.v[0]) < 1e-5);
        } else {
            assert(box.p[0] > .06f);
            if (!kind) assert(box.p[0] == float(dt) * box.v[0]);
        }
    }

    // A velocidade antes da gravidade, do amortecimento e do limite
    // distingue o repouso de uma colisão contra o chão.
    for (bool limited : {false, true}) {
        setup(box, floor);
        box.drag = 2;
        box.v[0] = 3;
        if (limited) box.ground = -.75f;
        assert(physics(2, 3, dt, -10) == 1);
        const float vx = limited ? .73220426f : 2.8355553f;
        assert(std::abs(box.v[0] - vx) < 1e-6);
        assert(std::abs(box.p[0] - vx * dt) < 1e-7);
        assert(box.p[1] == .5f && box.v[1] == 0);
    }

    // O comprimento da aresta apoiada permite dois pontos de atrito.
    setup(box, floor);
    box.rotation[2] = .38268343f;
    box.rotation[3] = .92387953f;
    box.p[1] = .70710678f;
    box.positionIterations = 1;
    physicsInput.gravityX = 2.6f;
    assert(physics(2, 3, 1. / 45, -10) == 1);
    assert(std::abs(box.v[0] - .00009244444f) < 1e-6);

    // Uma placa em repouso não deve atravessar um piso muito fino,
    // nem quando outra placa na cena exige vários subpassos.
    for (float half : {1.f/512, 1.f/256, .5f}) {
        for (float vx : {0.f, 5.f}) for (float gx : {0.f, 11.f}) {
            setup(box, floor);
            box.half[1] = floor.half[1] = box.p[1] = half;
            floor.p[1] = -half;
            auto &other = bodies[2];
            other = box;
            other.p[0] = 3;
            other.v[0] = vx;
            physicsInput.gravityX = gx;
            assert(physics(3, 3, dt, -22) == 2);
            for (auto *piece : {&box, &other})
                assert(piece->p[1] == half && piece->v[1] == 0);
        }
    }

    // Importa a região recortada, seja a peça menor a caixa ou o próprio piso.
    for (Body *small : {&box, &floor}) {
        setup(box, floor);
        small->half[0] = small->half[2] = .005f;
        sliding();
    }
    for (bool sensor : {true, false}) {
        setup(box, floor);
        if (sensor) floor.sensor = 1;
        else box.mask = 0;
        physicsInput.gravityX = 7;
        assert(physics(2, 3, dt, -10) == (sensor ? 1 : 0));
        assert(std::abs(box.v[0] - 7 * dt) < 1e-6);
        assert(!box.ground && box.v[1] < 0);
    }
}

static void testTranslation2D() {
    auto &a = bodies[0];
    const Body initial{{}, {.1f, .1f, 1}, {30, 40, 0}, 1, 0, 1, 0, 1, 1, 0, 0};
    auto &input = *static_cast<PhysicsSettings *>(physics_settings_buffer());
    a = initial;
    input.maxTranslation2D = 1;
    assert(physics(1, 2, .04, 0) == 0);
    assert(a.v[0] == 15 && a.v[1] == 20);
    assert(std::abs(a.p[0] - .6f) < 1e-5f && std::abs(a.p[1] - .8f) < 1e-5f);
    a = initial;
    assert(physics(1, 2, .04, 0) == 0); // A configuração vale para um passo.
    assert(a.v[0] == 30 && a.v[1] == 40);
    a = initial;
    a.locks = 1;
    input.maxTranslation2D = 1;
    assert(physics(1, 2, .04, 0) == 0);
    assert(a.v[0] == 0 && a.v[1] == 25);
    input.maxTranslation2D = 1;
    assert(physics(1, 2, .04, -250) == 0);
    assert(a.v[1] == 15 && std::abs(a.p[1] - 1.6f) < 1e-5f);
    // Segundo passo na direção de um destino distante, sem outro corpo.
    a = initial;
    a.p[0] = 60;
    a.p[1] = 80;
    a.v[0] = 750;
    a.v[1] = 1000;
    input.maxTranslation2D = 100;
    assert(physics(1, 2, .02f, 0) == 0);
    assert(a.p[0] == 75 && a.p[1] == 100);
}

static void testRotatedBodies() {
    auto &a = bodies[0], &b = bodies[1];
    constexpr float u = .70710678f;
    auto tilt = [](Body &body) {
        body.rotation[2] = .38268343f;
        body.rotation[3] = .92387953f;
    };
    for (int d : {2, 3}) {
        // Projeção ampla sobreposta, mas duas caixas inclinadas e paralelas estão separadas.
        b = Body{{}, {3, .1f, 1}, {}, 0, 0, 0, 0, 1, 1, 0, 0};
        tilt(b);
        a = b;
        a.inverseMass = 1;
        a.p[0] = -.25f * u;
        a.p[1] = .25f * u;
        assert(physics(2, d, 0, 0) == 0);
        // Uma esfera só entra na margem. A troca de ordem inverte a normal.
        a = Body{{-.31f * u, .31f * u, 0}, {.2f, .2f, .2f}, {}, 1, 0, 0, 0, 1, 1, 0, 1};
        Hit hit{}, reverse{};
        assert(!contact(a, b, d, hit) && contact(a, b, d, hit, .011f));
        assert(contact(b, a, d, reverse, .011f) && std::abs(hit.depth + .01f) < 1e-5f);
        assert(std::abs(hit.normal[0] + u) < 1e-5f && std::abs(reverse.normal[0] - u) < 1e-5f);
        assert(std::abs(hit.point[1] - .105f * u) < 1e-5f);

        // A caixa, a esfera e a cápsula cruzariam a rampa em um único subpasso.
        b.half[1] = .02f;
        for (int shape : {0, 1, 2}) {
            a = Body{{-2 * u, 2 * u, 0}, {.1f, .1f, .1f}, {1000 * u, -1000 * u, 0},
                     1, 1, 0, 0, 1, 1, 0, float(shape)};
            if (shape != 1) a.half[0] = .4f;
            tilt(a);
            a.continuous = 1;
            assert(physics(2, d, .01f, 0) == 1 && a.v[0] < -700 && a.v[1] > 700);
            const auto &c = contactData[0];
            assert(std::abs(c.normalImpulse - 2000) < .01f);
            assert(std::abs((c.point[1] - c.point[0]) * u - .02f) < 1e-4f);
        }

        // Ao deitar a cápsula, o extremo direito alcança o alvo distante em X.
        a = Body{{}, {.1f, 2, .1f}, {}, 1, 0, 0, 0, 1, 1, 0, 3};
        a.rotation[2] = a.rotation[3] = 1;
        b = Body{{1.95f, 0, 0}, {.1f, .1f, .1f}, {}, 0, 0, 0, 0, 1, 1, 0, 1};
        assert(physics(2, d, 0, 0) == 1 && a.p[0] < -.14f);
    }
    // Rotação 3D em Y leva o eixo longo de Z para X.
    a = Body{{}, {.1f, .1f, 2}, {}, 1, 0, 0, 0, 1, 1, 0, 0};
    a.rotation[1] = a.rotation[3] = 1;
    b = Body{{2, 0, 0}, {.2f, .2f, .2f}, {}, 0, 0, 0, 0, 1, 1, 0, 0};
    assert(physics(2, 3, 0, 0) == 1 && a.p[0] < -.19f);
}

static void testAngularCCD() {
    constexpr float h = .0625f;
    constexpr double quarter = std::numbers::pi / 2;
    auto &arm = bodies[0], &target = bodies[1], &sensor = bodies[2];
    for (int d : {2, 3}) {
        // A lâmina começa em +Y (2D) ou +Z (3D) e termina em +X.
        // O centro não se desloca e o alvo fica entre as duas poses.
        const int side = d - 1, axis = d == 2 ? 2 : 1;
        const double sign = d == 2 ? -1 : 1, omega = sign * quarter / h;
        auto blade = [&]() {
            Body b{{}, {.002f, .002f, .002f}, {}, 1, 1, 0, 0, 1, 1, 0, 0};
            b.half[side] = 2;
            b.continuous = 1;
            b.locks = 7;
            b.spin.limit = 200;
            b.spin.velocity[axis] = omega;
            b.invInertia[axis] = 1;
            return b;
        };
        auto point = [&](float x, float y) {
            Body b{{x, 0, 0}, {.003f, .003f, .003f}, {}, 0, 0, 0, 1, 1, 1, 0, 1};
            b.p[side] = y;
            b.spin.limit = 200;
            return b;
        };
        auto orientation = [&](double angle) {
            assert(std::abs(arm.rotation[axis] - sign * std::sin(angle / 2)) < 1e-4);
            assert(std::abs(arm.rotation[3] - std::cos(angle / 2)) < 1e-4);
        };

        // Sem varredura o par está separado nas duas extremidades do passo.
        arm = blade();
        target = point(1.2f, 1);
        arm.continuous = 0;
        assert(physics(2, d, h, 0) == 0);
        orientation(quarter);
        for (int shape : {0, 2 + side}) {
            arm = blade();
            arm.shape = float(shape);
            assert(physics(2, d, h, 0) == 1 && contactData[0].valid == 0);
            assert(arm.spin.velocity[axis] == omega && arm.p[0] == 0 && arm.p[side] == 0);
            orientation(quarter);
        }
        arm = blade();
        target = point(1.6f, 1.6f); // Dentro do retângulo amplo, fora do raio.
        assert(physics(2, d, h, 0) == 0);
        if (d == 3) {
            arm = blade();
            target = point(1.2f, 1);
            target.p[1] = .02f;
            assert(physics(2, d, h, 0) == 0);
        }

        // Alvo próximo do pivô. A ponta da lâmina anda muito mais rápido
        // que a região do contato e não pode esgotar a busca antes da hora.
        arm = blade();
        target = point(.04f, .03f);
        assert(physics(2, d, h, 0) == 1);

        // Girar uma esfera deslocada descreve um arco, nunca a corda.
        arm = blade();
        arm.shape = 1;
        arm.half[side] = .002f;
        arm.p[side] = 1.5f;
        arm.lever[side] = 1.5;
        target = point(.75f, 1.2990381f);
        target.shape = 0;
        sensor = point(.75f, .75f);
        assert(physics(3, d, h, 0) == 1 && pairs[0][0] + pairs[0][1] == 1);
        assert(std::abs(arm.p[0] - 1.5f) < 1e-6f && std::abs(arm.p[side]) < 1e-6f);
        assert(std::abs(arm.lever[0] - 1.5) < 1e-6 && std::abs(arm.lever[side]) < 1e-6);
        orientation(quarter);

        // Um impacto elástico inverte o giro sem mover o pivô. O sensor
        // atrás do obstáculo só seria alcançado pela trajetória descartada.
        arm = blade();
        target = point(1.2f, 1);
        target.sensor = 0;
        sensor = point(1.5f, .1f);
        assert(physics(3, d, h, 0) == 1 && contactData[0].valid == 1);
        assert(arm.p[0] == 0 && arm.p[side] == 0 && std::abs(arm.spin.velocity[axis] + omega) < .001);
        const double r = std::hypot(1.2, 1.), angle = std::atan2(1.2, 1.) - std::asin(.005 / r);
        orientation(2 * angle - quarter);
        assert(std::abs(contactData[0].normalImpulse - 2 * std::abs(omega) / std::sqrt(r * r - .005 * .005)) < .001);
        assert(std::abs(contactData[0].point[0] - 1.2f) < .004f);
        assert(std::abs(contactData[0].point[side] - 1.f) < .004f);

        // Dois ricochetes no mesmo passo. O segundo alvo fica atrás da
        // pose inicial e só é atingido após recalcular a trajetória.
        arm = blade();
        target = point(.6f, 1.5f);
        auto &other = bodies[2];
        other = point(-.6f, 1.5f);
        target.sensor = other.sensor = 0;
        assert(physics(3, d, h, 0) == 2 && pairs[0][1] == 1 && pairs[1][1] == 2);
        assert(std::abs(arm.spin.velocity[axis] - omega) < .001);
        const double turn = std::atan2(.6, 1.5) - std::asin(.005 / std::hypot(.6, 1.5));
        orientation(quarter - 4 * turn);

        // A lâmina inicialmente parada só tem mobilidade angular. Uma
        // travessia linear fora do pivô deve iniciar o giro mesmo assim.
        arm = blade();
        arm.spin.velocity[axis] = 0;
        target = point(.125f, 1.2f);
        target.sensor = 0;
        target.v[0] = -48;
        assert(physics(2, d, h, 0) == 1 && contactData[0].normalImpulse > 1);
        assert(arm.spin.velocity[axis] * sign < -1);

        // O responsável pelo CCD é a esfera em movimento. O alvo cinemático
        // gira, dá impulso à esfera e ainda aciona um sensor anterior ao impacto.
        arm = blade();
        arm.inverseMass = arm.continuous = 0;
        target = point(1.2f, 1);
        target.sensor = 0;
        target.continuous = target.inverseMass = 1;
        target.v[0] = -.125f;
        sensor = point(.5f, .7f);
        sensor.continuous = 1;
        assert(physics(3, d, h, 0) == 2);
        assert(target.v[0] > 40 && target.v[side] < -50);
        assert(arm.spin.velocity[axis] == omega);
        orientation(quarter);
        const int solid = contactData[0].valid ? 0 : 1;
        assert(contactData[solid].normalImpulse > 70 && contactData[1 - solid].valid == 0);
        assert(pairs[1 - solid][0] + pairs[1 - solid][1] == 2);
    }
}

int main() {
    testDynamics();
    testContactBuffer();
    testBounceThreshold();
    testGravitySettings();
    testFreeFlight3D();
    testFlightIsolation3D();
    testFlightFloat32();
    testBoxAdhesion();
    testTranslation2D();
    testRotatedBodies();
    testAngularCCD();
    testAnimation();
    testSimulation();
    static_assert(sizeof(float) == 4);
    auto &p = bodies[0];
    auto &wall = bodies[1];
    p = Body{{-2, 0, 0}, {.5, .5, .5}, {100, 0, 0}, 1, 0, 0, 0, 1, 1, 0, 0};
    wall = Body{{0, 0, 4}, {.1, 1, 1}, {0, 0, 0}, 0, 0, 0, 0, 1, 1, 0, 0};
    assert(physics(2, 3, 1.f / 60, -10) == 0);
    p.p[0] = -2;
    assert(physics(2, 2, 1.f / 60, -10) > 0);
    assert(std::abs(p.p[0] + .6f) < 1e-5 && p.v[0] == 0);
    p.sensor = 1;
    p.v[0] = 2;
    assert(physics(2, 2, 1.f / 60, -10) > 0 && p.v[0] == 2);
    p.mask = 0;
    assert(!physics(2, 2, 1.f / 60, -10));
    assert(physics(8193, 2, .01, 0) == -1);
    p = Body{{0, 0, 0}, {.5, .5, .5}, {0, 0, 0}, 1, 1, 0, 0, 1, 1, 0, 1};
    wall = Body{{.88, .88, 0}, {.5, .5, .5}, {0, 0, 0}, 0, 0, 0, 0, 1, 1, 0, 0};
    assert(physics(2, 2, .01, 0) == 0); // canto sem contato
    wall.p[1] = .6f;
    assert(physics(2, 2, .01, 0) == 1);
    assert(p.p[0] < 0 && p.p[1] < 0);
    wall.shape = 1;
    p.p[0] = p.p[1] = 0;
    wall.p[0] = 0;
    wall.p[1] = -1;
    p.v[1] = -2;
    assert(physics(2, 2, .01, 0) > 0 && p.ground && p.v[1] > 1.99);
    blocked[1] = 1;
    assert(route(3, 2, 0, 2) == 3);
    blocked[4] = 1;
    assert(route(3, 2, 0, 2) == -1);
    puts("Nucleo OK");
}
