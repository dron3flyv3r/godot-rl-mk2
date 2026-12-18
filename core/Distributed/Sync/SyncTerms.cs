namespace GodotRL.Distributed.Sync;

/// <summary>
/// What a worker must know of the learner's strategy for one behavior: whether it waits at a round's end or streams, the
/// oldest policy a fragment may come from, and the fragment size the strategy asks for (0: Auto, from the layout). The
/// learner sends them in its <c>SpecAnswer</c>, so the two sides of a behavior cannot pick different strategies.
/// </summary>
public readonly record struct SyncTerms(SyncKind Kind, int MaxPolicyLag, int FragmentSteps);
