using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Actions;

namespace GodotRL.Tools;

/// <summary>An action of the tool's first model.</summary>
public sealed class ActionRefOptionKind : ChoiceOptionKind<ActionRef>
{
    public override string Id => "action";
    public override string Label => "Action";

    protected override IEnumerable<ActionRef> Choices(ToolOptionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.Inputs.OfType<ModelNetwork>().FirstOrDefault() is { } model ? ActionsOf(model.Header.Actions) : [];
    }

    /// <summary>The name; an action without one has its place, which no name can look like.</summary>
    protected override string KeyOf(ActionRef value) => string.IsNullOrEmpty(value.Branch.Name) ? $"#{value.Index}" : value.Branch.Name;
    protected override string LabelOf(ActionRef value) => value.Label;

    internal static IEnumerable<ActionRef> ActionsOf(ActionSpec actions) => actions.Branches.Select((branch, i) => new ActionRef(i, branch));
}
