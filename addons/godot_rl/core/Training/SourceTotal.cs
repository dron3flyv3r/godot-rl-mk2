using GodotRL.Keys;

namespace GodotRL.Training;

/// <summary>One reward source's total over an episode.</summary>
public readonly record struct SourceTotal(RewardSource Source, float Total);
