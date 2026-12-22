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
/// The node that runs a curriculum: add it under <c>RLAcademy</c> and give it an <c>RLCurriculum</c>. Every episode draws
/// its values from the current lesson, and a lesson whose goal is met hands over to the next.
/// <para>Training records the lesson (<c>curriculum/lesson</c>), keeps <c>best_stage_&lt;n&gt;.rlmodel</c> per lesson,
/// saves <c>stage_&lt;n&gt;_complete.rlmodel</c> when a lesson completes, writes the lesson into every model's metadata
/// and resumes in the lesson it stopped in. Without lessons it draws the base values.</para>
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

    /// <summary>The <c>RLCurriculum</c> with the lessons.</summary>
    [Export(PropertyHint.ResourceType, "RLCurriculum")]
    public Resource? Curriculum { get; set; }

    /// <summary>Every lesson with the values it ends up with. Null before the run, or when the curriculum has errors.</summary>
    public IReadOnlyList<LessonTable>? Lessons => _source?.Lessons;
    /// <summary>The current lesson, counting from 0; -1 without lessons or before the run.</summary>
    public int Lesson => _curriculum?.Sessions.Stage.Index ?? StageRef.None.Index;
    /// <summary>How far the current lesson's goal is, as of the last update; null before the run.</summary>
    public GoalProgress? Progress => _source?.Controller?.Progress;
    /// <summary>The key a module of your own watches to follow the lesson's values across processes; null before the run.</summary>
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

    // docs: internal
    public IParamController CreateController(CurriculumSetup setup) => Source.CreateController(setup);
    /// <summary>How many lessons the curriculum has. Read it once the run has started.</summary>
    public int StageCount => Source.StageCount;
    /// <summary>A lesson's name. Read it once the run has started.</summary>
    public string StageName(StageRef stage) => Source.StageName(stage);
    // docs: internal
    public ParamTable? TableForStage(CurriculumSetup setup, StageRef stage) => Source.TableForStage(setup, stage);
    // docs: internal
    public StageRef TestStage => Source.TestStage;
    // docs: internal
    public bool SaveAtCompletion => Source.SaveAtCompletion;
    // docs: internal
    public IReadOnlyList<Metric>? ControllerMetrics => Source.ControllerMetrics;

    // docs: internal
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
