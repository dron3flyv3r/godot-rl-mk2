namespace GodotRL;

/// <summary>
/// The reset an episode begins after: the arena (an <c>RLEnvironment</c>'s instance id) and how many times it has
/// reset. An agent outside any arena is its own arena; its index is its episode count.
/// </summary>
public readonly record struct ArenaReset(ulong Arena, long Index);
