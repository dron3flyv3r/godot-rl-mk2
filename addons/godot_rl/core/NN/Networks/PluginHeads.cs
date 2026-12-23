using System;
using System.Collections.Generic;
using System.Globalization;
using GodotRL.Actions;
using GodotRL.Keys;
using GodotRL.NN.Layers;

namespace GodotRL.NN.Networks;

/// <summary>
/// The nodes the plugin puts on a body's features for one head, the same for every network: a head of a fixed size is
/// one linear node (a value or Q head); a head sized by the actions is the layout's parameter row, per branch its
/// computed values from a linear node (<c>policy_move</c>) and its learned ones (a Gaussian's log std) from a trained
/// constant (<c>policy_move_learned</c>), joined by a concat with the head's id.
/// </summary>
public static class PluginHeads
{
    /// <summary>A head's node id: its name with '.' and '/' as '_' (node ids are weight path parts).</summary>
    public static string NodeName(Head head)
    {
        ArgumentNullException.ThrowIfNull(head);
        return head.Name.Replace('.', '_').Replace('/', '_');
    }

    /// <summary>The linear node of one action's computed parameters.</summary>
    public static string ComputedNode(Head head, ActionLayout actions, int action)
    {
        ArgumentNullException.ThrowIfNull(actions);
        return NodeName(head) + "_" + (actions.Spec.Branches[action].Name ?? "b" + action.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>The constant node of one action's learned parameters.</summary>
    public static string LearnedNode(Head head, ActionLayout actions, int action) => ComputedNode(head, actions, action) + "_learned";

    /// <summary>The head's nodes in graph order, reading <paramref name="features"/>; the last one is the head's output.</summary>
    public static IReadOnlyList<HeadNode> For(Head head, string features, ActionLayout actions)
    {
        ArgumentNullException.ThrowIfNull(head);
        ArgumentNullException.ThrowIfNull(actions);
        string id = NodeName(head);
        if (head.Size is { } size) return [new HeadNode(id, new LinearSettings(size), [features])];
        var nodes = new List<HeadNode>();
        var parts = new List<string>();
        foreach (var slot in actions.Slots)
        {
            var branch = actions.Spec.Branches[slot.Index];
            var source = slot.Head.ParameterSource(branch);
            string part = ComputedNode(head, actions, slot.Index);
            if (source.Computed > 0)
            {
                nodes.Add(new HeadNode(part, new LinearSettings(source.Computed), [features]));
                parts.Add(part);
            }
            if (source.Learned > 0)
            {
                nodes.Add(new HeadNode(LearnedNode(head, actions, slot.Index), new ConstantSettings(source.Learned, Trainable: true), []));
                parts.Add(LearnedNode(head, actions, slot.Index));
            }
        }
        nodes.Add(new HeadNode(id, new ConcatSettings(), parts));
        return nodes;
    }
}
