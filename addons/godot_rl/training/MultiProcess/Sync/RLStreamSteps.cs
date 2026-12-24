using Godot;
using GodotRL.Data;
using GodotRL.Distributed.Sync;

namespace GodotRL;

/// <summary>
/// Streaming: workers never wait, and the learner trains on steps as they arrive. For off-policy algorithms (SAC), which
/// already do this when <c>Sync</c> is empty. Runs do not repeat exactly.
/// <para>On-policy behaviors keep their synchronous rollouts. Arrival order decides the result.</para>
/// </summary>
[GlobalClass]
public partial class RLStreamSteps : RLSyncStrategy
{
    /// <summary>Steps taken with a policy more than this many updates old are thrown away.</summary>
    [Export(PropertyHint.Range, "0,64,1,or_greater")]
    public int MaxPolicyLag { get; set; } = StreamedSteps.DefaultMaxPolicyLag;

    /// <summary>Steps a worker collects before it sends them; 0 (the default) lets the number of workers decide.</summary>
    [Export(PropertyHint.Range, "0,4096,1,or_greater")]
    public int FragmentSteps { get; set; }

    protected internal override SyncStrategy CreateStrategy() => new StreamedSteps(MaxPolicyLag, FragmentSteps);

    protected internal override bool Serves(LearningMode mode) => mode == LearningMode.OffPolicy;
}
