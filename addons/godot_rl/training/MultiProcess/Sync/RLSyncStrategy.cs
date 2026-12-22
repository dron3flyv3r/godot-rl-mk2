using Godot;
using GodotRL.Data;
using GodotRL.Distributed.Sync;

namespace GodotRL;

/// <summary>
/// When the learner takes the workers' steps and when it updates: the <c>Sync</c> resource of <c>RLMultiProcess</c>.
/// Subclass it to add a strategy to the Inspector.
/// <para>Each leaf holds its settings and builds the core <see cref="SyncStrategy"/>; a researcher's own strategy is a
/// subclass of that, plus a leaf here when it needs Inspector settings. Empty on the node means the strategy of each
/// behavior's algorithm; a set one is used for the behaviors whose algorithms it <see cref="Serves"/>, and the others keep
/// their algorithm's.</para>
/// </summary>
[GlobalClass]
public abstract partial class RLSyncStrategy : Resource
{
    /// <summary>Return a new strategy with this resource's settings. It is asked once for each behavior.</summary>
    protected internal abstract SyncStrategy CreateStrategy();

    /// <summary>Whether on-policy or off-policy behaviors use this strategy. Both do unless you override it; the others keep their algorithm's own.</summary>
    protected internal virtual bool Serves(LearningMode mode) => true;

    /// <summary>The strategy of a behavior whose store learns this way: this one where it serves, else the mode's built-in.</summary>
    internal SyncStrategy For(LearningMode mode) => Serves(mode) ? CreateStrategy() : SyncStrategy.For(mode);
}
