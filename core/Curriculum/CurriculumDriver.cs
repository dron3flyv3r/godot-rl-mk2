using System;
using System.Collections.Generic;
using GodotRL.Diagnostics;
using GodotRL.Fields;
using GodotRL.Keys;
using GodotRL.Seeding;
using GodotRL.State;
using GodotRL.Training;

namespace GodotRL.Curriculum;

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
    public static readonly DiagnosticCode PinRefused = new("curriculum.pin_refused", Severity.Error,
        "A lesson was asked to be played or pinned, but the curriculum has no table for it.",
        "Pick a lesson the curriculum has.");
    const string PinsKey = "pins";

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
    /// <summary>Where the current lesson's goal stands (as of the last update); null without a lesson controller.</summary>
    public GoalProgress? Goal => _controller?.GoalProgress;
    public bool IsFinalStage(StageRef stage) => StageCount == 0 || stage.Index >= StageCount - 1;
    public bool IsCurrent(StageRef stage) => stage == Stage;
    internal bool SaveAtCompletion => _source?.SaveAtCompletion ?? false;

    /// <summary>An episode of the behavior named <paramref name="behavior"/>; a controller may judge each behavior on its own episodes.</summary>
    public void OnEpisodeEnded(string behavior, in EpisodeSummary episode)
    {
        if (_controller is not null && CountsNow(episode.Stage, episode.TableVersion)) _context.Add(behavior, episode);
    }

    /// <summary>Filtered by <see cref="IParameterSource.ControllerMetrics"/>; stale and pinned versions dropped.</summary>
    public void OnMetric(Metric metric, float value, TableVersion version)
    {
        if (_controller is null || !CountsNow(_controller.Current.Stage, version)) return;
        if (_source?.ControllerMetrics is { } wanted && !Contains(wanted, metric)) return;
        _context.Add(metric, value);
    }

    /// <summary>
    /// A behavior whose session trains under this curriculum, with its total steps so far (the session calls it when
    /// its run begins). From here an episode goal waits for the behavior's window and its steps in a lesson count
    /// from this total, even before its first update.
    /// </summary>
    public void Join(string behavior, long totalSteps) => _context.SetSteps(behavior, totalSteps);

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

    /// <summary>The controller (which holds the current table), the draw stream and the pin count.</summary>
    public void Save(StateWriter w)
    {
        ArgumentNullException.ThrowIfNull(w);
        _controller?.Save(w.Child("controller"));
        _draws.Save(w.Child("draws"));
        w.Ints(PinsKey, [_pins]);
    }

    /// <summary>A state saved before pins were counted reads as no pins.</summary>
    public void Load(StateReader r)
    {
        ArgumentNullException.ThrowIfNull(r);
        _controller?.Load(r.Child("controller"));
        _draws.Load(r.Child("draws"));
        _pins = r.Has(PinsKey) && r.Ints(PinsKey) is [var pins] ? pins : 0;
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
