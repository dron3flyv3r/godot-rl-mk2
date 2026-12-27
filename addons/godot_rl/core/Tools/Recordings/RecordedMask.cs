using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Actions;

namespace GodotRL.Tools;

/// <summary>Which choices an agent was allowed to make, as a recording has it: a byte for each choice of each choice action, in the order of the actions.</summary>
internal static class RecordedMask
{
    public static int BytesOf(ActionSpec actions) => actions.Branches.Sum(SizeOf);

    /// <summary>Nothing for an action of values.</summary>
    public static int SizeOf(ActionBranch branch) => branch.Kind == ActionBranchKind.Discrete ? branch.Size : 0;

    /// <summary>Where each action's choices start.</summary>
    public static int[] StartsOf(ActionSpec actions)
    {
        var starts = new int[actions.Branches.Count];
        for (int i = 1; i < starts.Length; i++) starts[i] = starts[i - 1] + SizeOf(actions.Branches[i - 1]);
        return starts;
    }

    /// <summary>One recorded mask in the layout a head reads: 1 for allowed, also where the recording says nothing.</summary>
    public static void Write(ReadOnlySpan<byte> recorded, ActionSpec actions, IReadOnlyList<int> starts, Span<float> mask)
    {
        mask.Fill(1f);
        foreach (var slot in actions.Layout.Slots)
        {
            int count = Math.Min(slot.MaskSize, SizeOf(actions.Branches[slot.Index]));
            for (int choice = 0; choice < count; choice++) mask[slot.Mask + choice] = recorded[starts[slot.Index] + choice] != 0 ? 1f : 0f;
        }
    }
}
