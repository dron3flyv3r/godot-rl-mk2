using System;
using System.Collections.Generic;
using System.Reflection;

namespace GodotRL.Tools;

/// <summary>One <c>[Input]</c> property.</summary>
public sealed record ToolInputEntry(string Name, string Label, PropertyInfo Property, ToolInputKind Kind, bool IsOptional, bool IsList, bool Follow);

/// <summary>One <c>[Option]</c> property.</summary>
public sealed record ToolOptionEntry(string Name, string Label, PropertyInfo Property, ToolOptionKind Kind, bool IsOptional, OptionAttribute Attribute)
{
    /// <summary>The control its page shows for it.</summary>
    public ToolOptionControl Control => Kind.Control == ToolOptionControl.Choice && Attribute.Look == OptionLook.Buttons ? ToolOptionControl.Buttons : Kind.Control;
}

/// <summary>One <c>[ToolAction]</c> method.</summary>
public sealed record ToolActionEntry(string Name, string Label, MethodInfo Method);

/// <summary>What a tool class declares, read once by reflection. Names are the C# names.</summary>
public sealed record ToolSchema(Type ToolType, IReadOnlyList<ToolInputEntry> Inputs, IReadOnlyList<ToolOptionEntry> Options, IReadOnlyList<ToolActionEntry> Actions)
{
    /// <summary>The tool has an <see cref="RLTool.Arrange"/> of its own, so which options its page shows is known only once it is prepared.</summary>
    internal bool ArrangesOptions { get; } =
        ToolType.GetMethod(nameof(RLTool.Arrange), BindingFlags.Instance | BindingFlags.NonPublic, [typeof(OptionForm)])?.DeclaringType != typeof(RLTool);
}
