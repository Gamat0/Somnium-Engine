// SPDX-License-Identifier: MIT
using System.Reflection;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Text.Json;
using System.Text.Json.Nodes;
using Somnium.Editor;

namespace Somnium.VM;

public static partial class Bridge
{
    [JSExport] public static void AddToolReference(byte[] data)=>Compiler.Builder.ToolReference(data);
    [JSExport] public static string CompileTools(string json)=>Compiler.Builder.Build(json,true);

    // Somente uma ação explícita do usuário entra nesta função, em processo descartável.
    [JSExport] public static string RunEditorCommand(string assembly,string json)
    {
        var request=JsonNode.Parse(json)!.AsObject();
        var path=request["path"]!.ToString();
        var values=request["values"]!.AsObject();
        var plugin=Assembly.Load(Convert.FromBase64String(assembly));
        var method=plugin.GetTypes().SelectMany(t=>t.GetMethods(BindingFlags.Public|BindingFlags.Static|BindingFlags.DeclaredOnly))
            .Single(m=>m.GetCustomAttribute<MenuItemAttribute>()?.Path==path);
        var context=new EditorContext(request);
        var inputs=new List<object?>{context};
        foreach(var p in method.GetParameters().Skip(1)){
            var node=values[p.Name!];
            inputs.Add(node==null?p.DefaultValue:node.Deserialize(p.ParameterType));
        }
        try{method.Invoke(null,inputs.ToArray());}
        catch(TargetInvocationException e){throw new InvalidOperationException(path+" · "+(e.InnerException?.Message??e.Message));}
        return context.Result();
    }
}
