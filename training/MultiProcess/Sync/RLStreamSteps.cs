using Godot;
using GodotRL.Data;
using GodotRL.Distributed.Sync;

namespace GodotRL;

/// <summary>
/// Streamed steps: workers send fragments as they take them and the learner trains on what arrives. The default for
/// off-policy algorithms (SAC), and set here it tunes theirs; on-policy behaviors keep their synchronous rollouts. Runs are
/// not repeatable, because arrival order matters.
/// </summary>
[GlobalClass]
public partial class RLStreamSteps : RLSyncStrategy
{
    /// <summary>Fragments taken with weights more than this many versions old are dropped (and counted in the status).</summary>
    [Export(PropertyHint.Range, "0,64,1,or_greater")]
    public int MaxPolicyLag { get; set; } = 4;

    /// <summary>Steps a worker takes before it sends a fragment; 0 lets the layout decide.</summary>
    [Export(PropertyHint.Range, "0,4096,1,or_greater")]
    public int FragmentSteps { get; set; }

    protected internal override SyncStrategy CreateStrategy() => new StreamedSteps(MaxPolicyLag, FragmentSteps);

    protected internal override bool Serves(LearningMode mode) => mode == LearningMode.OffPolicy;
}
