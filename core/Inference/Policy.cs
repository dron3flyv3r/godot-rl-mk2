using System;
using GodotRL.Actions;
using GodotRL.Diagnostics;
using GodotRL.Models;
using GodotRL.Seeding;

namespace GodotRL.Inference;

/// <summary>
/// A loaded <c>.rlmodel</c> on the C# fast path: kernel graph, action layout, normalizer fragment (in the graph).
/// Thread-confined; one per behavior.
/// </summary>
public sealed class Policy
{
    Policy(ModelFile model, KernelGraph graph)
    {
        Model = model;
        Graph = graph;
    }

    public ModelFile Model { get; }
    public KernelGraph Graph { get; }
    public ActionLayout Layout => Model.Header.Actions.Layout;

    public static Policy Load(string path, DiagnosticList diagnostics) => throw new NotImplementedException();
    public static Policy From(ModelFile model, DiagnosticList diagnostics) => throw new NotImplementedException();

    /// <summary>Observations [rows, obs] and masks to actions in agent units [rows, values].</summary>
    public void Act(ReadOnlySpan<float> observations, ReadOnlySpan<byte> masks, int rows, in ActMode mode, Rng rng, Span<float> actions) =>
        throw new NotImplementedException();

    /// <summary>The policy head's parameter rows (logits, means and log stds) for previews and Verify.</summary>
    public void Parameters(ReadOnlySpan<float> observations, int rows, Span<float> parameters) => throw new NotImplementedException();
}

/// <summary>One agent's convenience wrapper: holds its row buffers and rng.</summary>
public sealed class PolicyAgent
{
    public PolicyAgent(Policy policy, Rng rng) => throw new NotImplementedException();

    public Policy Policy => throw new NotImplementedException();
    public ActMode Mode { get; set; } = ActMode.Deterministic;
    public ReadOnlySpan<float> Act(ReadOnlySpan<float> observation, ReadOnlySpan<byte> mask) => throw new NotImplementedException();
}
