using System;
using System.Linq;
using GodotRL.Diagnostics;

namespace GodotRL.Models.Renaming;

/// <summary>
/// A model file read under a network script's renames: when its network (observation fragments aside) is today's under
/// other names, its graph and weight blocks take today's ids and its signature today's network hash. The weights do not
/// move: only their names change.
/// </summary>
public static class ModelRenaming
{
    /// <summary>
    /// The model under today's names (the model itself when nothing moved); null, with the difference in
    /// <paramref name="diagnostics"/>, when it is not today's network. <paramref name="renames"/> traces the exported
    /// graph (<c>PolicyModel.Graph</c>), as a model holds it.
    /// </summary>
    public static ModelFile? Apply(ModelFile model, NetworkRenames renames, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(renames);
        ArgumentNullException.ThrowIfNull(diagnostics);
        var header = model.Header;
        var network = ObservationFragments.Strip(header.Graph);
        if (network.Hash() != header.Signature.NetworkHash)
        {
            diagnostics.Error(PolicySignature.NetworkDiffers, "graph",
                "The model's graph is not the network its signature names, so it cannot be matched to the network script; export it again.");
            return null;
        }
        if (renames.Match(network, diagnostics) is not { } match) return null;
        if (!match.Moved) return model;
        var blocks = header.Blocks.ToDictionary(b => match.WeightPath(b.Key), b => b.Value, StringComparer.Ordinal);
        var renamed = header with
        {
            Graph = match.Rename(header.Graph),
            Blocks = blocks,
            Signature = header.Signature with { NetworkHash = renames.Traced.Hash() },
        };
        return new ModelFile(renamed, model.Weights);
    }
}
