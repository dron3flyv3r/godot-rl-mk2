using System.Collections.Generic;

namespace GodotRL.Bridge;

/// <summary>
/// The live agent groups the Academy reads its agents from: the GDScript group when a GDScript agent exists
/// (<see cref="GdStepperProxy.Find"/>) and every group that joined. Another language's group (the C# agent twin's)
/// joins when its first agent enters the tree and leaves when its last one exits, so finding its agents needs no
/// edit to the Academy.
/// </summary>
internal static class AgentGroups
{
    static readonly List<IAgentGroup> s_joined = new();
    static readonly List<IAgentGroup> s_live = new();

    /// <summary>Changes whenever a group joins or leaves.</summary>
    public static int Version { get; private set; }

    /// <summary>The GDScript group first (when one exists), then the joined groups in join order. Reused list.</summary>
    public static IReadOnlyList<IAgentGroup> Live
    {
        get
        {
            s_live.Clear();
            if (GdStepperProxy.Find() is { } gd) s_live.Add(gd);
            s_live.AddRange(s_joined);
            return s_live;
        }
    }

    public static void Join(IAgentGroup group)
    {
        if (s_joined.Contains(group)) return;
        s_joined.Add(group);
        Version++;
    }

    public static void Leave(IAgentGroup group)
    {
        if (s_joined.Remove(group)) Version++;
    }
}
