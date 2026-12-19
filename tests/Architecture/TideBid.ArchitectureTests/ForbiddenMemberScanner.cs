using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;

namespace TideBid.ArchitectureTests;

internal static class ForbiddenMemberScanner
{
    private static readonly Dictionary<short, OpCode> _opCodesByValue = BuildOpCodeMap();

    internal static IReadOnlyList<Type> GetAllTypes(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        return assembly.GetTypes().SelectMany(GetSelfAndNestedTypes).ToArray();
    }

    internal static (IReadOnlyList<string> Violations, int ScannedMethods) FindForbiddenDateTimeCalls(IReadOnlyList<Assembly> assemblies)
    {
        ArgumentNullException.ThrowIfNull(assemblies);
        var violations = new List<string>();
        int scanned = 0;
        foreach (var assembly in assemblies)
        {
            foreach (var type in GetAllTypes(assembly))
            {
                foreach (var method in GetAllMethods(type))
                {
                    scanned++;
                    if (CallsForbiddenDateTimeMember(method))
                    {
                        violations.Add($"{assembly.GetName().Name}.{type.FullName}.{method.Name} calls DateTime or DateTimeOffset Now or UtcNow");
                    }
                }
            }
        }

        return (violations, scanned);
    }

    internal static (IReadOnlyList<string> Violations, int ScannedMethods) FindAsyncVoidMethods(IReadOnlyList<Assembly> assemblies)
    {
        ArgumentNullException.ThrowIfNull(assemblies);
        var violations = new List<string>();
        int scanned = 0;
        foreach (var assembly in assemblies)
        {
            foreach (var type in GetAllTypes(assembly))
            {
                foreach (var method in GetAllMethods(type))
                {
                    scanned++;
                    if (method is MethodInfo { ReturnType: var returnType }
                        && returnType == typeof(void)
                        && method.GetCustomAttribute<AsyncStateMachineAttribute>() is not null)
                    {
                        violations.Add($"{assembly.GetName().Name}.{type.FullName}.{method.Name} is async void");
                    }
                }
            }
        }

        return (violations, scanned);
    }

    private static Dictionary<short, OpCode> BuildOpCodeMap()
    {
        var map = new Dictionary<short, OpCode>();
        foreach (var field in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            if (field.GetValue(null) is OpCode opCode)
            {
                map[opCode.Value] = opCode;
            }
        }

        return map;
    }

    private static IEnumerable<Type> GetSelfAndNestedTypes(Type type)
    {
        yield return type;
        foreach (var nested in type.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
        {
            foreach (var descendant in GetSelfAndNestedTypes(nested))
            {
                yield return descendant;
            }
        }
    }

    private static IEnumerable<MethodBase> GetAllMethods(Type type)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        foreach (var method in type.GetMethods(flags))
        {
            yield return method;
        }

        foreach (var constructor in type.GetConstructors(flags))
        {
            yield return constructor;
        }
    }

    private static bool CallsForbiddenDateTimeMember(MethodBase method)
    {
        var body = method.GetMethodBody();
        if (body is null)
        {
            return false;
        }

        byte[] il = body.GetILAsByteArray() ?? [];
        int offset = 0;
        while (offset < il.Length)
        {
            short code = il[offset++];
            if (code == 0xFE)
            {
                if (offset >= il.Length)
                {
                    break;
                }

                code = (short)(0xFE00 | il[offset++]);
            }

            if (!_opCodesByValue.TryGetValue(code, out var opCode))
            {
                break;
            }

            int operandOffset = offset;
            if ((opCode == OpCodes.Call || opCode == OpCodes.Callvirt)
                && operandOffset + 4 <= il.Length
                && IsForbiddenDateTimeToken(method, BitConverter.ToInt32(il, operandOffset)))
            {
                return true;
            }

            int operandSize = GetOperandSize(opCode.OperandType, il, operandOffset);
            if (operandSize == 0 && opCode.OperandType != OperandType.InlineNone)
            {
                break;
            }

            offset += operandSize;
        }

        return false;
    }

    private static bool IsForbiddenDateTimeToken(MethodBase method, int token)
    {
        MemberInfo? member;
        try
        {
            var declaringType = method.DeclaringType;
            var typeArguments = declaringType?.GetGenericArguments() ?? Type.EmptyTypes;
            var methodArguments = method is MethodInfo methodInfo ? methodInfo.GetGenericArguments() : Type.EmptyTypes;
            member = method.Module.ResolveMember(token, typeArguments, methodArguments);
        } catch (ArgumentException)
        {
            return false;
        }

        if (member is not MethodBase called || called.DeclaringType is null)
        {
            return false;
        }

        string? declaringName = called.DeclaringType.FullName;
        bool isDateTime = string.Equals(declaringName, "System.DateTime", StringComparison.Ordinal)
            || string.Equals(declaringName, "System.DateTimeOffset", StringComparison.Ordinal);
        bool isForbiddenGetter = string.Equals(called.Name, "get_Now", StringComparison.Ordinal)
            || string.Equals(called.Name, "get_UtcNow", StringComparison.Ordinal);
        return isDateTime && isForbiddenGetter;
    }

    private static int GetOperandSize(OperandType operandType, byte[] il, int operandOffset)
    {
        return operandType switch
        {
            OperandType.InlineNone => 0,
            OperandType.ShortInlineI or OperandType.ShortInlineVar or OperandType.ShortInlineBrTarget => 1,
            OperandType.InlineVar => 2,
            OperandType.ShortInlineR => 4,
            OperandType.InlineI or OperandType.InlineBrTarget or OperandType.InlineField or OperandType.InlineType
                or OperandType.InlineTok or OperandType.InlineSig or OperandType.InlineMethod or OperandType.InlineString => 4,
            OperandType.InlineI8 or OperandType.InlineR => 8,
            OperandType.InlineSwitch => operandOffset + 4 <= il.Length
                ? 4 + (BitConverter.ToInt32(il, operandOffset) * 4) : 0,
            _ => 0,
        };
    }
}
