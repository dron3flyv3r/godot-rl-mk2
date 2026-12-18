using System.Collections.Generic;
using System.Globalization;
using Godot;
using GodotRL.Academy;
using GodotRL.Curriculum;
using GodotRL.Diagnostics;
using GodotRL.Distributed;
using GodotRL.Distributed.Sync;
using GodotRL.Keys;
using GodotRL.Training;
using GodotRL.Training.Session;

namespace GodotRL;

/// <summary>
/// Curriculum learning: a child of <c>RLAcademy</c> that runs an <c>RLCurriculum</c> resource. Every episode of its
/// behaviors draws its parameters from the current lesson (one draw per arena reset), which the game reads with
/// <c>RLParams.of(self, ParamScript)</c>; a lesson whose goal is met hands over to the next. Training records the
/// lesson (<c>curriculum/lesson</c>), keeps <c>best_stage_&lt;n&gt;.rlmodel</c> per lesson, saves
/// <c>stage_&lt;n&gt;_complete.rlmodel</c> when a lesson completes, writes the lesson into every model's metadata and
/// resumes in the lesson it stopped in. Without lessons it draws the base values: domain randomization.
/// <para>Across processes the lesson is decided where training happens and followed where the scene runs
/// (<see cref="SyncedCurriculum"/>): the learner publishes each new table under <see cref="TableKey"/>, and workers draw
/// from it at the next version boundary, never deciding.</para>
/// </summary>
[GlobalClass]
public partial class RLCurriculumLearning : RLAcademyModule, IParameterSource, IProgressRanking
{
    /// <summary>Model metadata keys.</summary>
    public const string LessonKey = "curriculum_lesson", LessonNameKey = "curriculum_lesson_name", LessonCountKey = "curriculum_lessons";

    LessonSource? _source;
    SyncedCurriculum? _curriculum;
    IProgressRanking _ranking = new DefaultRanking(byStage: false);

    /// <summary>The <c>RLCurriculum</c> resource to run.</summary>
    [Export(PropertyHint.ResourceType, "RLCurriculum")]
    public Resource? Curriculum { get; set; }

    /// <summary>The run's lessons as resolved (null before the run or when the curriculum has errors).</summary>
    public IReadOnlyList<LessonTable>? Lessons => _source?.Lessons;
    /// <summary>The current lesson's index; -1 without lessons or before the run.</summary>
    public int Lesson => _curriculum?.Sessions.Stage.Index ?? StageRef.None.Index;
    /// <summary>Where the current lesson's goal stands as of the last update.</summary>
    public GoalProgress? Progress => _source?.Controller?.Progress;
    /// <summary>The synced key the lesson's table travels under (a scene module may watch it); null before the run.</summary>
    public SyncedKey<ParamTable>? TableKey => _curriculum?.Key;

    /// <summary>Decides where training happens, draws where the scene runs.</summary>
    protected internal override ModulePlacement Placement => ModulePlacement.Everywhere;

    protected internal override void ConfigureRun(RunSetup setup)
    {
        _source = null;
        _curriculum = null;
        if (Curriculum is null)
        {
            setup.Diagnostics.Error(CurriculumCodes.BadValue, "curriculum", "Set the curriculum to run (an RLCurriculum resource).");
            return;
        }
        var problems = new DiagnosticList();
        var description = CurriculumCodec.Read(Curriculum, problems);
        var source = description is null ? null
            : LessonSource.From(description.Plan, description.Fields, description.Declared, problems, description.SaveAtCompletion);
        setup.Diagnostics.AddRange(problems);
        if (problems.HasErrors || source is null || description is null) return;
        _source = source;
        _ranking = new DefaultRanking(byStage: _source.StageCount > 0);
        var curriculumSetup = new CurriculumSetup(description.Fields, setup.Seeds.Spawn("curriculum"), setup.Diagnostics);
        _curriculum = SyncedCurriculum.Create(setup.Role, setup.Synced, CurriculumKeys.Table(description.Fields), curriculumSetup,
            ownSetup => CurriculumDriver.Own(this, ownSetup));
        setup.Curriculum = _curriculum.Sessions;
        if (_curriculum.Decides)
        {
            setup.Ranking = this;
            setup.State.Add("curriculum", _curriculum.Sessions);
        }
        setup.RegisterParamProvider(new CurriculumHost(_curriculum.Scene).Provide);
    }

    protected internal override TrainingCallback? CreateCallback() =>
        _source is not null && _curriculum is { Decides: true } curriculum ? new LessonMetadata(this, curriculum) : null;

    // ---- IParameterSource: the resolved lessons --------------------------------------------------------------

    public IParamController CreateController(CurriculumSetup setup) => Source.CreateController(setup);
    public int StageCount => Source.StageCount;
    public string StageName(StageRef stage) => Source.StageName(stage);
    public ParamTable? TableForStage(CurriculumSetup setup, StageRef stage) => Source.TableForStage(setup, stage);
    public StageRef TestStage => Source.TestStage;
    public bool SaveAtCompletion => Source.SaveAtCompletion;
    public IReadOnlyList<Metric>? ControllerMetrics => Source.ControllerMetrics;

    public bool IsBetter(in ProgressReading candidate, in ProgressReading best) => _ranking.IsBetter(candidate, best);

    LessonSource Source => _source ?? throw new System.InvalidOperationException("The curriculum has not been configured for a run.");

    /// <summary>
    /// Publishes the lesson's table, and writes the lesson the policy was trained in: the session saves a lesson's
    /// completion model before it hears of the change, so the lesson is followed here rather than read from the driver.
    /// </summary>
    sealed class LessonMetadata(RLCurriculumLearning module, SyncedCurriculum curriculum) : CurriculumPublisher(curriculum)
    {
        StageRef _stage = StageRef.None;

        public override void OnTrainingStarted(TrainingContext ctx)
        {
            _stage = ctx.Stage;
            base.OnTrainingStarted(ctx);
        }

        public override void OnStageChanged(StageRef stage, TrainingContext ctx)
        {
            _stage = stage;
            base.OnStageChanged(stage, ctx);
        }

        public override void OnExport(IDictionary<string, string> metadata, TrainingContext ctx)
        {
            if (module.StageCount == 0) return;
            var stage = _stage.IsNone ? ctx.Stage : _stage;
            metadata[LessonKey] = stage.Index.ToString(CultureInfo.InvariantCulture);
            metadata[LessonNameKey] = module.StageName(stage);
            metadata[LessonCountKey] = module.StageCount.ToString(CultureInfo.InvariantCulture);
        }
    }
}
