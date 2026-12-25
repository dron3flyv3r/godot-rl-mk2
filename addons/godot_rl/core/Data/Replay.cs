using System;
using GodotRL.Diagnostics;
using GodotRL.State;

namespace GodotRL.Data;

/// <summary>
/// The off-policy store: a ring of closed steps. <see cref="Add"/> writes each step at the next ring row, overwriting
/// the oldest once <see cref="ReplayOptions.Capacity"/> steps are held; rows 0..<see cref="Count"/>-1 are valid in any
/// order. Storage grows by doubling up to the capacity. Ready when <see cref="ReplayOptions.StepsPerUpdate"/> new steps
/// wait and the rows held after adding them reach <see cref="ReplayOptions.MinimumRows"/>, and before the first update
/// also <see cref="ReplayOptions.WarmupSteps"/>. Columns come from the algorithm's spec (SAC declares
/// <c>Std.Columns.NextObservation</c>). Not sealed: a prioritized replay overrides <see cref="OnWritten"/> to give new
/// rows their priority.
/// </summary>
public class Replay : ExperienceStore
{
    const int FirstRows = 1024;

    readonly ReplayOptions _options;
    StepTable? _steps;
    int[] _from = [];
    int[] _to = [];
    int _count;
    int _next;

    public Replay(StoreSpec spec, ReplayOptions options) : base(spec)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Check();
        _options = options;
    }

    public ReplayOptions Options => _options;
    public int Capacity => _options.Capacity;
    public override LearningMode Learning => LearningMode.OffPolicy;
    public override StepTable Steps => _steps ??= new StepTable(Spec, Math.Min(Capacity, FirstRows));
    public override long Count => _count;
    public override int StepsPerUpdate => _options.StepsPerUpdate;
    public override int MinimumRows => _options.MinimumRows;
    /// <summary>Steps added in all, overwritten ones included.</summary>
    public long Added { get; private set; }

    public override void Add(StepTable closedSteps)
    {
        ArgumentNullException.ThrowIfNull(closedSteps);
        closedSteps.RequireSameLayout(Spec);
        int adding = closedSteps.Count;
        if (adding == 0) return;
        int skipped = Math.Max(0, adding - Capacity);
        int written = adding - skipped;
        EnsureRows(Math.Min(Capacity, _count + written));
        Grow(ref _from, written);
        Grow(ref _to, written);
        _next = (int)((_next + (long)skipped) % Capacity);
        for (int i = 0; i < written; i++)
        {
            _from[i] = skipped + i;
            _to[i] = _next;
            _next = (_next + 1) % Capacity;
        }
        _count = Math.Min(Capacity, _count + written);
        Steps.Count = _count;
        Steps.CopyRows(closedSteps, _from.AsSpan(0, written), _to.AsSpan(0, written));
        Added += adding;
        OnWritten(_to.AsSpan(0, written));
    }

    /// <summary>Rows just written (the steps they held before are gone).</summary>
    protected virtual void OnWritten(ReadOnlySpan<int> rows) { }

    /// <summary>
    /// <c>NewSteps ≥ StepsPerUpdate</c>, and the rows held once they are added (at most the capacity) reach
    /// <c>MinimumRows</c>, or before the first update <c>max(WarmupSteps, MinimumRows)</c>.
    /// </summary>
    public override bool Ready(in StorageStatus status)
    {
        long held = Math.Min(Capacity, status.Stored + status.NewSteps);
        long needed = status.Updates > 0 ? _options.MinimumRows : Math.Max(_options.WarmupSteps, _options.MinimumRows);
        return status.NewSteps >= _options.StepsPerUpdate && held >= needed;
    }

    /// <summary>The ring position and counters; the steps too when <see cref="ReplayOptions.SaveContents"/>, unless the writer leaves them out (<see cref="StateContents"/>).</summary>
    public override void Save(StateWriter w)
    {
        ArgumentNullException.ThrowIfNull(w);
        bool contents = _options.SaveContents && w.Contents == StateContents.Everything;
        w.Long("count", contents ? _count : 0);
        w.Long("next", contents ? _next : 0);
        w.Long("added", Added);
        if (contents) Steps.Write(w.Child("steps"));
    }

    public override void Load(StateReader r)
    {
        ArgumentNullException.ThrowIfNull(r);
        Added = r.Long("added");
        _count = 0;
        _next = 0;
        Steps.Count = 0;
        if (!_options.SaveContents || !r.Has("steps/format")) return;
        var saved = StepTable.Read(r.Child("steps"));
        saved.RequireSameLayout(Spec);
        if (saved.Count > Capacity)
            throw DiagnosticException.Of(StepTable.LayoutMismatch, "steps", $"{saved.Count} steps are saved; the replay holds {Capacity}.");
        EnsureRows(saved.Count);
        Steps.Append(saved);
        _count = saved.Count;
        _next = (int)(r.Long("next") % Capacity);
    }

    /// <summary>Room for <paramref name="rows"/> rows (at most the capacity), keeping what is stored.</summary>
    void EnsureRows(int rows)
    {
        if (rows <= Steps.Capacity) return;
        var grown = new StepTable(Spec, (int)Math.Min(Capacity, Math.Max(rows, 2L * Steps.Capacity)));
        grown.Append(Steps);
        _steps = grown;
    }

    static void Grow(ref int[] buffer, int size)
    {
        if (buffer.Length < size) buffer = new int[Math.Max(size, buffer.Length * 2)];
    }
}
