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

static void testDynamics() {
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
        assert(std::abs(a.v[0]-8)<1e-5);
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
    assert(physics_settings_size() == 5);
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
