using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Actions;
using GodotRL.Diagnostics;
using GodotRL.Keys;
using GodotRL.NN;
using GodotRL.NN.Graphs;
using GodotRL.NN.Layers;
using GodotRL.Observations;
using GodotRL.Tensors;

namespace GodotRL.Policies;

/// <summary>The settings a policy exposes and their columns in the step table.</summary>
public sealed class SettingTable
{
    readonly Setting[] _settings;
    readonly SettingValues _values;

    public SettingTable(IReadOnlyList<Setting> settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings.ToArray();
        _values = new SettingValues(_settings);
    }

    public IReadOnlyList<Setting> Settings => _settings;

    /// <summary>Each setting's stored per-row values (<see cref="Setting.Column"/>); the returned object is reused.</summary>
    public SettingValues Gather(Data.StepTable rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        foreach (var setting in _settings) _values.Set(setting, rows.Tensor(setting.Column));
        return _values;
    }
}

/// <summary>
/// The per-agent recurrent state a policy carries: the sum of its memory layers' state sizes (0 without memory,
/// as in every core network).
/// </summary>
public sealed record StateSpec(int Size)
{
    public static StateSpec None { get; } = new(0);
    public bool HasMemory => Size > 0;
}

/// <summary>
/// A forward pass's inputs: observations (with tensor inputs), optional actions (critics that read them), settings,
/// for a policy with memory the state [rows, state size] and episode starts [rows] (1 resets the state), and
/// optionally the heads to compute (null = all; a target-Q forward skips the actor).
/// </summary>
public readonly record struct PolicyInput(Tensor Observations, Tensor? Actions = null, SettingValues? Settings = null,
                                          Tensor? State = null, Tensor? EpisodeStart = null,
                                          IReadOnlyList<Head>? Heads = null);

/// <summary>
/// A forward pass's outputs, by head: its own, so it stays valid while later passes run (in a scope of an arena that
/// reuses tensors, until the scope ends).
/// </summary>
public sealed class PolicyOutput
{
    GraphOutputs _outputs;

    internal PolicyOutput(GraphOutputs outputs) => _outputs = outputs;

    internal PolicyOutput Holding(GraphOutputs outputs)
    {
        _outputs = outputs;
        return this;
    }

    public Tensor this[Head head] => _outputs[head];
    public bool Has(Head head) => _outputs.TryGet(head, out _);
    public Tensor? State => _outputs.State;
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

    /// <summary>Parameters of one branch group (actor or critic), for separate optimizers. Without groups: all of them.</summary>
    public virtual IReadOnlyList<Tensor> ParametersOf(BranchGroup group) => Parameters();
}

/// <summary>Where a policy comes from: a network script, a graph, or custom code.</summary>
public abstract class PolicySource
{
    public abstract PolicyModel Build(PolicyContext context);

    public static implicit operator PolicySource(NN.Networks.Network network) => new NetworkPolicySource(network);
}

/// <summary>Builds a <see cref="GraphPolicy"/> from a graph made by hand (a test, a tool); a network script is traced instead.</summary>
public sealed class GraphPolicySource(NetworkGraph graph) : PolicySource
{
    public NetworkGraph Graph { get; } = graph ?? throw new ArgumentNullException(nameof(graph));

    public override PolicyModel Build(PolicyContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return new GraphPolicy(Graph, context);
    }
}

/// <summary>
/// The policy built from a network graph. Its network is one child per node, so weight paths are
/// <c>network.&lt;node&gt;.&lt;param&gt;</c>; each observation input reads its slice of the observation row.
/// </summary>
public sealed class GraphPolicy : PolicyModel
{
    readonly GraphNetwork _network;
    readonly PolicyContext _context;
    readonly NetworkGraph _exported;
    readonly (int Offset, int Size, bool IsAction)[] _inputs;
    readonly Tensor[] _inputValues;
    readonly ScopedReuse<PolicyOutput> _outputs;

    public GraphPolicy(NetworkGraph graph, PolicyContext context)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        var diagnostics = new DiagnosticList();
        graph.Analyze(context.Heads, context.Actions, diagnostics);
        context.Diagnostics.AddRange(diagnostics);
        diagnostics.ThrowIfErrors();
        _network = new GraphNetwork(graph);
        _exported = Exported(graph);
        _inputs = graph.Inputs.Select(input => InputSlice(input, context)).ToArray();
        _inputValues = new Tensor[_inputs.Length];
        _outputs = new ScopedReuse<PolicyOutput>(() => new PolicyOutput(null!));
    }

    /// <summary>The graph built into modules; its tensors are the policy's weights by <c>node.param</c>.</summary>
    public GraphNetwork Network => _network;
    public override ObservationSpec Observations => _context.Observations;
    public override ActionLayout Actions => _context.Actions;
    public override IReadOnlyList<Head> Heads => _context.Heads;
    /// <summary>From the graph's memory nodes (<c>LayerReport.StateSize</c> of each); <see cref="StateSpec.None"/> without any.</summary>
    public override StateSpec State => _network.StateSize > 0 ? new StateSpec(_network.StateSize) : StateSpec.None;
    public override NetworkGraph Graph => _exported;
    /// <summary>The network script's renames (old module path to today's), which a saved model or checkpoint is loaded through.</summary>
    public IReadOnlyList<NN.Networks.PathRename> Renames { get; init; } = [];
    /// <summary>The language of the network script, which a rename suggestion is written in.</summary>
    public NN.Networks.NetworkLanguage Language { get; init; } = NN.Networks.NetworkLanguage.CSharp;

    public override IReadOnlyList<Tensor> ParametersOf(BranchGroup group)
    {
        var parameters = new List<Tensor>();
        foreach (var (id, module) in _network.NamedChildren())
        {
            var node = _network.Graph.FindNode(id);
            var branch = node?.Info?.Branch ?? BranchGroup.Shared;
            if (branch == group) parameters.AddRange(module.Parameters());
        }
        return parameters;
    }

    protected override PolicyOutput Compute(PolicyInput input, in ForwardContext ctx)
    {
        var observations = input.Observations;
        int total = _context.Observations.TotalSize;
        for (int i = 0; i < _inputs.Length; i++)
        {
            var (offset, size, isAction) = _inputs[i];
            _inputValues[i] = (isAction ? input.Actions
                : offset == 0 && size == total ? observations
                : observations.SliceLast(offset, size))!;
        }
        var inputs = _inputValues.Length == 1 ? new LayerInputs(_inputValues[0]) : new LayerInputs(_inputValues);
        var outputs = _network.Forward(new GraphNetworkInput(inputs, input.State, input.EpisodeStart, input.Heads), ctx);
        return _outputs.Next().Holding(outputs);
    }

    static (int, int, bool) InputSlice(GraphInput input, PolicyContext context)
    {
        if (input.Name == ObservationKey.Action.Name) return (0, context.Actions.ValueSize, true);
        var key = context.Observations.Inputs.FirstOrDefault(k => k.Name == input.Name)
                  ?? throw DiagnosticException.Of(NetworkGraph.BadNode, "inputs." + input.Id, $"The observation has no input '{input.Name}'.");
        return (context.Observations.OffsetOf(key), context.Observations.ShapeOf(key).Size, false);
    }

    /// <summary>
    /// The exported heads and every node they read, in graph order. Every observation input stays, read or not: a model's
    /// inputs are the observation, in order. A head's extra input (the action) stays only when an exported head reads it.
    /// </summary>
    public static NetworkGraph Exported(NetworkGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var outputs = graph.Outputs.Where(o => o.Head.Exported).ToArray();
        var keep = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<string>(outputs.Select(o => o.Node));
        while (pending.Count > 0)
        {
            string id = pending.Pop();
            if (!keep.Add(id)) continue;
            if (graph.FindNode(id) is { } node)
                foreach (var source in node.Inputs) pending.Push(source);
        }
        var extras = graph.Outputs.SelectMany(o => o.Head.ExtraInputs).Select(k => k.Name).ToHashSet(StringComparer.Ordinal);
        return new NetworkGraph(graph.Inputs.Where(i => keep.Contains(i.Id) || !extras.Contains(i.Id)).ToArray(),
                                graph.Nodes.Where(n => keep.Contains(n.Id)).ToArray(), outputs) { Sharing = graph.Sharing };
    }
}
