// SPDX-License-Identifier: MIT
// Um núcleo por World. O hospedeiro liga as entidades da cena, o C# e a API Lua.
#include <algorithm>
#include <cmath>
#include <numbers>

extern "C" int physics(int count, int dimensions, double dt, float gravity);
extern "C"
#ifdef __wasm__
__attribute__((import_module("somnium"), import_name("phase")))
#endif
int simulation_phase(int phase, double frame, double time, int contacts);

namespace simulation {
constexpr double Step = 1.0 / 60.0;
constexpr int MaxSteps = 8;
constexpr double Pi = std::numbers::pi;

// Contrato da ponte de engine/kernel.ts. Só Pack devolve a quantidade de corpos.
enum Phase {
    Begin = 1,
    Input = 2,
    Controllers = 3,
    Scripts = 4,
    Update = 5,
    Navigation = 6,
    Pack = 7,
    Contacts = 8,
    Score = 9,
    Late = 10,
    Cleanup = 11,
    Camera = 12,
    Transition = 13,
};
enum Mode { Top, Platform, Walk, Fly, First };

// Resultados temporários. A ponte lê cada resultado antes da próxima chamada.
struct Motion {
    double position[3], rotation[3], velocity[3];
};
static_assert(sizeof(Motion) == 9 * sizeof(double));
Motion motion;
double remainder, dropped;

extern "C" {
double step_seconds() { return Step; }

// O estado persistente pertence a cada relógio. Um atraso longo nunca gera
// uma fila sem limite e preserva a fração de passo que sobrou.
int clock_advance(double accumulator, double elapsed) {
    remainder = accumulator;
    dropped = 0;
    if (!std::isfinite(elapsed) || elapsed <= 0)
        return 0;
    remainder += elapsed;
    int count = 0;
    while (remainder + 1e-10 >= Step && count < MaxSteps) {
        remainder -= Step;
        ++count;
    }
    if (remainder >= Step) {
        dropped = std::floor(remainder / Step);
        remainder = std::fmod(remainder, Step);
    }
    return count;
}
double clock_remainder() { return remainder; }
double clock_dropped() { return dropped; }

// Uma transição enfileirada por um clique precede o passo. Uma solicitada
// dentro dele só troca a cena depois de entregar os contatos e o LateUpdate.
void simulate(int playing, int pending, double frame, int dimensions, float gravity) {
    if (!playing)
        return;
    if (!pending) {
        ++frame;
        const double time = frame * Step;
        simulation_phase(Begin, frame, time, 0);
        simulation_phase(Input, frame, time, 0);
        simulation_phase(Controllers, frame, time, 0);
        simulation_phase(Scripts, frame, time, 0);
        simulation_phase(Update, frame, time, 0);
        simulation_phase(Navigation, frame, time, 0);
        const int count = simulation_phase(Pack, frame, time, 0);
        const int contacts = physics(count, dimensions, Step, gravity);
        simulation_phase(Contacts, frame, time, contacts);
        simulation_phase(Score, frame, time, 0);
        simulation_phase(Late, frame, time, 0);
        simulation_phase(Cleanup, frame, time, 0);
        simulation_phase(Camera, frame, time, 0);
    }
    simulation_phase(Transition, frame, frame * Step, 0);
}

void *motion_buffer() { return &motion; }

void control(int mode, int axis, int body, int face, double speed, double jumpSpeed, double x, double y,
             double lift, int jump) {
    if (mode == Platform)
        y = 0;
    const double length = std::max(1.0, std::hypot(x, y));
    x = x / length * speed;
    y = y / length * speed;
    auto &v = motion.velocity;
    v[0] = x;
    if (mode == Top) {
        v[1] = y;
    } else {
        v[2] = -y;
        if (mode == First) {
            const double yaw = motion.rotation[1] * Pi / 180;
            v[0] = std::cos(yaw) * x - std::sin(yaw) * y;
            v[2] = -std::sin(yaw) * x - std::cos(yaw) * y;
        }
        if (mode == Fly)
            v[1] = speed * lift;
        else if (jump)
            v[1] = jumpSpeed;
    }
    if (!body)
        for (int k = 0; k < 3; ++k)
            motion.position[k] += v[k] * Step;
    if (mode != First && face && (x || y)) {
        if (axis == 1)
            motion.rotation[2] = std::atan2(-x, y) * 180 / Pi;
        else
            motion.rotation[1] = std::atan2(x, -y) * 180 / Pi;
    }
}

void camera_look(double dx, double dy, double sensitivity, double horizontal, double vertical) {
    auto &r = motion.rotation;
    r[1] -= dx * sensitivity + horizontal * 120 * Step;
    r[0] = std::clamp(r[0] - dy * sensitivity - vertical * 90 * Step, -88.0, 88.0);
}
void camera_first(double eye) {
    motion.position[1] += eye;
    motion.rotation[2] = 0;
}
void camera_follow(double smoothing, double x, double y, double z, double ox, double oy, double oz) {
    const double t = smoothing == 0 ? 1.0 : 1.0 - std::exp(-smoothing * Step);
    const double target[] = {x + ox, y + oy, z + oz};
    for (int k = 0; k < 3; ++k)
        motion.position[k] += (target[k] - motion.position[k]) * t;
}

// 0 mantém o rumo desta instância, 1 solicita uma rota e -1 limpa o rumo.
int agent_plan(double frame, int cached, double distance, double range, double stop) {
    if (cached && std::fmod(frame, 8) != 0)
        return 0;
    return distance > range || distance <= stop ? -1 : 1;
}
void agent_steer(int axis, int body, double distance, double stop, double speed, double x, double y) {
    if (axis != 1 && axis != 2)
        return;
    const double length = std::hypot(x, y);
    const double factor = distance > stop && length > 0 ? speed / length : 0;
    if (body) {
        motion.velocity[0] = x * factor;
        motion.velocity[axis] = y * factor;
    } else {
        motion.position[0] += x * factor * Step;
        motion.position[axis] += y * factor * Step;
    }
}
}
} // namespace simulation
