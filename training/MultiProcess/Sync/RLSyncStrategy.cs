using Godot;
using GodotRL.Data;
using GodotRL.Distributed.Sync;

namespace GodotRL;

/// <summary>
/// How a learner takes its workers' steps, as an Inspector resource (<c>RLMultiProcess.Sync</c>). Each leaf holds its
/// settings and builds the core <see cref="SyncStrategy"/>; a researcher's own strategy is a subclass of that, plus a leaf
/// here when it needs Inspector settings. Empty on the node means the strategy of each behavior's algorithm; a set one
/// is used for the behaviors whose algorithms it <see cref="Serves"/>, and the others keep their algorithm's.
/// </summary>
[GlobalClass]
public abstract partial class RLSyncStrategy : Resource
{
    /// <summary>A new strategy with this resource's settings (one per behavior: a strategy keeps its own round).</summary>
    protected internal abstract SyncStrategy CreateStrategy();

    /// <summary>Whether a behavior whose store learns this way uses this strategy; every mode by default.</summary>
    protected internal virtual bool Serves(LearningMode mode) => true;

    /// <summary>The strategy of a behavior whose store learns this way: this one where it serves, else the mode's built-in.</summary>
    internal SyncStrategy For(LearningMode mode) => Serves(mode) ? CreateStrategy() : SyncStrategy.For(mode);
}
