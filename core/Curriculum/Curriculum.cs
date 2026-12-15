using System;
using System.Collections.Generic;
using GodotRL.Diagnostics;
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
/// The version of the table an episode drew from. <see cref="None"/>: no curriculum. Pinned tables (a preview)
/// never count for goals.
/// </summary>
public readonly record struct TableVersion
{
    const int PinnedBit = 1 << 30;

    TableVersion(int value) => Value = value;

    /// <summary>0 = none; positive = a controller's table; with the pinned bit = a preview pin.</summary>
    public int Value { get; }
    public static TableVersion None => default;
    public static TableVersion Controller(int n) => n >= 1 ? new(n) : throw new ArgumentOutOfRangeException(nameof(n));
    public static TableVersion Pinned(int n) => n >= 1 ? new(n | PinnedBit) : throw new ArgumentOutOfRangeException(nameof(n));
    public static TableVersion FromValue(int value) => new(value);
    public bool IsNone => Value == 0;
    public bool CountsForGoals => Value > 0 && (Value & PinnedBit) == 0;
}

/// <summary>How one task parameter is drawn per episode (a fixed value, a range, choices, a ramp).</summary>
public abstract class ParamDistribution
{
    public abstract float Draw(Rng rng);
    public abstract string Describe();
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

    /// <summary>One episode's values, in field order, into <paramref name="values"/>.</summary>
    public void Draw(Rng rng, Span<float> values) => throw new NotImplementedException();
    public ParamTable WithVersion(TableVersion version) => throw new NotImplementedException();
    public void Write(StateWriter w) => throw new NotImplementedException();
    public static ParamTable Read(StateReader r, FieldSchema fields) => throw new NotImplementedException();
}

/// <summary>What a controller is built with: the parameter fields and its seed stream (<c>curriculum</c>).</summary>
public sealed record CurriculumSetup(FieldSchema Fields, SeedSequence Seeds, DiagnosticList Diagnostics);

/// <summary>What a controller sees at an update: episodes and metrics since the last one (current table only), steps.</summary>
public sealed class CurriculumContext
{
    internal CurriculumContext() { }
    public IReadOnlyList<EpisodeSummary> Episodes => throw new NotImplementedException();
    public MetricFrame Metrics => throw new NotImplementedException();
    public long Steps => throw new NotImplementedException();
    public IReadOnlyDictionary<string, long> StepsByBehavior => throw new NotImplementedException();
    internal void Clear() => throw new NotImplementedException();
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
/// The curriculum component shared by the sessions of one process. Made once per role: <see cref="Own"/>
/// (local, learner), <see cref="Follow"/> (worker), <see cref="Play"/> (Watch, Play Stage). A session
/// without one behaves as stage <see cref="StageRef.None"/>, table <see cref="TableVersion.None"/>.
/// </summary>
public sealed class CurriculumDriver : IStateful
{
    public static readonly DiagnosticCode PinRefused = new("curriculum.pin_refused");

    CurriculumDriver() { }

    public static CurriculumDriver Own(IParameterSource source, CurriculumSetup setup) => throw new NotImplementedException();
    public static CurriculumDriver Follow(Func<ParamTable?> table) => throw new NotImplementedException();
    public static CurriculumDriver Play(IParameterSource source, CurriculumSetup setup, StageRef stage) => throw new NotImplementedException();

    public StageRef Stage => throw new NotImplementedException();
    /// <summary>What draws use now.</summary>
    public ParamTable? Table => throw new NotImplementedException();
    public int StageCount => throw new NotImplementedException();
    public bool IsFinalStage(StageRef stage) => throw new NotImplementedException();
    public bool IsCurrent(StageRef stage) => throw new NotImplementedException();
    public void OnEpisodeEnded(in EpisodeSummary episode) => throw new NotImplementedException();
    /// <summary>Filtered by <see cref="IParameterSource.ControllerMetrics"/>; stale and pinned versions dropped.</summary>
    public void OnMetric(Metric metric, float value, TableVersion version) => throw new NotImplementedException();
    /// <summary>The new stage when it changed, else null.</summary>
    public StageRef? AfterUpdate(IReadOnlyDictionary<string, long> stepsByBehavior) => throw new NotImplementedException();
    public Diagnostic? Pin(StageRef stage) => throw new NotImplementedException();
    /// <summary>Raised after a stage change (the session calls <c>OnStageChanged</c> on callbacks).</summary>
    public event Action<StageRef>? StageChanged;

    public void Save(StateWriter w) => throw new NotImplementedException();
    public void Load(StateReader r) => throw new NotImplementedException();

    internal void RaiseStageChanged(StageRef stage) => StageChanged?.Invoke(stage);
}

/// <summary>How a curriculum ranks models for <c>best.rlmodel</c>: furthest stage first, or reward only.</summary>
public enum BestModelRule : byte { StageThenReward = 0, Reward = 1 }
