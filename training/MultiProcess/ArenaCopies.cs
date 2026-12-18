using System.Collections.Generic;
using Godot;

namespace GodotRL.Training.MultiProcess;

/// <summary>
/// The scene's <c>RLArenaCopies</c> nodes (2D and 3D), found by what they offer rather than by class, and set to a copy
/// count before their <c>_ready</c> builds the copies. A worker runs the copies its layout says, whatever the scene holds.
/// </summary>
public static class ArenaCopies
{
    static readonly StringName MakesTrainingCopy = "training_copy_of", Count = "copies";

    public static IReadOnlyList<Node> In(Node root)
    {
        var found = new List<Node>();
        Collect(root, found);
        return found;
    }

    public static void Set(Node root, int copies)
    {
        foreach (var node in In(root)) node.Set(Count, copies);
    }

    static void Collect(Node node, List<Node> found)
    {
        if (node.HasMethod(MakesTrainingCopy) && node.Get(Count).VariantType == Variant.Type.Int) found.Add(node);
        foreach (var child in node.GetChildren()) Collect(child, found);
    }
}
