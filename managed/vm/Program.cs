// SPDX-License-Identifier: MIT
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
namespace Somnium.VM;

[SupportedOSPlatform("browser")]
public static partial class Bridge
{
    public static void Main() { }

    [JSImport("command", "somnium")]
    private static partial string Command(string op, string id, string text, double x, double y, double z);

    [JSExport] public static void AddReference(byte[] data) => Somnium.Compiler.Builder.Reference(data);
    [JSExport] public static string Compile(string json) => Somnium.Compiler.Builder.Build(json);
    [JSExport] public static string PortSources(string json) => Somnium.Compiler.Builder.PortSources(json);
    [JSExport] public static string EditorTool(string command, string json) => Editor.SceneTools.Run(command, json);
    [JSExport]
    public static void Load(string assembly)
    {
        Runtime.Call = Command;
        Runtime.Load(Convert.FromBase64String(assembly));
    }
    [JSExport] public static void Reset() => Runtime.Reset();
    [JSExport] public static void Sync(string json) => Runtime.Sync(json);
    [JSExport] public static void Remove(string id) => Runtime.Remove(id);
    [JSExport] public static void Tick(double dt, double time, int frame) => Runtime.Tick(dt, time, frame);
    [JSExport] public static void Late() => Runtime.Late();
    [JSExport] public static void Event(string id, string kind, string other) => Runtime.Event(id, kind, other);
}
