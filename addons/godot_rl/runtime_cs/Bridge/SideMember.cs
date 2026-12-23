namespace GodotRL.Bridge;

/// <summary>An agent of a match that begins: the instance ids of the side it plays for and of its behavior, and whether it plays from the start.</summary>
internal readonly record struct SideMember(long Side, long Behavior, bool Starts);
