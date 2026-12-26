using System;
using System.Collections.Generic;
using GodotRL.Actions;
using GodotRL.Config;
using GodotRL.Data;
using GodotRL.Diagnostics;
using GodotRL.Discovery;
using GodotRL.Distributed;
using GodotRL.Keys;
using GodotRL.Models;
using GodotRL.Models.Starting;
using GodotRL.Policies;
using GodotRL.Seeding;
using GodotRL.State;
using GodotRL.Tensors;
using GodotRL.Training;

namespace GodotRL.Algorithms;

/// <summary>
/// The <see cref="ITrainer"/> for every <see cref="Algorithm"/>. Reads only <see cref="AlgorithmConfig"/>'s base
/// members and the shared <see cref="OnPolicyConfig.Floor"/>, so a new algorithm needs no change here.
/// <para>Build: policy from <c>config.Policy</c>, else <c>context.Network</c>, else <c>config.DefaultNetwork</c>
/// (the source is kept for <see cref="AlgorithmSetup.PolicyCopy"/>); transforms = an <see cref="ObservationNormalizer"/>
/// when <c>NormalizeObservations</c>, then <c>config.Transforms</c>, then <c>context.Transforms</c>; the algorithm
/// through its <see cref="AlgorithmKind"/>; each transform's <c>Declare</c>; the step spec freezes; the store
/// (<c>CreateStore</c>, its <see cref="StoreSpec.MinStepsPerAgent"/> the config's floor resolved against the algorithm's
/// <see cref="IStepFloor"/>); then transforms get <c>Setup</c>. When <c>Policy.State.Size &gt; 0</c> the spec also holds
/// <c>Std.Columns.State</c> (the state the step was decided with) and <c>Std.Columns.MemoryReset</c> (1 on an
/// episode's first step).</para>
/// <para>One decision tick (<see cref="Decide"/>), in this order: 0 the batch is checked (<see cref="StepCheck"/>: images from 0
/// to 1, a choice under every mask) and refused with a <see cref="DiagnosticException"/> before anything changes, so the
/// trainer can still be saved; 1 each <see cref="ObservationTransform"/>
/// observes the batch's <c>Observation</c> then <c>FinalObservation</c>; 2 the log closes each row with an
/// outcome (reward, outcome, and <c>Std.Columns.NextObservation</c> when the spec has it: the next decision's
/// observation on a continued step, the final observation on a terminated or truncated one; every ended step
/// ships its final observation), truncated rows go to <c>OnTruncated</c>; 3 the rows closed this tick go to each
/// transform's <c>OnSteps</c>; 4 policy forward and <c>Choose</c>; with memory, the forward reads each agent's
/// state (zeros on an episode's first step) and the trainer keeps the next state per agent; 5 the log opens the
/// new rows (observation, action, mask, settings, stored heads, state, memory reset).</para>
/// <para><see cref="EndSteps"/> runs steps 1 to 3 alone for terminated or truncated steps whose agents do not
/// decide now (an agent waiting for its arena mates, or leaving): only <c>FinalObservation</c> is observed.</para>
/// <para>The agents that decide are counted (<see cref="ActiveAgents"/>, until they leave) and passed to the store's
/// <c>Ready</c>; a <see cref="Rollout"/> waits for every one of them × its floor. <see cref="Get{T}"/> offers the
/// <see cref="ActiveAgents"/> (the learner sets their <see cref="ActiveAgents.Total"/>) and, over a rollout, the
/// <see cref="IUpdateSize"/>.</para>
/// <para>One update (<see cref="Update"/>), when <c>store.Ready(status)</c>: <c>Prepare(log)</c>, cut the log into
/// the store, add waiting fragments, each transform's <c>OnUpdate</c> with the new steps, the algorithm's
/// <c>Update</c>, <c>store.AfterUpdate()</c>. A worker runs <c>Prepare(log)</c> too, then cuts a fragment
/// (<see cref="TakeSteps"/>) and never updates: hooks run where acting runs.</para>
/// <para>With memory, a <see cref="LossBatch"/> over a <see cref="SequencePlan"/> runs the policy step by step over
/// each sequence from the stored <c>State</c> of its first row, resetting where <c>MemoryReset</c> is 1; padded
/// slots are dropped after the unroll, so loss terms see real rows only.</para>
/// <para><see cref="State"/> holds everything the next update depends on: policy, optimizers, rngs, store,
/// transforms, knob overrides, the log's open and closed steps, each agent's memory, waiting fragments and the
/// counters. A trainer loaded from it and given the same batches makes the same updates bit for bit. A game that
/// restarts its episodes after a resume sends <c>Start</c> = 1 with outcome <c>Continued</c>: an agent's step
/// still open from before the save is then dropped, as if the agent had left.</para>
/// </summary>
public sealed class AlgorithmTrainer : ITrainer
{
    public static readonly DiagnosticCode MissingFinalObservation = new("algorithm.missing_final_observation", Severity.Error,
        "An ended step reached the trainer without its final observation.",
        "This points at a bug in GodotRL or in an extension, not in your game: report it with the full message.");
    public static readonly DiagnosticCode NoAllowedAction = new("algorithm.no_allowed_action", Severity.Error,
        "An action mask allowed no choice of an action during training.",
        "Leave at least one choice of each action allowed when you forbid choices.");

    internal static readonly Setting[] PolicySettings = [Std.Settings.Temperature];

    readonly TrainerContext _context;
    readonly AlgorithmHost _host;
    readonly ExperienceStore _store;
    readonly StepTransform[] _transforms;
    readonly ObservationTransform[] _observers;
    readonly StepLog _log;
    readonly DecisionTick _tick;
    readonly Rng _updateRng;
    readonly MetricFrame _frame = new();
    readonly UpdateContext _update;
    readonly TensorArena _updateArena = new();
    readonly TrainerCounters _counters = new();
    readonly StateTree _snapshotParts = new();
    readonly DiagnosticList _diagnostics = new();
    readonly WaitingFragments _fragments;
    readonly StepTable _added;
    readonly ActiveAgents _agents = new();
    readonly RolloutUpdateSize? _updateSize;
    readonly ModelStart? _start;

    public AlgorithmTrainer(AlgorithmConfig config, TrainerContext context) : this(config, context, AlgorithmKind.For(config)) { }

    internal AlgorithmTrainer(AlgorithmConfig config, TrainerContext context, AlgorithmKind kind)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(kind);
        _context = context;
        var seeds = context.Seeds;
        var traits = kind.Traits;
        config.Check(_diagnostics);
        CheckLossTermGroups(config, traits, _diagnostics);
        var plan = PolicyPlan.For(config, traits, context.Observation, context.Actions, context.Network, _diagnostics);
        _diagnostics.ThrowIfErrors();
        var (policyContext, source, _) = plan!;
        var policy = source.Build(policyContext);
        _diagnostics.ThrowIfErrors();
        traits.CheckMemory(policy.State.Size, _diagnostics);
        _diagnostics.ThrowIfErrors();
        PolicyInit.Default(policy, seeds.Spawn("init").Rng());
        if (context.Start is { } model) _start = ModelStart.Into(policy, model, WarmUpOf(model, traits), context.Conditions, _diagnostics);
        _diagnostics.ThrowIfErrors();

        State = new StateTree();
        State.Add("policy", policy);
        _snapshotParts.Add("policy", policy);
        var rngs = State.Child("rng");
        var steps = TrainerColumns(policy, policyContext.Actions);
        Knobs = new KnobSet();
        _host = new AlgorithmHost(config, source, policyContext, policy, context.Device, steps, State.Child("algorithm"), Knobs)
        {
            Clock = new TrainingClock(0, context.TotalSteps, 0),
            Held = State.Add("warm_up", new HeldWeights(policy, WarmUpOf(context.Start, traits)), optional: true),
            StartsTrained = context.Start is not null,
            Behavior = context.Behavior,
            TeamSpec = context.Team,
            TicksPerDecision = context.Conditions is { OnRequest: true } ? null : context.Conditions?.DecisionPeriod ?? 1,
        };

        var setup = new AlgorithmSetup(_host, rngs.Add("algorithm", seeds.Spawn("algorithm").Rng()));
        Algorithm = kind.Create(config, setup);
        setup.Seal();

        _transforms = TransformsOf(config, context);
        foreach (var transform in _transforms) transform.Declare(steps);
        steps.Freeze();
        var floor = (config as OnPolicyConfig)?.Floor ?? StepFloor.Off;
        var storeSpec = new StoreSpec(steps, 1, rngs.Add("store", seeds.Spawn("store").Rng()))
        {
            MinStepsPerAgent = floor.Resolve(Algorithm as IStepFloor),
        };
        _store = State.Add("store", Algorithm.CreateStoreUntyped(storeSpec));
        if (_store is Rollout rollout)
            _updateSize = new RolloutUpdateSize(rollout, _agents, floor.Mode, context.Behavior, Updates(context.Role));
        SetUpTransforms(steps, seeds.Spawn("transforms"));
        _observers = ObserversOf(_transforms);
        _start?.Into(_observers, context.Observation, _diagnostics);
        _diagnostics.ThrowIfErrors();

        Knobs.Advance(_host.Clock);
        State.Add("knobs", Knobs);
        _log = State.Add("log", new StepLog(steps, 1, 64));
        _fragments = State.Add("fragments", new WaitingFragments(steps, _host.Team));
        if (_host.Team is { } team) State.Add("team", team);
        _added = StepTable.Stored(steps, 64);
        _tick = new DecisionTick(_host, _log, Algorithm, _transforms, _observers, _counters, rngs.Add("act", seeds.Spawn("act").Rng()));
        State.Add("memory", _tick.Memory);
        State.Add("agents", _agents, optional: true);
        State.Add("counters", _counters);
        _counters.Host = _host;
        _counters.Loaded = AfterLoad;
        _updateRng = rngs.Add("update", seeds.Spawn("update").Rng());
        _update = new UpdateContext(_host, _updateRng, _frame, _updateArena);
    }

    public Algorithm Algorithm { get; }
    public PolicyModel Policy => _host.Policy;
    public KnobSet Knobs { get; }
    public StateTree State { get; }

    /// <summary><c>store.Ready(new StorageStatus(newSteps, store.Count, UpdateCount) { Agents = active agents })</c>.</summary>
    public bool ReadyToUpdate =>
        _store.Ready(new StorageStatus(PendingSteps, _store.Count, UpdateCount) { Agents = _agents.Count });
    public long TotalSteps => _counters.TotalSteps;
    public int UpdateCount => _counters.Updates;
    /// <summary>Closed steps waiting for the next update: the log's and the added fragments'.</summary>
    public int PendingSteps => _log.ClosedCount + _fragments.Rows;
    /// <summary>The store's cadence as set; a rollout may wait for more (<see cref="IUpdateSize.UsedPerUpdate"/>).</summary>
    public int StepsPerUpdate => _store.StepsPerUpdate;
    public PolicySignature Signature => PolicySignature.Of(Policy, PolicySettings);

    /// <summary>The acting side's log of open and closed steps (read-only use: tests and diagnostics).</summary>
    internal StepLog Log => _log;
    internal ExperienceStore Store => _store;
    internal AlgorithmHost Host => _host;
    internal MetricFrame Frame => _frame;
    /// <summary>The context of the last update (its <see cref="UpdateContext.StoppedBy"/>).</summary>
    internal UpdateContext UpdateContext => _update;
    internal System.Collections.Generic.IReadOnlyList<StepTransform> Transforms => _transforms;

    public void Decide(DecisionBatch batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        _tick.Run(batch);
        _agents.Saw(batch.Rows.Column(Std.Columns.Agent));
        _updateSize?.NoteWhenRaised();
    }

    /// <summary>Steps 1 to 3 of a decision tick for ended steps only: observe the final observations, close, transform.</summary>
    public void EndSteps(DecisionBatch steps) => _tick.End(steps);

    public void RemoveAgent(int agentId)
    {
        _log.Drop(agentId);
        _tick.Forget(agentId);
        _agents.Left(agentId);
    }

    public UpdateInfo Update()
    {
        var clock = new TrainingClock(TotalSteps, _context.TotalSteps, UpdateCount) { SlowestSteps = _context.Pace.SlowestSteps };
        Knobs.Advance(clock);
        _frame.Clear();
        _update.Begin(clock);
        int used;
        Knobs.Locked = true;
        _host.Updating = true;
        try
        {
            Algorithm.PrepareUntyped(_log);
            _log.CutInto(_added);
            _host.Team?.Cut(_log.Steps);
            _host.Team?.BeginJoin();
            _fragments.MoveInto(_added);
            used = _added.Count;
            _store.Add(_added);
            foreach (var transform in _transforms) transform.OnUpdate(_added, _update);
            Algorithm.UpdateUntyped(_store, _update);
            _frame.Record(Std.Metrics.BufferSize, _store.Count);
            _store.AfterUpdate();
            _host.Held.AfterUpdate(_host.Optimizers);
            _counters.Updates++;
        }
        finally
        {
            _host.Updating = false;
            Knobs.Locked = false;
        }
        Knobs.RecordInto(_frame);
        _frame.Step = TotalSteps;
        return new UpdateInfo(UpdateCount, TotalSteps, used, _frame);
    }

    /// <summary>A worker's fragment: <c>Prepare(log)</c>, then the log's closed rows cut out.</summary>
    public StepTable TakeSteps()
    {
        Algorithm.PrepareUntyped(_log);
        var fragment = StepTable.Stored(_host.Steps, Math.Max(1, _log.ClosedCount));
        _log.CutInto(fragment);
        _host.Team?.Cut(_log.Steps);
        return fragment;
    }

    /// <summary><see cref="TakeSteps()"/> into the caller's table: <c>Prepare(log)</c>, then the log's closed rows cut into it.</summary>
    public void TakeSteps(StepTable into)
    {
        ArgumentNullException.ThrowIfNull(into);
        into.RequireSameLayout(_host.Steps);
        Algorithm.PrepareUntyped(_log);
        _log.CutInto(into);
        _host.Team?.Cut(_log.Steps);
    }

    /// <summary>A worker's prepared fragment, kept (not copied) until the next update adds it to the store.</summary>
    public void AddSteps(StepTable steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        steps.RequireSameLayout(_host.Steps);
        _fragments.Add(steps);
        _counters.TotalSteps += steps.Count;
        _updateSize?.NoteWhenRaised();
    }

    /// <summary>After <see cref="State"/> loaded: the knobs' base values at the loaded clock (the last update's start).</summary>
    void AfterLoad() => Knobs.Advance(_host.Clock);

    /// <summary>The policy's weights and the transforms' state (a normalizer's statistics) as of now.</summary>
    public PolicySnapshot Snapshot()
    {
        var writer = new StateWriter();
        _snapshotParts.Save(writer);
        return new PolicySnapshot(Signature, UpdateCount, writer.ToBytes());
    }

    public void Load(PolicySnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        _snapshotParts.Load(StateReader.FromBytes(snapshot.Weights, new DiagnosticList()));
    }

    public ModelFile Export(ModelLevel level = ModelLevel.Final, IReadOnlyDictionary<string, string>? metadata = null)
    {
        var observation = _context.Observation;
        var fragments = new List<GraphFragment>();
        foreach (var observer in _observers)
            foreach (var input in observation.Inputs)
                fragments.Add(observer.ExportObservation(observation, input));
        var context = new ExportContext(Policy, level) { ObservationFragments = fragments, Settings = PolicySettings,
            Training = _context.Conditions };
        if (metadata is not null)
            foreach (var (key, value) in metadata) context.Metadata[key] = value;
        return ModelExport.Export(context, new DiagnosticList());
    }

    public KnobControl<T>? TryKnob<T>(Knob<T> knob) where T : unmanaged, IComparable<T> => Knobs.TryGet(knob);

    static int WarmUpOf(StartModel? start, AlgorithmTraits traits) => start is null ? 0 : start.WarmUpUpdates ?? traits.WarmUpUpdates;

    /// <summary>
    /// The trainer, its policy (<see cref="TrainedPolicy.Detach"/> verifies the export against it), its algorithm
    /// (<see cref="IStepFloor"/>), its <see cref="ActiveAgents"/>, its
    /// <see cref="Teams.TeamRecord"/> (when the algorithm asked for one), its <see cref="IUpdateSize"/> (over a rollout only), the
    /// <see cref="ModelStart"/> of a run that began with a trained model, or its <see cref="StepCheck"/>.
    /// </summary>
    public T? Get<T>() where T : class => this as T ?? Policy as T ?? Algorithm as T ?? _agents as T ?? _updateSize as T ?? _start as T ?? _host.Team as T ?? _tick.Check as T;

    public LossGroup? TryLossGroup(LossGroupKey key)
    {
        foreach (var group in _host.Groups)
            if (group.Key.Equals(key)) return group;
        return null;
    }

    /// <summary>What the build reported, and the algorithm's stateful fields that are not in <see cref="State"/>.</summary>
    public void Check(DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        diagnostics.AddRange(_diagnostics);
        State.CheckRegistered(Algorithm, Algorithm.GetType().Name, diagnostics);
    }

    public void Dispose() { }

    /// <summary>Only a trainer that updates says when the floor raises its update size; a worker counts its own agents only.</summary>
    static bool Updates(ProcessRole role) => !role.JoinsLearner();

    /// <summary>A config loss term whose group the algorithm never declares would be dropped silently: refuse it.</summary>
    static void CheckLossTermGroups(AlgorithmConfig config, AlgorithmTraits traits, DiagnosticList diagnostics)
    {
        for (int i = 0; i < config.LossTerms.Count; i++)
            if (config.LossTerms[i] is { } term && !Contains(traits.Groups, term.Group))
                diagnostics.Error(LossGroup.UnknownGroup, $"{nameof(AlgorithmConfig.LossTerms)}.{i}",
                    $"{term.GetType().Name} adds to the '{term.Group.Name}' loss group, which {traits.Label} does not have.");
    }

    static bool Contains(IReadOnlyList<LossGroupKey> groups, LossGroupKey key)
    {
        foreach (var group in groups)
            if (group.Equals(key)) return true;
        return false;
    }

    /// <summary>The columns the trainer itself writes: decision rows, settings, stored heads, memory.</summary>
    static StepSpec TrainerColumns(PolicyModel policy, ActionLayout layout)
    {
        var spec = new StepSpec(policy.Observations);
        spec.Add(Std.Columns.Agent);
        spec.Add(Std.Columns.Source);
        spec.Add(Std.Columns.Observation);
        spec.Add(Std.Columns.Action, layout.ValueSize);
        if (layout.MaskSize > 0) spec.Add(Std.Columns.Mask, layout.MaskSize);
        spec.Add(Std.Columns.Reward);
        spec.Add(Std.Columns.Outcome);
        spec.Add(Std.Columns.Start);
        spec.Add(Std.Columns.LogProb);
        foreach (var setting in PolicySettings) spec.Add(setting.Column);
        foreach (var head in policy.Heads)
            if (head.Stored) spec.Add(head.Column, head.Size ?? layout.ParameterSize);
        if (policy.State.HasMemory)
        {
            spec.Add(Std.Columns.State, policy.State.Size);
            spec.Add(Std.Columns.MemoryReset);
        }
        return spec;
    }

    static StepTransform[] TransformsOf(AlgorithmConfig config, TrainerContext context)
    {
        var transforms = new List<StepTransform>();
        if (config.NormalizeObservations) transforms.Add(new ObservationNormalizer(config.ObservationClip));
        transforms.AddRange(config.Transforms);
        transforms.AddRange(context.Transforms);
        return transforms.ToArray();
    }

    static ObservationTransform[] ObserversOf(StepTransform[] transforms)
    {
        var observers = new List<ObservationTransform>();
        foreach (var transform in transforms)
            if (transform is ObservationTransform observer) observers.Add(observer);
        return observers.ToArray();
    }

    /// <summary>Each transform's <c>Setup</c>, its parts under <c>transforms/&lt;index&gt;</c>, a stateful transform itself as <c>transforms/&lt;index&gt;/transform</c>.</summary>
    void SetUpTransforms(StepSpec steps, SeedSequence seeds)
    {
        var tree = State.Add("transforms", new StateTree(), optional: true);
        var snapshot = _snapshotParts.Add("transforms", new StateTree(), optional: true);
        for (int i = 0; i < _transforms.Length; i++)
        {
            string name = i.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var slot = tree.Add(name, new StateTree(), optional: true);
            var rng = slot.Add("rng", seeds.Spawn(i).Rng());
            _transforms[i].Setup(new TransformSetup(_context.Observation, steps, _context.Device, rng, _context.Role, slot,
                                                    _diagnostics, _frame.Record));
            if (_transforms[i] is IStateful stateful)
            {
                slot.Add("transform", stateful);
                snapshot.Add(name, stateful);
            }
        }
    }
}
