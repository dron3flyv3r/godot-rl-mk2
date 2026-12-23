namespace GodotRL.SelfPlay;

/// <summary>A saved line-up as a sampler sees it: its id (it grows with age order), its rating now, and the step it was saved at.</summary>
public readonly record struct PoolEntry(int Id, float Rating, long Step);
