using System.Collections.Generic;
using Godot;

namespace GodotRL.MultiProcess;

/// <summary>
/// The scene's arena copies nodes (<c>RLArenaCopies</c> and <c>RLArenaCopies3D</c>, reached through
/// <see cref="ArenaCopiesNode"/>), set to a copy count before their <c>_ready</c> builds the copies. A worker runs the
/// copies its layout says, whatever the scene holds.
/// </summary>
public static class ArenaCopies
{
    public static IReadOnlyList<ArenaCopiesNode> In(Node root)
    {
        var found = new List<ArenaCopiesNode>();
        Collect(root, found);
        return found;
    }

    public static void Set(Node root, int copies)
    {
        foreach (var node in In(root)) node.Copies = copies;
    }

    static void Collect(Node node, List<ArenaCopiesNode> found)
    {
        if (ArenaCopiesNode.Of(node) is { } copies) found.Add(copies);
        foreach (var child in node.GetChildren()) Collect(child, found);
    }
}
