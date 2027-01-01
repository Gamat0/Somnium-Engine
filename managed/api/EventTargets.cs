// SPDX-License-Identifier: MIT
using System.Reflection;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Somnium.Compiler")]

namespace Somnium.Events;

// O editor e o Player consultam a mesma lista explícita. Uma operação nova do
// motor não vira um destino de eventos apenas por ter sido declarada pública.
public static class EventTargets
{
    private static MethodInfo Action<T>(string name, params Type[] parameters) =>
        typeof(T).GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.ExactBinding,
            null, parameters, null) ?? throw new MissingMethodException(typeof(T).Name, name);

    private static MethodInfo Set<T>(string name) =>
        typeof(T).GetProperty(name, BindingFlags.Instance | BindingFlags.Public)?.GetSetMethod() ??
            throw new MissingMemberException(typeof(T).Name, name);

    internal static readonly Dictionary<string, MethodInfo[]> NativeMethods = new(StringComparer.Ordinal)
    {
        ["$GameObject"] = [
            Action<GameObject>(nameof(GameObject.SetActive), typeof(bool)),
            Set<GameObject>(nameof(GameObject.name)), Set<GameObject>(nameof(GameObject.tag))
        ],
        ["$Transform"] = [
            Set<Transform>(nameof(Transform.localPosition)), Set<Transform>(nameof(Transform.localScale)),
            Set<Transform>(nameof(Transform.localEulerAngles)), Set<Transform>(nameof(Transform.localRotation)),
            Action<Transform>(nameof(Transform.Rotate), typeof(Vector3)),
            Action<Transform>(nameof(Transform.Rotate), typeof(float), typeof(float), typeof(float)),
            Action<Transform>(nameof(Transform.LookAt), typeof(Vector3))
        ],
        ["$Light"] = [
            Set<Light>(nameof(Light.enabled)), Set<Light>(nameof(Light.intensity)),
            Set<Light>(nameof(Light.color)), Set<Light>(nameof(Light.range)),
            Set<Light>(nameof(Light.spotAngle)), Set<Light>(nameof(Light.innerSpotAngle)),
            Set<Light>(nameof(Light.shadowStrength))
        ],
        ["$HingeJoint"] = [
            Set<HingeJoint>(nameof(HingeJoint.useMotor)), Set<HingeJoint>(nameof(HingeJoint.useLimits)),
            Set<HingeJoint>(nameof(HingeJoint.useSpring)), Set<HingeJoint>(nameof(HingeJoint.useAcceleration))
        ],
        ["$HingeJoint2D"] = [
            Set<HingeJoint2D>(nameof(HingeJoint2D.useMotor)), Set<HingeJoint2D>(nameof(HingeJoint2D.useLimits)),
            Set<HingeJoint2D>(nameof(HingeJoint2D.useConnectedAnchor))
        ],
        ["$AudioSource"] = [Action<AudioSource>(nameof(AudioSource.Play)), Action<AudioSource>(nameof(AudioSource.Stop))],
        ["$Renderer"] = [
            Set<Renderer>(nameof(Renderer.enabled)), Set<Renderer>(nameof(Renderer.opacity)),
            Set<Renderer>(nameof(Renderer.color)), Set<Renderer>(nameof(Renderer.forceRenderingOff)),
            Set<Renderer>(nameof(Renderer.receiveShadows))
        ],
        ["$Animator"] = [
            Action<Animator>(nameof(Animator.Play)), Action<Animator>(nameof(Animator.SetTrigger), typeof(string)),
            Action<Animator>(nameof(Animator.ResetTrigger), typeof(string)),
            Action<Animator>(nameof(Animator.SetFloat), typeof(string), typeof(float)),
            Action<Animator>(nameof(Animator.SetInteger), typeof(string), typeof(int)),
            Action<Animator>(nameof(Animator.SetBool), typeof(string), typeof(bool))
        ],
        ["$UIElement"] = [Set<UIElement>(nameof(UIElement.text))],
        ["$Camera"] = [
            Set<Camera>(nameof(Camera.enabled)), Set<Camera>(nameof(Camera.fieldOfView)),
            Set<Camera>(nameof(Camera.orthographic)), Set<Camera>(nameof(Camera.orthographicSize)),
            Set<Camera>(nameof(Camera.nearClipPlane)), Set<Camera>(nameof(Camera.farClipPlane)),
            Set<Camera>(nameof(Camera.cullingMask))
        ],
        ["$Volume"] = [
            Set<Volume>(nameof(Volume.enabled)), Set<Volume>(nameof(Volume.weight)), Set<Volume>(nameof(Volume.isGlobal)),
            Set<Volume>(nameof(Volume.blendDistance)), Set<Volume>(nameof(Volume.priority))
        ]
    };

    public static Type? NativeType(string name) =>
        NativeMethods.TryGetValue(name, out var methods) ? methods[0].DeclaringType : null;

    public static bool Allows(Type targetType, string methodName, params Type[] parameterTypes)
    {
        if (targetType == typeof(MeshRenderer) || targetType == typeof(SpriteRenderer)) targetType = typeof(Renderer);
        return NativeMethods.TryGetValue("$" + targetType.Name, out var methods) &&
            methods.Any(m => m.DeclaringType == targetType && m.Name == methodName &&
                m.GetParameters().Select(p => p.ParameterType).SequenceEqual(parameterTypes));
    }

    public static bool Allows(MethodInfo method)
    {
        if (method.DeclaringType is not { } owner || !owner.IsSubclassOf(typeof(SomniumBehaviour)) ||
            !method.IsPublic || method.IsStatic || method.IsGenericMethod || method.ContainsGenericParameters ||
            method.IsAbstract || method.ReturnType != typeof(void) ||
            (method.Attributes & MethodAttributes.PinvokeImpl) != 0 ||
            (method.GetMethodImplementationFlags() & (MethodImplAttributes.CodeTypeMask |
                MethodImplAttributes.InternalCall | MethodImplAttributes.Unmanaged | MethodImplAttributes.ForwardRef)) != 0 ||
            (method.CallingConvention & CallingConventions.VarArgs) != 0 ||
            method.IsDefined(typeof(ObsoleteAttribute), false) ||
            method.IsDefined(typeof(AsyncStateMachineAttribute), false)) return false;
        var parameters = method.GetParameters();
        if (parameters.Length > 4 || parameters.Any(p => p.ParameterType.IsByRef ||
            p.ParameterType.IsByRefLike || p.ParameterType.IsPointer || p.ParameterType.IsFunctionPointer)) return false;
        if (!method.IsSpecialName) return true;
        if (!method.Name.StartsWith("set_", StringComparison.Ordinal) ||
            method.ReturnParameter.GetRequiredCustomModifiers().Contains(typeof(IsExternalInit))) return false;
        return owner.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
            .Any(p => p.SetMethod == method && p.GetIndexParameters().Length == 0 && !p.IsDefined(typeof(ObsoleteAttribute), false));
    }

    // Os nomes são dados do projeto, independentes da versão do assembly e do
    // uso de aliases C#. Roslyn chama NamedType sem carregar o código do jogo.
    public static string TypeName(Type type)
    {
        if (type.IsArray) return TypeName(type.GetElementType()!) + "[" + new string(',', type.GetArrayRank() - 1) + "]";
        var definition = type.IsGenericType ? type.GetGenericTypeDefinition() : type;
        return NamedType(definition.FullName ?? definition.Name, definition.Assembly == typeof(GameObject).Assembly,
            type.GetGenericArguments().Select(TypeName).ToArray());
    }

    internal static string NamedType(string fullName, bool api, string[] arguments)
    {
        if (api && fullName.StartsWith("Somnium.", StringComparison.Ordinal)) fullName = fullName[8..];
        if (arguments.Length == 0) return fullName switch
        {
            "System.Boolean" => "bool", "System.Byte" => "byte", "System.SByte" => "sbyte",
            "System.Char" => "char", "System.String" => "string", "System.Object" => "object",
            "System.Single" => "float", "System.Double" => "double", "System.Decimal" => "decimal",
            "System.Int16" => "short", "System.UInt16" => "ushort", "System.Int32" => "int",
            "System.UInt32" => "uint", "System.Int64" => "long", "System.UInt64" => "ulong",
            _ => fullName.Replace('+', '.')
        };
        if (fullName == "System.Nullable`1") return arguments[0] + "?";
        var parts = fullName.Split('+');
        int start = 0;
        for (int i = 0; i < parts.Length; i++)
        {
            int marker = parts[i].LastIndexOf('`');
            if (marker < 0) continue;
            int count = int.Parse(parts[i].AsSpan(marker + 1), System.Globalization.CultureInfo.InvariantCulture);
            parts[i] = parts[i][..marker] + "<" + string.Join(", ", arguments, start, count) + ">";
            start += count;
        }
        return string.Join(".", parts);
    }
}
