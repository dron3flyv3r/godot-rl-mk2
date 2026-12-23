using System;
using System.Collections.Generic;
using GodotRL.Actions;
using GodotRL.Config;
using GodotRL.Data;
using GodotRL.Devices;
using GodotRL.Diagnostics;
using GodotRL.Keys;
using GodotRL.Optim;
using GodotRL.Policies;
using GodotRL.Seeding;
using GodotRL.State;
using GodotRL.Teams;
using GodotRL.Tensors;
using GodotRL.Training;

namespace GodotRL.Algorithms;

/// <summary>
/// What an algorithm's constructor gets, valid during the constructor only (afterwards every member throws
/// <see cref="Sealed"/>). Everything an algorithm offers the session is declared here: columns, optimizers,
/// loss groups, provided loss values, knobs and stateful parts.
/// </summary>
public sealed class AlgorithmSetup
{
    public static readonly DiagnosticCode Sealed = new("algorithm.setup_sealed", Severity.Error,
        "An algorithm used its AlgorithmSetup after its constructor.",
        "Use the setup only inside the algorithm's constructor (in code that extends GodotRL).");
    public static readonly DiagnosticCode DuplicateGroup = new("algorithm.duplicate_loss_group", Severity.Error,
        "An algorithm declares a loss group twice.",
        "Declare each loss group once (in code that extends GodotRL).");

    readonly AlgorithmHost _host;
    readonly Rng _rng;
    bool _sealed;
    int _samplers;

    internal AlgorithmSetup(AlgorithmHost host, Rng rng)
    {
        _host = host;
        _rng = rng;
    }

    public PolicyModel Policy => Open()._host.Policy;
    public ActionLayout Actions => Open()._host.Layout;
    public Device Device => Open()._host.Device;
    /// <summary>The algorithm's own stream (<c>algorithm</c>).</summary>
    public Rng Rng => Open()._rng;
    /// <summary>Open: blocks declare their columns here; the trainer freezes it after the store is created.</summary>
    public StepSpec Steps => Open()._host.Steps;
    /// <summary>Where the algorithm registers its stateful parts (target networks, a learned temperature).</summary>
    public StateTree State => Open()._host.State;

    /// <summary>
    /// A second policy of the same structure (a target network): built from the same <see cref="PolicySource"/>
    /// and <see cref="PolicyContext"/> as <see cref="Policy"/>, weights copied from it, gradients off, registered in
    /// <see cref="State"/> under <paramref name="stableName"/>. Keep it in sync with <c>Module.CopyFrom</c> or
    /// <c>Module.LerpFrom</c>; read only the heads it needs through <see cref="PolicyInput.Heads"/>.
    /// </summary>
    public PolicyModel PolicyCopy(string stableName)
    {
        Open();
        var copy = _host.Source.Build(_host.PolicyContext);
        copy.CopyFrom(_host.Policy);
        foreach (var parameter in copy.Parameters()) parameter.RequiresGrad = false;
        return _host.State.Add(stableName, copy);
    }

    /// <summary>The trainer's knobs; <see cref="Knob"/> declares one.</summary>
    public KnobSet Knobs => Open()._host.Knobs;

    /// <summary>
    /// Offers a live float hyperparameter with <paramref name="schedule"/> as its base value (read at the
    /// session's clock). Keep the control: <c>Update</c> reads it through <see cref="UpdateContext.Value{T}"/>,
    /// <c>Choose</c> through <see cref="KnobControl{T}.Value"/> (DQN's epsilon).
    /// </summary>
    public KnobControl<float> Knob(Knob<float> knob, Schedule schedule)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        return Knob(knob, clock => (float)schedule.At(clock));
    }

    public KnobControl<T> Knob<T>(Knob<T> knob, Func<TrainingClock, T> baseValue) where T : unmanaged, IComparable<T>
    {
        var control = Open()._host.Knobs.Declare(knob, baseValue);
        control.Advance(_host.Clock);
        return control;
    }

    /// <summary>
    /// The optimizer <paramref name="config"/> builds over <paramref name="parameters"/>, registered in <see cref="State"/> as
    /// <paramref name="slot"/>'s state name. It steps at the config's learning-rate schedule; the slot's knob, when it has
    /// one, offers that rate live. <see cref="UpdateContext.Step"/> clips to the config's gradient norm and records the norm
    /// under the slot's metric.
    /// </summary>
    public Optimizer Optimizer(OptimizerSlot slot, OptimizerConfig config, IReadOnlyList<Tensor> parameters)
    {
        ArgumentNullException.ThrowIfNull(slot);
        ArgumentNullException.ThrowIfNull(config);
        Open();
        var learningRate = slot.LearningRate is { } knob ? Knob(knob, config.LearningRate) : null;
        var optimizer = config.Create(parameters, (float)config.LearningRate.At(_host.Clock));
        _host.State.Add(slot.StateName, optimizer);
        _host.Optimizers.Add(new OptimizerEntry(optimizer, slot, config, learningRate));
        return optimizer;
    }

    /// <summary>The policy comes from a trained model (<see cref="Training.TrainerContext.Start"/>), so an algorithm may begin more careful.</summary>
    public bool StartsTrained => Open()._host.StartsTrained;

    /// <summary>
    /// Weights of the algorithm's own that must stand still with the policy at the start of a run from a model, because they
    /// follow from how it acts (<see cref="HeldWeights"/>).
    /// </summary>
    public void HoldWithPolicy(IEnumerable<Tensor> weights) => Open()._host.Held.Add(weights);

    /// <summary>
    /// The team of every agent as it decided, for an algorithm that learns from teammates: their observations and actions,
    /// who played and what the team was paid (<see cref="Teams.TeamRecord"/>). It adds the <see cref="Teams.TeamColumns"/> to the steps.
    /// </summary>
    public TeamRecord Team()
    {
        Open();
        if (_host.Team is { } team) return team;
        var alone = new TeamRole(_host.Behavior, _host.Policy.Observations, _host.Layout, slots: 1);
        return _host.Team = _host.TeamSpec is { } spec
            ? new TeamRecord(spec, _host.Steps, _host.TicksPerDecision)
            : new TeamRecord(TeamSpec.Alone(alone), _host.Steps);
    }

    /// <summary>A group of <paramref name="defaults"/>, then the config's loss terms of this group, in list order.</summary>
    public LossGroup LossGroup(LossGroupKey key, params LossTerm[] defaults)
    {
        ArgumentNullException.ThrowIfNull(key);
        Open();
        foreach (var existing in _host.Groups)
            if (existing.Key.Equals(key)) throw DiagnosticException.Of(DuplicateGroup, key.Name, $"The loss group '{key.Name}' is declared twice.");
        var group = new LossGroup(key, _host);
        foreach (var term in defaults) group.Add(term);
        foreach (var term in _host.Config.LossTerms)
            if (term.Group.Equals(key)) group.Add(term);
        _host.Groups.Add(group);
        return group;
    }

    public void Provide(LossValue value, Func<LossBatch, Tensor> compute)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(compute);
        Open()._host.Provided.Add((value, compute));
    }

    /// <summary>
    /// Minibatches of about <paramref name="batchSize"/> rows: a <see cref="ShuffleSampler"/> for a policy without
    /// memory, a <see cref="SequenceSampler"/>(<paramref name="sequenceLength"/>, batchSize / sequenceLength) for one
    /// with memory (<c>Policy.State.Size &gt; 0</c>). <see cref="LossBatch"/> unrolls the sequences, so an algorithm
    /// written against this call trains either kind of policy unchanged. A sampler with state (the shuffle's running
    /// permutation) goes into <see cref="State"/> as <c>minibatches</c>, <c>minibatches_1</c>, ….
    /// </summary>
    public ISampler<ExperienceStore> Minibatches(int batchSize, int sequenceLength = 16)
    {
        ISampler<ExperienceStore> sampler = Open()._host.Policy.State.HasMemory
            ? new SequenceSampler(sequenceLength, Math.Max(1, batchSize / sequenceLength))
            : new ShuffleSampler(batchSize);
        if (sampler is IStateful stateful) _host.State.Add(NumberedName("minibatches", _samplers), stateful);
        _samplers++;
        return sampler;
    }

    /// <summary><paramref name="name"/> for the first, then <c>name_1</c>, <c>name_2</c>, ….</summary>
    static string NumberedName(string name, int index) =>
        index == 0 ? name : name + "_" + index.ToString(System.Globalization.CultureInfo.InvariantCulture);

    internal void Seal() => _sealed = true;

    AlgorithmSetup Open() =>
        _sealed ? throw DiagnosticException.Of(Sealed, "setup", "The algorithm setup is valid during the algorithm's constructor only.") : this;
}

/// <summary>An optimizer made by <see cref="AlgorithmSetup.Optimizer"/>: its slot, its config and the slot's learning-rate knob.</summary>
internal sealed record OptimizerEntry(Optimizer Optimizer, OptimizerSlot Slot, OptimizerConfig Config, KnobControl<float>? LearningRate)
{
    /// <summary>The optimizer never steps below this rate: a schedule decaying to 0 still moves the weights.</summary>
    public const float MinLearningRate = 1e-8f;

    public float LearningRateAt(in TrainingClock clock) =>
        MathF.Max(MinLearningRate, LearningRate?.Value ?? (float)Config.LearningRate.At(clock));
}

/// <summary>What an algorithm runs against: the trainer's policy, columns, state and the parts the setup declared.</summary>
internal sealed class AlgorithmHost(AlgorithmConfig config, PolicySource source, PolicyContext policyContext, PolicyModel policy,
                                    Device device, StepSpec steps, StateTree state, KnobSet knobs)
{
    public AlgorithmConfig Config { get; } = config;
    public PolicySource Source { get; } = source;
    public PolicyContext PolicyContext { get; } = policyContext;
    public PolicyModel Policy { get; } = policy;
    public ActionLayout Layout => PolicyContext.Actions;
    public Device Device { get; } = device;
    public StepSpec Steps { get; } = steps;
    public StateTree State { get; } = state;
    public KnobSet Knobs { get; } = knobs;
    public TrainingClock Clock { get; set; }
    /// <summary>The weights that stand still at the start of a run from a trained model.</summary>
    public HeldWeights Held { get; init; } = new(policy, 0);
    public bool StartsTrained { get; init; }
    public string Behavior { get; init; } = "";
    /// <summary>The teams the scene has the behavior play in; null when nobody told the trainer.</summary>
    public TeamSpec? TeamSpec { get; init; }
    /// <summary>Null when the game asks for decisions.</summary>
    public int? TicksPerDecision { get; init; } = 1;
    /// <summary>Set when the algorithm asked for its agents' teams.</summary>
    public TeamRecord? Team { get; set; }
    public List<LossGroup> Groups { get; } = new();
    public List<OptimizerEntry> Optimizers { get; } = new();
    public List<(LossValue Value, Func<LossBatch, Tensor> Compute)> Provided { get; } = new();
    /// <summary>True while an update runs: loss terms and knobs refuse changes.</summary>
    public bool Updating { get; set; }

    public OptimizerEntry? EntryOf(Optimizer optimizer)
    {
        foreach (var entry in Optimizers)
            if (ReferenceEquals(entry.Optimizer, optimizer)) return entry;
        return null;
    }

    public bool HasHead(Head head)
    {
        foreach (var declared in Policy.Heads)
            if (declared.Equals(head)) return true;
        return false;
    }
}
