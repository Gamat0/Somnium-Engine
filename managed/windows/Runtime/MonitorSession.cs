// SPDX-License-Identifier: MIT
using System.Text.Json.Nodes;

namespace Somnium.Windows;

public sealed partial class NativeSession
{
    // Todas as mensagens passam pela mesma fila dos passos de simulação.
    // O monitor não precisa abrir DLLs nem instanciar classes do usuário no editor.
    internal Task<JsonObject> MonitorListAsync(int offset = 0) =>
        CallAsync(new { op = "monitor", data = new { command = "list", offset } });

    internal Task<JsonObject> MonitorReadAsync(string owner, string component, int offset = 0) =>
        CallAsync(new { op = "monitor", data = new { command = "read", owner, component, offset } });

    internal Task<JsonObject> MonitorProbeAsync(string owner, string component, string key) =>
        CallAsync(new { op = "monitor", data = new { command = "probe", owner, component, key } });

    internal Task<JsonObject> MonitorWriteAsync(string owner, string component, string key, JsonNode value) =>
        CallAsync(new { op = "monitor", data = new { command = "write", owner, component, key, value } });
}
