using System;
using GodotRL.Diagnostics;
using GodotRL.Models.Renaming;
using GodotRL.Policies;

namespace GodotRL.Models;

/// <summary>
/// Loads a model file's weights into a trainable graph policy, read under the policy's renames
/// (<see cref="ModelRenaming"/>). The model must be the policy's network; the parts a model leaves out (critics) keep
/// their values.
/// </summary>
public static class ModelWeights
{
    /// <summary>False, with the reason in <paramref name="diagnostics"/>, when the model is not the policy's network.</summary>
    public static bool Load(GraphPolicy policy, ModelFile model, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(diagnostics);
        var problems = new DiagnosticList();
        var renamed = ModelRenaming.Apply(model, new NetworkRenames(policy.Graph, policy.Renames), problems);
        if (renamed is not null)
            foreach (var (path, tensor) in policy.Network.NamedTensors())
            {
                if (!renamed.Header.Blocks.TryGetValue(path, out var block)) continue;
                if (block.Count == tensor.Size) tensor.Write(renamed.Block(block.Offset, block.Count).Span);
                else problems.Error(ModelFile.BadHeader, "graph." + path, $"The model holds {block.Count} values; the policy's tensor holds {tensor.Size}.");
            }
        diagnostics.AddRange(problems);
        return renamed is not null && !problems.HasErrors;
    }
}
