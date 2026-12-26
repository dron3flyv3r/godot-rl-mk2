using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using GodotRL.Config;
using GodotRL.Diagnostics;

namespace GodotRL.Tools;

/// <summary>Reads a tool's <c>[ToolAction]</c> methods, base class first.</summary>
internal static class ToolActionReader
{
    const BindingFlags Anywhere = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

    public static IReadOnlyList<ToolActionEntry> Read(Type type, DiagnosticList problems)
    {
        var actions = new Dictionary<string, ToolActionEntry>(StringComparer.Ordinal);
        foreach (var method in DeclaredMembers.MethodsBaseFirst(type, Anywhere))
        {
            if (method.GetCustomAttribute<ToolActionAttribute>(inherit: false) is not { } attribute) continue;
            if (!IsAction(method))
                problems.Error(ToolDeclarationCodes.BadAction, method.Name, $"An action is 'public Task {method.Name}(ToolRun run)'.");
            else if (!actions.TryGetValue(method.Name, out var known) || Overrides(method, known.Method))
                actions[method.Name] = new ToolActionEntry(method.Name, attribute.Label, method);
            else
                problems.Error(ToolDeclarationCodes.BadAction, method.Name, $"Two actions are named {method.Name}.");
        }
        return [.. actions.Values];
    }

    static bool IsAction(MethodInfo method) =>
        method is { IsPublic: true, IsStatic: false, IsGenericMethodDefinition: false }
        && typeof(Task).IsAssignableFrom(method.ReturnType)
        && method.GetParameters() is [var run] && run.ParameterType == typeof(ToolRun);

    static bool Overrides(MethodInfo method, MethodInfo known) => method.GetBaseDefinition() == known.GetBaseDefinition();
}
