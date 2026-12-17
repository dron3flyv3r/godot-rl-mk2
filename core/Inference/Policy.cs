using System;
using System.Collections.Generic;
using GodotRL.Actions;
using GodotRL.Diagnostics;
using GodotRL.Keys;
using GodotRL.Models;
using GodotRL.Seeding;

namespace GodotRL.Inference;

/// <summary>
/// A loaded <c>.rlmodel</c> on the C# fast path: kernel graph, action layout, normalizer fragment (in the graph).
/// Thread-confined; one per behavior.
/// </summary>
public sealed class Policy
{
    public static readonly DiagnosticCode Mismatch = new("inference.mismatch", Severity.Error,
        "A model's network does not fit its own observations or actions.",
        "Export the model again from its run; if it persists, this points at a bug in GodotRL or in an extension, not in your game: report it with the full message.");

    float[] _freshState = [];
    float[] _discardedState = [];

    Policy(ModelFile model, KernelGraph graph)
    {
        Model = model;
        Graph = graph;
    }

    public ModelFile Model { get; }
    public KernelGraph Graph { get; }
    public ActionLayout Layout => Model.Header.Actions.Layout;

    /// <summary>Reads and builds; throws a <see cref="DiagnosticException"/> (also written to <paramref name="diagnostics"/>) when it cannot.</summary>
    public static Policy Load(string path, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        var model = ModelFile.Read(path, diagnostics);
        return model is not null ? From(model, diagnostics) : throw new DiagnosticException(diagnostics);
    }

    public static Policy From(ModelFile model, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(diagnostics);
        var found = new DiagnosticList();
        var header = model.Header;
        var used = new HashSet<string>(StringComparer.Ordinal);
        var graph = new KernelGraph(header.Graph, path =>
        {
            if (!header.Blocks.TryGetValue(path, out var b)) return default;
            used.Add(path);
            return model.Block(b.Offset, b.Count);
        }, found);
        foreach (var path in header.Blocks.Keys)
            if (!used.Contains(path)) found.Error(Mismatch, "graph.nodes." + path, "No kernel reads these weights.");
        CheckInputs(header, found);
        if (graph.InputSize != header.Observations.TotalSize)
            found.Error(Mismatch, "graph.inputs", $"The graph reads {graph.InputSize} values per row; the observation has {header.Observations.TotalSize}.");
        if (header.Graph.FindOutput(Std.Heads.Policy) is null)
            found.Error(Mismatch, "graph.outputs", "The graph has no 'policy' output.");
        else if (!found.HasErrors && graph.OutputSize(Std.Heads.Policy) != header.Actions.Layout.ParameterSize)
            found.Error(Mismatch, "graph.outputs.policy",
                $"The policy output has {graph.OutputSize(Std.Heads.Policy)} values; the actions need {header.Actions.Layout.ParameterSize}.");
        diagnostics.AddRange(found);
        if (found.HasErrors) throw new DiagnosticException(found);
        return new Policy(model, graph);
    }

    static void CheckInputs(ModelHeader header, DiagnosticList diagnostics)
    {
        var inputs = header.Observations.Inputs;
        var graphInputs = header.Graph.Inputs;
        bool same = inputs.Count == graphInputs.Count;
        for (int i = 0; same && i < inputs.Count; i++) same = inputs[i].Name == graphInputs[i].Name;
        if (!same) diagnostics.Error(Mismatch, "graph.inputs", "The graph inputs are not the observation inputs in order.");
    }

    /// <summary>Floats of one agent's memory state (<see cref="KernelGraph.StateSize"/>); 0 without memory.</summary>
    public int StateSize => Graph.StateSize;

    /// <summary>
    /// Observations [rows, obs] and masks to actions in agent units [rows, values]. With memory, reads
    /// <paramref name="state"/> and writes <paramref name="nextState"/> ([rows, StateSize]; empty without).
    /// An empty <paramref name="masks"/> allows every choice.
    /// </summary>
    public void Act(ReadOnlySpan<float> observations, ReadOnlySpan<byte> masks, ReadOnlySpan<float> state, Span<float> nextState,
                    int rows, in ActMode mode, Rng rng, Span<float> actions)
    {
        Graph.Run(observations, state, nextState, rows);
        var parameters = Graph.Output(Std.Heads.Policy);
        var layout = Layout;
        int parameterSize = layout.ParameterSize, maskSize = layout.MaskSize, valueSize = layout.ValueSize;
        for (int r = 0; r < rows; r++)
        {
            var row = parameters.Slice(r * parameterSize, parameterSize);
            var mask = masks.IsEmpty ? masks : masks.Slice(r * maskSize, maskSize);
            var action = actions.Slice(r * valueSize, valueSize);
            foreach (ref readonly var slot in layout.Slots)
                slot.Kernel.Act(row.Slice(slot.Params, slot.ParamSize), mask.IsEmpty ? mask : mask.Slice(slot.Mask, slot.MaskSize),
                                mode, rng, action.Slice(slot.Value, slot.ValueSize));
        }
    }

    /// <summary>The policy head's parameter rows (logits, means and log stds) for previews and Verify; memory starts fresh.</summary>
    public void Parameters(ReadOnlySpan<float> observations, int rows, Span<float> parameters)
    {
        int stateValues = rows * StateSize;
        if (_freshState.Length < stateValues)
        {
            _freshState = new float[stateValues];
            _discardedState = new float[stateValues];
        }
        Graph.ResetState(_freshState, rows);
        Graph.Run(observations, _freshState.AsSpan(0, stateValues), _discardedState.AsSpan(0, stateValues), rows);
        Graph.Output(Std.Heads.Policy).CopyTo(parameters);
    }
}

/// <summary>One agent's use of a policy: its row buffers, rng, settings and its own memory state.</summary>
public sealed class PolicyAgent
{
    readonly Rng _rng;
    readonly float[] _action;
    float[] _state;
    float[] _nextState;

    public PolicyAgent(Policy policy, Rng rng)
    {
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(rng);
        Policy = policy;
        _rng = rng;
        _action = new float[policy.Layout.ValueSize];
        _state = new float[policy.StateSize];
        _nextState = new float[policy.StateSize];
        ResetMemory();
    }

    public Policy Policy { get; }
    public ActMode Mode { get; set; } = ActMode.Deterministic;
    /// <summary>The agent's memory state; empty without memory.</summary>
    public ReadOnlySpan<float> State => _state;

    /// <summary>Acts and keeps the next state. The returned values are the agent's own buffer, overwritten by the next call.</summary>
    public ReadOnlySpan<float> Act(ReadOnlySpan<float> observation, ReadOnlySpan<byte> mask)
    {
        Policy.Act(observation, mask, _state, _nextState, 1, Mode, _rng, _action);
        (_state, _nextState) = (_nextState, _state);
        return _action;
    }

    /// <summary>A fresh state at an episode start (the agent's memory reset).</summary>
    public void ResetMemory() => Policy.Graph.ResetState(_state, 1);
}
