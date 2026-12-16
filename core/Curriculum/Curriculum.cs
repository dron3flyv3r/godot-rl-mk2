using System;
using System.Collections.Generic;
using GodotRL.Diagnostics;
using GodotRL.Discovery;
using GodotRL.Fields;
using GodotRL.Keys;
using GodotRL.Seeding;
using GodotRL.State;
using GodotRL.Training;

namespace GodotRL.Curriculum;

/// <summary>A stage (lesson) of a parameter source. <see cref="None"/> when there is no curriculum.</summary>
public readonly record struct StageRef(int Index)
{
    public static readonly StageRef None = new(-1);
    public bool IsNone => Index < 0;
}

/// <summary>
/// The version of the table an episode drew from: a controller's table <c>n</c>, or a preview pin <c>n</c>.
/// <see cref="None"/>: no curriculum. Pinned tables never count for goals. GDScript carries the
/// <see cref="ToWire"/> value opaquely (from the draw into the decision array and the episode summary).
/// </summary>
public readonly record struct TableVersion
{
    TableVersion(int number, bool pinned)
    {
        Number = number;
        IsPinned = pinned;
    }

    /// <summary>0 = none; otherwise the table's number, counted per source.</summary>
    public int Number { get; }
    public bool IsPinned { get; }
    public static TableVersion None => default;
    public static TableVersion Controller(int n) => n >= 1 ? new(n, false) : throw new ArgumentOutOfRangeException(nameof(n));
    public static TableVersion Pinned(int n) => n >= 1 ? new(n, true) : throw new ArgumentOutOfRangeException(nameof(n));
    public bool IsNone => Number == 0;
    public bool CountsForGoals => Number > 0 && !IsPinned;

    /// <summary>One int for the wire and GDScript: <c>n</c> for a controller table, <c>-n</c> for a pin, 0 for none.</summary>
    public int ToWire() => IsPinned ? -Number : Number;
    public static TableVersion FromWire(int value) => value switch
    {
        0 => None,
        > 0 => Controller(value),
        _ => Pinned(-value),
    };
}

/// <summary>
/// What an agent's episode drew, besides the values: the stage, the table version, the table's label and
/// whether this is a revisit of an earlier stage. Crosses to GDScript under <c>RLContract.ParamDraw</c> keys.
/// </summary>
public readonly record struct ParamDraw(StageRef Stage, TableVersion Version, string Label, bool Revisit)
{
    public static ParamDraw None => new(StageRef.None, TableVersion.None, "", false);
}

/// <summary>
/// Descriptor of a draw kind (constant, range, choice, ramp, or an outside one), found by the catalog. Reads a
/// distribution back from a checkpoint or a worker's table.
/// </summary>
public abstract class ParamDistributionKind : Descriptor
{
    public abstract bool Accepts(FieldSlot field);
    public abstract ParamDistribution Read(StateReader r, FieldSlot field, DiagnosticList diagnostics);
}

/// <summary>How one task parameter is drawn per episode (a fixed value, a range, choices, a ramp).</summary>
public abstract class ParamDistribution
{
    public abstract ParamDistributionKind Kind { get; }
    /// <summary>Writes the field's flat values (a vector2 field writes two).</summary>
    public abstract void Draw(Rng rng, Span<float> into);
    public abstract string Describe();
    /// <summary>The kind's id is written by the table; this writes the rest.</summary>
    public abstract void Write(StateWriter w);
}

/// <summary>
/// An immutable table: the stage, its label and version, and one distribution per field of the parameter
/// schema. Same table, same rng state, same draw. Serialized for checkpoints and workers.
/// </summary>
public sealed class ParamTable
{
    /// <summary>A saved table's fields are not the fields it is read with.</summary>
    public static readonly DiagnosticCode FieldsDiffer = new("curriculum.table_fields");

    public ParamTable(StageRef stage, string label, TableVersion version, FieldSchema fields, IReadOnlyList<ParamDistribution> values)
    {
        ArgumentNullException.ThrowIfNull(fields);
        ArgumentNullException.ThrowIfNull(values);
        if (values.Count != fields.Slots.Count)
            throw new ArgumentException($"The table has {values.Count} distributions for {fields.Slots.Count} fields.", nameof(values));
        Stage = stage;
        Label = label;
        Version = version;
        Fields = fields;
        Values = values;
    }

    public StageRef Stage { get; }
    public string Label { get; }
    public TableVersion Version { get; }
    public FieldSchema Fields { get; }
    public IReadOnlyList<ParamDistribution> Values { get; }
    public bool IsRevisit { get; init; }

    /// <summary>One episode's values, in field order, into <paramref name="values"/> (<c>Fields.Size</c> floats).</summary>
    public ParamDraw Draw(Rng rng, Span<float> values)
    {
        var slots = Fields.Slots;
        for (int i = 0; i < slots.Count; i++)
        {
            var slot = slots[i];
            if (slot.Offset + slot.Size > values.Length)
                throw new ArgumentException($"A draw writes {Fields.Size} values; the span holds {values.Length}.", nameof(values));
            Values[i].Draw(rng, values.Slice(slot.Offset, slot.Size));
        }
        return new ParamDraw(Stage, Version, Label, IsRevisit);
    }

    public ParamTable WithVersion(TableVersion version) => new(Stage, Label, version, Fields, Values) { IsRevisit = IsRevisit };

    public void Write(StateWriter w)
    {
        ArgumentNullException.ThrowIfNull(w);
        w.Ints("table", [Stage.Index, Version.ToWire(), IsRevisit ? 1 : 0]);
        w.Text("label", Label);
        w.Text("fields", string.Join('\n', FieldNames(Fields)));
        for (int i = 0; i < Values.Count; i++)
        {
            var value = w.Child(ValueName(i));
            value.Text("kind", Values[i].Kind.Id);
            Values[i].Write(value);
        }
    }

    /// <summary>Kinds resolve through <c>Catalog&lt;ParamDistributionKind&gt;</c> (a file boundary).</summary>
    public static ParamTable Read(StateReader r, FieldSchema fields, DiagnosticList diagnostics) =>
        Read(r, fields, diagnostics, static id => Catalog<ParamDistributionKind>.TryGet(id, out var kind) ? kind : null);

    /// <summary>Throws a <see cref="DiagnosticException"/> (also written to <paramref name="diagnostics"/>) when the table cannot be read.</summary>
    internal static ParamTable Read(StateReader r, FieldSchema fields, DiagnosticList diagnostics, Func<string, ParamDistributionKind?> kinds)
    {
        ArgumentNullException.ThrowIfNull(r);
        ArgumentNullException.ThrowIfNull(fields);
        ArgumentNullException.ThrowIfNull(diagnostics);
        var head = r.Ints("table");
        if (head.Length != 3) diagnostics.Error(StateReader.SizeMismatch, "table", "The table header is missing or damaged.");
        string label = r.Text("label");
        string saved = string.Join('\n', FieldNames(fields));
        if (r.Text("fields") != saved)
            diagnostics.Error(FieldsDiffer, "fields", $"Saved for fields [{r.Text("fields").Replace('\n', ',')}]; read with [{saved.Replace('\n', ',')}].");
        if (diagnostics.HasErrors) throw new DiagnosticException(diagnostics);

        var values = new ParamDistribution[fields.Slots.Count];
        for (int i = 0; i < values.Length; i++)
        {
            var slot = fields.Slots[i];
            var value = r.Child(ValueName(i));
            string id = value.Text("kind");
            if (kinds(id) is not { } kind)
                diagnostics.Error(CatalogCodes.UnknownId, slot.Name, $"No parameter distribution kind '{id}'.");
            else if (!kind.Accepts(slot))
                diagnostics.Error(FieldsDiffer, slot.Name, $"A '{id}' distribution cannot draw the {slot.Kind.Id} field '{slot.Name}'.");
            else values[i] = kind.Read(value, slot, diagnostics);
        }
        if (diagnostics.HasErrors) throw new DiagnosticException(diagnostics);
        if (r.Diagnostics.HasErrors) throw new DiagnosticException(r.Diagnostics);
        return new ParamTable(new StageRef(head[0]), label, TableVersion.FromWire(head[1]), fields, values) { IsRevisit = head[2] != 0 };
    }

    static IEnumerable<string> FieldNames(FieldSchema fields)
    {
        foreach (var slot in fields.Slots) yield return slot.Name;
    }

    static string ValueName(int index) => "value_" + index.ToString(System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>
/// What a driver and its controller are built with: the parameter fields and the curriculum's seed sequence
/// (<c>Seeds.Spawn("curriculum")</c> of the run). The driver draws episodes from its own child stream
/// <c>Seeds.Spawn("draws")</c>; a controller spawns any other stream it needs.
/// </summary>
public sealed record CurriculumSetup(FieldSchema Fields, SeedSequence Seeds, DiagnosticList Diagnostics);

/// <summary>
/// What a controller sees at an update: episodes and metrics since the last one (current table only), steps.
/// An episode's <see cref="EpisodeSummary.Sources"/> stay valid until the context is cleared after the update.
/// </summary>
public sealed class CurriculumContext
{
    readonly List<EpisodeSummary> _episodes = new();
    readonly MetricFrame _metrics = new();
    readonly Dictionary<string, long> _steps = new(StringComparer.Ordinal);
    SourceTotal[] _sources = new SourceTotal[64];
    int _sourceCount;

    public CurriculumContext() { }
    public IReadOnlyList<EpisodeSummary> Episodes => _episodes;
    public MetricFrame Metrics => _metrics;
    /// <summary>The largest total over behaviors (one behavior: its total).</summary>
    public long Steps { get; private set; }
    /// <summary>Total steps per behavior, accumulated by the driver from each session's <c>AfterUpdate</c>.</summary>
    public IReadOnlyDictionary<string, long> StepsByBehavior => _steps;

    public void Add(in EpisodeSummary episode)
    {
        var sources = episode.Sources.Span;
        if (_sourceCount + sources.Length > _sources.Length)
        {
            _sources = new SourceTotal[Math.Max(_sources.Length * 2, sources.Length)];
            _sourceCount = 0;
        }
        var kept = _sources.AsMemory(_sourceCount, sources.Length);
        sources.CopyTo(kept.Span);
        _sourceCount += sources.Length;
        _episodes.Add(episode with { Sources = kept });
    }

    public void Add(Metric metric, float value) => _metrics.Record(metric, value);

    public void SetSteps(string behavior, long totalSteps)
    {
        ArgumentNullException.ThrowIfNull(behavior);
        _steps[behavior] = totalSteps;
        long largest = 0;
        foreach (var steps in _steps.Values) largest = Math.Max(largest, steps);
        Steps = largest;
    }

    public void Clear()
    {
        _episodes.Clear();
        _metrics.Clear();
        _sourceCount = 0;
    }
}

/// <summary>The researcher hook: owns the current table and decides when it changes.</summary>
public interface IParamController : IStateful
{
    ParamTable Current { get; }
    /// <summary>True when <see cref="Current"/> changed.</summary>
    bool OnUpdate(CurriculumContext ctx);
}

/// <summary>Single-answer contract: who chooses the task parameters.</summary>
[Exclusive("choose the task parameters", ExclusiveScope.Scene)]
public interface IParameterSource
{
    IParamController CreateController(CurriculumSetup setup);
    int StageCount => 0;
    string StageName(StageRef stage) => "";
    /// <summary>Play one stage: no revisits, ramps at their end.</summary>
    ParamTable? TableForStage(CurriculumSetup setup, StageRef stage) => null;
    /// <summary>Watch and Play draw from it.</summary>
    StageRef TestStage => StageRef.None;
    bool SaveAtCompletion => false;
    /// <summary>Null = every game metric.</summary>
    IReadOnlyList<Metric>? ControllerMetrics => null;
}

/// <summary>
/// The curriculum component shared by the sessions it applies to. Made once per role: <see cref="Own"/>
/// (local, learner), <see cref="Follow"/> (worker), <see cref="Play"/> (Watch, Play Stage). A session
/// without one behaves as stage <see cref="StageRef.None"/>, table <see cref="TableVersion.None"/>.
/// It owns its draw stream (<c>setup.Seeds.Spawn("draws")</c>) and saves it with the controller, so a resumed
/// run draws the same episodes as an uninterrupted one. Saved once per run: by the session in a single-session
/// run (<c>SessionOptions.SaveCurriculum</c>), else in the Academy's run state.
/// <para>Only episodes and metrics of the controller's current table count: a pinned, stale or revisit
/// draw never reaches the controller.</para>
/// </summary>
public sealed class CurriculumDriver : IStateful
{
    public static readonly DiagnosticCode PinRefused = new("curriculum.pin_refused");

    readonly CurriculumContext _context = new();
    IParameterSource? _source;
    CurriculumSetup _setup = null!;
    IParamController? _controller;
    Func<ParamTable?>? _followed;
    ParamTable? _played;
    ParamTable? _pinned;
    int _pins;
    Rng _draws = null!;

    CurriculumDriver() { }

    public static CurriculumDriver Own(IParameterSource source, CurriculumSetup setup)
    {
        ArgumentNullException.ThrowIfNull(source);
        var driver = Create(setup);
        driver._source = source;
        driver._controller = source.CreateController(setup);
        return driver;
    }

    /// <summary>A worker: draws from the learner's latest table with its own stream from <paramref name="setup"/>.</summary>
    public static CurriculumDriver Follow(Func<ParamTable?> table, CurriculumSetup setup)
    {
        ArgumentNullException.ThrowIfNull(table);
        var driver = Create(setup);
        driver._followed = table;
        return driver;
    }

    /// <summary>Draws one stage's table, pinned (its episodes never count); a source without that table is <see cref="PinRefused"/>.</summary>
    public static CurriculumDriver Play(IParameterSource source, CurriculumSetup setup, StageRef stage)
    {
        ArgumentNullException.ThrowIfNull(source);
        var driver = Create(setup);
        driver._source = source;
        driver._played = source.TableForStage(setup, stage)?.WithVersion(TableVersion.Pinned(1));
        if (driver._played is null)
            setup.Diagnostics.Error(PinRefused, "curriculum", $"The parameter source has no table for stage {stage.Index}.");
        return driver;
    }

    static CurriculumDriver Create(CurriculumSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);
        return new CurriculumDriver { _setup = setup, _draws = setup.Seeds.Spawn("draws").Rng() };
    }

    public StageRef Stage => _controller?.Current.Stage ?? Table?.Stage ?? StageRef.None;
    /// <summary>What draws use now.</summary>
    public ParamTable? Table => _pinned ?? _played ?? _controller?.Current ?? _followed?.Invoke();
    public FieldSchema Fields => _setup.Fields;

    /// <summary>
    /// One episode's draw from <see cref="Table"/> with the driver's own stream: values into
    /// <paramref name="values"/> (<c>Fields.Size</c> floats), the rest returned. Without a table: <see cref="ParamDraw.None"/>.
    /// </summary>
    public ParamDraw Draw(Span<float> values) => Table is { } table ? table.Draw(_draws, values) : ParamDraw.None;

    public int StageCount => _source?.StageCount ?? 0;
    public bool IsFinalStage(StageRef stage) => StageCount == 0 || stage.Index >= StageCount - 1;
    public bool IsCurrent(StageRef stage) => stage == Stage;
    internal bool SaveAtCompletion => _source?.SaveAtCompletion ?? false;

    public void OnEpisodeEnded(in EpisodeSummary episode)
    {
        if (_controller is not null && CountsNow(episode.Stage, episode.TableVersion)) _context.Add(episode);
    }

    /// <summary>Filtered by <see cref="IParameterSource.ControllerMetrics"/>; stale and pinned versions dropped.</summary>
    public void OnMetric(Metric metric, float value, TableVersion version)
    {
        if (_controller is null || !CountsNow(_controller.Current.Stage, version)) return;
        if (_source?.ControllerMetrics is { } wanted && !Contains(wanted, metric)) return;
        _context.Add(metric, value);
    }

    /// <summary>
    /// After one behavior's update: records its total steps (the driver accumulates across sessions), feeds the
    /// controller and returns the new stage when it changed, else null.
    /// </summary>
    public StageRef? AfterUpdate(string behavior, long totalSteps)
    {
        _context.SetSteps(behavior, totalSteps);
        if (_controller is null) return null;
        var before = _controller.Current.Stage;
        bool changed = _controller.OnUpdate(_context);
        _context.Clear();
        var after = _controller.Current.Stage;
        if (!changed || after == before) return null;
        RaiseStageChanged(after);
        return after;
    }

    /// <summary>
    /// Draws from <paramref name="stage"/>'s table under a new pinned version (a learner preview; its episodes never
    /// count) until <see cref="StageRef.None"/> unpins. A refusal is returned, not thrown.
    /// </summary>
    public Diagnostic? Pin(StageRef stage)
    {
        if (stage.IsNone)
        {
            _pinned = null;
            return null;
        }
        if (_source?.TableForStage(_setup, stage) is not { } table)
            return new Diagnostic(Severity.Warning, PinRefused, "curriculum", $"There is no table to pin for stage {stage.Index}.");
        _pinned = table.WithVersion(TableVersion.Pinned(++_pins));
        return null;
    }

    /// <summary>Raised after a stage change (the session calls <c>OnStageChanged</c> on callbacks).</summary>
    public event Action<StageRef>? StageChanged;

    /// <summary>The controller (which holds the current table) and the draw stream.</summary>
    public void Save(StateWriter w)
    {
        ArgumentNullException.ThrowIfNull(w);
        _controller?.Save(w.Child("controller"));
        _draws.Save(w.Child("draws"));
    }

    public void Load(StateReader r)
    {
        ArgumentNullException.ThrowIfNull(r);
        _controller?.Load(r.Child("controller"));
        _draws.Load(r.Child("draws"));
        _context.Clear();
    }

    internal void RaiseStageChanged(StageRef stage) => StageChanged?.Invoke(stage);

    bool CountsNow(StageRef stage, TableVersion version) =>
        version.CountsForGoals && version == _controller!.Current.Version && stage == _controller.Current.Stage;

    static bool Contains(IReadOnlyList<Metric> metrics, Metric metric)
    {
        for (int i = 0; i < metrics.Count; i++)
            if (metrics[i].Equals(metric)) return true;
        return false;
    }
}

/// <summary>How a curriculum ranks models for <c>best.rlmodel</c>: furthest stage first, or reward only.</summary>
public enum BestModelRule : byte { StageThenReward = 0, Reward = 1 }
