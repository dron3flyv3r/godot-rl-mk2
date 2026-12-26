using System;
using GodotRL.Actions;
using GodotRL.Data;
using GodotRL.Diagnostics;
using GodotRL.Keys;
using GodotRL.NN;
using GodotRL.Policies;
using GodotRL.Seeding;
using GodotRL.Teams;
using GodotRL.Tensors;
using GodotRL.Training;

namespace GodotRL.Algorithms;

/// <summary>
/// One <see cref="AlgorithmTrainer.Decide"/>: check, observe, close, transform the closed steps, act, open. Allocation-free
/// once warmed up: its arena reuses tensor objects, and the distribution and output holders are refilled, not rebuilt.
/// </summary>
internal sealed class DecisionTick
{
    readonly AlgorithmHost _host;
    readonly StepLog _log;
    readonly Algorithm _algorithm;
    readonly StepTransform[] _stepReaders;
    readonly ObservationTransform[] _observers;
    readonly TrainerCounters _counters;
    readonly Rng _rng;
    readonly TensorArena _arena = new() { ReusesTensors = true };
    readonly DecisionBatch _acted;
    readonly StepTable _closedSteps;
    readonly AgentMemory _memory;
    readonly FinalObservationForward _finalForward;
    readonly LoneTeams? _lone;
    readonly StepCheck _check;
    readonly bool _changesImages;
    StepTable? _places;
    ActionDistribution? _distribution;
    int[] _identity = [];
    int[] _closedRows = [];
    int[] _truncatedRows = [];
    int[] _truncatedBatchRows = [];
    bool[] _continues = [];

    public DecisionTick(AlgorithmHost host, StepLog log, Algorithm algorithm, StepTransform[] transforms,
                        ObservationTransform[] observers, TrainerCounters counters, Rng rng)
    {
        _host = host;
        _log = log;
        _algorithm = algorithm;
        _stepReaders = Array.FindAll(transforms, transform => transform.ReadsClosedSteps);
        _observers = observers;
        _counters = counters;
        _rng = rng;
        _acted = new DecisionBatch(host.Steps, 1);
        _closedSteps = new StepTable(host.Steps, 1);
        _memory = new AgentMemory(host.Policy.State.Size);
        _finalForward = new FinalObservationForward(host.Policy);
        _check = new StepCheck(host.Layout, host.Steps);
        _changesImages = Array.Exists(observers, observer => !observer.KeepsImages);
        if (host.Team is { } team && host.TeamSpec is null) _lone = new LoneTeams(team);
    }

    public AgentMemory Memory => _memory;
    /// <summary>What <see cref="Run"/> and <see cref="End"/> refuse, before they change anything.</summary>
    public StepCheck Check => _check;

    public void Forget(int agent) => _memory.Forget(agent);

    /// <summary>Where each row finds its team columns: in the batch, when the scene records teams.</summary>
    StepTable? PlacesOf(StepTable rows, bool decide) => _host.Team is null ? null : _lone?.Place(rows, decide) ?? rows;

    public void Run(DecisionBatch batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        int agents = batch.Agents;
        if (agents == 0) return;
        RequireFinalObservations(batch.Rows);
        _check.Decisions(batch.Rows);
        _log.Reserve(agents);
        Grow(agents);
        using (_arena.Begin())
        {
            _places = PlacesOf(batch.Rows, decide: true);
            Observe(batch.Rows);
            if (_changesImages) _check.Observations(batch.Rows);
            int closed = CloseSteps(batch.Rows);
            TransformClosedSteps(closed);
            Act(batch);
            _lone?.Acted(batch.Rows);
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
        _check.Ended(rows);
        Grow(rows.Count);
        using (_arena.Begin())
        {
            _places = PlacesOf(rows, decide: false);
            foreach (var observer in _observers) observer.Observe(rows, Std.Columns.FinalObservation);
            if (_changesImages) _check.Ended(rows);
            int closed = CloseSteps(rows);
            TransformClosedSteps(closed);
        }
    }

    void RequireFinalObservations(StepTable rows)
    {
        if (!rows.Spec.Has(Std.Columns.Outcome) || rows.Spec.Has(Std.Columns.FinalObservation)) return;
        for (int i = 0; i < rows.Count; i++)
            if (rows.At(Std.Columns.Outcome, i) != StepOutcome.Continued && _log.OpenRowOf(rows.At(Std.Columns.Agent, i)) >= 0)
                throw DiagnosticException.Of(AlgorithmTrainer.MissingFinalObservation, "batch", "An ended step needs its final observation; the batch has no FinalObservation column.");
    }

    void Observe(StepTable rows)
    {
        foreach (var observer in _observers)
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
        bool hasStart = spec.Has(Std.Columns.Start);
        int closed = 0, truncated = 0;
        for (int i = 0; i < rows.Count; i++)
        {
            int agent = rows.At(Std.Columns.Agent, i);
            int open = _log.OpenRowOf(agent);
            var outcome = hasOutcome ? rows.At(Std.Columns.Outcome, i) : StepOutcome.Continued;
            if (open >= 0 && outcome == StepOutcome.Continued && hasStart && rows.At(Std.Columns.Start, i) != 0)
            {
                _log.Drop(agent);
                open = -1;
            }
            _continues[i] = open >= 0 && outcome == StepOutcome.Continued;
            if (open < 0) continue;
            var next = outcome == StepOutcome.Continued ? rows.Row(Std.Columns.Observation, i) : rows.Row(Std.Columns.FinalObservation, i);
            _log.Close(agent, hasReward ? rows.At(Std.Columns.Reward, i) : 0f, outcome, next);
            if (_places is not null) KeepNextPlace(_places, i, open, outcome);
            _closedRows[closed++] = open;
            if (outcome == StepOutcome.Truncated)
            {
                _truncatedRows[truncated] = open;
                _truncatedBatchRows[truncated++] = i;
            }
        }
        _counters.TotalSteps += closed;
        if (truncated > 0) Truncated(rows, truncated);
        return closed;
    }

    /// <summary>A continued step leads to the frame its agent decides with now, an ended one to what the scene says follows.</summary>
    void KeepNextPlace(StepTable places, int row, int open, StepOutcome outcome)
    {
        bool goesOn = outcome == StepOutcome.Continued;
        _log.Steps.At(TeamColumns.NextFrame, open) = places.At(goesOn ? TeamColumns.Frame : TeamColumns.NextFrame, row);
        _log.Steps.At(TeamColumns.NextSlot, open) = places.At(goesOn ? TeamColumns.Slot : TeamColumns.NextSlot, row);
    }

    void Truncated(StepTable rows, int count)
    {
        int size = rows.Spec.WidthOf(Std.Columns.Observation);
        var finals = Tensor.Zeros(_host.Device, count, size);
        using (var write = finals.OpenWrite())
            for (int k = 0; k < count; k++)
                rows.Row(Std.Columns.FinalObservation, _truncatedBatchRows[k]).CopyTo(write.Values.Slice(k * size, size));
        Tensor? state = null;
        if (_memory.Size > 0)
        {
            state = Tensor.Zeros(_host.Device, count, _memory.Size);
            using var write = state.OpenWrite();
            for (int k = 0; k < count; k++)
                _memory.CopyTo(rows.At(Std.Columns.Agent, _truncatedBatchRows[k]), write.Values.Slice(k * _memory.Size, _memory.Size));
        }
        _finalForward.Reset(finals, state);
        _algorithm.OnTruncatedUntyped(new TruncatedSteps(_log.Steps, _truncatedRows.AsSpan(0, count), finals, _finalForward));
    }

    void TransformClosedSteps(int closed)
    {
        if (closed == 0 || _stepReaders.Length == 0) return;
        var rows = _closedRows.AsSpan(0, closed);
        _closedSteps.Gather(_log.Steps, rows);
        foreach (var transform in _stepReaders) transform.OnSteps(_closedSteps);
        _log.Steps.CopyRows(_closedSteps, _identity.AsSpan(0, closed), rows);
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
        if (_places is not null) acted.CopyRows(_places, all, all);
        foreach (var setting in AlgorithmTrainer.PolicySettings)
            if (!rows.Spec.Has(setting.Column)) acted.Column(setting.Column).Fill(setting.DefaultValue);

        var policy = _host.Policy;
        var (state, starts) = _memory.Size > 0 ? StartStates(acted) : (null, null);
        PolicyOutput output;
        using (Autograd.NoGrad())
            output = policy.Forward(new PolicyInput(acted.Tensor(Std.Columns.Observation), State: state, EpisodeStart: starts),
                                    ForwardContext.Acting);
        var temperatures = StepTemperatures.Of(acted, all, _host.Device);
        var distribution = Distribution(output[Std.Heads.Policy], new HeadInputs(Masks(acted), temperatures));
        _algorithm.ChooseUntyped(batch, distribution, _rng);

        rows.Column(Std.Columns.Action).CopyTo(acted.Column(Std.Columns.Action));
        _host.Layout.ToAgent(acted.Column(Std.Columns.Action), rows.Column(Std.Columns.Action), n);
        distribution.LogProb(acted.Tensor(Std.Columns.Action)).CopyTo(acted.Column(Std.Columns.LogProb));
        var heads = policy.Heads;
        for (int h = 0; h < heads.Count; h++)
            if (heads[h].Stored && output.Has(heads[h])) output[heads[h]].CopyTo(acted.Column(heads[h].Column));
        if (_memory.Size > 0 && output.State is { } next) KeepStates(acted, next);
        _log.Open(_acted, all);
    }

    ActionDistribution Distribution(Tensor parameters, in HeadInputs inputs)
    {
        if (_distribution is null) _distribution = new ActionDistribution(_host.Layout, parameters, inputs);
        else _distribution.Reset(parameters, inputs);
        return _distribution;
    }

    /// <summary>Each agent's state (zeros where its episode starts) into <c>State</c>, and the reset flags.</summary>
    (Tensor State, Tensor Starts) StartStates(StepTable acted)
    {
        int n = acted.Count, size = _memory.Size;
        bool hasStart = acted.Spec.Has(Std.Columns.Start);
        var starts = Tensor.Zeros(_host.Device, n);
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

    /// <summary>The batch's masks as 1 (allowed) and 0.</summary>
    Tensor? Masks(StepTable acted) =>
        _host.Layout.MaskSize == 0 ? null : StepMasks.Of(acted, _identity.AsSpan(0, acted.Count), _host.Layout, _host.Device);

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
