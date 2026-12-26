using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Diagnostics;

namespace GodotRL.Tools;

/// <summary>The toolbox's headings, found by the class a tool names.</summary>
internal sealed class ToolGroups(IReadOnlyList<ToolGroup> groups)
{
    /// <summary>The group a tool asks for, <see cref="Other"/> when it names none; null, and reported, when there is no such group.</summary>
    public ToolGroup? Of(Type? asked, DiagnosticList problems)
    {
        var wanted = asked ?? typeof(Other);
        var group = groups.FirstOrDefault(g => g.GetType() == wanted);
        if (group is null)
            problems.Error(ToolDeclarationCodes.BadGroup, nameof(RLToolAttribute.Group), typeof(ToolGroup).IsAssignableFrom(wanted)
                ? $"{wanted.Name} is not in the toolbox: a group is a public, non-abstract class without constructor parameters, with a valid id."
                : $"{wanted.Name} does not derive from ToolGroup.");
        return group;
    }
}
