using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using GodotRL.Diagnostics;
using GodotRL.NN.Graphs;
using GodotRL.NN.Networks;

namespace GodotRL.Models.Renaming;

/// <summary>
/// The one rule every loader of a saved network follows (models, checkpoints): a saved graph is today's network when it
/// is the traced graph, or when it becomes the traced graph node for node, with the same hash, once the script's
/// renames move its ids. A rename that names nothing saved is <c>network.stale_rename</c>; a graph that still differs is
/// <c>signature.network</c>, listing the missing and extra paths and, when only names differ, the renames that would
/// load it.
/// </summary>
public sealed class NetworkRenames
{
    public NetworkRenames(NetworkGraph traced, IReadOnlyList<PathRename> renames, NetworkLanguage language)
    {
        Traced = traced ?? throw new ArgumentNullException(nameof(traced));
        Renames = renames ?? throw new ArgumentNullException(nameof(renames));
        Language = language ?? throw new ArgumentNullException(nameof(language));
    }

    /// <summary>Today's graph, as traced from the script.</summary>
    public NetworkGraph Traced { get; }
    public IReadOnlyList<PathRename> Renames { get; }
    /// <summary>The script's language: a suggested rename is written in it.</summary>
    public NetworkLanguage Language { get; }

    /// <summary>The saved graph under the renames, without comparing it to <see cref="Traced"/>.</summary>
    public RenamedGraph Apply(NetworkGraph saved) => GraphRenamer.Apply(saved, Renames, GraphRenamer.PathsOf(Traced));

    /// <summary>The saved graph under today's ids, or null (with the difference in <paramref name="diagnostics"/>) when it is not today's network.</summary>
    public RenamedGraph? Match(NetworkGraph saved, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(saved);
        ArgumentNullException.ThrowIfNull(diagnostics);
        var renamed = Apply(saved);
        foreach (var rename in renamed.Unused)
            diagnostics.Warn(NetworkCodes.StaleRename, "network.renames." + rename.From,
                $"The rename of '{rename.From}' (now '{rename.To}') names nothing in the saved network; remove it once no model you use was trained before it.");
        string traced = Traced.Hash();
        if (saved.Hash() == traced) return renamed.Unmoved();
        if (renamed.Graph.Hash() == traced) return renamed;
        diagnostics.Error(Models.PolicySignature.NetworkDiffers, "network", Describe(saved, renamed.Graph));
        return null;
    }

    string Describe(NetworkGraph saved, NetworkGraph renamed)
    {
        var difference = GraphDifference.Of(renamed, Traced);
        var suggestions = Suggest(saved);
        var text = new StringBuilder(suggestions.Count > 0
            ? "The saved network differs from the network script only by names."
            : "The saved network is not the network script's.");
        if (difference.Missing.Count > 0) text.Append(" In the script, not saved: ").AppendJoin(", ", difference.Missing).Append('.');
        if (difference.Extra.Count > 0) text.Append(" Saved, not in the script: ").AppendJoin(", ", difference.Extra).Append('.');
        if (difference.Changed.Count > 0) text.Append(" Changed: ").AppendJoin(", ", difference.Changed).Append('.');
        if (difference.InputsDiffer) text.Append(" The inputs differ.");
        if (difference.HeadsDiffer) text.Append(" The heads differ.");
        if (suggestions.Count > 0)
            text.Append(" To load it, ").Append(Language.RenamesMethod).Append(" returns: ")
                .AppendJoin(", ", suggestions.Select(s => s.In(Language))).Append('.');
        return text.ToString();
    }

    /// <summary>
    /// The renames that load <paramref name="saved"/> when it is today's network under other names: each moved node's
    /// paths with their shared tail cut off (<c>body.layers.0</c> → <c>torso.layers.0</c> is <c>body</c> → <c>torso</c>),
    /// else node by node; empty when neither loads it.
    /// </summary>
    public IReadOnlyList<RenameSuggestion> Suggest(NetworkGraph saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (GraphDifference.Moves(saved, Traced) is not { } moves) return [];
        if (moves.Any(m => m.Saved.Info is not { Part: GraphPart.Body } || m.Traced.Info is not { Part: GraphPart.Body })) return [];
        var paths = moves.Select(m => new RenameSuggestion(m.Saved.Info!.Path, m.Traced.Info!.Path)).Distinct().ToArray();
        var roots = paths.Select(Root).Distinct().ToArray();
        foreach (var candidate in new[] { roots, paths })
            if (candidate.Select(s => s.From).Distinct(StringComparer.Ordinal).Count() == candidate.Length && Loads(saved, candidate))
                return candidate;
        return [];
    }

    bool Loads(NetworkGraph saved, IReadOnlyList<RenameSuggestion> suggestions)
    {
        var renames = suggestions.Select(s => new PathRename(s.From, s.To)).ToArray();
        return GraphRenamer.Apply(saved, renames, GraphRenamer.PathsOf(Traced)).Graph.Hash() == Traced.Hash();
    }

    static RenameSuggestion Root(RenameSuggestion move)
    {
        var from = move.From.Split('.');
        var to = move.To.Split('.');
        int shared = 0;
        while (shared < from.Length - 1 && shared < to.Length - 1 && from[^(shared + 1)] == to[^(shared + 1)]) shared++;
        return new RenameSuggestion(string.Join('.', from[..^shared]), string.Join('.', to[..^shared]));
    }
}
