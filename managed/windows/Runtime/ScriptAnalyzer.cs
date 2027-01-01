// SPDX-License-Identifier: MIT
using System.Text.Json.Nodes;

namespace Somnium.Windows;

public sealed partial class NativeSession
{
    // O resultado contém somente metadados e diagnósticos do Roslyn.
    public Task<JsonObject> AnalyzeScriptsAsync(JsonArray scripts) => CallAsync(new { op = "analyze", data = scripts });
    internal Task<JsonObject> PortSourcesAsync(JsonArray scripts) => CallAsync(new { op = "portSources", data = scripts });
}
