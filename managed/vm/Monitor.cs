// SPDX-License-Identifier: MIT
using System.Runtime.InteropServices.JavaScript;

namespace Somnium.VM;

public static partial class Bridge
{
    [JSExport]
    public static string MonitorScripts(string json) => Runtime.MonitorScripts(json);
}
