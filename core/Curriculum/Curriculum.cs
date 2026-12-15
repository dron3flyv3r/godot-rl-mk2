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
    public ParamTable(StageRef stage, string label, TableVersion version, FieldSchema fields, IReadOnlyList<ParamDistribution> values)
    {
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
    public ParamDraw Draw(Rng rng, Span<float> values) => throw new NotImplementedException();
    public ParamTable WithVersion(TableVersion version) => throw new NotImplementedException();
    public void Write(StateWriter w) => throw new NotImplementedException();
    /// <summary>Kinds resolve through <c>Catalog&lt;ParamDistributionKind&gt;</c> (a file boundary).</summary>
    public static ParamTable Read(StateReader r, FieldSchema fields, DiagnosticList diagnostics) => throw new NotImplementedException();
}

/// <summary>
/// What a driver and its controller are built with: the parameter fields and the curriculum's seed sequence
/// (<c>Seeds.Spawn("curriculum")</c> of the run). The driver draws episodes from its own child stream
/// <c>Seeds.Spawn("draws")</c>; a controller spawns any other stream it needs.
/// </summary>
public sealed record CurriculumSetup(FieldSchema Fields, SeedSequence Seeds, DiagnosticList Diagnostics);

/// <summary>What a controller sees at an update: episodes and metrics since the last one (current table only), steps.</summary>
public sealed class CurriculumContext
{
    public CurriculumContext() { }
    public IReadOnlyList<EpisodeSummary> Episodes => throw new NotImplementedException();
    public MetricFrame Metrics => throw new NotImplementedException();
    public long Steps => throw new NotImplementedException();
    /// <summary>Total steps per behavior, accumulated by the driver from each session's <c>AfterUpdate</c>.</summary>
    public IReadOnlyDictionary<string, long> StepsByBehavior => throw new NotImplementedException();
    public void Add(in EpisodeSummary episode) => throw new NotImplementedException();
    public void Add(Metric metric, float value) => throw new NotImplementedException();
    public void SetSteps(string behavior, long totalSteps) => throw new NotImplementedException();
    public void Clear() => throw new NotImplementedException();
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
/// </summary>
public sealed class CurriculumDriver : IStateful
{
    public static readonly DiagnosticCode PinRefused = new("curriculum.pin_refused");

    CurriculumDriver() { }

    public static CurriculumDriver Own(IParameterSource source, CurriculumSetup setup) => throw new NotImplementedException();
    /// <summary>A worker: draws from the learner's latest table with its own stream from <paramref name="setup"/>.</summary>
    public static CurriculumDriver Follow(Func<ParamTable?> table, CurriculumSetup setup) => throw new NotImplementedException();
    public static CurriculumDriver Play(IParameterSource source, CurriculumSetup setup, StageRef stage) => throw new NotImplementedException();

    public StageRef Stage => throw new NotImplementedException();
    /// <summary>What draws use now.</summary>
    public ParamTable? Table => throw new NotImplementedException();
    public FieldSchema Fields => throw new NotImplementedException();
    /// <summary>
    /// One episode's draw from <see cref="Table"/> with the driver's own stream: values into
    /// <paramref name="values"/> (<c>Fields.Size</c> floats), the rest returned.
    /// </summary>
    public ParamDraw Draw(Span<float> values) => throw new NotImplementedException();
    public int StageCount => throw new NotImplementedException();
    public bool IsFinalStage(StageRef stage) => throw new NotImplementedException();
    public bool IsCurrent(StageRef stage) => throw new NotImplementedException();
    public void OnEpisodeEnded(in EpisodeSummary episode) => throw new NotImplementedException();
    /// <summary>Filtered by <see cref="IParameterSource.ControllerMetrics"/>; stale and pinned versions dropped.</summary>
    public void OnMetric(Metric metric, float value, TableVersion version) => throw new NotImplementedException();
    /// <summary>
    /// After one behavior's update: records its total steps (the driver accumulates across sessions), feeds the
    /// controller and returns the new stage when it changed, else null.
    /// </summary>
    public StageRef? AfterUpdate(string behavior, long totalSteps) => throw new NotImplementedException();
    public Diagnostic? Pin(StageRef stage) => throw new NotImplementedException();
    /// <summary>Raised after a stage change (the session calls <c>OnStageChanged</c> on callbacks).</summary>
    public event Action<StageRef>? StageChanged;

    /// <summary>The controller, the current table and the draw stream.</summary>
    public void Save(StateWriter w) => throw new NotImplementedException();
    public void Load(StateReader r) => throw new NotImplementedException();

    internal void RaiseStageChanged(StageRef stage) => StageChanged?.Invoke(stage);
}

/// <summary>How a curriculum ranks models for <c>best.rlmodel</c>: furthest stage first, or reward only.</summary>
public enum BestModelRule : byte { StageThenReward = 0, Reward = 1 }
