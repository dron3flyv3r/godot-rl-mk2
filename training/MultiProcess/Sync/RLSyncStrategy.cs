using Godot;
using GodotRL.Distributed.Sync;

namespace GodotRL;

/// <summary>
/// How a learner takes its workers' steps, as an Inspector resource (<c>RLMultiProcess.Sync</c>). Each leaf holds its
/// settings and builds the core <see cref="SyncStrategy"/>; a researcher's own strategy is a subclass of that, plus a leaf
/// here when it needs Inspector settings. Empty on the node means the strategy of each behavior's algorithm.
/// </summary>
[GlobalClass]
public abstract partial class RLSyncStrategy : Resource
{
    /// <summary>A new strategy with this resource's settings (one per behavior: a strategy keeps its own round).</summary>
    protected internal abstract SyncStrategy CreateStrategy();
}
