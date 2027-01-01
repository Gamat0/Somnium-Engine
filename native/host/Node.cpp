// SPDX-License-Identifier: MIT
// Extensão do processo de simulação. As três unidades também são compiladas
// separadamente para o navegador. A compilação conjunta verifica os tamanhos
// da memória em tempo de compilação, sem duplicar as fórmulas do núcleo.
#define BUILDING_NODE_EXTENSION
#include <node_api.h>
#include <cstring>
#include <tuple>
#include <type_traits>
#include <utility>
#include "../physics.cpp"
#include "../simulation.cpp"
#include "../animation.cpp"

namespace {
struct Instance {
    somnium::queries::Query query{};
    double remainder{}, dropped{};
    int exceeded{};
};
constexpr napi_type_tag tag{0x3f1d6b83c88cb178, 0x5194b578941fae20};
struct Step {
    napi_env env;
    napi_value receiver, callback;
    Instance *core;
    bool failed = false;
};
thread_local Step *running = nullptr;

napi_value invalid(napi_env env, const char *message = "Argumento incorreto no núcleo C++.") {
    bool pending = false;
    napi_is_exception_pending(env, &pending);
    if (!pending)
        napi_throw_type_error(env, nullptr, message);
    return nullptr;
}
napi_value value(napi_env env, double x) {
    napi_value result;
    return napi_create_double(env, x, &result) == napi_ok ? result : nullptr;
}
Instance *instance(napi_env env, napi_value receiver) {
    void *p = nullptr;
    bool same = false;
    if (napi_check_object_type_tag(env, receiver, &tag, &same) != napi_ok || !same ||
        napi_unwrap(env, receiver, &p) != napi_ok)
        return nullptr;
    return static_cast<Instance *>(p);
}
template<class T> bool number(napi_env env, napi_value v, T &out) {
    double x;
    if (napi_get_value_double(env, v, &x) != napi_ok)
        return false;
    if constexpr (std::is_integral_v<T>)
        if (!std::isfinite(x) || x < std::numeric_limits<T>::min() ||
            x > std::numeric_limits<T>::max() || x != std::trunc(x))
            return false;
    out = static_cast<T>(x);
    return true;
}
template<auto F> struct Function;
template<class R, class... A, R (*F)(A...)> struct Function<F> {
    template<size_t... I>
    static napi_value invoke(napi_env env, napi_callback_info info, std::index_sequence<I...>) {
        constexpr size_t count = sizeof...(A);
        std::array<napi_value, count + 1> args{};
        napi_value self;
        size_t n = args.size();
        if (napi_get_cb_info(env, info, &n, args.data(), &self, nullptr) != napi_ok || n != count)
            return invalid(env);
        auto *core = instance(env, self);
        std::tuple<A...> values;
        if (!core || !(number(env, args[I], std::get<I>(values)) && ...))
            return invalid(env);
        using namespace somnium::queries;
        current = core->query;
        simulation::remainder = core->remainder;
        simulation::dropped = core->dropped;
        overflow = core->exceeded != 0;
        double result = 0;
        if constexpr (std::is_void_v<R>)
            std::apply(F, values);
        else
            result = std::apply(F, values);
        core->query = current;
        core->remainder = simulation::remainder;
        core->dropped = simulation::dropped;
        core->exceeded = overflow;
        return value(env, result);
    }
    static napi_value call(napi_env env, napi_callback_info info) {
        return invoke(env, info, std::index_sequence_for<A...>{});
    }
};

// Somente intervalos de números atravessam a ponte, nunca ponteiros externos.
// Nenhuma referência a um ArrayBuffer sobrevive à chamada síncrona.
napi_value transfer(napi_env env, napi_callback_info info) {
    size_t n = 3, length = 0;
    napi_value self, argv[3];
    napi_typedarray_type type;
    void *data = nullptr;
    int op;
    if (napi_get_cb_info(env, info, &n, argv, &self, nullptr) != napi_ok || n != 2 ||
        !number(env, argv[0], op) ||
        napi_get_typedarray_info(env, argv[1], &type, &length, &data, nullptr, nullptr) != napi_ok)
        return invalid(env);
    auto *core = instance(env, self);
    if (!core || (length && !data))
        return invalid(env);
    auto copy = [&](auto &region, napi_typedarray_type expected, size_t size, bool input) -> napi_value {
        if (type != expected || length > sizeof(region) / size)
            return invalid(env, "Tipo ou tamanho de buffer incompatível.");
        if (length) {
            if (input)
                std::memcpy(&region, data, length * size);
            else
                std::memcpy(data, &region, length * size);
        }
        return value(env, 0);
    };
    switch (op) {
    case 0: return copy(simulation::motion, napi_float64_array, 8, true);
    case 1: return copy(simulation::motion, napi_float64_array, 8, false);
    case 2:
        filters::input[0] = 0;
        physicsInput = {};
        return copy(bodies, napi_float32_array, 4, true);
    case 3: return copy(bodies, napi_float32_array, 4, false);
    case 4: return copy(pairs, napi_int32_array, 4, false);
    case 5: return copy(blocked, napi_uint8_array, 1, true);
    case 6: return copy(core->query.best, napi_float64_array, 8, false);
    case 7: return copy(animation::keys, napi_float64_array, 8, true);
    case 8: return copy(animation::result, napi_float64_array, 8, false);
    case 9:
        if (type != napi_uint32_array || !length || static_cast<uint32_t *>(data)[0] != length)
            return invalid(env, "Bloco de filtros incompatível.");
        return copy(filters::input, napi_uint32_array, 4, true);
    case 10: return copy(somnium::angular::batch, napi_float64_array, 8, true);
    case 11: return copy(somnium::angular::batch, napi_float64_array, 8, false);
    case 12: return copy(contactData, napi_float32_array, 4, false);
    case 13:
        if (length != size_t(physics_settings_size())) return invalid(env);
        return copy(physicsInput, napi_float32_array, 4, true);
    case 14: return copy(surfaceMotion, napi_float64_array, 8, false);
    case 15: return copy(surfaceMotion, napi_float64_array, 8, true);
    default: return invalid(env);
    }
}

napi_value forward(napi_env env, napi_callback_info info) {
    size_t n = 4, length = 0;
    napi_value args[4];
    napi_typedarray_type type;
    void *data = nullptr;
    double pitch, yaw;
    if (napi_get_cb_info(env, info, &n, args, nullptr, nullptr) != napi_ok || n != 3 ||
        !number(env, args[0], pitch) || !number(env, args[1], yaw) ||
        napi_get_typedarray_info(env, args[2], &type, &length, &data, nullptr, nullptr) != napi_ok ||
        type != napi_float64_array || length != 3 || !data)
        return invalid(env);
    std::memcpy(data, query_forward(pitch, yaw), 3 * sizeof(double));
    return value(env, 0);
}

napi_value simulateStep(napi_env env, napi_callback_info info) {
    size_t n = 7;
    napi_value args[7], self;
    napi_valuetype type;
    int playing, pending, dimensions;
    double frame;
    float gravity;
    if (running || napi_get_cb_info(env, info, &n, args, &self, nullptr) != napi_ok || n != 6 ||
        !number(env, args[0], playing) || !number(env, args[1], pending) ||
        !number(env, args[2], frame) || !number(env, args[3], dimensions) ||
        !number(env, args[4], gravity) || napi_typeof(env, args[5], &type) != napi_ok ||
        type != napi_function)
        return invalid(env);
    Step step{env, self, args[5], instance(env, self)};
    if (!step.core)
        return invalid(env);
    running = &step;
    simulation::simulate(playing, pending, frame, dimensions, gravity);
    running = nullptr;
    if (step.failed)
        return invalid(env, "Falha ao processar fase do jogo.");
    return value(env, 0);
}
napi_value create(napi_env env, napi_callback_info) {
    napi_value host;
    if (napi_create_object(env, &host) != napi_ok || napi_type_tag_object(env, host, &tag) != napi_ok)
        return invalid(env);
    auto *core = new Instance();
    if (napi_wrap(env, host, core, [](napi_env, void *data, void *) {
            delete static_cast<Instance *>(data);
        }, nullptr, nullptr) != napi_ok) {
        delete core;
        return invalid(env);
    }
    using namespace simulation;
    using namespace animation;
#define METHOD(name, body) {#name, nullptr, body, nullptr, nullptr, nullptr, napi_default, nullptr}
#define BIND(name) METHOD(name, Function<name>::call)
    const napi_property_descriptor methods[] = {
        METHOD(simulate, simulateStep), METHOD(transfer, transfer), METHOD(forward, forward),
        BIND(step_seconds), BIND(clock_advance), BIND(clock_remainder), BIND(clock_dropped),
        BIND(control), BIND(camera_look), BIND(camera_first), BIND(camera_follow),
        BIND(agent_plan), BIND(agent_steer), BIND(physics), BIND(body_stride), BIND(pair_overflow), BIND(route),
        BIND(filter_capacity), BIND(physics_settings_size),
        BIND(surface_impact),
        BIND(angular_capacity), BIND(angular_stride), BIND(angular_integrate),
        BIND(animation_sample), BIND(animation_cursor), BIND(animation_capacity),
        BIND(query_begin), BIND(query_rotation), BIND(query_test), BIND(query_capsule), BIND(query_box)
    };
#undef BIND
#undef METHOD
    return napi_define_properties(env, host, std::size(methods), methods) == napi_ok ? host : invalid(env);
}
} // namespace

extern "C" int simulation_phase(int phase, double frame, double time, int contacts) {
    auto &step = *running;
    if (step.failed)
        return 0;
    if (phase == simulation::Contacts)
        step.core->exceeded = overflow;
    auto env = step.env;
    napi_value args[] = {value(env, phase), value(env, frame), value(env, time), value(env, contacts)};
    napi_value result;
    int count = 0;
    if (napi_call_function(env, step.receiver, step.callback, 4, args, &result) != napi_ok ||
        (phase == simulation::Pack && (!number(env, result, count) || count < 0 || count > Capacity))) {
        step.failed = true;
        return 0;
    }
    return count;
}

NAPI_MODULE_INIT() {
    napi_value factory;
    if (napi_create_function(env, "create", NAPI_AUTO_LENGTH, create, nullptr, &factory) != napi_ok ||
        napi_set_named_property(env, exports, "create", factory) != napi_ok)
        return invalid(env);
    return exports;
}
