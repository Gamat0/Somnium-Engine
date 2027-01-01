// SPDX-License-Identifier: MIT
// Cada componente mantém seu próprio estado de Lua. Sem IO, módulos nativos ou depuração.
#include "lua.h"
#include "lauxlib.h"
#include "lualib.h"
#include <stdint.h>
#include <stdlib.h>
#include <string.h>
#include <stdio.h>

__attribute__((import_module("somnium"), import_name("command"))) extern double
command(const char *verb, const char *text, double a, double b, double c);

typedef struct {
    lua_State *L;
    size_t used;
} Script;
static char input[131072], message[1024];
char *lua_input(void) {
    return input;
}
char *lua_message(void) {
    return message;
}

static void *allocate(void *ud, void *ptr, size_t old, size_t size) {
    Script *s = (Script *)ud;
    if (!ptr)
        old = 0;
    if (!size) {
        free(ptr);
        s->used -= old;
        return NULL;
    }
    if (size > 4194304 || s->used - old > 4194304 - size)
        return NULL;
    void *p = realloc(ptr, size);
    if (p)
        s->used = s->used - old + size;
    return p;
}
static void limit(lua_State *L, lua_Debug *ignored) {
    (void)ignored;
    luaL_error(L, "Limite de instrucoes por chamada excedido");
}
static int bridge(lua_State *L) {
    const char *verb = luaL_checkstring(L, 1);
    const char *text = luaL_optstring(L, 2, "");
    double x = luaL_optnumber(L, 3, 0), y = luaL_optnumber(L, 4, 0), z = luaL_optnumber(L, 5, 0);
    lua_pushnumber(L, command(verb, text, x, y, z));
    return 1;
}
void script_close(Script *s) {
    if (s) {
        if (s->L)
            lua_close(s->L);
        free(s);
    }
}
static int report(lua_State *L) {
    const char *m = lua_tostring(L, -1);
    snprintf(message, sizeof message, "%s", m ? m : "Erro em Lua");
    lua_pop(L, 1);
    return -1;
}
Script *script_new(void) {
    Script *s = calloc(1, sizeof(Script));
    if (!s)
        return NULL;
    lua_State *L = s->L = lua_newstate(allocate, s);
    if (!L) {
        free(s);
        return NULL;
    }
    luaL_requiref(L, "_G", luaopen_base, 1);
    luaL_requiref(L, "math", luaopen_math, 1);
    luaL_requiref(L, "string", luaopen_string, 1);
    luaL_requiref(L, "table", luaopen_table, 1);
    luaL_requiref(L, "utf8", luaopen_utf8, 1);
    lua_settop(L, 0);
    const char *removed[] = {"load",         "dofile",       "loadfile", "collectgarbage", "pcall", "xpcall",
                             "setmetatable", "getmetatable", "warn",     "print",          NULL};
    for (int i = 0; removed[i]; i++) {
        lua_pushnil(L);
        lua_setglobal(L, removed[i]);
    }
    lua_pushcfunction(L, bridge);
    lua_setglobal(L, "somnium");
    return s;
}
int script_load(Script *s, int helper) {
    lua_State *L = s->L;
    lua_sethook(L, limit, LUA_MASKCOUNT, 100000);
    if (luaL_loadbufferx(L, input, strlen(input), helper == 1 ? "@Somnium" : "@jogo", "t"))
        return report(L);
    if (helper == 2) {
        lua_pop(L, 1);
        return 0;
    } // valida sem executar código do projeto
    if (lua_pcall(L, 0, 0, 0))
        return report(L);
    return 0;
}
static int run(lua_State *L) {
    int event = lua_tointeger(L, 1);
    const char *names[] = {"start", "update", "enter", "exit", "interact", "click"};
    lua_getglobal(L, names[event]);
    if (lua_isfunction(L, -1)) {
        if (event >= 2)
            lua_pushstring(L, input);
        else
            lua_pushvalue(L, 2);
        lua_call(L, 1, 0);
    }
    return 0;
}
int script_tick(Script *s, int event, double dt) {
    if (!s || event < 0 || event > 5)
        return -1;
    lua_State *L = s->L;
    lua_sethook(L, limit, LUA_MASKCOUNT, 100000);
    lua_pushcfunction(L, run);
    lua_pushinteger(L, event);
    lua_pushnumber(L, dt);
    if (lua_pcall(L, 2, 0, 0))
        return report(L);
    return 0;
}
