using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace GodotRL.Tools;

/// <summary>One <c>[Input]</c> property.</summary>
/// <param name="StartsWith">See <see cref="InputAttribute.StartsWith"/>.</param>
public sealed record ToolInputEntry(string Name, string Label, PropertyInfo Property, ToolInputKind Kind, bool IsOptional, bool IsList, bool Follow,
                                    InputFilterAttribute? Filter = null, int StartsWith = 0)
{
    /// <summary>What the kind offers for the subject and the property takes.</summary>
    public IReadOnlyList<ToolCandidate> Candidates(ToolSubject subject) =>
        Filter is null ? Kind.Candidates(subject) : [.. Kind.Candidates(subject).Where(candidate => Filter.Takes(candidate, subject))];

    /// <summary>What the tool works on until the user chooses.</summary>
    public IReadOnlyList<ToolCandidate> Start(IReadOnlyList<ToolCandidate> offered) => IsList && StartsWith == 0 ? offered : [.. offered.Take(IsList ? StartsWith : 1)];

    /// <summary>Why there are none.</summary>
    public string NoneReason(ToolSubject subject) => Filter is null || Kind.Candidates(subject).Count == 0 ? Kind.NoneReason(subject) : Filter.Reason;
}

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
