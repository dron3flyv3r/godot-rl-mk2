using System;
using System.Collections.Generic;
using GodotRL.Actions;
using GodotRL.Keys;
using GodotRL.Diagnostics;
using GodotRL.Observations;
using GodotRL.State;
using GodotRL.Teams;
using GodotRL.Training;

namespace GodotRL.Data;

/// <summary>
/// One decision tick for all agents: observation, mask and settings rows going in, action and stored-head rows
/// coming out. Reused between ticks: set <c>Rows.Count</c> to the agents deciding, fill their rows, decide.
/// <para>A trainer reads <c>Agent</c>, <c>Observation</c>, and for the step each agent just finished its
/// <c>Reward</c> and <c>Outcome</c> (with <c>FinalObservation</c> where it ended); optionally <c>Mask</c>,
/// <c>Start</c> (1 on an episode's first decision) and setting columns. A <c>Mask</c> row is the game's to write
/// (1 = allowed, at least one per discrete branch): a new row starts all zeros. The decider writes <c>Action</c> in
/// agent units.</para>
/// </summary>
public sealed class DecisionBatch
{
    /// <param name="spec">The decision columns (<see cref="SpecFor"/>); frozen here.</param>
    /// <param name="agents">Rows to hold before the table grows.</param>
    public DecisionBatch(StepSpec spec, int agents) => Rows = new StepTable(spec, agents);

    public StepTable Rows { get; }
    /// <summary>The agents deciding this tick (<c>Rows.Count</c>).</summary>
    public int Agents => Rows.Count;

    /// <summary>
    /// The standard decision columns for a behavior: agent, observation, final observation, reward, outcome, start,
    /// action (one row of agent-unit values) and, when any branch has a mask, the mask.
    /// With <paramref name="teams"/> also the <see cref="TeamColumns"/>, for a scene that records who plays with whom.
    /// </summary>
    public static StepSpec SpecFor(ObservationSpec observation, ActionLayout actions, bool teams = false)
    {
        ArgumentNullException.ThrowIfNull(observation);
        ArgumentNullException.ThrowIfNull(actions);
        var spec = new StepSpec(observation);
        spec.Add(Std.Columns.Agent);
        spec.Add(Std.Columns.Observation);
        spec.Add(Std.Columns.FinalObservation);
        spec.Add(Std.Columns.Reward);
        spec.Add(Std.Columns.Outcome);
        spec.Add(Std.Columns.Start);
        spec.Add(Std.Columns.Action, actions.ValueSize);
        if (actions.MaskSize > 0) spec.Add(Std.Columns.Mask, actions.MaskSize);
        if (teams) TeamColumns.AddTo(spec);
        spec.Freeze();
        return spec;
    }
}

/// <summary>
/// The acting side's record of each agent's trajectory: open and closed steps in the order they happened,
/// with the row of the same agent's next step. <c>Algorithm.Prepare</c> reads whole trajectories here (GAE)
/// before the trainer cuts the closed rows into the store (learner) or a fragment (worker).
/// <para>Saved whole (rows, their state and links), so a trainer loaded from a checkpoint holds the same pending
/// steps as the one that wrote it.</para>
/// </summary>
public sealed class StepLog : IStateful
{
    public static readonly DiagnosticCode BadState = new("steps.bad_log", Severity.Error,
        "A saved step log is inconsistent.",
        "This points at a bug in GodotRL or in an extension, not in your game: report it with the full message.");

    enum RowState : byte { Open, Closed, Dropped }

    readonly Dictionary<int, int> _openOf = new();
    readonly Dictionary<int, int> _lastOf = new();
    int[] _next;
    RowState[] _state;
    int[] _targets;
    int[] _closedRows;
    int[] _openRows;

    public StepLog(StepSpec spec, int agents, int capacity)
    {
        Steps = StepTable.Stored(spec, Math.Max(capacity, agents));
        _next = new int[Steps.Capacity];
        _state = new RowState[Steps.Capacity];
        _targets = new int[Math.Max(agents, 1)];
        _closedRows = new int[Steps.Capacity];
        _openRows = new int[Math.Max(agents, 1)];
    }

    /// <summary>Open and closed rows, in the order they happened (<see cref="StepTable.Stored"/>: images are bytes).</summary>
    public StepTable Steps { get; }
    public int ClosedCount { get; private set; }

    /// <summary>The agent's open row; -1 when it has none.</summary>
    public int OpenRowOf(int agent) => _openOf.TryGetValue(agent, out int row) ? row : -1;

    /// <summary>
    /// The same agent's next row after a continued step (open or closed); -1 after a terminated or truncated step.
    /// An open row's stored heads (<c>Std.Heads.Value</c>) are the bootstrap of the step before it.
    /// </summary>
    public int Next(int row) => _next[CheckRow(row)];

    public bool IsClosed(int row) => _state[CheckRow(row)] == RowState.Closed;

    /// <summary>Room for <paramref name="steps"/> more steps; <c>steps.too_large</c> when they do not fit.</summary>
    internal void Reserve(int steps) => Steps.Reserve(checked(Steps.Count + steps));

    /// <summary>Opens one step per batch row in <paramref name="rows"/>, copying the columns both tables have.</summary>
    internal void Open(DecisionBatch batch, ReadOnlySpan<int> rows)
    {
        var agents = batch.Rows.Column(Std.Columns.Agent);
        int first = Steps.Count;
        Grow(ref _targets, rows.Length);
        for (int i = 0; i < rows.Length; i++)
        {
            int agent = agents[rows[i]];
            if (_openOf.ContainsKey(agent))
                throw new InvalidOperationException($"Agent {agent} still has an open step; close it before it decides again.");
            _targets[i] = first + i;
        }
        Steps.Count = first + rows.Length;
        EnsureRowCapacity();
        Steps.CopyRows(batch.Rows, rows, _targets.AsSpan(0, rows.Length));
        for (int i = 0; i < rows.Length; i++)
        {
            int agent = agents[rows[i]], row = first + i;
            _next[row] = -1;
            _state[row] = RowState.Open;
            if (_lastOf.TryGetValue(agent, out int previous)) _next[previous] = row;
            _lastOf[agent] = row;
            _openOf.Add(agent, row);
        }
    }

    /// <summary>
    /// Closes the agent's open step. <paramref name="nextObservation"/> is written to
    /// <c>Std.Columns.NextObservation</c> when the spec has it, empty otherwise.
    /// </summary>
    internal void Close(int agent, float reward, StepOutcome outcome, ReadOnlySpan<float> nextObservation)
    {
        if (!_openOf.Remove(agent, out int row))
            throw new InvalidOperationException($"Agent {agent} has no open step to close.");
        Steps.At(Std.Columns.Reward, row) = reward;
        Steps.At(Std.Columns.Outcome, row) = outcome;
        if (!nextObservation.IsEmpty && Steps.Spec.Has(Std.Columns.NextObservation))
            Steps.WriteRow(Std.Columns.NextObservation, row, nextObservation);
        _state[row] = RowState.Closed;
        if (outcome != StepOutcome.Continued) _lastOf.Remove(agent);
        ClosedCount++;
    }

    /// <summary>
    /// The agent left: its open row stays linked (its stored value still bootstraps the step before it) and is
    /// discarded at the next cut instead of being kept.
    /// </summary>
    internal void Drop(int agent)
    {
        if (!_openOf.Remove(agent, out int row)) return;
        _state[row] = RowState.Dropped;
        _lastOf.Remove(agent);
    }

    /// <summary>Closed rows out (one gather), open rows compacted to the front.</summary>
    internal void CutInto(StepTable closed)
    {
        int count = Steps.Count, closedCount = 0, openCount = 0;
        Grow(ref _closedRows, count);
        Grow(ref _openRows, count);
        for (int row = 0; row < count; row++)
        {
            if (_state[row] == RowState.Closed) _closedRows[closedCount++] = row;
            else if (_state[row] == RowState.Open) _openRows[openCount++] = row;
        }
        closed.Gather(Steps, _closedRows.AsSpan(0, closedCount));

        Grow(ref _targets, openCount);
        for (int i = 0; i < openCount; i++) _targets[i] = i;
        Steps.CopyRows(Steps, _openRows.AsSpan(0, openCount), _targets.AsSpan(0, openCount));
        Steps.Count = openCount;
        _openOf.Clear();
        _lastOf.Clear();
        var agents = Steps.Column(Std.Columns.Agent);
        for (int row = 0; row < openCount; row++)
        {
            _next[row] = -1;
            _state[row] = RowState.Open;
            _openOf.Add(agents[row], row);
            _lastOf.Add(agents[row], row);
        }
        ClosedCount = 0;
    }

    public void Save(StateWriter w)
    {
        ArgumentNullException.ThrowIfNull(w);
        Steps.Write(w.Child("steps"));
        w.Bytes("row_states", System.Runtime.InteropServices.MemoryMarshal.AsBytes(_state.AsSpan(0, Steps.Count)));
        w.Ints("next", _next.AsSpan(0, Steps.Count));
    }

    /// <summary>Rows, states and links as saved; the open and last row of each agent follow from them.</summary>
    public void Load(StateReader r)
    {
        ArgumentNullException.ThrowIfNull(r);
        var saved = StepTable.Read(r.Child("steps"));
        saved.RequireSameLayout(Steps.Spec);
        var states = r.Bytes("row_states");
        var next = r.Ints("next");
        if (states.Length != saved.Count || next.Length != saved.Count)
            throw DiagnosticException.Of(BadState, "log", $"{saved.Count} rows are saved with {states.Length} states and {next.Length} links.");
        Steps.Count = 0;
        Steps.Append(saved);
        EnsureRowCapacity();
        _openOf.Clear();
        _lastOf.Clear();
        ClosedCount = 0;
        var agents = Steps.Column(Std.Columns.Agent);
        var outcomes = Steps.Column(Std.Columns.Outcome);
        for (int row = 0; row < saved.Count; row++)
        {
            var state = (RowState)states[row];
            if (state is not (RowState.Open or RowState.Closed or RowState.Dropped) || next[row] < -1 || next[row] >= saved.Count)
                throw DiagnosticException.Of(BadState, "log", $"Row {row} has state {states[row]} and next row {next[row]}.");
            _state[row] = state;
            _next[row] = next[row];
            int agent = agents[row];
            if (state == RowState.Open) _openOf[agent] = row;
            if (state == RowState.Closed) ClosedCount++;
            bool continues = state == RowState.Open || (state == RowState.Closed && outcomes[row] == StepOutcome.Continued);
            if (continues) _lastOf[agent] = row;
            else _lastOf.Remove(agent);
        }
    }

    int CheckRow(int row) =>
        (uint)row < (uint)Steps.Count ? row : throw new ArgumentOutOfRangeException(nameof(row), $"Row {row} is outside 0..{Steps.Count - 1}.");

    void EnsureRowCapacity()
    {
        if (_next.Length >= Steps.Capacity) return;
        Array.Resize(ref _next, Steps.Capacity);
        Array.Resize(ref _state, Steps.Capacity);
    }

    static void Grow(ref int[] buffer, int size)
    {
        if (buffer.Length < size) buffer = new int[Math.Max(size, buffer.Length * 2)];
    }
}
