using System;
using GodotRL.Diagnostics;
using GodotRL.Policies;
using GodotRL.State;

namespace GodotRL.Models.Renaming;

/// <summary>
/// Resumes a checkpoint through a policy's renames: when the graph the checkpoint saved (<see cref="StoredNetwork"/>) is
/// the policy's whole graph under other names, the checkpoint counts as today's network and its state loads under
/// today's node ids. A checkpoint without a saved graph is checked by its signature alone.
/// </summary>
public sealed class CheckpointRenaming(GraphPolicy policy) : IStateMigration
{
    readonly NetworkRenames _renames = new((policy ?? throw new ArgumentNullException(nameof(policy))).Network.Graph, policy.Renames, policy.Language);

    public StateMigration? Migrate(PolicySignature saved, PolicySignature expected, StateReader state, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(saved);
        ArgumentNullException.ThrowIfNull(diagnostics);
        if (StoredNetwork.Read(state) is not { } stored || GraphPolicy.Exported(stored).Hash() != saved.NetworkHash) return null;
        if (_renames.Match(stored, diagnostics) is not { Moved: true } match) return null;
        return new StateMigration(saved with { NetworkHash = GraphPolicy.Exported(match.Graph).Hash() }, match.StateKey);
    }
}
