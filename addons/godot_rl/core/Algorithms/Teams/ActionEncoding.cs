using System;
using GodotRL.Actions;

namespace GodotRL.Algorithms.Teams;

/// <summary>An agent's action as input of a network: a choice as one value per option, a range as -1 to 1.</summary>
public sealed class ActionEncoding
{
    readonly ActionLayout _layout;

    public ActionEncoding(ActionLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        _layout = layout;
        foreach (var branch in layout.Spec.Branches) Size += branch.Size;
    }

    public int Size { get; }

    public void Write(ReadOnlySpan<float> action, Span<float> into)
    {
        int at = 0;
        foreach (var slot in _layout.Slots)
        {
            var branch = _layout.Spec.Branches[slot.Index];
            var encoded = into.Slice(at, branch.Size);
            if (branch.Kind == ActionBranchKind.Discrete)
            {
                encoded.Clear();
                encoded[(int)action[slot.Value]] = 1f;
            }
            else
                for (int i = 0; i < encoded.Length; i++) encoded[i] = slot.Range.ToUnit(action[slot.Value + i]);
            at += branch.Size;
        }
    }
}
