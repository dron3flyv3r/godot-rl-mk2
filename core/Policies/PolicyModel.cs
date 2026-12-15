using System;
using System.Collections.Generic;
using GodotRL.Actions;
using GodotRL.Diagnostics;
using GodotRL.Keys;
using GodotRL.NN;
using GodotRL.NN.Graphs;
using GodotRL.Observations;
using GodotRL.Tensors;

namespace GodotRL.Policies;

/// <summary>Per-row values of policy settings (temperature and outside settings), [rows] each.</summary>
public sealed class SettingValues
{
    public SettingValues(IReadOnlyList<Setting> settings) => throw new NotImplementedException();
    public IReadOnlyList<Setting> Settings => throw new NotImplementedException();
    public Tensor this[Setting setting] => throw new NotImplementedException();
    public bool Has(Setting setting) => throw new NotImplementedException();
}

/// <summary>The settings a policy exposes and their columns in the step table.</summary>
public sealed class SettingTable
{
    public SettingTable(IReadOnlyList<Setting> settings) => throw new NotImplementedException();
    public IReadOnlyList<Setting> Settings => throw new NotImplementedException();
    public SettingValues Gather(Data.StepTable rows) => throw new NotImplementedException();
}

/// <summary>Seam for memory: the per-agent recurrent state a policy carries. Size 0 in the core.</summary>
public sealed record StateSpec(int Size)
{
    public static StateSpec None { get; } = new(0);
}

/// <summary>A forward pass's inputs: observations (with tensor inputs), optional actions (critics), settings, state.</summary>
public readonly record struct PolicyInput(Tensor Observations, Tensor? Actions = null, SettingValues? Settings = null, Tensor? State = null);

/// <summary>A forward pass's outputs, by head.</summary>
public sealed class PolicyOutput
{
    internal PolicyOutput(GraphOutputs outputs, Tensor? state) => throw new NotImplementedException();
    public Tensor this[Head head] => throw new NotImplementedException();
    public bool Has(Head head) => throw new NotImplementedException();
    public Tensor? State => throw new NotImplementedException();
}

/// <summary>What a policy source is built against: observations, action layout, heads, settings, diagnostics.</summary>
public sealed record PolicyContext(
    ObservationSpec Observations,
    ActionLayout Actions,
    IReadOnlyList<Head> Heads,
    IReadOnlyList<Setting> Settings,
    DiagnosticList Diagnostics);

/// <summary>
/// The trainable policy: a module producing one output per head, with signature data. Algorithms see only this.
/// </summary>
public abstract class PolicyModel : Module<PolicyInput, PolicyOutput>
{
    public abstract ObservationSpec Observations { get; }
    public abstract ActionLayout Actions { get; }
    public abstract IReadOnlyList<Head> Heads { get; }
    public abstract StateSpec State { get; }
    /// <summary>The graph exported to the model file (heads marked exported only).</summary>
    public abstract NetworkGraph Graph { get; }

    /// <summary>Parameters of one branch group (actor or critic), for separate optimizers.</summary>
    public virtual IReadOnlyList<Tensor> ParametersOf(BranchGroup group) => throw new NotImplementedException();
}

/// <summary>Where a policy comes from: a network template, a graph, or custom code.</summary>
public abstract class PolicySource
{
    public abstract PolicyModel Build(PolicyContext context);

    public static implicit operator PolicySource(NetworkTemplate template) => new GraphPolicySource(template);
}

/// <summary>Compiles a template (or takes a graph) and builds a <see cref="GraphPolicy"/>.</summary>
public sealed class GraphPolicySource : PolicySource
{
    public GraphPolicySource(NetworkTemplate template) => Template = template;
    public GraphPolicySource(NetworkGraph graph) => Graph = graph;

    public NetworkTemplate? Template { get; }
    public NetworkGraph? Graph { get; }

    public override PolicyModel Build(PolicyContext context) => throw new NotImplementedException();
}

/// <summary>The policy built from a network graph.</summary>
public sealed class GraphPolicy : PolicyModel
{
    public GraphPolicy(NetworkGraph graph, PolicyContext context) => throw new NotImplementedException();

    public override ObservationSpec Observations => throw new NotImplementedException();
    public override ActionLayout Actions => throw new NotImplementedException();
    public override IReadOnlyList<Head> Heads => throw new NotImplementedException();
    public override StateSpec State => StateSpec.None;
    public override NetworkGraph Graph => throw new NotImplementedException();

    protected override PolicyOutput Compute(PolicyInput input, in ForwardContext ctx) => throw new NotImplementedException();
}
