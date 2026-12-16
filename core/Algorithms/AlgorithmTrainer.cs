using System;
using System.Collections.Generic;
using GodotRL.Actions;
using GodotRL.Config;
using GodotRL.Data;
using GodotRL.Diagnostics;
using GodotRL.Discovery;
using GodotRL.Keys;
using GodotRL.Models;
using GodotRL.NN;
using GodotRL.NN.Graphs;
using GodotRL.Policies;
using GodotRL.Seeding;
using GodotRL.State;
using GodotRL.Tensors;
using GodotRL.Training;

namespace GodotRL.Algorithms;

/// <summary>
/// The <see cref="ITrainer"/> for every <see cref="Algorithm"/>. Reads only <see cref="AlgorithmConfig"/>'s base
/// members, so a new algorithm needs no change here.
/// <para>Build: policy from <c>config.Policy</c>, else <c>context.Network</c>, else <c>config.DefaultNetwork</c>
/// (the source is kept for <see cref="AlgorithmSetup.PolicyCopy"/>); transforms = an <see cref="ObservationNormalizer"/>
/// when <c>NormalizeObservations</c>, then <c>config.Transforms</c>, then <c>context.Transforms</c>; the algorithm
/// through its <see cref="AlgorithmKind"/>; each transform's <c>Declare</c>; the step spec freezes; the store
/// (<c>CreateStore</c>); then transforms get <c>Setup</c>. When <c>Policy.State.Size &gt; 0</c> the spec also holds
/// <c>Std.Columns.State</c> (the state the step was decided with) and <c>Std.Columns.MemoryReset</c> (1 on an
/// episode's first step).</para>
/// <para>One decision tick (<see cref="Decide"/>), in this order: 1 each <see cref="ObservationTransform"/>
/// observes the batch's <c>Observation</c> then <c>FinalObservation</c>; 2 the log closes each row with an
/// outcome (reward, outcome, and <c>Std.Columns.NextObservation</c> when the spec has it: the next decision's
/// observation on a continued step, the final observation on a terminated or truncated one; every ended step
/// ships its final observation), truncated rows go to <c>OnTruncated</c>; 3 the rows closed this tick go to each
/// transform's <c>OnSteps</c>; 4 policy forward and <c>Choose</c>; with memory, the forward reads each agent's
/// state (zeros on an episode's first step) and the trainer keeps the next state per agent; 5 the log opens the
/// new rows (observation, action, mask, settings, stored heads, state, memory reset).</para>
/// <para><see cref="EndSteps"/> runs steps 1 to 3 alone for terminated or truncated steps whose agents do not
/// decide now (an agent waiting for its arena mates, or leaving): only <c>FinalObservation</c> is observed.</para>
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
    public static readonly DiagnosticCode MissingFinalObservation = new("algorithm.missing_final_observation");
    public static readonly DiagnosticCode NoAllowedAction = new("algorithm.no_allowed_action");

    static readonly Setting[] PolicySettings = [Std.Settings.Temperature];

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
    readonly Counters _counters = new();
    readonly StateTree _snapshotParts = new();
    readonly DiagnosticList _diagnostics = new();
    readonly Fragments _fragments;
    readonly StepTable _added;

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
        _diagnostics.ThrowIfErrors();

        var actions = context.Actions.ResolveHeads(traits.RequiredCaps, _diagnostics);
        _diagnostics.ThrowIfErrors();
        var policyContext = new PolicyContext(context.Observation, actions.Layout, traits.Heads, PolicySettings, _diagnostics);
        var source = config.Policy ?? (context.Network is { } network ? new GraphPolicySource(network) : config.DefaultNetwork);
        var policy = source.Build(policyContext);
        _diagnostics.ThrowIfErrors();
        traits.Check(actions, policy.State.Size, _diagnostics);
        _diagnostics.ThrowIfErrors();
        PolicyInit.Default(policy, seeds.Spawn("init").Rng());

        State = new StateTree();
        State.Add("policy", policy);
        _snapshotParts.Add("policy", policy);
        var rngs = State.Child("rng");
        var steps = TrainerColumns(policy, policyContext.Actions);
        Knobs = new KnobSet();
        _host = new AlgorithmHost(config, source, policyContext, policy, context.Device, steps, State.Child("algorithm"), Knobs)
        {
            Clock = new TrainingClock(0, context.TotalSteps, 0),
        };

        var setup = new AlgorithmSetup(_host, rngs.Add("algorithm", seeds.Spawn("algorithm").Rng()));
        Algorithm = kind.Create(config, setup);
        setup.Seal();

        _transforms = TransformsOf(config, context);
        foreach (var transform in _transforms) transform.Declare(steps);
        steps.Freeze();
        _store = State.Add("store", Algorithm.CreateStoreUntyped(new StoreSpec(steps, 1, rngs.Add("store", seeds.Spawn("store").Rng()))));
        SetUpTransforms(steps, seeds.Spawn("transforms"));
        _observers = ObserversOf(_transforms);

        Knobs.Advance(_host.Clock);
        State.Add("knobs", Knobs);
        _log = State.Add("log", new StepLog(steps, 1, 64));
        _fragments = State.Add("fragments", new Fragments(steps));
        _added = new StepTable(steps, 64);
        _tick = new DecisionTick(this, steps, rngs.Add("act", seeds.Spawn("act").Rng()));
        State.Add("memory", _tick.Memory);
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

    /// <summary><c>store.Ready(new StorageStatus(newSteps, store.Count, UpdateCount))</c>.</summary>
    public bool ReadyToUpdate => _store.Ready(new StorageStatus(PendingSteps, _store.Count, UpdateCount));
    public long TotalSteps => _counters.TotalSteps;
    public int UpdateCount => _counters.Updates;
    /// <summary>Closed steps waiting for the next update: the log's and the added fragments'.</summary>
    public int PendingSteps => _log.ClosedCount + _fragments.Rows;
    /// <summary>The store's cadence.</summary>
    public int StepsPerUpdate => _store.StepsPerUpdate;
    public PolicySignature Signature => PolicySignature.Of(Policy, PolicySettings);

    /// <summary>The acting side's log of open and closed steps (read-only use: tests and diagnostics).</summary>
    internal StepLog Log => _log;
    internal ExperienceStore Store => _store;
    internal AlgorithmHost Host => _host;
    internal MetricFrame Frame => _frame;
    internal System.Collections.Generic.IReadOnlyList<StepTransform> Transforms => _transforms;

    public void Decide(DecisionBatch batch) => _tick.Run(batch);

    /// <summary>Steps 1 to 3 of a decision tick for ended steps only: observe the final observations, close, transform.</summary>
    public void EndSteps(DecisionBatch steps) => _tick.End(steps);

    public void RemoveAgent(int agentId)
    {
        _log.Drop(agentId);
        _tick.Forget(agentId);
    }

    public UpdateInfo Update()
    {
        var clock = new TrainingClock(TotalSteps, _context.TotalSteps, UpdateCount);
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
            _fragments.MoveInto(_added);
            used = _added.Count;
            _store.Add(_added);
            foreach (var transform in _transforms) transform.OnUpdate(_added, _update);
            Algorithm.UpdateUntyped(_store, _update);
            _frame.Record(Std.Metrics.BufferSize, _store.Count);
            _store.AfterUpdate();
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
        var fragment = new StepTable(_host.Steps, Math.Max(1, _log.ClosedCount));
        _log.CutInto(fragment);
        return fragment;
    }

    /// <summary>A worker's prepared fragment, kept (not copied) until the next update adds it to the store.</summary>
    public void AddSteps(StepTable steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        steps.RequireSameLayout(_host.Steps);
        _fragments.Add(steps);
        _counters.TotalSteps += steps.Count;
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
        var context = new ExportContext(Policy, level) { ObservationFragments = fragments, Settings = PolicySettings };
        if (metadata is not null)
            foreach (var (key, value) in metadata) context.Metadata[key] = value;
        return ModelExport.Export(context, new DiagnosticList());
    }

    public KnobControl<T>? TryKnob<T>(Knob<T> knob) where T : unmanaged, IComparable<T> => Knobs.TryGet(knob);

    /// <summary>The trainer, its policy (<see cref="TrainedPolicy.Detach"/> verifies the export against it) or its algorithm.</summary>
    public T? Get<T>() where T : class => this as T ?? Policy as T ?? Algorithm as T;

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
        var spec = new StepSpec();
        spec.Add(Std.Columns.Agent);
        spec.Add(Std.Columns.Source);
        spec.Add(Std.Columns.Observation, policy.Observations.TotalSize);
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

    /// <summary>
    /// Total steps, updates and the clock knobs were last advanced to, saved with the trainer; registered last, so
    /// <see cref="Loaded"/> runs after every part loaded.
    /// </summary>
    sealed class Counters : IStateful
    {
        public long TotalSteps;
        public int Updates;
        public AlgorithmHost? Host;
        public Action? Loaded;

        public void Save(StateWriter w)
        {
            w.Long("total_steps", TotalSteps);
            w.Long("updates", Updates);
            w.Long("clock_steps", Host!.Clock.Steps);
            w.Long("clock_updates", Host.Clock.Updates);
        }

        public void Load(StateReader r)
        {
            TotalSteps = r.Long("total_steps");
            Updates = checked((int)r.Long("updates"));
            Host!.Clock = Host.Clock with { Steps = r.Long("clock_steps"), Updates = checked((int)r.Long("clock_updates")) };
            Loaded?.Invoke();
        }
    }

    /// <summary>Prepared worker fragments kept (not copied) until the next update adds them to the store.</summary>
    sealed class Fragments(StepSpec steps) : IStateful
    {
        readonly List<StepTable> _tables = new();

        public int Rows { get; private set; }

        public void Add(StepTable table)
        {
            _tables.Add(table);
            Rows += table.Count;
        }

        public void MoveInto(StepTable added)
        {
            foreach (var table in _tables) added.Append(table);
            _tables.Clear();
            Rows = 0;
        }

        /// <summary>All waiting rows as one table.</summary>
        public void Save(StateWriter w)
        {
            var all = new StepTable(steps, Rows);
            foreach (var table in _tables) all.Append(table);
            all.Write(w.Child("steps"));
        }

        public void Load(StateReader r)
        {
            var saved = StepTable.Read(r.Child("steps"));
            saved.RequireSameLayout(steps);
            _tables.Clear();
            Rows = 0;
            if (saved.Count > 0) Add(saved);
        }
    }

    /// <summary>
    /// One <see cref="Decide"/>: observe, close, transform the closed steps, act, open. Allocation-free once warmed up:
    /// its arena reuses tensor objects, and the distribution and output holders are refilled, not rebuilt.
    /// </summary>
    sealed class DecisionTick
    {
        readonly AlgorithmTrainer _trainer;
        readonly Rng _rng;
        readonly TensorArena _arena = new() { ReusesTensors = true };
        readonly DecisionBatch _acted;
        readonly StepTable _closedSteps;
        readonly AgentMemory _memory;
        readonly FinalObservationForward _finalForward;
        ActionDistribution? _distribution;
        int[] _identity = [];
        int[] _closedRows = [];
        int[] _truncatedRows = [];
        int[] _truncatedBatchRows = [];
        bool[] _continues = [];

        public DecisionTick(AlgorithmTrainer trainer, StepSpec steps, Rng rng)
        {
            _trainer = trainer;
            _rng = rng;
            _acted = new DecisionBatch(steps, 1);
            _closedSteps = new StepTable(steps, 1);
            _memory = new AgentMemory(trainer.Policy.State.Size);
            _finalForward = new FinalObservationForward(trainer.Policy);
        }

        AlgorithmHost Host => _trainer._host;
        StepLog Log => _trainer._log;
        public AgentMemory Memory => _memory;

        public void Forget(int agent) => _memory.Forget(agent);

        public void Run(DecisionBatch batch)
        {
            ArgumentNullException.ThrowIfNull(batch);
            int agents = batch.Agents;
            if (agents == 0) return;
            Grow(agents);
            using (_arena.Begin())
            {
                Observe(batch.Rows);
                int closed = CloseSteps(batch.Rows);
                TransformClosedSteps(closed);
                Act(batch);
            }
        }

        /// <summary>Closes ended steps without acting; a continued row has no next observation here, so it is refused.</summary>
        public void End(DecisionBatch steps)
        {
            ArgumentNullException.ThrowIfNull(steps);
            var rows = steps.Rows;
            if (rows.Count == 0) return;
            if (!rows.Spec.Has(Std.Columns.Outcome) || !rows.Spec.Has(Std.Columns.FinalObservation))
                throw new ArgumentException("Ended steps need Outcome and FinalObservation columns.", nameof(steps));
            for (int i = 0; i < rows.Count; i++)
                if (rows.At(Std.Columns.Outcome, i) == StepOutcome.Continued)
                    throw new ArgumentException($"Row {i} continues; a continued step closes at the agent's next decision.", nameof(steps));
            Grow(rows.Count);
            using (_arena.Begin())
            {
                foreach (var observer in _trainer._observers) observer.Observe(rows, Std.Columns.FinalObservation);
                int closed = CloseSteps(rows);
                TransformClosedSteps(closed);
            }
        }

        void Observe(StepTable rows)
        {
            foreach (var observer in _trainer._observers)
            {
                observer.Observe(rows, Std.Columns.Observation);
                if (rows.Spec.Has(Std.Columns.FinalObservation)) observer.Observe(rows, Std.Columns.FinalObservation);
            }
        }

        /// <summary>Closes the open step of every agent in the batch; returns how many closed.</summary>
        int CloseSteps(StepTable rows)
        {
            var spec = rows.Spec;
            bool hasReward = spec.Has(Std.Columns.Reward), hasOutcome = spec.Has(Std.Columns.Outcome);
            bool hasFinal = spec.Has(Std.Columns.FinalObservation), hasStart = spec.Has(Std.Columns.Start);
            int closed = 0, truncated = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                int agent = rows.At(Std.Columns.Agent, i);
                int open = Log.OpenRowOf(agent);
                var outcome = hasOutcome ? rows.At(Std.Columns.Outcome, i) : StepOutcome.Continued;
                if (open >= 0 && outcome == StepOutcome.Continued && hasStart && rows.At(Std.Columns.Start, i) != 0)
                {
                    Log.Drop(agent);
                    open = -1;
                }
                _continues[i] = open >= 0 && outcome == StepOutcome.Continued;
                if (open < 0) continue;
                if (outcome != StepOutcome.Continued && !hasFinal)
                    throw DiagnosticException.Of(MissingFinalObservation, "batch", "An ended step needs its final observation; the batch has no FinalObservation column.");
                var next = outcome == StepOutcome.Continued ? rows.Row(Std.Columns.Observation, i) : rows.Row(Std.Columns.FinalObservation, i);
                Log.Close(agent, hasReward ? rows.At(Std.Columns.Reward, i) : 0f, outcome, next);
                _closedRows[closed++] = open;
                if (outcome == StepOutcome.Truncated)
                {
                    _truncatedRows[truncated] = open;
                    _truncatedBatchRows[truncated++] = i;
                }
            }
            _trainer._counters.TotalSteps += closed;
            if (truncated > 0) Truncated(rows, truncated);
            return closed;
        }

        void Truncated(StepTable rows, int count)
        {
            int size = rows.Spec.WidthOf(Std.Columns.Observation);
            var finals = Tensor.Zeros(Host.Device, count, size);
            using (var write = finals.OpenWrite())
                for (int k = 0; k < count; k++)
                    rows.Row(Std.Columns.FinalObservation, _truncatedBatchRows[k]).CopyTo(write.Values.Slice(k * size, size));
            Tensor? state = null;
            if (_memory.Size > 0)
            {
                state = Tensor.Zeros(Host.Device, count, _memory.Size);
                using var write = state.OpenWrite();
                for (int k = 0; k < count; k++)
                    _memory.CopyTo(rows.At(Std.Columns.Agent, _truncatedBatchRows[k]), write.Values.Slice(k * _memory.Size, _memory.Size));
            }
            _finalForward.Reset(finals, state);
            _trainer.Algorithm.OnTruncatedUntyped(new TruncatedSteps(Log.Steps, _truncatedRows.AsSpan(0, count), finals, _finalForward));
        }

        void TransformClosedSteps(int closed)
        {
            if (closed == 0 || _trainer._transforms.Length == 0) return;
            var rows = _closedRows.AsSpan(0, closed);
            _closedSteps.Gather(Log.Steps, rows);
            foreach (var transform in _trainer._transforms) transform.OnSteps(_closedSteps);
            Log.Steps.CopyRows(_closedSteps, _identity.AsSpan(0, closed), rows);
        }

        void Act(DecisionBatch batch)
        {
            var rows = batch.Rows;
            int n = rows.Count;
            var all = _identity.AsSpan(0, n);
            var acted = _acted.Rows;
            acted.Count = 0;
            acted.Count = n;
            acted.CopyRows(rows, all, all);
            foreach (var setting in PolicySettings)
                if (!rows.Spec.Has(setting.Column)) acted.Column(setting.Column).Fill(setting.DefaultValue);

            var policy = Host.Policy;
            var (state, starts) = _memory.Size > 0 ? StartStates(acted) : (null, null);
            PolicyOutput output;
            using (Autograd.NoGrad())
                output = policy.Forward(new PolicyInput(acted.Tensor(Std.Columns.Observation), State: state, EpisodeStart: starts),
                                        ForwardContext.Acting);
            var distribution = Distribution(output[Std.Heads.Policy], new HeadInputs(Masks(acted), Temperatures(acted)));
            _trainer.Algorithm.ChooseUntyped(batch, distribution, _rng);

            rows.Column(Std.Columns.Action).CopyTo(acted.Column(Std.Columns.Action));
            Host.Layout.ToAgent(acted.Column(Std.Columns.Action), rows.Column(Std.Columns.Action), n);
            distribution.LogProb(acted.Tensor(Std.Columns.Action)).CopyTo(acted.Column(Std.Columns.LogProb));
            var heads = policy.Heads;
            for (int h = 0; h < heads.Count; h++)
                if (heads[h].Stored && output.Has(heads[h])) output[heads[h]].CopyTo(acted.Column(heads[h].Column));
            if (_memory.Size > 0 && output.State is { } next) KeepStates(acted, next);
            Log.Open(_acted, all);
        }

        ActionDistribution Distribution(Tensor parameters, in HeadInputs inputs)
        {
            if (_distribution is null) _distribution = new ActionDistribution(Host.Layout, parameters, inputs);
            else _distribution.Reset(parameters, inputs);
            return _distribution;
        }

        /// <summary>Each agent's state (zeros where its episode starts) into <c>State</c>, and the reset flags.</summary>
        (Tensor State, Tensor Starts) StartStates(StepTable acted)
        {
            int n = acted.Count, size = _memory.Size;
            bool hasStart = acted.Spec.Has(Std.Columns.Start);
            var starts = Tensor.Zeros(Host.Device, n);
            using (var write = starts.OpenWrite())
                for (int i = 0; i < n; i++)
                {
                    bool reset = !_continues[i] || (hasStart && acted.At(Std.Columns.Start, i) != 0);
                    acted.At(Std.Columns.MemoryReset, i) = reset ? (byte)1 : (byte)0;
                    write.Values[i] = reset ? 1f : 0f;
                    var row = acted.Row(Std.Columns.State, i);
                    if (reset) row.Clear();
                    else _memory.CopyTo(acted.At(Std.Columns.Agent, i), row);
                }
            return (acted.Tensor(Std.Columns.State), starts);
        }

        void KeepStates(StepTable acted, Tensor next)
        {
            var values = next.Read();
            int size = _memory.Size;
            for (int i = 0; i < acted.Count; i++) _memory.Set(acted.At(Std.Columns.Agent, i), values.Slice(i * size, size));
        }

        /// <summary>The batch's masks as 1 (allowed) and 0; a branch that allows nothing is the game's error.</summary>
        Tensor? Masks(StepTable acted)
        {
            int width = Host.Layout.MaskSize;
            if (width == 0) return null;
            var bytes = acted.Column(Std.Columns.Mask);
            for (int row = 0; row < acted.Count; row++)
                foreach (var slot in Host.Layout.Slots)
                    if (slot.MaskSize > 0 && !bytes.Slice(row * width + slot.Mask, slot.MaskSize).ContainsAnyExcept((byte)0))
                        throw DiagnosticException.Of(NoAllowedAction, "agent " + acted.At(Std.Columns.Agent, row),
                            $"The mask of action branch {slot.Index} allows no choice; write 1 for every allowed choice.");
            var masks = Tensor.Zeros(Host.Device, acted.Count, width);
            using var write = masks.OpenWrite();
            for (int k = 0; k < bytes.Length; k++) write.Values[k] = bytes[k];
            return masks;
        }

        static Tensor? Temperatures(StepTable acted)
        {
            var column = Std.Settings.Temperature.Column;
            foreach (float temperature in acted.Column(column))
                if (temperature != 1f) return acted.Tensor(column);
            return null;
        }

        void Grow(int agents)
        {
            if (_identity.Length >= agents) return;
            int size = Math.Max(agents, _identity.Length * 2);
            _identity = new int[size];
            for (int i = 0; i < size; i++) _identity[i] = i;
            _closedRows = new int[size];
            _truncatedRows = new int[size];
            _truncatedBatchRows = new int[size];
            _continues = new bool[size];
        }
    }
}

/// <summary>Each agent's recurrent state between its decisions (zeros for an agent not seen yet); saved by agent id.</summary>
internal sealed class AgentMemory(int size) : IStateful
{
    readonly Dictionary<int, float[]> _states = new();

    public int Size { get; } = size;

    public void CopyTo(int agent, Span<float> into)
    {
        if (_states.TryGetValue(agent, out var state)) state.CopyTo(into);
        else into.Clear();
    }

    public void Set(int agent, ReadOnlySpan<float> state)
    {
        if (!_states.TryGetValue(agent, out var stored)) _states[agent] = stored = new float[Size];
        state.CopyTo(stored);
    }

    public void Forget(int agent) => _states.Remove(agent);

    public void Save(StateWriter w)
    {
        var agents = new int[_states.Count];
        _states.Keys.CopyTo(agents, 0);
        Array.Sort(agents);
        var values = new float[agents.Length * Size];
        for (int i = 0; i < agents.Length; i++) _states[agents[i]].CopyTo(values, i * Size);
        w.Ints("agents", agents);
        w.Floats("states", values);
    }

    public void Load(StateReader r)
    {
        var agents = r.Ints("agents");
        var values = r.Floats("states");
        if (values.Length != agents.Length * Size)
        {
            r.Diagnostics.Error(StateReader.SizeMismatch, "memory", $"{values.Length} state values are saved for {agents.Length} agents of {Size}.");
            return;
        }
        _states.Clear();
        for (int i = 0; i < agents.Length; i++) Set(agents[i], values.Slice(i * Size, Size));
    }
}

/// <summary>The policy over the final observations of truncated steps: one forward without gradient, on first use.</summary>
internal sealed class FinalObservationForward(PolicyModel policy)
{
    Tensor? _observations;
    Tensor? _state;
    PolicyOutput? _output;

    public void Reset(Tensor observations, Tensor? state)
    {
        _observations = observations;
        _state = state;
        _output = null;
    }

    public Tensor Evaluate(Head head)
    {
        if (_output is null)
            using (Autograd.NoGrad())
                _output = policy.Forward(new PolicyInput(_observations!, State: _state), ForwardContext.Acting);
        return _output[head];
    }
}

/// <summary>
/// The starting weights of a graph policy (Engstrom et al. 2020): orthogonal, gain √2 in the body, 0.01 for the
/// actor's head nodes, 1 for the critic's.
/// </summary>
internal static class PolicyInit
{
    public const float BodyGain = 1.41421356f, ActorHeadGain = 0.01f, CriticHeadGain = 1f;

    /// <summary>A graph policy starts from zeros and gets this; any other policy keeps the weights its source gave it.</summary>
    public static void Default(PolicyModel policy, Rng rng)
    {
        if (policy is not GraphPolicy graph) return;
        foreach (var (id, module) in graph.Network.NamedChildren())
            module.Initialize(InitScheme.Orthogonal(GainOf(graph.Network.Graph.FindNode(id)?.Tag)), rng);
    }

    static float GainOf(NodeTag? tag) => tag is { Role: NodeRole.Head } head
        ? head.Branch == BranchGroup.Critic ? CriticHeadGain : ActorHeadGain
        : BodyGain;
}
