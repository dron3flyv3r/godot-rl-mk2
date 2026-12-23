namespace GodotRL.Bridge;

/// <summary>
/// An environment (instance id) that began a match. How the one before ended: whether the game said so, and its sides, the
/// <paramref name="Sides"/> entries of <see cref="DecisionRequests.Places"/> from <paramref name="FirstPlace"/> on. Who is there now:
/// the <paramref name="Members"/> entries of <see cref="DecisionRequests.Members"/> from <paramref name="FirstMember"/> on.
/// </summary>
internal readonly record struct MatchStart(long Environment, bool Decided, int FirstPlace, int Sides, int FirstMember, int Members);
