using GodotRL.Actions;

namespace GodotRL.Tools;

/// <summary>An action of the tool's model. <see cref="Index"/> is its place in <see cref="ActionSpec.Branches"/> and <see cref="ActionLayout.Slots"/>.</summary>
public sealed record ActionRef(int Index, ActionBranch Branch)
{
    public string Label => string.IsNullOrEmpty(Branch.Name) ? $"Action {Index + 1}" : Branch.Name;
}
