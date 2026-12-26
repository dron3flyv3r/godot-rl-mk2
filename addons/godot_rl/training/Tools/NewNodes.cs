using System.Collections.Generic;
using System.Linq;
using Godot;

namespace GodotRL.Tools;

/// <summary>
/// The nodes that code of a view's author made since this object was. When that code throws, nobody else knows them, and a C# handler on
/// one of them would stay for good. Only for the length of one call on the main thread.
/// </summary>
sealed class NewNodes
{
    readonly HashSet<ulong> _before = [.. OutsideTheTree()];

    /// <summary>Frees those that are on no other node, with what is on them.</summary>
    public void Free()
    {
        foreach (ulong id in OutsideTheTree().Where(id => !_before.Contains(id)))
            if (GodotObject.InstanceFromId(id) is Node node && node.GetParent() is null) node.Free();
    }

    /// <summary>Not Node.GetOrphanNodeIds(): it gives C# the ids as int, which cuts them off (Godot 4.8).</summary>
    static IEnumerable<ulong> OutsideTheTree() =>
        ClassDB.ClassCallStatic(nameof(Node), "get_orphan_node_ids").AsGodotArray().Select(id => id.AsUInt64());
}
