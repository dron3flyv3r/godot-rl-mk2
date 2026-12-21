using Godot;
using GodotRL.Bridge;

namespace GodotRL.MultiProcess;

/// <summary>
/// Typed access to an arena copies node (<c>RLArenaCopies</c> or <c>RLArenaCopies3D</c>, generated GDScript), through the
/// names of <see cref="RLContract.ArenaCopies"/> that the contract parity test keeps equal to the script's. C# never
/// names a member of the node by its own string.
/// </summary>
public sealed class ArenaCopiesNode
{
    ArenaCopiesNode(Node node) => Node = node;

    public Node Node { get; }

    /// <summary>The copy count the node builds when it becomes ready; set it before then (a worker's layout).</summary>
    public int Copies
    {
        get => Node.Get(RLContract.ArenaCopies.Copies).AsInt32();
        set => Node.Set(RLContract.ArenaCopies.Copies, value);
    }

    /// <summary>The copies node <paramref name="node"/> is; null when it is none.</summary>
    public static ArenaCopiesNode? Of(Node? node) =>
        node is not null && node.HasMethod(RLContract.ArenaCopies.Protocol) ? new ArenaCopiesNode(node) : null;

    /// <summary>The root of copy <paramref name="index"/> once the copies are built; null otherwise.</summary>
    public Node? CopyAt(int index) => Node.Call(RLContract.ArenaCopies.CopyAt, index).AsGodotObject() as Node;

    /// <summary>
    /// Which copy <paramref name="descendant"/> is in, and that copy's root: the index of the copy whose root is it or one
    /// of its ancestors below this node; -1 and null when it is in none.
    /// </summary>
    public int CopyOf(Node descendant, out Node? root)
    {
        root = ChildAbove(descendant);
        if (root is not null)
            for (int index = 0; CopyAt(index) is { } copy; index++)
                if (copy == root) return index;
        root = null;
        return -1;
    }

    /// <summary>This node's child that is <paramref name="descendant"/> or one of its ancestors; null when it is not below this node.</summary>
    Node? ChildAbove(Node descendant)
    {
        for (var cursor = descendant; cursor is not null; cursor = cursor.GetParent())
            if (cursor.GetParent() == Node) return cursor;
        return null;
    }

    /// <summary>The copies node nearest above <paramref name="node"/> (itself excluded); null when there is none.</summary>
    public static ArenaCopiesNode? Above(Node node)
    {
        for (var cursor = node.GetParent(); cursor is not null; cursor = cursor.GetParent())
            if (Of(cursor) is { } copies) return copies;
        return null;
    }
}
